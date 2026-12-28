using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    internal sealed class MeleeEffects
    {
        internal const float BufferSeconds=.15f, HitSeconds=.075f, BladeSeconds=.055f;
        internal bool Hitstop=true, Camera=true, Reactions=true, Knockback=true, Buffer=true;
        internal bool Sparks=true, Trails=true, Blood=true, Flesh=true, Blade=true, Miss=true;
    }

    // A confirmed hit holds the attacking pose, then smoothly rejoins its
    // original recovery. The simulation and the other sailors keep running.
    internal readonly struct MeleeImpact
    {
        readonly float start, hold, side;
        internal readonly bool Parried;
        internal MeleeImpact(bool blade,float side,bool parried=false)
        {
            start=Time.time;
            hold=blade ? MeleeEffects.BladeSeconds : MeleeEffects.HitSeconds;
            this.side=side;
            Parried=parried;
        }

        internal float PoseAge(float sample,float contact)
        {
            if(hold==0) return sample;
            float elapsed=Time.time-start;
            if(elapsed<=hold) return contact;
            if(elapsed>=hold+.16f) return sample;
            // Catch up over the following 160 ms without skipping a frame
            // of the sweep or forcing a second contact.
            float t=Mathf.Clamp01((elapsed-hold)/.16f);
            return Mathf.Lerp(contact+elapsed-hold,sample,t);
        }

        internal Quaternion Kick(Vector3 incoming)
        {
            float t=Time.time-start;
            float amount=hold==0 ? 0 : Mathf.SmoothStep(0,1,t/.024f)*Mathf.SmoothStep(1,0,(t-.024f)/.145f);
            return Quaternion.Euler(-.88f*amount+1.2f*incoming.z,.36f*side*amount,
                .54f*side*amount-1.25f*incoming.x);
        }
    }

    public sealed partial class DeckSession
    {
        internal readonly MeleeEffects Melee=new();
        GunEffects steel;
        Quaternion cameraKick=Quaternion.identity;
        bool meleeSuspended;

        static Vector3 LocalFlinch(Sailor player) =>
            Quaternion.Euler(0,-player.Pose.Yaw,0)*CombatMotion.BoardingFlinch(player.Health);

        // Sample the actual posed blades once, after the watch, hires and
        // players have all moved. Audio and hitstop switches are independent.
        void DrawSteel()
        {
            if(Melee.Trails && !InMenu && !Surveying)
            {
                foreach(var pair in crew) pair.Value.Display?.TraceEdge(steel);
                if(fight.Active)
                {
                    for(int i=0;i<Watch.Poses.Length;i++)
                        if(Cutting(Watch.Poses[i].Action) && !Watch.Poses[i].Health.Disabled)
                            displayHands.Body(i)?.TraceEdge(steel);
                    var guards=Range.Watch[fight.Ship];
                    var guns=GetComponent<GunView>();
                    for(int i=0;i<guards.Length;i++)
                        if((Stabbing(guards[i].Action) || Cutting(guards[i].Action)) && !guards[i].Health.Disabled)
                            guns.WatchModel(fight.Ship,i)?.TraceEdge(steel);
                }
            }
            steel.DrawMelee(eyes.transform,Melee.Sparks,Melee.Trails);
        }

        // Move in each ship's own coordinates. Check the same deck geometry
        // and crew sweeps as a voluntary step, including the other ship's crew.
        void StepMeleeCrew(float dt)
        {
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var hire=ref Watch.Poses[i];
                if(hire.Recruit==0) continue;
                var delta=hire.Health.StepMelee(dt,Melee.Knockback);
                if(delta==Vector3.zero || !fight.Bridged) continue;
                var next=hire.Feet+delta;
                if(crossing.Floor(next,out next.y) && Mathf.Abs(next.y-hire.Feet.y)<.24f &&
                    !Blocked(CrewWatch.Id(i),hire.Feet,next)) hire.Feet=next;
            }
            if(!fight.Active) return;
            var guards=Range.Watch[fight.Ship];
            for(int i=0;i<guards.Length;i++)
            {
                ref var guard=ref guards[i];
                var delta=guard.Health.StepMelee(dt,Melee.Knockback);
                if(delta==Vector3.zero) continue;
                var next=guard.Feet+delta;
                if(fight.OpenDeck(next) && new Passage(this,0,i).Clear(guard.Feet,next,false)) guard.Feet=next;
            }
        }
    }
}
