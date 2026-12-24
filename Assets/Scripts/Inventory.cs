namespace PirateGame
{
    internal enum Item : byte { Empty, Spyglass, Lantern, Compass, Cutlass, Flintlock, Cannonball, Coins, Silk, Pearls }
    internal enum Storage { Equipment, Pack, Armory, Cannonballs, Loot }

    // A move exchanges complete stacks unless it is a split or the two stacks combine.
    internal readonly struct Stack
    {
        internal readonly Item Kind;
        internal readonly int Count;
        internal Stack(Item kind, int count=1)
        {
            Kind = count==0 ? Item.Empty : kind;
            Count = count;
        }
        internal bool Empty => Count==0;
        internal bool Gear => Kind>=Item.Spyglass && Kind<=Item.Flintlock;
        internal int Limit => Gear ? 1 : Kind==Item.Cannonball ? 50 : 20;
        internal string Name => Kind switch {
            Item.Cannonball => "Cannonballs", Item.Coins => "Gold coins", Item.Empty => "",
            _ => Kind.ToString()
        };
    }

    internal sealed class Inventory
    {
        internal const int Keys=5, Pack=10, Personal=Keys+Pack, BaseLoot=5;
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

        internal static Inventory Sailor()
        {
            var bag=new Inventory(0,0,Personal);
            bag.slots[0]=new Stack(Item.Spyglass);
            bag.slots[1]=new Stack(Item.Lantern);
            bag.slots[Keys]=new Stack(Item.Compass);
            bag.slots[Keys+1]=new Stack(Item.Coins,4);
            return bag;
        }

        // Zero is the Jackal. Each mooring and each patrol slot owns a distinct hold.
        internal static Inventory Ship(int tier)
        {
            int arms=3+tier, balls=2+tier, loot=BaseLoot+2*tier;
            var hold=new Inventory(arms,balls,arms+balls+loot);
            hold.slots[0]=new Stack(Item.Cutlass);
            hold.slots[1]=new Stack(Item.Flintlock);
            for(int i=0;i<=tier;i++) hold.slots[arms+i]=new Stack(Item.Cannonball,30);
            hold.slots[arms+balls]=new Stack(Item.Silk,2+tier);
            hold.slots[arms+balls+1]=new Stack(Item.Coins,8+3*tier);
            if(tier>0) hold.slots[arms+balls+2]=new Stack(Item.Pearls,tier);
            return hold;
        }

        internal Storage Group(int slot)
        {
            if(Armory==0) return slot<Keys ? Storage.Equipment : Storage.Pack;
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
                src.slots[from]=new Stack(held.Kind,held.Count-take);
                dst.slots[to]=new Stack(held.Kind,other.Count+take);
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

        // Snapshots come from the server. Players only transmit slot numbers.
        internal void Read(Unity.Netcode.FastBufferReader reader)
        {
            reader.ReadValueSafe(out int revision);
            Revision=revision;
            for(int i=0;i<Capacity;i++)
            {
                reader.ReadValueSafe(out byte type);
                reader.ReadValueSafe(out byte count);
                slots[i]=new Stack((Item)type,count);
            }
        }

        internal void Write(Unity.Netcode.FastBufferWriter writer)
        {
            writer.WriteValueSafe(Revision);
            foreach(var stack in slots)
            {
                writer.WriteValueSafe((byte)stack.Kind);
                writer.WriteValueSafe((byte)stack.Count);
            }
        }
    }
}
