using System;
using System.Collections.Generic;
using UnityEngine;
using Hole = PirateGame.Shipwright.HullDamage.Hole;

namespace PirateGame.Shipwright
{
    // One connected opening on either hull. Project the shot footprints onto
    // the local plank, then integrate their union once, when the timber changes.
    internal sealed class RoundBreach
    {
        internal readonly List<Hole> Parts = new();
        internal Hole Centre => Parts[0];
        internal Hole Lowest { get; private set; }
        internal float Area { get; private set; } // square metres
        float bottom, step;
        float[] cumulative;

        static Vector3 Point(Hole h) => new(h.X,h.Y,h.Z);
        static Vector3 Normal(Hole h)
        {
            // Practice hits omit the contact normal. Keep their original
            // placement data intact and use the broadside for projection.
            var n = new Vector3(h.Nx,h.Ny,h.Nz);
            return n.sqrMagnitude > .01f ? n.normalized : Vector3.right*HullDamage.Side(h.Section);
        }

        internal static bool Touch(Hole a, Hole b, out float distance)
        {
            Vector3 delta = Point(b) - Point(a);
            Vector3 n = (Normal(a) + Normal(b)).normalized;
            distance = Vector3.ProjectOnPlane(delta,n).magnitude;
            // A raised wale and its underlying plank can be different depths.
            return Vector3.Dot(Normal(a),Normal(b)) > .5f && Mathf.Abs(Vector3.Dot(delta,n)) < .26f
                && distance < a.Radius + b.Radius;
        }

        internal void Measure()
        {
            var centre = Centre;
            Lowest = centre;
            if (Parts.Count == 1)
            {
                Area = Mathf.PI * centre.Radius * centre.Radius;
                cumulative = null;
                return;
            }
            var n = Normal(centre);
            var axes = Quaternion.Inverse(Quaternion.LookRotation(n,
                Mathf.Abs(n.y) > .85f ? Vector3.forward : Vector3.up));
            var disks = new List<Vector3>();
            bottom = float.PositiveInfinity;
            float top = float.NegativeInfinity;
            foreach (var part in Parts)
            {
                if (part.Y < Lowest.Y) Lowest = part;
                var p = axes * (Point(part) - Point(centre));
                disks.Add(new Vector3(p.x,p.y,part.Radius));
                bottom = Mathf.Min(bottom,p.y-part.Radius);
                top = Mathf.Max(top,p.y+part.Radius);
            }

            // Midpoint strips at most 1 mm high. Merge horizontal spans before
            // summing so even a three-way overlap contributes only once.
            int rows = Mathf.CeilToInt((top-bottom)*1000);
            step = (top-bottom)/rows;
            cumulative = new float[rows+1];
            var spans = new List<Vector2>(disks.Count);
            for (int row=0; row<rows; row++)
            {
                spans.Clear();
                foreach (var d in disks)
                {
                    float dy = bottom + (row+.5f)*step - d.y;
                    if (Mathf.Abs(dy) >= d.z) continue;
                    float dx = Mathf.Sqrt(d.z*d.z-dy*dy);
                    spans.Add(new Vector2(d.x-dx,d.x+dx));
                }
                spans.Sort((a,b) => a.x.CompareTo(b.x));
                float edge = float.NegativeInfinity, width = 0;
                foreach (var span in spans)
                {
                    width += Mathf.Max(0,span.y-Mathf.Max(edge,span.x));
                    edge = Mathf.Max(edge,span.y);
                }
                cumulative[row+1] = cumulative[row] + width*step;
            }
            Area = cumulative[rows];
        }

        internal float Submerged(float depth)
        {
            if (cumulative == null)
                return HullDamage.SubmergedArea(Mathf.Clamp01(.5f+depth/(2*Centre.Radius)));
            float row = (depth-bottom)/step;
            if (row <= 0) return 0;
            if (row >= cumulative.Length-1) return 1;
            int i = (int)row;
            return Mathf.Lerp(cumulative[i],cumulative[i+1],row-i)/Area;
        }
    }
}
