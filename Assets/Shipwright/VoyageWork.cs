using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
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
        GunLoading cannon;

        internal void SetGun(in GunLoading load) => cannon=load;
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

        internal void Wrap(bool right,Vector3 centre,Vector3 along,Vector3 facing,float weight=1,float open=0)
        {
            if(along.sqrMagnitude<1e-5f) return;
            along.Normalize();
            var forward=Vector3.ProjectOnPlane(facing,along);
            if(forward.sqrMagnitude<.0001f) forward=Vector3.ProjectOnPlane(root.up,along);
            if(forward.sqrMagnitude<.0001f) forward=Vector3.ProjectOnPlane(root.right,along);
            var grip=HandHold.Wrapped(centre,Quaternion.LookRotation(forward,along),right);
            grip.open=Mathf.Clamp01(open);
            Grip(right,grip,weight);
        }

        internal bool Take(bool right,Transform wrist,out HandHold hold)
        {
            var touch=right ? starboardHand : portHand;
            hold=touch.hold;
            if(touch.stamp!=serial || touch.weight<=0) return false;
            float amount=touch.weight;
            if(amount<1)
            {
                hold.wrist=Vector3.Lerp(wrist.position,hold.wrist,amount);
                hold.turn=Quaternion.Slerp(wrist.rotation,hold.turn,amount);
                hold.open=Mathf.Lerp(1,hold.open,amount);
            }
            return true;
        }

        int Station(out float u)
        {
            u=0;
            if(workStamp==serial && workClip>0)
            {
                u=workTime;
                if(workClip==65) return Cycle(65,1.17f,.575f,out u);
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
                        return 55;
                    }
                    if(t<GunLoading.SetDown)
                    {
                        u=Mathf.InverseLerp(2.76f,GunLoading.SetDown,t);
                        return 56;
                    }
                    u=Mathf.InverseLerp(GunLoading.SetDown,GunCycle.Reload,t);
                    return 57;
                default:return 0;
            }
        }
    }
}
