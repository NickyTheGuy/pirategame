using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Test a candidate in the prize's deck frame, away from the client
        // camera and the visual IK. A free lane belongs to that stroke only.
        // Any number of fighters can commit at once on separate lines.
        static bool MeetsSailor(Vector3 a,Vector3 b,Vector3 feet,float lowered=0)
        {
            const float reach=CharacterBody.Radius+.038f;
            float top=CharacterBody.Height-lowered;
            if(feet.y>Mathf.Max(a.y,b.y)+.04f || feet.y+top<Mathf.Min(a.y,b.y)-.04f ||
                feet.x<Mathf.Min(a.x,b.x)-reach || feet.x>Mathf.Max(a.x,b.x)+reach ||
                feet.z<Mathf.Min(a.z,b.z)-reach || feet.z>Mathf.Max(a.z,b.z)+reach) return false;
            // Closest points between the steel and a vertical capsule. If
            // the projection is above the cap, project back from the cap.
            var low=feet+Vector3.up*CharacterBody.Radius;
            var high=feet+Vector3.up*(top-CharacterBody.Radius);
            var delta=b-a;
            var u=Mathf.Clamp01(((feet.x-a.x)*delta.x+(feet.z-a.z)*delta.z)/
                Mathf.Max(.000001f,delta.x*delta.x+delta.z*delta.z));
            var near=a+delta*u;
            var body=new Vector3(feet.x,Mathf.Clamp(near.y,low.y,high.y),feet.z);
            u=Mathf.Clamp01(Vector3.Dot(body-a,delta)/Mathf.Max(.000001f,delta.sqrMagnitude));
            return (body-(a+delta*u)).sqrMagnitude<reach*reach;
        }

        bool SweepsAlly(int slot,bool guard,Vector3 a,Vector3 b)
        {
            if(guard)
            {
                var line=Range.Watch[fight.Ship];
                for(int j=0;j<line.Length;j++)
                {
                    ref var other=ref line[j];
                    if(j!=slot && other.Combatant && MeetsSailor(a,b,other.Feet,other.Crouch(AuthorityFrame.Time)))
                        return true;
                }
            }
            else
            {
                for(int j=0;j<Watch.Poses.Length;j++)
                {
                    ref var other=ref Watch.Poses[j];
                    if(j!=slot && other.Recruit!=0 && !other.Health.Dead &&
                        MeetsSailor(a,b,crossing.There(Watch.BodyAt(j)))) return true;
                }
                foreach(var member in crew.Values)
                    if(!member.Health.Dead && MeetsSailor(a,b,crossing.There(member.Pose.Feet),member.Pose.Lowered))
                        return true;
            }
            return false;
        }

        bool TimberInWay(Vector3 a,Vector3 b)
        {
            var v=b-a;
            float distance=v.magnitude;
            return distance>.01f && !Range.ClearDeckShot(fight.Ship,a,v/distance,distance);
        }

        // A moving ally can enter after commitment. Let the attack cost
        // its normal recovery and miss, without redirecting its damage.
        bool OpenContact(int slot,bool guard,Vector3 feet,Vector3 foe,TaskAtSea action)
        {
            float height=action==TaskAtSea.Chop ? 1.46f : action==TaskAtSea.LowThrust ? .99f : 1.25f;
            var line=Vector3.ProjectOnPlane(foe-feet,Vector3.up).normalized;
            var a=feet+Vector3.up*1.23f+line*.11f;
            var b=foe+Vector3.up*height-line*.21f;
            return !SweepsAlly(slot,guard,a,b) && !TimberInWay(a,b);
        }

        // Use the measured service steel and the action clock, including
        // the portion of the recovery where the edge still crosses a flank.
        bool StrokeClear(int slot,bool guard,Vector3 here,Vector3 target,TaskAtSea task,int take)
        {
            var forward=Vector3.ProjectOnPlane(target-here,Vector3.up);
            if(forward.sqrMagnitude<.01f) return false;
            float hit=ContactTime(task);
            var turn=Quaternion.LookRotation(forward);
            bool blade=Cutting(task);
            bool heel=task==TaskAtSea.ButtStrike;
            float gap=forward.magnitude;
            // Test the hand, the strong of the blade and the swept tip. Use
            // a separate path for the long arm as its point must pass the
            // target's side when the heel strikes.
            var end=GunEffects.Tip(blade ? Item.OfficerCutlass : Item.Musket);
            var prior=Vector3.zero;
            for(int n=0;n<=11;n++)
            {
                float t=n<7 ? hit*(n+1)/7 : hit+.048f*(n-6);
                float Ease(float from,float to)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));
                Vector3 grip;
                Quaternion angle;
                if(blade)
                {
                    var p=CombatMotion.BoardingCut(t,hit,.29f,task==TaskAtSea.Backcut,task==TaskAtSea.Chop,false,take).Steel;
                    float amount=Ease(0,.14f)*(1-Ease(hit+.12f,hit+.29f));
                    grip=Vector3.Lerp(new Vector3(.29f,1.16f,.374f),p.Grip,amount);
                    angle=Quaternion.Slerp(Quaternion.Euler(-43,-12,-21),p.Turn,amount);
                }
                else
                {
                    float press=Ease(hit-.21f,hit)-Ease(hit+.04f,hit+.29f);
                    float load=Ease(0,hit-.21f)-Ease(hit-.21f,hit);
                    float shortStock=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.03f,1.64f,gap));
                    float yaw=Mathf.Lerp(6*load-5.6f,-85,Mathf.Lerp(
                        1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.13f,1.87f,gap)),shortStock,press));
                    bool low=task==TaskAtSea.LowThrust;
                    float pitch=Mathf.Lerp(-7,-4,press)-(low ? 5*(press+load) : 0);
                    float room=gap-Mathf.Lerp(.29f,.065f,press);
                    float extent=end.z*Mathf.Cos(pitch*Mathf.Deg2Rad)*Mathf.Cos(yaw*Mathf.Deg2Rad);
                    float z=Mathf.Clamp((room-extent)/PirateModel.BodyScale,-.155f,.08f+.33f*press-.15f*load);
                    if(heel)
                    {
                        float rotate=Ease(0,hit-.12f)-Ease(hit+.08f,hit+.31f);
                        pitch=Mathf.Lerp(pitch,5+9*press,rotate);
                        yaw=Mathf.Lerp(yaw,-87-27*press,rotate);
                        z=Mathf.Lerp(.234f,.275f+.285f*press,rotate);
                    }
                    grip=new Vector3(.16f-(heel ? .205f*press : 0),1.15f+
                        (heel ? .13f*press : low ? -.16f*(press+load) : 0),z);
                    angle=Quaternion.Euler(pitch,yaw,0);
                }
                var hand=here+turn*(grip*PirateModel.BodyScale);
                var weapon=turn*angle;
                var start=blade ? hand : hand-weapon*Vector3.forward*.36f;
                var tip=hand+weapon*end;
                if(SweepsAlly(slot,guard,start,tip) || TimberInWay(start,tip) ||
                    n>0 && (SweepsAlly(slot,guard,prior,tip) || TimberInWay(prior,tip))) return false;
                prior=tip;
            }
            return true;
        }

        bool ChooseStroke(int slot,bool guard,Vector3 here,Vector3 target,int take,ref TaskAtSea task)
        {
            if(StrokeClear(slot,guard,here,target,task,take)) return true;
            if(Stabbing(task))
            {
                if(task==TaskAtSea.ButtStrike) return false;
                task=task==TaskAtSea.LowThrust ? TaskAtSea.Thrust : TaskAtSea.LowThrust;
                return StrokeClear(slot,guard,here,target,task,take);
            }
            var first=task;
            if(first!=TaskAtSea.Chop)
            {
                task=TaskAtSea.Chop;
                if(StrokeClear(slot,guard,here,target,task,take)) return true;
            }
            if(first!=TaskAtSea.Slash)
            {
                task=TaskAtSea.Slash;
                if(StrokeClear(slot,guard,here,target,task,take)) return true;
            }
            task=TaskAtSea.Backcut;
            return first!=task && StrokeClear(slot,guard,here,target,task,take);
        }
    }
}
