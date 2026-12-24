using UnityEngine;

namespace PirateGame
{
    // The simulation and ocean vertices share these travelling waves.
    internal static class Ocean
    {
        internal const float Level = -1.4f;
        // X/Z wave number (rad/m), angular frequency (rad/s), amplitude (m).
        internal static readonly Vector4[] Waves =
        {
            new(.057f, .116f, 1.13f, 1.32f),
            new(-.16f, .082f, 1.33f, .62f),
            new(.25f, -.102f, 1.63f, .31f),
            new(-.29f, -.34f, 2.1f, .14f)
        };

        internal static float Rise(Vector3 point, float time)
        {
            float y = 0;
            foreach (var wave in Waves)
                y += wave.w * Mathf.Sin(wave.x * point.x + wave.y * point.z + wave.z * time);
            return y;
        }

        // Spatial gradient and vertical speed of the same waves used by Rise.
        // The sign of the time derivative matters on a rising face.
        internal static Vector3 Normal(Vector3 point, float time, out float riseSpeed)
        {
            // Evaluate only at a prospective skip. Sample the authoritative
            // surface directly so changes to the wave profile need no duplicate formula.
            const float radius = .01f, dt = .003f;
            float Slope(Vector3 offset) =>
                (Rise(point + offset, time) - Rise(point - offset, time)) / (2 * radius);
            riseSpeed = (Rise(point, time + dt) - Rise(point, time - dt)) / (2 * dt);
            return new Vector3(-Slope(Vector3.right * radius), 1, -Slope(Vector3.forward * radius)).normalized;
        }

        // Sample the waterline across the hull. Displacement lags the surface,
        // so the bow can come clear of a crest before settling into the trough.
        internal static void Step(ref Sailing.State ship, float dt, float flooding = 0)
        {
            ship.Seconds += dt;
            var yaw = Quaternion.Euler(0, ship.Heading, 0);
            var centre = new Vector3(ship.Position.x, 0, ship.Position.y);
            var fore = yaw * Vector3.forward * 7;
            var side = yaw * Vector3.right * 2.4f;
            var target = Surface(centre, fore, side, ship.Seconds);
            // Feed lost buoyancy into the same damped hull response. Bailing restores draft.
            target.x -= 1.45f * flooding + 22 * ship.Foundering * ship.Foundering;
            target.y += 19 * ship.Foundering;
            target.z += 32 * ship.Foundering;
            ship.Response += ((target - ship.Motion) * 54 - ship.Response * 9) * dt;
            ship.Motion += ship.Response * dt;
        }

        internal static Vector3 Surface(Vector3 centre, Vector3 fore, Vector3 side, float t)
        {
            float bow = Rise(centre + fore, t), stern = Rise(centre - fore, t);
            float port = Rise(centre - side, t), starboard = Rise(centre + side, t);
            float height = (bow + stern + port + starboard + Rise(centre, t) * 2) / 6;
            float pitch = Mathf.Atan((stern - bow) / 14) * Mathf.Rad2Deg;
            float roll = Mathf.Atan((starboard - port) / 4.8f) * Mathf.Rad2Deg;
            return new Vector3(height, pitch, roll * .76f);
        }

        internal readonly struct Frame
        {
            internal readonly Vector3 Origin;
            internal readonly Quaternion Rotation;
            internal readonly float Time;
            internal readonly Vector3 Velocity, Spin;

            internal Frame(Sailing.State ship)
            {
                Time = ship.Seconds;
                Origin = new Vector3(ship.Position.x, ship.Motion.x, ship.Position.y);
                var yaw = Quaternion.Euler(0, ship.Heading, 0);
                var pitch = Quaternion.Euler(ship.Motion.y, 0, 0);
                Rotation = yaw * pitch * Quaternion.Euler(0, 0, ship.Motion.z);
                Velocity = yaw * Vector3.forward * ship.Speed + Vector3.up * ship.Response.x
                    + new Vector3(ship.Slide.x, 0, ship.Slide.y);
                Spin = Mathf.Deg2Rad * (Vector3.up * ship.TurnRate + yaw * Vector3.right * ship.Response.y
                    + yaw * pitch * Vector3.forward * ship.Response.z);
            }

            internal Vector3 ToDeck(Vector3 world) => Quaternion.Inverse(Rotation) * (world - Origin);
            internal Vector3 ToWorld(Vector3 deck) => Origin + Rotation * deck;
            internal Vector3 AtMuzzle(Vector3 deck) => Velocity + Vector3.Cross(Spin, Rotation * deck);
            internal Vector3 Float(Vector3 anchor) => anchor + Vector3.up * Rise(anchor, Time);
        }
    }
}
