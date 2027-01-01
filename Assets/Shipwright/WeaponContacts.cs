using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        Pose mainGrip,forwardGrip;
        float reloadClock;

        // The companion describes two grips in a moving stock frame. Sample
        // these before applying root, pitch, deck or transition corrections.
        // The firing hand leaves the trigger during the reload, and the support
        // hand moves along the fore-end. Neither is a fixed IK socket then.
        void CacheMusketGrips()
        {
            var stock=root.TransformPoint(pose.Stock.Position);
            var inverse=Quaternion.Inverse(root.rotation*pose.Stock.Rotation);
            Pose Socket(Transform wrist)=>new Pose(inverse*(wrist.position-stock),inverse*wrist.rotation);
            mainGrip=Socket(map["RightHand"]);
            forwardGrip=Socket(map["LeftHand"]);
        }

        void SolveMusketGrips(Transform gun)
        {
            Pose ToWorld(Pose socket)=>new Pose(gun.position+gun.rotation*socket.position,gun.rotation*socket.rotation);
            var firing=ToWorld(mainGrip);
            var support=ToWorld(forwardGrip);
            bool trigger=Id<52;
            float rod=0;
            if(!Observer && trigger)
            {
                // The issued rifle has its own shaped trigger wrist. Keep the
                // finger curled around its guard while the arm moves to that cut.
                firing.position=gun.TransformPoint(HandShape.Musket.wrist);
            }
            if(!trigger)
            {
                rod=Ramp(.497f,ReloadBeat.Grip,reload)*(1-Ramp(ReloadBeat.Stowed,.925f,reload));
                if(rod>0)
                {
                    var view=Observer ? rifleDisplay : model.IssuedLoader;
                    if(view!=null) firing=view.CatchRammer(firing,reload,rod);
                }
            }
            // Let the wrist settle around the palm when first shifting the
            // gun and when returning to the lock after releasing the rammer.
            model.Wardrobe.FitCompanionArm(true,firing,trigger ? gun : null,Observer && Id==54 && rod<=0);
            model.Wardrobe.FitCompanionArm(false,support,null,Observer && Id==52 && reload<.03f);
        }
    }

    internal sealed partial class PirateModel
    {
        internal FirearmView IssuedLoader=>firearm;
    }

    internal sealed partial class JackalRig
    {
        Transform buttPoint;
        float shoulderAim,shoulderKick;
        internal float SightedRaise=>shoulderAim>0 ? .4f+Mathf.SmoothStep(0,1,shoulderAim) : 0;

        // Aiming and the support collar can change the pocket after Draw.
        // Move both arm destinations by the same displacement as the gun.
        void FinishShoulder()
        {
            if(!buttPoint || !gun.gameObject.activeInHierarchy)return;
            var delta=(ShoulderPocket-gun.forward*shoulderKick-buttPoint.position)*seated;
            gun.position+=delta;
            foreach(var arm in sleeves)if(arm.active)arm.target+=delta;
        }

        internal void SeatAuthoredStock(Transform stock)
        {
            if(gun!=stock || !buttPoint || shoulderAim<=0 || seated<=0)return;
            stock.position+=(ShoulderPocket-stock.forward*shoulderKick-buttPoint.position)*
                (seated*Mathf.SmoothStep(0,1,shoulderAim));
        }

        // Preserve the sampled elbow plane and the animated finger curls.
        // Solve the two links against the actual stock after its final pass.
        internal void FitCompanionArm(bool right,Pose grip,Transform trigger,bool settle)
        {
            var arm=sleeves[right?0:1];
            if(!arm.active)return;
            var upper=arm.upper;
            var fore=arm.fore;
            var hand=arm.hand;
            arm.hold.wrist=arm.target=grip.position;
            arm.hold.turn=grip.rotation;
            float reach=(grip.position-upper.position).magnitude;
            float spanLimit=arm.Span;
            if(reach>spanLimit-.021f)
            {
                var collar=upper.parent;
                var relaxed=collar.rotation;
                arm.Lead();
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(spanLimit-.021f,spanLimit,reach));
                collar.rotation=Quaternion.Slerp(relaxed,collar.rotation,blend);
            }
            if(trigger && arm.patrol)
            {
                var pad=Quaternion.Inverse(hand.rotation)*(arm.fingers.IndexPad-hand.position);
                var toward=trigger.TransformPoint(0,-.027f,.080f)-grip.position;
                var correction=Quaternion.FromToRotation(grip.rotation*pad,toward);
                grip.rotation=Quaternion.RotateTowards(Quaternion.identity,correction,17)*grip.rotation;
            }
            var shoulder=upper.position;
            var first=fore.position-shoulder;
            var last=hand.position-fore.position;
            var foreTurn=fore.rotation;
            var line=grip.position-shoulder;
            float a=first.magnitude,b=last.magnitude,d=line.magnitude;
            if(d<.001f || a<.001f || b<.001f)return;
            var axis=line/d;
            var pole=Vector3.ProjectOnPlane(first,axis);
            if(pole.sqrMagnitude<.00001f)pole=Vector3.ProjectOnPlane(-transform.up,axis);
            float along=Mathf.Clamp((d*d+a*a-b*b)/(2*d),-a,a);
            float span=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            pole.Normalize();
            var elbow=axis*along+pole*span;
            // On returning to the trigger the two independently sampled
            // elbow planes may cross. Orbit the tip of the elbow toward the
            // forearm line that keeps the palm straight. This preserves
            // both segment lengths and the actual contact on the stock.
            Vector3 palm=grip.rotation*arm.palmFrame*Vector3.up;
            float bend=Vector3.Angle(line-elbow,palm);
            if(bend>19 && span>.004f)
            {
                var wanted=Vector3.ProjectOnPlane(-palm,axis);
                var arc=Vector3.Dot(Vector3.Cross(pole,wanted.normalized),axis);
                var amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(19,48,bend));
                amount*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.07f,span));
                elbow=axis*along+Quaternion.AngleAxis(43*arc*amount,axis)*pole*span;
            }
            // Near the shoulder line an almost straight source arm can bend
            // to the opposite side between samples. Carry the previous plane
            // around the reach as for the carriage, keeping the grip fixed.
            if(!arm.patrol && Motion.Observer && span>.001f && (right ? Motion.Id==54 : Motion.Id is 51 or 52))
            {
                var adjusted=arm.RoundGun(transform,axis,(elbow-axis*along).normalized,span);
                elbow=axis*along+adjusted*span;
            }
            upper.rotation=Quaternion.FromToRotation(first,elbow)*upper.rotation;
            fore.rotation=Quaternion.FromToRotation(last,line-elbow)*foreTurn;
            hand.rotation=grip.rotation;
            arm.hold.turn=grip.rotation;
            arm.anchor=default;
            arm.joinedFrame=Time.frameCount;
            // During the draw the wrist can still be crossing the gun even
            // after the elbow has moved. Roll around the physical grip pad
            // rather than asking the wrist to absorb that entire transition.
            if(!arm.patrol && (Motion.Id<52 || settle)) BalanceArm(arm,true);
            ShareRoll(arm);
            if(trigger)arm.fingers.SeatTrigger(trigger.TransformPoint(0,-.027f,.080f),1);
        }
    }
}

