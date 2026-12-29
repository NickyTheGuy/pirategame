using System.Runtime.CompilerServices;
using Unity.Burst;
using UnityEngine;

[assembly: InternalsVisibleTo("Assembly-CSharp")]

namespace PirateGame
{
    // The same five wind bands feed buoyancy, the gun solver and the
    // surface shader. Keep the kernel independent of mutable voyage state.
    [BurstCompile]
    internal static class WindWaves
    {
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

        // The four long swells are evaluated by the caller. Keep their
        // original trig and evaluate the short waves in strict order so
        // a shot just grazing a crest meets the same side of the surface.
        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        internal static float Height(float x,float z,float time,float y,float chop,float floor)
        {
            float h = 0;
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
                if (i==2 && floor>float.NegativeInfinity)
                {
                    // Gradient components are bounded by 1. The fade
                    // weights give mean absolute offset <= .5 per axis,
                    // hence |n|<=1. The final two bands add at most
                    // .323 + .067 m either way. Bound the convex crest
                    // function at both ends with room for roundoff.
                    float top=h+.63f*h*h-.031f+.4f*(Mathf.Abs(1+1.26f*h)+.252f);
                    if(y+chop*top+.0001f<floor) return float.NegativeInfinity;
                }
                // Long waves bend the following, shorter wave fronts.
                x += 1.21f * layer;
                z -= .86f * layer;
            }
            // Steepen only the combined crest and offset the mean rise.
            y += chop * (h + .63f * h * h - .031f);
            return y;
        }
    }
}
