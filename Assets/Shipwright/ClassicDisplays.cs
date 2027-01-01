using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // The first three patrols have a separate, recoloured mooring model.
        // Its 5 cm weld differs from the FBX. Follow the surviving edges of
        // the actual painted boards, without changing the distant index span.
        internal static DeckCarving ClassicDisplay(byte[] data,HorizonRig.Layout layout)
        {
            if(layout.key is not ("Dock/Rig/B1" or "Dock/Rig/B2" or "Dock/Rig/B3")) return null;
            return new DeckCarving(data,layout);
        }

        DeckCarving(byte[] data,HorizonRig.Layout layout) : this('B',layout.key[^1]-'0',0)
        {
            exhibitBow=true;
            CarveEnds();
            float limit=tier==1 ? 10.35f : tier==2 ? 12.85f : 14.85f;
            int count=BitConverter.ToInt32(data,0);
            var v=MemoryMarshal.Cast<byte,Vertex>(data.AsSpan(24,count*20));
            var t=MemoryMarshal.Cast<byte,int>(data.AsSpan(24+count*20,layout.near*4));
            var next=new Dictionary<(Vector3 low,Vector3 high,Color32 stain),(Vector3 low,Vector3 high,Color32 stain)>();
            var ends=new HashSet<(Vector3,Vector3,Color32)>();
            for(int i=0;i+5<t.Length;i+=3)
            {
                // Blender's paired quad triangles in BakeDock are ABC, DAC.
                if(t[i]!=t[i+4] || t[i+2]!=t[i+5]) continue;
                var col=v[t[i]].colour;
                bool post=col.a==7; // Oxide on the port cheeks
                bool wale=(col.r,col.g,col.b) is (246,180,65) or (167,85,33);
                if(!post && (col.a!=0 || !wale && (col.r,col.g,col.b) is not
                    ((24,69,104) or (210,154,65) or (141,37,36) or (185,91,41) or
                     (0,96,82) or (20,120,102) or (16,24,32) or (255,188,65) or
                     (189,94,25) or (241,223,175)))) continue;
                var a=v[t[i]].p; var b=v[t[i+1]].p;
                var c=v[t[i+2]].p; var d=v[t[i+3]].p;
                var centre=(a+b+c+d)*.25f;
                if(Abs(centre.x)<.60f || Abs(centre.z)>limit || centre.y< -1.85f ||
                    centre.y>2.7f || wale && centre.y>0) continue;
                var normal=Vector3.Cross(b-a,c-a);
                if(normal.x*Sign(centre.x)<=normal.magnitude*.48f) continue;
                if(Abs(a.z-b.z)<Abs(a.z-d.z)) (a,b,c,d)=(b,c,d,a);
                if(a.y>d.y) (a,b,c,d)=(d,c,b,a);
                if(a.z>b.z) (a,b,c,d)=(b,a,d,c);
                float height=d.y-a.y, span=b.z-a.z;
                if(Abs(d.z-a.z)>.099f || Abs(c.z-b.z)>.099f || c.z-d.z<.035f ||
                    c.y<=b.y || Abs(c.y-b.y-height)>.11f) continue;
                if(post ? height<.72f || span<.035f || span>.105f :
                    height<.035f || height>.32f || span<.14f || span>.56f) continue;
                next[(a,d,col)]=(b,c,col);
                ends.Add((b,c,col));
            }

            var edges=new List<Vector3>();
            foreach(var start in next.Keys)
            {
                if(ends.Contains(start)) continue;
                edges.Clear();
                var p=start;
                do { edges.Add(p.low); edges.Add(p.high); }
                while(next.TryGetValue(p,out p));
                if(start.stain.a==7)
                {
                    var middle=(start.low+start.high+edges[^2]+edges[^1])*.25f;
                    var outboard=X*Sign(middle.x);
                    float width=edges[^2].z-start.low.z;
                    Beam((start.low+edges[^2])*.5f+outboard*.007f,
                        (start.high+edges[^1])*.5f+outboard*.007f,.033f,width*.86f,new Color32(148,49,32,0),.01f);
                    Round(middle+outboard*.019f,middle+outboard*.035f,.018f,.011f,Brass,8);
                    continue;
                }
                if(edges.Count<6) continue;
                var run=new HullCourses.Run {paint=start.stain,moulding=start.high.y-start.low.y<.13f};
                int phase=RoundToInt(start.low.y*113+7*tier);
                var line=edges.ToArray();
                int first=0;
                for(int i=2;i<line.Length;i+=2)
                {
                    if(i<line.Length-2 && (run.moulding || line[i].z-line[first].z<3.5f+Repeat(phase*.17f,2))) continue;
                    CarveCourse(line,first,i,0,1,phase,run,null);
                    first=i;
                    phase+=47;
                }
            }
        }
    }
}
