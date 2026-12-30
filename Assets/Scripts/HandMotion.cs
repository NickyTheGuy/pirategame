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
            float speed=walking ? command.Move.magnitude : 0;
            var upright=Quaternion.Inverse(Sea.Rotation*Quaternion.Euler(0,player.Pose.Yaw,0))*Vector3.up;
            handMotion.Sample(step,speed,track.Air,player.Pose.Lowered,upright.x);
        }
    }

    // The camera and aim ray never inherit these offsets. A change of support
    // first drops the wrists, then shifts the load over the planted boot.
    internal struct HandMotion
    {
        float phase,weight,lean,landedAt,airWeight;
        int frame;
        bool airborne,landed;
        internal Vector3 Offset { get; private set; }
        internal Vector3 Angle { get; private set; }

        internal void Sample(float step,float speed,bool air,float crouch,float heel)
        {
            if(frame==Time.frameCount) return;
            float dt=Time.deltaTime;
            if(frame+1!=Time.frameCount)
            {
                phase=step*180;
                weight=airWeight=lean=0;
                landed=false;
                airborne=air;
            }
            frame=Time.frameCount;
            if(airborne && !air)
            {
                landedAt=Time.time;
                landed=true;
            }
            airborne=air;
            float age=Time.time-landedAt;
            if(age>.32f) landed=false;
            float absorb=landed ? Mathf.SmoothStep(0,1,age/.078f)*
                Mathf.SmoothStep(1,0,(age-.078f)/.242f) : 0;
            float low=Mathf.Clamp01(crouch/DeckLayout.CrouchDrop);
            float lag=1-Mathf.Exp(-13*dt);
            weight=Mathf.Lerp(weight,Mathf.Clamp01(speed),lag);
            airWeight=Mathf.Lerp(airWeight,air ? 1 : 0,lag);
            lean=Mathf.Lerp(lean,Mathf.Clamp(heel*4,-1,1),lag);
            phase=Mathf.LerpAngle(phase,step*180,1-Mathf.Exp(-32*dt));
            phase=Mathf.Repeat(phase,360);
            float effort=weight*(1-.38f*low);
            float cross=effort*Mathf.Sin(phase*Mathf.Deg2Rad-.42f);
            float drop=effort*Mathf.Cos(phase*2*Mathf.Deg2Rad-.31f);
            Offset=new Vector3(.011f*cross+.006f*lean,
                -.0065f*drop-.016f*weight+.014f*airWeight-.033f*absorb-.009f*low,
                -.012f*weight+.005f*drop-.019f*absorb);
            Angle=new Vector3(1.15f*drop+2.2f*weight-2.8f*airWeight+5*absorb,
                -1.2f*cross,.8f*cross+1.7f*lean+low);
        }
    }

    internal sealed partial class FirearmView
    {
        HandMotion gait;
        Vector3 reaction;
        int drawingSlot=-1;
        bool canStow;
        internal bool Stowing { get; private set; }

        internal void CaptainFrame(in HandMotion movement,Vector3 response,bool mayStow,int slot)
        {
            gait=movement;
            reaction=response;
            canStow=mayStow;
            if(slot>=0) drawingSlot=slot;
        }

        // Use the existing grip on each side of a change of stance. Reversing
        // the draw moves back up the same arc. A strike or station wins at once.
        bool Lowering(Item next,bool atRest)
        {
            if(!firstPerson || !canStow || !Visible || Resting || next==shown && (!atRest || reloadPose<=0) ||
                (!atRest && next!=Item.Empty)) return false;
            draw=Mathf.MoveTowards(draw,0,Time.deltaTime/.18f);
            return draw>0;
        }

        void Carry(float amount)
        {
            amount*=1-Contact.Weight;
            root.localPosition+=amount*gait.Offset;
            root.localRotation=Quaternion.Euler(amount*gait.Angle)*root.localRotation;
        }

        void Sidearm(float lift)
        {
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
