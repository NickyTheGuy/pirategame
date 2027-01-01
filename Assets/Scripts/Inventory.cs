namespace PirateGame
{
    internal enum Item : byte { Empty, Spyglass, Lantern, Compass, Cutlass, Flintlock, Cannonball, Coins, Silk, Pearls, FineFlintlock, OfficerFlintlock, Musket, FineMusket, OfficerMusket, FineCutlass, OfficerCutlass,
        Cocoa, Tobacco, Sugar, RumBottle, MusketAmmo, PistolAmmo, Planks, Linen, Ruby, Emerald, Sapphire,
        Hat, Shirt, Pants, Shoes, PistolHolster, SingleStrap, TripleStrap, FourStrap,
        ReadingSpectacles, SilverRosette, GuineaFob, LeatherEyepatch, HoopLeft, HoopRight, GuineaPendant, WatchChain, EmeraldSignet, TwistedCuff, CaptainsBaldric, BroadCrossbelt, SatchelStrap, CoiledLine, BlockTackle, SurgeonsBag, LinenRolls, PowderBox, FuseLine, LoopChisels, BibChisels, OakMallet, AdzeLoop, BrassRule, PistolFrog, SwordFrog, Farshore, Hammer }
    internal enum Storage { Pack, Armory, Cannonballs, Planks, Linen, Loot,
        Tool, Pistol, Rifle, Melee, Hat, Shirt, Pants, Shoes, Accessory }

    // A move exchanges complete stacks unless it is a split or the two stacks combine.
    internal readonly struct Stack
    {
        internal readonly Item Kind;
        internal readonly int Count;
        internal readonly bool Spent;
        internal readonly byte Style;
        internal Stack(Item kind, int count=1, bool spent=false, byte style=0)
        {
            Kind = count==0 ? Item.Empty : kind;
            Count = count;
            Style = count>0 && kind is >=Item.Hat and <=Item.Shoes ? style : (byte)0;
            Spent = spent && IsFirearm(Kind);
        }
        internal bool Empty => Count==0;
        internal static bool IsMusket(Item item) => item is Item.Musket or Item.FineMusket or Item.OfficerMusket;
        internal static bool IsFirearm(Item item) => IsMusket(item) || item is Item.Flintlock or Item.FineFlintlock or Item.OfficerFlintlock;
        internal static bool IsCutlass(Item item) => item is Item.Cutlass or Item.FineCutlass or Item.OfficerCutlass;
        internal static bool IsWeapon(Item item) => IsFirearm(item) || IsCutlass(item);
        // All variants of an item share a fit, independent of their finish or charge.
        internal Storage Fit => Kind switch {
            Item.Spyglass or Item.Lantern or Item.Hammer or Item.Compass or Item.RumBottle => Storage.Tool,
            Item.Hat => Storage.Hat, Item.Shirt => Storage.Shirt,
            Item.Pants => Storage.Pants, Item.Shoes => Storage.Shoes,
            _ when Ornament || PistolSlots>0 => Storage.Accessory,
            _ => IsMusket(Kind) ? Storage.Rifle : IsFirearm(Kind) ? Storage.Pistol :
                IsCutlass(Kind) ? Storage.Melee : Storage.Pack
        };
        internal int PistolSlots => Kind switch {
            Item.SingleStrap => 1, Item.PistolHolster => 2, Item.TripleStrap => 3, Item.FourStrap => 4, _ => 0
        };
        internal bool Ornament => Kind is >=Item.ReadingSpectacles and <=Item.Farshore;
        internal bool Garment => Kind is Item.Hat or Item.Shirt or Item.Pants or Item.Shoes;
        internal bool Gear => Equippable && Kind!=Item.RumBottle;
        internal static bool HandTool(Item kind) => kind is Item.Spyglass or Item.Lantern or Item.Hammer or Item.Compass;
        internal static bool Drawn(Item kind) => kind==Item.RumBottle || HandTool(kind) || IsWeapon(kind);
        internal bool Equippable => Fit!=Storage.Pack;
        internal const int GoodsLimit=20;
        internal int Limit => Gear ? 1 : Kind==Item.Cannonball ? 50 : GoodsLimit;
        internal string Name => Kind switch {
            Item.Cutlass => "Service cutlass", Item.FineCutlass => "Fine cutlass",
            Item.OfficerCutlass => "Officer’s cutlass",
            Item.Flintlock => "Service pistol", Item.FineFlintlock => "Fine pistol",
            Item.OfficerFlintlock => "Officer’s pistol",
            Item.Musket => "Service musket", Item.FineMusket => "Fine musket",
            Item.OfficerMusket => "Officer’s musket",
            Item.SingleStrap => "Single sling", Item.PistolHolster => "Double sling",
            Item.TripleStrap => "Triple bandolier", Item.FourStrap => "Four-pistol harness",
            Item.Cannonball => "Cannonballs", Item.Coins => "Gold coins", Item.Empty => "",
            Item.RumBottle => "Rum bottle", Item.MusketAmmo => "Musket ammo", Item.PistolAmmo => "Pistol ammo",
            Item.Ruby => "Ruby", Item.Emerald => "Emerald", Item.Sapphire => "Sapphire",
            _ when Ornament => WardrobeItems.Piece(Kind).Replace('-',' '),
            _ when Garment && Style>0 => WardrobeItems.Label(Style)+" "+Kind,
            _ => Kind.ToString()
        };
    }

    internal sealed partial class Inventory
    {
        // Slot IDs stay fixed when an accessory comes off. Only active keys can be drawn.
        internal const int Pistol=2, Rifle=3, Melee=4, BaseKeys=5, HolsterKeys=4;
        internal const int PackStart=BaseKeys+HolsterKeys, Pack=10, Clothing=PackStart+Pack;
        internal const int HammerSlot=PackStart+2;
        internal const int Accessories=Clothing+4, AccessoryCount=5, Personal=Accessories+AccessoryCount;
        // One space per catalog entry (including garment cuts) and ten spare.
        internal const int BaseLoot=106;
        internal const int HoldBonus=8;
        // Two rows cover all nine weapon finishes plus tools and pistol carriers.
        internal const int JackalArms=18, JackalBalls=2;
        internal const int PlankSlot=JackalArms+JackalBalls, LinenSlot=PlankSlot+1;
        internal readonly int Armory, Cannonballs, LootStart;
        internal int Loot => slots.Length-LootStart;
        internal int Capacity => slots.Length;
        internal int Revision { get; private set; }
        Stack[] slots;
        internal Stack this[int i] => slots[i];

        Inventory(int armory,int balls,int count,int supplies=0)
        {
            Armory=armory;
            Cannonballs=balls;
            LootStart=armory+balls+supplies;
            slots=new Stack[count];
        }

        internal const int ParcelSlots=5;
        internal static Inventory Parcel(params Stack[] contents)
        {
            var inv=new Inventory(0,0,ParcelSlots);
            System.Array.Copy(contents,inv.slots,contents.Length);
            return inv;
        }

        bool IsSailor => Armory==0 && Capacity==Personal;
        int GoodsStart => IsSailor ? PackStart : Armory+Cannonballs;
        int GoodsEnd => IsSailor ? Clothing : Capacity;
        internal int Holster => IsSailor ? System.Array.FindIndex(slots,Accessories,AccessoryCount,
            s=>s.PistolSlots>0) : -1;
        internal int KeyCount
        {
            get { int i=Holster; return BaseKeys+(i<0 ? 0 : slots[i].PistolSlots); }
        }
        internal static string KeyLabel(int index) => index==8 ? "0" : (index+1).ToString();

        // Public appearance only. Three capacity bits, then two per seat for the finish.
        // Keep gaps and duplicate pistols. A drawn gun leaves its own seat empty.
        internal ushort Stowed(int drawn=-1)
        {
            int count=KeyCount-BaseKeys, visible=count;
            for(int i=0;i<count;i++)
            {
                int slot=BaseKeys+i;
                if(slot==drawn) continue;
                int finish=WeaponKit.Grade(slots[slot].Kind);
                visible|=finish<<(3+2*i);
            }
            return (ushort)visible;
        }

        internal static Item Seated(ushort visible,int i) => WeaponKit.PistolAt((visible>>(3+2*i))&3);
        // The four fitted slots alone determine the test look. Never expose a player's pack.
        internal byte Outfit
        {
            get
            {
                byte worn=0;
                for(int i=0;i<Accessories-Clothing;i++)
                    if(!slots[Clothing+i].Empty) worn|=(byte)(1<<i);
                return worn;
            }
        }

        // The Jackal keeps a dedicated stack of each material ahead of general loot.
        internal int SupplySlot(Item kind)
        {
            if(LootStart==Armory+Cannonballs) return -1;
            return kind==Item.Planks ? PlankSlot : kind==Item.Linen ? LinenSlot : -1;
        }

        internal int SupplyCount(Item kind)
        {
            int slot=SupplySlot(kind);
            if(slot<0) return 0;
            int count=slots[slot].Count;
            for(int i=LootStart;i<Capacity;i++)
                if(slots[i].Kind==kind) count+=slots[i].Count;
            return count;
        }

        internal bool SpendSupply(Item kind)
        {
            int slot=SupplySlot(kind);
            if(slot<0) return false;
            if(slots[slot].Empty)
            {
                slot=LootStart;
                while(slot<Capacity && slots[slot].Kind!=kind) slot++;
                if(slot==Capacity) return false;
            }
            slots[slot]=new Stack(kind,slots[slot].Count-1);
            Revision++;
            return true;
        }

        internal int RoomFor(Stack goods)
        {
            int space=0;
            for(int i=GoodsStart;i<GoodsEnd;i++)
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
            IsSailor && prize.Capacity==ParcelSlots && (uint)index<ParcelSlots &&
            !prize[index].Empty && FillFrom(prize,index,single);

        // Merge before filling an empty slot. Never swap or touch equipment.
        bool FillFrom(Inventory prize,int index,bool single)
        {
            var kind=prize[index].Kind;
            int reserved=SupplySlot(kind);
            bool moved=reserved>=0 && Move(prize,index,this,reserved,single);
            if(moved && (single || prize[index].Empty)) return true;
            for(int pass=0;pass<2;pass++)
            for(int i=IsSailor ? PackStart : LootStart;i<GoodsEnd;i++)
            {
                if(pass==0 ? slots[i].Kind!=kind : !slots[i].Empty) continue;
                if(!Move(prize,index,this,i,single)) continue;
                moved=true;
                if(single || prize[index].Empty) return true;
            }
            return moved;
        }

        internal static Inventory Hire() => new(0,0,Personal);

        internal static Inventory Sailor()
        {
            var bag=new Inventory(0,0,Personal);
            bag.slots[0]=new Stack(Item.Spyglass);
            bag.slots[1]=new Stack(Item.Lantern);
            bag.slots[Pistol]=new Stack(Item.Flintlock);
            bag.slots[Rifle]=new Stack(Item.Musket);
            bag.slots[Melee]=new Stack(Item.Cutlass);
            bag.slots[Accessories]=new Stack(Item.PistolHolster);
            bag.slots[BaseKeys]=new Stack(Item.FineFlintlock);
            bag.slots[BaseKeys+1]=new Stack(Item.OfficerFlintlock);
            bag.slots[PackStart]=new Stack(Item.Compass);
            bag.slots[PackStart+1]=new Stack(Item.Coins,4);
            bag.slots[HammerSlot]=new Stack(Item.Hammer);
            return bag;
        }

        // Zero is the Jackal. Each mooring and each patrol slot owns a distinct hold.
        internal static Inventory Ship(int tier)
        {
            int arms=JackalArms, balls=tier==0 ? JackalBalls : 2+tier, loot=BaseLoot;
            int supplies=tier==0 ? 2 : 0;
            var hold=new Inventory(arms,balls,arms+balls+supplies+loot,supplies);
            hold.slots[0]=new Stack(tier>=7 ? Item.OfficerCutlass : tier>=4 ? Item.FineCutlass : Item.Cutlass);
            hold.slots[tier==0 ? 6 : 1]=new Stack(tier>=7 ? Item.OfficerFlintlock : tier>=4 ? Item.FineFlintlock : Item.Flintlock);
            if(tier==0)
            {
                hold.slots[1]=new Stack(Item.FineCutlass);
                hold.slots[2]=new Stack(Item.OfficerCutlass);
                hold.slots[3]=new Stack(Item.Musket);
                hold.slots[4]=new Stack(Item.FineMusket);
                hold.slots[5]=new Stack(Item.OfficerMusket);
                hold.slots[PlankSlot]=new Stack(Item.Planks,Stack.GoodsLimit);
                hold.slots[LinenSlot]=new Stack(Item.Linen,Stack.GoodsLimit);
            }
            for(int i=0;i<=tier;i++) hold.slots[arms+i]=new Stack(Item.Cannonball,30);
            hold.slots[hold.LootStart]=new Stack(Item.Silk,2+tier);
            hold.slots[hold.LootStart+1]=new Stack(Item.Coins,8+3*tier);
            hold.slots[hold.LootStart+2]=tier==0 ? new Stack(Item.RumBottle,8) : new Stack(Item.Pearls,tier);
            return hold;
        }

        internal Storage Group(int slot)
        {
            if(IsSailor) return slot switch {
                0 or 1 => Storage.Tool, Rifle => Storage.Rifle, Melee => Storage.Melee,
                < PackStart => Storage.Pistol,
                < Clothing => Storage.Pack,
                Clothing => Storage.Hat, Clothing+1 => Storage.Shirt,
                Clothing+2 => Storage.Pants, Clothing+3 => Storage.Shoes,
                _ => Storage.Accessory
            };
            if(Armory==0) return Storage.Pack;
            if(slot<Armory) return Storage.Armory;
            if(slot<Armory+Cannonballs) return Storage.Cannonballs;
            if(slot>=LootStart) return Storage.Loot;
            return slot==PlankSlot ? Storage.Planks : Storage.Linen;
        }

        internal bool Accepts(int slot,Stack stack)
        {
            if((uint)slot>=Capacity) return false;
            if(stack.Empty) return true;
            if(IsSailor && slot>=BaseKeys && slot<PackStart && slot>=KeyCount) return false;
            var group=Group(slot);
            return group switch {
                Storage.Pack => true,
                Storage.Armory => stack.Gear && !stack.Garment && !stack.Ornament,
                Storage.Cannonballs => stack.Kind==Item.Cannonball,
                Storage.Planks => stack.Kind==Item.Planks,
                Storage.Linen => stack.Kind==Item.Linen,
                Storage.Loot => (!stack.Gear || stack.Garment || stack.Ornament) && stack.Kind!=Item.Cannonball,
                _ => group==stack.Fit
            };
        }

        // Check both sides of a swap. Sliding a worn holster to another accessory
        // position keeps its keys active. Spare holsters never stack their grants.
        string AccessoryError(int slot,Stack incoming,Inventory other,int otherSlot)
        {
            if(!IsSailor || slot<Accessories || other==this && otherSlot>=Accessories) return null;
            int old=slots[slot].PistolSlots, next=incoming.PistolSlots;
            if(incoming.Ornament)
                for(int i=Accessories;i<Personal;i++)
                    if(i!=slot && slots[i].Ornament && WardrobeItems.Anchor(slots[i].Kind)==WardrobeItems.Anchor(incoming.Kind))
                        return "Already wearing "+slots[i].Name;
            if(next>0 && old==0 && Holster>=0) return "Already wearing a pistol strap";
            for(int i=old-1;i>=next;i--)
                if(!slots[BaseKeys+i].Empty) return "Empty pistol slot "+KeyLabel(BaseKeys+i)+" first";
            return null;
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
            int start=LootStart;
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

        internal static string MoveError(Inventory src,int from,Inventory dst,int to,bool single=false)
        {
            const string invalid="Incompatible or full slot";
            if(src==null || dst==null || (uint)from>=src.Capacity || (uint)to>=dst.Capacity ||
               (src==dst && from==to)) return invalid;
            var held=src[from];
            var other=dst[to];
            if(held.Empty || !dst.Accepts(to,held)) return invalid;
            if(!other.Empty && (held.Kind==other.Kind && held.Spent==other.Spent && held.Style==other.Style
                ? other.Count>=held.Limit : single || !src.Accepts(from,other))) return invalid;
            return src.AccessoryError(from,other,dst,to) ?? dst.AccessoryError(to,held,src,from);
        }

        internal static bool Move(Inventory src,int from,Inventory dst,int to,bool single=false)
        {
            if(MoveError(src,from,dst,to,single)!=null) return false;
            var held=src[from];
            var other=dst[to];
            if(other.Empty || held.Kind==other.Kind && held.Spent==other.Spent && held.Style==other.Style)
            {
                int take=System.Math.Min(single ? 1 : held.Count,held.Limit-other.Count);
                src.slots[from]=new Stack(held.Kind,held.Count-take,held.Spent,held.Style);
                dst.slots[to]=new Stack(held.Kind,other.Count+take,held.Spent,held.Style);
            }
            else
            {
                src.slots[from]=other;
                dst.slots[to]=held;
            }
            src.Revision++;
            if(src!=dst) dst.Revision++;
            return true;
        }

        // The player must draw the stack. A physician draws only from ship loot.
        internal int RumInHold()
        {
            if(Armory==0) return -1;
            for(int i=LootStart;i<Capacity;i++) if(slots[i].Kind==Item.RumBottle) return i;
            return -1;
        }

        internal bool SpendRum(int slot)
        {
            if((uint)slot>=Capacity || slots[slot].Kind!=Item.RumBottle ||
                (Armory==0 ? !IsSailor || slot>=KeyCount : slot<LootStart)) return false;
            slots[slot]=new Stack(Item.RumBottle,slots[slot].Count-1);
            Revision++;
            return true;
        }

        // Only weapons, wearable kit, ammunition and repair stores survive ransom.
        internal bool ForfeitLoot()
        {
            bool changed=false;
            for(int i=0;i<slots.Length;i++)
            {
                var stack=slots[i];
                if(stack.Empty || Stack.IsWeapon(stack.Kind) || stack.Garment || stack.Fit==Storage.Accessory ||
                    stack.Kind is Item.Cannonball or Item.MusketAmmo or
                    Item.PistolAmmo or Item.Planks or Item.Linen) continue;
                slots[i]=default;
                changed=true;
            }
            if(changed) Revision++;
            return changed;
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
                slots[i]=type<128 ? new Stack((Item)type,count,spent) :
                    new Stack((Item)((int)Item.Hat+(type&3)),count,false,(byte)((type-128)>>2));
            }
        }

        internal void Write(Unity.Netcode.FastBufferWriter writer)
        {
            writer.WriteValueSafe(Revision);
            foreach(var stack in slots)
            {
                // The upper half of the item byte encodes a garment set and one of four slots.
                writer.WriteValueSafe(stack.Style==0 ? (byte)stack.Kind :
                    (byte)(128+(stack.Style<<2)+(stack.Kind-Item.Hat)));
                writer.WriteValueSafe((byte)stack.Count);
                writer.WriteValueSafe(stack.Spent);
            }
        }
    }
}
