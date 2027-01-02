using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // Apply once, after blending, foot placement and contacts. The approved
        // companion musket poses already include their own two-arm solve.
        internal void FinishArms(bool rightFixed,bool leftFixed)
        {
            BalanceArm(sleeves[0],rightFixed);
            BalanceArm(sleeves[1],leftFixed);
            if(blast.Active && !rightFixed && !leftFixed && !Gear.Reaching && !Gear.DrawingBlade)
                CannonStartle();
            if(priming.Weight>0) PresentMatch();
            if(rightFixed) SeatEdge(sleeves[0]);
            if(leftFixed) SeatEdge(sleeves[1]);
            ShareRoll(sleeves[0]);
            ShareRoll(sleeves[1]);
            var firing=sleeves[0];
            var grip=firing.hold.shape;
            bool pistol=grip==HandShape.Pistol;
            if(rightFixed && (pistol || !Motion && grip==HandShape.Musket) && !MovingPistol &&
                (!Motion || Motion.Id==45 && Motion.GrippedGun))
            {
                var pin=pistol ? new Vector3(0,.016f,.071f) : new Vector3(0,-.027f,.080f);
                var trigger=Motion ? Motion.GrippedGun.TransformPoint(pin) :
                    firing.target+firing.hold.turn*Quaternion.Inverse(grip.turn)*(pin-grip.wrist);
                firing.fingers.SeatTrigger(trigger,1-Mathf.Max(firing.hold.open,firing.hold.load));
            }
            FitArmContours(true);
        }

        // Roll the sleeve with the palm. Fade the remaining turn at inversion
        // so that a wrist crossing the signed-angle seam never snaps backwards.
        static void ShareRoll(Sleeve arm)
        {
            var hand=arm.hand;
            var fore=arm.fore;
            var lower=hand.position-fore.position;
            var q=hand.rotation;
            var match=Quaternion.FromToRotation(q*Vector3.up,lower)*q*arm.foreInHand;
            float angle=Vector3.SignedAngle(fore.forward,match*Vector3.forward,lower);
            if(Mathf.Abs(angle)<12)return;
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,43,Mathf.Abs(angle)));
            float left=angle*(1-t)+t*18*Mathf.Sin(angle*Mathf.Deg2Rad);
            // Rotate about the actual shaft, preserving the contact even on
            // bind poses where the hand and forearm axes differ slightly.
            fore.rotation=Quaternion.AngleAxis(angle-left,lower)*fore.rotation;
            hand.rotation=q;
        }

        // Preserve the two measured segment lengths and the moving palm target.
        // For a fixed grip the elbow still has one degree of freedom around the
        // shoulder-wrist axis. A free hand can instead rock about its palm pad.
        void BalanceArm(Sleeve arm,bool fixedGrip)
        {
            arm.anchor=default;
            var upper=arm.upper;
            var fore=arm.fore;
            var hand=arm.hand;
            var shoulder=upper.position;
            fore.GetPositionAndRotation(out var elbow,out var foreTurn);
            hand.GetPositionAndRotation(out var wrist,out var turn);
            var humerus=elbow-shoulder;
            var lower=wrist-elbow;
            float b=lower.magnitude;
            if(b<.01f) return;
            var axis=lower/b;
            var palm=turn*Vector3.up;
            float cosine=Vector3.Dot(axis,palm);
            // Leave the first 14 degrees untouched, except when folded tightly.
            // During the close scoop let shoulder retraction follow the distance
            // to the shot continuously, even as the wrist passes through neutral.
            if(cosine>.970296f && Vector3.Dot(axis,humerus)>-.72f*humerus.magnitude &&
                !(fixedGrip && arm.hold.shape==HandShape.Shot)) return;
            var upperTurn=upper.rotation;
            float a=humerus.magnitude;
            if(a<.01f) return;
            if(fixedGrip && cosine<.95106f)
            {
                var line=wrist-shoulder;
                float length=line.magnitude;
                var reach=line/Mathf.Max(.0001f,length);
                var side=Vector3.ProjectOnPlane(humerus,reach);
                var desired=Vector3.ProjectOnPlane(-palm,reach);
                float available=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.082f,side.magnitude));
                // Use the sine of the pole error. Avoid a signed-angle flip when
                // a cylindrical handle passes directly across the shoulder.
                float travel=Vector3.Dot(Vector3.Cross(side.normalized,desired),reach);
                float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95106f,.64279f,cosine));
                float swing=36f*amount*travel*available;
                var roll=Quaternion.AngleAxis(swing,reach);
                upperTurn=Quaternion.FromToRotation(humerus,roll*humerus)*upperTurn;
                foreTurn=Quaternion.FromToRotation(lower,roll*lower)*foreTurn;
                humerus=roll*humerus;
                lower=roll*lower;
                axis=lower/b;
                cosine=Vector3.Dot(axis,palm);
            }

            // A seated stock uses a rigid shoulder pocket and locked wrist.
            // The original procedural guns use that socket directly, including
            // the issued trigger reference. Only the elbow may orbit this grip.
            bool patrolTrigger=arm.patrol && arm.side>0 && arm.hold.shape==HandShape.Pistol &&
                Motion && Motion.Id==45;
            // Fade out the free wrist correction as a watchman sights
            // along the barrel. The elbow can still orbit the fitted grip.
            float support=arm.patrol && arm.side<0 && arm.hold.shape==HandShape.Support
                ? arm.sighting : 0;
            float carryWeight=!Motion && !arm.patrol && sleeves[0].hold.shape==HandShape.Musket &&
                (arm.hold.shape==HandShape.Musket || arm.hold.shape==HandShape.Support)
                ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.42f,sleeves[0].hold.cradle)):0;
            if(fixedGrip && carryWeight<=0 && (patrolTrigger || !Motion && (seated>0 || support>=1 ||
                arm.side>0 && arm.working==0 && (arm.hold.shape==HandShape.Pistol ||
                    arm.hold.shape==HandShape.Musket))))
            {
                upper.rotation=upperTurn;
                fore.rotation=foreTurn;
                hand.rotation=turn;
                return;
            }

            // Keep low-amplitude secondary motion. Roll the hand progressively
            // toward neutral as the bend grows. This soft limit has slope one
            // at the onset and tends to 22 degrees for large bends.
            float bend=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
            float excess=Mathf.Max(0,bend-14);
            float allowed=14+8*excess/Mathf.Sqrt(excess*excess+64);
            var close=Quaternion.RotateTowards(Quaternion.identity,
                Quaternion.FromToRotation(palm,axis),Mathf.Max(0,bend-allowed)*(carryWeight>0 ? carryWeight : 1-support));
            var local=fixedGrip ? HeldPoint(arm) : arm.pad;
            if(carryWeight>0)local=Vector3.Lerp(local,arm.pad,carryWeight);
            if(fixedGrip) arm.anchor=local;
            var offset=turn*local;
            var contact=wrist+offset;
            var span=contact-shoulder;
            float distance=span.magnitude;
            if(distance<.01f) return;
            var toPalm=lower+close*offset;
            // A plank against the chest can fold the lower arm against the
            // upper sleeve. Open space by rotating the clavicle, keeping the
            // load at the original contact throughout the reach.
            var direction=span/distance;
            float spanScale=(a+toPalm.magnitude)/.615f;
            float compact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.168f,.262f,distance/spanScale));
            if(compact>0 && upper.parent && (!fixedGrip || seated<=0))
            {
                var collar=upper.parent;
                var outboard=shoulder-collar.position;
                bool cut=fixedGrip && Motion && Motion.Id==18;
                var retract=Quaternion.FromToRotation(outboard,cut ? collar.position-contact : -direction);
                // On a cross-body cut the hilt can come closer to the shoulder
                // than a work grip. Roll the shoulder behind the crossing blade
                // while preserving the hilt path and both segment lengths.
                float sweep=cut ? 48f : 34f;
                var pull=Quaternion.RotateTowards(Quaternion.identity,retract,compact*sweep);
                collar.rotation=pull*collar.rotation;
                shoulder=upper.position;
                span=contact-shoulder;
                distance=span.magnitude;
                var nextAxis=span/Mathf.Max(.0001f,distance);
                var across=Quaternion.FromToRotation(direction,nextAxis);
                humerus=across*humerus;
                upperTurn=across*upperTurn;
                direction=nextAxis;
            }
            float along=(distance*distance+a*a-toPalm.sqrMagnitude)/(2*distance);
            // Find the nearest point on the new bend circle. Transport the
            // lower arm, wrist and fingers together to the original contact.
            var radial=Vector3.ProjectOnPlane(humerus,direction);
            float radius=radial.magnitude;
            float height=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var next=direction*Mathf.Clamp(along,-a,a)+radial*(height/Mathf.Max(.00001f,radius));
            var align=Quaternion.FromToRotation(toPalm,span-next);
            upper.rotation=Quaternion.FromToRotation(humerus,next)*upperTurn;
            fore.rotation=align*foreTurn;
            hand.rotation=align*close*turn;
        }

        // The centre of a round handle is invariant when the palm turns.
        // The support wrist of a stock is relative to the lock instead, so
        // use its own palm pad, never the far-away weapon origin.
        static Vector3 HeldPoint(Sleeve arm)
        {
            var h=arm.hold;
            if(h.shape==HandShape.Pistol && arm.side>0)
            {
                // Rotate about the pad of the trigger finger. This is farther
                // out than the palm and remains seated through the squeeze.
                var finger=arm.fingers.IndexPad;
                var pivot=Quaternion.Inverse(arm.hand.rotation)*(finger-arm.hand.position);
                return Vector3.Lerp(pivot,arm.pad,Mathf.Max(h.open,h.load));
            }
            var shape=h.action.form switch
            {
                Grasp.Edge=>PlayerHand.Edge,Grasp.Point=>PlayerHand.Point,
                Grasp.Wide=>PlayerHand.Wide,Grasp.Haft=>PlayerHand.Haft,
                _=>h.shape
            };
            if(shape==null || shape!=HandShape.Shot && shape.wrist.sqrMagnitude>.013f) return arm.pad;
            var v=shape.wrist;
            var q=shape.turn;
            if(arm.side<0)
            {
                v.x=-v.x;
                q.y=-q.y;
                q.z=-q.z;
            }
            var grip=Quaternion.Inverse(q)*-v;
            return Vector3.Lerp(grip,arm.pad,h.open);
        }
    }

    internal sealed partial class PlayerHand
    {
        internal Vector3 IndexPad => bones[2].position+bones[2].up*.016f;

        internal void SeatTrigger(Vector3 pin,float contact)
        {
            float miss=Vector3.Distance(IndexPad,pin);
            if(miss<.003f || miss>=.042f || contact<=0) return;
            // Fade away while the pistol is still crossing the body. Move the
            // two knuckles in sequence, keeping their lengths and the held pose.
            float pressure=contact*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.023f,.042f,miss)));
            for(int joint=1;joint>=0;joint--)
            {
                var bone=bones[joint];
                var reach=Quaternion.FromToRotation(IndexPad-bone.position,pin-bone.position);
                bone.rotation=Quaternion.RotateTowards(Quaternion.identity,reach,
                    pressure*(joint==1 ? 12f : 9f))*bone.rotation;
            }
            held=false;
        }
    }
}
