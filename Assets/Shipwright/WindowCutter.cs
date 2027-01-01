using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A convex prism starting just outside the glazing and ending just
    // beyond the inside trim. Planes face the clear part of the opening.
    internal sealed class LightOpening
    {
        internal readonly Vector3 low, high, centre, through;
        internal readonly Vector3[] rim;
        internal readonly Plane[] planes;

        internal LightOpening(Vector3[] rim,Vector3 centre,Vector3 through,float front)
        {
            this.centre=centre; this.through=through; this.rim=rim;
            int count=rim.Length;
            planes=new Plane[count+2];
            var direction=through.normalized;
            var outer=rim[0]-direction*front;
            var inner=rim[0]+through;
            var normal=Vector3.Cross(rim[1]-rim[0],rim[2]-rim[1]).normalized;
            if(Vector3.Dot(normal,through)<0) normal=-normal;
            planes[0]=new Plane(normal,outer);
            planes[1]=new Plane(-normal,inner);
            low=Vector3.Min(outer,inner);
            high=Vector3.Max(outer,inner);
            for(int i=0;i<count;i++)
            {
                var a=rim[i];
                var b=rim[(i+1)%count];
                var n=Vector3.Cross(through,b-a).normalized;
                if(Vector3.Dot(centre-a,n)<0) n=-n;
                planes[i+2]=new Plane(n,a);
                low=Vector3.Min(low,Vector3.Min(a-direction*front,a+through));
                high=Vector3.Max(high,Vector3.Max(a-direction*front,a+through));
            }
        }
    }

    // Subtract the union of the lights. Each remaining vertex is returned as
    // barycentric weights so FBX and packed hulls can preserve their own UVs,
    // materials and normals. All scratch polygons are reused across the hull.
    internal sealed class WindowCutter
    {
        internal readonly List<Vector3> kept=new(54);
        readonly List<LightOpening> windows;
        readonly int[] visited;
        readonly List<int>[] grid;
        readonly Vector3 low,high;
        readonly int width,height;
        internal readonly float fore;
        int stamp;

        // Each polygon in either list ends with a zero vector. Vertex weights
        // sum to 1, including at intersection points, so this cannot be a corner.
        List<Vector3> source=new(64), target=new(64);
        List<Vector3> inside=new(24), split=new(24);

        internal WindowCutter(List<LightOpening> windows)
        {
            this.windows=windows;
            visited=new int[windows.Count];
            if(windows.Count==0) { fore=float.NegativeInfinity; return; }
            low=windows[0].low;
            high=windows[0].high;
            foreach(var w in windows)
            {
                low=Vector3.Min(low,w.low); high=Vector3.Max(high,w.high);
            }
            fore=high.z;
            // One-metre cells contain just the nearby lights, even on the
            // three-deckers. A deep gallery may span more than one cell.
            width=(int)(high.x-low.x)+1;
            height=(int)(high.y-low.y)+1;
            grid=new List<int>[width*height*((int)(high.z-low.z)+1)];
            for(int i=0;i<windows.Count;i++)
            {
                var lo=windows[i].low-low; var hi=windows[i].high-low;
                for(int z=(int)lo.z;z<=(int)hi.z;z++)
                for(int y=(int)lo.y;y<=(int)hi.y;y++)
                for(int x=(int)lo.x;x<=(int)hi.x;x++)
                    (grid[Index(x,y,z)]??=new List<int>(4)).Add(i);
            }
        }

        int Index(int x,int y,int z)=>(z*height+y)*width+x;

        internal bool Cut(Vector3 a,Vector3 b,Vector3 c)
        {
            if(a.z>fore && b.z>fore && c.z>fore) return false;
            var min=Vector3.Min(a,Vector3.Min(b,c));
            if(min.y>high.y || min.x>high.x) return false;
            var max=Vector3.Max(a,Vector3.Max(b,c));
            if(max.y<low.y || max.x<low.x || max.z<low.z) return false;
            var lo=Vector3.Max(min,low)-low;
            var hi=Vector3.Min(max,high)-low;
            stamp++;
            bool touched=false;
            for(int z=(int)lo.z;z<=(int)hi.z;z++)
            for(int y=(int)lo.y;y<=(int)hi.y;y++)
            for(int x=(int)lo.x;x<=(int)hi.x;x++)
            {
                var cell=grid[Index(x,y,z)];
                if(cell==null) continue;
                foreach(int i in cell)
                {
                    if(visited[i]==stamp) continue;
                    visited[i]=stamp;
                    var w=windows[i];
                    if(min.x>w.high.x || min.y>w.high.y || min.z>w.high.z ||
                        max.x<w.low.x || max.y<w.low.y || max.z<w.low.z) continue;
                    if(!touched)
                    {
                        source.Clear();
                        source.Add(Vector3.right); source.Add(Vector3.up);
                        source.Add(Vector3.forward); source.Add(Vector3.zero);
                    }
                    target.Clear();
                    bool changed=false;
                    int start=0;
                    for(int end=0;end<source.Count;end++)
                    {
                        if(source[end].sqrMagnitude>0) continue;
                        int offset=target.Count;
                        if(Trim(w,start,end,a,b,c)) changed=true;
                        else
                        {
                            target.RemoveRange(offset,target.Count-offset);
                            for(int j=start;j<=end;j++) target.Add(source[j]);
                        }
                        start=end+1;
                    }
                    if(!changed) continue;
                    touched=true;
                    (source,target)=(target,source);
                    if(source.Count==0) { kept.Clear(); return true; }
                }
            }
            if(!touched) return false;
            kept.Clear();
            // Triangulate only at the end, otherwise long flat transom faces
            // fragment into thin slivers each time they pass another light.
            int first=0;
            for(int i=0;i<source.Count;i++)
            {
                if(source[i].sqrMagnitude==0) { first=i+1; continue; }
                if(i<first+2) continue;
                var u=source[first]; var v=source[i-1]; var w=source[i];
                if(Vector3.Cross(v-u,w-u).sqrMagnitude<1e-18f) continue;
                kept.Add(u); kept.Add(v); kept.Add(w);
            }
            return true;
        }

        bool Trim(LightOpening w,int first,int end,Vector3 a,Vector3 b,Vector3 c)
        {
            inside.Clear();
            for(int i=first;i<end;i++) inside.Add(source[i]);
            foreach(var plane in w.planes)
            {
                var d=new Vector3(plane.GetDistanceToPoint(a),plane.GetDistanceToPoint(b),
                    plane.GetDistanceToPoint(c));
                bool anyIn=false,anyOut=false;
                foreach(var p in inside)
                {
                    if(Vector3.Dot(d,p)>=0) anyIn=true;
                    else anyOut=true;
                }
                if(!anyIn) return false;
                if(!anyOut) continue;
                int from=target.Count;
                split.Clear();
                var prev=inside[^1];
                float last=Vector3.Dot(d,prev);
                foreach(var p in inside)
                {
                    float f=Vector3.Dot(d,p);
                    if((last<0 && f>0) || (last>0 && f<0))
                    {
                        var cut=Vector3.LerpUnclamped(prev,p,last/(last-f));
                        target.Add(cut);
                        split.Add(cut);
                    }
                    if(f<=0) target.Add(p);
                    if(f>=0) split.Add(p);
                    prev=p;
                    last=f;
                }
                if(split.Count<3) return false;
                if(target.Count>=from+3) target.Add(Vector3.zero);
                else target.RemoveRange(from,target.Count-from);
                (inside,split)=(split,inside);
            }
            return true;
        }
    }
}
