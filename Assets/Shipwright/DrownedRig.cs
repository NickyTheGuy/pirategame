using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class LooseTimber
    {
        // Sea-space fragments, not a second copy of the standing rig.
        // Smaller spars bound to torn sail corners clear the wreck with
        // a rush of trapped air. All share the fleet's driftwood draw.
        const int RigLimit=32;
        struct Remnant
        {
            internal Board wood;
            internal Color32 cloth;
            internal float phase,reach,span;
            internal int pattern;
        }

        // Splits run with the weave. A corner can lose a wide diagonal
        // section or part along a narrow seam. Cut lengths are fractions
        // of the surviving bolt, in either direction along the spar.
        const int Threads=13;
        static readonly byte[] torn=
        {
            65,89,93,79,83,46,99,97,73,51,78,74,53,
            99,96,93,69,81,79,64,59,61,53,51,46,44,
            59,68,73,84,97,95,89,61,55,76,94,91,82,
            45,68,69,46,83,92,97,98,95,94,89,83,93,
            74,69,47,72,88,91,73,76,51,45,58,73,82
        };
        readonly Remnant[] castaways=new Remnant[RigLimit];
        int nextRig;

        internal void CastOff(Vector3 at,Vector3 outward,float now,int slice,int index,
            float power,bool shroud,Color cloth)
        {
            uint seed=(uint)(7157*index+1933*slice+31);
            float Unit()
            {
                seed=unchecked(1664525*seed+1013904223);
                return (seed>>8)*(1f/16777216);
            }
            float size=Mathf.Clamp(.71f+.37f*power,.79f,1.23f);
            float half=size*(shroud ? .57f+.32f*Unit() : .82f+.53f*Unit());
            float radius=(shroud ? .056f : .082f)*size+.014f*Unit();
            var side=Vector3.Cross(Vector3.up,outward);
            var free=outward*(1.4f+1.57f*Unit())+side*(2.84f*Unit()-1.42f);
            float turn=Mathf.Atan2(outward.x,outward.z)*Mathf.Rad2Deg;
            var q=Quaternion.Euler(-18+36*Unit(),turn+132*Unit()-66,79*Unit()-39);
            var dye=Color.Lerp(cloth,new Color(.47f,.32f,.17f),.063f);
            castaways[nextRig++]=new Remnant
            {
                wood=new Board
                {
                    ship=-1,rig=true,birth=now,wet=-1,
                    half=half,width=radius,thickness=radius,
                    p=at+outward*.13f,v=free*size+Vector3.up*(.93f+1.59f*Unit()),
                    q=q,spin=new Vector3(113*Unit()-57,194*Unit()-97,239*Unit()-113),
                    colour=Unit()>.66f ? Core : Oak
                },
                cloth=(dye*.83f).gamma,phase=Unit()*6.283185f,
                reach=half*(.69f+.87f*Unit()),
                span=(shroud ? .53f : .67f)+.34f*Unit(),
                pattern=Threads*(int)(Unit()*(torn.Length/Threads))
            };
            if(nextRig>=RigLimit) nextRig=0;
            live=true;
        }

        void DrawRig(Ocean.Frame sea,DeckView owner,float dt,Quaternion back)
        {
            for(int i=0;i<castaways.Length;i++)
            {
                ref var part=ref castaways[i];
                ref var b=ref part.wood;
                if(b.half<=0)continue;
                float age=sea.Time-b.birth;
                if(age<-.1f){part=default;continue;}
                Step(ref b,Mathf.Min(dt,age),sea.Time,owner);
                if(b.half<=0)continue;
                live=true;
                var p=back*(b.p-sea.Origin);
                if(p.sqrMagnitude>400*400)continue;
                var q=back*b.q;
                Anchor(Capacity+i,b);
                BrokenEnd(p,q*Vector3.forward*b.half,q*Vector3.right*b.width,
                    q*Vector3.up*b.width,b.colour,part.phase);
                byte knot=afloat;
                afloat=Flexible;
                Streamers(part,sea,back,age,knot);
            }
        }

        static readonly Color32 Line=new(149,112,71,255);
        static readonly Color32 Tar=new(72,53,39,255);
        static readonly Color32 Flax=new(195,153,94,255);

        // Keeping the weave away from the UVs for fresh end grain
        // lets the hemp, knots and canvas use the same shader as oak.
        void Swatch(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,byte binding=0)
        {
            int first=positions.Count;
            byte saved=afloat;
            if(binding!=0)afloat=binding;
            Corner(a,.32f,.18f,tint); Corner(b,.68f,.18f,tint);
            afloat=saved;
            Corner(c,.69f,.81f,tint);
            faces.Add(first);faces.Add(first+2);Corner(d,.31f,.81f,tint);
        }

        void BrokenEnd(Vector3 p,Vector3 along,Vector3 x,Vector3 y,Color32 colour,float phase)
        {
            // Octagonal stock. A long split runs past the shorter splinters
            // on each end. The two bindings stay with the spar as it rolls.
            const float diagonal=.70710678f;
            Vector3 r=x;
            Vector3 a=p+r*.84f-along*.81f;
            Vector3 b=p+r+along;
            for(int j=1;j<=8;j++)
            {
                Vector3 s=j switch
                {
                    1=>(x+y)*diagonal, 2=>y, 3=>(y-x)*diagonal, 4=>-x,
                    5=>-(x+y)*diagonal, 6=>-y, 7=>(x-y)*diagonal, _=>x
                };
                var c=p+s+along*(j==8 ? 1 : .91f+.14f*Mathf.Sin(j*4+phase));
                var d=p+s*.84f-along*(j==8 ? .81f : .83f+.16f*Mathf.Sin(j*5-phase));
                Face(a,b,c,d,colour);
                Corner(a,.15f,0,Ash); Corner(d,.02f,1,Ash); Corner(p-along*.72f,.19f,.5f,Core);
                Corner(c,.88f,0,Ash); Corner(b,.99f,1,Ash); Corner(p+along*.81f,.76f,.5f,Core);
                if(j==2 || j==5 || j==6)
                {
                    var tip=c+along*(j==5 ? .29f : .17f)+s*.49f;
                    Corner(b,.62f,0,Oak); Corner(c,.66f,1,Ash); Corner(tip,.98f,.8f,Ash);
                    Corner(b,.62f,0,Ash); Corner(p+along*.81f,.72f,1,Ash); Corner(tip,.97f,.31f,Ash);
                }
                void Tie(float z,float w,Color32 tint)
                {
                    var centre=p+along*z;
                    var one=centre+r*1.065f;
                    var two=centre+s*1.065f;
                    var width=along*w;
                    Swatch(one-width,one+width,two+width,two-width,tint);
                }
                Tie(-.51f,.058f,Tar);
                Tie(.44f,.049f,Line);
                Tie(.514f,.022f,Flax);
                a=d;b=c;r=s;
            }
        }

        // Two wave samples per strip and one at each knot along the loose rope.
        const int Segments=9, Samples=Threads*2+Segments;
        readonly Vector3[] clothPoints=new Vector3[Samples];
        readonly float[] clothHeight=new float[Samples];
        readonly (Vector3 origin,float reach)[] strips=new (Vector3,float)[Threads];
        readonly float[] sheetWave=new float[Segments];

        void Streamers(in Remnant part,Ocean.Frame sea,Quaternion back,float age,byte binding)
        {
            var b=part.wood;
            var along=b.q*Vector3.forward;
            var across=Vector3.Cross(Vector3.up,along);
            if(across.sqrMagnitude<.0001f)across=Vector3.right;
            else across.Normalize();
            float phase=part.phase+age*2.46f;
            float sink=Mathf.Max(0,age-11)*.68f;
            float wet=b.wet<0 ? 0 : Mathf.SmoothStep(0,1,(sea.Time-b.wet)*4);
            float length=part.reach;
            var arm=along*b.half;
            var foot=b.p+Vector3.up*(b.width*.82f);
            Vector3 Deck(Vector3 p)=>back*(p-sea.Origin);
            float Surface(int i)=>Ocean.Level+clothHeight[i]-sink;

            // A torn hem, damp folds and narrow yarns at the ends.
            // Pin the first row to the timber. Share points across the
            // fabric so that a fold and its stitching bend together.
            const int cols=Threads-1,rows=7,stride=rows+1;
            int first=positions.Count;
            var drift=across*length+along*(.17f*length*Mathf.Cos(phase*.61f));
            var tint=part.cloth;
            for(int col=0;col<=cols;col++)
            {
                float u=col*(1f/cols);
                var start=foot+arm*(.47f+(u-1)*part.span);
                int edge=part.phase>Mathf.PI ? cols-col : col;
                float reach=.01f*torn[part.pattern+edge]+.031f*Mathf.Sin(3.84f*col+part.phase);
                strips[col]=(start,reach);
                clothPoints[2*col]=start+drift*(reach*.5f);
                clothPoints[2*col+1]=start+drift*reach;
            }
            var knot=foot-.51f*arm;
            for(int j=1;j<=Segments;j++)
            {
                float t=j*(1f/Segments);
                float ripple=Mathf.Sin(t*7.62f-phase);
                sheetWave[j-1]=ripple;
                clothPoints[2*Threads+j-1]=knot-across*((1.21f+.53f*length)*t)+
                    along*(t*(.28f*ripple-.44f));
            }
            Ocean.Measure(clothPoints,clothHeight,Samples,sea.Time);
            for(int col=0;col<=cols;col++)
            {
                float u=col*(1f/cols);
                var (start,reach)=strips[col];
                float centre=Surface(2*col)+.023f;
                float tip=Surface(2*col+1)+.012f;
                for(int j=0;j<=rows;j++)
                {
                    float v=j*(1f/rows);
                    float free=v*(.56f+v*v*(reach-.56f));
                    float wave=phase+.84f*col-3.82f*free;
                    float tuck=Mathf.Sin(wave);
                    var pos=start+drift*free+along*(.029f*v*tuck);
                    float f=free/reach;
                    float y=f<.5f ? Mathf.Lerp(start.y,centre,2*f) : Mathf.Lerp(centre,tip,2*f-1);
                    float fold=v*(.058f*Mathf.Cos(wave)+.027f*Mathf.Sin(2*wave+f));
                    float loose=start.y+v*(.12f-.29f*v)+fold*2.41f;
                    pos.y=Mathf.Lerp(loose,y+fold,wet);
                    int k=positions.Count;
                    positions.Add(Deck(pos));
                    tint.a=j==0 ? binding : Flexible;
                    dye.Add(tint);
                    uv.Add(new Vector2(2+.149f*u*b.half*part.span,.026f+.24f*free*length));
                    if(j==0 || col==0)continue;
                    faces.Add(k-stride-1); faces.Add(k-1); faces.Add(k);
                    faces.Add(k-stride-1); faces.Add(k); faces.Add(k-stride);
                }
            }
            for(int j=1;j<cols;j++)
            {
                if((j+part.pattern)%5==0)continue;
                int k=first+j*stride+rows;
                var pos=positions[k];
                var acrossHem=(positions[k-stride]-pos)*.12f;
                var end=pos+back*(across*(.042f+.027f*Mathf.Sin(j+phase))+along*.013f);
                Swatch(pos,pos+acrossHem,end+acrossHem*.14f,end,tint);
            }

            // A free sheet drops away from the other binding. The slack
            // moves down the line and comes to rest on the same swell.
            Vector3 a=Deck(knot);
            Vector3 axis=back*along*.014f,depth=back*Vector3.up*.017f;
            for(int j=1;j<=Segments;j++)
            {
                float t=j*(1f/Segments);
                float ripple=sheetWave[j-1];
                int index=2*Threads+j-1;
                var p=clothPoints[index];
                float slack=.22f*t*(1-t);
                p.y=Mathf.Lerp(knot.y-slack-.14f*t+.18f*t*ripple,
                    Mathf.Lerp(knot.y,Surface(index)+.023f,4*t),wet);
                var c=Deck(p);
                byte pin=j==1 ? binding : (byte)0;
                Swatch(a+axis,a+depth,c+depth,c+axis,Line,pin);
                Swatch(a+depth,a-axis,c-axis,c+depth,Flax,pin);
                Swatch(a-axis,a+axis,c+axis,c-axis,Tar,pin);
                a=c;
            }
        }
    }
}
