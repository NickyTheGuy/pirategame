using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        // Retiming only. The server's wind-up, contact and recovery own the
        // three intervals. An animation never picks a victim or extends reach.
        internal static Pose BoardingCut(float age,float hit,float recovery,bool back,bool chop,bool level,int take)
        {
            float start=chop ? .43f : .25f;
            float end=chop ? .75f : .49f;
            float half=Min(.15f,hit*.54f);
            float t=age<hit-half ? start*InverseLerp(0,hit-half,age) :
                age<hit+half ? Lerp(start,end,InverseLerp(hit-half,hit+half,age)) :
                Lerp(end,1,InverseLerp(hit+half,hit+recovery,age));
            Vector2 line=chop ? new(-.16f,-.99f) : level ? Vector2.right :
                back ? new(.89f,.46f) : new(-.86f,-.51f);
            var p=Pose.Ready;
            Cut(ref p,t,line,0,chop);
            VaryBoarding(ref p,age,hit,recovery,take,back ? -1 : 1);
            return p;
        }

        internal static Pose BoardingParry(float beat,int take)
        {
            // The same high catch and short outward beat as the duel, with
            // the line kept inside the first-person sight picture.
            var p=Pose.Ready;
            Catch(ref p,new Vector2(.12f+.13f*Accent(take),1).normalized,1,1,beat,false);
            return p;
        }

        internal static Pose BoardingGun(float age,float hit,float recovery,bool stock,bool low,int take)
        {
            var p=Pose.Ready;
            float t=age<hit ? .5f*InverseLerp(0,hit,age) : Lerp(.5f,1,InverseLerp(hit,hit+recovery,age));
            LongArm(ref p,t,stock ? 4 : low ? 1 : 0);
            VaryBoarding(ref p,age,hit,recovery,take,1);
            return p;
        }

        static void VaryBoarding(ref Pose pose,float age,float hit,float recovery,int take,float side)
        {
            float a=Accent(take);
            Wind(ref pose,a*Pulse(age/hit,0,.41f,.49f,.94f),
                a*Pulse((age-hit)/recovery,.08f,.53f,.61f,1),side);
        }

        // Same recoil axis as the drill. Derive the response from replicated
        // health so observers agree even after a missed snapshot.
        internal static Vector3 BoardingFlinch(in CharacterHealth health)
        {
            var v=health.Flinch;
            if(v==Vector3.zero) return default;
            float a=Accent(((CharacterHealth.Maximum-health.HP+10)/25)%TakeCount);
            return Quaternion.Euler(0,16*a,0)*v*(.76f+.14f*a);
        }
    }

    // A report is in the Jackal's deck frame, just like the posed weapons.
    // Guide the nearest portion of the real edge to it, before solving either
    // wrist. Limit the correction for stale reports, steps and oblique hits.
    internal readonly struct BladeContact
    {
        internal readonly Vector3 Point;
        readonly float start,hold;
        internal readonly bool Defending;
        internal BladeContact(Vector3 point,bool steel,bool pause,bool defending=false)
        {
            Point=point;
            Defending=defending;
            start=Time.time;
            hold=pause ? (steel ? MeleeEffects.BladeSeconds : MeleeEffects.HitSeconds) : .001f;
        }

        internal float Beat=>Defending ? Mathf.Sin(Mathf.PI*Weight) : 0;
        internal bool Fresh=>hold>0 && Time.time-start<=hold;

        internal float Weight=>hold==0 ? 0 : Mathf.SmoothStep(1,0,(Time.time-start-hold)/.14f);

        internal float Gap(Transform heel,Transform tip)
        {
            if(!heel || !tip) return float.PositiveInfinity;
            var along=tip.position-heel.position;
            return Vector3.Distance(Point,heel.position+along*Mathf.Clamp01(
                Vector3.Dot(Point-heel.position,along)/along.sqrMagnitude));
        }

        internal void Fit(Transform grip,Vector3 tip,Vector3 heel)
        {
            float weight=Weight;
            if(weight==0) return;
            Vector3 offset=Point-grip.position;
            Vector3 edge=tip-heel;
            float u=Mathf.Clamp01(Vector3.Dot(grip.InverseTransformPoint(Point)-heel,edge)/
                Mathf.Max(.0001f,edge.sqrMagnitude));
            var from=grip.TransformVector(heel+edge*u);
            if((offset-from).sqrMagnitude>.85f*.85f) return;
            var turn=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(from,offset),40);
            // At close measure the contact can be inside the axe head
            // or socket. Withdraw the hand instead of lengthening the arm.
            var correction=offset-turn*from;
            float retreat=Mathf.Clamp(-Vector3.Dot(grip.forward,correction),0,.19f);
            var shift=Vector3.ClampMagnitude(correction,(heel==tip ? .28f : .22f)+retreat);
            grip.SetPositionAndRotation(grip.position+weight*shift,
                Quaternion.Slerp(Quaternion.identity,turn,weight)*grip.rotation);
        }
    }
}
