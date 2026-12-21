using System;
using System.Collections.Generic;

namespace PirateGame.Shipwright
{
    // One per voyage. All inputs use deck-local metres, and time advances in simulation seconds.
    public sealed class HullDamage
    {
        public const int Count = 6, MaxHealth = 100, BreachAt = 60;
        public const float Capacity = 100, StrokeSeconds = 1.35f;
        public const byte Repair = 4, Bail = 8, Drill = 16;
        public const float Floor = -2.32f;
        public const int DrillDamage = 55;
        const float SmallLeak = 1.25f, LargeLeak = 2.5f;

        public struct Section
        {
            public byte Health;
            public bool Patched;
            public float Progress;
            public ulong Worker;
            public bool Leaking => Health <= BreachAt;
            public float Flow => !Leaking ? 0 : Health <= 20 ? LargeLeak : SmallLeak;
        }

        public readonly Section[] Sections = new Section[Count];
        public float Water { get; private set; }
        internal void ReadWater(float water) => Water = water;
        public float PatchSeconds { get; private set; }
        public int StrokeVolume { get; private set; }
        public int Integrity
        {
            get
            {
                int sum = 0;
                foreach (var section in Sections) sum += section.Health;
                if (sum == 0 || sum == MaxHealth * Count) return sum / Count;
                return Math.Max(1, Math.Min(99, (sum + Count / 2) / Count));
            }
        }
        public int Leaks
        {
            get
            {
                int leaks = 0;
                foreach (var section in Sections) if (section.Leaking) ++leaks;
                return leaks;
            }
        }
        public bool Lost => Water >= Capacity || Integrity == 0;

        readonly HashSet<ulong> impacts = new();
        readonly Dictionary<ulong, float> strokes = new();

        public HullDamage()
        {
            for (int i = 0; i < Count; ++i) Sections[i].Health = MaxHealth;
            Fit(new Refit());
        }

        public void Fit(Refit plan)
        {
            var stats = plan.Totals();
            PatchSeconds = stats.PatchTenths * .1f;
            StrokeVolume = stats.WaterPerStroke;
        }

        // Port and starboard, aft to forward. Keep clear of the interchangeable bay and stores.
        public static int Side(int index) => index < 3 ? -1 : 1;
        public static float Station(int index) => index % 3 == 0 ? -5.12f : index % 3 == 1 ? .08f : 2.18f;
        public static string Label(int index) => (Side(index) < 0 ? "Port" : "Starboard") +
            (index % 3 == 0 ? " aft" : index % 3 == 1 ? " midships" : " forward");
        public static int Zone(float x, float z) => (x < 0 ? 0 : 3) + (z < -2.6f ? 0 : z < .91f ? 1 : 2);
        public static int WithinReach(float x, float y, float z)
        {
            if (!(Math.Abs(y - Floor) <= .01f && Math.Abs(x) >= .43f && Math.Abs(x) <= 2)) return -1;
            int i = Zone(x, z);
            return Math.Abs(z - Station(i)) <= 1.05f ? i : -1;
        }

        // The caller supplies a voyage-unique impact ID after resolving a hit on this ship.
        public bool Hit(ulong id, float x, float z, int strength)
        {
            if (Lost || strength <= 0 || !(Math.Abs(x) <= 3 && z >= -10.5f && z <= 8.5f)
                || !impacts.Add(id)) return false;
            ref var s = ref Sections[Zone(x, z)];
            s = new Section { Health = (byte)Math.Max(0, s.Health - strength) };
            return true;
        }

        public void Release(ulong sailor)
        {
            strokes.Remove(sailor);
            for (int i = 0; i < Count; i++)
                if (Sections[i].Worker == sailor) Stop(ref Sections[i]);
        }

        static void Stop(ref Section section)
        {
            section.Worker = 0;
            section.Progress = 0;
        }

        public float Stroke(ulong sailor) => strokes.TryGetValue(sailor, out var v) ? v : 0;

        // Call once per sailor per tick, including idle input. Only the first worker owns a patch.
        public void Work(ulong sailor, float x, float y, float z, byte input, float dt)
        {
            if (sailor == 0 || Lost) return;
            int target = (input & Repair) != 0 ? WithinReach(x, y, z) : -1;
            for (int i = 0; i < Count; i++)
                if (i != target && Sections[i].Worker == sailor) Stop(ref Sections[i]);

            if (target >= 0 && Sections[target].Health < MaxHealth)
            {
                strokes.Remove(sailor);
                ref var s = ref Sections[target];
                if (s.Worker != 0 && s.Worker != sailor) return;
                s.Worker = sailor;
                s.Progress += dt / PatchSeconds;
                if (s.Progress >= .99999f)
                    s = new Section { Health = MaxHealth, Patched = true };
                return;
            }

            if ((input & Bail) == 0 || (input & Repair) != 0 || Math.Abs(y - Floor) > .01f || Water <= 0)
            {
                strokes.Remove(sailor);
                return;
            }
            float stroke = Stroke(sailor) + dt / StrokeSeconds;
            if (stroke >= 1)
            {
                Water = Math.Max(0, Water - StrokeVolume);
                stroke -= 1;
            }
            strokes[sailor] = Water == 0 ? 0 : stroke;
        }

        public void Step(float dt)
        {
            if (Lost) return;
            float rate = 0;
            foreach (var s in Sections) rate += s.Flow;
            Water = Math.Min(Capacity, Water + dt * rate);
        }
    }
}
