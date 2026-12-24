using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Flooding is evaluated at sea time, including during flight prediction.
    internal struct PatrolBrig : INetworkSerializeByMemcpy
    {
        internal const int Count = 6;
        internal const float SinkSeconds = 9, ResetSeconds = SinkSeconds + 4;
        const float HighLeak = .005f, LowLeak = .018f; // fractions of capacity per second
        internal struct Mark
        {
            public Vector3 Point, Normal;
        }
        // Each sail keeps its own four wound locations. Packed
        // panel and UV travel in snapshots so late joiners can cut the same holes.
        internal struct Sail : INetworkSerializeByMemcpy
        {
            uint first, second, third, fourth;
            internal int Hits => fourth != 0 ? 4 : third != 0 ? 3 : second != 0 ? 2 : first != 0 ? 1 : 0;
            internal int Health => 100 - 25 * Hits;
            internal uint Wound(int i) => i switch { 0 => first, 1 => second, 2 => third, _ => fourth };
            internal bool Matches(Sail other) => first == other.first && second == other.second &&
                third == other.third && fourth == other.fourth;

            internal void Tear(int panel, Vector2 uv)
            {
                uint wound = (uint)((panel + 1) << 16 | Mathf.RoundToInt(uv.x * 255) << 8 | Mathf.RoundToInt(uv.y * 255));
                switch (Hits)
                {
                    case 0: first = wound; break;
                    case 1: second = wound; break;
                    case 2: third = wound; break;
                    case 3: fourth = wound; break;
                }
            }
        }

        internal Sail Jib, Fore, ForeTop, Aft, MainTop, Bundle;
        internal Sail Cloth(int panel) => panel switch {
            0 => Jib, 1 => Fore, 2 => ForeTop, 3 => Aft, 4 => MainTop, 5 => Bundle,
            _ => throw new System.ArgumentOutOfRangeException(nameof(panel))
        };
        // Four working sails per ship. A bundled spritsail contributes no drive.
        internal float SpeedScale => 1 - .046875f * (Jib.Hits + Fore.Hits + ForeTop.Hits + Aft.Hits + MainTop.Hits);
        internal int Tier;
        internal void Tear(int panel, Vector2 uv, float time)
        {
            if (!Afloat(time)) return;
            switch (panel)
            {
                case 0: Jib.Tear(panel,uv); break;
                case 1: Fore.Tear(panel,uv); break;
                case 2: ForeTop.Tear(panel,uv); break;
                case 3: Aft.Tear(panel,uv); break;
                case 4: MainTop.Tear(panel,uv); break;
                case 5: Bundle.Tear(panel,uv); break;
            }
        }

        internal FixedList128Bytes<Mark> Scars;
        internal int Health, Generation;
        internal float LastHit, Flow, WaterAtHit, Heel, Trim;
        internal static PatrolBrig Fresh(int generation = 0) => new() { Health = 100, Generation = generation };
        internal static Vector3 Anchor(int index) => new((index%2 == 0 ? -1 : 1) * (38 + 52 * (index/2)), 0, 0);
        internal float Water(float time) => Mathf.Clamp01(WaterAtHit + Flow * Mathf.Max(0, time - LastHit));
        internal float FounderedAt => Health <= 0 ? LastHit :
            Flow > 0 ? LastHit + (1 - WaterAtHit) / Flow : float.PositiveInfinity;
        internal bool Afloat(float time) => time < FounderedAt;
        internal bool Visible(float time) => time < FounderedAt + SinkSeconds;

        internal void Hit(Mark hit, float time, bool leaveScar = true)
        {
            if (!Afloat(time)) return;
            float water = Water(time);
            bool hull = hit.Point.y <= 1.55f;
            Health = Mathf.Max(0, Health - (hull ? 20 : 10));
            WaterAtHit = water;
            LastHit = time;
            if (hull)
            {
                float low = Mathf.InverseLerp(.2f, -1.15f, hit.Point.y);
                Flow += Mathf.Lerp(HighLeak, LowLeak, low);
                Heel = Mathf.Clamp(Heel - hit.Point.x * .72f, -9, 9);
                Trim = Mathf.Clamp(Trim + hit.Point.z * .23f, -5, 5);
            }
            if (!leaveScar) return;
            if (Scars.Length == Scars.Capacity) Scars.RemoveAt(0);
            Scars.Add(hit);
        }

        // Replicate the latest sea-space motion. Look back over the last shot tick
        // or extrapolate a short lead for the sight and hired guns.
        internal Vector2 Position;
        internal float Heading, Speed, TurnRate, SampleTime;
        // The pilot supplies a signed turn rate, already replicated with speed.
        // Normalize by the same speed-dependent limit used to steer this ship.
        internal float Helm => Speed > .01f ? Mathf.Clamp(TurnRate / PatrolPilot.TurnLimit(Speed), -1, 1) : 0;
        internal static Vector2 Forward(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        internal Vector3 Centre(float time)
        {
            float dt = Mathf.Min(time, FounderedAt) - SampleTime;
            var p = Position + Forward(Heading + .5f * TurnRate * dt) * (Speed * dt);
            return new Vector3(p.x, 0, p.y);
        }

        internal Pose At(float time)
        {
            Vector3 centre = Centre(time);
            float heading = Heading + TurnRate * (Mathf.Min(time, FounderedAt) - SampleTime);
            var yaw = Quaternion.Euler(0, heading, 0);
            var wave = Ocean.Surface(centre, yaw * Vector3.forward * 7, yaw * Vector3.right * 2.4f, time);
            float water = Water(time);
            float sink = Mathf.Clamp01((time - FounderedAt) / SinkSeconds);
            float drop = 1.48f * water + 33 * sink * sink;
            float kick = Mathf.Max(0, time - LastHit);
            float roll = Heel * (water + Mathf.Sin(kick * 10) * Mathf.Exp(-kick * 3) * .58f);
            float list = Mathf.SmoothStep(0, 1, sink);
            var rotation = Quaternion.Euler(wave.y + Trim * water + 23 * list, heading,
                wave.z + roll + (Heel < 0 ? -38 : 38) * list);
            return new Pose(centre + Vector3.up * (wave.x - drop + (Tier == 2 ? .28f : Tier == 1 ? .04f : -.12f)), rotation);
        }
    }
}
