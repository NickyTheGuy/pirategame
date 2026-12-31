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
            // Lead with the shoulder, trail the hilt, then let the wrist
            // turn through before returning to guard. Do not deflect the
            // active edge or an edge held on its reported contact.
            float weight=chop ? 1.14f : .92f;
            float gather=weight*Pulse(age/hit,.02f,.37f,.46f,.87f);
            float release=weight*Pulse((age-hit)/recovery,.19f,.58f,.67f,1);
            float side=back ? -1 : 1;
            p.Turn+=new Vector3(-6*gather+7*release,side*(8*gather-11*release),-side*(6*gather+3*release));
            p.Steel.Grip+=new Vector3(side*.046f,chop ? .078f : .039f,-.059f)*gather+
                new Vector3(-side*.046f,-.041f,-.051f)*release;
            p.Steel.Turn=Quaternion.Euler(-11*gather+12*release,
                side*(13*gather-7*release),side*(-9*gather+19*release))*p.Steel.Turn;
            VaryBoarding(ref p,age,hit,recovery,take,back ? -1 : 1);
            return p;
        }

        // For the visible third-person arm. The first-person weapon keeps
        // the original sight picture and uses the very same contact time.
        internal static Pose DeckCut(float age,float hit,float recovery,bool back,bool chop,bool level,
            int take,out float highCut)
        {
            // Ease into the check after contact. The sailor will settle
            // back into their own guard from this end of the arc.
            float after=Clamp01((age-hit-.04f)/.15f);
            float clock=Min(age,hit+.04f)+.15f*after*(1-.5f*after);
            if(hit<.26f && age>=0 && age<hit)
                clock-=.033f*Sin(PI*age/hit);
            var pose=BoardingCut(clock,hit,recovery,back,chop,level,take);
            // Lead with the knuckles and let the point overtake them.
            float through=S(hit-.164f,hit-.01f,clock);
            var advance=chop ? new Vector3(.048f,-.184f,-.063f) :
                back ? new Vector3(.113f,level ? 0 : .041f,-.069f) : new Vector3(-.119f,-.089f,-.052f);
            var ray=pose.Steel.Turn*Vector3.forward;
            pose.Steel.Grip+=through*advance;
            pose.Steel.Turn=Quaternion.FromToRotation(ray,ray*.57f-through*advance)*pose.Steel.Turn;
            // Turn the elbow out before cutting down. The reverse cut
            // rolls the grip over while the elbow stays below the wrist.
            highCut=(chop ? 1 : back ? 0 : .34f)*S(hit-.181f,hit,clock);
            pose.Cant=back ? 48+50*S(hit-.128f,hit+.02f,clock)
                : -(chop ? 11 : 9)*S(hit-.12f,hit+.062f,clock);
            pose.Steel.Turn*=Quaternion.Euler(0,0,pose.Cant);
            return pose;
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
            float chamber=Pulse(age/hit,.09f,.48f,.67f,.91f);
            float check=Pulse((age-hit)/recovery,.1f,.46f,.55f,.98f);
            p.Steel.Grip+=new Vector3(.03f,.024f,-.071f)*chamber+
                new Vector3(-.043f,low ? .072f : .037f,-.024f)*check;
            p.Steel.Turn=Quaternion.Euler(-4*chamber+5*check,(stock ? 12 : 5)*chamber,
                7*chamber-8*check)*p.Steel.Turn;
            p.Turn+=new Vector3(-4*chamber+5*check,6*chamber-4*check,-4*check);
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
        // A musket still releasing another bind can yield under the new
        // blade. Both weapons travel together from the first touch.
        // Match the release to the first touch even if the last rendered
        // hold frame came before the slide finished (e.g. at 30 Hz).
        internal readonly Vector3 First;
        internal readonly Shipwright.VoyageMotion Opponent;
        readonly Vector3 travel;
        internal Vector3 Point=>travel==Vector3.zero ? First :
            First+travel*Mathf.Clamp01((Time.time-start)/.046f);
        readonly float start,hold;
        internal readonly bool Defending;
        internal BladeContact(Vector3 point,bool steel,bool pause,bool defending=false,Vector3 travel=default,
            Shipwright.VoyageMotion opponent=null)
        {
            First=point;
            this.travel=travel;
            Opponent=opponent;
            Defending=defending;
            start=Time.time;
            hold=pause ? (steel ? MeleeEffects.BladeSeconds : MeleeEffects.HitSeconds) : .001f;
        }

        internal float Pressure
        {
            get
            {
                if(!Defending || hold==0) return 0;
                float t=Time.time-start;
                return Mathf.SmoothStep(0,1,t/.068f)*Mathf.SmoothStep(1,0,(t-hold-.046f)/.217f);
            }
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
            if(!Alignment(offset,grip.TransformVector(heel),grip.TransformVector(tip-heel),grip.forward,
                    out var shift,out var turn)) return;
            grip.SetPositionAndRotation(grip.position+weight*shift,
                Quaternion.Slerp(Quaternion.identity,turn,weight)*grip.rotation);
        }

        internal static bool Alignment(Vector3 offset,Vector3 basePoint,Vector3 edge,Vector3 forward,
            out Vector3 shift,out Quaternion turn)
        {
            // A perpendicular projection picks a point *before* the wrist
            // turns. On an oblique block that point is too near the hilt,
            // forcing the hand to make up the missing reach. Find the place
            // on the edge at the impact radius first, then limit the turn.
            float length=edge.sqrMagnitude;
            float inv=length>.000001f ? 1/length : 0;
            float along=Vector3.Dot(offset-basePoint,edge)*inv;
            var near=basePoint+edge*Mathf.Clamp01(along);
            if((offset-near).sqrMagnitude>.85f*.85f)
            {
                shift=default;
                turn=Quaternion.identity;
                return false;
            }
            var from=basePoint;
            if(inv>0)
            {
                float centre=-Vector3.Dot(basePoint,edge)*inv;
                var foot=basePoint+centre*edge;
                float span=Mathf.Sqrt(Mathf.Max(0,(offset.sqrMagnitude-foot.sqrMagnitude)*inv));
                float u=centre+(along<centre ? -span : span);
                from+=Mathf.Clamp01(u)*edge;
            }
            turn=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(from,offset),46);
            // Reproject after a limited turn. At close measure pull the
            // hand back rather than lengthening the forearm.
            var turnedBase=turn*basePoint;
            var turnedEdge=turn*edge;
            var delta=offset-turnedBase;
            var correction=delta-turnedEdge*Mathf.Clamp01(Vector3.Dot(delta,turnedEdge)*inv);
            float retreat=Mathf.Clamp(-Vector3.Dot(forward,correction),0,.19f);
            // The stock heel is a point, unlike the entire length of
            // a blade. Let the blow travel through the last palm width.
            shift=Vector3.ClampMagnitude(correction,(inv==0 ? .348f : .25f)+retreat);
            return true;
        }
    }
}
