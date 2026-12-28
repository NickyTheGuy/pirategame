using UnityEngine;
using static UnityEngine.Mathf;
using Blade = PirateGame.Duel.Blade;

namespace PirateGame
{
    // Absolute-time samples. Angles in degrees, lengths in metres, +Z toward the opponent.
    internal static partial class CombatMotion
    {
        internal enum Weapon { Empty, Cutlass, Musket, Pistol, Bottle, Rapier, Axe, Dagger, Sabre, Pike }

        internal struct Pose
        {
            internal Vector3 Root, Hips, Turn, Look, Right, Left, Elbow, Palm;
            internal float Yaw, Boot, Open, Release, Air, Support, Cant;
            internal Vector3 Thrown;
            internal Quaternion Spin;
            internal Blade Steel;
            internal Weapon Tool;
            internal Quaternion Facing => Quaternion.Euler(0,Yaw,0);
            internal Vector3 At(Vector3 local) => Root+Facing*local;
            internal static Pose Ready => new() {
                Tool=Weapon.Cutlass, Steel=Guard, Elbow=new(1,-.9f,-.45f),
                Right=new(.16f,0,.18f), Left=new(-.18f,0,-.18f),
                Turn=new(6,-16,0), Hips=new(0,-.086f,-.04f),
                Palm=new(-.41f,1.05f,.14f), Open=.74f
            };
        }

        static Blade Guard => Grip(.29f,1.35f,.44f,-46,-12,-36);
        static Blade Grip(float x,float y,float z,float pitch,float yaw,float roll=0) =>
            new(new(x,y,z),Quaternion.Euler(pitch,yaw,roll));
        static float S(float a,float b,float x)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static float Pulse(float x,float a,float b,float c,float d)=>S(a,b,x)*(1-S(c,d,x));

        // One continuous cutting plane from chamber to follow-through. Rotate the
        // plane for diagonals and align the edge to the travel of the hand.
        internal static void Cut(ref Pose p,float t,Vector2 direction,float height,bool heavy,float span=1)
        {
            float start=heavy ? .43f : .25f;
            float u=S(start,start+(heavy ? .32f : .24f),t);
            float reach=4*u*(1-u);
            float load=Pulse(t,0,start,start+(heavy ? .32f : .24f),1);
            float s=2*u-1;
            float x=direction.x*s, y=direction.y*s;

            float power=heavy ? 1 : .73f;
            var sweep=Grip(.098f+.282f*x*span,1.32f+.263f*y*span+height*.18f,
                .405f+.198f*reach-.02f*Abs(y),-5-56*y*span-height*14,-7+63*x*span,
                Clamp(Atan2(direction.x,-direction.y)*Rad2Deg,-108,108));
            float twist=-13+(30+12*power)*x*span;
            p.Steel=Blade.Blend(Guard,sweep,load);
            p.Turn+=load*new Vector3(10*reach*power-8*y,twist+16,-7*x);
            p.Hips+=load*new Vector3(.05f*x,-.038f*reach,.067f*reach);
            p.Palm+=load*new Vector3(-.07f*reach,.09f-.1f*x,-.17f*reach);
            p.Open-=.36f*load;
            p.Elbow+=new Vector3(-.28f*reach,load*.28f,0);
        }

        static Pose Blend(Pose a,Pose b,float u)
        {
            Vector3 V(Vector3 x,Vector3 y)=>Vector3.Lerp(x,y,u);
            a.Steel=Blade.Blend(a.Steel,b.Steel,u);
            a.Hips=V(a.Hips,b.Hips); a.Turn=V(a.Turn,b.Turn); a.Look=V(a.Look,b.Look);
            a.Elbow=V(a.Elbow,b.Elbow); a.Palm=V(a.Palm,b.Palm);
            a.Right=V(a.Right,b.Right); a.Left=V(a.Left,b.Left);
            a.Open=Lerp(a.Open,b.Open,u);
            return a;
        }

