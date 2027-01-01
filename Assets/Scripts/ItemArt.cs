using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    internal static class ItemArt
    {
        internal static string FirearmAsset(Item item) => item switch
        {
            Item.Flintlock or Item.Musket or Item.Cutlass => "Issue",
            Item.FineFlintlock or Item.FineMusket or Item.FineCutlass => "Purchase",
            Item.OfficerFlintlock or Item.OfficerMusket or Item.OfficerCutlass => "Presentation", _ => null
        };

        internal static Texture2D Icon(Item item,byte style=0)
        {
            if(item==Item.Empty) return null;
            string name;
            if(Stack.IsWeapon(item))
            {
                string prefix=Stack.IsCutlass(item) ? "Cutlass" : Stack.IsMusket(item) ? "Musket" : "";
                name=prefix+FirearmAsset(item);
            }
            else if(new Stack(item).Garment)
            {
                // Style zero wears the captain's cut. Identical shoe and hose sets share art.
                if(style==0) style=1;
                if(item==Item.Shoes)
                    style=style switch { 6=>3, 7=>2, 9 or 10=>8, _=>style };
                name=WardrobeItems.Label(style)+item;
            }
            else name=item.ToString();
            return Resources.Load<Texture2D>("ItemIcons/"+name);
        }

        internal static void Silhouette(Chart c,Storage fit,int x,int y,int color)
        {
            void Shape(params int[] points)
            {
                for(int i=0;i<points.Length;i+=2) { points[i]+=x; points[i+1]+=y; }
                c.Shape(color,points);
            }
            switch(fit)
            {
                case Storage.Hat:
                    Shape(-15,-3,-11,-11,-5,-14,5,-14,11,-11,15,-3,0,2);
                    Shape(-24,-9,-8,-3,0,2,8,-3,24,-9,19,5,8,10,0,14,-8,10,-19,5);
                    break;
                case Storage.Shirt:
                    Shape(-21,-8,-15,-15,-6,-18,0,-11,6,-18,15,-15,21,-8,14,1,11,-2,
                        12,18,-12,18,-11,-2,-14,1);
                    break;
                case Storage.Pants:
                    c.Box(x-12,y-18,24,4,color);
                    Shape(-12,-12,12,-12,15,18,4,18,0,-4,-4,18,-15,18);
                    break;
                case Storage.Shoes:
                    for(int dx=-9;dx<=9;dx+=18)
                    {
                        c.Box(x+dx-10,y-16,16,5,color);
                        c.Box(x+dx-8,y-9,12,18,color);
                        c.Disc(x+dx+4,y+11,6,color);
                        c.Box(x+dx-8,y+8,12,9,color);
                    }
                    break;
                case Storage.Accessory:
                    c.Line(x-13,y-9,x,y+5,3,color);
                    c.Line(x+13,y-9,x,y+5,3,color);
                    Shape(0,2,7,9,0,17,-7,9);
                    break;
            }
        }
    }
}
