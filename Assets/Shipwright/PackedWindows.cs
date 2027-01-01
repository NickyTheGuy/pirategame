using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        readonly List<int> covered=new();

        // Keep the imported vertex order (rig, collisions, damage and distant
        // triangles refer to it). Only the near draw substitutes the clipped
        // faces, with the new boundary vertices in the existing carving stream.
        internal void CutWindows(byte[] data,Color32[] tags,HorizonRig.Layout layout)
        {
            if(openings.Count==0) return;
            var cutter=new WindowCutter(openings);
            int count=BitConverter.ToInt32(data,0);
            var points=MemoryMarshal.Cast<byte,Vertex>(data.AsSpan(24,count*20));
            RetirePaintedGlass(points);
            var faces=MemoryMarshal.Cast<byte,int>(data.AsSpan(24+count*20,layout.near*4));
            float limit=cutter.fore;
            int finish=indices.Count;
            int old=0,oldCount=covered.Count;
            for(int i=0;i<faces.Length;i+=3)
            {
                // The removed hold fittings are ordered by source index.
                if(old<oldCount && covered[old]==i) { old++; continue; }
                int a=faces[i],b=faces[i+1],c=faces[i+2];
                // RigLeads can retarget rope faces to points in the appended
                // carving stream. Only imported hull vertices belong here.
                if(a>=count || b>=count || c>=count) continue;
                if(points[a].p.z>limit && points[b].p.z>limit && points[c].p.z>limit) continue;
                if(tags[a].r!=0 || tags[b].r!=0 || tags[c].r!=0) continue;
                if(!cutter.Cut(points[a].p,points[b].p,points[c].p)) continue;
                covered.Add(i);
                Reface(cutter.kept,points[a],points[b],points[c],tags[a],tags[b],tags[c]);
            }
            // Include the raised strakes and trim. Exclude furniture, the
            // cabin doors and the mullions on the outside of the new glass.
            for(int i=afterLights;i<finish;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if(!cutter.Cut(vertices[a].p,vertices[b].p,vertices[c].p)) continue;
                indices[i+1]=indices[i+2]=a;
                Reface(cutter.kept,vertices[a],vertices[b],vertices[c],normals[a],normals[b],normals[c]);
            }
        }

        // The original naval galleries have baked amber or blue glass in
        // the planking. Give the narrow strips left BETWEEN openings a wood
        // finish. Use the hull's own palette and station, excluding lanterns.
        void RetirePaintedGlass(Span<Vertex> points)
        {
            if(fleet=='P' || fleet=='B' && tier<=3 || fleet=='S' && tier==1) return;
            int tint=fleet=='S' ? tier==2 || tier%2==1 && tier>=5 ? 0xffcb71 : 0x369ca4 :
                tier switch {4=>0x2e798c,5=>0xed9842,6=>0x477789,7=>0x348094,8=>0x338897,_=>0xb76a32};
            var counter=fleet=='B' ? AdmiraltyCounters[tier-1] : ArmadaCounters[tier-1];
            float end=counter.aft+5.5f;
            float top=rise+(fleet=='S' && tier<=3 ? 0 : 2.1f);
            for(int i=0;i<points.Length;i++)
            {
                ref var p=ref points[i];
                if(p.p.z>end || p.p.y>top || p.p.y<rise-4.6f || p.colour.a!=0) continue;
                if(((p.colour.r<<16)|(p.colour.g<<8)|p.colour.b)==tint)
                {
                    p.colour=Walnut;
                    p.uv=0x4000;
                }
            }
        }

        internal void OmitWindows(NativeArray<int> destination,int first,int remove)
        {
            foreach(int index in covered)
            {
                if(index>=first && index<first+remove) continue;
                int i=index<first ? index : index-remove;
                destination[i+1]=destination[i+2]=destination[i];
            }
        }

        // Binary16 atlas UVs may be negative or tiled. Interpolate in float
        // and keep the material slice and packed rig binding of the source.
        static Vector2 TexturePoint(uint code) =>
            new(HalfToFloat((ushort)code),HalfToFloat((ushort)(code>>16)));

        static Color32 MixVertex(Color32 a,Color32 b,Color32 c,Vector3 w)
        {
            byte Blend(byte x,byte y,byte z)=>(byte)Clamp(RoundToInt(x*w.x+y*w.y+z*w.z),0,255);
            return new Color32(Blend(a.r,b.r,c.r),Blend(a.g,b.g,c.g),Blend(a.b,b.b,c.b),Blend(a.a,b.a,c.a));
        }

        void Reface(List<Vector3> kept,Vertex a,Vertex b,Vertex c,Color32 ta,Color32 tb,Color32 tc)
        {
            if(kept.Count==0) return;
            bool constant=a.uv==b.uv && b.uv==c.uv;
            Vector2 ua=default,ub=default,uc=default;
            if(!constant)
            {
                ua=TexturePoint(a.uv); ub=TexturePoint(b.uv); uc=TexturePoint(c.uv);
            }
            int Corner(Vector3 w)
            {
                uint code=a.uv;
                if(!constant)
                {
                    var texture=ua*w.x+ub*w.y+uc*w.z;
                    code=FloatToHalf(texture.x) | ((uint)FloatToHalf(texture.y)<<16);
                }
                vertices.Add(new Vertex {p=a.p*w.x+b.p*w.y+c.p*w.z,
                    colour=MixVertex(a.colour,b.colour,c.colour,w),uv=code});
                normals.Add(MixVertex(ta,tb,tc,w));
                return vertices.Count-1;
            }

            int root=-1,last=-1;
            for(int i=0;i<kept.Count;i+=3)
            {
                if(i==0 || !kept[i].Equals(kept[i-3])) root=Corner(kept[i]);
                int second=i>0 && kept[i+1].Equals(kept[i-1]) ? last : Corner(kept[i+1]);
                last=Corner(kept[i+2]);
                Tri(root,second,last);
            }
        }
    }
}