namespace PirateGame
{
    internal sealed partial class FirearmView
    {
        // The take pinches the cap first, then wraps the fingers around the shaft.
        // Locate that pad on the finite rammer, including the moving issued model.
        internal Pose CatchRammer(Pose reach,float phase,float weight)
        {
            var shaft=rammer.forward;
            float pinch=1-Ease(phase,.529f,.542f)+Ease(phase,.902f,.910f);
            var pad=Vector3.Lerp(new Vector3(.019f,.086f,0),new Vector3(.053f,.102f,.021f),pinch);
            var point=reach.position+reach.rotation*pad;
            var distance=Mathf.Clamp(Vector3.Dot(point-rammer.position,shaft),-.93f,0);
            var catchPoint=rammer.position+distance*shaft;
            var centre=movingRod ? toolCentre : LoaderCentre(true,0,out _,out _);
            var turn=Quaternion.FromToRotation(handPivot.TransformDirection(Quaternion.Inverse(Upright(true))*Vector3.up),
                shaft)*handPivot.rotation;
            handPivot.SetPositionAndRotation(catchPoint-turn*centre,turn);
            reach.position=Vector3.Lerp(reach.position,handPivot.TransformPoint(centre)-reach.rotation*pad,weight);
            return reach;
        }
    }
}
