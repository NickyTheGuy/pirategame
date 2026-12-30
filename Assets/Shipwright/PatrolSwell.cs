using UnityEngine;

namespace PirateGame.Shipwright
{
    // Gun sights and the crew often repeat a track at the same tick.
    // The six swell samples depend on just the course and the sea.
    // Always recalculate flooding, impact motion and gunport clearance.
    internal static class PatrolSwell
    {
        struct Sample
        {
            internal Vector3 centre, wave;
            internal float heading, time, speed, turn, beam, length, swell;

            internal readonly bool Matches(Vector3 c, float angle, float t, float v, float rate,
                in HullWaterline hull, float gain) =>
                time == t && heading == angle && centre.Equals(c) && speed == v && turn == rate &&
                beam == hull.Beam && length == hull.Length && swell == gain;
        }

        struct Pair
        {
            internal Sample first, second;
            internal bool last;
        }

        [System.ThreadStatic] static Pair[] recent;

        internal static Vector3 Surface(int code, Vector3 centre, float heading, float time,
            float speed, float turn, in HullWaterline hull)
        {
            float swell = SeaWind.Current.Swell;
            // One pair per British or Spanish commission, as in WarshipPlan.
            recent ??= new Pair[WarshipPlan.Capacity];
            ref var pair = ref recent[code];
            ref var a = ref (pair.last ? ref pair.second : ref pair.first);
            if (a.Matches(centre, heading, time, speed, turn, hull, swell)) return a.wave;
            ref var b = ref (pair.last ? ref pair.first : ref pair.second);
            pair.last = !pair.last;
            if (!b.Matches(centre, heading, time, speed, turn, hull, swell))
            {
                var yaw = Quaternion.Euler(0, heading, 0);
                b.wave = Ocean.Surface(centre, yaw, time, speed, turn, hull);
                b.centre = centre;
                b.heading = heading;
                b.time = time;
                b.speed = speed;
                b.turn = turn;
                b.beam = hull.Beam;
                b.length = hull.Length;
                b.swell = swell;
            }
            return b.wave;
        }
    }
}
