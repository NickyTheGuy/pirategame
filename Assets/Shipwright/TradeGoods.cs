namespace PirateGame.Shipwright
{
    internal static class TradeGoods
    {
        // Relative trade order only. No prices or sale mechanics yet.
        internal static int CropRank(Item item) => item switch {
            Item.Cocoa=>3, Item.Tobacco=>2, Item.Sugar=>1, _=>0
        };

        internal static bool HasModel(Item item) => item is Item.Cannonball or Item.Coins or
            Item.Cocoa or Item.Tobacco or Item.Sugar or Item.RumBottle or Item.MusketAmmo or
            Item.PistolAmmo or Item.Planks or Item.Linen or Item.Ruby or Item.Emerald or Item.Sapphire;

        // Stable for one ship's lifetime, including a second boarding.
        // Independent of the combat random stream and the order of collection.
        internal static Inventory Load(Freight kind,int ship,int generation,int source)
        {
            var roll=new System.Random(unchecked(1754+ship*739+generation*1543+source*71));
            int tier=ship/2;
            Stack Lot(Item item,int min,int spread,int bonus=1) =>
                new(item,min+roll.Next(spread)+tier*bonus);
            return kind switch {
                Freight.CashCrops=>Inventory.Parcel(Lot(Item.Cocoa,2,3),Lot(Item.Tobacco,4,4),Lot(Item.Sugar,6,5,2)),
                Freight.Rum=>Inventory.Parcel(Lot(Item.RumBottle,5,5,2)),
                Freight.Munitions=>Inventory.Parcel(Lot(Item.Cannonball,8,9,5),Lot(Item.MusketAmmo,5,5,2),
                    Lot(Item.PistolAmmo,7,6,2)),
                Freight.NavalStores=>Inventory.Parcel(Lot(Item.Planks,4,5,2),Lot(Item.Linen,3,5)),
                Freight.TreasureChest=>Inventory.Parcel(Lot(Item.Coins,7,8,2),Lot(Item.Ruby,1,3),
                    Lot(Item.Emerald,1,3),Lot(Item.Sapphire,1,3)),
                _=>throw new System.ArgumentOutOfRangeException(nameof(kind))
            };
        }
    }
}
