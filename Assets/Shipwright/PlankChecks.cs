#if UNITY_EDITOR
using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // Called by the hull check. Looks straight at a cut plank from both sides.
    public static class PlankChecks
    {
        const float Face = .055f;

        public static void Run()
        {
            foreach (float shot in new[] { HullDamage.SmallRadius*.78f, HullDamage.SmallRadius, HullDamage.SmallRadius*1.2f })
            {
                var dent = Cut(shot,false);
                var hole = Cut(shot,true);
                float deepest = 0;
                for (int i=-20; i<=20; i++)
                for (int j=-20; j<=20; j++)
                {
                    // Off the exact grid, so no ray runs along an edge.
                    var at = new Vector2(i*.0137f+.0011f,j*.0119f+.0007f);
                    float front = Nearest(dent,at,1), rear = Nearest(dent,at,-1);
                    Check(front>-Face+.01f && front<Face+.001f,$"dent of {shot} open at {at}, front {front}");
                    Check(Mathf.Abs(rear+Face)<.001f,$"back of dent of {shot} disturbed at {at}, {rear}");
                    deepest = Mathf.Max(deepest,Face-front);
                }
                Check(deepest>.03f,$"dent of {shot} is only {deepest} deep");
                Check(float.IsInfinity(Nearest(hole,new Vector2(.0011f,.0007f),1)),"second hit must clear the plank");
                Object.DestroyImmediate(dent);
                Object.DestroyImmediate(hole);
            }
            Debug.Log("Plank checks passed: dents solid and recessed, holes clear");
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Plank check failed: " + message);
        }

        static Mesh Cut(float radius, bool open)
        {
            var cutter = new PlankCutter();
            cutter.Read(Resources.GetBuiltinResource<Mesh>("Cube.fbx"),Matrix4x4.Scale(new Vector3(2,1,Face*2)),Face*2,true);
            Check(cutter.Carve(new PlankDamage.Break(new Vector3(0,0,Face),Vector3.forward,1,open,radius)),"missed plank");
            var mesh = new Mesh();
            cutter.Write(mesh);
            return mesh;
        }

        // First surface along the plank's depth, seen from the front (1) or the back (-1).
        static float Nearest(Mesh mesh, Vector2 at, int side)
        {
            float best = float.NegativeInfinity;
            var toDeck = Matrix4x4.Scale(new Vector3(2,1,Face*2));
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int i=0; i<v.Length; i++) v[i] = toDeck.MultiplyPoint3x4(v[i]);
            for (int i=0; i<t.Length; i+=3)
            {
                Vector3 a=v[t[i]], b=v[t[i+1]], c=v[t[i+2]];
                float area = Area(a,b,c);
                if (Mathf.Abs(area)<1e-10f) continue;
                float u=Area(at,b,c)/area, w=Area(a,at,c)/area, x=1-u-w;
                if (u<-1e-4f || w<-1e-4f || x<-1e-4f) continue;
                best = Mathf.Max(best,side*(u*a.z+w*b.z+x*c.z));
            }
            return side*best;
        }

        static float Area(Vector2 a, Vector2 b, Vector2 c) => (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
    }
}
#endif
