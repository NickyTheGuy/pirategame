using System;
using System.Collections.Generic;
using Unity.Burst;
using UnityEngine;

namespace PirateGame
{
    // Each flag owns a sewing pattern. The order of these pulls matters
    // because a link reads both ends after the previous link moved them.
    [BurstCompile]
    internal sealed class WindCloth
    {
        readonly struct Link
        {
            internal readonly int A,B;
            internal readonly float Length;
            internal readonly bool Pinned;

            internal Link(int a,int b,float length,bool pinned)
            {
                A=a; B=b; Length=length; Pinned=pinned;
            }
        }

        readonly Link[] links;
        readonly int count;

        internal WindCloth(Vector3[] pattern,int stride)
        {
            count=pattern.Length;
            if(stride<2 || count%stride!=0)throw new ArgumentException(nameof(stride));
            var seams=new List<Link>();
            void Add(int a,int b)=>seams.Add(new Link(a,b,Vector3.Distance(pattern[a],pattern[b]),a%stride==0));
            for(int k=1;k<count;k++)
            {
                int i=k%stride;
                if(i==0)continue;
                Add(k-1,k);
                if(k>=stride) { Add(k-stride,k); Add(k-stride-1,k); }
                if(k<count-stride) Add(k+stride-1,k);
                if(i>1) Add(k-2,k);
            }
            links=seams.ToArray();
        }

        internal unsafe void Relax(Vector3[] cloth,int passes)
        {
            if(cloth.Length!=count)throw new ArgumentException(nameof(cloth));
            // The indices were checked against the same size when sewing.
            // Nothing is retained by the synchronous kernel.
            fixed(Vector3* points=cloth)
            fixed(Link* seams=links)
                Pull(points,seams,links.Length,passes);
        }

        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        static unsafe void Pull(Vector3* cloth,Link* edges,int size,int passes)
        {
            for(int pass=0;pass<passes;pass++)
            for(int i=0;i<size;i++)
            {
                ref readonly var link=ref edges[i];
                ref var a=ref cloth[link.A];
                ref var b=ref cloth[link.B];
                float x=b.x-a.x,y=b.y-a.y,z=b.z-a.z;
                // Match the expression precision and float stores of the
                // original solver. Even tiny errors add up on a long tack.
                float distance=Mathf.Sqrt((float)((double)x*x+(double)y*y+(double)z*z));
                if(distance<.0001f) continue;
                float pull=(float)(1-(double)link.Length/distance);
                x*=pull; y*=pull; z*=pull;
                if(!link.Pinned)
                {
                    x*=.5f; y*=.5f; z*=.5f;
                    a.x+=x; a.y+=y; a.z+=z;
                }
                b.x-=x; b.y-=y; b.z-=z;
            }
        }
    }
}
