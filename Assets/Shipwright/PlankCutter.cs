using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Cut the planks in horizontal strips. Broad changes in the outline
    // follow the grain and a recessed bevel exposes the plank thickness.
    // Work in impact coordinates but keep source UVs, normals and submeshes.
    internal sealed class PlankCutter
    {
        readonly List<Vector3> points = new(), normals = new(), local = new();
        readonly List<Vector4> tangents = new();
        readonly List<Vector2> uv = new();
        readonly List<List<int>> faces = new();
        byte[] sides=System.Array.Empty<byte>();
        List<int> result = new();
        readonly List<int> triangle = new(3), lower = new(12), upper = new(12),
            slice = new(12), half = new(12), outside = new(12), waste = new(12);
        Matrix4x4 deck, into, back;
        int slots;
        bool visual, bump;
        float thickness;
        Vector2 grain;

        internal void Read(Mesh mesh, Matrix4x4 toDeck, float depth, bool render, bool resume=false)
        {
            deck = toDeck;
            thickness = depth;
            visual = render;
            mesh.GetVertices(points);
            if (visual)
            {
                mesh.GetNormals(normals);
                mesh.GetUVs(0, uv);
                mesh.GetTangents(tangents);
                bump = tangents.Count > 0;
            }
            // A previously cut visual panel already contains the two grain submeshes.
            slots = mesh.subMeshCount - (resume && visual ? 2 : 0);
            while (faces.Count < slots + 2) faces.Add(new List<int>());
            for (int i = 0; i < mesh.subMeshCount; i++) mesh.GetTriangles(faces[i], i);
            if(!resume || !visual)
            {
                faces[slots].Clear();
                faces[slots+1].Clear();
            }
        }

        internal void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = points.Count > 65534 ? UnityEngine.Rendering.IndexFormat.UInt32 :
                UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(points);
            if (visual)
            {
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                if (bump) mesh.SetTangents(tangents);
            }
            mesh.subMeshCount = slots + (visual ? 2 : 0);
            for (int i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(faces[i], i, false);
            mesh.RecalculateBounds();
        }

        const int Rows = BrokenTimber.Rows;
        readonly Vector3[] profile = new Vector3[Rows + 1];
        float width, height, bite, depth;
        // A second hit clears the deep bulwarks on the larger navy hulls.
        const float OpenDepth = .62f;

        void Profile(PlankDamage.Break hole)
        {
            if(hole.notch.Rail)
            {
                var notch=hole.notch;
                height=Mathf.Max(-notch.Low,notch.High);
                width=0;
                bite=.026f;
                for(int row=0;row<=Rows;row++)
                {
                    var rim=notch.Rim(row);
                    width=Mathf.Max(width,Mathf.Max(-rim.x,rim.y));
                    profile[row]=new Vector3(rim.x,rim.y,Mathf.Lerp(notch.Low,notch.High,row/(float)Rows));
                }
                return;
            }
            int shape=TimberVariation.Seed(hole.seed,hole.point);
            float phase = hole.seed * 2.4f;
            height = hole.Height;
            float radius = hole.Width;
            // Crushed wood narrows the first hit inside the plank. Repeated
            // strikes knock that material clear, leaving just a small bevel.
            bite = (hole.open ? .022f : .062f) * hole.size;
            width = 0;
            for (int row = 0; row <= Rows; row++)
            {
                // Sample more closely at the shoulders so the top and bottom
                // roll into the boards. Give adjacent rows a shared contour.
                float angle = Mathf.PI * row / Rows;
                float y = -Mathf.Cos(angle);
                float span = row == 0 || row == Rows ? 0 : radius * Mathf.Sin(angle);
                float End(int side)
                {
                    float offset = phase + side*1.95f;
                    float grain = .075f*Mathf.Sin(4.3f*y + offset) + .045f*Mathf.Sin(10*y - offset);
                    float step = Mathf.SmoothStep(-.06f,.06f,Mathf.InverseLerp(-.14f,.14f,y+.34f*Mathf.Sin(offset)));
                    float x = span * (1 + grain + step);
                    if(!hole.open) x*=TimberVariation.Chip(shape,y,side==0 ? -1 : 1);
                    width = Mathf.Max(width, x);
                    return x;
                }
                profile[row] = new Vector3(-End(0), End(1), y * height);
            }
        }

        internal bool Carve(PlankDamage.Break hole)
        {
            into = Matrix4x4.TRS(hole.point, hole.axes, Vector3.one).inverse * deck;
            back = into.inverse;
            Profile(hole);
            if(visual) grain=TimberVariation.Grain(hole.seed,hole.point);
            depth=hole.notch.Rail ? hole.notch.Depth : hole.open ? OpenDepth : .34f;
            local.Clear();
            // Six clipping planes, one bit per plane. Reject an entire triangle
            // only when all three vertices are outside the same plane.
            if(sides.Length<points.Count) sides=new byte[Mathf.NextPowerOfTwo(points.Count)];
            for (int i = 0; i < points.Count; i++)
            {
                var p=into.MultiplyPoint3x4(points[i]);
                local.Add(p);
                sides[i]=(byte)((p.x>width ? 1 : p.x< -width ? 2 : 0) |
                    (p.y>height ? 4 : p.y< -height ? 8 : 0) |
                    (p.z>depth ? 16 : p.z< -depth ? 32 : 0));
            }
            bool changed = false;
            // Clip earlier exposed grain first, before appending this cut's
            // splinters. Otherwise adjoining hits can leave floating fragments.
            for (int slot = visual ? slots+1 : slots-1; slot >= 0; slot--)
            {
                var source = faces[slot];
                result.Clear();
                bool started=false;
                for (int i = 0; i < source.Count; i += 3)
                {
                    int a = source[i], b = source[i+1], c = source[i+2];
                    if ((sides[a] & sides[b] & sides[c])!=0)
                    {
                        if(started) { result.Add(a); result.Add(b); result.Add(c); }
                        continue;
                    }
                    if(!started)
                    {
                        // Leave untouched submeshes in place. Copy the prefix
                        // in bulk once we reach the first possible cut.
                        if(i>0)
                        {
                            result.AddRange(source);
                            result.RemoveRange(i,source.Count-i);
                        }
                        started=true;
                    }
                    int start = result.Count;
                    if (CutFace(a,b,c,visual && slot<slots && thickness>0)) changed = true;
                    else
                    {
                        result.RemoveRange(start, result.Count - start);
                        result.Add(a); result.Add(b); result.Add(c);
                    }
                }
                if(!started) continue;
                faces[slot] = result;
                result = source;
            }
            return changed;
        }

        // Split a convex polygon at a plane. Interpolate only the two crossing
        // edges. All unaffected triangles retain their original indices.
        void Split(List<int> poly, Vector3 axis, float offset, List<int> low, List<int> high)
        {
            low.Clear(); high.Clear();
            if (poly.Count == 0) return;
            int a = poly[poly.Count-1];
            float da = Vector3.Dot(axis, local[a]) - offset;
            foreach (int b in poly)
            {
                float db = Vector3.Dot(axis, local[b]) - offset;
                if (da * db < 0)
                {
                    float t = da / (da - db);
                    int id = points.Count;
                    points.Add(Vector3.LerpUnclamped(points[a],points[b],t));
                    local.Add(Vector3.LerpUnclamped(local[a],local[b],t));
                    if (visual)
                    {
                        normals.Add(Vector3.LerpUnclamped(normals[a],normals[b],t).normalized);
                        uv.Add(Vector2.LerpUnclamped(uv[a],uv[b],t));
                        if (bump) tangents.Add(Vector4.LerpUnclamped(tangents[a],tangents[b],t));
                    }
                    low.Add(id); high.Add(id);
                }
                if (db <= 0) low.Add(b);
                if (db >= 0) high.Add(b);
                a = b; da = db;
            }
        }

        void Keep(List<int> poly)
        {
            for (int i=2; i<poly.Count; i++)
            {
                int a=poly[0], b=poly[i-1], c=poly[i];
                if (Vector3.Cross(local[b]-local[a],local[c]-local[a]).sqrMagnitude < 1e-16f) continue;
                result.Add(a); result.Add(b); result.Add(c);
            }
        }

        bool CutFace(int a, int b, int c, bool edges)
        {
            triangle.Clear(); triangle.Add(a); triangle.Add(b); triangle.Add(c);
            Split(triangle, Vector3.forward, -depth, outside, lower);
            Keep(outside);
            Split(lower, Vector3.forward, depth, upper, outside);
            Keep(outside);
            Split(upper, Vector3.up, profile[0].z, outside, lower);
            Keep(outside);
            bool cut = false;
            var rest = lower;
            var next = upper;
            for (int row=0; row<Rows && rest.Count>=3; row++)
            {
                var p=profile[row]; var q=profile[row+1];
                Split(rest, Vector3.up, q.z, slice, next);
                (rest,next) = (next,rest);
                if (slice.Count<3) continue;
                Vector3 left = new(1,(p.x-q.x)/(q.z-p.z),0), right = new(1,(p.y-q.y)/(q.z-p.z),0);
                float l=p.x+left.y*p.z, r=p.y+right.y*p.z;
                Split(slice, left, l, outside, half);
                Keep(outside);
                Split(half, right, r, waste, outside);
                Keep(outside);
                if (waste.Count<3) continue;
                cut = true;
                if (!edges) continue;
                for (int i=0; i<waste.Count; i++)
                {
                    int u=waste[i], v=waste[(i+1)%waste.Count];
                    var x=local[u]; var y=local[v];
                    if (Mathf.Abs(x.y-y.y)<.0001f) continue;
                    bool On(Vector3 n,float d) => Mathf.Abs(Vector3.Dot(n,x)-d)<.00005f &&
                        Mathf.Abs(Vector3.Dot(n,y)-d)<.00005f;
                    if (On(left,l) || On(right,r)) Grain(u,v);
                }
            }
            Keep(rest);
            return cut;
        }

        // Both lips start exactly on the cut. The entire reveal runs into
        // the wood so nothing sticks out or hangs over a missing board.
        void Grain(int u, int v)
        {
            float facing = into.MultiplyVector(normals[u]+normals[v]).z*.5f;
            if (Mathf.Abs(facing)<.48f) return;
            float side=Mathf.Sign(facing);
            var a = local[u]; var b = local[v];
            // Evaluate each endpoint in impact space. Adjacent triangles
            // then meet at the same chipped lip, even on different panels.
            float Bevel(Vector3 p,out Vector3 lip,out Vector3 recess)
            {
                float hand=p.x<0 ? grain.x : grain.y;
                float wave=Mathf.Sin((26+17*hand)*p.y+7*p.x+6*grain.y);
                float chip=.5f+.27f*wave+.23f*Mathf.Cos(83*p.y-16*p.x+12*hand);
                var inward=new Vector3(-p.x,-p.y,0).normalized*(bite*(.6f+.65f*chip));
                var normal=Vector3.back*(side*thickness);
                lip=p+inward*(.32f+.42f*chip)+normal*(.16f-.07f*wave);
                recess=p+inward+normal*(.27f+.14f*chip);
                return chip;
            }
            var depth=Vector3.back*(side*thickness*.62f);
            float first=Bevel(a,out var c,out var e);
            float last=Bevel(b,out var d,out var f);
            Facet(a,b,d,last>.22f ? 1 : 0); Facet(a,d,c,first>.22f ? 1 : 0);
            Facet(c,d,f,last>.76f ? 1 : 0); Facet(c,f,e,first>.76f ? 1 : 0);
            Facet(e,f,b+depth,0); Facet(e,b+depth,a+depth,0);
        }

        void Facet(Vector3 a, Vector3 b, Vector3 c, int shade)
        {
            var n = Vector3.Cross(b-a,c-a).normalized;
            if (n == Vector3.zero) return;
            var normal=back.MultiplyVector(n).normalized;
            var tangent=Vector3.Cross(Vector3.up,normal);
            if (tangent.sqrMagnitude<.001f) tangent=Vector3.right;
            tangent.Normalize();
            var tri = faces[slots+shade];
            void Corner(Vector3 p)
            {
                tri.Add(points.Count);
                points.Add(back.MultiplyPoint3x4(p));
                local.Add(p);
                normals.Add(normal);
                uv.Add(grain+new Vector2(p.x*.8f+p.z,p.y*1.7f));
                if (bump) tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
            }
            Corner(a); Corner(b); Corner(c);
            // Both the hold and the exterior can look into a torn plank.
            normal = -normal;
            Corner(c); Corner(b); Corner(a);
        }
    }
}
