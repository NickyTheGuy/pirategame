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
        List<int> result = new();
        readonly List<int> triangle = new(3), lower = new(12), upper = new(12),
            slice = new(12), half = new(12), outside = new(12), waste = new(12);
        Matrix4x4 deck, into, back;
        int slots;
        bool visual, bump;
        float thickness;

        internal void Read(Mesh mesh, Matrix4x4 toDeck, float depth, bool render)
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
            slots = mesh.subMeshCount;
            while (faces.Count < slots + 2) faces.Add(new List<int>());
            for (int i = 0; i < slots; i++) mesh.GetTriangles(faces[i], i);
            faces[slots].Clear();
            faces[slots+1].Clear();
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

        const int Rows = 16;
        readonly Vector3[] profile = new Vector3[Rows + 1];
        float width, height, bite, depth;
        // Penetration clears the deep bulwarks on the larger navy hulls.
        const float OpenDepth = .62f;
        // A dent stays shallower than the thinnest full plank, so its back is untouched.
        const float CrushDepth = .075f, DeepestDent = .095f;
        static readonly float[] Grooves = { -.86f, -.5f, -.17f, .17f, .5f, .86f };
        float crush, phase;
        bool dent;

        void Profile(PlankDamage.Break hole)
        {
            if (!visual)
            {
                // Sequential subtraction leaves the union, including offset lobes.
                // Opening the back of a dent must not change its footprint.
                width = height = hole.boreRadius;
                bite = 0;
                for (int row=0; row<=Rows; row++)
                {
                    float angle = Mathf.PI*row/Rows;
                    float span = row==Rows ? 0 : width*Mathf.Sin(angle);
                    profile[row] = new Vector3(-span,span,-height*Mathf.Cos(angle));
                }
                return;
            }
            phase = hole.seed * 2.4f;
            // Keep the original dent and breach profiles at the shot's cut height.
            float baseHeight = hole.open ? HullDamage.LargeRadius : HullDamage.SmallRadius;
            float scale = hole.boreRadius / baseHeight;
            height = baseHeight * scale;
            float radius = (hole.open ? .321f : .185f) * scale;
            // A first hit crushes the face of the planks. Repeated strikes
            // knock that material clear, leaving just a small bevel.
            bite = .022f * scale;
            crush = CrushDepth * scale;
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
            depth=hole.open ? OpenDepth : .34f;
            dent = visual && !hole.open && thickness>0;
            local.Clear();
            for (int i = 0; i < points.Count; i++) local.Add(into.MultiplyPoint3x4(points[i]));
            bool changed = false;
            // Crushed faces join the exposed wood, but this hit must not press them twice.
            int keel = faces[slots].Count, oak = faces[slots+1].Count;
            // Clip earlier exposed grain first, before appending this cut's
            // splinters. Otherwise adjoining hits can leave floating fragments.
            for (int slot = visual ? slots+1 : slots-1; slot >= 0; slot--)
            {
                var source = faces[slot];
                int count = slot<slots ? source.Count : slot==slots ? keel : oak;
                result.Clear();
                for (int i = 0; i < count; i += 3)
                {
                    int a = source[i], b = source[i+1], c = source[i+2];
                    var min = Vector3.Min(local[a], Vector3.Min(local[b], local[c]));
                    var max = Vector3.Max(local[a], Vector3.Max(local[b], local[c]));
                    if (min.x > width || max.x < -width || min.y > height || max.y < -height ||
                        min.z > depth || max.z < -depth)
                    {
                        result.Add(a); result.Add(b); result.Add(c);
                        continue;
                    }
                    int start = result.Count;
                    if (CutFace(a,b,c,visual && hole.open && slot<slots && thickness>0)) changed = true;
                    else
                    {
                        result.RemoveRange(start, result.Count - start);
                        result.Add(a); result.Add(b); result.Add(c);
                    }
                }
                for (int i = count; i < source.Count; i++) result.Add(source[i]);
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
            Split(upper, Vector3.up, -height, outside, lower);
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
                if (dent) Press(waste,row);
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

        // Push the struck face into the plank and leave the timber behind it whole.
        // Everything meets the untouched boards at the outline, so there are no gaps.
        void Press(List<int> poly, int row)
        {
            var p=profile[row]; var q=profile[row+1];
            var rest = poly;
            var next = half;
            for (int i=0; i<=Grooves.Length && rest.Count>=3; i++)
            {
                var piece = rest;
                if (i<Grooves.Length)
                {
                    float Line(Vector3 edge) => Mathf.Lerp(edge.x,edge.y,(Grooves[i]+1)*.5f);
                    float x=Line(p);
                    var axis = new Vector3(1,(x-Line(q))/(q.z-p.z),0);
                    Split(rest,axis,x+axis.y*p.z,slice,next);
                    piece = slice;
                    (rest,next) = (next,rest);
                }
                if (piece.Count<3) continue;
                bool moved = false;
                foreach (int id in piece) moved |= local[id].z-Crushed(local[id],p,q).z > .0002f;
                if (!moved) { Keep(piece); continue; }
                // Dark torn sides and grain lines set off the pale, broken wood.
                bool side = row==0 || row==Rows-1 || i==0 || i==Grooves.Length;
                bool streak = Mathf.Sin(row*2.7f+phase) > .7f && Mathf.Abs(i-3-1.5f*Mathf.Sin(row*5+phase)) < 2.3f;
                int shade = side || streak ? 0 : 1;
                for (int j=2; j<piece.Count; j++)
                    Facet(Crushed(local[piece[0]],p,q),Crushed(local[piece[j-1]],p,q),Crushed(local[piece[j]],p,q),shade);
            }
        }

        Vector3 Crushed(Vector3 v, Vector3 p, Vector3 q)
        {
            float t = Mathf.InverseLerp(p.z,q.z,v.y);
            float left=Mathf.Lerp(p.x,q.x,t), right=Mathf.Lerp(p.y,q.y,t);
            float across = right-left<.0001f ? 1 : Mathf.Abs(2*v.x-left-right)/(right-left);
            float up = Mathf.Abs(v.y)/height;
            // The rim breaks sharply between the outline and the first groove.
            float rim = Mathf.Clamp01((1-across)/(1-Grooves[^1])) *
                Mathf.Clamp01((1-up)/(1-Mathf.Cos(Mathf.PI/Rows)));
            if (rim==0) return v;
            float bowl = Mathf.Max(0,1-across*across)*Mathf.Max(0,1-up*up);
            float grain = 1 + .2f*Mathf.Sin(83*v.y+phase) + .1f*Mathf.Sin(17*v.x+47*v.y-phase);
            float face = -Mathf.Min(DeepestDent,crush*(.35f+.65f*bowl)*grain);
            // Keep a trace of the original layers so wales and planks do not flicker together.
            if (v.z>face) v.z = Mathf.Lerp(v.z,face+(v.z-face)*.06f,rim);
            return v;
        }

        // Both lips start exactly on the cut. The entire reveal runs into
        // the wood so nothing sticks out or hangs over a missing board.
        void Grain(int u, int v)
        {
            float facing = into.MultiplyVector(normals[u]+normals[v]).z*.5f;
            if (Mathf.Abs(facing)<.48f) return;
            float side=Mathf.Sign(facing);
            var a = local[u]; var b = local[v];
            Vector3 Inset(Vector3 p, float fraction)
            {
                float wear = .98f + .17f*Mathf.Sin(31*p.y+7*p.x) + .11f*Mathf.Cos(52*p.y-16*p.x);
                var inward = new Vector3(-p.x,-p.y,0).normalized;
                return p + inward*(bite*wear*fraction) - Vector3.forward*(side*thickness*.33f*fraction);
            }
            var depth = Vector3.back*(side*thickness*.62f);
            var c=Inset(a,.56f); var d=Inset(b,.56f);
            var e=Inset(a,1); var f=Inset(b,1);
            Facet(a,b,d,1); Facet(a,d,c,1);
            Facet(c,d,f,0); Facet(c,f,e,0);
            Facet(e,f,b+depth,0); Facet(e,b+depth,a+depth,0);
        }

        void Facet(Vector3 a, Vector3 b, Vector3 c, int shade)
        {
            // Scale up first. Unity rounds the normal of a tiny face to zero.
            var n = Vector3.Cross((b-a)*100,(c-a)*100).normalized;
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
                uv.Add(new Vector2(p.x*.8f + p.z, p.y*1.7f));
                if (bump) tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
            }
            Corner(a); Corner(b); Corner(c);
            // Both the hold and the exterior can look into a torn plank.
            normal = -normal;
            Corner(c); Corner(b); Corner(a);
        }
    }
}
