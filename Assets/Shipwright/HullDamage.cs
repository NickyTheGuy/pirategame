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
        const float PerHole = 1.25f;
        public const float Waterline = -1.4f, WaterlineBand = .35f;
        // Same vertical radii as the timber cutter, scaled for the repair station.
        internal const float SmallRadius = .148f, LargeRadius = .286f, StationScale = .84f;

        // Area of an elliptical segment below the wave, as a fraction of the opening.
        internal static float SubmergedArea(float fill)
        {
            if (fill <= 0) return 0;
            if (fill >= 1) return 1;
            double h = 2.0 * fill - 1;
            return (float)((Math.Acos(-h) + h * Math.Sqrt(1 - h * h)) / Math.PI);
        }

        internal sealed class Hole
        {
            internal float X, Y, Z;
            internal float Depth; // metres from the centre to the surface, positive underwater
        }

        // Full locations stay on the authority. The station displays the lowest opening.
        internal readonly List<Hole>[] Openings = new List<Hole>[Count];

        public struct Section
        {
            public byte Health;
            public bool Patched;
            public float Progress;
            public ulong Worker;
            public int Holes;
            public float Wet, Fill; // summed submerged area in whole holes, and maximum height fraction
            public float Radius => StationScale * (Holes > 1 ? LargeRadius : SmallRadius);
            public float Height;
            public bool CanPatch => Holes > 0;
            public bool Leaking => Wet > 0;
            public float Flow => Wet * PerHole;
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
                foreach (var section in Sections) leaks += section.Holes;
                return leaks;
            }
        }
        // Signed full-flood roll in degrees. Actual list eases out with bailing.
        public float Heel
        {
            get
            {
                int bias = 0;
                for (int i = 0; i < Count; i++) bias += Side(i) * (Sections[i].Health - MaxHealth);
                return Math.Max(-4, Math.Min(4, bias * .04f));
            }
        }
        public bool Lost => Water >= Capacity;

        readonly HashSet<ulong> impacts = new();
        readonly Dictionary<ulong, float> strokes = new();

        public HullDamage()
        {
            for (int i = 0; i < Count; ++i)
            {
                Sections[i].Health = MaxHealth;
                Openings[i] = new List<Hole>();
            }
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
        public bool Hit(ulong id, float x, float z, int strength, float y = -1.59f,
            float normalPower = 0, float aboveSea = 0)
        {
            if (Lost || strength <= 0 || !(Math.Abs(x) <= 3 && z >= -10.5f && z <= 8.5f)
                || !impacts.Add(id)) return false;
            int index = Zone(x, z);
            ref var s = ref Sections[index];
            Stop(ref s);
            s.Health = (byte)Math.Max(0, s.Health - strength);
            // Square hits near the surface can punch straight through sound planks.
            if (!s.CanPatch) s.Height = y;
            if (s.Health <= BreachAt || (aboveSea <= WaterlineBand && normalPower >= .75f))
            {
                Openings[index].Add(new Hole { X = x, Y = y, Z = z, Depth = Waterline - y });
                s.Height = Math.Min(s.Height, y);
                s.Patched = false;
                s.Holes++;
                Measure(index);
            }
            return true;
        }

        internal void Measure(int index)
        {
            ref var section = ref Sections[index];
            section.Wet = section.Fill = 0;
            foreach (var hole in Openings[index])
            {
                float fill = Math.Max(0, Math.Min(1, .5f + hole.Depth / (2 * section.Radius)));
                section.Wet += SubmergedArea(fill);
                section.Fill = Math.Max(section.Fill, fill);
            }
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

            if (target >= 0 && Sections[target].CanPatch)
            {
                strokes.Remove(sailor);
                ref var s = ref Sections[target];
                if (s.Worker != 0 && s.Worker != sailor) return;
                s.Worker = sailor;
                s.Progress += dt / PatchSeconds;
                if (s.Progress >= .99999f)
                {
                    var holes = Openings[target];
                    int lowest = 0;
                    for (int i = 1; i < holes.Count; i++)
                        if (holes[i].Y < holes[lowest].Y) lowest = i;
                    holes.RemoveAt(lowest);
                    s.Holes--;
                    Measure(target);
                    s.Patched = !s.CanPatch;
                    if (s.CanPatch)
                    {
                        s.Height = holes[0].Y;
                        for (int i = 1; i < holes.Count; i++) s.Height = Math.Min(s.Height, holes[i].Y);
                    }
                    Stop(ref s);
                }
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

        public float Inflow
        {
            get
            {
                float rate = 0;
                foreach (var s in Sections) rate += s.Flow;
                return rate;
            }
        }

        public void Step(float dt)
        {
            if (Lost) return;
            Water = Math.Min(Capacity, Water + dt * Inflow);
        }
    }
}
