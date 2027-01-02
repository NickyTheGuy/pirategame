using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck-space oak shared by the original and fitted ships.
    // Recut only on a hit or completed repair, never on a draw or wave.
    internal sealed class MastTimber
    {
        float Hinge => line.Snap;
        readonly Transform deck;
        readonly SparLine line;
        readonly int slice,index;
        int lastHits,lastStage;
        float lastLean;
        Mesh mesh;
        ClassicSkin classic;
        readonly FittedSkin fitted;
        Material exterior,split;
        Renderer wood;
        Vector3[] rest,moved;

        internal MastTimber(Transform root,int slice,int mast,FittedSkin skin=null,Material paint=null)
        {
            deck=root;
            fitted=skin;
            exterior=paint;
            this.slice=slice;
            index=mast;
            line=FleetSpars.On(slice)[mast];
        }

        internal void BindClassic(MeshFilter shaft)
        {
            if(!shaft) return;
            classic=new ClassicSkin(shaft,deck);
            exterior=classic.Oak;
        }

        internal Vector3 Centre(float y) => new(0,y,slice<3 ? MastState.ClassicZ(slice,index,y) :
            Mathf.Lerp(line.Foot.z,line.Head.z,y/line.Head.y));

        internal static float Splinter(float angle) =>
            .17f*Mathf.Sin(angle*3)+.13f*Mathf.Sin(angle*7)+.115f*Mathf.Cos(angle*11);

        // Shaft tapers from the source meshes. The sloop has a short heel
        // below the boom, and the larger ships have an overlapping topmast.
        float Radius(float y)
        {
            if(slice<3) return .313f-.0088f*y;
            if(slice<FleetWater.Player(1)) return line.Radius-.005f*(y-line.Deck);
            if(slice==FleetWater.Player(1)) return y<2.6f ? .266f-.0177f*y : .22f-.0068f*(y-2.6f);
            if(y<line.Join) return line.Radius*(1-.293f*y/line.Join);
            return Mathf.Lerp(line.Radius*.73f,.077f,Mathf.InverseLerp(line.Join,line.Head.y,y));
        }

        Vector3 Surface(float y,float a,out Vector2 grain,out Color32 colour)
        {
            Vector3 p;
            if(classic!=null) classic.Sample(y,a,out p,out grain,out colour);
            else if(fitted!=null) fitted.Sample(y,a,out p,out grain,out colour);
            else
            {
                // A future hull may lack the named or packed oak section.
                grain=new Vector2(a*Radius(y),y);
                colour=new Color32(155,90,48,0);
                p=Centre(y)+Radial(a)*Radius(y);
            }
            return p;
        }

        static Vector3 Radial(float a) => new(Mathf.Sin(a),0,Mathf.Cos(a));

        Vector3 Surface(float y,float a,float lift=0) =>
            Surface(y,a,out _,out _)+Radial(a)*lift;

        internal void Show(int hits,int stage,float leanDegrees)
        {
            if(hits==4) leanDegrees=0;
            bool changed=lastHits!=hits || lastStage!=stage;
            if(!changed && leanDegrees==lastLean) return;
            lastHits=hits;
            lastStage=stage;
            lastLean=leanDegrees;
            if(changed) classic?.ShowFoot(hits==4);
            if(hits==0)
            {
                if(wood) wood.enabled=false;
                return;
            }
            if(!mesh)
            {
                var t=new GameObject("Fractured timber");
                t.transform.SetParent(deck,false);
                mesh=new Mesh {name="Split oak"};
                t.AddComponent<MeshFilter>().sharedMesh=mesh;
                wood=t.AddComponent<MeshRenderer>();
                split=new Material(Resources.Load<Shader>("FracturedOak"));
                wood.sharedMaterials=new[] {classic!=null || fitted!=null ? exterior : split,split};
            }
            wood.enabled=true;
            if(changed) Build(hits,stage);
            if(leanDegrees==0)
            {
                if(!changed) mesh.vertices=rest;
                return;
            }
            var turn=Quaternion.AngleAxis(leanDegrees,Vector3.back);
            var pivot=Centre(Hinge);
            for(int i=0;i<rest.Length;i++)
                moved[i]=slice>FleetWater.Player(1) || rest[i].y>Hinge ? pivot+turn*(rest[i]-pivot) : rest[i];
            mesh.vertices=moved;
            mesh.RecalculateBounds();
        }

        // Offset the rings along a crack so that a single run of vertices
        // tracks its deepest point. The sides can then taper to a fine tip
        // without switching between adjacent triangles as the split turns.
        const int Spokes=144;
        float Gouge(ref float a,float y)
        {
            const float step=2*Mathf.PI/Spokes;
            float h=y-Hinge;
            for(int j=0;j<7;j++)
            {
                float seed=j*13.76f+index;
                float length=.83f+.27f*Mathf.Cos(seed);
                if(h < -length) continue;
                float spoke=step*Mathf.Round(2.4f*j/step);
                float d=Mathf.Repeat(a-spoke+Mathf.PI,2*Mathf.PI)-Mathf.PI;
                if(Mathf.Abs(d)>.35f) continue;
                float run=Mathf.Clamp01(1+h/length);
                float path=.059f*h+.034f*Mathf.Sin(14*h+seed)+.012f*Mathf.Sin(51*h+seed);
                float width=.19f+.93f*Mathf.Sqrt(run)+.07f*Mathf.Cos(58*h+seed);
                float follow=Mathf.InverseLerp(.35f,.1f,Mathf.Abs(d));
                float shift=(path+d*(width-1))*follow*Mathf.Clamp01(15*run);
                a+=shift;
                float split=Mathf.Clamp01(1-Mathf.Abs(d)/(.086f+.021f*run));
                float depth=.54f*split*Mathf.Sqrt(run);

                if(j is 3 or 4 or 5)
                {
                    float x=(d+shift-.066f)/.275f;
                    float v=(h+(j==3 ? .56f : j==4 ? .43f : .29f))/.13f;
                    float edge=x*x+v*v+.14f*Mathf.Sin(19*x+seed)+.18f*Mathf.Sin(11*v+x*4);
                    depth=Mathf.Max(depth,.68f*Mathf.Clamp01(1-edge*.93f));
                }
                return depth;
            }
            return 0;
        }

        void Build(int hits,int stage)
        {
            const int sides=24;
            const float step=2*Mathf.PI/sides;
            var points=new List<Vector3>();
            var dye=new List<Color32>();
            var uv=new List<Vector3>();
            var skin=new List<int>();
            var faces=new List<int>();
            Color32 dark=new(115,57,27,0), bark=new(157,88,43,0), raw=new(225,154,83,0),
                pale=new(255,211,144,0), iron=new(69,66,60,255), hemp=new(190,145,87,255);

            void Point(Vector3 p,Color32 colour)
            {
                points.Add(p);
                dye.Add(colour);
                // XYZ in the grain frame. Follow the rake of the stock.
                uv.Add(new Vector3(p.x,p.y,p.z-Centre(p.y).z));
            }
            void Face(int a,int b,int c)
            {
                faces.Add(a); faces.Add(b); faces.Add(c);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 low,Color32 high)
            {
                int k=points.Count;
                Point(a,low); Point(b,low); Point(c,high); Point(d,high);
                Face(k,k+1,k+2); Face(k,k+2,k+3);
            }
            void Ring(float y,float height,float projection,Color32 tint)
            {
                for(int j=0;j<sides;j++)
                {
                    float a=j*step,b=(j+1)*step;
                    var p=Surface(y,a,projection);
                    var q=Surface(y,b,projection);
                    var r=Surface(y+height,b,projection);
                    var s=Surface(y+height,a,projection);
                    Quad(Surface(y-.013f,a),Surface(y-.013f,b),q,p,dark,tint);
                    Quad(p,q,r,s,tint,tint);
                    Quad(s,r,Surface(y+height+.013f,b),Surface(y+height+.013f,a),tint,bark);
                }
            }

            if(hits<4)
            {
                // Each stroke lengthens existing cracks and opens new ones.
                // The relief follows a split bed, a sunlit peeled
                // lip and the sloping edge where that lip meets sound wood.
                for(int j=0;j<3+3*hits;j++)
                {
                    float seed=j*13.76f+index;
                    float a=j*2.4f;
                    float y=Hinge+.22f*Mathf.Sin(seed)+(j>6 ? .84f : 0);
                    float length=(.26f+.22f*hits)*(1+.31f*Mathf.Cos(seed));
                    float width=.045f+.03f*hits;
                    for(int s=0;s<=8;s++)
                    {
                        float t=(s-4)*.25f;
                        float h=y+t*length;
                        float w=width*(1-t*t)*(.95f+.21f*Mathf.Sin(seed+s*3));
                        float b=a+.12f*t+.074f*Mathf.Sin(4.3f*s+seed);
                        int k=points.Count;
                        Point(Surface(h,b-1.6f*w,.006f),bark);
                        Point(Surface(h,b-w,.014f),raw);
                        Point(Surface(h,b+.29f*w,.003f),dark);
                        Point(Surface(h,b+.54f*w,.014f+.17f*w),pale);
                        Point(Surface(h,b+1.54f*w,.008f),bark);
                        if(s==0) continue;
                        for(int l=k;l<k+4;l++)
                        {
                            Face(l-5,l-4,l);
                            Face(l,l-4,l+1);
                        }
                    }
                }
            }
            else
            {
                float segment=(line.Head.y-Hinge)/3;
                float height=Hinge+segment*stage;
                float bottom=classic?.Base ?? 0;
                // Each cell uses either the original UVs or the newly exposed
                // fibres. Both meet at identical points, even inside a crater.
                int around=stage==0 ? Spokes : 36, rows=stage==0 ? 57 : 2+stage;
                int stride=2*(around+1);
                var rim=new Vector3[around+1];
                var exposed=new bool[(rows+1)*(around+1)];
                for(int row=0;row<=rows;row++)
                {
                    for(int j=0;j<=around;j++)
                    {
                        float a=2*Mathf.PI*(j%around)/around;
                        float y=bottom;
                        if(row>0)
                        {
                            if(stage>0) y=Mathf.Lerp(bottom,height,(float)row/rows);
                            else
                            {
                                float t=(row-1f)/(rows-1);
                                y=Hinge-1.2f+1.2f*t+t*t*Splinter(a);
                            }
                        }
                        float depth=stage==0 ? Gouge(ref a,y) : 0;
                        Vector3 p=Surface(y,a,out var tex,out var colour);
                        if(depth>0) p=Vector3.Lerp(p,Centre(y),depth);
                        if(row==rows) rim[j]=p;
                        int k=points.Count;
                        exposed[k/2]=depth>.001f;
                        points.Add(p);
                        dye.Add(colour);
                        uv.Add(tex);
                        float shade=Mathf.Clamp01(depth*1.65f);
                        var cut=Color32.Lerp(depth>0 ? pale : raw,dark,Mathf.Sqrt(shade));
                        Point(p,cut);
                        if(row==0 || j==0) continue;
                        int l=k-stride-2;
                        // Split each quad on the same diagonal. Mark only
                        // triangles touched by the chisel as exposed wood.
                        void Triangle(int i0,int i1,int i2)
                        {
                            if(exposed[i0/2] || exposed[i1/2] || exposed[i2/2])
                                Face(i0+1,i1+1,i2+1);
                            else
                            {
                                skin.Add(i0); skin.Add(i1); skin.Add(i2);
                            }
                        }
                        Triangle(l,l+2,k);
                        Triangle(l,k,k-2);
                    }
                }

                // The splintered shell steps down into the core. Individual
                // ridges and radial checks continue across the broken end.
                const int rings=7;
                for(int ring=0;ring<rings;ring++)
                {
                    float r=1-ring/(float)rings;
                    for(int j=0;j<=around;j++)
                    {
                        float a=2*Mathf.PI*(j%around)/around;
                        Vector3 p=rim[j];
                        float y=height;
                        Color32 colour=raw;
                        if(stage==0)
                        {
                            float check=Mathf.Pow(Mathf.Abs(Mathf.Cos(5*a+.7f*Mathf.Sin(3*a))),14);
                            float tooth=.041f*Mathf.Sin(a*19)+.032f*Mathf.Sin(a*31);
                            float bed=Hinge-.29f+.058f*Mathf.Sin(3*a)*r;
                            y=Mathf.Lerp(bed,p.y,Mathf.Pow(r,3))+
                                (tooth-.16f*check)*Mathf.Sin(r*Mathf.PI);
                            colour=Color32.Lerp(dark,pale,Mathf.Clamp01(.46f+.56f*r+tooth*3-.59f*check));
                        }
                        int k=points.Count;
                        Point(ring==0 ? p : Centre(y)+(p-Centre(p.y))*r,colour);
                        if(j==0 || ring==0) continue;
                        int l=k-around-2;
                        Face(l,l+1,k);
                        Face(l,k,k-1);
                    }
                }
                int core=points.Count;
                Point(Centre(stage==0 ? Hinge-.31f : height),stage==0 ? bark : raw);
                for(int j=core-around-1;j<core-1;j++) Face(j,j+1,core);

                if(classic==null)
                {
                    Ring(line.Deck+.08f,.17f,.057f,iron);
                    for(int j=0;j<4;j++) Ring(line.Deck+.89f+j*.042f,.031f,.024f,hemp);
                }
                for(int section=0;section<stage;section++)
                {
                    float y=Hinge+segment*section;
                    for(int j=0;j<8;j++)
                    {
                        float a=j*step*3+.28f*section,b=a+.50f;
                        float lo=y-.61f,hi=y+.65f+.12f*Mathf.Cos(j*4);
                        var p=Surface(lo,a,.045f); var q=Surface(lo,b,.045f);
                        var r=Surface(hi,b,.045f); var s=Surface(hi,a,.045f);
                        Quad(p,q,r,s,bark,raw);
                        Quad(Surface(lo,a),p,s,Surface(hi,a),dark,bark);
                        Quad(q,Surface(lo,b),Surface(hi,b),r,dark,bark);
                        Quad(s,r,Surface(hi,b),Surface(hi,a),raw,pale);
                    }
                    Ring(y-.47f,.095f,.06f,iron);
                    Ring(y+.4f,.095f,.06f,iron);
                    for(int j=0;j<5;j++) Ring(y-.1f+j*.043f,.032f,.066f,hemp);
                }
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(dye);
            mesh.SetUVs(0,uv);
            // Fleet woodwork distinguishes this deck-fixed shaft from
            // the same wood on the rig that is still falling.
            if(fitted!=null && skin.Count>0)
            {
                var tags=new Vector4[points.Count];
                System.Array.Fill(tags,new Vector4(147f/255,1,0,0));
                mesh.SetUVs(1,tags);
            }
            mesh.subMeshCount=2;
            mesh.SetTriangles(skin,0);
            mesh.SetTriangles(faces,1);
            if(classic!=null && skin.Count>0)
            {
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
            }
            if(hits<4)
            {
                rest=points.ToArray();
                moved=new Vector3[rest.Length];
            }
        }

        internal void Close()
        {
            if(wood) Object.Destroy(wood.gameObject);
            if(mesh) Object.Destroy(mesh);
            if(split) Object.Destroy(split);
            classic?.Close();
        }
    }
}
