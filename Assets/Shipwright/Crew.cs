using System;
using System.Collections.Generic;

namespace PirateGame.Shipwright
{
    public enum Duty { Sailor, Gunner, Shipwright, Surgeon, Auto }

    public sealed class Trait
    {
        public readonly string Name, Effect;
        public readonly Duty Role;
        public readonly double Work, Learning, Loyalty;

        internal Trait(string name, string effect, Duty role = Duty.Auto,
            double work = 1, double learning = 1, double loyalty = 1)
        {
            Name = name;
            Effect = effect;
            Role = role;
            Work = work;
            Learning = learning;
            Loyalty = loyalty;
        }
    }

    public sealed class Hand
    {
        public const int MaxLevel = 10, MateTrust = 60;
        public const double SpecialistRate = 1.6;
        public readonly string Name;
        public readonly int Appearance;
        public readonly Duty Specialty;
        public readonly Trait Trait;
        internal readonly int[] levels = new int[4];
        internal readonly double[] xp = new double[4];

        public Duty Order { get; internal set; } = Duty.Auto;
        public double Trust { get; internal set; }
        internal int Id;
        internal Inventory Bag=Inventory.Hire();
        internal ulong PublicLook;
        internal ulong Look => PrivateBag ? PublicLook : Bag.Look();
        internal ulong Attire => Look&WeaponKit.Clothes;
        internal int Face => WardrobeItems.HireFace((int)Specialty,Appearance);
        internal ulong Owner;
        internal bool PrivateBag;
        internal byte PublicOutfit;
        internal ushort PublicStrap;
        internal ushort Strap => PrivateBag ? PublicStrap : Bag.Stowed();
        internal bool PublicUnload;
        internal byte Outfit => PrivateBag ? PublicOutfit : Bag.Outfit;
        // An untouched hire can leave with the issued kit. Protect all contents after the first move.
        internal bool NeedsUnloading => PrivateBag ? PublicUnload : Bag.Revision!=0 && Bag.Used(0,Bag.Capacity)>0;
        internal CharacterHealth TransferHealth;
        public bool IsMate { get; internal set; }
        public bool Eligible => Trust + 1e-8 >= MateTrust;
        public int Level(Duty role) => levels[(int)role];
        public int Effective(Duty role) => Level(role) + (IsMate ? 1 : 0);
        public double Experience(Duty role) => xp[(int)role];
        public int Next(Duty role) => 10 + 4 * Level(role);

        internal Hand(Random random, string name, int appearance, Duty specialty, Trait trait)
        {
            Name = name;
            Appearance = appearance;
            Specialty = specialty;
            Bag=Inventory.Recruit(WardrobeItems.HireStyle((int)specialty,appearance));
            Trait = trait;
            for (int i = 0; i < 4; i++)
                levels[i] = i == (int)specialty ? random.Next(4, 6) : random.Next(1, 4);
        }

        public double Rate(Duty role)
        {
            double bonus = Trait.Role == Duty.Auto || Trait.Role == role ? Trait.Work : 1;
            return (1 + .06 * (Effective(role) - 1)) * bonus;
        }

        // The voyage authority supplies service credit and actual work durations.
        // Opening the menu, waiting in port and changing orders never grant rewards.
        internal void RecordService(double baseTrust)
        {
            Trust = Math.Min(100, Trust + baseTrust * Trait.Loyalty);
        }

        internal void RecordWork(Duty role, double seconds)
        {
            if (role == Duty.Auto || Level(role) >= MaxLevel) return;
            int i = (int)role;
            xp[i] += seconds * Trait.Learning * (role == Specialty ? SpecialistRate : 1);
            while (xp[i] >= Next(role))
            {
                xp[i] -= Next(role);
                if (++levels[i] == MaxLevel) { xp[i] = 0; break; }
            }
        }
    }

    // Roster and progression only. Movement and work are owned by the voyage.
    public sealed partial class Crew
    {
        public const int Capacity = 2; // Red Jackal and the shared wire format
        public int Limit { get; private set; }=Capacity;
        readonly List<Hand> reserve=new();
        internal int Reserve => reserve.Count;
        internal void TransferOrders(ulong id,ulong captain)
        {
            foreach(var hand in roster) if(hand.Owner==id) hand.Owner=captain;
            foreach(var hand in reserve) if(hand.Owner==id) hand.Owner=captain;
            Revision++;
        }

