using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // A separate six-sided tube for each bow stay. In the lighter display
        // meshes the 5 cm weld loses triangles and can join the two legs at
        // the knee of the head. Keep their original index ranges (including
        // the distant view), but give the two lines independent end rings.
        readonly struct BowSpan
        {
            internal readonly int total, first, tar, cord, stride;
            internal BowSpan(int total,int first,int tar,int cord,int stride=0)
            {
                this.total=total;
                this.first=first;
                this.tar=tar;
                this.cord=cord;
                this.stride=stride==0 ? tar+cord : stride;
            }
        }

        readonly struct BowGear
        {
            internal readonly BowSpan full,dock;
            internal readonly Vector3 plate,collar,eye,band;
            internal BowGear(BowSpan full,BowSpan dock,Vector3 plate,Vector3 collar,
                Vector3 eye=default,Vector3 band=default)
            {
                this.full=full;
                this.dock=dock;
                this.plate=plate;
                this.collar=collar;
                this.eye=eye;
                this.band=band;
            }
        }

        // Triangle counts and starts in BakeDock / Warships. Starboard
        // endpoints in deck metres, mirrored at the stem. Take the load
        // on the outside of the rail, clear of the catheads, head rails,
        // carving and spritsail yard. The small patrols retain their bobstay
        // eyes on the forefoot. The Spanish lateen boat has no bowsprit.
        static BowGear BowLeads(char fleet,int tier) => (fleet,tier) switch {
                ('B',1) => new(default,new(292812,156214,86,74,2278),
                    new(.1775f,-1.1831f,10.1414f),new(.088f,3.225f,13.172f),new(1.24f,1.405f,8.71f),new(.115f,3.824f,14.603f)),
                ('B',2) => new(default,new(368286,209072,92,66,2286),
                    new(.1738f,-1.3316f,12.5924f),new(.088f,3.746f,16.427f),new(1.83f,1.405f,10.6f),new(.115f,4.482f,18.137f)),
                ('B',3) => new(default,new(402515,247875,86,74,2178),
                    new(.107f,-1.242f,14.932f),new(.088f,4.506f,19.75f),new(1.822f,1.54f,12.6f),new(.115f,5.2f,21.234f)),
                ('P',2) => new(new(176350,88734,92,0),default,
                    new(1.896f,.486f,8.61f),new(.151f,3.31f,14.525f)),
                ('P',3) => new(new(207642,97862,92,0),default,
                    new(2.022f,.486f,10.147f),new(.157f,3.856f,16.659f)),
                ('P',4) => new(new(229210,107714,92,0),default,
                    new(2.282f,.486f,11.767f),new(.163f,4.431f,19.467f)),
                ('P',5) => new(new(311294,128254,92,0),default,
                    new(2.449f,.638f,13.194f),new(.169f,4.752f,19.742f)),
                ('P',6) => new(new(328102,153974,92,0),default,
                    new(2.852f,.638f,14.86f),new(.175f,5.32f,22.079f)),
                ('P',7) => new(new(359330,153294,92,0),default,
                    new(2.746f,.638f,16.738f),new(.181f,5.96f,26.88f)),
                ('P',8) => new(new(401790,194206,92,0),default,
                    new(2.703f,3.418f,19.13f),new(.187f,7.99f,29.422f)),
                ('P',9) => new(new(627196,268498,92,0),default,
                    new(3.747f,4.284f,20.55f),new(.193f,8.637f,35.114f)),
                ('B',4) => new(new(608602,470992,92,92),new(382878,279392,84,80),
                    new(2.623f,3.086f,13.992f),new(.215f,6.256f,21.558f),new(2.235f,3.53f,14.652f),new(.224f,6.037f,21.004f)),
                ('B',5) => new(new(747670,535810,92,92),new(470121,312420,78,84),
                    new(2.953f,3.086f,15.264f),new(.215f,6.584f,23.518f),new(2.497f,3.53f,15.984f),new(.224f,6.343f,22.914f)),
                ('B',6) => new(new(942200,638106,92,92),new(581312,363896,78,88),
                    new(3.095f,3.086f,16.96f),new(.215f,7.023f,26.131f),new(2.678f,3.53f,17.76f),new(.224f,6.751f,25.46f)),
                ('B',7) => new(new(1067710,725124,92,92),new(657283,414713,74,88),
                    new(3.415f,3.086f,18.656f),new(.215f,7.789f,29.547f),new(2.881f,3.53f,19.536f),new(.224f,7.159f,28.006f)),
                ('B',8) => new(new(1428404,952362,92,92),new(886446,558471,82,86),
                    new(3.795f,3.086f,20.352f),new(.215f,8.259f,32.233f),new(3.229f,3.53f,21.312f),new(.224f,7.567f,30.552f)),
                ('B',9) => new(new(1755104,1116668,92,92),new(1082956,660307,82,86),
                    new(4.349f,3.086f,22.472f),new(.215f,9.41f,36.945f),new(3.733f,3.53f,23.532f),new(.224f,7.836f,33.154f)),
                ('S',2) => new(new(201354,148346,92,0),new(128799,84040,80,0),
                    new(2.462f,.744f,10.488f),new(.105f,4.12f,18.938f)),
                ('S',3) => new(new(257740,187132,92,0),new(163444,105144,80,0),
                    new(2.814f,.744f,12.673f),new(.105f,4.12f,22.883f)),
                ('S',4) => new(new(491594,343166,92,92),new(301940,200257,80,88),
                    new(2.725f,3.086f,13.568f),new(.215f,6.576f,20.711f),new(2.315f,3.53f,14.208f),new(.224f,6.335f,20.187f)),
                ('S',5) => new(new(732038,523146,92,92),new(452256,308883,86,86),
                    new(3.014f,3.086f,15.264f),new(.215f,7.068f,23.3f),new(2.543f,3.53f,15.984f),new(.224f,6.793f,22.711f)),
                ('S',6) => new(new(876560,615298,92,92),new(533993,353199,84,84),
                    new(3.279f,3.086f,16.112f),new(.215f,7.314f,24.595f),new(2.774f,3.53f,16.872f),new(.224f,7.022f,23.973f)),
                ('S',7) => new(new(1107888,734862,92,92),new(686021,425776,82,82),
                    new(3.914f,3.086f,18.656f),new(.215f,8.424f,29.261f),new(3.297f,3.53f,19.536f),new(.224f,7.71f,27.758f)),
                ('S',8) => new(new(1416242,941656,92,92),new(906658,558914,86,86),
                    new(3.957f,3.086f,20.352f),new(.215f,8.952f,31.922f),new(3.371f,3.53f,21.312f),new(.224f,8.168f,30.281f)),
                ('S',9) => new(new(1988594,1106390,92,92),new(1266205,663010,84,92),
                    new(4.487f,3.086f,22.472f),new(.215f,9.613f,35.247f),new(3.783f,3.53f,23.532f),new(.224f,8.741f,33.435f)),
                _=>default
        };

        internal void RigLeads(byte[] data,Color32[] tags,HorizonRig.Layout layout)
        {
            int count=BitConverter.ToInt32(data,0);
            var points=MemoryMarshal.Cast<byte,Vertex>(data.AsSpan(24,count*20));
            var faces=MemoryMarshal.Cast<byte,int>(data.AsSpan(24+count*20,layout.near*4));
            var gear=BowLeads(fleet,tier);
            var span=layout.near==gear.full.total*3 ? gear.full : gear.dock;
            if(span.total!=0 && span.total*3==layout.near)
            {
                for(int k=0;k<2;k++)
                {
                    int side=k*2-1;
                    int start=3*(span.first+span.stride*k);
                    BowStay(points,faces.Slice(start,3*span.tar),tags,gear.plate,gear.collar,side);
                    if(span.cord>0)
                        BowStay(points,faces.Slice(start+3*span.tar,3*span.cord),tags,gear.eye,gear.band,side);
                }
            }
        }

        void BowStay(Span<Vertex> mesh,Span<int> faces,Color32[] tags,Vector3 a,Vector3 b,int side)
        {
            // The original eight cross sections are well separated in height
            // on every spar, even in the coarsest display. Check the rings
            // before touching anything in case the authored layout changes.
            float lo=float.MaxValue,hi=float.MinValue;
            var ids=new Dictionary<int,int>(48);
            var stain=mesh[faces[0]].colour;
            if(stain.r is not (53 or 56 or 197)) return;
            foreach(int i in faces)
            {
                if(!mesh[i].colour.Equals(stain)) return;
                var p=mesh[i].p;
                if(side*p.x<-.11f || p.z<6) return;
                lo=Mathf.Min(lo,p.y);
                hi=Mathf.Max(hi,p.y);
                if(!ids.ContainsKey(i)) ids.Add(i,ids.Count);
            }
            if(ids.Count>48 || hi-lo<2) return;
            Span<int> rings=stackalloc int[48];
            Span<Vector3> centers=stackalloc Vector3[8];
            Span<int> size=stackalloc int[8];
            centers.Clear();
            size.Clear();
            foreach(var pair in ids)
            {
                var p=mesh[pair.Key].p;
                int ring=Mathf.RoundToInt((p.y-lo)*7/(hi-lo));
                rings[pair.Value]=ring;
                centers[ring]+=p;
                size[ring]++;
            }
            for(int j=0;j<=7;j++)
            {
                if(size[j]<2 || size[j]>6) return;
                centers[j]/=size[j];
            }

            a.x*=side;
            b.x*=side;
            var rotate=Quaternion.FromToRotation(centers[7]-centers[0],b-a);
            Span<int> mapped=stackalloc int[48];
            foreach(var pair in ids)
            {
                var point=mesh[pair.Key];
                int ring=rings[pair.Value];
                float u=ring/7f;
                point.p=Vector3.Lerp(a,b,u)+Y*(rise-.035f*Mathf.Sin(Mathf.PI*u))+
                    rotate*(point.p-centers[ring]);
                mapped[pair.Value]=mesh.Length+vertices.Count;
                vertices.Add(point);
                normals.Add(tags[pair.Key]);
            }
            for(int i=0;i<faces.Length;i++) faces[i]=mapped[ids[faces[i]]];

            if(fleet=='B' && tier<4) return;
            var outboard=X*side;
            // A short through-bolt and a turned pad outside the shell.
            Round(a-outboard*.32f,a-.073f*outboard,.082f,.09f,Iron);
            Round(a-.096f*outboard,a+.064f*outboard,.139f,.114f,Walnut,12);
            Round(a+.057f*outboard,a+.081f*outboard,.091f,.080f,Iron);
            Round(a+.078f*outboard,a+.092f*outboard,.043f,.034f,Brass,8);

            // Seat each pair on one collar, just proud of the spar.
            if(side<0) return;
            var at=b-X*b.x;
            var axis=new Vector3(0,fleet=='P' ? .49f : tier<4 ? .30f : fleet=='B' ? .41f : .47f,1).normalized;
            float r=b.x+.021f;
            Round(at-axis*.116f,at+axis*.116f,r,r,Pitch,14);
            Round(at-axis*.038f,at+axis*.038f,r+.009f,r+.009f,Brass,14);
        }
    }
}
