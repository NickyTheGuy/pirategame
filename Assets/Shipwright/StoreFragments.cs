using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Read the same textured pieces as the intact stores. Split only at
    // construction seams on the cask and pin rail. Tear the rolled sail
    // along its warp and let the two bindings come away independently.
    internal sealed class StoreFragments
    {
        internal enum Kind { Stave, Hoop, Lid, Post, Pin, Hank, Beam, Cloth, Tie }
        internal readonly struct Part
        {
            internal readonly Kind Type;
            internal readonly Vector3 Centre,Normal;
            internal readonly int Start,End;

            internal Part(Kind type,Bounds bounds,int first,int end)
            {
                Type=type;
                Centre=bounds.center;
                Start=first;
                End=end;
                Normal=type switch
                {
                    Kind.Stave=>new Vector3(Centre.x,0,Centre.z).normalized,
                    Kind.Cloth=>new Vector3(Centre.x,Centre.y-.214f,0).normalized,
                    Kind.Hank or Kind.Post or Kind.Pin or Kind.Tie=>Vector3.forward,
                    _=>Vector3.up
                };
            }
        }

        internal readonly Part[] Parts;
        internal readonly Vector3[] Rest;
        internal readonly struct Surface
        {
            readonly Color32 colour;
            readonly Vector2 uv;
            readonly Color32 binding;

            internal Surface(Color32 pigment,Vector2 tex)
            {
                colour=pigment;
                uv=tex;
                binding=default;
            }
        }

        internal readonly Surface[] Pigment;
        internal readonly int[] Faces;

        // Authored layer zero is untextured iron or the hidden backing
        // under the staves. Layer two is cordage, three is the canvas roll.
        static (Kind type,int id) Group(StorePlan.Kind item,Vector3 a,Vector3 b,Vector3 c,Color32 paint)
        {
            var p=(a+b+c)/3;
            int Arc(float angle,int count) =>
                Mathf.FloorToInt(Mathf.Repeat(angle/(2*Mathf.PI),1)*count)%count;

            if(item==StorePlan.Kind.Barrel)
            {
                // Discard the solid inner liner. Its outside is made of
                // separate boards, with a planked head and a wooden bung.
                if(paint.a==0 && paint.r==88)return (default,-1);
                if(Mathf.Abs(p.y-.934f)<.001f || paint.a==0 && p.y>.92f)
                    return (Kind.Lid,p.z<-.111f ? 0 : p.z>.111f ? 2 : 1);
                if(paint.a==0)
                    return (Kind.Hoop,p.y<.17f ? 0 : p.y<.5f ? 1 : p.y<.8f ? 2 : 3);
                return (Kind.Stave,Arc(Mathf.Atan2(p.z,p.x),20));
            }
            if(item==StorePlan.Kind.PinRail)
            {
                if(paint.a==2)return (Kind.Hank,p.x<0 ? 0 : 1);
                float x=Mathf.Max(Mathf.Abs(a.x),Mathf.Max(Mathf.Abs(b.x),Mathf.Abs(c.x)));
                if(x>.54f)return (Kind.Beam,0);
                return (x<.32f ? Kind.Pin : Kind.Post,p.x<0 ? 0 : 1);
            }
            if(paint.a==3)return (Kind.Cloth,Arc(Mathf.Atan2(p.y-.214f,p.x),6));
            return (Kind.Tie,(p.z>0 ? 2 : 0)+(Mathf.Abs(p.z)>.6f ? 1 : 0));
        }

        internal StoreFragments(StorePlan.Kind kind,Mesh mesh)
        {
            var p=mesh.vertices;
            var dye=mesh.colors32;
            var uv=mesh.uv;
            var triangles=mesh.triangles;
            var groups=new Dictionary<(Kind type,int id),List<int>>();
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                var key=Group(kind,p[a],p[b],p[c],dye[a]);
                if(key.id<0)continue;
                if(!groups.TryGetValue(key,out var faces))groups.Add(key,faces=new List<int>());
                faces.Add(a); faces.Add(b); faces.Add(c);
            }
            var parts=new List<Part>(groups.Count);
            var points=new List<Vector3>(p.Length);
            var colours=new List<Surface>(p.Length);
            var indices=new List<int>(triangles.Length);
            var remap=new int[p.Length];
            foreach(var group in groups)
            {
                int start=points.Count;
                var bounds=new Bounds(p[group.Value[0]],Vector3.zero);
                foreach(int v in group.Value)
                {
                    // Only cut edges need a duplicate vertex.
                    if(remap[v]<=start)
                    {
                        points.Add(p[v]);
                        colours.Add(new Surface(dye[v],uv[v]));
                        remap[v]=points.Count;
                        bounds.Encapsulate(p[v]);
                    }
                    indices.Add(remap[v]-1);
                }
                parts.Add(new Part(group.Key.type,bounds,start,points.Count));
                for(int i=start;i<points.Count;i++)points[i]-=bounds.center;
            }
            Parts=parts.ToArray();
            Rest=points.ToArray();
            Pigment=colours.ToArray();
            Faces=indices.ToArray();
        }
    }
}
