namespace PirateGame
{
    internal enum Item : byte { Empty, Spyglass, Lantern, Compass, Cutlass, Flintlock, Cannonball, Coins, Silk, Pearls, FineFlintlock, OfficerFlintlock, Musket, FineMusket, OfficerMusket, FineCutlass, OfficerCutlass,
        Cocoa, Tobacco, Sugar, RumBottle, MusketAmmo, PistolAmmo, Planks, Linen, Ruby, Emerald, Sapphire }
    internal enum Storage { Equipment, Pack, Armory, Cannonballs, Loot }

    // A move exchanges complete stacks unless it is a split or the two stacks combine.
    internal readonly struct Stack
    {
        internal readonly Item Kind;
        internal readonly int Count;
        internal readonly bool Spent;
        internal Stack(Item kind, int count=1, bool spent=false)
        {
            Kind = count==0 ? Item.Empty : kind;
            Count = count;
            Spent = spent && IsFirearm(Kind);
        }
        internal bool Empty => Count==0;
        internal static bool IsMusket(Item item) => item is Item.Musket or Item.FineMusket or Item.OfficerMusket;
        internal static bool IsFirearm(Item item) => IsMusket(item) || item is Item.Flintlock or Item.FineFlintlock or Item.OfficerFlintlock;
        internal static bool IsCutlass(Item item) => item is Item.Cutlass or Item.FineCutlass or Item.OfficerCutlass;
        internal static bool IsWeapon(Item item) => IsFirearm(item) || IsCutlass(item);
        internal bool Gear => Kind>=Item.Spyglass && Kind<=Item.Compass || IsWeapon(Kind);
        internal int Limit => Gear ? 1 : Kind==Item.Cannonball ? 50 : 20;
        internal string Name => Kind switch {
            Item.Cutlass => "Service cutlass", Item.FineCutlass => "Fine cutlass",
            Item.OfficerCutlass => "Officer’s cutlass",
            Item.Flintlock => "Service pistol", Item.FineFlintlock => "Fine pistol",
            Item.OfficerFlintlock => "Officer’s pistol",
            Item.Musket => "Service musket", Item.FineMusket => "Fine musket",
            Item.OfficerMusket => "Officer’s musket",
            Item.Cannonball => "Cannonballs", Item.Coins => "Gold coins", Item.Empty => "",
            Item.RumBottle => "Rum bottle", Item.MusketAmmo => "Musket ammo", Item.PistolAmmo => "Pistol ammo",
            Item.Ruby => "Ruby", Item.Emerald => "Emerald", Item.Sapphire => "Sapphire",
            _ => Kind.ToString()
        };
    }

    internal sealed class Inventory
    {
        internal const int Keys=5, Pack=10, Personal=Keys+Pack, BaseLoot=5;
        internal const int JackalArms=9, JackalBalls=2;
        internal readonly int Armory, Cannonballs;
        internal int Loot => slots.Length-Armory-Cannonballs;
        internal int Capacity => slots.Length;
        internal int Revision { get; private set; }
        Stack[] slots;
        internal Stack this[int i] => slots[i];

        Inventory(int armory,int balls,int count)
        {
            Armory=armory;
            Cannonballs=balls;
            slots=new Stack[count];
        }

        internal const int ParcelSlots=5;
        internal static Inventory Parcel(params Stack[] contents)
        {
            var inv=new Inventory(0,0,ParcelSlots);
            System.Array.Copy(contents,inv.slots,contents.Length);
            return inv;
        }

        int GoodsStart => Armory==0 ? Keys : Armory+Cannonballs;

        internal int RoomFor(Stack goods)
        {
            int space=0;
            for(int i=GoodsStart;i<Capacity;i++)
                if((slots[i].Empty || slots[i].Kind==goods.Kind) && Accepts(i,goods))
                    space+=goods.Limit-slots[i].Count;
            return space;
        }

        // Only salvage can reach the sea chest from the rack. Preflight the whole
        // yield before changing either inventory so a full hold never costs wood.
        internal static bool RecoverPlanks(int count,Inventory bag,Inventory chest)
        {
            var wood=new Stack(Item.Planks,count);
            if(bag.RoomFor(wood)+chest.RoomFor(wood)<count) return false;
            var lot=Parcel(wood);
            bag.FillFrom(lot,0,false);
            if(!lot[0].Empty) chest.FillFrom(lot,0,false);
            return true;
        }

        internal bool TakeFrom(Inventory prize,int index,bool single) =>
            Capacity==Personal && prize.Capacity==ParcelSlots && (uint)index<ParcelSlots &&
            !prize[index].Empty && FillFrom(prize,index,single);

        // Merge before filling an empty slot. Never swap or touch equipment.
        bool FillFrom(Inventory prize,int index,bool single)
        {
            var kind=prize[index].Kind;
            bool moved=false;
            for(int pass=0;pass<2;pass++)
            for(int i=GoodsStart;i<Capacity;i++)
            {
                if(pass==0 ? slots[i].Kind!=kind : !slots[i].Empty) continue;
                if(!Move(prize,index,this,i,single)) continue;
                moved=true;
                if(single || prize[index].Empty) return true;
            }
            return moved;
        }

