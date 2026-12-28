using UnityEngine;
using static UnityEngine.Mathf;
using Blade = PirateGame.Duel.Blade;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        static Pose Opponent(float gap)
        {
            var b=Pose.Ready;
            b.Root.z=gap; b.Yaw=180;
            return b;
        }

        static void Flinch(ref Pose p,int part,float f)
        {
            p.Reaction=f;
            float side=part is 3 or 1 ? 1 : -1;
            p.Turn+=f*new Vector3(part==2 ? 23 : -17,side*27,side*14);
            p.Look+=f*new Vector3(part<2 ? -33 : 11,-side*25,side*15);
            p.Hips+=f*new Vector3(-side*.08f,part>=5 ? -.315f : -.094f,-.068f);
            p.Palm+=f*new Vector3(part==4 ? -.2f : .11f,.13f,-.095f);
            p.Steel=Blade.Blend(p.Steel,Grip(.45f,part==3 ? .79f : 1.02f,.25f,37,47,-68),f);
            if(part==5) p.Right+=f*new Vector3(.06f,.124f,.047f);
            if(part==6)
            {
                p.Hips+=new Vector3(0,-.34f,-.09f)*f;
                p.Turn.x+=66*f; p.Right.z+=.29f*f;
                p.Palm.y-=.75f*f; p.Steel.Grip.y-=.28f*f;
            }
        }

        static Blade Aside=>Grip(.45f,1.045f,.224f,21,52,-55);

        static void Kick(ref Pose p,float t)
        {
            float knee=Pulse(t,.05f,.35f,.68f,.97f);
            float extend=Pulse(t,.32f,.5f,.55f,.74f);
            p.Hips+=new Vector3(-.146f,-.03f,.055f)*Pulse(t,0,.3f,.72f,1);
            p.Turn+=new Vector3(-19,-12,-9)*knee;
            p.Right=Vector3.Lerp(p.Right,new(.084f,.444f,.361f),knee)+new Vector3(-.04f,.41f,.43f)*extend;
            p.Boot=-56*extend;
            p.Steel=Blade.Blend(p.Steel,Aside,knee);
            p.Palm+=new Vector3(-.14f,.23f,-.19f)*knee;
        }

        static void Drop(ref Pose p,float t)
        {
            var release=Grip(.35f,1.24f,.39f,-12,31,-51);
            float flight=Clamp01(t);
            p.Steel=Blade.Blend(p.Steel,release,Pulse(t,-.45f,0,.04f,.44f));
            p.Release=S(-.04f,.088f,t);
            p.Air=t>=0 ? 1 : 0;
            p.Thrown=release.Grip+new Vector3(.34f*flight,.11f*flight-1.27f*flight*flight,.06f*flight);
            p.Spin=Quaternion.Euler(-12*(1-flight),31+122*flight,-51+143*flight);
        }

        static void Toss(ref Pose p,float u,bool bottle)
        {
            float wind=Pulse(u,0,.235f,.25f,.445f);
            float launch=Pulse(u,.24f,.448f,.51f,1);
            p.Tool=bottle ? Weapon.Bottle : Weapon.Pistol;
            var ready=Grip(.29f,1.12f,.41f,0,-9);
            var loaded=Grip(.41f,1.61f,.082f,-37,21,-13);
            var release=Grip(.136f,1.46f,.679f,-7,0,4);
            p.Steel=Blade.Blend(Blade.Blend(ready,loaded,wind),release,launch);
            p.Turn.y+=wind*57-launch*24;
            p.Turn.x+=launch*12-wind*11;
            p.Palm.z-=launch*.25f;
            p.Release=S(.41f,.48f,u);
            p.Air=u>=.45f ? 1 : 0;
            float t=Clamp01((u-.45f)/.55f);
            p.Thrown=release.Grip+new Vector3(-.08f*t,1.03f*t-2.34f*t*t,3.25f*t);
            p.Spin=Quaternion.Euler(367*t,-26*t,68*t)*release.Turn;
        }

        static void Close(ref Pose a,ref Pose b,ref Pose c,Move m,float u)
        {
            var k=m.Action;
            bool kick=k==Kind.Kick,rear=k==Kind.BackElbow,tackle=k==Kind.Tackle;
            bool grapple=k>=Kind.Seize && k<=Kind.Shield && !tackle;
            bool weapon=k is Kind.Hilt or Kind.Pommel or Kind.Whip;
            float gap=kick ? 1.12f : weapon ? .91f : tackle ? 1.87f : .766f;
            b=Opponent(gap);
            b.Steel=Aside;
            if(k==Kind.Toss)
            {
                b=default;
                Toss(ref a,u,m.Tool==Weapon.Bottle);
                return;
            }
            if(k==Kind.Disarm && m.Line==1)
            {
                b=default;
                float crouch=Pulse(u,0,.385f,.53f,1);
                Lower(ref a,crouch);
                a.Hips.y-=.29f*crouch; a.Turn.x+=28*crouch;
                a.Steel=Blade.Blend(Guard,Grip(.36f,.08f,.49f,1,-21,-91),crouch);
                a.Release=1-S(.42f,.53f,u);
                a.Air=u<.495f ? 1 : 0;
                a.Thrown=new(.36f,.08f,.49f); a.Spin=Quaternion.Euler(1,-21,-91);
                return;
            }
            float wind=Pulse(u,0,.26f,.275f,.47f);
            float hit=Pulse(u,.254f,.469f,.54f,.96f);
            float push=S(.455f,.81f,u);
            float response=Pulse(u,.45f,.61f,.69f,1);
            if(kick) Kick(ref a,u);
            else if(weapon)
            {
                bool pistol=k==Kind.Whip;
                a.Tool=m.Tool;
                var bring=Grip(.39f,1.48f,.33f,-38,29,-26);
                var strike=pistol ? Grip(.14f,1.36f,.637f,-53,114,-24) :
                    k==Kind.Hilt ? Grip(.104f,1.32f,.685f,-82,23,6) : Grip(.146f,1.36f,.63f,-34,131,-59);
                a.Steel=Blade.Blend(Blade.Blend(pistol ? Grip(.34f,1.1f,.39f,11,0) : Guard,bring,wind),strike,hit);
                a.Turn+=new Vector3(13,-31,0)*hit+new Vector3(-5,26,-6)*wind;
                a.Palm.z-=.105f*hit;
            }
            else if(k==Kind.Distract)
            {
                a.Steel=Aside;
                a.Palm=Vector3.Lerp(a.Palm,new(-.13f,1.52f,.6f),hit);
                a.Open=S(.37f,.46f,u);
                b.Palm=Vector3.Lerp(b.Palm,new(-.03f,1.56f,.265f),response);
                b.Look.y+=53*response;
                return;
            }
            else if(grapple)
            {
                float clasp=Pulse(u,.08f,.30f,.58f,.81f);
                float pull=Pulse(u,.3f,.55f,.62f,.88f);
                bool seize=k is Kind.Seize or Kind.Disarm;
                bool turn=k is Kind.Throw or Kind.Shield;
                bool interrupted=k==Kind.Grapple && m.Line==1;
                a.Steel=Aside;
                b.Steel=Blade.Blend(Aside,Grip(.25f,1.21f,.29f,-47,18,-32),clasp);
                a.Open=1-clasp;
                a.Turn+=new Vector3(13,26,-6)*clasp;
                a.Hips.z+=.067f*clasp;
                if(k==Kind.Pull || turn)
                {
                    Stride(ref a,Vector3.back*.34f,S(.3f,.67f,u));
                    Stride(ref b,new Vector3(turn ? .295f : 0,0,-.415f),S(.35f,.69f,u));
                    b.Turn.x+=24*pull;
                }
                if(turn)
                {
                    b.Yaw+=167*S(.36f,.755f,u);
                    a.Turn.y+=31*pull;
                    if(k==Kind.Throw)
                    {
                        Stride(ref b,new Vector3(.535f,0,.57f),S(.57f,.9f,u));
                        c=Opponent(1.31f);
                        c.Root.x=1.21f;
                        c.Steel=Aside;
                        Flinch(ref c,2,S(.8f,.97f,u));
                    }
                    else
                    {
                        b.Steel=Blade.Blend(b.Steel,Aside,S(.42f,.55f,u));
                        b.Palm.y+=.44f*pull;
                    }
                }
                bool drive=k is Kind.Rail or Kind.Mast or Kind.Cannon or Kind.Shove;
                if(drive)
                {
                    Stride(ref a,Vector3.forward*.275f,push);
                    Stride(ref b,Vector3.forward*(k==Kind.Shove ? .78f : .36f),push);
                    b.Turn.x-=18*response;
                }
                Vector3 target=seize ? b.At(b.Steel.Grip+new Vector3(0,0,-.101f)) :
                    b.At(new Vector3(.174f,1.286f,.151f));
                a.Palm=Vector3.Lerp(a.Palm,target-a.Root,clasp);
                if(k is Kind.Mast or Kind.Rail or Kind.Cannon)
                    a.Steel=Blade.Blend(Aside,Grip(.45f,1.08f,.18f,-21,82,-41),Pulse(u,.07f,.31f,.78f,1));
                if(k==Kind.Disarm) Drop(ref b,(u-.454f)/.458f);
                if(k==Kind.Rail)
                {
                    float tip=S(.55f,.98f,u);
                    b.Turn.x-=68*tip;
                    b.Root+=new Vector3(0,.21f*Sin(tip*PI),.058f*tip);
                    b.Left.y+=.41f*tip; b.Right.y+=.22f*tip;
                }
                if(interrupted) Flinch(ref a,4,S(.44f,.68f,u));
                return;
            }
            else if(tackle)
            {
                Stride(ref a,Vector3.forward*1.22f,S(.03f,.49f,u),.21f);
                a.Steel=Aside;
                Lower(ref a,Pulse(u,.17f,.39f,.62f,.95f));
                a.Turn.y+=32*hit;
                a.Palm=Vector3.Lerp(a.Palm,new(-.19f,.97f,.46f),hit);
            }
            else
            {
                bool shoulder=k==Kind.Shoulder;
                if(rear) { b.Root.z=-.59f; b.Yaw=0; }
                a.Steel=Blade.Blend(Guard,Aside,wind+hit);
                a.Turn+=new Vector3(shoulder ? 30 : 7,rear ? -57 : 61,8)*hit;
                a.Palm=Vector3.Lerp(a.Palm,rear ? new(-.39f,1.29f,.06f) :
                    shoulder ? new(-.42f,1.04f,.19f) : new(.026f,1.38f,.32f),hit);
                a.Open=1-hit;
                a.Hips.z+=(rear ? -.135f : .145f)*hit;
                if(!rear) a.Left.z+=.215f*hit;
            }
            Stride(ref b,Vector3.forward*(rear ? -.36f : tackle ? .78f : .426f),push);
            Flinch(ref b,tackle ? 6 : weapon ? 0 : 2,tackle ? push : response);
        }
    }
}
