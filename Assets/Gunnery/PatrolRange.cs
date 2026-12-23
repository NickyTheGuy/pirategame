using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // Both brigs share a single stationary copy of the actual FBX in its own physics scene.
    // Move the shot into target space instead of teleporting colliders on every preview sample.
    internal sealed class PatrolRange
    {
        internal const float Radius = .1075f;
        internal readonly PatrolBrig[] Brigs = { PatrolBrig.Fresh(), PatrolBrig.Fresh() };
        readonly Scene scene;
        readonly PhysicsScene geometry;

        // Layer zero is shared fittings. Each brig has its own layer for cloth
        // and breakable timber, so cuts never affect the other ship.
        static int ShipLayer(int index) => 8 + index;
        readonly PlankDamage[] planks = new PlankDamage[PatrolBrig.Count];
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

        internal PatrolRange()
        {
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
            Physics.SyncTransforms();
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
            if (part.name.StartsWith("Rudder")) hull.Add(collider);
        }

        internal void Close()
        {
            foreach (var panel in planks) panel.Close();
            foreach (var mesh in solids) Object.Destroy(mesh);
            foreach (var mesh in surfaces) Object.Destroy(mesh);
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        internal void Reset()
        {
            for (int i = 0; i < Brigs.Length; i++)
            {
                Brigs[i] = PatrolBrig.Fresh();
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

        internal void Apply(Contact hit)
        {
            ref var brig = ref Brigs[hit.Index];
            if (hit.Kind == GunCycle.Impact.Wood)
            {
                brig.Hit(hit.Mark, hit.Time);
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

        internal void Step(ref Sailing.State ship, float dt)
        {
            var before = ship.Position;
            float angle = ship.Heading * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            for (int i = 0; i < Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                var anchor = new Vector2(PatrolBrig.Anchor(i).x, 0);
                bool occupied = false;
                if ((ship.Position - anchor).sqrMagnitude < 23 * 23)
                {
                    foreach (var section in Jackal)
                    foreach (var other in Patrol)
                    {
                        var d = ship.Position + forward * section.x - anchor - Vector2.up * other.x;
                        float min = section.y + other.y;
                        if (d.sqrMagnitude >= min * min) continue;
                        occupied = true;
                        if (ship.Seconds < brig.FounderedAt + 3)
                            ship.Position += (d == Vector2.zero ? -forward : d.normalized) * (min - d.magnitude);
                    }
                }
                // Never respawn through a passing crew.
                if (!occupied && ship.Seconds >= brig.FounderedAt + PatrolBrig.ResetSeconds)
                {
                    brig.Step(ship.Seconds);
                    Sync(i);
                }
            }
            ship.Slide = (ship.Position - before) / dt;
        }

        internal struct Contact
        {
            internal int Index, Panel;
            internal GunCycle.Impact Kind;
            internal PatrolBrig.Mark Mark;
            internal float Time;
            internal Vector3 Point, Normal;
        }

        static Vector3 Local(Pose pose, Vector3 point) => Quaternion.Inverse(pose.rotation) * (point - pose.position);

        // Intervals are at most 20 ms. Transform BOTH ends so a rolling rail can sweep into a ball.
        internal bool Sweep(Vector3 a, Vector3 b, float start, float end, out Contact contact)
        {
            contact = default;
            for (int i = 0; i < Brigs.Length; i++)
            {
                ref var brig = ref Brigs[i];
                Vector3 d = a - PatrolBrig.Anchor(i);
                if (Mathf.Abs(d.x) > 16 || Mathf.Abs(d.z) > 20 || !brig.Visible(start)) continue;
                var from = Local(brig.At(i, start), a);
                var delta = Local(brig.At(i, end), b) - from;
                float distance = delta.magnitude;
                if (distance < .00001f || !geometry.SphereCast(from, Radius, delta / distance,
                        out var hit, distance, 1 | 1 << ShipLayer(i), QueryTriggerInteraction.Ignore)) continue;
                float t = Mathf.Lerp(start, end, hit.distance / distance);
                if (!brig.Visible(t)) continue;
                var pose = brig.At(i, t);
                bool canvas = panels.TryGetValue(hit.collider, out int panel);
                contact = new Contact {
                    Panel = panel, Kind = canvas ? GunCycle.Impact.Canvas :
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