        internal static Inventory Sailor()
        {
            var bag=new Inventory(0,0,Personal);
            bag.slots[0]=new Stack(Item.Spyglass);
            bag.slots[1]=new Stack(Item.Lantern);
            bag.slots[2]=new Stack(Item.Flintlock);
            bag.slots[3]=new Stack(Item.FineFlintlock);
            bag.slots[4]=new Stack(Item.OfficerFlintlock);
            bag.slots[Keys]=new Stack(Item.Compass);
            bag.slots[Keys+1]=new Stack(Item.Coins,4);
            return bag;
        }

        // Zero is the Jackal. Each mooring and each patrol slot owns a distinct hold.
        internal static Inventory Ship(int tier)
        {
            int arms=tier==0 ? JackalArms : 3+tier, balls=tier==0 ? JackalBalls : 2+tier, loot=BaseLoot+2*tier;
            var hold=new Inventory(arms,balls,arms+balls+loot);
            hold.slots[0]=new Stack(Item.Cutlass);
            hold.slots[tier==0 ? 6 : 1]=new Stack(Item.Flintlock);
            if(tier==0)
            {
                hold.slots[1]=new Stack(Item.FineCutlass);
                hold.slots[2]=new Stack(Item.OfficerCutlass);
                hold.slots[3]=new Stack(Item.Musket);
                hold.slots[4]=new Stack(Item.FineMusket);
                hold.slots[5]=new Stack(Item.OfficerMusket);
            }
            for(int i=0;i<=tier;i++) hold.slots[arms+i]=new Stack(Item.Cannonball,30);
            hold.slots[arms+balls]=new Stack(Item.Silk,2+tier);
            hold.slots[arms+balls+1]=new Stack(Item.Coins,8+3*tier);
            if(tier>0) hold.slots[arms+balls+2]=new Stack(Item.Pearls,tier);
            return hold;
        }

        internal Storage Group(int slot)
        {
            if(Armory==0) return Capacity==Personal && slot<Keys ? Storage.Equipment : Storage.Pack;
            return slot<Armory ? Storage.Armory : slot<Armory+Cannonballs ? Storage.Cannonballs : Storage.Loot;
        }

        internal bool Accepts(int slot,Stack stack)
        {
            if((uint)slot>=Capacity) return false;
            if(stack.Empty) return true;
            return Group(slot) switch {
                Storage.Pack => true,
                Storage.Cannonballs => stack.Kind==Item.Cannonball,
                Storage.Loot => !stack.Gear && stack.Kind!=Item.Cannonball,
                _ => stack.Gear
            };
        }

        internal int Used(int start,int count)
        {
            int n=0;
            for(int i=start;i<start+count;i++) if(!slots[i].Empty) n++;
            return n;
        }

        internal bool ResizeLoot(int count)
        {
            if(count==Loot) return true;
            int start=Armory+Cannonballs;
            if(Armory==0 || count<Used(start,Loot)) return false;
            var next=new Stack[start+count];
            System.Array.Copy(slots,next,System.Math.Min(Capacity,next.Length));
            // Preserve occupied positions when possible. Move only surplus stacks.
            int free=start;
            for(int i=next.Length;i<slots.Length;i++)
            {
                if(slots[i].Empty) continue;
                while(!next[free].Empty) free++;
                next[free]=slots[i];
            }
            slots=next;
            Revision++;
            return true;
        }

        internal static bool Move(Inventory src,int from,Inventory dst,int to,bool single=false)
        {
            if(src==null || dst==null || (uint)from>=src.Capacity || (uint)to>=dst.Capacity ||
               (src==dst && from==to)) return false;
            var held=src[from];
            var other=dst[to];
            if(held.Empty || !dst.Accepts(to,held)) return false;
            if(other.Empty || held.Kind==other.Kind)
            {
                int take=System.Math.Min(single ? 1 : held.Count,held.Limit-other.Count);
                if(take<=0) return false;
                src.slots[from]=new Stack(held.Kind,held.Count-take,held.Spent);
                dst.slots[to]=new Stack(held.Kind,other.Count+take,held.Spent);
            }
            else
            {
                if(single || !src.Accepts(from,other)) return false;
                src.slots[from]=other;
                dst.slots[to]=held;
            }
            src.Revision++;
            if(src!=dst) dst.Revision++;
            return true;
        }

        internal void SetSpent(int key,bool spent)
        {
            slots[key]=new Stack(slots[key].Kind,1,spent);
            Revision++;
        }

        // Snapshots come from the server. Players only transmit slot numbers.
        internal void Read(Unity.Netcode.FastBufferReader reader)
        {
            reader.ReadValueSafe(out int revision);
            Revision=revision;
            for(int i=0;i<Capacity;i++)
            {
                reader.ReadValueSafe(out byte type);
                reader.ReadValueSafe(out byte count);
                reader.ReadValueSafe(out bool spent);
                slots[i]=new Stack((Item)type,count,spent);
            }
        }

        internal void Write(Unity.Netcode.FastBufferWriter writer)
        {
            writer.WriteValueSafe(Revision);
            foreach(var stack in slots)
            {
                writer.WriteValueSafe((byte)stack.Kind);
                writer.WriteValueSafe((byte)stack.Count);
                writer.WriteValueSafe(stack.Spent);
            }
        }
    }
}