        static void Stride(ref Pose p,Vector3 delta,float u,float lift=.112f)
        {
            // Plant the trailing sole until the leading leg has taken the weight.
            // The middle of a sprint has a brief flight phase.
            bool right=Abs(delta.x)>.1f ? delta.x>0 : delta.z>0;
            float lead=S(0,.60f,u),follow=S(.36f,1,u);
            float travel=S(.08f,.89f,u);
            Vector3 Foot(float v)=>delta*(v-travel)+Vector3.up*(4*v*(1-v)*lift);
            p.Right+=Foot(right ? lead : follow);
            p.Left+=Foot(right ? follow : lead);
            p.Root+=delta*travel;
            float load=Sin(PI*Clamp01(u));
            p.Hips+=new Vector3(.04f*delta.x,-.09f,.04f*delta.z)*load;
            p.Turn+=new Vector3(13*delta.z,-15*delta.x,-18*delta.x)*load;
        }

        static void Evade(ref Pose p,int line,bool sprint,float seconds,bool blocked=false)
        {
            bool back=line is 3 or 4 or 5,forward=line is 0 or 1 or 7;
            float distance=sprint ? 1.25f : back ? .95f : forward ? .65f : .8f;
            float time=sprint ? .40f : back ? .32f : forward ? .25f : .28f;
            float u=Clamp01((seconds-.13f)/time);
            float load=Pulse(seconds,0,.16f,.13f+time,.34f+time);
            var d=Directions[line];
            var delta=new Vector3(d.x,0,d.y)*(blocked ? .24f : distance);
            Stride(ref p,delta,u,sprint ? .215f : .12f);
            p.Turn+=new Vector3(forward ? 23 : back ? -14 : 6,-d.x*17,-d.x*12)*load;
            p.Hips.y-=load*(forward ? .14f : .072f);
            p.Palm+=new Vector3(.028f,.056f,-.11f)*load;
            p.Steel=Blade.Blend(Guard,Grip(.36f,forward ? .91f : 1.22f,.31f,forward ? 9 : -17,24*d.x,-55),load);
            if(blocked)
            {
                float check=Pulse(seconds,.26f,.39f,.43f,.77f);
                p.Turn.z+=27*check; p.Hips.x-=.11f*check;
            }
        }

        static void Lower(ref Pose p,float amount)
        {
            p.Hips+=new Vector3(0,-.21f,-.115f)*amount;
            p.Turn.x+=31*amount;
            p.Look.x+=8*amount;
            p.Steel.Grip.y-=amount*.25f;
            p.Palm.y-=amount*.23f;
        }

        static void Thrust(ref Pose p,float t,float height,bool lunge,bool shortGrip=false)
        {
            float draw=Pulse(t,0,.21f,.22f,.42f);
            float arm=Pulse(t,.2f,.41f,.51f,.97f);
            float advance=Pulse(t,.26f,.47f,.56f,.91f);
            float travel=(lunge ? .29f : .11f)*advance;
            float move=Pulse(t,.29f,.51f,.54f,.92f);
            float lift=4*move*(1-move)*.075f;
            p.Root+=p.Facing*Vector3.forward*travel;
            p.Right+=new Vector3(0,lift,(lunge ? .56f : .21f)*move-travel);
            p.Left.z-=travel;
            p.Hips+=new Vector3(-.018f,-(lunge ? .155f : .05f)*advance,.04f*arm);
            p.Turn+=new Vector3(13,-20,1)*advance+new Vector3(-6,15,0)*draw;
            p.Palm+=new Vector3(-.035f,.24f,-.45f)*arm;
            p.Steel=Blade.Blend(Guard,Grip(.265f,1.19f,.28f,-16,-14,-35),draw);
            p.Steel=Blade.Blend(p.Steel,Grip(.135f,1.32f+.205f*height,shortGrip ? .49f : .73f,
                -2-11*height,-8,-55),arm);
        }

