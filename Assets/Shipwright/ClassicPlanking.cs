using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // The Jackal and the three original patrols have individual strake runs
    // in their FBXs. Recut only the exposed faces, in their original paint
    // slots, so a bore never has to pass through a second decorative shell.
    internal sealed class ClassicPlanking
    {
        readonly struct Corner
        {
            internal readonly Vector3 p;
            internal readonly Vector2 uv;
            internal Corner(Vector3 point, Vector2 tex) { p=point; uv=tex; }
            internal Corner Towards(Corner b, float t, Vector3 lift=default) =>
                new(Vector3.Lerp(p,b.p,t)+lift,Vector2.Lerp(uv,b.uv,t));
        }

        readonly struct End
        {
            internal readonly int low, high, face;
            internal End(int low,int high,int face)
            { this.low=low; this.high=high; this.face=face; }
        }

        readonly List<Vector3> points=new(), normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int>[] slots;
        readonly Vector3[] deck;
        readonly Vector3 across;
        readonly Dictionary<(Vector3,Vector3),End> diagonals=new();
        readonly HashSet<(Vector3,Vector3)> starts=new(), ends=new();
        readonly List<(End left,End right)> panels=new();
        readonly bool jackal, ports, wales, bulwarks;
        readonly int brass;
        int added;

        internal static Mesh Shape(MeshFilter part,Material[] paint) =>
            Shape(part,paint,part.transform.localToWorldMatrix);

        internal static Mesh Shape(MeshFilter part,Material[] paint,Matrix4x4 frame)
        {
            string name=part.name;
            bool counter=name is "Counter - solid stern" or "Patrol | low taffrail and two stern lamps"
                or "Gallery | raked mouldings" or "Gallery | carved counter";
            if(!counter && !name.EndsWith("shell") && !name.EndsWith("strakes") &&
                !name.EndsWith("wales and gilding") && !name.EndsWith("rubbing wales") &&
                !name.EndsWith("bulwarks") && !name.EndsWith("open gunports")) return null;
            var source=part.sharedMesh;
            if(!source.isReadable || source.name.EndsWith(" moulded") || source.subMeshCount!=paint.Length ||
                !source.HasVertexAttribute(VertexAttribute.Normal) ||
                !source.HasVertexAttribute(VertexAttribute.TexCoord0)) return null;
            return new ClassicPlanking(part,paint,frame,counter).Finish(source);
        }

        ClassicPlanking(MeshFilter part,Material[] paint,Matrix4x4 frame,bool counter)
        {
            var source=part.sharedMesh;
            string name=part.name;
            jackal=name.Contains(" - ");
            ports=name.EndsWith("open gunports");
            wales=name.EndsWith("rubbing wales") || name.EndsWith("wales and gilding");
            bulwarks=name.EndsWith("bulwarks");
            brass=System.Array.FindIndex(paint,m=>m && m.name=="Brass");
            source.GetVertices(points);
            source.GetNormals(normals);
            source.GetUVs(0,uv);
            deck=new Vector3[points.Count];
            for(int i=0;i<deck.Length;i++) deck[i]=frame.MultiplyPoint3x4(points[i]);
            across=frame.inverse.MultiplyVector(Vector3.right);
            slots=new List<int>[paint.Length];
            for(int i=0;i<slots.Length;i++)
            {
                slots[i]=new List<int>();
                source.GetTriangles(slots[i],i);
            }
            if(!counter)
                for(int i=0;i<slots.Length;i++)
                    if(paint[i]) Cut(slots[i],paint[i].name);
            if(counter || bulwarks) OpenLights(frame);
        }

        // The two galleries are separate FBX parts on the brigantine. Both
        // and the bulwark behind them need the same set of clear sight lines.
        // These cutters are used only when binding a model, on the main thread.
        static readonly Dictionary<string,WindowCutter> lights=new();
        void OpenLights(Matrix4x4 frame)
        {
            // The patrol mesh names are shared between sizes. Their aft stations
            // are distinct (-10.5, -13 and -15 m), even with the mouldings.
            float aft=0;
            if(!jackal)
                foreach(var p in deck) aft=Mathf.Min(aft,p.z);
            string key=jackal ? "P1" : aft< -14 ? "B3" : aft< -12 ? "B2" : "B1";
            if(!lights.TryGetValue(key,out var cutter))
                lights.Add(key,cutter=new WindowCutter(new DeckCarving(key).openings));

            // Include the relief added by Cut as well as the original inner
            // wall. Keep intact faces in place, appending replacements after
            // the original index span so they are never processed twice.
            Vector3 Position(int i)=>i<deck.Length ? deck[i] : frame.MultiplyPoint3x4(points[i]);
            var corners=new Dictionary<Vector3,int>();
            foreach(var faces in slots)
            {
                int count=faces.Count, write=0;
                for(int i=0;i<count;i+=3)
                {
                    int a=faces[i],b=faces[i+1],c=faces[i+2];
                    if(!cutter.Cut(Position(a),Position(b),Position(c)))
                    {
                        if(write<i) { faces[write]=a; faces[write+1]=b; faces[write+2]=c; }
                        write+=3;
                        continue;
                    }
                    added++;
                    corners.Clear();
                    foreach(var w in cutter.kept)
                    {
                        if(w.Equals(Vector3.right)) faces.Add(a);
                        else if(w.Equals(Vector3.up)) faces.Add(b);
                        else if(w.Equals(Vector3.forward)) faces.Add(c);
                        else
                        {
                            if(!corners.TryGetValue(w,out int index))
                            {
                                corners.Add(w,index=points.Count);
                                points.Add(points[a]*w.x+points[b]*w.y+points[c]*w.z);
                                normals.Add((normals[a]*w.x+normals[b]*w.y+normals[c]*w.z).normalized);
                                uv.Add(uv[a]*w.x+uv[b]*w.y+uv[c]*w.z);
                            }
                            faces.Add(index);
                        }
                    }
                }
                faces.RemoveRange(write,count-write);
            }
        }

        Mesh Finish(Mesh source)
        {
            if(added==0) return null;
            var result=new Mesh {name=source.name+" moulded",
                indexFormat=points.Count>65534 ? IndexFormat.UInt32 : IndexFormat.UInt16};
            result.SetVertices(points);
            result.SetNormals(normals);
            result.SetUVs(0,uv);
            result.subMeshCount=slots.Length;
            for(int i=0;i<slots.Length;i++) result.SetTriangles(slots[i],i,false);
            result.RecalculateBounds();
            if(source.HasVertexAttribute(VertexAttribute.Tangent)) result.RecalculateTangents();
            return result;
        }

        (Vector3,Vector3) Edge(End end) => (deck[end.low],deck[end.high]);

        // Find both halves of a broadside quad by its diagonal. Use positions
        // instead of triangle order or shared indices: the importer splits UVs
        // and can reorder faces. Unpaired triangles retain the original surface.
        void Cut(List<int> faces,string stain)
        {
            bool post=ports && stain=="Oxide" || jackal && bulwarks && stain=="Brass";
            if(ports && !post && stain!="Cider") return;
            if(bulwarks && !jackal && stain is not ("Navy" or "Ivory oak" or "Midnight" or "Braid" or "Honey")) return;
            diagonals.Clear(); panels.Clear(); starts.Clear(); ends.Clear();
            int count=faces.Count;
            for(int i=0;i<count;i+=3)
            {
                int a=faces[i],b=faces[i+1],c=faces[i+2];
                var centre=(deck[a]+deck[b]+deck[c])/3;
                if(Mathf.Abs(centre.x)<.32f || centre.y< -1.85f) continue;
                var normal=Normal(points[b]-points[a],points[c]-points[a]);
                if(Vector3.Dot(normal,across.normalized)*Mathf.Sign(centre.x)<.48f) continue;
                if(!Upright(a,b,i,c,post) && !Upright(b,c,i,a,post)) Upright(c,a,i,b,post);
            }
            float lift=post ? .021f : wales ? .009f : ports ? .016f : bulwarks ? .017f : .024f;
            foreach(var (left,right) in panels)
            {
                ShapeFace(faces,left,right,lift,post);
                faces[left.face]=faces[right.face]=-1;
            }
            if(panels.Count==0) return;
            int next=0;
            for(int i=0;i<faces.Count;i+=3)
            {
                if(faces[i]<0) continue;
                for(int j=0;j<3;j++) faces[next++]=faces[i+j];
            }
            faces.RemoveRange(next,faces.Count-next);
        }

        bool Upright(int a,int b,int face,int other,bool post)
        {
            var d=deck[b]-deck[a];
            float h=Mathf.Abs(d.y);
            if(Mathf.Abs(d.z)>Mathf.Min(.095f,h*.52f) ||
                (post ? h<.72f : h<.036f || h>.32f)) return false;
            var p=deck[other];
            float run=Mathf.Abs(p.z-(deck[a].z+deck[b].z)*.5f);
            if(post ? run<.04f || run>.10f : run<.14f || run>.56f) return false;
            var end=d.y>0 ? new End(a,b,face) : new End(b,a,face);
            // The diagonal joins opposite edges of the board.
            var q=Mathf.Abs(p.y-deck[a].y)>Mathf.Abs(p.y-deck[b].y) ? deck[a] : deck[b];
            bool first=q.z<p.z;
            var key=first ? (q,p) : (p,q);
            if(!diagonals.Remove(key,out var mate)) diagonals.Add(key,end);
            else
            {
                var left=first ? end : mate;
                var right=first ? mate : end;
                if(deck[right.low].z-deck[left.low].z<.03f) return true;
                panels.Add((left,right));
                starts.Add(Edge(left));
                ends.Add(Edge(right));
            }
            return true;
        }

        // Stagger the butt joints. Adjacent loft sections within one plank
        // meet at their full projection with no false vertical seam.
        bool Joint(End end)
        {
            var p=(deck[end.low]+deck[end.high])*.5f;
            return Mathf.Repeat(p.z+1.49f*Mathf.Round(p.y*4.5f),4.19f)<.32f;
        }

        Corner At(int i) => new(points[i],uv[i]);

        void ShapeFace(List<int> faces,End left,End right,float depth,bool post)
        {
            var a=At(left.low); var b=At(right.low);
            var c=At(right.high); var d=At(left.high);
            var outboard=across*Mathf.Sign(deck[left.low].x);
            float span=deck[right.low].z-deck[left.low].z;
            float inset=(post ? .012f : .021f)/span;
            float start=post || !ends.Contains(Edge(left)) || Joint(left) ? inset : 0;
            float end=post || !starts.Contains(Edge(right)) || Joint(right) ? 1-inset : 1;
            float trim=post ? .041f : wales ? .16f : .092f;
            var lift=outboard*depth;
            Corner Face(float u,float v) => a.Towards(b,u).Towards(d.Towards(c,u),v,lift);
            var e=Face(start,trim); var f=Face(end,trim);
            var g=Face(end,1-trim); var h=Face(start,1-trim);
            Quad(faces,e,f,g,h,outboard);
            Quad(faces,a,b,f,e,outboard);
            Quad(faces,h,g,c,d,outboard);
            if(start>0) Quad(faces,a,e,h,d,outboard);
            if(end<1) Quad(faces,f,b,c,g,outboard);
            if(!post || brass<0) return;
            // A raised lozenge sits between the existing bolts, fully on
            // the cheek of the gunport and clear of its open throat.
            var low=Face(.5f,.433f); var high=Face(.5f,.567f);
            var aft=Face(.28f,.50f); var fore=Face(.72f,.50f);
            var tip=low.Towards(high,.5f,outboard*.014f);
            Triangle(slots[brass],low,fore,tip,outboard);
            Triangle(slots[brass],fore,high,tip,outboard);
            Triangle(slots[brass],high,aft,tip,outboard);
            Triangle(slots[brass],aft,low,tip,outboard);
        }

        // Some FBX children carry their unit conversion in the transform.
        static Vector3 Normal(Vector3 u,Vector3 v)
        {
            var n=Vector3.Cross(u,v);
            return n.sqrMagnitude>1e-24f ? n/n.magnitude : Vector3.zero;
        }

        void Vertex(Corner a,Vector3 n)
        {
            points.Add(a.p); normals.Add(n); uv.Add(a.uv);
        }

        void Triangle(List<int> faces,Corner a,Corner b,Corner c,Vector3 outward)
        {
            int i=points.Count;
            var n=Normal(b.p-a.p,c.p-a.p);
            if(Vector3.Dot(n,outward)<0) { n=-n; (a,b)=(b,a); }
            Vertex(a,n); Vertex(b,n); Vertex(c,n);
            faces.Add(i); faces.Add(i+1); faces.Add(i+2);
        }

        void Quad(List<int> faces,Corner a,Corner b,Corner c,Corner d,Vector3 outward)
        {
            int i=points.Count;
            var n=Normal(c.p-a.p,d.p-b.p);
            if(Vector3.Dot(n,outward)<0) { n=-n; (b,d)=(d,b); }
            Vertex(a,n); Vertex(b,n); Vertex(c,n); Vertex(d,n);
            faces.Add(i); faces.Add(i+1); faces.Add(i+2);
            faces.Add(i+2); faces.Add(i+3); faces.Add(i);
            added++;
        }
    }
}
