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
        // A strong hit square to the planks, within the narrow band
        // around the actual wave. Scale both radii for three times the area.
        internal const float CriticalBand = .35f, CriticalPower = .82f;
        internal const int CriticalPlanks = 3;
        // Six rolling guns span 2.25 seconds. Allow a little extra flight time.
        internal const float VolleySeconds = 2.5f;
        readonly float?[] lastBall = new float?[Count];
        static readonly float CriticalScale = (float)Math.Sqrt(CriticalPlanks);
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
            internal int Index, Section, Hits, Changed;
            internal bool Open;
            internal float X, Y, Z, Nx, Ny, Nz;
            internal bool Patched, Critical;
            internal byte Boards;
            internal int Severity => Critical ? CriticalPlanks : 1;
            internal float Scale => Critical ? CriticalScale : 1;
            internal float Fill;
            internal float Radius => Scale * StationScale * (Hits > 1 ? LargeRadius : SmallRadius);
            internal float Depth; // metres from the centre to the surface, positive underwater
        }

        // A voyage never reuses a cut's index, even after the plank has been patched.
        internal readonly List<Hole> Cuts = new();
        internal int Revision { get; private set; }

        internal readonly List<Hole>[] Openings = new List<Hole>[Count];

        internal void ReceiveCut(Hole cut)
        {
            if (cut.Index == Cuts.Count) Cuts.Add(cut);
            else
            {
                var prior = Cuts[cut.Index];
                Openings[prior.Section].Remove(prior);
                Cuts[cut.Index] = cut;
            }
            if (cut.Open) Openings[cut.Section].Add(cut);
            cut.Changed=++Revision;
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
            public const float SingleRadius = StationScale * SmallRadius;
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
        internal bool NeedsBailing => Water > 0 || Inflow > 0;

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

        internal PirateHull Ship;
        readonly int[] injury=new int[Count];
        internal void FitFleet(FleetFit fit)
        {
            PatchSeconds=fit.Has(Part.Workshop) ? 3 : 4;
            StrokeVolume=fit.Has(Part.Pumps) ? 14 : 10;
        }

        // Keep one reversible cut per practice station. The slider only changes
        // these cuts. Real shot IDs, patches elsewhere and bilge water stay put.
        internal const int MaxPracticeHits = 2 * Count;
        internal int PracticeHits { get; private set; }
        Hole[] practice;

        internal HullDamage Restored() => new HullDamage
        {
            Ship = Ship, PatchSeconds = PatchSeconds, StrokeVolume = StrokeVolume
        };

        void UpdateHealth(int i)
        {
            int capacity = Ship?.sectionHP ?? MaxHealth;
            int total = injury[i] + (practice?[i]?.Hits ?? 0) * DrillDamage;
            Sections[i].Health = (byte)(100 - 100 * Math.Min(capacity, total) / capacity);
        }

        internal void SetPracticeHits(int hits, float waterlineOffset)
        {
            if (hits < 1 || hits > MaxPracticeHits || hits == PracticeHits) return;
            practice ??= new Hole[Count];
            for (int step = 0; step < Count; ++step)
            {
                int i = (4 + step) % Count; // Starboard midships first, as in the repair drill.
                int count = hits > step + Count ? 2 : hits > step ? 1 : 0;
                var cut = practice[i];
                if (count == (cut?.Hits ?? 0)) continue;
                if (cut == null)
                {
                    float z = Station(i) * ((Ship?.length ?? 19f) / 19f);
                    float x = Ship == null ? 2 : Ship.HalfWidth(z) - .16f;
                    practice[i] = cut = new Hole { Index = Cuts.Count, Section = i,
                        X = Side(i)*x, Y = Waterline-waterlineOffset-.19f, Z = z,
                        Nx = Ship == null ? 0 : Side(i), Depth = .19f };
                    Cuts.Add(cut);
                }
                ref var section = ref Sections[i];
                if (section.RepairIndex == cut.Index) Stop(ref section);
                if (count == 0)
                {
                    Openings[i].Remove(cut);
                    if (cut.Patched) section.Patched = false;
                    cut.Open = cut.Patched = false;
                    cut.Boards = 0;
                    cut.Fill = 0;
                }
                else if (count > cut.Hits && !cut.Open)
                {
                    Openings[i].Add(cut);
                    cut.Open = true;
                    cut.Patched = section.Patched = false;
                    cut.Boards = 0;
                }
                cut.Hits = count;
                cut.Changed = ++Revision;
                UpdateHealth(i);
                Measure(i);
            }
            PracticeHits = hits;
        }

        internal int AtStation(float x,float y,float z)
        {
            if(Ship==null) return WithinReach(x,y,z);
            if(Math.Abs(y+2.49f)>.02f) return -1;
            return Zone(x,z*19/Ship.length);
        }
        internal bool Reach(Hole cut,float x,float y,float z)
        {
            if(Ship==null) return CanReach(cut,x,y,z);
            if(!cut.Open || Math.Abs(y+2.49f)>.02f) return false;
            return Math.Abs(x-cut.X)<3 && Math.Abs(z-cut.Z)<2.5f;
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
            float? impactTime = null)
        {
            if(Ship!=null)
            {
                if(Math.Abs(x)>Ship.beam*.6f || Math.Abs(z)>Ship.length*.55f) return false;
                return Strike(id,Zone(x,z*19/Ship.length),x,z,strength,y,normalPower,aboveSea,nx,ny,nz,impactTime);
            }
            if (!(Math.Abs(x) <= 3 && z >= -10.5f && z <= 8.5f)) return false;
            return Strike(id,Zone(x,z),x,z,strength,y,normalPower,aboveSea,nx,ny,nz,impactTime);
        }

        // Enemy hulls use the same sections but their own deck-space dimensions.
        internal bool Strike(ulong id, int index, float x, float z, int strength, float y,
            float normalPower, float aboveSea, float nx, float ny, float nz, float? impactTime = null)
        {
            if (Lost || strength <= 0 || !impacts.Add(id)) return false;
            // Only live cannon hits carry a time. In one simulation step guns
            // may resolve out of contact order, so keep the latest impact.
            bool volley = false;
            if (impactTime is float time)
            {
                float last = lastBall[index] ?? float.NegativeInfinity;
                volley = Math.Abs(time - last) <= VolleySeconds;
                lastBall[index] = Math.Max(last, time);
            }
            ref var s = ref Sections[index];
            Stop(ref s);
            int capacity = Ship?.sectionHP ?? MaxHealth;
            injury[index] = Math.Min(capacity, injury[index] + strength);
            UpdateHealth(index);
            // Match the existing plank grouping tolerances, preserving the first strike's centre.
            Hole cut = null;
            float best = 1;
            foreach (var candidate in Cuts)
            {
                if (candidate.Section != index || candidate == practice?[index]) continue;
                float dx = candidate.X - x, dy = candidate.Y - y, dz = candidate.Z - z;
                float distance = (dx*dx + dz*dz)/.16f + dy*dy/.0784f;
                if (distance >= best) continue;
                best = distance;
                cut = candidate;
            }
            if (cut == null)
            {
                cut = new Hole { Index = Cuts.Count, Section = index, X = x, Y = y, Z = z,
                    Nx = nx, Ny = ny, Nz = nz, Depth = Waterline - y };
                Cuts.Add(cut);
            }
            // A repeat can enlarge this same opening, never compound the
            // multiplier. Only a hit on this cut can knock off seated boards.
            cut.Hits++;
            if (volley || (normalPower >= CriticalPower && Math.Abs(aboveSea) <= CriticalBand))
                cut.Critical = true;
            cut.Changed = ++Revision;
            if (!cut.Open && (volley || s.Health <= BreachAt || (aboveSea <= WaterlineBand && normalPower >= .75f)))
            {
                Openings[index].Add(cut);
                cut.Open = true;
                cut.Patched = false;
                s.Patched = false;
            }
            if (cut.Open) cut.Boards = 0;
            Measure(index);
            return true;
        }

        internal void Measure(int index)
        {
            ref var section = ref Sections[index];
            section.Wet = section.Fill = 0;
            section.Holes = Openings[index].Count;
            section.Height = section.Holes == 0 ? 0 : Openings[index][0].Y;
            foreach (var hole in Openings[index])
            {
                float fill = Math.Max(0, Math.Min(1, .5f + hole.Depth / (2 * hole.Radius)));
                section.Height = Math.Min(section.Height, hole.Y);
                hole.Fill = fill;
                section.Wet += hole.Severity * SubmergedArea(fill);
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

        // Call once per sailor per tick, including idle input. True only on seating a plank.
        public bool Work(ulong sailor, float x, float y, float z, byte input, float dt, int aimed = 0)
        {
            if (sailor == 0 || Lost) return false;
            int target = -1;
            Hole chosen = null;
            if ((input & Repair) != 0)
            {
                if (aimed == 0)
                {
                    target = AtStation(x,y,z);
                    if (target >= 0)
                        foreach (var hole in Openings[target])
                            if (chosen == null || hole.Y < chosen.Y) chosen = hole;
                }
                else if (aimed > 0 && aimed <= Cuts.Count)
                {
                    var hole = Cuts[aimed - 1];
                    if (Reach(hole, x, y, z))
                    {
                        chosen = hole;
                        target = hole.Section;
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
                    // Keep the normal work cycle for every board. Seated
                    // boards survive release, supply shortages and takeover.
                    chosen.Boards++;
                    chosen.Changed = ++Revision;
                    if (chosen.Boards < chosen.Severity)
                    {
                        s.Progress = 0;
                        return true;
                    }
                    chosen.Open = false;
                    chosen.Patched = true;
                    chosen.Fill = 0;
                    Openings[target].Remove(chosen);
                    Measure(target);
                    s.Patched = !s.CanPatch;
                    Stop(ref s);
                    return true;
                }
                return false;
            }

            if ((input & Bail) == 0 || (input & Repair) != 0 || Math.Abs(y - (Ship==null ? Floor : -2.49f)) > .01f || Water <= 0)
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