        static void LongArm(ref Pose p,float t,int variant,bool pike=false)
        {
            p.Tool=pike ? Weapon.Pike : Weapon.Musket;
            float wind=Pulse(t,0,.28f,.29f,.5f);
            float drive=Pulse(t,.3f,.49f,.55f,.98f);
            bool stock=variant==4,brace=variant==3;
            float line=variant==1 ? -.18f : variant==2 ? -.07f : .09f;
            var rest=Grip(.295f,1.105f,.106f,-12,-22);
            var chamber=Grip(.31f,1.08f+line,-.056f,-3,-16);
            var jab=Grip(.241f,1.16f+line,variant==2 ? .162f : .33f,0,-9);
            if(stock || brace)
            {
                chamber=Grip(.34f,1.17f,.326f,-12,-79,-12);
                jab=brace ? Grip(.33f,1.31f,.36f,-9,-81,-17) : Grip(.12f,1.325f,.53f,8,-124,8);
                wind=Pulse(t,0,.27f,.65f,1);
            }
            p.Steel=Blade.Blend(Blade.Blend(rest,chamber,wind),jab,drive);
            p.Support=pike ? .496f : .35f+.065f*wind-.09f*drive;
            p.Turn=new Vector3(6+drive*13-7*wind,22+18*wind+(stock ? -39 : 4)*drive,3*drive);
            p.Left.z=.14f;
            p.Right.z=-.16f;
            p.Hips+=new Vector3(0,-.063f,-.04f)*wind+new Vector3(0,-.035f,.096f)*drive;
            p.Left+=new Vector3(0,.065f*Sin(PI*drive),.16f*drive);
        }

        static void Strike(ref Pose p,Move move,float t,float height)
        {
            if(move.Power==2)
            {
                float load=Pulse(t,.17f,.36f,.46f,.6f);
                t=t<.46f ? .43f*S(0,.40f,t) : .43f+.57f*InverseLerp(.46f,1,t);
                p.Hips.y-=.07f*load; p.Look.x-=4*load;
            }
            if(move.Action is Kind.Thrust or Kind.Lunge)
            {
                Thrust(ref p,t,height,move.Action==Kind.Lunge);
                return;
            }
            Cut(ref p,t,move.Direction,height,move.Power>0,move.Action==Kind.Short ? .48f : 1);
            if(move.Action==Kind.Short) p.Steel.Grip.z-=.125f*Pulse(t,0,.26f,.53f,1);
        }

        static void Linked(ref Pose p,Move m,float u)
        {
            float first=Min(.68f,u*1.54f),second=Clamp01((u-.32f)/.68f);
            var b=p;
            if(m.Action==Kind.Cancel)
            {
                Cut(ref p,Min(.39f,u),Directions[5],0,true);
                if(m.Line==1) Evade(ref b,6,false,u-.23f);
                else b.Steel=Blade.Blend(Guard,GuardAt(0),Pulse(u,.23f,.38f,.74f,1));
                p=Blend(p,b,S(.28f,.45f,u));
                p.Root=b.Root;
                return;
            }
            if(m.Line==2)
            {
                Thrust(ref p,first,0,false);
                b.Steel=Blade.Blend(Guard,Grip(.135f,1.34f,.71f,-79,33,-22),Pulse(second,.15f,.48f,.5f,.95f));
                b.Turn.y-=24*Pulse(second,0,.42f,.56f,1);
            }
            else
            {
                Cut(ref p,first,Directions[m.Line==1 ? 4 : 5],0,false);
                Cut(ref b,second,Directions[m.Line==1 ? 0 : 1],0,false);
            }
            p=Blend(p,b,S(.32f,.53f,u));
        }

        static void MovingCut(ref Pose p,Move move,float seconds,float height)
        {
            bool heavy=move.Power>0;
            var attack=p;
            float t=Clamp01((seconds-.14f)/(move.Seconds-.14f));
            if(move.Line==0 || move.Line==4 && heavy)
                Thrust(ref attack,t,height,move.Line==0 && heavy);
            else
            {
                int line=move.Line switch {
                    1=>heavy ? 5 : 2, 2=>heavy ? 5 : 2, 3=>heavy ? 3 : 1,
                    4=>7, 5=>heavy ? 5 : 7, 6=>heavy ? 2 : 6, 7=>heavy ? 3 : 6, _=>0 };
                Cut(ref attack,t,Directions[line],height,heavy);
            }
            if(move.Line!=8) Evade(ref p,move.Line,false,seconds);
            else Lower(ref p,Pulse(seconds,.07f,.17f,.26f,.58f));
            float swing=S(0,.24f,t);
            p.Steel=Blade.Blend(p.Steel,attack.Steel,swing);
            p.Palm=Vector3.Lerp(p.Palm,attack.Palm,swing);
            p.Turn+=attack.Turn-Pose.Ready.Turn;
            p.Hips+=attack.Hips-Pose.Ready.Hips;
            p.Right+=attack.Right-Pose.Ready.Right;
            p.Left+=attack.Left-Pose.Ready.Left;
            p.Root+=attack.Root;
        }
    }
}
