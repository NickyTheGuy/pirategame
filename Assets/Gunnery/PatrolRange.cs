using System.Collections.Generic;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // Each pair shares a stationary copy of its tier's FBX in its own physics scene.
    // Move the shot into target space instead of teleporting colliders on every preview sample.
    internal sealed partial class PatrolRange : ILiveShotTarget, ICanvasGaps
    {
        internal const float Radius = .1075f;
        internal readonly PatrolBrig[] Brigs = new PatrolBrig[PatrolBrig.Count];
        internal readonly Inventory[] Stores = new Inventory[PatrolBrig.Count];
        readonly HullDamage[] hulls = new HullDamage[PatrolBrig.Count];
        // Flooding can finish long after the shot, on a different crew's simulation tick.
        readonly DeckSession[] lastStrike=new DeckSession[PatrolBrig.Count];
        readonly bool[] paid=new bool[PatrolBrig.Count];

        internal void Victory(int index,DeckSession winner)
        {
            if(paid[index] || !winner) return;
            paid[index]=true;
            winner.AwardVictory(Brigs[index].ShipTier);
        }

        // A reliable delta may arrive before the first pose of a replacement.
        // Hold it until both commission and generation agree. The authority
        // always uses the actual damage model, never a received copy.
        readonly (int Code,int Life,HullDamage Hull)[] copies=new (int,int,HullDamage)[PatrolBrig.Count];
        internal HullDamage Timber(int i)
        {
            ref var c=ref copies[i];
            return c.Hull!=null && c.Life==Brigs[i].Generation && c.Code==Brigs[i].Code ? c.Hull : hulls[i];
        }

        internal HullDamage ReplicateTimber(int slot,int code,int life,bool reset)
        {
            ref var c=ref copies[slot];
            if(reset) c=(code,life,new HullDamage());
            return c.Code==code && c.Life==life ? c.Hull : null;
        }
        ulong impactId;
        bool mooredDrill;
        // Set before Reset so the new session spawns the correct berths.
        internal void SetMooredDrill(bool value)
        {
            mooredDrill = value;
            deployed = false;
        }
        internal bool Moored(int index) => mooredDrill || index % 2 == 0;
        readonly Scene scene;
        readonly PhysicsScene geometry;
        internal JackalTarget JackalHull { get; private set; }
        internal void UseHull(JackalTarget hull) => JackalHull=hull;

        static int ShipLayer(int index) => 24 + index;
        static int SparLayer(int tier) => 16 + tier;
        static int RudderLayer(int tier) => 20 + tier;
        readonly PlankDamage[] planks = new PlankDamage[PatrolBrig.Count];
        readonly Vector3[] bearing = new Vector3[3];
        readonly PatrolCanvas[,] cuts = new PatrolCanvas[3,6];
        readonly PatrolCanvas.Cutter cutter = new();
        readonly MeshCollider[,] sails = new MeshCollider[PatrolBrig.Count,6];
        readonly Mesh[,] surfaces = new Mesh[PatrolBrig.Count,6];
        readonly PatrolBrig.Sail[,] history = new PatrolBrig.Sail[PatrolBrig.Count,6];
        // Authority only. The resulting cloth already travels with the hull.
        const float RepairDelaySeconds=180;
        struct SailRepair { internal float ReadyAt, Work; }
        readonly SailRepair[,] repairs=new SailRepair[PatrolBrig.Count,PatrolBrig.MaxSails];
        readonly HashSet<Collider> hull = new();
        readonly List<Mesh> solids = new();
        readonly Dictionary<Collider,int> panels = new();
        readonly List<Vector3> points = new();
        readonly List<Vector2> uv = new();
        internal Mesh Surface(int index, int panel) => surfaces[index,panel];
        internal PatrolCanvas Canvas(int panel,int index=0) => cuts[index/2,panel];
        internal Vector3 RudderBearing(int index) => bearing[index/2];

        internal static Transform Model(int index)
        {
            string name = (index/2) switch { 0 => "Patrol", 1 => "Heavy", _ => "Brigantine" };
            var root = Object.Instantiate(Resources.Load<GameObject>("Patrol/"+name)).transform;
            if (root.Find("BowCheck").position.z < 0) root.Rotate(Vector3.up,180,Space.World);
            if (root.Find("BeamCheck").position.x < 0)
                root.localScale = Vector3.Scale(root.localScale,new Vector3(-1,1,1));
            if (Vector3.Distance(root.Find("BowCheck").position,Vector3.forward*10) > .01f ||
                Vector3.Distance(root.Find("BeamCheck").position,Vector3.right) > .01f)
                throw new System.InvalidOperationException("Fleet axes or scale changed on "+name);
            return root;
        }

        internal PatrolRange(bool mooredDrill)
        {
            this.mooredDrill = mooredDrill;
            scene = SceneManager.CreateScene("Brig shot queries", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            geometry = scene.GetPhysicsScene();
            for (int i=0; i<planks.Length; i++) planks[i] = new PlankDamage();
        }

        struct CookMeshes : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> Meshes;
            public void Execute(int index) => Physics.BakeMesh(Meshes[index], false);
        }

        JobHandle cooking;
        NativeArray<EntityId> cookingMeshes;

        void FinishCooking()
        {
            if (!cookingMeshes.IsCreated) return;
            cooking.Complete();
            cookingMeshes.Dispose();
        }

        internal IEnumerable<object> Build(bool opening)
        {
            var parts = new List<(MeshFilter part, int tier, Mesh mesh)>();
            for (int tier=0; tier<3; tier++)
            {
                var target = Model(tier*2);
                SceneManager.MoveGameObjectToScene(target.gameObject,scene);
                foreach (var mesh in target.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mesh.sharedMesh.isReadable) throw new System.InvalidOperationException("Unreadable "+mesh.name);
                    mesh.GetComponent<Renderer>().enabled = false;
                    int panel = PatrolCanvas.Panel(mesh.name);
                    if (panel>=0) cuts[tier,panel] = new PatrolCanvas(mesh,panel);
                    else if (mesh.name.StartsWith("Canvas")) throw new System.InvalidOperationException(mesh.name);
                    else if (PlankDamage.Timber(mesh.name) || mesh.name==Rudder.Part ||
                        mesh.name.Contains("lower mast") || mesh.name.Contains("yard, lifts") ||
                        mesh.name.Contains("gaff, boom") || mesh.name.StartsWith("Bowsprit") ||
                        mesh.name.EndsWith("barrel pitch") || mesh.name.EndsWith("carriage") ||
                        mesh.name.StartsWith("Spritsail") || mesh.name.Contains("chainplates"))
                    {
                        var source = TimberMesh(mesh);
                        if (source) parts.Add((mesh,tier,source));
                    }
                    yield return null;
                }
            }
            // Build the intact sail surfaces before binding any colliders.
            // Later damage still changes only the struck ship's own mesh.
            for (int i = 0; i < Brigs.Length; i++)
            for (int p = 0; p < 6; p++)
            {
                if (Canvas(p,i)==null) continue;
                surfaces[i,p] = new Mesh { name = $"Brig {i} cloth {p}" };
                cutter.Cut(Canvas(p,i),default,surfaces[i,p]);
                yield return null;
            }
            if (opening)
            {
                // The two copies of a hull can share a mesh. Never bake the
                // same mesh concurrently or attach it before cooking finishes.
                var unique = new HashSet<EntityId>();
                foreach (var part in parts) unique.Add(part.mesh.GetEntityId());
                foreach (var sail in surfaces) if (sail) unique.Add(sail.GetEntityId());
                cookingMeshes = new NativeArray<EntityId>(unique.Count, Allocator.Persistent);
                int index = 0;
                foreach (var id in unique) cookingMeshes[index++] = id;
                cooking = new CookMeshes { Meshes = cookingMeshes }.Schedule(unique.Count, 1);
                JobHandle.ScheduleBatchedJobs();
                yield return new WaitUntil(() => cooking.IsCompleted);
                FinishCooking();
            }
            foreach (var (part, tier, source) in parts)
            {
                Timber(part,tier,source);
                yield return null;
            }
            for (int i = 0; i < Brigs.Length; i++)
            for (int p = 0; p < 6; p++)
            {
                if (!surfaces[i,p]) continue;
                var cloth = new GameObject(surfaces[i,p].name) { layer = ShipLayer(i) };
                SceneManager.MoveGameObjectToScene(cloth, scene);
                sails[i,p] = cloth.AddComponent<MeshCollider>();
                panels.Add(sails[i,p],p);
                sails[i,p].sharedMesh = surfaces[i,p];
                yield return null;
            }
            JackalHull = new JackalTarget(scene);
            yield return null;
            Physics.SyncTransforms();
            Reset();
        }

        Mesh TimberMesh(MeshFilter part)
        {
            // Fine shrouds and ratlines share their object with the mast. Don't let
            // them intercept an entire broadside before it reaches the cloth.
            var materials = part.GetComponent<Renderer>().sharedMaterials;
            var source = part.sharedMesh;
            if (System.Array.Exists(materials, m => m.name is "Line" or "Cord" or "Tar" or "Seam"))
            {
                var indices = new List<int>();
                for (int i=0; i<materials.Length; i++)
                    if (materials[i].name is not ("Line" or "Cord" or "Tar" or "Seam"))
                        indices.AddRange(source.GetTriangles(i));
                if (indices.Count == 0) return null;
                source = new Mesh { indexFormat = source.indexFormat, vertices = source.vertices, triangles = indices.ToArray() };
                solids.Add(source);
            }
            return source;
        }

        void Timber(MeshFilter part, int tier, Mesh source)
        {
            if (PlankDamage.Timber(part.name))
            {
                for (int i=tier*2; i<tier*2+2; i++)
                {
                    var panel = new GameObject($"Brig {i} {part.name}") { layer = ShipLayer(i) };
                    panel.transform.SetParent(part.transform, false);
                    var wood = panel.AddComponent<MeshCollider>();
                    wood.sharedMesh = source;
                    hull.Add(wood);
                    planks[i].Add(part,wood);
                }
                return;
            }
            part.gameObject.layer = SparLayer(tier);
            var collider = part.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = source;
            string name = part.name;
            if (name == Rudder.Part)
            {
                bearing[tier] = part.transform.position;
                part.gameObject.layer = RudderLayer(tier);
            }
            if (name.StartsWith("Rudder")) hull.Add(collider);
        }

        internal void Close()
        {
            ClearRelief();
            loader.Clear();
            FinishCooking();
            for(int i=0;i<Brigs.Length;i++) Retire(i);
            foreach (var panel in planks) panel.Close();
            foreach (var mesh in solids) Object.Destroy(mesh);
            JackalHull?.Close();
            foreach (var mesh in surfaces) Object.Destroy(mesh);
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        PatrolBrig Spawn(int index, int generation)
        {
            var brig = PatrolBrig.Fresh(generation);
            brig.Commission(index,Orders(index,generation));
            brig.Position = new Vector2(PatrolBrig.Anchor(index).x, 0);
            if (!Moored(index)) formation.Place(ref brig);
            return brig;
        }

        internal void Reset()
        {
            ClearRelief();
            JackalHull.Reset();
            pilot = new PatrolPilot();
            formation.Reset();
            waitingForHook=-1;
            underFire = false;
            for (int i = 0; i < Brigs.Length; i++)
            {
                copies[i]=default;
                hulls[i] = new HullDamage();
                Brigs[i] = Spawn(i, 0);
                Muster(i);
                Sync(i);
            }
        }

        void Recut(int index, int panel, PatrolBrig.Sail state)
        {
            var collider = sails[index,panel];
            var surface = surfaces[index,panel];
            collider.sharedMesh = null;
            cutter.Cut(Canvas(panel,index), state, surface);
            if (state.Health > 0) collider.sharedMesh = surface;
            history[index,panel] = state;
        }

        internal void Sync(int index)
        {
            if(Brigs[index].Plan!=null)
            {
                ref var ship=ref Brigs[index];
                for(int p=0;p<ship.SailCount;p++)
                {
                    var sheet=warshipCloth[index,p];
                    if(!sheet) continue;
                    bool live=ship.Supported(p) && ship.Cloth(p).Health>0;
                    if(sheet.enabled!=live) sheet.enabled=live;
                }
                return;
            }
            planks[index].Sync(Brigs[index],Timber(index));
            for (int panel = 0; panel < 6; panel++)
            {
                if (Canvas(panel,index)==null) continue;
                sails[index,panel].enabled=Brigs[index].Supported(panel);
                var state = Brigs[index].Cloth(panel);
                if (!history[index,panel].Matches(state)) Recut(index, panel, state);
            }
        }

        PatrolPilot pilot;
        internal bool Engaged => pilot.Engaged;
        // A disabled ship can still defend itself after the column sails on.
        internal bool EngagedAt(int slot) => Brigs[slot].MerchantCode!=0 ? Brigs[slot].Fleeing :
            Engaged || !Moored(slot) && Brigs[slot].Dismasted;
        internal bool Inspecting {get;private set;}
        bool underFire;

        // Only a committed shot counts. Aiming, debug forecasts and firing at
        // the practice ship with the patrol behind it must leave the watch alone.
        internal void AlertFromShot(Vector3 muzzle, Vector3 velocity)
        {
            if (mooredDrill) return;
            var origin = new Vector2(muzzle.x, muzzle.z);
            var direction = new Vector2(velocity.x, velocity.z).normalized;
            for (int i=1; i<Brigs.Length; i+=2)
            {
                var offset = Brigs[i].Position-origin;
                float along = Vector2.Dot(offset,direction);
                if (along>0 && (offset-direction*along).sqrMagnitude<=16*16 &&
                    Brigs[i].Afloat(Brigs[i].SampleTime) && ClearShot(origin,i,Brigs[i].SampleTime))
                    underFire=true;
            }
        }

        internal bool ClearShot(Vector2 player,int index,float time) =>
            ClearShot(Brigs[index].Position,player,index,time);

        internal bool ClearShot(Vector2 from,Vector2 to,int index,float time)
        {
            for (int i=0; i<Brigs.Length; i++)
                if (i!=index && !ClearBearing(from,to,Brigs[i],time)) return false;
            return true;
        }

        // The whole British fleet is friendly. Check the gun's actual bearing, including
        // muzzle motion and dispersion, up to the Jackal intercept. Never roll a shot
        // or change a reload just to find out whether an escort will cross the lane.
        internal bool ClearGunLane(int shooter, Vector3 muzzle, Vector3 velocity, float time, float flight)
        {
            var start = new Vector2(muzzle.x,muzzle.z);
            var speed = new Vector2(velocity.x,velocity.z);
            float spread = GunCycle.Speed * Mathf.Tan(GunCycle.SpreadDegrees * Mathf.Deg2Rad);
            for (int i=0; i<Brigs.Length; i++)
            {
                ref var ally = ref Brigs[i];
                if (i==shooter || time>=ally.FounderedAt+3) continue;
                // In the ally's frame, sweep the ball past the same waterline sections
                // as the lookout. Short segments follow turns and the ball's drag.
                var a = start;
                for (float t=0; t<flight;)
                {
                    float end = ally.Speed==0 ? flight : Mathf.Min(t+.5f,flight);
                    float travel = GunCycle.Travel(end);
                    var centre = ally.Centre(time+end);
                    var b = start + speed*travel - (new Vector2(centre.x,centre.z)-ally.Position);
                    float heading = ally.Heading + ally.TurnRate*((t+end)*.5f);
                    if (!ClearBearing(a,b,ally,time,Radius+spread*travel,heading)) return false;
                    a=b;
                    t=end;
                }
            }
            return true;
        }

        static bool ClearBearing(Vector2 a, Vector2 b, in PatrolBrig cover, float time,
            float margin=0, float? heading=null)
        {
            if (time >= cover.FounderedAt + 3) return true;
            var line = b - a;
            float lengthSquared = line.sqrMagnitude;
            var axis = PatrolBrig.Forward(heading ?? cover.Heading);
            foreach (var section in Sections(cover))
            {
                var offset = cover.Position + axis * section.x - a;
                float t = lengthSquared>0 ? Vector2.Dot(offset,line)/lengthSquared : 0;
                if (margin==0 && (t<=0 || t>=1)) continue;
                float radius = section.y + margin;
                if ((offset - line * Mathf.Clamp01(t)).sqrMagnitude < radius*radius)
                    return false;
            }
            return true;
        }

        internal void Apply(Contact hit, float normalPower = 0, int strength=PatrolBattery.Strength,
            float? impactTime=null)
        {
            ref var brig = ref Brigs[hit.Index];
            if (hit.Index%2 == 1 && brig.Afloat(hit.Time))
            {
                underFire=true;
                if(!hit.Blade) AlarmTrader(hit.Index,hit.Time);
            }
            if (hit.Kind == GunCycle.Impact.Character)
            {
                if (brig.Afloat(hit.Time))
                {
                    ref var sailor=ref Watch[hit.Index][(int)hit.Sailor];
                    sailor.Health.CannonHit(hit.Travel);
                    if(sailor.Health.Dead) LeaveStation(ref sailor);
                }
                return;
            }
            if(hit.Kind==GunCycle.Impact.Spar && brig.Afloat(hit.Time))
            {
                int slice=FleetWater.Navy(brig);
                int mast=MastState.Shaft(slice,hit.Mark.Point);
                if(mast<0 || !brig.Masts.Strike(mast,slice,hit.Mark.Point)) return;
                Hear(hit.Index,hit.Mark.Point,hit.Mark.Point,CrewReaction.Sound.Splinters);
                if(brig.Masts.Hits(mast)<4) return;
                for(int p=0;p<brig.SailCount;p++)
                    if(!brig.Supported(p)) repairs[hit.Index,p]=default;
                Sync(hit.Index);
                return;
            }
            if (hit.Kind == GunCycle.Impact.Wood)
            {
                if (!brig.Afloat(hit.Time) || hit.Blade) return;
                var point = hit.Mark.Point;
                Hear(hit.Index,point,point,CrewReaction.Sound.Splinters);
                var damage = hulls[hit.Index];
                // Scale the section lookup only. Measure wave contact at the
                // actual hole, including the long bow and stern on II and III.
                float length = brig.Plan?.length ?? (brig.HullIndex == 0 ? 21 : brig.HullIndex == 1 ? 26 : 30);
                int section = HullDamage.Zone(point.x,point.z*19/length);
                var n = hit.Mark.Normal;
                if(damage.Strike(++impactId,section,point.x,point.z,strength,
                    point.y,normalPower,hit.AboveSea,n.x,n.y,n.z,impactTime))
                    lastStrike[hit.Index]=JackalHull.Deck;
                brig.SampleHull(damage, hit.Time);
                brig.Scar(hit.Mark, hit.Time);
                if(brig.Plan==null) planks[hit.Index].Sync(brig,damage);
            }
            if (hit.Kind != GunCycle.Impact.Canvas || !brig.Afloat(hit.Time)) return;
            if(brig.Plan!=null)
            {
                var at=hit.Mark.Point;
                Tear(hit.Index,hit.Panel,default,hit.Time,TornCanvas.Pack(at));
                return;
            }

            // Sphere casts don't supply reliable texture coordinates. Find the
            // closest point on the cloth lattice only for a confirmed impact.
            var mesh = Surface(hit.Index, hit.Panel);
            mesh.GetVertices(points);
            mesh.GetUVs(0,uv);
            float best = float.PositiveInfinity;
            int closest = 0;
            for (int i = 0; i < points.Count; i++)
            {
                float d = (points[i] - hit.Mark.Point).sqrMagnitude;
                if (d < best) { best = d; closest = i; }
            }
            Tear(hit.Index,hit.Panel,uv[closest],hit.Time);
        }

        // Count the installed cannon targets, even when their colliders are
        // disabled. Only the classic brigs reserve panel 5 for a stowed sail.
        internal bool WorkingSail(int index,int panel) => Brigs[index].Plan==null
            ? panel<5 && Canvas(panel,index)!=null
            : panel<Brigs[index].SailCount && warshipCloth[index,panel]!=null;

        internal bool SailsDown(int index)
        {
            bool fitted=false;
            for(int p=0;p<Brigs[index].SailCount;p++)
            {
                if(!WorkingSail(index,p)) continue;
                if(Brigs[index].Supported(p) && Brigs[index].Cloth(p).Health>0) return false;
                fitted=true;
            }
            return fitted;
        }

        internal void Tear(int index,int panel,Vector2 uv,float time,uint point=0)
        {
            ref var ship=ref Brigs[index];
            var sail=ship.Cloth(panel);
            if(!ship.Afloat(time) || !ship.Supported(panel) || sail.Health==0) return;
            if(ship.Plan!=null && point==0)
                point=TornCanvas.Pack(new Vector3(0,uv.x*127.5f-12,uv.y*127.5f-64));
            if(point==0) sail.Tear(panel,uv);
            else sail.Tear(point);
            ship.SetCloth(panel,sail);
            if(sail.Health==0 && WorkingSail(index,panel))
                repairs[index,panel]=new SailRepair { ReadyAt=time+RepairDelaySeconds };
            Sync(index);
        }

        // The watch mends one sail at a time, oldest loss first. Waiting time
        // continues under grapple, but nobody works while defending the deck.
        internal void MendSails(int index,float now,float dt)
        {
            ref var ship=ref Brigs[index];
            if(ship.Boarded || !ship.Afloat(now)) return;
            int next=-1;
            for(int p=0;p<ship.SailCount;p++)
            {
                float ready=repairs[index,p].ReadyAt;
                if(ready>0 && ready<now && (next<0 || ready<repairs[index,next].ReadyAt)) next=p;
            }
            if(next<0) return;
            foreach(var hand in Watch[index])
            {
                if(hand.Health.Disabled) continue;
                ref var job=ref repairs[index,next];
                job.Work+=Mathf.Min(dt,now-job.ReadyAt);
                if(job.Work<JackalTarget.RepairSeconds) return;
                job=default;
                ship.SetCloth(next,default);
                Sync(index);
                return;
            }
        }

        // Coarse overlapping waterline sections for sliding past a mooring. Cannon
        // collision below uses the detailed mesh, never these navigation clearances.
        static readonly Vector2[] Jackal = {
            new(-8.8f, 1.95f), new(-6, 2.5f), new(-3, 2.84f), new(0, 2.9f),
            new(2.7f, 2.65f), new(5, 2.05f), new(6.9f, 1.35f), new(8, .6f)
        };
        static readonly Vector2[] Patrol = {
            new(-8.6f, 2.35f), new(-6, 2.83f), new(-3, 3.08f), new(0, 3.14f),
            new(3, 2.94f), new(5.5f, 2.5f), new(7.7f, 1.85f), new(9.6f, .97f)
        };
        static readonly Vector2[] Heavy = Scale(26f/21,1.26f), Naval = Scale(30f/21,1.4f);
        static Vector2[] Scale(float length,float beam) =>
            System.Array.ConvertAll(Patrol,s=>new Vector2(s.x*length,s.y*beam));
        internal static System.ReadOnlySpan<Vector2> Waterline(int tier) => tier==0 ? Patrol : tier==1 ? Heavy : Naval;

        // Measured waterline footprints, ordered in port/starboard pairs.
        internal static readonly (Vector2 at,float heading,Vector2[] shape)[] Displays=MakeDisplays();
        static (Vector2,float,Vector2[])[] MakeDisplays()
        {
            (float length,float beam)[] hulls={
                (21,6.16f),(21,4.82f),(26,7.76f),(24,6.67f),(30,8.573f),(29,7.84f),
                (33,8.54f),(32,8.64f),(36,9.86f),(36,10.19f),(40,10.44f),(38,11.21f),
                (44,11.68f),(44,13.63f),(48,13.26f),(48,14.12f),(53,15.33f),(53,15.96f)
            };
            var rows=new (Vector2,float,Vector2[])[hulls.Length];
            for(int i=0;i<rows.Length;i++)
            {
                int side=i%2==0 ? -1 : 1;
                // Fan out across the two flanks. Even the inshore ends leave
                // an inspection lane outside the entire patrol's sight circle.
                var p=new Vector2(side*(130+i/2*55),37+i/2*22);
                rows[i]=(p,-side*24,Scale(hulls[i].length/21,hulls[i].beam/6.16f));
            }
            return rows;
        }

        static void Slide(ref Vector2 position,Vector2 forward,System.ReadOnlySpan<Vector2> sections,in PatrolBrig obstacle,float time)
        {
            if(time>=obstacle.FounderedAt+3) return;
            Slide(ref position,forward,sections,obstacle.Position,obstacle.Heading,Sections(obstacle));
        }

        static void Slide(ref Vector2 position,Vector2 forward,System.ReadOnlySpan<Vector2> sections,Vector2 at,float heading,
            System.ReadOnlySpan<Vector2> otherHull)
        {
            if((position-at).sqrMagnitude>66*66) return;
            var axis=PatrolBrig.Forward(heading);
            foreach (var section in sections)
            foreach (var other in otherHull)
            {
                var d=position+forward*section.x-at-axis*other.x;
                float min = section.y + other.y;
                if (d.sqrMagnitude < min * min)
                    position += (d == Vector2.zero ? -forward : d.normalized) * (min - d.magnitude);
            }
        }

        readonly Formation formation = new();
        PirateHull lastHull;
        Vector2[] footprint=Jackal;
        internal static Vector2[] Shape(PirateHull hull) =>
            hull==null ? Jackal : Scale(hull.length/21,hull.beam/6.16f);

        internal static void Separate(ref Sailing.State ship,Vector2[] shape,Sailing.State other,Vector2[] obstacle)
        {
            Slide(ref ship.Position,PatrolBrig.Forward(ship.Heading),shape,other.Position,other.Heading,obstacle);
        }

        internal void Step(ref Sailing.State ship,float dt,PatrolBattery battery=null,PirateHull hull=null,bool displays=false)
        {
            for (int i = 0; i < Brigs.Length; i++)
            {
                if (!Brigs[i].Visible(ship.Seconds)) continue;
                var enemy=Threat(i);
                StepWatch(i,enemy && enemy!=JackalHull.Deck ? enemy.SailingSnapshot : ship,dt,battery);
                MendSails(i,ship.Seconds,dt);
                // A grapple holds the current waterline. Keep the holes for cast-off.
                if (Brigs[i].Boarded || !Brigs[i].Afloat(ship.Seconds) || hulls[i].Leaks == 0) continue;
                Ocean.Flood(hulls[i], Brigs[i].At(ship.Seconds), ship.Seconds, dt);
                Brigs[i].SampleHull(hulls[i], ship.Seconds);
                if(hulls[i].Lost) Victory(i,lastStrike[i]);
            }
            if(waitingForHook>=0 && (Brigs[waitingForHook].Boarded || underFire ||
                !Brigs[waitingForHook].Afloat(ship.Seconds) || (ship.Position-Brigs[waitingForHook].Position).sqrMagnitude>26*26))
                waitingForHook=-1;
            if (!mooredDrill && waitingForHook<0)
            {
                formation.Advance(this,pilot,ship,underFire,dt);
                SailTraders(ship,dt);
            }
            underFire = false;
            Navigate(ref ship,dt,hull,displays,true);
        }

        internal void Navigate(ref Sailing.State ship,float dt,PirateHull hull,bool displays=false,bool replace=false)
        {
            var before = ship.Position;
            var forward = PatrolBrig.Forward(ship.Heading);
            if (lastHull!=hull)
            {
                lastHull=hull;
                footprint=Shape(hull);
            }
            Inspecting=false;
            if(displays)
                foreach(var berth in Displays)
                {
                    if((ship.Position-berth.at).sqrMagnitude<90*90)Inspecting=true;
                    Slide(ref ship.Position,forward,footprint,berth.at,berth.heading,berth.shape);
                }
            for (int i=0; i<Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                if (replace && ship.Seconds >= brig.FounderedAt + PatrolBrig.ResetSeconds)
                {
                    var fresh = Spawn(i,brig.Generation+1);
                    bool clear = Vector2.Distance(ship.Position,fresh.Position)>32;
                    for (int j=0; j<Brigs.Length; j++)
                        if (j!=i && Brigs[j].Visible(ship.Seconds) &&
                            Vector2.Distance(Brigs[j].Position,fresh.Position)<34) clear=false;
                    if (!clear) continue;
                    fresh.SampleTime=ship.Seconds;
                    hulls[i] = new HullDamage();
                    brig=fresh;
                    Muster(i);
                    Sync(i);
                }
                if(!brig.Boarded) Slide(ref ship.Position, forward, footprint, brig, ship.Seconds);
            }
            ship.Slide = (ship.Position - before) / dt;
        }

        internal struct Contact
        {
            internal int Index, Panel;
            internal int Mast; // one-based, zero for other spars
            internal ulong Sailor;
            internal Vector3 Travel;
            internal bool Blade;
            internal GunCycle.Impact Kind;
            internal PatrolBrig.Mark Mark;
            internal float Time;
            internal Vector3 Point, Normal;
            internal float AboveSea => Point.y - Ocean.Level - Ocean.Rise(Point, Time);
        }

        static Vector3 Local(Pose pose, Vector3 point) => Quaternion.Inverse(pose.rotation) * (point - pose.position);

        // Intervals are at most 20 ms. Transform BOTH ends so a rolling rail can sweep into a ball.
        public void BreakStores(Vector3 a,Vector3 b,float start,float end)
        {
            for(int i=0;i<Brigs.Length;i++)
            {
                ref var brig=ref Brigs[i];
                var d=a-brig.Centre(start);
                if(d.x*d.x+d.z*d.z>52*52 || !brig.Visible(start)) continue;
                brig.BrokenStores=JackalHull.Cover.Smash(StorePlan.Navy(brig.Code),brig.BrokenStores,
                    Local(brig.At(start),a),Local(brig.At(end),b));
            }
        }

        // One synchronous gunnery pass may try several trajectories. Sailors
        // stay put during that pass, but hulls and crouches vary with time.
        // Live shots always use the uncached path.
        internal sealed class Preview : IShotTarget
        {
            readonly PatrolRange range;
            readonly Vector3[][] bodies = new Vector3[PatrolBrig.Count][];
            // Keep the full watch height as well as its footprint. A ball
            // sailing above the highest standing head cannot reach any sailor.
            readonly Vector3[] feetMin=new Vector3[PatrolBrig.Count], feetMax=new Vector3[PatrolBrig.Count];
            const int Slots=512;
            struct Sample { internal int Search; internal float Time; internal Pose Pose; }
            struct Frame
            {
                internal int Search;
                internal float Time;
                internal Pose Pose;
                internal PatrolBrig.Reserve Reserve;
                internal Quaternion Inverse;
                internal Vector3 Up;
                Vector3 point,local;
                bool cached;
                // Resolving reserve buoyancy consumes the support reference.
                internal bool HeightKnown => Reserve.Support==null;

                internal void Set(Pose pose)
                {
                    Pose=pose;
                    Inverse=Quaternion.Inverse(pose.rotation);
                    Up=Inverse*Vector3.up;
                    cached=false;
                }

                internal Vector3 Project(Vector3 world)
                {
                    // Consecutive segments share an endpoint, even on the
                    // rebound. A new ball can share the time but not the point.
                    if(cached && point.Equals(world))return local;
                    point=world;
                    cached=true;
                    return local=Inverse*(point-Pose.position);
                }

                internal Vector3 Afloat(Vector3 world)
                {
                    if(!HeightKnown)
                    {
                        float y=Reserve.Height(Pose,Time);
                        Reserve.Support=null;
                        if(Pose.position.y!=y)
                        {
                            Pose.position.y=y;
                            cached=false;
                        }
                    }
                    return Project(world);
                }
            }
            readonly Frame[][] samples=new Frame[PatrolBrig.Count][];
            readonly Bounds[] limits3D=new Bounds[PatrolBrig.Count];
            readonly Sample[][] lead=new Sample[PatrolBrig.Count][];
            int search;
            int sampled;

            internal Preview(PatrolRange range) => this.range=range;
            internal void Reset()
            {
                sampled=0;
                if(++search==int.MaxValue)
                {
                    System.Array.Clear(samples,0,samples.Length);
                    System.Array.Clear(lead,0,lead.Length);
                    search=1;
                }
            }

            ref Frame Read(int slot,float time)
            {
                // Share one exact attitude between screening and contact,
                // including the end of one segment and start of the next.
                // Defer the lower gunport samples until a shot gets close.
                var row=samples[slot]??=new Frame[Slots];
                ref var s=ref row[(int)(time*250f+.5f) & (Slots-1)];
                if(s.Search!=search || s.Time!=time)
                {
                    var pose=range.Brigs[slot].Attitude(time,out s.Reserve);
                    s.Set(pose);
                    s.Time=time;
                    s.Search=search;
                }
                return ref s;
            }
            internal Vector3 Local(int slot,float time,Vector3 point) => Read(slot,time).Afloat(point);

            // A single watch can try thousands of slightly different flight
            // times. Share a finely sampled track for provisional sighting
            // only. The preview sweep and the live ball both use exact poses.
            const int SamplesPerSecond=16;
            internal Pose Lead(int slot,float time)
            {
                float phase=time*SamplesPerSecond;
                int step=Mathf.FloorToInt(phase);
                var a=Knot(slot,step);
                float t=phase-step;
                if(t==0) return a;
                var b=Knot(slot,step+1);
                return new Pose(Vector3.LerpUnclamped(a.position,b.position,t),
                    Quaternion.LerpUnclamped(a.rotation,b.rotation,t));
            }

            Pose Knot(int slot,int step)
            {
                var row=lead[slot]??=new Sample[Slots];
                ref var s=ref row[step & (Slots-1)];
                float time=step*(1f/SamplesPerSecond);
                if(s.Search!=search || s.Time!=time)
                    s=new Sample { Pose=range.Brigs[slot].At(time), Time=time, Search=search };
                return s.Pose;
            }

            // The last endpoint of one sweep starts the next. Reuse the
            // projection when its reserve is known. An uncorrected endpoint
            // can only be too high, by a vertical translation in world space.
            internal bool Segment(int slot,Vector3 a,Vector3 b,float start,float end,out Vector3 u,out Vector3 v)
            {
                ref var first=ref Read(slot,start);
                var up=first.Up;
                bool startKnown=first.HeightKnown;
                u=first.Project(a);
                ref var last=ref Read(slot,end);
                v=last.Project(b);
                if(range.Ships[slot]!=null && range.Brigs[slot].Plan!=null)
                {
                    Gather(slot);
                    var bounds=limits3D[slot];
                    var min=bounds.min;
                    var max=bounds.max;
                    if(startKnown && last.HeightKnown)
                    {
                        // The volume includes the crew's feet. Leave room for
                        // a standing head before rejecting a shot overhead.
                        if(Mathf.Max(u.y,v.y)<min.y || Mathf.Min(u.y,v.y)>max.y+CharacterBody.Height ||
                           Mathf.Max(u.x,v.x)<min.x || Mathf.Min(u.x,v.x)>max.x ||
                           Mathf.Max(u.z,v.z)<min.z || Mathf.Min(u.z,v.z)>max.z)return false;
                        return true;
                    }
                    var other=last.Up;
                    if(up.y>=.5f && other.y>=.5f)
                    {
                        float drop=Mathf.Max(u.y,v.y)-min.y;
                        if(drop<0) return false;
                        float x=drop*Mathf.Max(Mathf.Abs(up.x/up.y),Mathf.Abs(other.x/other.y));
                        if(Mathf.Min(u.x,v.x)>max.x+x || Mathf.Max(u.x,v.x)<min.x-x) return false;
                        float z=drop*Mathf.Max(Mathf.Abs(up.z/up.y),Mathf.Abs(other.z/other.y));
                        if(Mathf.Min(u.z,v.z)>max.z+z || Mathf.Max(u.z,v.z)<min.z-z) return false;
                    }
                }
                // On a shortened leg both endpoints can map to the same
                // cache slot. Finish the end before revisiting the start.
                if(!last.HeightKnown)v=last.Afloat(b);
                if(!startKnown)u=Local(slot,start,a);
                return true;
            }

            void Gather(int slot)
            {
                if((sampled & (1<<slot))==0)
                {
                    var volume=new Bounds();
                    if(range.Ships[slot]!=null)
                        foreach(var probe in range.Ships[slot].Probes)
                            if(probe) volume.Encapsulate(probe.bounds);
                    var watch=range.Watch[slot];
                    if(bodies[slot]==null || bodies[slot].Length<watch.Length)
                        bodies[slot]=new Vector3[watch.Length];
                    var lo=Vector3.positiveInfinity;
                    var hi=Vector3.negativeInfinity;
                    for(int j=0;j<watch.Length;j++)
                    {
                        if(!watch[j].Combatant)continue;
                        var feet=bodies[slot][j]=range.BodyAt(watch[j]);
                        volume.Encapsulate(feet);
                        lo=Vector3.Min(lo,feet);
                        hi=Vector3.Max(hi,feet);
                    }
                    volume.Expand(2*(CharacterBody.Radius+Radius+.05f));
                    limits3D[slot]=volume;
                    feetMin[slot]=lo;
                    feetMax[slot]=hi+Vector3.up*CharacterBody.Height;
                    sampled|=1<<slot;
                }
            }

            internal Vector3[] Bodies(int slot,Vector3 from,float reach)
            {
                Gather(slot);
                // A trial enters the hull's broad phase well before it gets
                // anywhere near a sailor. Use the same reach as the narrow test.
                var lo=feetMin[slot];
                var hi=feetMax[slot];
                if(lo.x-from.x>reach || from.x-hi.x>reach || lo.z-from.z>reach || from.z-hi.z>reach ||
                    lo.y-from.y>reach || from.y-hi.y>reach)
                    return System.Array.Empty<Vector3>();
                return bodies[slot];
            }

            public bool Sweep(Vector3 a,Vector3 b,float start,float end,out Contact contact) =>
                range.Sweep(a,b,start,end,out contact,this);
        }

        Preview preview;
        internal Preview PreviewShot()
        {
            preview??=new Preview(this);
            preview.Reset();
            return preview;
        }

        public bool Sweep(Vector3 a, Vector3 b, float start, float end, out Contact contact) =>
            Sweep(a,b,start,end,out contact,null);

        bool Sweep(Vector3 a,Vector3 b,float start,float end,out Contact contact,Preview trial)
        {
            contact = default;
            for (int i = 0; i < Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                // Bound the ship's travel since the replicated sample
                // before evaluating the curved track or looking up the plan.
                float reachXZ=52.01f+Mathf.Abs(brig.Speed*(Mathf.Min(start,brig.FounderedAt)-brig.SampleTime));
                if(Mathf.Abs(a.x-brig.Position.x)>reachXZ || Mathf.Abs(a.z-brig.Position.y)>reachXZ) continue;
                Vector3 d = a - brig.Centre(start);
                if (d.x*d.x + d.z*d.z > (brig.Plan!=null ? 52*52 : 29*29) || !brig.Visible(start)) continue;
                Vector3 from,to;
                if(trial==null)
                {
                    from=Local(brig.At(start),a);
                    to=Local(brig.At(end),b);
                }
                else if(!trial.Segment(i,a,b,start,end,out from,out to))continue;
                var delta = to - from;
                float distance = delta.magnitude;
                if (distance < .00001f) continue;
                var direction = delta / distance;
                RaycastHit hit=default;
                bool found=(trial==null || Possible(i,from,to)) && ShipTrace(i,from,direction,distance,Radius,out hit);
                // Both brigs share a stationary collision model. Transform the
                // sweep near the stern into this vessel's blade frame only.
                var bearing = RudderBearing(i);
                bool blade = false;
                if (brig.Plan==null && (from - bearing).sqrMagnitude < 16)
                {
                    var rotation = Rudder.Deflection(brig.Helm,true);
                    var inverse = Quaternion.Inverse(rotation);
                    if (geometry.SphereCast(bearing + inverse * (from - bearing), Radius, inverse * direction,
                        out var rudder, found ? hit.distance : distance, 1 << RudderLayer(i/2), QueryTriggerInteraction.Ignore))
                    {
                        hit = rudder;
                        hit.point = bearing + rotation * (rudder.point - bearing);
                        hit.normal = rotation * rudder.normal;
                        blade = true;
                    }
                }
                if (brig.Afloat(start) && (brig.Plan!=null || from.y+Mathf.Max(0,delta.y) > -Radius &&
                    from.y+Mathf.Min(0,delta.y) < 1.1f+CharacterBody.Height+Radius))
                {
                    var shot = new CharacterSweep(from,delta,found || blade ? hit.distance : float.PositiveInfinity);
                    var watch = Watch[i];
                    // A segment cannot reach farther than its length plus both
                    // radii. Keep an extra centimetre for grazing contacts.
                    float reach=distance+CharacterBody.Radius+Radius+.01f;
                    var bodies=trial?.Bodies(i,from,reach);
                    int count=bodies==null ? watch.Length : Mathf.Min(watch.Length,bodies.Length);
                    for (int j=0; j<count; j++)
                    {
                        if(!watch[j].Combatant) continue;
                        var feet=bodies==null ? BodyAt(watch[j]) : bodies[j];
                        if(Mathf.Abs(from.x-feet.x)>reach || Mathf.Abs(from.z-feet.z)>reach) continue;
                        shot.Test((ulong)j,feet,Boarding.KneeDrop*watch[j].Crouch(start));
                    }
                    if (shot.Found)
                    {
                        float time = Mathf.Lerp(start,end,shot.Fraction);
                        contact = shot.Contact(brig.At(time),time,i);
                        return true;
                    }
                }
                if (!found && !blade) continue;
                float t = Mathf.Lerp(start, end, hit.distance / distance);
                if (!brig.Visible(t)) continue;
                var pose = brig.At(t);
                bool canvas = panels.TryGetValue(hit.collider, out int panel);
                contact = new Contact {
                    Panel = panel, Blade = blade, Kind = canvas ? GunCycle.Impact.Canvas :
                        hull.Contains(hit.collider) ? GunCycle.Impact.Wood : GunCycle.Impact.Spar,
                    Index = i, Time = t,
                    Mark = new PatrolBrig.Mark { Point = hit.point, Normal = hit.normal },
                    Point = pose.position + pose.rotation * hit.point,
                    Normal = pose.rotation * hit.normal
                };
                return true;
            }
            return false;
        }
    }
}
