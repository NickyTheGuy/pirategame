using UnityEngine;
using static UnityEngine.Mathf;
using Blade = PirateGame.Duel.Blade;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        // Outside, inside, medium, St George and hanging. The two blades share
        // one point in deck space from first engagement until the beat releases.
        static Blade GuardAt(int guard)=>guard switch {
            0=>Grip(.34f,1.36f,.54f,-53,-32,-43),
            1=>Grip(-.125f,1.34f,.51f,-52,22,38),
            2=>Grip(.13f,1.38f,.58f,-18,-11,-33),
            3=>Grip(.28f,1.80f,.43f,-6,-81,-54),
            _=>Grip(.32f,1.71f,.45f,39,-66,-78) };

        static float Hanging(float lift)=>-62*lift*(2-lift);

        static Vector3 Catch(ref Pose a,Vector2 d,float side,float meet,float beat,bool block)
        {
            var centre=new Vector3(.135f*d.x,1.31f+.228f*d.y,.585f);
            var cross=new Vector3(-.74f*Abs(d.y)-.20f,.78f*Abs(d.x)+.53f*d.y,.58f).normalized;

            var lift=block ? Vector3.back*.081f : new Vector3(.068f*side,.039f,.038f);
            centre+=beat*lift;
            var tilt=Quaternion.AngleAxis((block ? -7 : 19)*beat*side,Vector3.forward);
            var angle=Quaternion.LookRotation(tilt*cross,Vector3.up)*Quaternion.Euler(0,0,-49*side);
            var catchBlade=new Blade(centre-angle*new Vector3(0,.012f,.255f),angle);
            a.Steel=Blade.Blend(a.Steel,catchBlade,meet);
            a.Turn+=new Vector3(-4,side*15,-8*side)*meet+new Vector3(block ? -14 : 8,-side*12,6*side)*beat;
            a.Hips.y-=.066f*meet;
            a.Palm.z-=.166f*meet;
            return centre;
        }

        static void Engage(ref Pose a,ref Pose b,int line,float u,Kind kind)
        {
            bool block=kind==Kind.Brace,early=kind==Kind.Miss,late=kind==Kind.Late;
            bool emergency=kind==Kind.Emergency;
            var d=Directions[line];
            float wind=Pulse(u,0,.26f,.27f,.47f);
            float attack=Pulse(u,.24f,.465f,.565f,.98f);
            float meet=Pulse(u,block ? .03f : emergency ? .372f : .285f,.465f,block ? .76f : .61f,1);
            float beat=Pulse(u,.465f,.565f,.626f,.82f);
            if(early) meet=Pulse(u,0,.14f,.2f,.39f);
            if(late) meet=Pulse(u,.5f,.62f,.76f,.99f);
            if(early || late) beat=0;
            if(emergency) Cut(ref a,Min(u,.34f),Directions[5],0,true);
            if(emergency) a=Blend(a,Pose.Ready,meet);
            float side=d.x<-.01f ? -1 : 1;
            var centre=Catch(ref a,d,side,meet,beat,block);
            b.Root.z=1.265f;
            // The high left chamber must stay on one side of the half turn
            // to contact. Otherwise shortest-arc interpolation reverses mid-cut.
            float cant=line==7 && !early && !late ? 62 : -82*side;
            var strike=Grip(.26f-.29f*d.x,1.35f+.21f*d.y,.35f,-24-35*d.y,-62*d.x,cant);
            var lineIn=new Vector3(.32f*d.x-.32f,.54f*d.y+.09f,1).normalized;
            var edge=Quaternion.LookRotation(lineIn)*Quaternion.Euler(0,0,side*55);
            var local=Quaternion.Inverse(b.Facing)*(centre-b.Root);
            var intercept=new Blade(local-edge*new Vector3(0,.019f,.36f),edge);
            if(early || late)
            {
                intercept=Grip(.06f,1.3f,.70f,-4,4,-54);
                b.Root.z=1.52f;
                Flinch(ref a,2,Pulse(u,.44f,.56f,.61f,.98f));
            }
            b.Steel=Blade.Blend(Blade.Blend(Guard,strike,wind),intercept,attack);
            b.Hips+=new Vector3(0,-.07f,.105f)*attack;
            b.Turn+=new Vector3(11,-19,7*side)*attack+new Vector3(-4,28*side,0)*wind;
            b.Right.z+=.14f*attack;
            b.Palm.z-=.22f*attack;
            if(!block && !early && !late)
            {
                float recoil=Pulse(u,.565f,.71f,.76f,1);
                b.Steel.Turn=Quaternion.Euler(-28*recoil,-32*side*recoil,0)*b.Steel.Turn;
                b.Turn.x-=recoil*18;
            }
        }

        // Keep one opening, distance and release time across the comparison.
        static void Measure(ref Pose a,ref Pose b,Move m,float u)
        {
            int n=m.Line;
            b=Opponent(1.99f);
            LongArm(ref b,u,0);
            if(n<=2)
            {
                bool hold=n==0;
                float rise=Pulse(u,hold ? 0 : n==1 ? .314f : .51f,hold ? .18f : n==1 ? .461f : .674f,.7f,1);
                float beat=Pulse(u,.46f,.608f,.65f,.89f);
                float pressure=hold ? -.105f*beat : 0;
                float turn=n==1 ? beat : 0;
                a.Steel=Blade.Blend(Guard,Grip(.315f+.14f*turn,1.187f,.46f+pressure,-21-23*turn,-69,-41),rise);
                a.Turn.y+=rise*17+turn*21;
                a.Hips.y-=rise*.061f;
                a.Turn.x+=pressure*113;
                if(n==2) Flinch(ref a,2,Pulse(u,.46f,.56f,.65f,.94f));
                else
                {
                    b.Steel.Turn=Quaternion.Euler(-5*turn,-19*turn,0)*b.Steel.Turn;
                    b.Steel.Grip.z+=pressure;
                }
                return;
            }
            float delay=n==8 ? .77f : .46f;
            if(n==7) Stride(ref a,Vector3.right*1.26f,Clamp01((u*m.Seconds-delay)/.28f),.062f);
            else
            {
                int line=n switch { 3=>0,5=>6,6=>4,_=>2 };
                Evade(ref a,line,false,u*m.Seconds-delay+.13f);
                if(n==3)
                {
                    float slip=Pulse(u,.24f,.44f,.68f,.994f);
                    a.Root.x+=.355f*S(.28f,.451f,u);
                    a.Turn.z-=17*slip;
                }
                if(n==8) Flinch(ref a,2,Pulse(u,.459f,.55f,.6f,.94f));
            }
        }

        internal static readonly Vector3 ChainOffset=new(.15f,-.30f,0);

        // The first deflection carries both swords into the next attack.
        // Keep the hilts ahead of the shoulders throughout the change of line.
        static void Chain(ref Pose a,ref Pose b,float u)
        {
            b.Root.z=1.31f;
            float high=Pulse(u,.084f,.235f,.29f,.528f);
            float low=Pulse(u,.47f,.73f,.794f,.992f);
            float carry=Pulse(u,.23f,.51f,.51f,.745f);
            float press=Pulse(u,.088f,.234f,.8f,1);
            float spring=Pulse(u,.245f,.315f,.327f,.48f)-Pulse(u,.745f,.81f,.824f,.96f);
            var highGuard=Grip(.247f,1.311f,.475f,-33,-55,-42);
            var lowGuard=Grip(.347f,1.175f,.453f,8,-61,-52);
            var middle=Grip(.365f,1.235f,.37f,-17,-75,-42);
            a.Steel=Blade.Blend(Blade.Blend(Blade.Blend(Guard,middle,carry),highGuard,high),lowGuard,low);
            a.Steel.Grip+=new Vector3(-.056f,.034f,-.033f)*spring;
            a.Turn+=new Vector3(-4,-11,4)*high+new Vector3(9,19,-6)*low;
            a.Hips+=new Vector3(0,-.04f,-.052f)*press;
            a.Palm.z-=.14f*press;
            // Turn the pommel out on the attacking side. This lets the elbow
            // pass alongside the ribs while the point leads the next cut.
            var chamber=Grip(.39f,1.378f,.307f,-57,18,23);
            var returnCut=Grip(.405f,1.194f,.316f,-30,22,6);
            var wind=Blade.Blend(Grip(.29f,1.29f,.44f,-46,-12,15),chamber,Pulse(u,0,.115f,.155f,.24f));
            wind=Blade.Blend(wind,returnCut,Pulse(u,.255f,.54f,.54f,.75f));
            float attack=Max(Pulse(u,.108f,.232f,.276f,.421f),Pulse(u,.551f,.728f,.78f,.959f));
            var grip=Vector3.Lerp(new Vector3(.285f,1.202f,.448f),new Vector3(.235f,1.062f,.467f),S(.31f,.64f,u));
            a.Steel.Grip.y-=.12f*press;
            var point=a.Steel.Point(new Vector3(0,.012f,.255f));
            // Approach outside the other blade and close the final gap
            // with the intercept. Leave enough space between the two beats.
            var approach=Vector3.Lerp(new Vector3(.31f,-.12f,0),new Vector3(.37f,.11f,0),S(.35f,.53f,u));
            var aim=Quaternion.Inverse(b.Facing)*(point-b.Root)-grip+approach;
            var edge=Quaternion.LookRotation(aim)*Quaternion.Euler(0,0,23);
            b.Steel=Blade.Blend(wind,new Blade(grip,edge),attack);
            b.Steel.Grip.y-=.12f*(1-attack)*press;
            b.Turn+=new Vector3(6,14,-5)*attack+new Vector3(-3,12,2)*carry;
            b.Hips+=new Vector3(0,-.046f,.085f)*press;
            b.Palm.z-=.15f*press;
            b.Right.z+=.12f*press;
        }

        static void Defence(ref Pose a,ref Pose b,ref Pose c,Move m,float u)
        {
            if(m.Action==Kind.Measure) { Measure(ref a,ref b,m,u); return; }
            if(m.Action==Kind.Guard)
            {
                float raise=Pulse(u,0,.29f,.72f,1);
                a.Steel=Blade.Blend(Guard,GuardAt(m.Line),raise);
                a.Cant=m.Line==4 ? Hanging(raise) : m.Line==3 ? 33*raise : 0;
                a.Turn.y+=m.Line==1 ? -14*raise : 11*raise;
                a.Hips.y-=.04f*raise;
                return;
            }
            b=Opponent(1.31f);
            if(m.Action==Kind.PointParry || m.Action==Kind.Slip)
            {
                bool butt=m.Line==2 && m.Action==Kind.PointParry;
                bool low=m.Line==1;
                b.Root.z=butt ? 1.135f : 2.075f;
                LongArm(ref b,u,butt ? 4 : low ? 1 : 0);
                float evade=Pulse(u,.335f,.48f,.62f,.92f);
                if(m.Action==Kind.Slip)
                {
                    a.Hips.x+=.118f*evade;
                    a.Turn.z-=22*evade;
                    a.Steel.Grip.x+=.15f*evade;
                    return;
                }
                float beat=Pulse(u,.475f,.61f,.66f,.93f);
                var centre=new Vector3(.002f+.16f*beat,(low ? 1.024f : 1.297f)+.072f*beat,butt ? .50f : .59f);
                var turn=Quaternion.Euler(-10-16*beat,-76+16*beat,-54);
                a.Steel=Blade.Blend(Guard,new Blade(centre-turn*new Vector3(0,.012f,.304f),turn),evade);
                var line=Quaternion.Inverse(b.Facing)*(centre-b.Root);
                var q=Quaternion.Euler(0,-11*beat,0)*b.Steel.Turn;
                var offset=butt ? new Vector3(0,0,-.32f) : new Vector3(.047f,.012f,1.22f);
                b.Steel=Blade.Blend(b.Steel,new Blade(line-q*offset,q),Pulse(u,.36f,.48f,.61f,.8f));
                a.Turn.y+=20*beat;
                return;
            }
            if(m.Action==Kind.Double)
            {
                Engage(ref a,ref b,0,u,Kind.Parry);
                c=Opponent(1.17f); c.Root.x=-.82f; c.Yaw=146;
                Vector3 point=a.At(a.Steel.Point(new Vector3(0,.025f,.5f)));
                var angle=Quaternion.Euler(-8,17,-60);
                var local=Quaternion.Inverse(c.Facing)*(point-c.Root);
                float meet=Pulse(u,.245f,.477f,.54f,.91f);
                c.Steel=Blade.Blend(Guard,new Blade(local-angle*new Vector3(0,.021f,.515f),angle),meet);
                c.Turn.x+=17*meet;
                return;
            }
            if(m.Action==Kind.Chain) { Chain(ref a,ref b,u); return; }
            if(m.Action==Kind.Miss && m.Line==1)
            {
                bool first=u<.5f;
                Engage(ref a,ref b,first ? 7 : 2,first ? 2*u : 2*u-1,m.Action);
                return;
            }
            if(m.Action==Kind.Riposte)
            {
                Engage(ref a,ref b,6,Min(u/.62f,1),Kind.Parry);
                float counter=Clamp01((u-.36f)/.64f);
                var next=Pose.Ready;
                Cut(ref next,counter,m.Direction,0,m.Power>0);
                float weight=S(.355f,.55f,u);
                a=Blend(a,next,weight);
                Stride(ref a,Vector3.forward*.27f,S(.38f,.71f,u));
                Flinch(ref b,2,Pulse(counter,m.Power==0 ? .35f : .56f,m.Power==0 ? .51f : .71f,.75f,1));
                return;
            }
            if(m.Power>0) a.Steel=Grip(.36f,.95f,.3f,44,24,-30);
            Engage(ref a,ref b,m.Line,u,m.Action);
        }

        static void Cross(ref Pose a,ref Pose b,Move m,float u)
        {
            bool bind=m.Action==Kind.Lock;
            b=Opponent(1.318f);
            float contact=bind ? .32f : .45f;
            float hold=bind ? .70f : .51f;
            float meet=Pulse(u,.14f,contact,hold,1);
            float strain=Pulse(u,contact,contact+.04f,hold,.89f);
            float shove=Pulse(u,hold,hold+.105f,hold+.123f,1);
            float grind=bind ? Sin(56*u)*.017f*strain : 0;
            float advantage=!bind && m.Line==1 ? .091f*strain : grind;
            for(int i=0;i<2;i++)
            {
                ref Pose p=ref (i==0 ? ref a : ref b);
                float s=i==0 ? 1 : -1;
                float load=Pulse(u,0,.165f,.17f,contact);
                var wind=Grip(.36f,1.51f,.31f,-51,44,-37);
                var turn=Quaternion.Euler(-37+grind*148,-49+grind*86,-43);
                var center=new Vector3(0,1.39f+grind,.659f+advantage*s);
                var lockAt=new Blade(center-turn*new Vector3(0,.013f,.375f),turn);
                p.Steel=Blade.Blend(Blade.Blend(Guard,wind,load),lockAt,meet);
                p.Steel.Turn=Quaternion.Euler(-18*shove,29*shove,0)*p.Steel.Turn;
                p.Turn+=new Vector3(13,9,6)*meet+new Vector3(-12,22,-6)*load;
                p.Hips+=new Vector3(0,-.076f,.066f)*meet;
                p.Palm+=new Vector3(.08f,.18f,.15f)*meet;
            }
            if(bind && m.Line==1) Kick(ref a,S(.5f,.92f,u));
            if(bind && m.Line==2) a.Palm=Vector3.Lerp(a.Palm,new(-.19f,1.22f,.74f),shove);
            if(bind && m.Line==3) Flinch(ref a,3,Pulse(u,.64f,.75f,.81f,1));
            if(bind && m.Line is 1 or 2 || !bind && m.Line==1)
                Stride(ref b,Vector3.forward*.355f,S(hold,.97f,u));
        }
    }
}
