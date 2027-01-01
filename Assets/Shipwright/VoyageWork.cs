using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        int hookFrame=-1;
        Vector3 hookInset;
        internal Vector3 HookInset => hookFrame==Time.frameCount ? hookInset : Vector3.zero;
        internal Vector3 CastingSleeve => Vector3.Lerp(sleeves[0].fore.position,sleeves[0].hand.position,.56f);

        internal void SeatGrapple()
        {
            // This is a free prop once the hook leaves the rack. After the
            // shoulders and both boots settle, shorten the last few cm of
            // an overlong throw on a smaller frame. The iron follows too.
            var arm=sleeves[0];
            if(!arm.active || !Motion.ThrowingHook) return;
            var reach=arm.target-arm.upper.position;
            hookInset=Vector3.ClampMagnitude(reach,Mathf.Max(.01f,arm.Span-.004f))-reach;
            hookFrame=Time.frameCount;
            arm.target+=hookInset;
            arm.hold.wrist=arm.target;
            // The feed hand opens clear of the chain before release. Let the
            // elbow retain a little bend through the counter-swing as well.
            var feed=sleeves[1];
            if(!feed.active) return;
            var lead=feed.target-feed.upper.position;
            feed.target=feed.upper.position+Vector3.ClampMagnitude(lead,Mathf.Max(.01f,feed.Span-.004f));
            feed.hold.wrist=feed.target;
        }

        // On the forward stroke a fixed wrap can place the 02U wrist past
        // full extension. Roll the hand about the same section of the iron
        // until the wrist falls inside the arm's reach.
        internal float ShankTurn(in HandHold grip,Quaternion upright)
        {
            var arm=sleeves[0];
            var axis=upright*Vector3.up;
            var radius=Vector3.ProjectOnPlane(upright*HandShape.Load.wrist,axis);
            var shoulder=arm.upper.position-grip.wrist;
            var toward=Vector3.ProjectOnPlane(shoulder,axis)+radius;
            float span=arm.Span-.004f;
            float along=Vector3.Dot(shoulder,axis);
            float both=2*radius.magnitude*toward.magnitude;
            if(both<.0001f || shoulder.sqrMagnitude<=span*span) return 0;
            float cosine=(toward.sqrMagnitude+radius.sqrMagnitude+along*along-span*span)/both;
            float limit=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
            float angle=Vector3.SignedAngle(radius,toward,axis);
            return Mathf.Clamp(angle-Mathf.Clamp(angle,-limit,limit),-94,94);
        }

        internal void OpenPalm(bool right,Vector3 point,Vector3 toward,Vector3 digits,float weight=1,float spread=.76f)
        {
            if(weight<=0 || !Motion) return;
            var arm=sleeves[right ? 0 : 1];
            var rotation=Quaternion.LookRotation(toward,digits)*Quaternion.Inverse(arm.palmFrame);
            Motion.Grip(right,new HandHold {
                turn=rotation,wrist=point-rotation*arm.pad,
                action=new HandAction {form=Grasp.Free,brace=1,spread=spread,face=torso[4].position}
            },weight);
        }
    }

    internal sealed partial class VoyageMotion
    {
        // Only this sample owns these targets. Stopping a job or losing a
        // prop cannot leave either wrist attached to last frame's fitting.
        struct Touch
        {
            internal HandHold hold;
            internal float weight;
            internal int stamp;
        }
        Touch portHand,starboardHand;
        int workStamp,workClip;
        float workTime;
        float hookTurn;
        internal bool ThrowingHook => Id==40 && age>.78f;
        GunLoading cannon;
        Quaternion attendTurn,attendFacing;
        Vector3 attendStep,attendLanding;

        internal bool Treat(float t,Vector3 face,Quaternion yaw,float lean)
        {
            if(!clips[68] || !clips[69]) return false;
            if(t<=0) return true;
            if(t<3.50f) Work(68,t/3.50f);
            else Work(69,Mathf.InverseLerp(3.50f,Treatment.Duration,t));
            var offset=Vector3.ProjectOnPlane(face-root.position,root.up);
            var turn=Quaternion.Slerp(root.rotation,yaw,lean);
            attendTurn=turn*Quaternion.Inverse(root.rotation);
            // A player can start farther out than the ship's physician.
            // Set the leading knee near the shoulder while the back toe trails.
            float space=Mathf.Clamp(offset.magnitude-.82f,-.18f,.56f);
            attendStep=turn*Vector3.forward*(space*lean);
            // The lead boot steps onto its final plank before the torso
            // finishes leaning across the patient.
            attendFacing=yaw*Quaternion.Inverse(turn);
            attendLanding=yaw*Vector3.forward*space;
            return true;
        }

        void Attend()
        {
            hips.SetPositionAndRotation(root.position+attendStep+attendTurn*(hips.position-root.position),
                attendTurn*hips.rotation);
        }

        internal void SetGun(in GunLoading load) => cannon=load;

        Pose lastRum;
        int pouring=-1;
        float retrieveRum;
        int offering=-1;
        float cork;
        Pose carried;
        internal bool TakingBottle=>offering==serial && cork<1;
        Vector3 Pouch=>root.position+root.rotation*new Vector3(-.294f,.898f-.33f*duck,.142f);
        Quaternion CorkUp=>root.rotation*Quaternion.Euler(6,-18,-11);

        internal bool TakeBottle(float t,ref Vector3 point,ref Quaternion turn)
        {
            if(offering<serial-1) cork=0;
            if(offering!=serial) cork=Mathf.Min(1,cork+dt/.425f);
            offering=serial;
            RecoverBottle(t,ref point,ref turn);
            // The support hand lets go of the rifle, drops to the pouch
            // and takes the neck of the bottle before lifting it clear.
            float lift=Ramp(.59f,1,cork);
            point=Vector3.Lerp(Pouch,point,lift)+root.right*(-.043f*4*lift*(1-lift));
            turn=Quaternion.Slerp(CorkUp,turn,lift);
            carried=new Pose(root.InverseTransformPoint(point),Quaternion.Inverse(root.rotation)*turn);
            float reach=Ramp(.207f,.59f,cork);
            Grip(false,HandHold.Wrapped(point,turn,false,HandShape.Rum),reach);
            return reach>=.92f;
        }

        internal bool PocketBottle(RumBottle bottle)
        {
            if(cork<=0 || offering<serial-1 || health.Disabled || workStamp==serial ||
                drawnOn==requested && Stack.IsWeapon(held))
            {
                cork=0;
                return false;
            }
            if(offering==serial) return true;
            offering=serial;
            cork=Mathf.MoveTowards(cork,0,dt/.37f);
            float u=Ramp(.224f,1,cork);
            var point=Vector3.Lerp(Pouch,root.TransformPoint(carried.position),u);
            point-=root.right*(.046f*4*u*(1-u));
            var turn=Quaternion.Slerp(CorkUp,root.rotation*carried.rotation,u);
            Grip(false,HandHold.Wrapped(point,turn,false,HandShape.Rum),Ramp(0,.224f,cork));
            if(cork<=0) return false;
            bottle.Show(point,turn,default,root.rotation,0);
            return true;
        }

        internal void RecoverBottle(float t,ref Vector3 point,ref Quaternion turn)
        {
            if(t>0)
            {
                lastRum=new Pose(root.InverseTransformPoint(point),Quaternion.Inverse(root.rotation)*turn);
                pouring=serial;
                retrieveRum=0;
            }
            else if(pouring==serial-1 && retrieveRum<1)
            {
                pouring=serial;
                retrieveRum=Mathf.Min(1,retrieveRum+dt/.384f);
                float u=Ramp(0,1,retrieveRum);
                var clear=root.rotation*new Vector3(-.094f,.088f,.042f)*(4*u*(1-u));
                point=Vector3.Lerp(root.TransformPoint(lastRum.position),point,u)+clear;
                turn=Quaternion.Slerp(root.rotation*lastRum.rotation,turn,u);
            }
        }
        internal void Work(int clip,float u)
        {
            workStamp=serial;
            workClip=clip;
            workTime=Mathf.Clamp01(u);
        }

        internal void Grip(bool right,HandHold hold,float weight)
        {
            var touch=new Touch { hold=hold,weight=Mathf.Clamp01(weight),stamp=serial };
            if(right) starboardHand=touch;
            else portHand=touch;
        }

        internal void Wrap(bool right,Vector3 centre,Vector3 along,Vector3 facing,float weight=1,float open=0,
            HandShape shape=null)
        {
            if(along.sqrMagnitude<1e-5f) return;
            along.Normalize();
            var forward=Vector3.ProjectOnPlane(facing,along);
            if(forward.sqrMagnitude<.0001f) forward=Vector3.ProjectOnPlane(root.up,along);
            if(forward.sqrMagnitude<.0001f) forward=Vector3.ProjectOnPlane(root.right,along);
            var grip=HandHold.Wrapped(centre,Quaternion.LookRotation(forward,along),right,shape);
            grip.open=Mathf.Clamp01(open);
            Grip(right,grip,weight);
        }

        internal bool Take(bool right,Transform wrist,out HandHold hold,HandHold? previous=null)
        {
            var touch=right ? starboardHand : portHand;
            hold=touch.hold;
            if(touch.stamp!=serial || touch.weight<=0) return false;
            float amount=touch.weight;
            if(Id==58) model.Wardrobe.SteerGrip(right,ref hold);
            if(right && Id==40)
            {
                var upright=hold.turn*Quaternion.Inverse(HandShape.Load.turn);
                var wanted=model.Wardrobe.ShankTurn(hold,upright)*Ramp(.79f,.98f,age);
                hookTurn=age<.79f ? 0 : Mathf.MoveTowards(hookTurn,wanted,660*Time.deltaTime);
                var roll=Quaternion.AngleAxis(hookTurn,upright*Vector3.up);
                var offset=upright*HandShape.Load.wrist;
                hold.wrist+=roll*offset-offset;
                hold.turn=roll*hold.turn;
            }
            if(amount<1)
            {
                // During a hand-off follow the actual grip that is being
                // released until its pressure has completely faded out.
                hold.wrist=Vector3.Lerp(previous?.wrist ?? wrist.position,hold.wrist,amount);
                // Reach over the rack with an open elbow. The original straight
                // interpolation squeezes the feed hand against the near shoulder.
                // Start and end at the same free pose and moving chain grip.
                if(!right && Id==40)
                    hold.wrist+=root.forward*(.14f*4*amount*(1-amount));
                hold.turn=Quaternion.Slerp(previous?.turn ?? wrist.rotation,hold.turn,amount);
                hold.open=Mathf.Lerp(1,hold.open,amount);
                if(Id is 60 or 61 or 62 or 63 && workStamp==serial)
                    tools?.CarryTool(right,touch.hold,hold);
            }
            return true;
        }

        int Station(out float u)
        {
            u=0;
            if(workStamp==serial && workClip>0)
            {
                u=workTime;
                if(workClip==59) return WithStep(59);
                if(workClip==65)
                {
                    if(ladder || moving && (plank || duck>.4f))
                    {
                        layer=Locomotion(out layerU);
                        u=layerU;
                        return 65;
                    }
                    // Keep the last lead through the stop. CorrectFeet settles
                    // the raised boot without jumping to the other half-cycle.
                    if(!moving) { u=phase; return 65; }
                    return Cycle(65,1.17f,.575f,out u);
                }
                // The pickup and the set-down own the pelvis. A little
                // residual travel from a turn must not replace the squat.
                return workClip;
            }
            switch(action)
            {
                case TaskAtSea.Cast:
                    u=age<Boarding.Pickup ? .24f*Mathf.InverseLerp(0,Boarding.Pickup,age) :
                        age<Boarding.Windup ? Mathf.Lerp(.24f,.62f,Mathf.InverseLerp(Boarding.Pickup,Boarding.Windup,age)) :
                        Mathf.Lerp(.62f,1,Mathf.InverseLerp(Boarding.Windup,Boarding.CastSeconds,age));
                    return 40;
                case TaskAtSea.Haul:
                    u=Mathf.Repeat(Mathf.Max(0,age-.28f)*(5.6f/(4*Mathf.PI)),1);
                    return 41;
                case TaskAtSea.Plank:
                    if(age<=Boarding.LiftAt) u=.22f*age/Boarding.LiftAt;
                    else if(age<=1.34f) u=Mathf.Lerp(.22f,.43f,Mathf.InverseLerp(Boarding.LiftAt,1.34f,age));
                    else if(age<=2.24f) u=Mathf.Lerp(.43f,.69f,Mathf.InverseLerp(1.34f,2.24f,age));
                    else if(age<=Boarding.ReleaseAt) u=Mathf.Lerp(.69f,.86f,Mathf.InverseLerp(2.24f,Boarding.ReleaseAt,age));
                    else u=Mathf.Lerp(.86f,1,Mathf.InverseLerp(Boarding.ReleaseAt,Boarding.PlankSeconds,age));
                    if(age>1.32f && age<2.18f && moving)
                        layer=Cycle(direction.x>0 ? 7 : SideL,1.14f,.30f,out layerU);
                    return root.localPosition.x*(root.localRotation*Vector3.forward).z<0 && clips[PlankL] ? PlankL : 42;
                case TaskAtSea.Gun:
                    if(cannon.Side==0) return Locomotion(out u);
                    float t=cannon.Time;
                    if(t<2.76f)
                    {
                        u=t/2.76f;
                        return cannon.Side<0 && clips[LoadL] ? LoadL : 55;
                    }
                    if(t<GunLoading.SetDown)
                    {
                        u=Mathf.InverseLerp(2.76f,GunLoading.SetDown,t);
                        return cannon.Side<0 && clips[RamL] ? RamL : 56;
                    }
                    u=Mathf.InverseLerp(GunLoading.SetDown,GunCycle.Reload,t);
                    return cannon.Side<0 && clips[HeaveL] ? HeaveL : 57;
                default:return 0;
            }
        }
    }
}
