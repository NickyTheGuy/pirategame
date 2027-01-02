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
        MastState last;
        readonly Impact[] wounds=new Impact[4];
        int count;
        float lastLean;
        Mesh mesh,marks;
        ClassicSkin classic;
        readonly FittedSkin fitted;
        Material exterior,split;
        Renderer wood,scars;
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

        internal ClassicSkin BindClassic(MeshFilter shaft)
        {
            if(!shaft) return null;
            classic=new ClassicSkin(shaft,deck);
            exterior=classic.Oak;
            return classic;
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
            if(classic!=null) classic.Sample(y,a,out p,out grain,out colour,last.Stage(index)>0);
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

        Renderer RendererFor(string name,out Mesh surface)
        {
            var t=new GameObject(name);
            t.transform.SetParent(deck,false);
            surface=new Mesh {name=name};
            t.AddComponent<MeshFilter>().sharedMesh=surface;
            return t.AddComponent<MeshRenderer>();
        }

        internal void Show(MastState state,float leanDegrees)
        {
            int hits=state.Hits(index),stage=state.Stage(index);
            bool down=hits==4;
            bool changed=!state.SameMast(last,index);
            if(!changed && leanDegrees==lastLean) return;
            last=state;
            lastLean=leanDegrees;
            if(changed)
            {
                classic?.ShowFoot(down);
                if(wood) wood.enabled=down;
                if(scars) scars.enabled=false;
                if(hits==0) return;
                if(!split) split=new Material(Resources.Load<Shader>("FracturedOak"));
                Locate(state,hits);
                if(down)
                {
                    if(!wood)
                    {
                        wood=RendererFor("Fractured timber",out mesh);
                        wood.sharedMaterials=new[] {classic!=null || fitted!=null ? exterior : split,split};
                    }
                    BuildStump(stage);
                }
                if(stage==0)
                {
                    if(!scars)
                    {
                        scars=RendererFor("Round shot",out marks);
                        scars.sharedMaterial=split;
                    }
                    scars.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    CutMarks(down);
                    scars.enabled=!down;
                }
            }
            if(down || hits==0) return;
            if(leanDegrees==0)
            {
                if(!changed) marks.vertices=rest;
                return;
            }
            var turn=Quaternion.AngleAxis(leanDegrees,Vector3.back);
            var pivot=Centre(Hinge);
            for(int i=0;i<rest.Length;i++)
                moved[i]=classic!=null ? classic.Lean(rest[i],turn) : pivot+turn*(rest[i]-pivot);
            marks.vertices=moved;
            marks.RecalculateBounds();
        }

        internal void Fall(bool visible,Vector3 offset,Quaternion rotation)
        {
            if(!scars || last.Hits(index)!=4) return;
            scars.enabled=visible && last.Stage(index)==0 && marks.vertexCount>0;
            if(scars.enabled) scars.transform.SetLocalPositionAndRotation(offset,rotation);
        }

        // A hit is measured in the straight mast frame. Its outline is
        // shared by the relief on the shaft and the carved stump below it.
        struct Impact
        {
            internal float angle,height,halfWidth,length,seed;

            internal bool Profile(float y,out float centre,out float width,out float depth)
            {
                float h=y-height,t=Mathf.Abs(h)/length;
                centre=width=depth=0;
                if(t>=1) return false;
                float ripple=Mathf.Sin(h*14+seed)-Mathf.Sin(seed);
                centre=angle+.045f*ripple+.021f*Mathf.Sin(47*h);
                float d=h/.125f;
                float ball=Mathf.Sqrt(Mathf.Clamp01(1-d*d));
                float fibre=(1-t)*(.21f+.035f*Mathf.Sin(62*h+seed));
                width=halfWidth*Mathf.Max(fibre,ball*(1+.12f*Mathf.Sin(105*h+seed)));
                depth=Mathf.Max(.38f*(1-t),ball*.71f);
                return true;
            }
        }

        static float Distance(float a,float b) => Mathf.Repeat(a-b+Mathf.PI,2*Mathf.PI)-Mathf.PI;

        void Locate(MastState state,int hits)
        {
            count=0;
            for(int k=0;k<hits;k++)
            {
                var mark=state.Scar(index,k);
                float radius=(Stock(mark.y,mark.x)-Centre(mark.y)).magnitude;
                // Successive rounds in one pocket deepen the existing tear.
                int j=0;
                for(;j<count;j++)
                {
                    ref var old=ref wounds[j];
                    if(Mathf.Abs(old.height-mark.y)>.035f ||
                        Mathf.Abs(Distance(old.angle,mark.x))*radius>.03f) continue;
                    old.length+=.085f;
                    old.halfWidth*=1.08f;
                    break;
                }
                if(j<count) continue;
                wounds[count++]=new Impact {
                    angle=mark.x,height=mark.y,seed=k*2.4f+index,
                    halfWidth=Mathf.Clamp(.092f/Mathf.Max(.05f,radius),.2f,.85f),
                    length=.44f+.065f*Mathf.Sin(k*8+index)
                };
            }
        }

        Vector3 Stock(float y,float a) => fitted!=null ? fitted.ScarPoint(y,a) : Surface(y,a);

        const int Spokes=192;
        float Gouge(float a,float y)
        {
            float depth=0;
            for(int j=0;j<count;j++)
            {
                if(!wounds[j].Profile(y,out float centre,out float width,out float bite)) continue;
                float u=Distance(a,centre)/width;
                depth=Mathf.Max(depth,bite*(1-u*u));
            }
            return depth;
        }

        // Retain the authored shaft while standing. Torn lips rise around
        // a dark bed. At release, only the portion on the upper stock travels.
        void CutMarks(bool falling)
        {
            const int rows=64,across=16,stride=across+1;
            var points=new List<Vector3>();
            var dye=new List<Color32>();
            var grain=new List<Vector3>();
            var faces=new List<int>();
            var grid=new int[(rows+1)*stride];
            Color32 light=new(244,186,112,0),dark=new(103,48,22,0);
            for(int shot=0;shot<count;shot++)
            {
                ref var hit=ref wounds[shot];
                if(falling && hit.height+hit.length<Hinge-.42f) continue;
                for(int row=0;row<=rows;row++)
                {
                    float y=hit.height+hit.length*.998f*(2f*row/rows-1);
                    if(!hit.Profile(y,out float centre,out float width,out float bite)) continue;
                    for(int j=0;j<=across;j++)
                    {
                        int k=row*stride+j;
                        grid[k]=-1;
                        float u=2f*j/across-1;
                        float a=centre+width*u;
                        float cut=Hinge+(classic!=null ? Splinter(a) : 0);
                        if(y<.05f || y>(classic?.Top ?? line.Head.y) || falling && y<cut) continue;
                        float lip=Mathf.Max(0,1-5*Mathf.Abs(Mathf.Abs(u)-.78f));
                        float lift=.004f+.0006f*shot+lip*bite*(.026f+.01f*Mathf.Sin(87*y+shot));
                        var p=Stock(y,a)+Radial(a)*lift;
                        grid[k]=points.Count;
                        points.Add(p);
                        var colour=Color32.Lerp(light,dark,Mathf.Clamp01(1.8f*bite*(1-u*u)-.28f*lip));
                        dye.Add(colour);
                        grain.Add(new Vector3(p.x,p.y,p.z-Centre(p.y).z));
                        if(j==0 || row==0) continue;
                        int l=grid[k-1-stride],r=grid[k-stride],b=grid[k],c=grid[k-1];
                        if(l<0) continue;
                        if(r>=0) { faces.Add(l); faces.Add(r); faces.Add(b); }
                        if(c>=0) { faces.Add(l); faces.Add(b); faces.Add(c); }
                    }
                }
            }
            marks.Clear();
            marks.SetVertices(points);
            marks.SetColors(dye);
            marks.SetUVs(0,grain);
            marks.SetTriangles(faces,0);
            if(!falling)
            {
                rest=points.ToArray();
                moved=new Vector3[rest.Length];
            }
        }

        void BuildStump(int stage)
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

            float segment=(line.Head.y-Hinge)/3;
            float height=Hinge+segment*stage;
            float bottom=classic?.Base ?? 0;
            // Each cell uses either the original UVs or the newly exposed
            // fibres. Both meet at identical points, even inside a crater.
            int around=stage==0 ? Spokes : 36;
            int rows=stage==0 ? 96 : 2+stage;
            int stride=2*(around+1);
            var rim=new Vector3[around+1];
            var exposed=new bool[(rows+1)*(around+1)];
            for(int row=0;row<=rows;row++)
            {
                for(int j=0;j<=around;j++)
                {
                    float a=2*Mathf.PI*(j%around)/around;
                    float t=(float)row/rows;
                    float y=Mathf.Lerp(bottom,height,t);
                    if(stage==0) y+=t*t*Splinter(a);
                    float depth=stage==0 ? Gouge(a,y) : 0;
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
        }

        internal void Close()
        {
            if(scars) Object.Destroy(scars.gameObject);
            if(marks) Object.Destroy(marks);
            if(wood) Object.Destroy(wood.gameObject);
            if(mesh) Object.Destroy(mesh);
            if(split) Object.Destroy(split);
            classic?.Close();
        }
    }
}
