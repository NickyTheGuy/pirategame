using UnityEngine;

namespace PirateGame
{
    // The simulation and ocean vertices share these travelling waves.
    internal static class Ocean
    {
        internal const float Level = Shipwright.HullDamage.Waterline;

        internal static float Handling(float flooding) => 1 - .25f * Mathf.InverseLerp(.5f, 1, flooding);

        internal static void Flood(Shipwright.HullDamage hull, Pose pose, float time, float dt)
        {
            SampleHoles(hull, pose, time);
            hull.Step(dt);
        }

        internal static void SampleHoles(Shipwright.HullDamage hull, Pose pose, float time)
        {
            for (int i = 0; i < hull.Sections.Length; i++)
            {
                if (!hull.Sections[i].CanPatch) continue;
                foreach (var hole in hull.Openings[i])
                {
                    var p = pose.position + pose.rotation * new Vector3(hole.X, hole.Y, hole.Z);
                    hole.Depth = Level + Rise(p, time) - p.y;
                }
                hull.Measure(i);
            }
        }

        // The hull averages out short chop. Only the original four swells
        // drive deck motion. Shot contacts and spray see every wave.
        // X/Z wave number (rad/m), angular frequency (rad/s), amplitude (m).
        internal static readonly Vector4[] Waves =
        {
            new(.057f, .116f, 1.13f, 1.32f),
            new(-.16f, .082f, 1.33f, .62f),
            new(.25f, -.102f, 1.63f, .31f),
            new(-.29f, -.34f, 2.1f, .14f)
        };

        // Wind bands in sea space. XY is the oriented noise frequency (cells/m),
        // Z the drift (cells/s), W the vertical scale (m). Match Seascape.Vert.
        internal static readonly Vector4[] Wind =
        {
            new(.073f, .064f, .44f, .59f),
            new(.033f, .198f, .65f, .71f),
            new(.225f, .316f, .89f, .46f),
            new(-.291f, .669f, 1.21f, .235f),
            new(.397f, 1.15f, 1.56f, .112f)
        };

        // Match SeaNoise.hlsl so shot contacts follow the visible wind crests.
        static float Gradient(int x, int z, float dx, float dz, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 0x8da6b343u ^ (uint)z * 0xd8163841u ^ seed;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return ((h & 65535) / 32768f - 1) * dx + ((h >> 16) / 32768f - 1) * dz;
            }
        }

        static float Perlin(float x, float z, uint seed)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
            x -= i;
            z -= j;
            static float Fade(float f) => f*f*f*(f*(f*6-15)+10);
            float u = Fade(x);
            float a = Mathf.LerpUnclamped(Gradient(i,j,x,z,seed), Gradient(i+1,j,x-1,z,seed), u);
            float b = Mathf.LerpUnclamped(Gradient(i,j+1,x,z-1,seed), Gradient(i+1,j+1,x-1,z-1,seed), u);
            return Mathf.LerpUnclamped(a, b, Fade(z));
        }

        internal static float Rise(Vector3 point, float time) => Height(point, time, true);

        static float Height(Vector3 point, float time, bool wind)
        {
            float y = 0;
            foreach (var wave in Waves)
                y += wave.w * Mathf.Sin(wave.x * point.x + wave.y * point.z + wave.z * time);
            if (wind)
            {
                float x = point.x, z = point.z, h = 0;
                for (int i = 0; i < Wind.Length; i++)
                {
                    var band = Wind[i];
                    float u = x * band.x + z * band.y + time * band.z + 3.73f * i;
                    float v = (z * band.x - x * band.y) * .58f + 8.13f * i + .49f;
                    float n = Perlin(u, v, unchecked((uint)(i+1) * 0x9e3779b9u));
                    // Separate the long undulation, steep backs, wind ribs,
                    // pinched lips and flattened capillaries. Match WindProfile.
                    float layer = band.w * (i switch
                    {
                        1 => n + .64f*(n*n - .041f),
                        2 => n*(.76f + 2.1f*n*n),
                        3 => .7f*n + .83f*(Mathf.Sqrt(n*n+.009f) - .196f),
                        4 => n/(.69f + Mathf.Abs(n)),
                        _ => n
                    });
                    h += layer;
                    // Long waves bend the following, shorter wave fronts.
                    x += 1.21f * layer;
                    z -= .86f * layer;
                }
                // Steepen only the combined crest and offset the mean rise.
                y += h + .63f * h * h - .031f;
            }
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
        internal static void Step(ref Sailing.State ship, float dt, float flooding = 0, float heel = 0,PirateHull hull=null)
        {
            ship.Seconds += dt;
            var yaw = Quaternion.Euler(0, ship.Heading, 0);
            var centre = new Vector3(ship.Position.x, 0, ship.Position.y);
            var fore = yaw * Vector3.forward * (hull==null ? 7 : hull.length*.34f);
            var side = yaw * Vector3.right * (hull==null ? 2.4f : hull.beam*.39f);
            var target = Surface(centre, fore, side, ship.Seconds);
            // Feed lost buoyancy into the same damped hull response. Bailing restores draft.
            target.x -= 1.45f * flooding + 22 * ship.Foundering * ship.Foundering;
            target.y += 19 * ship.Foundering;
            target.z += heel * flooding + 32 * ship.Foundering;
            ship.Response += ((target - ship.Motion) * 54 - ship.Response * 9) * dt;
            ship.Motion += ship.Response * dt;
        }

        internal static Vector3 Surface(Vector3 centre, Vector3 fore, Vector3 side, float t)
        {
            float Swell(Vector3 p) => Height(p, t, false);
            float bow = Swell(centre + fore), stern = Swell(centre - fore);
            float port = Swell(centre - side), starboard = Swell(centre + side);
            float height = (bow + stern + port + starboard + Swell(centre) * 2) / 6;
            float pitch = Mathf.Atan((stern - bow) / (2*fore.magnitude)) * Mathf.Rad2Deg;
            float roll = Mathf.Atan((starboard - port) / (2*side.magnitude)) * Mathf.Rad2Deg;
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
