using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // Keep the query mesh at deck origin, like the British targets. Sweep both
    // ends in their own deck frames so the hull can roll into a passing shot.
    internal sealed class JackalTarget : ILiveShotTarget, ICanvasGaps
    {
        const int Planks = 11, Spars = 12, Fittings = 14;
        internal const int Cloth = 13;
        internal const int PistolMask = (1<<Planks)|(1<<Spars)|(1<<Cloth)|(1<<Fittings);
        readonly PhysicsScene geometry;
        internal DeckSession Deck;
        internal static bool IsTimber(Collider c)=>c.gameObject.layer==Planks;
        internal bool SparSurface(Vector3 from,Vector3 direction,out RaycastHit hit) =>
            geometry.Raycast(from,direction,out hit,.56f,1<<Spars,QueryTriggerInteraction.Ignore);

        internal bool HullCover(Vector3 eye,Vector3 aim,out RaycastHit hit,float reach) =>
            TimberTrace.Trace(geometry,PistolMask,eye,aim,reach,0,Deck?.Hull,null,null,out hit,this);

        bool ICanvasGaps.OpenSheet(int slot,Collider face,Vector3 p,float radius)
        {
            if(face==jackalMast && Masts.Broken)
                return p.y>Masts.Height(0,FleetSpars.On(Slice)[0].Head.y);
            if(Outfit==null || hoist<0 || face.gameObject.layer!=Cloth) return false;
            foreach(var panel in fittedCloth)
            {
                if(panel.cloth!=face) continue;
                var sheet=Outfit.Damage[panel.index];
                int count=sheet.Hits;
                if(count==0) return false;
                Vector3 at=panel.reef.Rest(face.transform.InverseTransformPoint(p));
                for(int i=0;i<count;i++)
                    if(TornCanvas.Clear(at,TornCanvas.Point(sheet.Wound(i)),TornCanvas.Pirate,radius/panel.reef.Scale(hoist))) return true;
                break;
            }
            return false;
        }
        internal delegate void CrewQuery(ref CharacterSweep shot);
        internal CrewQuery CheckCrew;
        readonly Transform[] folds = new Transform[2];
        Ocean.Frame previous, current;
        float hoist=-1;
        readonly PatrolCanvas[] cloth = new PatrolCanvas[2];
        readonly PatrolCanvas.Cutter cutter = new();
        readonly MeshCollider[] sails = new MeshCollider[2];
        readonly SailReef[] reefs = new SailReef[2];
        internal SailReef Reef(int i)=>reefs[i];
        internal Transform Fold(int i)=>folds[i];
        readonly PatrolBrig.Sail[] damage = new PatrolBrig.Sail[2];
        readonly Mesh[] surfaces = { new Mesh(),new Mesh() };
        readonly System.Collections.Generic.List<Vector3> vertices = new();
        readonly System.Collections.Generic.List<Vector2> tex = new();
        internal Mesh Surface(int i) => surfaces[i];
        internal PatrolBrig.Sail State(int i) => Outfit?.Damage[i] ?? damage[i];
        GameObject jackal, fitted;
        internal Collider Skin {get;private set;}
        readonly List<(MeshCollider cloth,int index,SailReef reef)> fittedCloth=new();
        internal int Panels=>Outfit==null ? sails.Length : fittedCloth.Count;
        internal (MeshCollider,SailReef) Panel(int i)=>Outfit==null
            ? (sails[i],reefs[i]) : (fittedCloth[i].cloth,fittedCloth[i].reef);
        internal float PanelScale=>hoist;
        void ReleaseCloth()
        {
            foreach(var panel in fittedCloth)
                if(panel.cloth) Object.Destroy(panel.cloth.sharedMesh);
            fittedCloth.Clear();
        }
        internal FleetFit Outfit { get; private set; }
        uint jackalStores;
        MastState jackalMasts;
        internal MastState Masts
        {
            get => Outfit?.Masts ?? jackalMasts;
            set
            {
                if(Masts.Matches(value)) return;
                if(Outfit==null) jackalMasts=value;
                else Outfit.Masts=value;
                AlignRig();
            }
        }
        readonly List<(Transform part,Pose rest)> spars=new();
        Collider jackalMast;
        void AlignRig()
        {
            var state=Masts;
            void Set(Transform part,Vector3 origin,Quaternion rotation,int index)
            {
                var turn=Quaternion.AngleAxis(state.Lean(index),Vector3.back);
                var hinge=Vector3.up*MastState.Hinge;
                part.SetPositionAndRotation(hinge+turn*(origin-hinge),turn*rotation);
            }
            if(Outfit==null)
            {
                foreach(var (part,rest) in spars)
                {
                    var face=part.GetComponent<Collider>();
                    face.enabled=!state.Broken || face==jackalMast;
                    Set(part,rest.position,rest.rotation,0);
                }
                foreach(var sail in sails) sail.enabled=!state.Broken;
                for(int i=0;i<folds.Length;i++) Set(folds[i],reefs[i].Anchor,reefs[i].Rotation,0);
            }
            else foreach(var (cloth,index,reef) in fittedCloth)
            {
                cloth.enabled=Health(index)>0;
                Set(cloth.transform,reef.Anchor,reef.Rotation,MastFor(index));
            }
            Physics.SyncTransforms();
        }
        internal int Slice => FleetWater.Player(Outfit?.Hull.tier ?? 1);
        internal void HitMast(PatrolRange.Contact hit)
        {
            if(hit.Kind!=GunCycle.Impact.Spar || Deck!=null && Deck.Hull.Lost) return;
            int index=hit.Mast-1;
            if(index<0) return;
            var state=Masts;
            if(!state.Strike(index,Slice,hit.Mark.Point)) return;
            Masts=state;
            if(job==index+1 || job<0 && MastFor(-job-1)==index) Progress=0;
        }
        internal uint BrokenStores
        {
            get => Outfit?.BrokenStores ?? jackalStores;
            set
            {
                if(Outfit==null) jackalStores=value;
                else Outfit.BrokenStores=value;
            }
        }
        internal StorePlan Stores => StorePlan.Pirate(Outfit?.Hull.tier ?? 1);
        internal bool Fitted(int i) => Outfit==null ? folds[i].gameObject.activeSelf : Outfit.Sail(Outfit.Plan.Group(i))!=Part.Empty;
        internal int MastFor(int i) => Outfit?.Plan.Mast(i) ?? 0;

        internal void Change(FleetFit fit,DockModel model)
        {
            ReleaseCloth();
            hoist=-1;
            if(fitted)
            {
                fitted.SetActive(false);
                Object.Destroy(fitted);
            }
            Skin=null;
            Outfit=fit;
            job=0;
            Progress=0;
            jackal.SetActive(fit==null);
            if(fit!=null)
            {
                fitted=new GameObject("Fitted hull target");
                SceneManager.MoveGameObjectToScene(fitted,jackal.scene);
                MeshCollider Surface(Mesh mesh,int layer)
                {
                    var piece=new GameObject(mesh.name) {layer=layer};
                    piece.transform.SetParent(fitted.transform,false);
                    var collider=piece.AddComponent<MeshCollider>();
                    collider.sharedMesh=mesh;
                    return collider;
                }
                Skin=Surface(model.Probes[0],Planks);
                Surface(model.Probes[1],Fittings);
                // Split the two fitting groups at the original panel boundaries.
                // Transform the colliders instead of cooking them every frame.
                for(int i=0;i<2;i++)
                {
                    var source=model.Probes[i+2];
                    var points=source.vertices;
                    var indices=source.triangles;
                    int start=0;
                    for(int index=0;index<model.Rig.Sails.Count;index++)
                    {
                        var panel=model.Rig.Sails[index];
                        if(panel.group!=i) continue;
                        var cloth=new Mesh {name=source.name+" sail "+start,indexFormat=source.indexFormat};
                        int lo=int.MaxValue,hi=0;
                        for(int j=start;j<start+panel.indices;j++){
                            lo=Mathf.Min(lo,indices[j]);hi=Mathf.Max(hi,indices[j]);
                        }
                        var local=panel.reef.ToLocal;
                        for(int j=lo;j<=hi;j++)
                        {
                            points[j].y=points[j].y*panel.scale+panel.offset;
                            points[j]=local.MultiplyPoint3x4(points[j]);
                        }
                        cloth.SetVertices(points,lo,hi-lo+1);
                        for(int j=start;j<start+panel.indices;j++) indices[j]-=lo;
                        cloth.SetTriangles(indices,start,panel.indices,0);
                        var collider=Surface(cloth,Cloth);
                        collider.transform.SetLocalPositionAndRotation(panel.reef.Anchor,panel.reef.Rotation);
                        fittedCloth.Add((collider,index,panel.reef));
                        start+=panel.indices;
                    }
                    if(start!=indices.Length) throw new System.InvalidOperationException("Sail bindings");
                }
                fittedCloth.Sort((a,b)=>a.index.CompareTo(b.index));
                if(Panels!=fit.Plan.Count) throw new System.InvalidOperationException("Sail plan");
            }
            AlignRig();
        }
        internal void UpdateCanvas()
        {
            foreach(var p in fittedCloth) p.cloth.enabled=Health(p.index)>0;
        }
        internal int ReachableMasts(Vector3 p)
        {
            if(Outfit==null) return Near(p) ? 1 : 0;
            if(p.y<0) return 0;
            int mask=0;
            var lines=FleetSpars.On(Slice);
            for(int i=0;i<lines.Length;i++)
            {
                float dz=p.z-lines[i].Foot.z;
                if(p.x*p.x+dz*dz<6.25f) mask|=1<<i;
            }
            return mask;
        }

        internal bool NearMast(Vector3 p) => ReachableMasts(p)!=0;
        internal int Health(int i) => Fitted(i) && Masts.Hits(MastFor(i))<4 ? State(i).Health : 0;
        internal float Drive
        {
            get
            {
                if(Outfit!=null) return Outfit.Drive;
                float speed=.005f*(Health(0)+Health(1))*Masts.Power(0);
                return Fitted(0) || Fitted(1) ? Mathf.Max(FleetFit.EmergencyDrive,speed) : 0;
            }
        }
        internal float Progress;
        internal bool CanvasDamage
        {
            get
            {
                for(int i=0;i<Panels;i++) if(Fitted(i) && Health(i)<100) return true;
                return false;
            }
        }
        internal bool Damaged => Masts.Damaged || CanvasDamage;
        internal static bool Near(Vector3 p) => Mathf.Abs(p.y)<.03f && p.sqrMagnitude<2.5f*2.5f;

        internal int BrokenAt(int reachable)
        {
            for(int i=0;i<3;i++)
                if((reachable & (1<<i))!=0 && Masts.Hits(i)>0) return i;
            return -1;
        }

        internal int SailAt(int reachable)
        {
            for(int i=0;i<Panels;i++)
            {
                int mast=MastFor(i);
                if((reachable & (1<<mast))!=0 && Masts.Hits(mast)==0 && Fitted(i) && State(i).Hits>0) return i;
            }
            return -1;
        }

        // A dropped sail has no health or collision. Keep its old tear pattern
        // on the falling model until the crew fits the first new section.
        void Strip(int mast)
        {
            for(int i=0;i<Panels;i++)
            {
                if(MastFor(i)!=mast) continue;
                var sail=State(i);
                while(sail.Hits<4)
                    if(Outfit==null) sail.Tear(i==0 ? 3 : 0,new Vector2(.5f,.5f));
                    else sail.Tear(TornCanvas.Pack(fittedCloth[i].reef.Anchor));
                Sync(i,sail);
            }
        }

        internal const float RepairSeconds=4, RebuildSeconds=6;
        internal int PlankCost(int mast) => Masts.Hits(mast)==4 ? 2 : 1;
        int job;
        // One shared action per tick. Only a completed stage spends supplies.
        internal void Repair(Inventory stores,bool working,float dt,int reachable=7)
        {
            if(!working) { Progress=0; return; }
            int mast=BrokenAt(reachable);
            int panel=mast<0 ? SailAt(reachable) : -1;
            int next=mast>=0 ? mast+1 : -panel-1;
            var part=mast>=0 ? Item.Planks : Item.Linen;
            int cost=mast>=0 ? PlankCost(mast) : 1;
            if(next!=job) Progress=0;
            job=next;
            if(job==0 || stores.SupplyCount(part)<cost) { Progress=0; return; }
            Progress+=dt/(cost==2 ? RebuildSeconds : RepairSeconds);
            if(Progress<.999999f) return;
            Progress=0;
            for(int i=0;i<cost;i++) stores.SpendSupply(part);
            if(mast<0) { Sync(panel,default); return; }
            var state=Masts;
            if(cost==2 && state.Stage(mast)==0) Strip(mast);
            state.Mend(mast);
            Masts=state;
        }

        internal void Sync(int i,PatrolBrig.Sail state)
        {
            if(Outfit!=null)
            {
                Outfit.Damage[i]=state;
                UpdateCanvas();
                return;
            }
            if (sails[i].sharedMesh && damage[i].Matches(state)) return;
            if (state.Health==0 && damage[i].Matches(state)) return;
            damage[i]=state;
            sails[i].sharedMesh=null;
            cutter.Cut(cloth[i],state,surfaces[i],reefs[i].ToLocal);
            if (state.Health>0) sails[i].sharedMesh=surfaces[i];
        }

        internal void Tear(PatrolRange.Contact hit)
        {
            int i=hit.Panel;
            if (Health(i)==0) return;
            var p=hit.Mark.Point;
            if(Outfit!=null)
            {
                Outfit.Damage[i].Tear(TornCanvas.Pack(p));
                UpdateCanvas();
                return;
            }
            p=folds[i].InverseTransformPoint(p);
            surfaces[i].GetVertices(vertices);
            surfaces[i].GetUVs(0,tex);
            int near=0;
            for(int j=1;j<vertices.Count;j++)
                if ((vertices[j]-p).sqrMagnitude<(vertices[near]-p).sqrMagnitude) near=j;
            var state=damage[i];
            state.Tear(i==0 ? 3 : 0,tex[near]);
            Sync(i,state);
        }

        internal void Reset()
        {
            job=0;
            Progress=0;
            if(Outfit!=null) Change(null,null);
            jackalStores=0;
            Masts=default;
            Fit(new Refit());
            Sync(0,default);
            Sync(1,default);
        }

        internal void Close()
        {
            ReleaseCloth();
            Cover.Close();
            foreach(var mesh in surfaces) Object.Destroy(mesh);
        }

        internal readonly StoreCover Cover;

        internal JackalTarget(Scene scene)
        {
            Cover=new StoreCover(scene);
            geometry = scene.GetPhysicsScene();
            var root = ShipFittings.Jackal();
            jackal=root.gameObject;
            SceneManager.MoveGameObjectToScene(root.gameObject,scene);
            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = part.GetComponent<Renderer>();
                renderer.enabled = false;
                string name = part.name;
                int sail = System.Array.IndexOf(ShipFittings.Sails,name);
                if (sail >= 0)
                {
                    cloth[sail]=new PatrolCanvas(part,sail==0 ? 3 : 0);
                    var reef=reefs[sail]=SailReef.Jackal(cloth[sail],sail);
                    var fold=folds[sail]=reef.Mount(name+" query",root);
                    fold.gameObject.layer=Cloth;
                    sails[sail]=fold.gameObject.AddComponent<MeshCollider>();
                    Sync(sail,default);
                    continue;
                }
                else if (PlankDamage.Timber(name)) part.gameObject.layer = Planks;
                else if (name is "Mast" or "Boom" or "Gaff" or "Bowsprit" or "Helm - open framing")
                    part.gameObject.layer = Spars;
                else if(name is "Sea chest" || name.Contains("deck") || name.Contains("rail") ||
                    name.Contains("barrel") && !name.EndsWith("barrel pitch") || name.Contains("stair"))
                    part.gameObject.layer=Fittings;
                else continue;
                var face=part.gameObject.AddComponent<MeshCollider>();
                face.sharedMesh=part.sharedMesh;
                if(name=="Mast") jackalMast=face;
                if(name is "Mast" or "Boom" or "Gaff")
                    spars.Add((part.transform,new Pose(part.transform.position,part.transform.rotation)));
            }
        }

        internal void Fit(Refit plan)
        {
            for (int i=0; i<folds.Length; i++)
                folds[i].gameObject.SetActive(plan[(Berth)i] != Part.Empty);
            hoist = -1;
        }

        internal void Move(Ocean.Frame before, Ocean.Frame after, float canvas)
        {
            previous = before;
            current = after;
            float height = ShipFittings.Hoist(canvas);
            if (hoist == height) return;
            hoist = height;
            if(Outfit==null)
                for(int i=0;i<folds.Length;i++) reefs[i].Set(folds[i],height);
            else foreach(var p in fittedCloth) p.reef.Set(p.cloth.transform,height);
            Physics.SyncTransforms();
        }

        // A network snapshot or a delayed effect can arrive outside the last
        // physics step. The presented ship is the safe fallback in that case.
        internal Pose ImpactPose(float time, Ocean.Frame sea) =>
            current.Time>0 && previous.Time<=time && time<=current.Time
                ? At(time) : new Pose(sea.Origin,sea.Rotation);

        Pose At(float time)
        {
            float t = Mathf.InverseLerp(previous.Time,current.Time,time);
            return new Pose(Vector3.Lerp(previous.Origin,current.Origin,t),
                Quaternion.Slerp(previous.Rotation,current.Rotation,t));
        }

        static Vector3 Local(Pose pose, Vector3 world) => Quaternion.Inverse(pose.rotation)*(world-pose.position);

        public void BreakStores(Vector3 a,Vector3 b,float start,float end)
        {
            BrokenStores=Cover.Smash(Stores,BrokenStores,Local(At(start),a),Local(At(end),b));
        }

        // The fitted ships have deck-height cover meshes. Check their
        // visible masts independently, without adding any physics layers.
        // The two turned sections overlap by .886 m at each trestletree.
        int SweepMasts(Vector3 a,Vector3 b,ref RaycastHit hit,bool found,out Vector3 rest)
        {
            rest=default;
            var state=Masts;
            float right=state.Damaged ? 8 : .5f;
            if(Outfit==null || a.y<.25f && b.y<.25f ||
                a.x>right && b.x>right || a.x<-.5f && b.x<-.5f) return 0;
            float distance=(b-a).magnitude;
            float first=found ? hit.distance/distance : 1;
            int struck=0;
            RaycastHit closest=default;
            Vector3 original=default;
            var lines=FleetSpars.On(Slice);
            for(int i=0;i<lines.Length;i++)
            {
                var mast=lines[i];
                var wood=mast.Head-mast.Foot;
                var hinge=mast.Foot+wood*(MastState.Hinge/wood.y);
                var turn=Quaternion.AngleAxis(state.Lean(i),Vector3.back);
                var inverse=Quaternion.Inverse(turn);
                bool tilted=state.Hits(i)>0;
                float length=wood.magnitude;
                var axis=wood/length;
                float join=mast.Join/axis.y;
                float foot=mast.Radius;
                float split=MastState.Hinge/axis.y;
                float widthAtSplit=Mathf.Lerp(foot,foot*.707f,split/join);
                if(state.Hits(i)==4)
                {
                    Taper(0,state.Height(i,mast.Head.y)/axis.y,foot,widthAtSplit,true);
                    continue;
                }
                if(tilted) Taper(0,split,foot,widthAtSplit,true);
                Taper(tilted ? split : 0,join,tilted ? widthAtSplit : foot,foot*.707f);
                Taper(join-.886f/axis.y,length,foot*.73f,.077f);

                void Taper(float lo,float hi,float lower,float upper,bool fixedFoot=false)
                {
                    bool rotated=tilted && !fixedFoot;
                    var origin=rotated ? hinge+inverse*(a-hinge) : a;
                    var motion=rotated ? inverse*(b-a) : b-a;
                    float rise=Vector3.Dot(axis,motion);
                    float h=Vector3.Dot(origin-mast.Foot,axis);
                    var begin=origin-mast.Foot-h*axis;
                    var delta=motion-rise*axis;
                    if(Mathf.Max(h,h+rise)<lo || Mathf.Min(h,h+rise)>hi)return;
                    // Solve |begin + t delta| = radius(h + t rise) + ball.
                    float slope=(upper-lower)/(hi-lo);
                    float r=lower+(h-lo)*slope+PatrolRange.Radius;
                    float rate=rise*slope;
                    float cc=begin.sqrMagnitude-r*r;
                    float bb=Vector3.Dot(begin,delta)-r*rate;
                    float aa=delta.sqrMagnitude-rate*rate;
                    float disc=bb*bb-aa*cc;
                    if(cc<=0 || disc<0)return;
                    float divide=Mathf.Sqrt(disc)-bb;
                    if(divide<=0 || cc>divide*first)return;
                    float t=cc/divide;
                    float along=h+rise*t;
                    if(along<lo || along>hi)return;
                    var radial=(begin+t*delta).normalized;
                    float width=r+t*rate-PatrolRange.Radius;
                    var p=mast.Foot+along*axis+width*radial;
                    if(p.y<.25f)return;
                    first=t;
                    struck=i+1;
                    var normal=(radial-slope*axis).normalized;
                    // Preserve the surface contact before rotating the upper
                    // spar. A low shot on the fixed foot already hits at rest.
                    original=p;
                    closest.point=fixedFoot ? p : hinge+turn*(p-hinge);
                    closest.normal=fixedFoot ? normal : turn*normal;
                    closest.distance=t*distance;
                }
            }
            if(struck!=0) hit=closest;
            rest=original;
            return struck;
        }

        public bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact contact)
        {
            contact = default;
            var from = Local(At(start),a);
            var delta = Local(At(end),b)-from;
            float length = delta.magnitude;
            if (length < .00001f) return false;
            bool found=TimberTrace.Trace(geometry,(1<<Planks)|(1<<Cloth)|(1<<Spars),from,
                delta/length,length,PatrolRange.Radius,Deck?.Hull,null,null,out var hit,this);
            int mast=SweepMasts(from,from+delta,ref hit,found,out var rest);
            found |= mast!=0;
            var shot = new CharacterSweep(from,delta,found ? hit.distance : float.PositiveInfinity);
            CheckCrew?.Invoke(ref shot);
            if (shot.Found)
            {
                float when = Mathf.Lerp(start,end,shot.Fraction);
                contact = shot.Contact(At(when),when);
                return true;
            }
            if (!found) return false;
            float time = Mathf.Lerp(start,end,hit.distance/length);
            var pose = At(time);
            int layer = mast>0 ? Spars : hit.collider.gameObject.layer;
            contact = new PatrolRange.Contact {
                Mast = mast>0 ? mast : hit.collider==jackalMast ? 1 : 0,
                Panel = hit.collider==sails[1] ? 1 : 0,
                Kind = layer == Planks ? GunCycle.Impact.Wood :
                    layer == Cloth ? GunCycle.Impact.Canvas : GunCycle.Impact.Spar,
                Mark = new PatrolBrig.Mark { Point=hit.point, Normal=hit.normal },
                Time=time, Point=pose.position+pose.rotation*hit.point, Normal=pose.rotation*hit.normal
            };
            if(mast>0) contact.Mark.Point=rest;
            else if(hit.collider==jackalMast)
            {
                // The Jackal uses a single rigid collider, including its heel.
                // Undo exactly the rotation applied by AlignRig on both ends.
                var hinge=Vector3.up*MastState.Hinge;
                var inverse=Quaternion.AngleAxis(Masts.Lean(0),Vector3.forward);
                contact.Mark.Point=hinge+inverse*(hit.point-hinge);
            }
            else if(layer==Cloth && Outfit!=null)
                foreach(var panel in fittedCloth)
                    if(panel.cloth==hit.collider)
                    {
                        contact.Panel=panel.index;
                        contact.Mark.Point=panel.reef.Rest(hit.transform.InverseTransformPoint(hit.point));
                        break;
                    }
            return true;
        }
    }
}
