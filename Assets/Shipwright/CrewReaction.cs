using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck-local bearing and seconds left travel with the sailor. Only the
    // authority hears a shot. Clients joining mid-reaction see the same phase.
    internal struct CrewReaction
    {
        internal enum Sound : byte { SmallArm, Cannon, Incoming, Wounded, SplinterFlinch, Splinters }
        internal float Remaining;
        internal short Bearing;
        internal Sound Cause;
        internal const float Recovery=1.65f;
        const float ShieldReach=3.1f, FlinchReach=5.25f; // metres from the broken plank
        internal float Duration => Cause switch {
            Sound.Wounded => Recovery, Sound.Incoming => 1.35f, Sound.Cannon => .96f,
            Sound.Splinters => 1.24f, Sound.SplinterFlinch => .78f, _ => .74f
        };
        internal bool Timber => Active && (Cause==Sound.Splinters || Cause==Sound.SplinterFlinch);
        internal bool Active => Remaining>0;
        internal Vector3 Direction => Quaternion.Euler(0,Bearing,0)*Vector3.forward;
        internal void Step(float dt) => Remaining=Mathf.Max(0,Remaining-dt);

        // Listen at the closest point on the actual flight segment. A shot
        // stopped by the mast cannot whistle past someone beyond it.
        internal void Hear(Vector3 feet, Vector3 from, Vector3 to, Sound cause, bool friendly=false)
        {
            if(Active && Cause==Sound.Wounded) return;
            if(cause==Sound.Splinters)
            {
                // The ball stops at the plank. Judge the burst from that point,
                // including height, independently of the preceding near miss.
                var offset=to-(feet+Vector3.up*.8f);
                if(offset.sqrMagnitude>FlinchReach*FlinchReach ||
                    (feet.y< -1.5f && to.y>=0)) return;
                if(offset.sqrMagnitude>ShieldReach*ShieldReach) cause=Sound.SplinterFlinch;
                if(Timber && Cause>cause && Remaining>.35f) return;
                Bearing=(short)Mathf.RoundToInt(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg);
                Cause=cause;
                Remaining=Duration;
                return;
            }
            var head=feet+Vector3.up*1.35f;
            var line=to-from;
            float along=Mathf.Clamp01(Vector3.Dot(head-from,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            var close=from+along*line-head;
            float radius=cause==Sound.Cannon ? 10 : cause==Sound.Incoming ? 4.5f : 2.25f;
            if (!friendly && cause==Sound.SmallArm && close.sqrMagnitude<1) cause=Sound.Incoming;
            if (close.sqrMagnitude>radius*radius && !(cause==Sound.SmallArm && (from-head).sqrMagnitude<25)) return;
            // Don't keep restarting a duck for successive ticks of one ball.
            if (Active && (cause<Cause || (cause==Cause && Remaining>Duration*.3f))) return;
            var source=cause==Sound.SmallArm || close.x*close.x+close.z*close.z<.09f ? from-head : close;
            Bearing=(short)Mathf.RoundToInt(Mathf.Atan2(source.x,source.z)*Mathf.Rad2Deg);
            Cause=cause;
            Remaining=Duration;
        }
    }
}
