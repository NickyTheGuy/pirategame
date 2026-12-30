using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        HandMotion handMotion;

        // Use accepted work rather than a held key. A failed request must not
        // take the captain's weapon away. Strokes also arrive via snapshots.
        bool WorkingByHand
        {
            get
            {
                if(LocalStroke>0) return true;
                for(int i=0;i<Hull.Sections.Length;i++)
                    if(Hull.Sections[i].Progress>0 && Working(i)) return true;
                return false;
            }
        }

        // A tool can finish lowering after the action ends. The idle gun or
        // bottle waits for that hand, but an accepted attack or treatment
        // always takes precedence. Do not predict a repair from a held key.
        internal bool UsingWorkHands =>
            (WorkingByHand || damage && damage.HasTools) && !StationLocked && !InventoryOpen &&
            !Shipyard.IsOpen && !Carrying && !UsingSpyglass && crew.TryGetValue(LocalId,out var actor) &&
            actor.Aid.Target==0 &&
            (actor.Weapon.Kind!=InHand || actor.Weapon.Thrust==0 && actor.Weapon.Remaining==0);

        void FollowFootfalls(Sailor player)
        {
            ref var track=ref player.Steps;
            // Same foot as the deck sound, including the leading step when
            // starting again. At sea the wake is not part of the stride.
            float step=(track.Count&1)+track.Distance/1.56f;
            bool walking=track.Ready && Time.time-track.LastMove<.095f && !StationLocked &&
                !player.Health.Disabled && !InMenu && !track.Air;
            var movement=walking ? Vector2.ClampMagnitude(command.Move,1) : Vector2.zero;
            bool sprint=walking && (command.Buttons&DeckLayout.Sprint)!=0;
            var upright=Quaternion.Inverse(Sea.Rotation*Quaternion.Euler(0,player.Pose.Yaw,0))*Vector3.up;
            handMotion.Sample(step,movement,sprint,track.Air,player.Pose.Lowered,upright.x,
                player.Pose.Feet.y,command.Yaw);
        }
    }

    // The camera and aim ray never inherit these offsets. A change of support
    // first drops the wrists, then shifts the load over the planted boot.
    internal struct HandMotion
    {
        float phase,weight,lean,landedAt,airWeight;
        float lastHeight,lastFacing,climb,side,back,turn,run,breath;
        int frame;
        bool airborne,landed;
        internal Vector3 Offset { get; private set; }
        internal Vector3 Angle { get; private set; }

        internal void Sample(float step,Vector2 movement,bool sprint,bool air,float crouch,float heel,
            float height,float facing)
        {
            if(frame==Time.frameCount) return;
            float dt=Time.deltaTime;
            if(frame+1!=Time.frameCount)
            {
                phase=step*180;
                weight=airWeight=lean=climb=side=back=turn=run=0;
                lastHeight=height;
                lastFacing=facing;
                landed=false;
                airborne=air;
            }
            frame=Time.frameCount;
            if(airborne && !air)
            {
                landedAt=Time.time;
                landed=true;
            }
            float rise=height-lastHeight,delta=Mathf.DeltaAngle(lastFacing,facing);
            lastHeight=height;
            lastFacing=facing;
            // The load lags a change of level or direction. Ignore spawn
            // corrections, snaps to stations and vertical travel in the air.
            float stairs=air || airborne || Mathf.Abs(rise)>.22f || dt<=0 ? 0 :
                Mathf.Clamp(rise/(2.1f*dt),-1,1);
            float yaw=Mathf.Abs(delta)>45 || dt<=0 ? 0 : Mathf.Clamp(delta/(175*dt),-1,1);
            airborne=air;
            float age=Time.time-landedAt;
            if(age>.32f) landed=false;
            float absorb=landed ? Mathf.SmoothStep(0,1,age/.078f)*
                Mathf.SmoothStep(1,0,(age-.078f)/.242f) : 0;
            float low=Mathf.Clamp01(crouch/DeckLayout.CrouchDrop);
            float lag=1-Mathf.Exp(-13*dt);
            weight=Mathf.Lerp(weight,movement.magnitude,lag);
            run=Mathf.Lerp(run,sprint ? movement.magnitude : 0,lag);
            side=Mathf.Lerp(side,movement.x,lag);
            back=Mathf.Lerp(back,Mathf.Max(0,-movement.y),lag);
            turn=Mathf.Lerp(turn,yaw,lag);
            climb=Mathf.Lerp(climb,stairs,1-Mathf.Exp(-8*dt));
            airWeight=Mathf.Lerp(airWeight,air ? 1 : 0,lag);
            lean=Mathf.Lerp(lean,Mathf.Clamp(heel*4,-1,1),lag);
            phase=Mathf.LerpAngle(phase,step*180,1-Mathf.Exp(-32*dt));
            phase=Mathf.Repeat(phase,360);
            float effort=weight*(1-.38f*low);
            float cross=effort*Mathf.Sin(phase*Mathf.Deg2Rad-.42f);
            float drop=effort*Mathf.Cos(phase*2*Mathf.Deg2Rad-.31f);
            breath=Mathf.Repeat(breath+dt*1.74f,2*Mathf.PI);
            float idle=(1-weight)*(1-airWeight)*Mathf.Sin(breath);
            Offset=new Vector3(.011f*cross+.006f*lean+.0025f*idle-.011f*side-.009f*turn,
                -.0065f*drop-.016f*weight+.014f*airWeight-.033f*absorb-.009f*low-.008f*climb-.013f*run,
                -.012f*weight+.005f*drop-.019f*absorb-.017f*back-.014f*Mathf.Abs(climb)+.002f*idle);
            Angle=new Vector3(1.15f*drop+2.2f*weight-2.8f*airWeight+5*absorb+1.6f*climb+2.4f*run,
                -1.2f*cross-1.45f*turn-.75f*side,.8f*cross+1.7f*lean+low-1.3f*side+.42f*idle);
        }
    }

    internal sealed partial class FirearmView
    {
        HandMotion gait;
        Vector3 reaction;
        int drawingSlot=-1,coatStyle=-1;
        bool canStow;
        bool recoveringRest;
        Pose loweredStock;
        internal bool Stowing { get; private set; }

        internal void CaptainFrame(in HandMotion movement,Vector3 response,bool mayStow,int slot,ulong attire)
        {
            JackalRig.DressGrip(finish,attire,ref coatStyle);
            gait=movement;
            reaction=response;
            canStow=mayStow;
            if(slot>=0) drawingSlot=slot;
        }

        // Use the existing grip on each side of a change of stance. Reversing
        // the draw moves back up the same arc. A strike or station wins at once.
        bool Lowering(Item next,bool atRest)
        {
            if(!atRest || next!=shown || !Visible) recoveringRest=false;
            if(!firstPerson || !canStow || !Visible || Resting || next==shown && (!atRest || reloadPose<=0) ||
                (!atRest && next!=Item.Empty)) return false;
            draw=Mathf.MoveTowards(draw,0,Time.deltaTime/.18f);
            if(draw==0 && Stowing && atRest && next==shown && Stack.IsMusket(shown))
            {
                loweredStock=new Pose(root.localPosition,root.localRotation);
                recoveringRest=true;
            }
            return draw>0;
        }

        // The point may still be visible when an unfinished reload
        // reaches the belt. Follow it up from there into the resting hold.
        void RaiseFromStow()
        {
            float t=Ease(draw,0,.94f);
            root.localPosition=Vector3.Lerp(loweredStock.position,root.localPosition,t);
            root.localRotation=Quaternion.Slerp(loweredStock.rotation,root.localRotation,t);
            if(t>=1) recoveringRest=false;
        }

        void Carry(float amount)
        {
            amount*=1-Contact.Weight;
            root.localPosition+=amount*gait.Offset;
            root.localRotation=Quaternion.Euler(amount*gait.Angle)*root.localRotation;
        }

        void Sidearm(float lift)
        {
            if(raised>0)
            {
                // Drop the heel into the palm so the lock and barrel are
                // visible over the knuckle. Pivot at the actual muzzle to
                // keep its sight position through the rise and recoil.
                var at=root.localRotation*muzzle;
                float ease=Mathf.SmoothStep(0,1,raised)*(1-lift);
                root.localRotation*=Quaternion.Euler(-4.5f*ease,-.8f*ease,-4*ease);
                root.localPosition+=at-root.localRotation*muzzle;
            }
            if(lift<=0) return;
            // The belt is below the right elbow. A spare crosses the shirt
            // before its muzzle clears the sling. Neither path changes aim.
            bool spare=drawingSlot>=Inventory.BaseKeys;
            float across=4*lift*(1-lift);
            float side=spare ? -.18f : .058f;
            root.localPosition+=new Vector3(side*lift-.024f*across,
                -(spare ? .058f : .14f)*lift+.018f*across,-.12f*lift+.028f*across);
            root.localRotation=Quaternion.Euler((spare ? -13 : 8)*lift+4*across,
                (spare ? 26 : -11)*lift,(spare ? 41 : -22)*lift+4*across)*root.localRotation;
        }
    }
}
