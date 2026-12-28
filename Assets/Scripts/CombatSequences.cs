using UnityEngine;
using static UnityEngine.Mathf;
using Blade = PirateGame.Duel.Blade;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        static void Style(ref Pose p,Weapon w,float u,bool returning,float height)
        {
            p.Tool=w;
            switch(w)
            {
                case Weapon.Musket: case Weapon.Pike:
                    LongArm(ref p,u,returning ? w==Weapon.Pike ? 1 : 4 : 0,w==Weapon.Pike);
                    break;
                case Weapon.Rapier:
                    Thrust(ref p,u,height, !returning);
                    p.Steel=Blade.Blend(Grip(.24f,1.25f,.42f,-7,-12,-59),p.Steel,Pulse(u,0,.24f,.63f,1));
                    p.Turn.y-=12;
                    break;
                case Weapon.Dagger:
                    Thrust(ref p,u,height,false,true);
                    p.Turn.y+=33*Pulse(u,0,.18f,.21f,.42f);
                    if(returning) Cut(ref p,u,Directions[1],0,false,.68f);
                    p.Palm.y+=.26f;
                    break;
                case Weapon.Axe:
                    Cut(ref p,u,Directions[returning ? 3 : 4],height,true,.92f);
                    p.Turn.x+=14*Pulse(u,.44f,.7f,.764f,1);
                    break;
                case Weapon.Sabre:
                    Cut(ref p,u,Directions[returning ? 2 : 6],height,false,1.095f);
                    p.Turn.y+=17*Sin(2*PI*u);
                    break;
                default: Cut(ref p,u,Directions[returning ? 1 : 5],height,false); break;
            }
        }

        static void WeaponMove(ref Pose a,ref Pose b,Move m,float t,float height)
        {
            Weapon w=m.Tool;
            bool pole=w is Weapon.Pike or Weapon.Musket;
            if(m.Action==Kind.WeaponGuard)
            {
                a.Tool=w;
                if(pole) LongArm(ref a,t,3,w==Weapon.Pike);
                else
                {
                    int guard=w switch { Weapon.Dagger=>1,Weapon.Axe=>4,Weapon.Rapier=>2,Weapon.Sabre=>3,_=>0 };
                    float raise=Pulse(t,0,.32f,.68f,1);
                    a.Steel=Blade.Blend(Guard,GuardAt(guard),raise);
                    if(w==Weapon.Dagger) a.Palm+=new Vector3(.13f,.3f,.31f)*raise;
                    if(w==Weapon.Axe) a.Hips.y-=.106f*raise;
                }
                return;
            }
            if(m.Action==Kind.Finish || m.Action==Kind.Break)
            {
                bool broken=m.Action==Kind.Break,interrupt=!broken && m.Line==1;
                float gap=w switch { Weapon.Pike=>1.99f,Weapon.Musket=>2.07f,Weapon.Rapier=>1.98f,
                    Weapon.Dagger=>1.01f,Weapon.Sabre=>1.56f,Weapon.Axe=>1.21f,_=>1.33f };
                b=Opponent(gap);
                float fall=S(.08f,.32f,t);
                if(interrupt || broken && m.Line==0) fall*=1-S(.59f,.96f,t);
                Flinch(ref b,5,fall);
                b.Steel=Blade.Blend(Guard,Aside,fall);
                if(broken && m.Line==0) return;
                float u=Clamp01((t-.26f)/.74f);
                if(interrupt) u=Min(u,.23f);
                if(broken) Cut(ref a,u,Directions[m.Line==1 ? 6 : 4],-1,m.Line==2);
                else Style(ref a,w,u,false,-.83f);
                if(interrupt) Flinch(ref a,3,S(.43f,.61f,t));
                else if(!broken)
                {
                    float hit=w==Weapon.Axe ? .69f : pole ? .61f : .537f;
                    float collapse=S(hit,hit+.32f,t);
                    b.Hips.y-=.335f*collapse;
                    b.Palm.y-=.67f*collapse;
                    b.Turn.x+=55*collapse;
                    b.Root.z+=.213f*collapse;
                    b.Steel.Grip.y-=.492f*collapse;
                    b.Right.z+=.257f*collapse;
                    if(pole) a.Steel.Turn=Quaternion.Euler(7*Pulse(u,.17f,.41f,.67f,1),0,0)*a.Steel.Turn;
                }
                return;
            }
            if(m.Line==0) Style(ref a,w,t,false,height);
            else
            {
                var next=Pose.Ready;
                Style(ref a,w,Min(1,t/.58f),false,height);
                Style(ref next,w,Clamp01((t-.42f)/.58f),true,height);
                float link=S(.403f,.59f,t);
                var pos=Vector3.Lerp(a.Root,next.Root,link);
                a=Blend(a,next,link); a.Root=pos;
                a.Support=Lerp(a.Support,next.Support,link);
            }
        }

        static void Bearing(ref Pose p,ref Pose b,Move m,float t)
        {
            int n=m.Line;
            float w=Pulse(t,0,.26f,.71f,1);
            float breath=Sin(PI*2*t);
            var low=Grip(.39f,.94f,.18f,42,27,-24);
            if(m.Action==Kind.Swap)
            {
                float u=Clamp01((t*m.Seconds-.3f)/.55f);
                if(n==1) u=1-u;
                p.Tool=u<.5f ? Weapon.Cutlass : Weapon.Pistol;
                var hip=Grip(.36f,.91f,.17f,48,20,-13);
                p.Steel=u<.5f ? Blade.Blend(Guard,hip,S(0,.47f,u)) :
                    Blade.Blend(hip,Grip(.2f,1.43f,.59f,-2,-12,0),S(.53f,1,u));
                p.Turn.y+=19*Sin(PI*u);
                p.Release=Pulse(u,.35f,.48f,.52f,.665f);
                return;
            }
            if(m.Action==Kind.Rally)
            {
                switch(n)
                {
                    case 0: p.Look.y+=34*breath; p.Steel=Blade.Blend(Guard,low,.72f*w); p.Hips.z-=.1f*w; break;
                    case 1: p.Steel=Blade.Blend(Guard,Grip(.4f,1.81f,.3f,-68,12),w);
                        p.Palm=Vector3.Lerp(p.Palm,new(-.25f,1.42f,.56f),w); p.Look.y=22*breath; break;
                    case 2: case 7:
                        p.Steel=Blade.Blend(Guard,n==7 ? low : GuardAt(4),w);
                        if(n==2) p.Cant=Hanging(w);
                        Stride(ref p,new Vector3(n==7 ? .64f : -.22f,0,-.76f),S(.1f,.89f,t));
                        p.Look.y=54*w; break;
                    case 3: case 8:
                        Yield(ref p,t);
                        if(n==8)
                        {
                            b=Opponent(.2f); b.Root.x=1.06f; b.Yaw=0;
                            Yield(ref b,Max(0,t-.12f));
                        }
                        break;
                    case 4: case 5: case 6:
                        b=Opponent(-.31f); b.Root.x=-.81f; b.Yaw=0;
                        Flinch(ref b,n==6 ? 6 : 5,1);
                        Stride(ref p,n==5 ? new(.66f,0,.5f) : new(-.43f,0,.51f),S(.02f,.57f,t));
                        p.Steel=Blade.Blend(Guard,GuardAt(n==6 ? 4 : 0),S(.31f,.6f,t));
                        if(n==6) p.Cant=Hanging(S(.31f,.6f,t));
                        p.Yaw-=(n==5 ? 46 : 13)*S(.28f,.91f,t); break;
                    case 9:
                        LongArm(ref p,t,0);
                        p.Steel=Blade.Blend(p.Steel,Grip(.31f,1.04f,.22f,-51,-27),S(.22f,.48f,t));
                        p.Look.y+=18*w; break;
                }
                return;
            }
            switch(n)
            {
                case 0: p.Steel=Blade.Blend(Guard,low,w); break;
                case 1: p.Steel=Blade.Blend(low,Guard,w); break;
                case 2: case 3:
                    Stride(ref p,n==2 ? Vector3.forward*.7f : new(.65f,0,.1f),S(.17f,.84f,t));
                    p.Steel=Blade.Blend(Guard,GuardAt(2),w);
                    if(n==3) p.Yaw=-31*S(.14f,.87f,t);
                    break;
                case 4:
                    Stride(ref p,Vector3.forward*.91f,S(.05f,.48f,t),.19f);
                    Stride(ref p,Vector3.forward*.78f,S(.5f,.95f,t),.18f);
                    p.Steel=Blade.Blend(Guard,Grip(.421f,1.02f,.12f,27,65,-25),w);
                    break;
                case 5: p.Steel=Blade.Blend(Guard,Grip(.235f,1.21f,.295f,-24,-16,-18),w); p.Turn.x+=13*w; break;
                case 6: case 7:
                    p.Steel=Blade.Blend(Guard,low,w); p.Steel.Grip.y+=.017f*w*Sin(t*67);
                    p.Turn.x+=(16+4*breath)*w; p.Look.x+=17*w; p.Open=.14f;
                    if(n==7) { p.Hips.x-=.12f*w; p.Right.y+=.06f*w; p.Palm+=new Vector3(.281f,.03f,.18f)*w; }
                    break;
                case 8:
                    p.Steel=Blade.Blend(Guard,Aside,S(.61f,1,t));
                    p.Steel.Grip.x+=.18f*w;
                    p.Steel.Turn=Quaternion.Euler(0,25*w,0)*p.Steel.Turn*Quaternion.Euler(360*S(.09f,.84f,t),0,0);
                    p.Turn.y+=25*breath;
                    break;
                case 9:
                    p.Steel=Blade.Blend(Guard,Grip(.25f,1.23f,.466f,-12,-76,-52),w);
                    p.Palm=Vector3.Lerp(p.Palm,p.Steel.Point(new(.02f,.068f,.205f+.425f*S(.3f,.74f,t))),w);
                    p.Look.x+=25*w;
                    break;
            }
        }

        static void Yield(ref Pose p,float t)
        {
            Drop(ref p,(t-.24f)/.45f);
            float hands=S(.28f,.68f,t);
            p.Palm=Vector3.Lerp(p.Palm,new(-.395f,1.735f,.23f),hands);
            p.Steel=Blade.Blend(p.Steel,Grip(.395f,1.73f,.24f,-59,18,18),hands);
            p.Open=1;
            p.Hips.y-=.105f*hands;
        }

        static void Impact(ref Pose a,ref Pose b,ref Pose c,Move m,float t)
        {
            int n=m.Line;
            if(m.Action==Kind.Wound)
            {
                Flinch(ref a,n,n==6 ? S(.18f,.61f,t) : Pulse(t,.19f,.34f,.49f,1));
                return;
            }
            if(n==5) { Engage(ref a,ref b,0,t,Kind.Brace); Flinch(ref a,5,Pulse(t,.49f,.65f,.74f,.97f)); return; }
            if(n==6) { Cut(ref a,Min(t,.32f),Directions[5],0,true); Flinch(ref a,3,Pulse(t,.27f,.42f,.61f,1)); return; }
            if(n is 0 or 1 or 7)
            {
                b=Opponent(n==1 ? 1.45f : 1.33f);
                if(n==7)
                {
                    b.Root.x=.39f; b.Root.z=1.21f;
                    c=Opponent(1.21f); c.Root.x=-.45f; c.Steel=Aside;
                    Flinch(ref c,2,S(.638f,.86f,t));
                }
                b.Steel=Aside;
                Flinch(ref b,n==1 ? 3 : 2,Pulse(t,n==7 ? .53f : .36f,n==7 ? .71f : .53f,.71f,1));
            }
            float time=t;
            if(n is 0 or 3 or 4)
            {
                time=Min(t,.376f);
                Cut(ref a,time,Directions[6],n==4 ? -1 : 0,false);
                a.Steel.Turn=Quaternion.Euler(-12,26,0)*a.Steel.Turn;
                var hold=Pose.Ready;
                Cut(ref hold,time,Directions[6],n==4 ? -1 : 0,false);
                a=Blend(hold,a,S(.43f,.56f,t));
                a=Blend(a,Pose.Ready,S(.56f,1,t));
            }
            else Cut(ref a,time,Directions[6],0,n==2 || n==7);
        }

        internal static void Sample(Move move,float seconds,float height,out Pose a,out Pose b,out Pose c)
        {
            a=Pose.Ready; b=c=default;
            float t=Clamp01(seconds/move.Seconds);
            int n=move.Line;
            var k=move.Action;
            switch(k)
            {
                case Kind.Cut: case Kind.Thrust: case Kind.Lunge: case Kind.Short:
                    Strike(ref a,move,t,height); break;
                case Kind.Link: case Kind.Cancel: Linked(ref a,move,t); break;
                case Kind.Step: case Kind.Blocked:
                    Evade(ref a,n,move.Power==1,seconds,k==Kind.Blocked); break;
                case Kind.StepCut: MovingCut(ref a,move,seconds,height); break;
                case Kind.Duck: Lower(ref a,Pulse(seconds,.1f,.20f,.20f,.30f)); break;
                case Kind.Slip when move.Power==0: case Kind.Twist:
                    float sway=Pulse(seconds,.1f,.2f,.21f,.31f)*move.Direction.x;
                    a.Hips.x+=.105f*sway; a.Turn.z-=17*sway; a.Turn.y+=(k==Kind.Twist ? 49 : 9)*sway;
                    a.Steel.Grip.x+=.198f*sway; a.Palm.x+=.169f*sway; break;
                case Kind.Clash: case Kind.Lock: Cross(ref a,ref b,move,t); break;
                case Kind.Point: case Kind.Stock: LongArm(ref a,t,k==Kind.Stock ? 4 : n); break;
                case Kind.Break: case Kind.Style: case Kind.WeaponGuard: case Kind.Finish:
                    WeaponMove(ref a,ref b,move,t,height); break;
                case Kind.Recoil: case Kind.Wound: Impact(ref a,ref b,ref c,move,t); break;
                case Kind.Stance: case Kind.Rally: case Kind.Swap: Bearing(ref a,ref b,move,t); break;
                case >=Kind.Kick and <=Kind.Distract: Close(ref a,ref b,ref c,move,t); break;
                default: Defence(ref a,ref b,ref c,move,t); break;
            }
        }
    }
}
