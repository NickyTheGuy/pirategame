using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        struct SwordStep
        {
            internal int frame;
            internal Transform weapon;
            internal Vector3 arm,lower;
            internal Quaternion turn;
            internal float twist;
        }
        SwordStep swordL,swordR;

        // Preserve the blade axis through the closed hand. Correcting the
        // wrist about a single palm point otherwise tips the handle through
        // the fingers, even when the measured grip centre is exact.
        void SeatEdge(Sleeve arm)
        {
            var action=arm.hold.action;
            if(action.form!=Grasp.Edge || arm.hold.open>.001f || !arm.active) return;
            var edge=arm.blade ? arm.blade : action.hilt;
            if(!edge) return;
            bool drawing=Motion && Motion.DrawingSteel;
            float leather=Motion ? Motion.Sheathed : 0;
            ref var prior=ref (arm.side>0 ? ref swordR : ref swordL);
            var root=transform.parent;
            var space=root.parent ? root.parent.rotation : root.rotation;
            bool follow=prior.frame==Time.frameCount-1 && prior.weapon==edge;
            var contact=arm.blade ? arm.bind : Motion ? Motion.EdgeContact : default;
            var shape=PlayerHand.Edge;
            var offset=shape.wrist;
            var basis=shape.turn;
            if(arm.side<0) { offset.x=-offset.x; basis.y=-basis.y; basis.z=-basis.z; }
            var upper=arm.upper;
            var fore=arm.fore;
            var hand=arm.hand;
            var start=upper.position;
            var elbow=fore.position;
            var lower=hand.position-elbow;
            float a=Vector3.Distance(elbow,start),b=lower.magnitude;
            var rest=Quaternion.Euler(90,0,0);
            var upright=edge.rotation*rest;
            var actual=hand.rotation*Quaternion.Inverse(basis);
            var normal=Quaternion.FromToRotation(actual*Vector3.up,edge.forward)*actual*Vector3.forward;
            float twist=Vector3.SignedAngle(upright*Vector3.forward,normal,edge.forward);
            twist=arm.side*Mathf.Clamp(arm.side*twist,-79,75);
            float dt=Time.deltaTime;
            if(follow) twist=Mathf.MoveTowards(prior.twist,twist,dt*(drawing ? 1480 : 613-220*action.pressure));
            var socket=Quaternion.AngleAxis(twist,Vector3.forward)*rest;
            var hold=edge.rotation*socket;
            var turn=hold*basis;
            var palm=turn*Vector3.up;
            var wrist=edge.position+hold*offset;
            var aim=follow ? Vector3.Lerp(elbow,start+space*prior.arm,drawing ? .32f : .62f) : elbow;
            var axis=Vector3.RotateTowards(palm,(wrist-aim).normalized,21*Mathf.Deg2Rad,0);
            // At a clash rotate the whole chain about the point of contact.
            // Between blows keep the middle of the edge on its existing path.
            var pin=Vector3.Lerp(edge.position+edge.forward*.28f,contact.Point,contact.Weight);
            // Leave the handle and curved sheath together until the point
            // clears the throat. Keep their common pivot at the belt.
            if(leather>0 && Gear.Sheath)
                pin=Vector3.Lerp(pin,Vector3.MoveTowards(edge.position,Gear.Sheath.position,.18f),leather);
            var reach=pin-start;
            float d=reach.magnitude;
            if(d<.01f) return;
            var dir=reach/d;
            var link=pin-wrist+axis*b;
            float length=link.magnitude;
            float span=Mathf.Clamp(length,Mathf.Abs(d-a)+.001f,d+a-.001f);
            if(span!=length && contact.Weight>0)
            {
                // At extreme close range a bind can land beyond the reach
                // of the bent arm. Slide the crossing along the same edge.
                float at=Vector3.Dot(pin-edge.position,edge.forward);
                link=Vector3.Lerp(link,SlideEdge(link,edge.forward,span,at),contact.Weight);
            }
            float x=Mathf.Clamp((a*a+d*d-link.sqrMagnitude)/(2*d),-a,a);
            var want=Vector3.Lerp(wrist-axis*b,aim,drawing ? .08f : .32f)-start;
            var pole=Vector3.ProjectOnPlane(want,dir);
            if(pole.sqrMagnitude<1e-6f) pole=Vector3.ProjectOnPlane(aim-start,dir);
            if(pole.sqrMagnitude<1e-6f) pole=Vector3.Cross(dir,Mathf.Abs(dir.y)<.96f ? Vector3.up : Vector3.right);
            pole.Normalize();
            var next=dir*x+pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            var fit=Quaternion.FromToRotation(link,reach-next);
            axis=fit*axis;
            turn=fit*turn;
            if(follow)
            {
                float release=(1-contact.Weight)*(drawing ? .12f : 1);
                var step=Vector3.RotateTowards(space*prior.arm,next,dt*13,0);
                next=Vector3.Slerp(next,step,1-contact.Weight);
                var sweep=Vector3.RotateTowards(space*prior.lower,axis,dt*15,0);
                axis=Vector3.Slerp(axis,sweep,(1-contact.Weight)*(drawing ? .45f : 1));
                var carry=Quaternion.RotateTowards(space*prior.turn,turn,dt*1170);
                turn=Quaternion.Slerp(turn,carry,release);
                var across=Vector3.RotateTowards(axis,turn*Vector3.up,21*Mathf.Deg2Rad,0);
                turn=Quaternion.FromToRotation(turn*Vector3.up,across)*turn;
            }
            // Keep clearance between the forearm and the rolled sleeve.
            if(!drawing && Vector3.Dot(axis,next)<-.7071068f*a)
            {
                next=a*Vector3.RotateTowards(axis,next.normalized,135*Mathf.Deg2Rad,0);
                if(contact.Weight>0)
                {
                    // In a close parry the hilt can be forced back against
                    // the shoulder. Open the elbow, then turn the whole
                    // chain so the crossing stays on the steel.
                    var edgeFit=turn*Quaternion.Inverse(hold*basis);
                    var line=next+b*axis+edgeFit*(pin-wrist);
                    var blade=edgeFit*edge.forward;
                    var mark=Vector3.Dot(pin-edge.position,edge.forward);
                    var fix=Quaternion.FromToRotation(SlideEdge(line,blade,d,mark),reach);
                    fix=Quaternion.Slerp(Quaternion.identity,fix,contact.Weight);
                    next=fix*next;
                    axis=fix*axis;
                    turn=fix*turn;
                }
            }
            upper.rotation=Quaternion.FromToRotation(elbow-start,next)*upper.rotation;
            fore.rotation=Quaternion.FromToRotation(hand.position-fore.position,axis)*fore.rotation;
            hand.rotation=turn;
            fit=turn*Quaternion.Inverse(hold*basis);
            var inverse=Quaternion.Inverse(space);
            prior=new SwordStep {frame=Time.frameCount,weapon=edge,arm=inverse*next,
                lower=inverse*axis,turn=inverse*turn,twist=twist};
            var centre=hand.position-fit*hold*offset;
            if(leather>0 && Gear.Sheath)
            {
                var sheath=Gear.Sheath;
                var belt=centre+fit*(sheath.position-edge.position);
                var rotate=Quaternion.Slerp(Quaternion.identity,fit,leather);
                sheath.SetPositionAndRotation(Vector3.Lerp(sheath.position,belt,leather),rotate*sheath.rotation);
            }
            edge.SetPositionAndRotation(centre,fit*edge.rotation);
            // The blade and the closed hand just pivoted together. Keep the
            // contact in hilt space through drawing, parries and recovery.
            var grip=edge.rotation*socket;
            arm.target=arm.hold.wrist=edge.position+grip*offset;
            arm.hold.turn=grip*basis;
        }

        static Vector3 SlideEdge(Vector3 line,Vector3 blade,float length,float mark)
        {
            float along=Vector3.Dot(line,blade);
            float slide=Mathf.Sqrt(Mathf.Max(0,length*length-line.sqrMagnitude+along*along))-along;
            return line+blade*(Mathf.Clamp(mark+slide,.076f,.703f)-mark);
        }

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
