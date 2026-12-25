using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck-local bearing and seconds left travel with the sailor. Only the
    // authority hears a shot. Clients joining mid-reaction see the same phase.
    internal struct CrewReaction
    {
        internal enum Sound : byte { SmallArm, Cannon, Incoming, Wounded }
        internal float Remaining;
        internal short Bearing;
        internal Sound Cause;
        internal const float Recovery=1.65f;
        internal float Duration => Cause==Sound.Wounded ? Recovery : Cause==Sound.Incoming ? 1.35f : Cause==Sound.Cannon ? .96f : .74f;
        internal bool Active => Remaining>0;
        internal Vector3 Direction => Quaternion.Euler(0,Bearing,0)*Vector3.forward;
        internal void Step(float dt) => Remaining=Mathf.Max(0,Remaining-dt);

        // Listen at the closest point on the actual flight segment. A shot
        // stopped by the mast cannot whistle past someone beyond it.
        internal void Hear(Vector3 feet, Vector3 from, Vector3 to, Sound cause)
        {
            var head=feet+Vector3.up*1.35f;
            var line=to-from;
            float along=Mathf.Clamp01(Vector3.Dot(head-from,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            var close=from+along*line-head;
            float radius=cause==Sound.Cannon ? 10 : cause==Sound.Incoming ? 4.5f : 2.25f;
            if (cause==Sound.SmallArm && close.sqrMagnitude<1) cause=Sound.Incoming;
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
