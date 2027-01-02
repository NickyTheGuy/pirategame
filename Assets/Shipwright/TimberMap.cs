using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // A fitted hull is one draw, including a live battery, sails, streamers
    // and rigging. Bucket cuts in the original deck space, so a pixel of
    // timber only tests nearby splinters. No per-frame mesh copies or bakes.
    internal sealed class TimberMap
    {
        const int Width=64, Stations=32, Heights=12, Cells=2*Stations*Heights;
        const int Record=3+BrokenTimber.Rows/2;
        static readonly int Table=Shader.PropertyToID("_TimberCuts"), Active=Shader.PropertyToID("_StrikeCount");
        readonly Material paint;
        readonly Transform root;
        readonly List<BrokenTimber> cuts=new();
        Vector4[] data;
        Texture2D table;
        SplitEdges edges;

        internal TimberMap(Transform root,Material paint)
        {
            this.root=root;
            this.paint=paint;
        }

        static int Station(float z)=>Mathf.Clamp(Mathf.FloorToInt(z*.5f)+16,0,Stations-1);
        static int Height(float y)=>Mathf.Clamp(Mathf.FloorToInt(y*.5f)+7,0,Heights-1);

        void Ensure(int size)
        {
            if(data!=null && data.Length>=size) return;
            int height=Mathf.NextPowerOfTwo((size+Width-1)/Width);
            if(table) Object.Destroy(table);
            table=new Texture2D(Width,height,TextureFormat.RGBAFloat,false,true)
                {name="Broken boards",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            data=new Vector4[Width*height];
            paint.SetTexture(Table,table);
        }

        internal void Show(HullDamage hull,WarshipPlan plan,Collider skin)
        {
            cuts.Clear();
            foreach(var cut in hull.Cuts)
                if(cut.Hits!=0) cuts.Add(new BrokenTimber(cut,hull.Ship,plan));
            paint.SetFloat(Active,cuts.Count);
            if(cuts.Count==0) { edges?.Clear(); return; }

            // Up to three cells along the rail and three in height per
            // side. The bow and stern can be visible from either beam.
            Ensure(Cells+(Record+18)*cuts.Count);
            Array.Clear(data,0,Cells);
            int head=Cells;
            foreach(var cut in cuts)
            {
                var p=cut.Point;
                var grain=TimberVariation.Grain(cut.Seed,p);
                int start=head;
                float code=cut.Patched ? -1 : cut.Rail ? 3 : cut.Through ? 2 : cut.Open ? 1 : .6f;
                data[head++]=new Vector4(p.x,p.y,p.z,code);
                data[head++]=new Vector4(cut.Face.x,cut.Face.z,cut.Low,BrokenTimber.Rows/(cut.High-cut.Low));
                for(int row=0;row<=BrokenTimber.Rows;row+=2)
                {
                    var a=cut.Rim(row);
                    var b=row==BrokenTimber.Rows ? a : cut.Rim(row+1);
                    data[head++]=new Vector4(a.x,a.y,b.x,b.y);
                }
                float span=cut.Rail ? 1.78f : 1.37f;
                int endY=Height(p.y+cut.High+.34f),endZ=Station(p.z+span);
                for(int side=0;side<2;side++)
                {
                    if((side==1 ? -p.x : p.x)>span) continue;
                    for(int y=Height(p.y+cut.Low-.35f);y<=endY;y++)
                    for(int z=Station(p.z-span);z<=endZ;z++)
                    {
                        int bucket=(side*Heights+y)*Stations+z;
                        data[head]=new Vector4(start,data[bucket].x,grain.x,grain.y);
                        data[bucket].x=head++;
                    }
                }
            }
            table.SetPixelData(data,0);
            table.Apply(false,false);
            if(root)
            {
                edges??=new SplitEdges(root,paint);
                edges.Draw(cuts,skin);
            }
        }

        internal void Close()
        {
            if(table) Object.Destroy(table);
            edges?.Close();
        }
    }
}