        internal void ForfeitLoot()
        {
            bool changed=false;
            foreach(var hand in roster) changed|=hand.Bag.ForfeitLoot();
            foreach(var hand in reserve) changed|=hand.Bag.ForfeitLoot();
            if(changed) Revision++;
        }
        internal void Embark(int limit)
        {
            Limit=limit;
            while(roster.Count>limit)
            {
                reserve.Insert(0,roster[roster.Count-1]);
                roster.RemoveAt(roster.Count-1);
            }
            while(roster.Count<limit && reserve.Count>0)
            {
                roster.Add(reserve[0]);
                reserve.RemoveAt(0);
            }
            Revision++;
        }
        internal int Revision { get; private set; }
        int sequence;
        readonly Random random;
        readonly List<Hand> roster = new List<Hand>();
        readonly Hand[] offers = new Hand[4];
        readonly string[] names = { "Miles Pike", "Jonas Reed", "Abe Flint", "Kit Lowry",
            "Silas Bell", "Ned Crow", "Tomas Vale", "Nell West", "Bram Salt", "Piers Quinn",
            "Davy Fox", "Oscar Grey", "Luca Moss", "Finn Shaw", "Jude Wren", "Rory Rook",
            "Arlo Hill","Ivo Nash","Jem Gale","Cato Grant","Saul Banks","Walt Lake","Otis Dunn","Cal Stone",
            "Ben Moss","Nico Ruiz","Aris York","Nils Lane","Hugh Cole","Paz Silva","Dom Ford","Tom Hale",
            "Basil Long","Rafe Hunt","Leo Webb","Moses Ray","Joel Sands","Ari Knox","Louis Clay","Emil Roth",
            "Malik Day","Ezra Lowe","Gus Crowe","Will Frost","Paco León","Theo Carr","Eli Hyde","Jack Ward" };
        readonly Trait[] traits = {
            new Trait("Wind reader", "+18% sailing speed", Duty.Sailor, 1.18),
            new Trait("Powder hound", "+18% gun speed", Duty.Gunner, 1.18),
            new Trait("Oak whisperer", "+18% repair speed", Duty.Shipwright, 1.18),
            new Trait("Steady hands", "+18% treatment speed", Duty.Surgeon, 1.18),
            new Trait("Quick study", "+25% skill XP", learning: 1.25),
            new Trait("Old salt", "+35% trust gain", loyalty: 1.35),
            new Trait("Tireless", "+8% work speed in all roles", work: 1.08),
            new Trait("Apprentice", "+15% skill XP and trust gain", learning: 1.15, loyalty: 1.15),
            new Trait("Shipshape", "+5% work speed and +10% XP", work: 1.05, learning: 1.10),
            new Trait("True blue", "+5% work speed and +15% trust", work: 1.05, loyalty: 1.15),
            new Trait("Gale chaser", "+12% sailing speed and +10% XP", Duty.Sailor, 1.12, 1.1),
            new Trait("Field medic", "+12% treatment speed and +10% XP", Duty.Surgeon, 1.12, 1.1)
        };

        public IReadOnlyList<Hand> Roster => roster;
        public IReadOnlyList<Hand> Offers => offers;
        public Hand Mate { get; private set; }
        public Crew(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random();
            Refresh();
        }

        Hand Recruit(int slot)
        {
            var available = new List<Trait>(traits);
            var faces = new List<int>();
            for (int i = 0; i < names.Length; i++) faces.Add(i);
            void Exclude(Hand hand)
            {
                if (hand == null) return;
                available.Remove(hand.Trait);
                faces.Remove(hand.Appearance);
            }
            foreach (var hand in roster) Exclude(hand);
            foreach (var hand in reserve) Exclude(hand);
            if(available.Count<=offers.Length) available=new List<Trait>(traits);
            foreach (var hand in offers) Exclude(hand);
            // Show distinct silhouettes side by side whenever there is a choice.
            if(slot!=(int)Duty.Surgeon) faces.Remove(7);
            var preferred = faces.FindAll(id => id%4==slot);
            if (preferred.Count > 0) faces = preferred;
            int face = faces[random.Next(faces.Count)];
            return new Hand(random, names[face], face, (Duty)slot, available[random.Next(available.Count)]) { Id = ++sequence };
        }

        public void Refresh()
        {
            Revision++;
            for (int i = 0; i < offers.Length; i++) offers[i] = Recruit(i);
        }

        public bool Hire(Hand hand)
        {
            int i = Array.IndexOf(offers, hand);
            if (i < 0 || roster.Count >= Limit) return false;
            Revision++;
            if(Limit>Capacity && hand.Specialty is Duty.Gunner or Duty.Shipwright) hand.Order=hand.Specialty;
            roster.Add(hand);
            offers[i] = Recruit(i);
            return true;
        }

        public bool Dismiss(Hand hand)
        {
            if (hand==null || hand.NeedsUnloading || !roster.Remove(hand)) return false;
            Revision++;
            if (Mate == hand) SetMate(null);
            if(reserve.Count>0) Embark(Limit);
            return true;
        }

        public bool SetMate(Hand hand)
        {
            if (hand != null && (!roster.Contains(hand) || !hand.Eligible)) return false;
            Revision++;
            if (Mate != null) Mate.IsMate = false;
            Mate = hand;
            if (hand != null) hand.IsMate = true;
            return true;
        }

        public bool Assign(Hand hand, Duty order)
        {
            if (!roster.Contains(hand) || (uint)order > (uint)Duty.Auto) return false;
            Revision++;
            hand.Order = order;
            return true;
        }

        public bool RecordService(Hand hand, double baseTrust)
        {
            if (!roster.Contains(hand) || !ValidAmount(baseTrust)) return false;
            hand.RecordService(baseTrust);
            return true;
        }

        public bool RecordWork(Hand hand, Duty role, double seconds)
        {
            if (!roster.Contains(hand) || (uint)role >= (uint)Duty.Auto || !ValidAmount(seconds)) return false;
            hand.RecordWork(role, seconds);
            return true;
        }

        static bool ValidAmount(double amount) => amount>0 && !double.IsInfinity(amount);
    }
}
