using System;
using System.Collections.Generic;

namespace PirateGame.Shipwright
{
    public enum Berth { Main, Jib, PortAft, PortFore, StarboardAft, StarboardFore, LowerDeck }
    public enum Part { Empty, Merchant, Racing, Storm, Light, Long, Heavy, Workshop, Pumps, Infirmary, Galley, Magazine, Hold }
    public enum Group { Sail, Battery, Room }

    // Singleplayer fittings. Non-combat crew and sailing stats are planning values.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Immutable fitting catalog, no retained session.
#endif
    public sealed class Refit
    {
        public sealed class Fitting
        {
            public readonly string Name, Benefit;
            public readonly Group Group;
            public readonly int Speed, Turn, Shot, Range, Crew, Reload, Repair, Pump, Revive, Stamina, Cargo;

            internal Fitting(Group group, string name, string benefit, int speed = 0, int turn = 0,
                int shot = 0, int range = 0, int crew = 0, int reload = 0, int repair = 0,
                int pump = 0, int revive = 0, int stamina = 0, int cargo = 0)
            {
                Group = group; Name = name; Benefit = benefit;
                Speed = speed; Turn = turn; Shot = shot; Range = range; Crew = crew;
                Reload = reload; Repair = repair; Pump = pump;
                Revive = revive; Stamina = stamina; Cargo = cargo;
            }
        }

        // Speed in tenths of a knot. The gun slots follow GunBattery station order.
        static readonly Dictionary<Part, Fitting> Parts = new Dictionary<Part, Fitting>
        {
            { Part.Merchant, new Fitting(Group.Sail, "Trade canvas", "+2.0 kn speed, +5 handling", speed:20, turn:5) },
            { Part.Racing, new Fitting(Group.Sail, "Racing silk", "+3.0 kn speed, -10 handling", speed:30, turn:-10) },
            { Part.Storm, new Fitting(Group.Sail, "Storm cloth", "+1.0 kn speed, +20 handling", speed:10, turn:20) },
            { Part.Light, new Fitting(Group.Battery, "Swivel gun", "12 damage per gun, 90 m range", shot:12, range:90, crew:1) },
            { Part.Long, new Fitting(Group.Battery, "Long gun", "22 damage per gun, 180 m range", shot:22, range:180, speed:-5, crew:2) },
            { Part.Heavy, new Fitting(Group.Battery, "Carronade", "36 damage per gun, 65 m range", shot:36, range:65, speed:-10, crew:3) },
            { Part.Workshop, new Fitting(Group.Room, "Workshop", "Patch hull breaches 25% sooner", repair:25) },
            { Part.Pumps, new Fitting(Group.Room, "Pump room", "Clear 40% more water per stroke", pump:40) },
            { Part.Infirmary, new Fitting(Group.Room, "Infirmary", "Faster treatment planned") },
            { Part.Galley, new Fitting(Group.Room, "Galley", "Raise crew stamina by 25%", stamina:25) },
            { Part.Magazine, new Fitting(Group.Room, "Powder room", "Cut cannon reload time by 20%", reload:20) },
            { Part.Hold, new Fitting(Group.Room, "Cargo hold", "Add 8 loot slots to the sea chest", cargo:Inventory.HoldBonus) }
        };

        public static Fitting Info(Part part) => Parts[part];
        public static Group Kind(Berth slot) => slot < Berth.PortAft ? Group.Sail :
            slot < Berth.LowerDeck ? Group.Battery : Group.Room;
        public static IEnumerable<Part> Choices(Berth slot)
        {
            foreach (var entry in Parts)
                if (entry.Value.Group == Kind(slot)) yield return entry.Key;
        }

        readonly Part[] saved = { Part.Merchant, Part.Merchant, Part.Long, Part.Long,
            Part.Long, Part.Long, Part.Workshop };
        readonly Part[] draft = new Part[7];

        public Refit() => Revert();
        public static Berth Gun(int index) => Berth.PortAft + index;
        public int EmptyMask
        {
            get
            {
                int mask=0;
                for (int i=0;i<4;i++) if (this[Gun(i)]==Part.Empty) mask |= 1<<i;
                if (this[Berth.LowerDeck]==Part.Empty) mask |= 16;
                return mask;
            }
        }
        public Part this[Berth slot] => draft[(int)slot];
        public bool Changed(Berth slot) => this[slot] != saved[(int)slot];
        public int Changes
        {
            get
            {
                int n = 0;
                for (int i = 0; i < draft.Length; ++i) if (draft[i] != saved[i]) n++;
                return n;
            }
        }

        public bool CanFit(Berth slot, Part part)
        {
            if ((uint)slot >= draft.Length) return false;
            return part == Part.Empty || (Parts.TryGetValue(part, out var item) && item.Group == Kind(slot));
        }

        public bool Fit(Berth slot, Part part)
        {
            if (!CanFit(slot, part)) return false;
            draft[(int)slot] = part;
            return true;
        }

        public void Apply() => Array.Copy(draft, saved, draft.Length);
        public void Revert() => Array.Copy(saved, draft, saved.Length);

        public struct Stats
        {
            public int Speed, Handling, Damage, Starboard, Crew, Range, Sails, Batteries, Rooms;
            public int PatchTenths, WaterPerStroke, ReviveTenths, Stamina, ReloadTenths, Crates;
        }

        public Stats Totals(bool applied = false)
        {
            var s = new Stats { Speed = 40, Handling = 60, PatchTenths = 40, WaterPerStroke = 10,
                ReviveTenths = (int)(Treatment.Duration*10), Stamina = 100, ReloadTenths = (int)(Gunnery.GunCycle.Reload*10), Crates = Inventory.BaseLoot };
            var slots = applied ? saved : draft;
            for (int i = 0; i < slots.Length; i++)
            {
                var part = slots[i];
                if (part == Part.Empty) continue;
                var item = Info(part);
                s.Speed += item.Speed; s.Handling += item.Turn;
                if (i < (int)Berth.StarboardAft) s.Damage += item.Shot;
                else s.Starboard += item.Shot;
                s.Crew += item.Crew;
                if (item.Group == Group.Sail) s.Sails++;
                if (item.Group == Group.Room) s.Rooms++;
                if (item.Group == Group.Battery)
                {
                    s.Batteries++;
                    s.Range = s.Range == 0 ? item.Range : Math.Min(s.Range, item.Range);
                }
                s.PatchTenths = s.PatchTenths * (100 - item.Repair) / 100;
                s.WaterPerStroke = s.WaterPerStroke * (100 + item.Pump) / 100;
                s.ReviveTenths = s.ReviveTenths * (100 - item.Revive) / 100;
                s.Stamina += item.Stamina;
                s.ReloadTenths = (s.ReloadTenths * (100 - item.Reload) + 50) / 100;
                s.Crates += item.Cargo;
            }
            if (s.Sails == 0) s.Speed = 0;
            return s;
        }
    }
}
