using UnityEngine;

namespace PirateGame.Shipwright
{
    // Cosmetic cloth on the patrol brig. U runs from the staff to the free edge.
    internal sealed class PatrolFlag
    {
        readonly Mesh mesh;
        readonly Vector3[] rest, vertices;
        readonly Vector2[] uv;
        readonly Vector3 across, up, forward;
        readonly float delay, size;

        internal PatrolFlag(MeshFilter filter, Transform ship, int index, bool pennant)
        {
            // Keep the FBX and the other brig's cloth independent.
            mesh = Object.Instantiate(filter.sharedMesh);
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            rest = mesh.vertices;
            vertices = new Vector3[rest.Length];
            uv = mesh.uv;
            var local = filter.transform.worldToLocalMatrix * ship.localToWorldMatrix;
            across = local.MultiplyVector(Vector3.right);
            up = local.MultiplyVector(Vector3.up);
            forward = local.MultiplyVector(Vector3.forward);
            delay = index * .73f + (pennant ? .36f : 0);
            size = pennant ? .57f : 1;

            // Remove just the fixed ripples authored in Rig.py. Keep the drape,
            // wind direction, cloth thickness and both attachment points.
            for (int i = 0; i < rest.Length; i++)
            {
                float u = uv[i].x, v = uv[i].y;
                float sideways = pennant ? .22f * Mathf.Sin(10*u) : .38f * Mathf.Sin(10*u + 2*v);
                float lift = (pennant ? .14f : .163f) * Mathf.Sin(8*u);
                rest[i] -= u * (across * sideways + up * lift);
            }
        }

        internal void Wave(float time)
        {
            float t = time - delay;
            float breeze = .91f + .09f * Mathf.Sin(.83f*t);
            float phase = 3.5f*t + .32f * Mathf.Sin(1.1f*t);
            float lift = .062f * Mathf.Sin(.83f*t - .6f);
            for (int i = 0; i < rest.Length; i++)
            {
                float u = uv[i].x, v = uv[i].y;
                float fold = 8.6f*u + 1.25f*v - phase;
                float flutter = u * Mathf.Sin(17*u - 2.1f*v - 2.06f*phase);
                float sway = .34f * Mathf.Sin(fold) + .044f * flutter;
                float rise = lift + .15f * Mathf.Sin(fold - 1.25f) + .027f * flutter;
                // Shorten the projection a little as the free edge curls.
                float tuck = .024f * u * Mathf.Sin(2*fold);
                vertices[i] = rest[i] + u * size * breeze * (across*sway + up*rise + forward*tuck);
            }
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
        }

        internal void Close() => Object.Destroy(mesh);
    }
}
