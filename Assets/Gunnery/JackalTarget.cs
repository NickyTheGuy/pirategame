using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // Keep the query mesh at deck origin, like the British targets. Sweep both
    // ends in their own deck frames so the hull can roll into a passing shot.
    internal sealed class JackalTarget : IShotTarget
    {
        const int Planks = 11, Spars = 12, Cloth = 13;
        readonly PhysicsScene geometry;
        readonly Transform[] folds = new Transform[2];
        Ocean.Frame previous, current;
        float hoist = -1;

        internal JackalTarget(Scene scene)
        {
            geometry = scene.GetPhysicsScene();
            var root = ShipFittings.Jackal();
            SceneManager.MoveGameObjectToScene(root.gameObject,scene);
            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = part.GetComponent<Renderer>();
                renderer.enabled = false;
                string name = part.name;
                int sail = System.Array.IndexOf(ShipFittings.Sails,name);
                if (sail >= 0)
                {
                    var bounds = renderer.bounds;
                    var fold = folds[sail] = new GameObject(name + " query").transform;
                    fold.position = new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                    fold.SetParent(root,true);
                    part.transform.SetParent(fold,true);
                    part.gameObject.layer = Cloth;
                }
                else if (PlankDamage.Timber(name)) part.gameObject.layer = Planks;
                else if (name is "Mast" or "Boom" or "Gaff" or "Bowsprit" or "Helm - open framing")
                    part.gameObject.layer = Spars;
                else continue;
                part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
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
            foreach (var fold in folds) fold.localScale = new Vector3(1,height,1);
            Physics.SyncTransforms();
        }

        Pose At(float time)
        {
            float t = Mathf.InverseLerp(previous.Time,current.Time,time);
            return new Pose(Vector3.Lerp(previous.Origin,current.Origin,t),
                Quaternion.Slerp(previous.Rotation,current.Rotation,t));
        }

        static Vector3 Local(Pose pose, Vector3 world) => Quaternion.Inverse(pose.rotation)*(world-pose.position);

        public bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact contact)
        {
            contact = default;
            var from = Local(At(start),a);
            var delta = Local(At(end),b)-from;
            float length = delta.magnitude;
            if (length < .00001f || !geometry.SphereCast(from,PatrolRange.Radius,delta/length,out var hit,
                length,(1<<Planks)|(1<<Cloth)|(1<<Spars),QueryTriggerInteraction.Ignore)) return false;
            float time = Mathf.Lerp(start,end,hit.distance/length);
            var pose = At(time);
            int layer = hit.collider.gameObject.layer;
            contact = new PatrolRange.Contact {
                Kind = layer == Planks ? GunCycle.Impact.Wood :
                    layer == Cloth ? GunCycle.Impact.Canvas : GunCycle.Impact.Spar,
                Mark = new PatrolBrig.Mark { Point=hit.point, Normal=hit.normal },
                Time=time, Point=pose.position+pose.rotation*hit.point, Normal=pose.rotation*hit.normal
            };
            return true;
        }
    }
}
