using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    // Default is a healthy sailor. Only the voyage authority advances this clock.
    internal struct CharacterHealth : INetworkSerializeByMemcpy
    {
        internal const int Maximum = 100, CannonDamage = 90;
        internal const float StunSeconds = 2.5f, RespawnSeconds = 10;
        const float ThrowMetres = 2, ThrowSeconds = .36f;
        int wounds;
        Vector2 direction;
        internal float Remaining { get; private set; }
        internal int HP => Maximum - wounds;
        internal bool Dead => HP == 0;
        internal bool Disabled => Dead || Remaining > 0;

        internal void Damage(int points)
        {
            if (Dead || points <= 0) return;
            wounds += Mathf.Min(HP,points);
            if (Dead)
            {
                Remaining = RespawnSeconds;
                direction = default;
            }
        }

        internal void CannonHit(Vector3 localTravel)
        {
            Damage(CannonDamage);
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
