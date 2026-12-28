using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        internal const int TakeCount=3;

        // The middle take gathers in early. The wider one opens the shoulder
        // and carries more of the weight through the recovery.
        internal static float Accent(int take)=>take switch { 1=>-.57f, 2=>1, _=>0 };

        static void Flourish(ref Duel.Blade blade,float gather,float release,float side)
        {
            blade.Grip+=new Vector3(.048f*side,-.075f,-.052f)*gather+
                new Vector3(-.045f*side,.092f,-.06f)*release;
            blade.Turn=Quaternion.Euler(12*gather-10*release,side*(14*gather-9*release),0)*blade.Turn;
        }

        static float AttackAccent(in Duel.Fighter fighter) =>
            Accent(Max(0,fighter.Blows-1)%TakeCount);

        internal static Vector3 DuelFlinch(in Duel.Fighter target,in Duel.Fighter attacker)
        {
            var local=Quaternion.Inverse(target.Facing)*target.Health.Flinch;
            float amount=AttackAccent(attacker);
            return Quaternion.Euler(0,16*amount,0)*local*(1+.22f*amount);
        }

        // Draw only. Hit tests use Duel.Pose. Never displace an active edge
        // or the frozen contact at the start of a recovery.
        internal static Duel.Blade DisplayBlade(in Duel.Fighter f,bool hitstop,Vector3 flinch)
        {
            var blade=Duel.Pose(f,hitstop);
            if(f.Live || f.Phase==Duel.Action.Guard) return blade;
            float amount=AttackAccent(f);
            float gather=0,release=0;
            if(f.Phase==Duel.Action.Strike && f.Age<f.Active)
            {
                float t=InverseLerp(0,f.Active,f.Age);
                gather=amount*Min(.8f,3*f.Active)*Pulse(t,0,.4f,.43f,.92f);
            }
            if(f.Phase==Duel.Action.Recover)
            {
                float pause=hitstop ? f.Pause : 0;
                release=amount*Pulse(InverseLerp(pause,f.Duration,f.Age),0,.44f,.51f,1);
            }
            if(f.British) { gather*=.52f; release*=.52f; }
            if(gather==0 && release==0 && flinch==Vector3.zero) return blade;
            var local=Quaternion.Inverse(f.Facing);
            blade.Turn=local*blade.Turn;
            var grip=blade.Grip;
            blade.Grip=Vector3.zero;
            Flourish(ref blade,gather,release,f.Technique==Duel.Move.Return ? -1 : 1);
            if(f.Phase is Duel.Action.Flinch or Duel.Action.Broken or Duel.Action.Ready)
            {
                blade.Grip+=new Vector3(.045f*flinch.x,-.04f*flinch.magnitude,.045f*flinch.z);
                blade.Turn=Quaternion.Euler(-7*flinch.z,6*flinch.x,-8*flinch.x)*blade.Turn;
            }
            return new Duel.Blade(grip+f.Facing*blade.Grip,f.Facing*blade.Turn);
        }

        static void Wind(ref Pose p,float gather,float release,float side)
        {
            // Vary the leading and trailing shoulder outside the contact
            // window, keeping the feet, grip at impact and weapon clock fixed.
            if(p.Tool is Weapon.Pike or Weapon.Musket or Weapon.Pistol or Weapon.Axe)
            {
                gather*=.52f;
                release*=.52f;
            }
            Flourish(ref p.Steel,gather,release,side);
            p.Turn+=new Vector3(-5,side*11,side*6)*gather+new Vector3(6,-side*13,side*4)*release;
            p.Palm+=new Vector3(-.045f,-.075f,.038f)*(gather+release);
        }

        static void Response(ref Pose p,float amount)
        {
            if(p.Reaction==0) return;
            float hit=amount*p.Reaction;
            // The existing body region determines the direction of the flinch.
            // Give the head and the balancing hand a little more travel.
            p.Turn+=new Vector3(-10,-9,6)*hit;
            p.Look+=new Vector3(-12,12,-6)*hit;
            p.Hips+=new Vector3(.036f,.032f,-.043f)*hit;
            p.Palm+=new Vector3(-.10f,.085f,.045f)*Max(0,hit);
            p.Steel.Grip+=new Vector3(.052f,-.095f,.026f)*hit;
        }

        internal static void Vary(Move m,float t,int take,ref Pose a,ref Pose b,ref Pose c)
        {
            float amount=Accent(take);
            bool defence=m.Action is Kind.Parry or Kind.Brace or Kind.Emergency or Kind.Riposte
                or Kind.Chain or Kind.Double or Kind.PointParry;
            bool shortWind=m.Action is Kind.Chain or Kind.Link || m.Action==Kind.Style && m.Line==1;
            float gather=amount*(shortWind ? Pulse(t,0,.078f,.088f,.165f) : Pulse(t,0,.155f,.195f,.31f));
            float release=amount*Pulse(t,.74f,.88f,.89f,1);
            if(defence)
            {
                if(m.Action==Kind.Chain) release=amount*Pulse(t,.85f,.92f,.935f,1);
                Wind(ref b,.45f*gather,.42f*release,1);
                if(m.Action==Kind.Double) Wind(ref c,-.35f*gather,-.33f*release,-1);
                if(m.Action==Kind.Riposte) Wind(ref a,0,.55f*amount*Pulse(t,.86f,.925f,.94f,1),1);
            }
            else if(m.Action!=Kind.Wound && !(m.Action==Kind.Break && m.Line==0))
            {
                if(m.Action==Kind.Recoil && m.Line<=1) release=amount*Pulse(t,.56f,.78f,.8f,1);
                if(m.Action is Kind.Finish or Kind.Break) release=0;
                float side=m.Action==Kind.Cut && m.Direction.x>0 ? -1 : 1;
                Wind(ref a,gather,release,side);
                if(m.Action==Kind.Clash) Wind(ref b,-.55f*gather,-.55f*release,-1);
            }
            Response(ref a,amount);
            Response(ref b,amount);
            Response(ref c,amount);
        }
    }
}
