using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    // A local height field in sea coordinates. The deck, gun sweeps and buoyancy
    // continue to use Ocean.Rise on the authority. No GPU readback or network state.
    internal sealed class SurfaceWaves
    {
        const int Size = 512;
        const float Cell = .25f, Tick = 1f / 30; // metres, seconds
        const float WaveSpeed = 2.85f; // m/s, Courant number 0.38 on this grid
        readonly Material sea;
        readonly ComputeShader solver;
        readonly Vector4[] hulls = new Vector4[1 + PatrolBrig.Count];
        readonly Vector4[] loads = new Vector4[1 + PatrolBrig.Count];
        readonly Vector4[] strikes = new Vector4[16];
        RenderTexture field, next, wind;
        int count;
        float last = -1;
        Vector2 centre;

        internal SurfaceWaves(Material material)
        {
            sea = material;
            sea.SetTexture("_Wash", Texture2D.blackTexture);
            sea.SetTexture("_Wind", Texture2D.blackTexture);
            if (!SystemInfo.supportsComputeShaders ||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;
            solver = Object.Instantiate(Resources.Load<ComputeShader>("SurfaceWaves"));
            field = Buffer();
            next = Buffer();
            wind = Buffer(true);
            int kernel = solver.FindKernel("Wind");
            solver.SetTexture(kernel, "_Next", wind);
            solver.Dispatch(kernel, Size / 8, Size / 8, 1);
            wind.GenerateMips();
            sea.SetTexture("_Wind", wind);
            solver.SetFloat("_Step", Tick);
            solver.SetFloat("_Cell", Cell);
            solver.SetFloat("_Acceleration", WaveSpeed * WaveSpeed / (Cell * Cell));
        }

        static RenderTexture Buffer(bool tile = false)
        {
            var map = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                enableRandomWrite = true, useMipMap = tile, autoGenerateMips = false,
                wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = tile ? FilterMode.Trilinear : FilterMode.Bilinear, name = tile ? "Wind ripples" : "Local waves"
            };
            map.Create();
            return map;
        }

        internal void Strike(Vector3 point, float impulse)
        {
            if (count < strikes.Length)
                strikes[count++] = new Vector4(point.x, point.z, impulse, 0);
        }

        void Hull(int i, Vector3 origin, Quaternion rotation, float speed, float wet, float time)
        {
            Vector3 forward = rotation * Vector3.forward;
            Vector3 bow = origin + rotation * new Vector3(0, Ocean.Level, 7);
            float dip = Ocean.Level + Ocean.Rise(bow, time) - bow.y;
            hulls[i] = new Vector4(origin.x, origin.z, forward.x, forward.z);
            loads[i] = new Vector4(speed / Sailing.FullSpeed, wet,
                Mathf.Clamp01(.65f + dip * .85f), i == 0 ? 1 : 1.08f);
        }

        internal void Advance(Ocean.Frame frame, Sailing.State ship, PatrolBrig[] brigs)
        {
            if (!solver) return;
            var focus = new Vector2(Mathf.Round(frame.Origin.x / Cell), Mathf.Round(frame.Origin.z / Cell)) * Cell;
            float now = frame.Time;
            // Don't draw a line across a respawn, reconnect or discontinuity.
            if (last < 0 || now < last || now - last > .25f || (focus - centre).sqrMagnitude > 16)
            {
                var previous = RenderTexture.active;
                RenderTexture.active = field;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = previous;
                centre = focus;
                last = now;
                count = 0;
            }
            Hull(0, frame.Origin, frame.Rotation, ship.Speed, Mathf.Clamp01(1 - 3 * ship.Foundering), now);
            for (int i = 0; i < brigs.Length; i++)
            {
                ref var brig = ref brigs[i];
                var pose = brig.At(now);
                Hull(i + 1, pose.position, pose.rotation, brig.Afloat(now) ? brig.Speed : 0,
                    Mathf.Clamp01(1 - (now - brig.FounderedAt) / 3), now);
            }
            solver.SetVectorArray("_Hulls", hulls);
            solver.SetVectorArray("_Loads", loads);
            if (count > 0) solver.SetVectorArray("_Strikes", strikes);
            while (now - last >= Tick)
            {
                Vector2 shift = (focus - centre) / Cell;
                solver.SetVector("_Grid", new Vector4(focus.x, focus.y, shift.x, shift.y));
                solver.SetInt("_Hits", count);
                solver.SetTexture(0, "_Old", field);
                solver.SetTexture(0, "_Next", next);
                solver.Dispatch(0, Size / 8, Size / 8, 1);
                (field, next) = (next, field);
                last += Tick;
                centre = focus;
                count = 0;
            }
            sea.SetTexture("_Wash", field);
            sea.SetVector("_Patch", new Vector4(centre.x, centre.y, 1f / (Cell * Size), 1f / Size));
        }

        internal void Dispose()
        {
            Object.Destroy(field);
            Object.Destroy(next);
            Object.Destroy(wind);
            Object.Destroy(solver);
        }
    }
}
