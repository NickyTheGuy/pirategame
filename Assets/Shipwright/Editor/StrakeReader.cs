using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // Read the original sweeps once at import. The dock display rounds naval
    // parts to 5 cm, so use the 5 mm combat source for both sets of stations.
    static class StrakeReader
    {
        struct Edge
        {
            public Vector3 outer,inner;
            public float Thickness=>Abs(outer.x-inner.x);
            public Edge(Vector3 a,Vector3 b)
            {
                outer=Abs(a.x)>Abs(b.x) ? a : b;
                inner=Abs(a.x)>Abs(b.x) ? b : a;
            }
        }

        // Body.py, Hull.py and Casco.py sweep four-sided stock. Its top
        // and bottom faces each have two athwartship edges, with a single
        // connecting face between them. Check all four corners by position
        // because UV seams can give adjacent faces different vertex indices.
        struct Face
        {
            public Vector3 a,b,c,d;
            public bool Has(Vector3 p)=>a.Equals(p) || b.Equals(p) || c.Equals(p) || d.Equals(p);
            static bool Across(Vector3 p,Vector3 q)=>p.z==q.z && p.y==q.y && p.x*q.x>0;
            public bool Edges(out Edge start,out Edge end)
            {
                start=end=default;
                if(Across(a,b) && Across(c,d)) { start=new Edge(a,b); end=new Edge(c,d); }
                else if(Across(a,d) && Across(b,c)) { start=new Edge(a,d); end=new Edge(b,c); }
                else return false;
                if(start.outer.z>end.outer.z) (start,end)=(end,start);
                return end.outer.z-start.outer.z>.012f;
            }
        }

        static bool Stock(bool pirate,float width,float height,bool below,out bool trim)
        {
            // Width is the mean of the four measured thicknesses. The
            // lower pirate lap has an extra 13 mm of land on its upper edge.
            trim=false;
            if(pirate)
            {
                if(Abs(width-.1485f)<.0004f) return true;
                if(Abs(width-.164f)<.0004f && height>.04f) return true;
                trim=true;
                return Abs(width-.154f)<.0004f || Abs(width-.167f)<.0004f ||
                    Abs(width-.163f)<.0004f || Abs(width-.139f)<.0004f ||
                    Abs(width-.113f)<.0004f || Abs(width-.266f)<.0004f ||
                    Abs(width-.164f)<.0004f && height<.04f;
            }
            // Naval source coordinates are quantised to 5 mm. Match both
            // scantlings so the cut ends of the deck planks never qualify.
            bool Is(float w,float h)=>Abs(width-w)<.0051f && Abs(height-h)<.0051f;
            if(Is(.192f,.102f) || Is(.192f,.193f) || Is(.192f,.203f) || Is(.192f,.21f) ||
                Is(.192f,.247f) || Is(.192f,.407f) || Is(.192f,.286f) || Is(.192f,.307f) ||
                Is(.192f,.88f)) return true;
            trim=true;
            if(Is(.185f,.22f) || Is(.186f,.045f) || Is(.138f,.116f) || Is(.131f,.168f) ||
                Is(.138f,.046f) || Is(.078f,.066f) || Is(.13f,.151f) || Is(.099f,.114f) ||
                Is(.111f,.037f) || Is(.264f,.084f) || Is(.145f,.122f) || Is(.18f,.056f) ||
                Is(.206f,.119f) || Is(.171f,.086f) || Is(.228f,.086f) || Is(.228f,.116f) ||
                Is(.23f,.056f) || Is(.174f,.135f) || Is(.187f,.085f)) return true;
            trim=false;
            return below && Abs(width-.138f)<.004f && height>.052f;
        }

        internal static HullCourses Read(string key,byte[] geometry,byte[] triangles,
            BinaryReader input,int far,int size,int layers,float water)
        {
            // Keep the palette of this particular hull. Imported texture
            // numbers vary between tiers and between the dock and sea bakes.
            var paint=new Color32[layers+1];
            var pixels=new byte[size*size*4];
            for(int n=far*4;n>0;)
            {
                int got=input.Read(pixels,0,Min(n,pixels.Length));
                if(got==0) throw new EndOfStreamException(key);
                n-=got;
            }
            for(int i=1;i<=layers;i++)
            {
                int pos=0;
                while(pos<pixels.Length)
                {
                    int got=input.Read(pixels,pos,pixels.Length-pos);
                    if(got==0) throw new EndOfStreamException(key);
                    pos+=got;
                }
                int r=0,g=0,b=0,n=0;
                for(int j=0;j<pixels.Length;j+=4*17)
                {
                    r+=pixels[j]; g+=pixels[j+1]; b+=pixels[j+2]; n++;
                }
                paint[i]=new Color32((byte)(r/n),(byte)(g/n),(byte)(b/n),0);
            }

            // FleetRig groups the gun tackle and the stationary gun strakes
            // into one rig span. A whole-object motion filter would remove
            // the broadside. Only accept the measured four-sided stock.
            var points=new Vector3[geometry.Length/20];
            for(int i=0,j=0;i<points.Length;i++,j+=20)
                points[i]=new Vector3(BitConverter.ToSingle(geometry,j),BitConverter.ToSingle(geometry,j+4),
                    BitConverter.ToSingle(geometry,j+8));
            var ids=new int[triangles.Length/4];
            Buffer.BlockCopy(triangles,0,ids,0,triangles.Length);
            bool Quad(int j,out Face face)
            {
                face=default;
                if(ids[j]!=ids[j+4] || ids[j+2]!=ids[j+5]) return false;
                face=new Face { a=points[ids[j]], b=points[ids[j+1]], c=points[ids[j+2]], d=points[ids[j+3]] };
                return true;
            }

            var rows=new List<Vector3>();
            var runs=new List<HullCourses.Run>();
            bool pirate=key[0]=='P';
            float bottom=key[0]=='S' && key[1]<='4' ? 0 : key[1]>='8' ? -4.88f : -2.44f;
            int first=0;
            Color32 tint=default;
            bool moulding=false;
            void Close()
            {
                int count=(rows.Count-first)/2;
                if(count>=3) runs.Add(new HullCourses.Run { count=count, paint=tint, moulding=moulding });
                else rows.RemoveRange(first,2*count);
                first=rows.Count;
            }
            for(int j=0;j+17<ids.Length;j+=3)
            {
                int index=ids[j];
                if(points[index].y<water-1.2f || !Quad(j,out var f) ||
                    !f.Edges(out var a,out var b) || a.Thickness<.07f || a.Thickness>.27f ||
                    !Quad(j+12,out var g) || !g.Edges(out var c,out var d) || !Quad(j+6,out var side)) continue;
                if(a.outer.y>c.outer.y) { (a,c)=(c,a); (b,d)=(d,b); }
                float h=c.outer.y-a.outer.y;
                if(h<.022f || h>1.65f || Abs(h-d.outer.y+b.outer.y)>.032f ||
                    Abs(c.outer.z-a.outer.z)>.13f || Abs(d.outer.z-b.outer.z)>.13f ||
                    Abs(a.Thickness-b.Thickness)>.006f || Abs(c.Thickness-d.Thickness)>.006f ||
                    Abs(a.Thickness-c.Thickness)>.014f) continue;
                if(!(side.Has(a.outer) && side.Has(b.outer) && side.Has(c.outer) && side.Has(d.outer)) &&
                   !(side.Has(a.inner) && side.Has(b.inner) && side.Has(c.inner) && side.Has(d.inner))) continue;
                float width=(a.Thickness+b.Thickness+c.Thickness+d.Thickness)*.25f;
                if(!Stock(pirate,width,h,c.outer.y<bottom-.03f,out bool trim)) continue;
                // The lowest pirate ribbon starts at -0.949 m. Some hold
                // furnishings below it also use 164 mm timber.
                if(pirate && a.outer.y<-.951f && Abs(width-.1485f)>.0004f) continue;
                // The hold deck is 145 mm thick. Its outermost planks
                // taper to the same breadth as a lower strake at the turn
                // of the bilge. Exclude their cut ends on the hold datum.
                if(!pirate && Abs(h-.145f)<.001f && Abs(c.outer.y-bottom+2.44f)<.001f)
                    continue;
                int at=index*20+12;
                byte layer=geometry[at+3];
                if(layer>layers) continue;
                var colour=layer!=0 ? paint[layer] : new Color32(geometry[at],geometry[at+1],geometry[at+2],0);
                if(rows.Count==first || !a.outer.Equals(rows[rows.Count-2]) ||
                    !c.outer.Equals(rows[rows.Count-1]) || !colour.Equals(tint) || trim!=moulding)
                {
                    Close();
                    tint=colour;
                    moulding=trim;
                    rows.Add(a.outer); rows.Add(c.outer);
                }
                rows.Add(b.outer); rows.Add(d.outer);
                j+=15;
            }
            Close();
            var asset=ScriptableObject.CreateInstance<HullCourses>();
            asset.name=key;
            asset.runs=runs.ToArray();
            asset.edges=rows.ToArray();
            if(runs.Count<20 || !runs.Exists(r=>r.moulding))
                throw new InvalidDataException("Missing hull mouldings on "+key);
            return asset;
        }
    }
}
