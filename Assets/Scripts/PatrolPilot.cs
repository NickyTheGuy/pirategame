using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    // Decisions live only on the authority. Clients receive the resulting hull motion.
    internal sealed class PatrolPilot
    {
        internal const float Sight = 120, Pursuit = 180, Pass = 35, ChaseSpeed = 8;
        const float SearchSeconds = 7, Cruise = 4, Radius = 55;
        static readonly Vector2 Station = new(0, 202);
        internal bool Engaged { get; private set; }
        Vector2 lastSeen, velocity;
        float lost;
        int side;

        internal static void Depart(ref PatrolBrig brig)
        {
            const float radial=140;
            brig.Position=Station+PatrolBrig.Forward(radial)*Radius;
            brig.Heading=radial+90;
            brig.TurnRate=Cruise/Radius*Mathf.Rad2Deg;
            brig.Speed = Cruise;
        }

        static float Bearing(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;

        internal static float Route(Vector2 position)
        {
            var radial=position-Station;
            return Bearing(radial)+90+Mathf.Atan((radial.magnitude-Radius)/20)*Mathf.Rad2Deg;
        }

        internal static float TurnLimit(float speed) =>
            Mathf.Min(12 * speed / Cruise, Mathf.Lerp(12, 6.5f, Mathf.InverseLerp(Cruise, ChaseSpeed, speed)));

        internal void Step(ref PatrolBrig brig, in Sailing.State ship, bool clear, bool firedOn, float dt, float pace, float handling)
        {
            float range = Vector2.Distance(ship.Position, brig.Position);
            if (firedOn || (clear && range <= (Engaged ? Pursuit : Sight)))
            {
                Engaged = true;
                lost = 0;
                lastSeen = ship.Position;
                velocity = PatrolBrig.Forward(ship.Heading) * ship.Speed;
            }
            else if (Engaged)
            {
                // Sail on the last reported course without tracking a hidden target.
                lost += dt;
                lastSeen += velocity * dt;
                if (lost >= SearchSeconds)
                {
                    Engaged = false;
                    side = 0;
                }
            }

            // Follow a clockwise circuit, converging from either side after a chase.
            float course = Route(brig.Position);
            float speed = Cruise;
            if (Engaged)
            {
                var delta = lastSeen - brig.Position;
                float distance = delta.magnitude;
                float opening = Vector2.Dot(velocity, delta.normalized);
                // Pick the easier tack on approach, then commit through the pass.
                var lead = delta + velocity * Mathf.Clamp((distance - Pass) / ChaseSpeed, 0, 4);
                float bearing = Bearing(lead);
                if (side == 0 || (distance > Pass * 2 && Mathf.Abs(Mathf.DeltaAngle(brig.Heading, bearing)) > 20))
                    side = Mathf.DeltaAngle(brig.Heading, bearing) >= 0 ? 1 : -1;

                // At the desired range sail tangent to the target. Cut inside
                // against a departing ship, or turn away early on a closing pass.
                float gap = distance - Pass - 2 * Mathf.Max(0, -opening);
                float angle = 90 - Mathf.Atan((gap + 2 * Mathf.Max(0, opening)) / 17) * Mathf.Rad2Deg;
                course = bearing - side * angle;
                speed = Mathf.Lerp(Cruise, ChaseSpeed, Mathf.InverseLerp(0, 24, gap + opening * 3));
                // Once through the turn, run up the nearer flank instead of
                // following the stern or constantly crossing the wake.
                var ahead = velocity.normalized;
                float behind = Vector2.Dot(delta, ahead);
                if (velocity.magnitude >= Cruise && behind > -10 &&
                    Mathf.Abs(Mathf.DeltaAngle(brig.Heading, Bearing(ahead))) < 75)
                {
                    var beam = new Vector2(ahead.y, -ahead.x);
                    float across = Vector2.Dot(delta, beam);
                    course = Bearing(delta + velocity * 4 - beam * (Mathf.Sign(across) * Pass));
                    speed = Mathf.Clamp(velocity.magnitude + behind / 5, Cruise, ChaseSpeed);
                }
                if (Mathf.Abs(Mathf.DeltaAngle(brig.Heading, course)) > 48) speed = Cruise;
                speed = Mathf.Lerp(speed, Cruise, lost / SearchSeconds);
            }

            brig.Speed = Mathf.MoveTowards(brig.Speed, speed * pace * SeaWind.Current.Drive(brig.Heading), dt * 1.1f);
            float limit = Mathf.Min(TurnLimit(brig.Speed/handling)*handling,brig.Speed/34*Mathf.Rad2Deg);
            float turn = Mathf.Clamp(Mathf.DeltaAngle(brig.Heading, course) * 1.4f, -limit, limit);
            brig.TurnRate = Mathf.MoveTowards(brig.TurnRate, turn, dt * 18);
            brig.TurnRate = Mathf.Clamp(brig.TurnRate,-limit,limit);
            brig.Heading = Mathf.Repeat(brig.Heading + brig.TurnRate * dt, 360);
            brig.Position += PatrolBrig.Forward(brig.Heading) * (brig.Speed * dt);
            brig.SampleTime = ship.Seconds;
        }
    }
}
