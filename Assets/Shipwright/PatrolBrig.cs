using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Only the authority advances the hull. Clients use its latest sample for the ship pose.
    internal struct PatrolBrig : INetworkSerializeByMemcpy
    {
        internal const int Count = 6;
        internal const float SinkSeconds = 9, ResetSeconds = SinkSeconds + 4;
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
        // Commissioned ships group their canvas by mast. The classic brigantine
        // replaces the main topsail with a jib and has a bundled spritsail.
        internal bool WorkingSail(int panel) => panel is 1 or 3 ||
            Plan==null && (panel==2 || panel==(HullIndex==2 ? 0 : 4));
        internal bool SailsDown
        {
            get
            {
                for(int p=0;p<5;p++)
                    if(WorkingSail(p) && Cloth(p).Health>0) return false;
                return true;
            }
        }
        internal float SpeedScale => 1 - .046875f * (Jib.Hits + Fore.Hits + ForeTop.Hits + Aft.Hits + MainTop.Hits);
        // The collision hull is zero-based. ShipTier is the 1–9 commission
        // that chooses the uniform and weapons, including on replacements.
        internal int HullIndex;
        internal string Fleet => Spanish ? "Spanish" : "British";
        internal int Grade => (ShipTier-1)/3+1;
        internal int Code=>ShipTier+(Spanish ? 10 : 0);
        internal WarshipPlan Plan=>WarshipPlan.Get(Code);
        internal void Commission(int slot,int code)
        {
            HullIndex=slot/2;
            ShipTier=(byte)(code%10);
            Spanish=code>10;
        }
        internal void SetCloth(int panel,Sail cloth)
        {
            switch (panel)
            {
                case 0: Jib=cloth; break;
                case 1: Fore=cloth; break;
                case 2: ForeTop=cloth; break;
                case 3: Aft=cloth; break;
                case 4: MainTop=cloth; break;
                case 5: Bundle=cloth; break;
            }
        }

        internal FixedList128Bytes<Mark> Scars;
        internal int Health, Generation;
        // Set from the grapple order through cast-off. Fresh ships start secure.
        internal bool Boarded;
        internal byte ShipTier;
        internal bool Spanish;
        internal float LastHit, Flow, WaterLevel, Heel, Trim, FounderedAt;
        internal static PatrolBrig Fresh(int generation = 0) => new()
            { Health = 100, Generation = generation, ShipTier = 1, FounderedAt = float.PositiveInfinity };
        internal static Vector3 Anchor(int index) => new((index%2 == 0 ? -1 : 1) * (38 + 52 * (index/2)), 0, 0);
        internal bool Afloat(float time) => time < FounderedAt;
        internal bool Visible(float time) => time < FounderedAt + SinkSeconds;

        internal void SampleHull(HullDamage hull, float time)
        {
            Health = hull.Integrity;
            Heel = hull.Heel;
            WaterLevel = hull.Water / HullDamage.Capacity;
            Flow = hull.Inflow / HullDamage.Capacity;
            if (hull.Lost && float.IsPositiveInfinity(FounderedAt)) FounderedAt = time;
        }

        internal void Scar(Mark hit, float time)
        {
            LastHit = time;
            Trim = Mathf.Clamp(Trim + hit.Point.z * .23f, -5, 5);
            if (Scars.Length == Scars.Capacity) Scars.RemoveAt(0);
            Scars.Add(hit);
        }

        // Replicate the latest sea-space motion. Look back over the last shot tick
        // or extrapolate a short lead for the sight and hired guns.
        internal Vector2 Position;
        internal float Heading, Speed, TurnRate, SampleTime;
        // The pilot supplies a signed turn rate, already replicated with speed.
        // Normalize by the same speed-dependent limit used to steer this ship.
        internal float Helm
        {
            get
            {
                float handling = Ocean.Handling(WaterLevel);
                return Speed > .01f ? Mathf.Clamp(TurnRate / (PatrolPilot.TurnLimit(Speed / handling) * handling), -1, 1) : 0;
            }
        }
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
            float water = WaterLevel;
            float sink = Mathf.Clamp01((time - FounderedAt) / SinkSeconds);
            float drop = 1.48f * water + 33 * sink * sink;
            float kick = Mathf.Max(0, time - LastHit);
            float roll = Heel * (water + Mathf.Sin(kick * 10) * Mathf.Exp(-kick * 3) * .58f);
            float list = Mathf.SmoothStep(0, 1, sink);
            var rotation = Quaternion.Euler(wave.y + Trim * water + 23 * list, heading,
                wave.z + roll + (Heel < 0 ? -38 : 38) * list);
            float freeboard=Plan?.Rise ?? (HullIndex == 2 ? .28f : HullIndex == 1 ? .04f : -.12f);
            return new Pose(centre + Vector3.up * (wave.x - drop + freeboard), rotation);
        }
    }
}
