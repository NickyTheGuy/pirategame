using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // Both brigs share a single stationary copy of the actual FBX in its own physics scene.
    // Move the shot into target space instead of teleporting colliders on every preview sample.
    internal sealed class PatrolRange : IShotTarget
    {
        internal const float Radius = .1075f;
        internal readonly PatrolBrig[] Brigs = new PatrolBrig[PatrolBrig.Count];
        readonly HullDamage[] hulls = new HullDamage[PatrolBrig.Count];
        ulong impactId;
        readonly bool mooredDrill;
        readonly Scene scene;
        readonly PhysicsScene geometry;
        internal readonly JackalTarget JackalHull;

        // Layer zero is shared fittings. Each brig has its own layer for cloth
        // and breakable timber, so cuts never affect the other ship.
        static int ShipLayer(int index) => 8 + index;
        readonly PlankDamage[] planks = new PlankDamage[PatrolBrig.Count];
        const int RudderLayer = 10;
        Vector3 bearing;
        readonly PatrolCanvas[] cuts = new PatrolCanvas[6];
        readonly PatrolCanvas.Cutter cutter = new();
        readonly MeshCollider[,] sails = new MeshCollider[PatrolBrig.Count,6];
        readonly Mesh[,] surfaces = new Mesh[PatrolBrig.Count,6];
        readonly PatrolBrig.Sail[,] history = new PatrolBrig.Sail[PatrolBrig.Count,6];
        readonly HashSet<Collider> hull = new();
        readonly List<Mesh> solids = new();
        readonly Dictionary<Collider,int> panels = new();
        readonly List<Vector3> points = new();
        readonly List<Vector2> uv = new();
        internal Mesh Surface(int index, int panel) => surfaces[index,panel];
        internal PatrolCanvas Canvas(int panel) => cuts[panel];

        internal static Transform Model()
        {
            var root = Object.Instantiate(Resources.Load<GameObject>("Patrol/BritishPatrol")).transform;
            var helm = root.Find("Socket_Helm");
            if (helm.position.z > 0) root.Rotate(Vector3.up, 180, Space.World);
            if (root.Find("Socket_Starboard aft").position.x < 0)
                root.localScale = Vector3.Scale(root.localScale, new Vector3(-1, 1, 1));
            if (Vector3.Distance(helm.position, new Vector3(0,.45f,-9.565f)) > .02f)
                throw new System.InvalidOperationException("Patrol brig FBX scale or orientation changed");
            return root;
        }

        internal PatrolRange(bool mooredDrill)
        {
            this.mooredDrill = mooredDrill;
            scene = SceneManager.CreateScene("Brig shot queries", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            geometry = scene.GetPhysicsScene();
            var target = Model();
            for (int i = 0; i < planks.Length; i++) planks[i] = new PlankDamage();
            SceneManager.MoveGameObjectToScene(target.gameObject, scene);
            foreach (var mesh in target.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.sharedMesh.isReadable)
                    throw new System.InvalidOperationException("Enable Read/Write on BritishPatrol.fbx for shot sweeps");
                mesh.GetComponent<Renderer>().enabled = false;
                int panel = PatrolCanvas.Panel(mesh.name);
                if (panel >= 0) cuts[panel] = new PatrolCanvas(mesh,panel);
                else if (!mesh.name.StartsWith("Ensign") && !mesh.name.StartsWith("Pennant"))
                    Timber(mesh);
            }
            for (int i = 0; i < Brigs.Length; i++)
            for (int p = 0; p < cuts.Length; p++)
            {
                if (cuts[p] == null) throw new System.InvalidOperationException("Missing brig canvas " + p);
                var cloth = new GameObject($"Brig {i} cloth {p}") { layer = ShipLayer(i) };
                SceneManager.MoveGameObjectToScene(cloth, scene);
                sails[i,p] = cloth.AddComponent<MeshCollider>();
                panels.Add(sails[i,p],p);
                surfaces[i,p] = new Mesh { name = cloth.name };
                Recut(i,p,default);
            }
            JackalHull = new JackalTarget(scene);
            Physics.SyncTransforms();
            Reset();
        }

        void Timber(MeshFilter part)
        {
            // Fine shrouds and ratlines share their object with the mast. Don't let
            // them intercept an entire broadside before it reaches the cloth.
            var materials = part.GetComponent<Renderer>().sharedMaterials;
            var source = part.sharedMesh;
            if (System.Array.Exists(materials, m => m.name == "Line" || m.name == "Cord"))
            {
                var indices = new List<int>();
                for (int i=0; i<materials.Length; i++)
                    if (materials[i].name != "Line" && materials[i].name != "Cord")
                        indices.AddRange(source.GetTriangles(i));
                if (indices.Count == 0) return;
                source = new Mesh { indexFormat = source.indexFormat, vertices = source.vertices, triangles = indices.ToArray() };
                solids.Add(source);
            }
            if (PlankDamage.Timber(part.name))
            {
                for (int i=0; i<planks.Length; i++)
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
            var collider = part.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = source;
            string name = part.name;
            if (name == Rudder.Part)
            {
                bearing = Rudder.Bearing(part.transform);
                part.gameObject.layer = RudderLayer;
            }
            if (name.StartsWith("Rudder")) hull.Add(collider);
        }

        internal void Close()
        {
            foreach (var panel in planks) panel.Close();
            foreach (var mesh in solids) Object.Destroy(mesh);
            foreach (var mesh in surfaces) Object.Destroy(mesh);
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        PatrolBrig Spawn(int index, int generation)
        {
            var brig = PatrolBrig.Fresh(generation);
            brig.Position = new Vector2(PatrolBrig.Anchor(index).x, 0);
            if (!mooredDrill && index == 1) PatrolPilot.Depart(ref brig);
            return brig;
        }

        internal void Reset()
        {
            pilot = new PatrolPilot();
            underFire = false;
            for (int i = 0; i < Brigs.Length; i++)
            {
                hulls[i] = new HullDamage();
                Brigs[i] = Spawn(i, 0);
                Sync(i);
            }
        }

        void Recut(int index, int panel, PatrolBrig.Sail state)
        {
            var collider = sails[index,panel];
            var surface = surfaces[index,panel];
            collider.sharedMesh = null;
            cutter.Cut(cuts[panel], state, surface);
            if (state.Health > 0) collider.sharedMesh = surface;
            history[index,panel] = state;
        }

        internal void Sync(int index)
        {
            planks[index].Sync(Brigs[index]);
            for (int panel = 0; panel < cuts.Length; panel++)
            {
                var state = Brigs[index].Cloth(panel);
                if (!history[index,panel].Matches(state)) Recut(index, panel, state);
            }
        }

        PatrolPilot pilot;
        internal bool Engaged => pilot.Engaged;
        bool underFire;

        // Only a committed shot counts. Aiming, debug forecasts and firing at
        // the practice ship with the patrol behind it must leave the watch alone.
        internal void AlertFromShot(Vector3 muzzle, Vector3 velocity)
        {
            if (mooredDrill) return;
            var origin = new Vector2(muzzle.x, muzzle.z);
            var direction = new Vector2(velocity.x, velocity.z).normalized;
            var offset = Brigs[1].Position - origin;
            float along = Vector2.Dot(offset, direction);
            if (along > 0 && (offset - direction * along).sqrMagnitude <= 11 * 11 &&
                ClearBearing(origin, Brigs[1].Position, Brigs[0], Brigs[1].SampleTime))
                underFire = true;
        }

        // The practice brig is the only substantial cover on this sea. Test
        // the sight line against its waterline sections in ocean coordinates.
        internal static bool ClearBearing(Vector2 a, Vector2 b, in PatrolBrig cover, float time)
        {
            if (time >= cover.FounderedAt + 3) return true;
            var line = b - a;
            float length = line.magnitude;
            if (length == 0) return true;
            var axis = PatrolBrig.Forward(cover.Heading);
            foreach (var section in Patrol)
            {
                var offset = cover.Position + axis * section.x - a;
                float t = Vector2.Dot(offset, line) / (length * length);
                if (t > 0 && t < 1 && (offset - line * t).sqrMagnitude < section.y * section.y)
                    return false;
            }
            return true;
        }

        internal void Apply(Contact hit, float normalPower = 0)
        {
            ref var brig = ref Brigs[hit.Index];
            if (hit.Index == 1 && brig.Afloat(hit.Time)) underFire = true;
            if (hit.Kind == GunCycle.Impact.Wood)
            {
                if (!brig.Afloat(hit.Time) || hit.Blade) return;
                var point = hit.Mark.Point;
                var damage = hulls[hit.Index];
                // The brig has a wider beam and longer stern than the Jackal.
                damage.Hit(++impactId, Mathf.Clamp(point.x,-3,3), Mathf.Clamp(point.z,-10.5f,8.5f),
                    PatrolBattery.Strength, point.y, normalPower, hit.AboveSea);
                brig.SampleHull(damage, hit.Time);
                brig.Scar(hit.Mark, hit.Time);
                planks[hit.Index].Sync(brig);
            }
            if (hit.Kind != GunCycle.Impact.Canvas || !brig.Afloat(hit.Time)) return;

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
            brig.Tear(hit.Panel, uv[closest], hit.Time);
            Sync(hit.Index);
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
        internal static System.ReadOnlySpan<Vector2> Waterline => Patrol;

        static void Slide(ref Vector2 position, Vector2 forward, Vector2[] sections, in PatrolBrig obstacle, float time)
        {
            if (time >= obstacle.FounderedAt + 3 || (position - obstacle.Position).sqrMagnitude >= 23 * 23) return;
            var axis = PatrolBrig.Forward(obstacle.Heading);
            foreach (var section in sections)
            foreach (var other in Patrol)
            {
                var d = position + forward * section.x - obstacle.Position - axis * other.x;
                float min = section.y + other.y;
                if (d.sqrMagnitude < min * min)
                    position += (d == Vector2.zero ? -forward : d.normalized) * (min - d.magnitude);
            }
        }

        internal void Step(ref Sailing.State ship, float dt)
        {
            for (int i = 0; i < Brigs.Length; i++)
            {
                if (!Brigs[i].Afloat(ship.Seconds)) continue;
                if (hulls[i].Leaks == 0) continue;
                Ocean.Flood(hulls[i], Brigs[i].At(ship.Seconds), ship.Seconds, dt);
                Brigs[i].SampleHull(hulls[i], ship.Seconds);
            }
            ref var patrol = ref Brigs[1];
            if (!mooredDrill && patrol.Afloat(ship.Seconds))
            {
                bool clear = ClearBearing(patrol.Position, ship.Position, Brigs[0], ship.Seconds);
                pilot.Step(ref patrol, ship, clear, underFire, dt);
                Slide(ref patrol.Position, PatrolBrig.Forward(patrol.Heading), Patrol, Brigs[0], ship.Seconds);
            }
            underFire = false;
            var before = ship.Position;
            var forward = PatrolBrig.Forward(ship.Heading);
            for (int i = 0; i < Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                if (ship.Seconds >= brig.FounderedAt + PatrolBrig.ResetSeconds)
                {
                    var fresh = Spawn(i, brig.Generation + 1);
                    // Wait until the replacement berth is clear of both other hulls.
                    if (Vector2.Distance(ship.Position, fresh.Position) < 23 ||
                        Vector2.Distance(Brigs[1-i].Position, fresh.Position) < 23) continue;
                    if (i == 1) pilot = new PatrolPilot();
                    fresh.SampleTime = ship.Seconds;
                    hulls[i] = new HullDamage();
                    brig = fresh;
                    Sync(i);
                }
                Slide(ref ship.Position, forward, Jackal, brig, ship.Seconds);
            }
            ship.Slide = (ship.Position - before) / dt;
        }

        internal struct Contact
        {
            internal int Index, Panel;
            internal bool Blade;
            internal GunCycle.Impact Kind;
            internal PatrolBrig.Mark Mark;
            internal float Time;
            internal Vector3 Point, Normal;
            internal float AboveSea => Point.y - Ocean.Level - Ocean.Rise(Point, Time);
        }

        static Vector3 Local(Pose pose, Vector3 point) => Quaternion.Inverse(pose.rotation) * (point - pose.position);

        // Intervals are at most 20 ms. Transform BOTH ends so a rolling rail can sweep into a ball.
        public bool Sweep(Vector3 a, Vector3 b, float start, float end, out Contact contact)
        {
            contact = default;
            for (int i = 0; i < Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                Vector3 d = a - brig.Centre(start);
                if (d.x*d.x + d.z*d.z > 23*23 || !brig.Visible(start)) continue;
                var from = Local(brig.At(start), a);
                var delta = Local(brig.At(end), b) - from;
                float distance = delta.magnitude;
                if (distance < .00001f) continue;
                var direction = delta / distance;
                bool found = geometry.SphereCast(from, Radius, direction, out var hit, distance,
                    1 | 1 << ShipLayer(i), QueryTriggerInteraction.Ignore);
                // Both brigs share a stationary collision model. Transform the
                // sweep near the stern into this vessel's blade frame only.
                bool blade = false;
                if ((from - bearing).sqrMagnitude < 16)
                {
                    var rotation = Rudder.Deflection(brig.Helm);
                    var inverse = Quaternion.Inverse(rotation);
                    if (geometry.SphereCast(bearing + inverse * (from - bearing), Radius, inverse * direction,
                        out var rudder, found ? hit.distance : distance, 1 << RudderLayer, QueryTriggerInteraction.Ignore))
                    {
                        hit = rudder;
                        hit.point = bearing + rotation * (rudder.point - bearing);
                        hit.normal = rotation * rudder.normal;
                        blade = true;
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
