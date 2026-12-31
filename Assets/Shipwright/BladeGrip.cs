using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        internal void JoinBlade(Transform grip,bool right,Grasp form,float pressure,BladeContact contact,
            float freeRoll=0,float highCut=0)
        {
            JoinWeapon(right,new HandHold {action=new HandAction {form=form,pressure=pressure}});
            var arm=sleeves[right ? 0 : 1];
            arm.blade=grip;
            arm.freeRoll=freeRoll;
            arm.highCut=highCut;
            arm.hilt=new Pose(grip.position,grip.rotation);
            arm.bind=contact;
        }

        // Turn on the round haft of an axe. On a sword the knuckle bow
        // limits the turn inside the guard, even at full extension.
        static Quaternion TurnEdge(Sleeve arm,float roll,Vector3 forward)
        {
            var action=arm.hold.action;
            float inside=(arm.freeRoll+roll)*arm.side;
            if(action.form!=Grasp.Haft)
                inside=Mathf.Clamp(inside,-19,99)*Mathf.SmoothStep(0,1,
                    Mathf.InverseLerp(.29f,.91f,action.pressure));
            return Quaternion.AngleAxis(-inside*arm.side,forward);
        }

        // Solve on the dressed skeleton, after the shoulders turn through the cut.
        void FitBlade(Sleeve arm,Transform collar)
        {
            var pivot=arm.hilt.position;
            var forward=arm.hilt.rotation*Vector3.forward;
            var origin=arm.upper.position;
            arm.hold=CombatActor.FitHilt(arm.hold,arm.hold.action.form,arm.side>0,pivot,
                arm.hilt.rotation*Quaternion.Euler(90,0,0),arm.hold.action.pressure,origin,0);
            arm.hold.action.face=transform.TransformPoint(0,1.65f,.05f);
            float a=Vector3.Distance(origin,arm.fore.position);
            float b=Vector3.Distance(arm.fore.position,arm.hand.position);
            var palm=arm.hold.turn*arm.palmFrame*Vector3.up;
            var offset=arm.hold.wrist-pivot;
            var length=palm*b-offset;
            float span=a+length.magnitude;
            var reach=pivot-origin;
            float lead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.99f,reach.magnitude/span));
            if(lead>0)
            {
                var shrug=Quaternion.FromToRotation(origin-collar.position,pivot-collar.position);
                collar.rotation=Quaternion.RotateTowards(Quaternion.identity,shrug,32*lead)*collar.rotation;
                reachingHigh=true;
                origin=arm.upper.position;
                reach=pivot-origin;
            }
            var bias=transform.TransformDirection(.72f*arm.side,-1,-.39f);
            var axis=reach.normalized;
            float d=Mathf.Clamp(reach.magnitude,.08f,span*.99f);
            float along=Mathf.Clamp((d*d+a*a-length.sqrMagnitude)/(2*d),-a,a);
            var below=Vector3.ProjectOnPlane(bias,axis).normalized;
            if(arm.highCut>0)
                below=Quaternion.AngleAxis(102*arm.side*arm.highCut,axis)*below;
            var elbow=origin+along*axis+below*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var aim=Vector3.ProjectOnPlane(pivot-elbow,forward);
            var radial=Vector3.ProjectOnPlane(length,forward).normalized;
            // Ease toward the open side as the blade passes through
            // full extension, where the two possible rolls meet.
            float bearing=Vector3.Dot(aim,radial)+.136f;
            float open=.5f*(bearing+Mathf.Sqrt(bearing*bearing+.039f));
            float roll=Mathf.Atan2(Vector3.Dot(Vector3.Cross(radial,aim),forward),open)*Mathf.Rad2Deg;
            var q=Quaternion.AngleAxis(roll,forward);
            float bind=arm.bind.Weight;
            var toGrip=pivot-elbow;
            float extra=Vector3.Angle(q*length,toGrip)-21;
            if(extra>0)
                q=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(q*length,toGrip),
                    Mathf.Min(25,extra))*q;
            var wrist=pivot+q*offset;
            var armLine=wrist-origin;
            float shorten=Mathf.Max(0,armLine.magnitude-.987f*(a+b));
            var move=-armLine.normalized*shorten;
            var release=TurnEdge(arm,roll,forward);
            if(bind>0)
            {
                var mark=arm.bind.Point-pivot;
                var point=release*mark;
                var fitted=HoldContact(arm.bind.Point-origin,point-offset,palm,elbow-origin,a,b,q);
                move=Vector3.Lerp(move,mark-fitted*point,bind);
                q=Quaternion.Slerp(q,fitted,bind);
            }
            arm.blade.SetPositionAndRotation(pivot+move,q*release*arm.hilt.rotation);
            arm.hold.turn=q*arm.hold.turn;
            arm.target=arm.hold.wrist=pivot+q*offset+move;
            arm.hold.action.elbowOffset=bias*.16f;
        }

        // The point of a clash is a pivot. Treat the forearm and blade
        // together as the lower link, bending the wrist only if a straight
        // hand would put that point outside the reach of the upper arm.
        static Quaternion HoldContact(Vector3 reach,Vector3 steel,Vector3 palm,Vector3 hint,
            float upper,float fore,Quaternion pose)
        {
            float d=reach.magnitude;
            float r=steel.magnitude;
            if(d<.01f || r<.01f) return pose;
            float lower=(steel+fore*palm).magnitude;
            float span=Mathf.Clamp(lower,d-.95f*upper,d+.95f*upper);
            float cosine=(span*span-r*r-fore*fore)/(2*r*fore);
            var forearm=palm;
            if(lower!=span)
            {
                var tilt=Vector3.Cross(steel,palm);
                float angle=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
                forearm=Quaternion.AngleAxis(angle-Vector3.Angle(steel,palm),tilt)*palm;
            }
            var link=pose*(steel+fore*forearm);
            var axis=reach/d;
            var radial=Vector3.ProjectOnPlane(hint,axis).normalized;
            float along=Mathf.Clamp((d*d+upper*upper-link.sqrMagnitude)/(2*d),-upper,upper);
            var elbow=axis*along+radial*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            return Quaternion.FromToRotation(link,reach-elbow)*pose;
        }
    }
}
