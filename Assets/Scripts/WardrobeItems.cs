namespace PirateGame
{
    // Wire IDs. A garment keeps its cut when traded or put into a chest.
    internal static class WardrobeItems
    {
        internal static readonly string[] Looks={"","Player","SailorA","SailorB","GunnerA","GunnerB",
            "ShipwrightA","ShipwrightB","PhysicianA","PhysicianB","Privateer"};
        static readonly string[] Labels={"","Captain","Deck","Tar","Powder","Gunner","Yard","Carpenter","Surgeon","Physician","Privateer"};
        internal static string Label(byte style)=>Labels[style];
        internal static string Piece(Item kind)=>kind switch {
            Item.ReadingSpectacles => "Reading-Spectacles",
            Item.SilverRosette => "Silver-Rosette",
            Item.GuineaFob => "Guinea-Fob",
            Item.LeatherEyepatch => "Leather-Eyepatch",
            Item.HoopLeft => "Hoop-Left",
            Item.HoopRight => "Hoop-Right",
            Item.GuineaPendant => "Guinea-Pendant",
            Item.WatchChain => "Watch-Chain",
            Item.EmeraldSignet => "Emerald-Signet",
            Item.TwistedCuff => "Twisted-Cuff",
            Item.CaptainsBaldric => "Captains-Baldric",
            Item.BroadCrossbelt => "Broad-Crossbelt",
            Item.SatchelStrap => "Satchel-Strap",
            Item.CoiledLine => "Coiled-Line",
            Item.BlockTackle => "Block-Tackle",
            Item.SurgeonsBag => "Surgeons-Bag",
            Item.LinenRolls => "Linen-Rolls",
            Item.PowderBox => "Powder-Box",
            Item.FuseLine => "Fuse-Line",
            Item.LoopChisels => "Loop-Chisels",
            Item.BibChisels => "Bib-Chisels",
            Item.OakMallet => "Oak-Mallet",
            Item.AdzeLoop => "Adze-Loop",
            Item.BrassRule => "Brass-Rule",
            Item.PistolFrog => "Pistol-Frog",
            Item.SwordFrog => "Sword-Frog",
            Item.Farshore => "Farshore",
            _ => null
        };
        internal static Item Anchor(Item kind)=>kind switch {
            Item.ReadingSpectacles or Item.LeatherEyepatch => Item.ReadingSpectacles,
            Item.GuineaFob or Item.WatchChain => Item.GuineaFob,
            Item.CaptainsBaldric or Item.BroadCrossbelt or Item.SatchelStrap => Item.CaptainsBaldric,
            Item.CoiledLine or Item.BlockTackle or Item.FuseLine => Item.CoiledLine,
            Item.SurgeonsBag or Item.PowderBox => Item.SurgeonsBag,
            Item.LoopChisels or Item.BibChisels => Item.LoopChisels,
            Item.OakMallet or Item.AdzeLoop or Item.BrassRule or Item.Farshore => Item.OakMallet,
            _ => kind
        };
        internal static Item[] Extras(int look)=>look switch {
            1 => new[] { Item.SilverRosette, Item.CaptainsBaldric, Item.SwordFrog, Item.EmeraldSignet },
            2 => new[] { Item.CoiledLine, Item.TwistedCuff, Item.HoopLeft },
            3 => new[] { Item.BlockTackle, Item.SwordFrog },
            4 => new[] { Item.LeatherEyepatch, Item.BroadCrossbelt, Item.PowderBox, Item.FuseLine, Item.HoopRight },
            5 => new[] { Item.BroadCrossbelt, Item.PowderBox, Item.BrassRule, Item.FuseLine, Item.GuineaFob },
            6 => new[] { Item.BibChisels, Item.OakMallet },
            7 => new[] { Item.GuineaPendant, Item.AdzeLoop, Item.LoopChisels },
            8 => new[] { Item.WatchChain, Item.SatchelStrap, Item.SurgeonsBag, Item.LinenRolls, Item.SwordFrog },
            9 => new[] { Item.ReadingSpectacles, Item.SatchelStrap, Item.SurgeonsBag, Item.LinenRolls, Item.HoopRight },
            10 => new[] { Item.Farshore, Item.EmeraldSignet, Item.HoopRight },
            _ => System.Array.Empty<Item>()
        };
        internal static byte HireStyle(int role,int appearance) => role==3 ? (byte)(appearance==7 ? 9 : 8) :
            (byte)(2+role*2+((appearance/4)&1));
        internal static int HireFace(int role,int appearance) => role==3 && appearance==7 ? 4 : (role+appearance/4)%4;
        static readonly int[] PlayerFaces={3,5,0,6,1,4,2,7};
        internal static int PlayerFace(ulong client) => PlayerFaces[(int)((client+7)%8)];
    }

    internal sealed partial class Inventory
    {
        // Only fitted slots are public. Spare accessories and stored clothing stay private.
        internal ulong Attire
        {
            get
            {
                ulong value=0;
                for(int i=0;i<4;i++)
                {
                    var stack=slots[Clothing+i];
                    if(!stack.Empty) value|=(ulong)(stack.Style==0?1:stack.Style)<<(4*i);
                }
                for(int i=0;i<AccessoryCount;i++)
                {
                    var s=slots[Accessories+i];
                    if(s.Ornament) value|=(ulong)s.Kind<<(16+8*i);
                }
                return value;
            }
        }
        internal void Issue(byte style)
        {
            // Some working outfits are intentionally hatless.
            for(int i=0;i<4;i++)
                if(i!=0 || style is not (5 or 7 or 8))
                    slots[Clothing+i]=new Stack((Item)((int)Item.Hat+i),style:style);
            int slot=Accessories;
            foreach(var k in WardrobeItems.Extras(style))
            {
                while(slot<Personal && !slots[slot].Empty) slot++;
                if(slot<Personal) slots[slot++]=new Stack(k);
            }
        }
        internal static Inventory Recruit(byte style)
        {
            var bag=Hire();
            bag.slots[Pistol]=new Stack(Item.Flintlock);
            bag.slots[Melee]=new Stack(Item.Cutlass);
            bag.Issue(style);
            return bag;
        }
    }
}
