using UnityEngine;

namespace PirateGame
{
    // Deck-local feet never inherit the ship's acceleration. Sea coordinates are metres, heading is degrees.
    internal sealed class Sailing
    {
        internal const float FullSpeed = 9f, WheelSeconds = 1.55f, SetSailSeconds = 3f;
        const float Acceleration = 1.2f, Drag = .85f, TurnResponse = 1.1f;
        const float AnchorBrake = 3f; // m/s²
        internal struct State : Unity.Netcode.INetworkSerializeByMemcpy
        {
            public Vector2 Position, Slide; // mooring contact correction in m/s
            public float Seconds, Foundering;
            public Vector3 Motion, Response; // heave (m), pitch and roll (degrees), and rates per second
            public float Heading, Speed, TurnRate, Wheel, Canvas;
            public int Setting;
            public ulong Pilot;
            public uint Turn;
            public bool Anchored;
        }

        internal enum Order : byte { Take, Release, Steer, Raise, Lower, Anchor }
        internal struct Request : Unity.Netcode.INetworkSerializeByMemcpy
        {
            public uint Turn;
            public Order Order;
            public int Direction; // -1 port, 0 hands off, 1 starboard, 2 hold to centre
        }

        internal State Ship;
        internal PirateHull Hull;
        internal bool AtWheel(Vector3 feet) => Hull?.Near(feet) ?? Near(feet);
        internal float Fitted = 1, Heel, TurnScale=1;
        int direction;
        float remaining;

        internal static bool Near(Vector3 feet) => feet.y == .45f &&
            (feet - new Vector3(0,.45f,-8.68f)).sqrMagnitude <= 1.65f * 1.65f;

        internal void Release(ulong id)
        {
            if (Ship.Pilot != id || id == 0) return;
            Ship.Pilot = 0;
            Ship.Turn++;
            direction = 0;
        }

        internal bool Apply(ulong id, Vector3 feet, Request request)
        {
            if (id == 0 || request.Turn != Ship.Turn || !AtWheel(feet)) return false;
            if (request.Order == Order.Take)
            {
                if (Ship.Pilot != 0) return false;
                Ship.Pilot = id;
                Ship.Turn++;
                return true;
            }
            if (Ship.Pilot != id) return false;
            switch (request.Order)
            {
                case Order.Release: Release(id); break;
                case Order.Raise: Ship.Setting = Mathf.Min(3, Ship.Setting + 1); break;
                case Order.Lower: Ship.Setting = Mathf.Max(0, Ship.Setting - 1); break;
                case Order.Anchor:
                    // Check both the ordered setting and the actual canvas. A drop
                    // rejected while furling must never fire later on its own.
                    if (!Ship.Anchored && (Ship.Setting == 3 || Ship.Canvas > .5f)) return false;
                    Ship.Anchored = !Ship.Anchored;
                    break;
                case Order.Steer:
                    if (request.Direction < -1 || request.Direction > 2) return false;
                    direction = request.Direction;
                    remaining = .35f;
                    break;
                default: return false;
            }
            return true;
        }

        internal void Step(float dt, float flooding = 0)
        {
            if (remaining > 0 && direction != 0)
                Ship.Wheel = Mathf.MoveTowards(Ship.Wheel, direction == 2 ? 0 : direction, dt / WheelSeconds);
            remaining -= dt;
            float target = Ship.Setting == 3 ? 1 : Ship.Setting * .25f;
            Ship.Canvas = Mathf.MoveTowards(Ship.Canvas, target, dt / SetSailSeconds);
            float handling = Ocean.Handling(flooding);
            float maximum=Hull?.speed ?? FullSpeed;
            float speed = Ship.Anchored ? 0 : maximum * Ship.Canvas * Fitted * handling * SeaWind.Current.Drive(Ship.Heading);
            float rate = Ship.Anchored ? AnchorBrake : speed > Ship.Speed ? (Hull?.acceleration ?? Acceleration) : Drag;
            Ship.Speed = Mathf.MoveTowards(Ship.Speed, speed, dt * rate);

            // Half sail yields the smallest turning circle. Rudder authority falls away at rest.
            float fraction = Mathf.Min(1, Ship.Speed / (maximum * handling));
            float half=Hull?.halfTurn ?? 14;
            float degreesPerSecond = fraction < .5f ? half * Mathf.Pow(2 * fraction, 1.45f)
                : Mathf.Lerp(half, Hull?.fullTurn ?? 8, 2 * fraction - 1);
            Ship.TurnRate = Mathf.Lerp(Ship.TurnRate, Ship.Wheel * degreesPerSecond * handling * TurnScale, 1 - Mathf.Exp(-dt / TurnResponse));
            if (Ship.Speed == 0) Ship.TurnRate = 0;
            Ship.Heading = Mathf.Repeat(Ship.Heading + Ship.TurnRate * dt, 360);
            float radians = Ship.Heading * Mathf.Deg2Rad;
            Ship.Position += new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * (Ship.Speed * dt);
            Ocean.Step(ref Ship, dt, flooding, Heel, Hull);
        }
    }
}
