using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    // Quantize a shot line in the sailor's own frame. Height zero means intact.
    // At 50+ damage only one bullet can remain in a living 100 HP sailor.
    internal readonly struct BulletMark
    {
        readonly byte height, bearing, across;
        internal bool Present => height!=0;
        internal int Key => height | bearing<<8 | across<<16;
        internal Vector3 Outward => Quaternion.Euler(0,bearing*(360f/256),0)*Vector3.forward;
        internal Vector3 Centre => Vector3.up*(height/128f) +
            Vector3.Cross(Vector3.up,Outward)*((across-128)/400f);

        internal BulletMark(Vector3 entry,Vector3 travel)
        {
            var outward=new Vector3(-travel.x,0,-travel.z);
            if(outward.sqrMagnitude<.001f) outward=Vector3.forward;
            outward.Normalize();
            float depth=Mathf.Max(0,Vector3.Dot(outward,entry)-.14f);
            float advance=Mathf.Min(.23f,depth/Mathf.Max(.1f,-Vector3.Dot(outward,travel)));
            height=(byte)Mathf.Clamp(Mathf.RoundToInt((entry.y+advance*travel.y)*128),1,255);
            bearing=(byte)(Mathf.RoundToInt(Mathf.Atan2(outward.x,outward.z)*(128/Mathf.PI)) & 255);
            across=(byte)Mathf.Clamp(128+Mathf.RoundToInt(Vector3.Dot(Vector3.Cross(Vector3.up,outward),entry)*400),0,255);
        }
    }

    // Default is a healthy sailor. Only the voyage authority advances this clock.
    internal struct CharacterHealth : INetworkSerializeByMemcpy
    {
        internal const int Maximum = 100, CannonDamage = 90;
        internal const float StunSeconds = 2.5f, RespawnSeconds = 10;
        const float ThrowMetres = 2, ThrowSeconds = .36f;
        // Keep the old four-byte budget for damage in every crew/fleet snapshot.
        byte wounds;
        internal BulletMark Bullet;
        Vector2 direction;
        internal float Remaining { get; private set; }
        internal int HP => Maximum - wounds;
        internal bool Dead => HP == 0;
        internal bool Disabled => Dead || Remaining > 0;
        internal float FallenFor => Dead ? RespawnSeconds-Remaining : 0;
        internal Vector3 Travel => new(direction.x,0,direction.y);

        internal void Damage(int points,Vector3 travel=default)
        {
            if (Dead || points <= 0) return;
            wounds += (byte)Mathf.Min(HP,points);
            if (Dead)
            {
                Remaining = RespawnSeconds;
                // Reuse the impulse bearing for the fall. Step never pushes a dead sailor.
                direction = new Vector2(travel.x,travel.z).normalized;
            }
        }

        internal void CannonHit(Vector3 localTravel)
        {
            Damage(CannonDamage,localTravel);
            if (Dead) return;
            Remaining = StunSeconds;
            direction = new Vector2(localTravel.x,localTravel.z).normalized;
        }

        // Integrate a decelerating impulse. Actual travel is limited by the same
        // obstacles as walking. Each ship decides whether to replace its dead.
        internal Vector3 Step(float dt)
        {
            float before = Remaining;
            Remaining = before <= dt+.0001f ? 0 : before-dt;
            if (Dead || before == 0) return default;
            float Left(float clock) => Mathf.Clamp01(1 - (StunSeconds - clock) / ThrowSeconds);
            float a = Left(before), b = Left(Remaining);
            return new Vector3(direction.x,0,direction.y) * (ThrowMetres * (a*a - b*b));
        }
    }

    internal static class CharacterBody
    {
        internal const float Radius = .29f, Height = 1.8f;

        // An overlapping spawn or a landing must still be able to separate.
        internal static bool Blocks(Vector3 from, Vector3 to, Vector3 feet)
        {
            if (Mathf.Abs(to.y - feet.y) >= Height) return false;
            var gap = new Vector2(to.x-feet.x,to.z-feet.z);
            return gap.sqrMagnitude < 4*Radius*Radius &&
                (from == to || gap.sqrMagnitude < new Vector2(from.x-feet.x,from.z-feet.z).sqrMagnitude);
        }
    }
}
