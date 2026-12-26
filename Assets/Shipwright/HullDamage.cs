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
        // Metres. Scale the original 296 mm breach to the shot at launch.
        internal const float StandardShot = .1075f, SmallRadius = .148f, LargeRadius = .286f;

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
            internal int Index, Section, Hits, Changed;
            internal bool Open;
            internal float X, Y, Z, Nx, Ny, Nz;
            internal bool Patched;
            internal float Fill;
            internal float Radius;
            internal RoundBreach Breach;
            internal Hole Root => Breach.Centre;
            internal float Depth; // metres from the centre to the surface, positive underwater
        }

        // A voyage never reuses a cut's index, even after the plank has been patched.
        internal readonly List<Hole> Cuts = new();
        internal int Revision { get; private set; }

        internal readonly List<Hole>[] Openings = new List<Hole>[Count];

        // Reliable batches contain the authority's root index, even when a hit
        // joins two existing groups. Never repeat penetration tests on a client.
        internal void ReceiveCut(Hole cut, int root)
        {
            if (cut.Index == Cuts.Count) Cuts.Add(cut);
            else Cuts[cut.Index] = cut;
            cut.Breach = root == cut.Index ? new RoundBreach() : Cuts[root].Breach;
            cut.Breach.Parts.Add(cut);
            Revision++;
        }

        internal void FinishCuts()
        {
            foreach (var list in Openings) list.Clear();
            foreach (var part in Cuts)
            {
                if (part != part.Root) continue;
                part.Breach.Measure();
                if (part.Open) Openings[part.Section].Add(part);
            }
            // Wave sampling skips sections with no openings. Clear their
            // previous flow as soon as the reliable repair arrives.
            for (int i=0; i<Count; i++)
                if (Openings[i].Count == 0) Sections[i].Wet = Sections[i].Fill = 0;
        }

        public struct Section
        {
            public byte Health;
            public bool Patched;
            public float Progress;
            internal int RepairIndex;
            public ulong Worker;
            public int Holes;
            public float Wet, Fill; // summed submerged area in whole holes, and maximum height fraction
            public const float SingleRadius = SmallRadius;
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
            float normalPower = 0, float aboveSea = 0, float nx = 0, float ny = 0, float nz = 0,
            float shotRadius = StandardShot)
        {
            if (!(Math.Abs(x) <= 3 && z >= -10.5f && z <= 8.5f)) return false;
            return Strike(id,Zone(x,z),x,z,strength,y,normalPower,aboveSea,nx,ny,nz,shotRadius);
        }

        // Enemy hulls use the same sections but their own deck-space dimensions.
        internal bool Strike(ulong id, int index, float x, float z, int strength, float y,
            float normalPower, float aboveSea, float nx, float ny, float nz, float shotRadius)
        {
            if (Lost || strength <= 0 || !impacts.Add(id)) return false;
            ref var s = ref Sections[index];
            Stop(ref s);
            s.Health = (byte)Math.Max(0, s.Health - strength);
            bool penetrates = s.Health <= BreachAt || (aboveSea <= WaterlineBand && normalPower >= .75f);
            StrikePlank(new Hole { Section=index, X=x, Y=y, Z=z, Nx=nx, Ny=ny, Nz=nz,
                Depth=Waterline-y, Hits=1, Radius=SmallRadius*shotRadius/StandardShot }, penetrates);
            return true;
        }

        // Keep each footprint for mesh cutting and aiming. One representative
        // owns flooding, progress and the material cost for the whole opening.
        void StrikePlank(Hole hit, bool penetrates)
        {
            RoundBreach joined = null;
            Hole contained = null;
            foreach (var prior in Cuts)
            {
                if (!RoundBreach.Touch(prior,hit,out float distance)) continue;
                if (distance + hit.Radius <= prior.Radius + .00001f) contained ??= prior;
                var group = prior.Breach;
                if (group == joined) continue;
                var centre = group.Centre;
                if (centre.Open)
                {
                    penetrates = true;
                    if (Sections[centre.Section].RepairIndex == centre.Index) Stop(ref Sections[centre.Section]);
                    Openings[centre.Section].Remove(centre);
                    Measure(centre.Section);
                }
                if (joined == null) joined = group;
                else foreach (var part in group.Parts)
                {
                    part.Breach = joined;
                    joined.Parts.Add(part);
                }
            }
            joined ??= new RoundBreach();
            if (contained == null)
            {
                hit.Index = Cuts.Count;
                hit.Breach = joined;
                Cuts.Add(hit);
                joined.Parts.Add(hit);
            }
            else contained.Hits++;

            // The earliest cut is always sent first, including to late joiners.
            joined.Parts.Sort((a,b) => a.Index.CompareTo(b.Index));
            joined.Measure();
            int revision = ++Revision;
            foreach (var part in joined.Parts)
            {
                part.Changed = revision;
                if (!penetrates) continue;
                part.Open = true;
                part.Patched = false;
                Sections[part.Section].Patched = false;
            }
            if (!penetrates) return;
            var root = joined.Centre;
            Openings[root.Section].Add(root);
            Measure(root.Section);
        }

        internal void Measure(int index)
        {
            ref var section = ref Sections[index];
            section.Wet = section.Fill = 0;
            section.Holes = Openings[index].Count;
            section.Height = section.Holes == 0 ? 0 : Openings[index][0].Breach.Lowest.Y;
            foreach (var hole in Openings[index])
            {
                var lowest = hole.Breach.Lowest;
                section.Height = Math.Min(section.Height, lowest.Y);
                section.Wet += hole.Breach.Submerged(hole.Depth);
                foreach (var part in hole.Breach.Parts)
                {
                    float depth = hole.Depth + hole.Y - part.Y;
                    part.Fill = Math.Max(0, Math.Min(1, .5f + depth / (2 * part.Radius)));
                    section.Fill = Math.Max(section.Fill, part.Fill);
                }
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
            section.RepairIndex = -1;
        }

        public float Stroke(ulong sailor) => strokes.TryGetValue(sailor, out var v) ? v : 0;

        internal static bool CanReach(Hole cut, float x, float y, float z)
        {
            if (!cut.Open || Math.Abs(y - Floor) > .01f) return false;
            float dx = cut.X-x, dy = cut.Y-(y+1.65f), dz = cut.Z-z;
            return dx*dx + dy*dy + dz*dz <= 2.5f*2.5f;
        }

        // Player and hired hands work in sequence on the authority. Check the live
        // chest on every stroke, including when another patch just took the last plank.
        internal void Work(Inventory stores, ulong sailor, float x, float y, float z, byte input, float dt, int aimed = 0)
        {
            if ((input & Repair) != 0 && stores.SupplyCount(Item.Planks)==0)
                input &= unchecked((byte)~Repair);
            if (Work(sailor,x,y,z,input,dt,aimed)) stores.SpendSupply(Item.Planks);
        }

        // Call once per sailor per tick, including idle input. True only on a completed patch.
        public bool Work(ulong sailor, float x, float y, float z, byte input, float dt, int aimed = 0)
        {
            if (sailor == 0 || Lost) return false;
            int target = -1;
            Hole chosen = null;
            if ((input & Repair) != 0)
            {
                if (aimed == 0)
                {
                    target = WithinReach(x, y, z);
                    if (target >= 0)
                        foreach (var hole in Openings[target])
                            if (chosen == null || hole.Breach.Lowest.Y < chosen.Breach.Lowest.Y) chosen = hole;
                }
                else if (aimed > 0 && aimed <= Cuts.Count)
                {
                    var hole = Cuts[aimed - 1];
                    if (CanReach(hole, x, y, z))
                    {
                        chosen = hole.Root;
                        target = chosen.Section;
                    }
                }
            }
            for (int i = 0; i < Count; i++)
                if (Sections[i].Worker == sailor && (chosen == null || Sections[i].RepairIndex != chosen.Index))
                    Stop(ref Sections[i]);

            if (chosen != null)
            {
                strokes.Remove(sailor);
                ref var s = ref Sections[target];
                if (s.Worker != 0 && s.Worker != sailor) return false;
                s.Worker = sailor;
                s.RepairIndex = chosen.Index;
                s.Progress += dt / PatchSeconds;
                if (s.Progress >= .99999f)
                {
                    int revision = ++Revision;
                    foreach (var part in chosen.Breach.Parts)
                    {
                        part.Open = false;
                        part.Patched = true;
                        part.Fill = 0;
                        part.Changed = revision;
                    }
                    Openings[target].Remove(chosen);
                    Measure(target);
                    s.Patched = !s.CanPatch;
                    Stop(ref s);
                    return true;
                }
                return false;
            }

            if ((input & Bail) == 0 || (input & Repair) != 0 || Math.Abs(y - Floor) > .01f || Water <= 0)
            {
                strokes.Remove(sailor);
                return false;
            }
            float stroke = Stroke(sailor) + dt / StrokeSeconds;
            if (stroke >= 1)
            {
                Water = Math.Max(0, Water - StrokeVolume);
                stroke -= 1;
            }
            strokes[sailor] = Water == 0 ? 0 : stroke;
            return false;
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
