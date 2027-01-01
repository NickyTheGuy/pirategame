using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Original slot illustrations in a 64 by 64 design space.
    internal static class ItemArt
    {
        internal static string FirearmAsset(Item item) => item switch
        {
            Item.Flintlock or Item.Musket or Item.Cutlass => "Issue",
            Item.FineFlintlock or Item.FineMusket or Item.FineCutlass => "Purchase",
            Item.OfficerFlintlock or Item.OfficerMusket or Item.OfficerCutlass => "Presentation", _ => null
        };

        internal static bool HasIcon(Item item) => Stack.IsWeapon(item) || TradeGoods.HasModel(item);
        internal static Texture2D Icon(Item item)
        {
            if(TradeGoods.HasModel(item)) return Resources.Load<Texture2D>("ItemIcons/"+item);
            string prefix=Stack.IsCutlass(item) ? "Cutlass" : Stack.IsMusket(item) ? "Musket" : "";
            return Resources.Load<Texture2D>("ItemIcons/"+prefix+FirearmAsset(item));
        }

        const int Shadow=0x081E29, Gold=0xE9A745, Sun=0xFFE39C, Wood=0xB56636,
            Rust=0x753624, Steel=0xA3C5CB, Light=0xF7F6D2, Iron=0x496875, Teal=0x35BDAA;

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

        internal static void Draw(Chart c,Item item,int x,int y,int size=64)
        {
            if(new Stack(item).Garment) size=64;
            int Fit(int n) => size>=64 ? n : Mathf.RoundToInt(n*(size-6)/64f);
            void Dot(int u,int v,int r,int color) => c.Disc(x+Fit(u),y+Fit(v),Fit(r),color);
            void Bar(int u,int v,int a,int b,int w,int color) => c.Line(x+Fit(u),y+Fit(v),x+Fit(a),y+Fit(b),Fit(w),color);
            void Box(int u,int v,int w,int h,int color) => c.Box(x+Fit(u),y+Fit(v),Fit(w),Fit(h),color);
            void Shape(int color,params int[] points)
            {
                for(int i=0;i<points.Length;i+=2) { points[i]=x+Fit(points[i]); points[i+1]=y+Fit(points[i+1]); }
                c.Shape(color,points);
            }
            if(new Stack(item).Ornament)
            {
                if(item==Item.ReadingSpectacles)
                {
                    for(int j=-1;j<=1;j+=2){ Dot(j*12,0,11,Gold); Dot(j*12,0,8,Teal); }
                    Bar(-3,-2,3,-2,3,Gold);
                }
                else if(item is Item.HoopLeft or Item.HoopRight or Item.EmeraldSignet or Item.TwistedCuff)
                {
                    Dot(0,1,17,Gold); Dot(0,1,13,Shadow); Dot(0,-14,6,item==Item.EmeraldSignet ? Teal : Light);
                    if(item==Item.EmeraldSignet) Box(-8,-19,16,11,Teal);
                }
                else if(item==Item.LeatherEyepatch)
                {
                    Bar(-21,-17,21,8,4,Wood);
                    Dot(-1,0,15,Wood); Dot(-1,0,12,Shadow); Bar(-8,-6,6,-4,2,Iron);
                }
                else if(item is Item.CaptainsBaldric or Item.BroadCrossbelt or Item.SatchelStrap)
                {
                    Bar(-18,18,18,-18,11,Wood);Bar(-18,20,20,-18,3,Rust);
                    Shape(Gold,-12,0,0,-12,12,0,0,12); Shape(Rust,-6,0,0,-6,6,0,0,6);
                }
                else if(item is Item.CoiledLine or Item.BlockTackle or Item.FuseLine)
                {
                    for(int i=-1;i<=1;i++) { Dot(i*7,2,14,Sun); Dot(i*7,2,10,Wood); }
                    Bar(-8,3,16,-16,4,Gold); Dot(16,-16,5,item==Item.FuseLine?Rust:Steel);
                }
                else if(item==Item.SilverRosette)
                {
                    for(int i=-1;i<=1;i++) for(int j=-1;j<=1;j++)
                        if(i*j==0) Dot(i*11,j*11,8,Steel);
                    Dot(0,0,9,Light); Dot(0,0,6,Gold);
                }
                else if(item is Item.SwordFrog or Item.PistolFrog)
                {
                    Bar(-14,19,14,-18,7,Steel); Bar(-4,-15,16,1,5,Gold);
                    Shape(Wood,-21,-2,-6,-2,5,10,-13,22);
                    Bar(-16,0,0,12,4,Gold);
                }
                else if(item==Item.LinenRolls)
                {
                    for(int x0=-10;x0<=10;x0+=10){ Bar(x0-6,14,x0+6,-14,9,Light);Dot(x0+6,-14,4,Steel); }
                    Bar(-15,-6,13,6,5,Wood);
                }
                else if(item is Item.OakMallet or Item.AdzeLoop or Item.LoopChisels or Item.BibChisels or Item.BrassRule or Item.Farshore)
                {
                    Bar(-14,20,10,-15,7,Wood);
                    Bar(-4,-20,19,-4,14,item==Item.OakMallet ? Gold : Steel);
                }
                else if(item is Item.SurgeonsBag or Item.PowderBox)
                {
                    Bar(-18,10,14,-20,7,Wood);Box(-22,1,36,18,Wood);Box(-23,-1,38,8,Rust);Box(-8,3,7,7,Gold);
                }
                else
                {
                    Bar(-14,-16,0,12,3,Wood);Bar(14,-16,0,12,3,Wood);Dot(0,10,10,Gold);Dot(0,10,7,Teal);
                }
                return;
            }
            switch(item)
            {
                case Item.Hat: case Item.Shirt: case Item.Pants: case Item.Shoes:
                    Silhouette(c,new Stack(item).Fit,x,y,item switch {
                        Item.Hat=>0xF66854, Item.Shirt=>0x53E2C8, Item.Pants=>0xFFCB65, _=>0x86AFFF });
                    if(item==Item.Shirt) { Bar(-6,-17,0,-10,3,Light); Bar(6,-17,0,-10,3,Light); }
                    if(item==Item.Hat) Bar(-12,-5,12,-5,3,Gold);
                    if(item==Item.Pants) Box(-3,-18,6,5,Wood);
                    if(item==Item.Shoes) for(int i=-1;i<=1;i+=2) Box(9*i-6,-6,8,4,Gold);
                    break;
                case Item.SingleStrap: case Item.TripleStrap: case Item.FourStrap:
                    int seats=new Stack(item).PistolSlots;
                    int lining=seats==1 ? Wood : seats==3 ? Teal : 0xD34749;
                    Bar(-20,6,14,-21,8,Shadow);
                    Bar(-20,4,14,-23,6,lining);
                    if(seats==4) Bar(20,4,-14,-23,6,lining);
                    Box(-26,-5,52,12,Shadow);
                    Box(-26,-6,52,8,Rust);
                    for(int j=0;j<seats;j++)
                    {
                        int centre=(2*j-seats+1)*7;
                        int w=seats==1 ? 10 : 6;
                        Shape(Shadow,centre-w,-6,centre+w,-6,centre+w-2,20,centre,23,centre-w+2,20);
                        Box(centre-w+2,-4,w*2-4,22,lining);
                        Box(centre-w,-5,2*w,4,Sun);
                        Dot(centre,5,2,Gold);
                    }
                    break;
                case Item.PistolHolster:
                    // Two stitched leather sockets on a brass-buckled belt.
                    Box(-27,-15,54,13,Shadow);
                    Box(-27,-17,54,11,Rust);
                    Box(-27,-17,54,3,Wood);
                    for(int d=-1;d<=1;d+=2)
                    {
                        Shape(Shadow,d*5,-12,d*26,-12,d*19,21,d*12,26,d*6,23);
                        Shape(Rust,d*5,-13,d*25,-13,d*17,20,d*12,23,d*7,20);
                        Shape(Wood,d*7,-10,d*22,-10,d*16,17,d*12,20,d*9,17);
                        Bar(d*19,-6,d*14,15,2,Gold);
                        Bar(d*6,-11,d*25,-11,4,Sun);
                        Bar(d*6,-6,d*23,-6,5,Rust);
                        Dot(d*13,-6,2,Gold);
                    }
                    Box(-7,-19,14,14,Gold); Box(-4,-16,8,8,Shadow);
                    Box(-1,-13,7,2,Sun);
                    break;
                case Item.Spyglass:
                    Bar(-23,19,21,-17,13,Shadow);
                    Bar(-24,17,20,-19,10,Gold);
                    Bar(-21,12,17,-19,3,Sun);
                    Bar(-13,2,-5,11,5,Wood);
                    Bar(-5,4,18,-15,18,Rust);
                    Bar(-5,2,18,-17,15,Wood);
                    Bar(-8,0,14,-18,4,Gold);
                    Bar(-12,-4,0,10,4,Sun);
                    Bar(9,-24,24,-6,7,Gold);
                    Bar(13,-24,27,-8,4,Sun);
                    Bar(16,-23,28,-9,4,Teal);
                    Bar(-28,11,-19,22,4,Sun);
                    break;
                case Item.Hammer:
                    Bar(-18,23,8,-12,11,Shadow); Bar(-19,21,7,-13,8,Wood);
                    Bar(-20,19,4,-12,3,Gold);
                    Bar(-5,-24,22,-4,22,Shadow); Bar(-6,-24,21,-4,18,Wood);
                    Bar(-9,-18,17,1,5,Rust); Bar(-1,-20,17,-7,3,Gold);
                    for(int i=0;i<2;i++)
                    {
                        int u=i*20,v=i*15;
                        Bar(3+u,-28+v,-9+u,-13+v,6,Iron);
                        Bar(2+u,-28+v,-5+u,-19+v,3,Steel);
                    }
                    break;
                case Item.Lantern:
                    Dot(0,-21,9,Gold); Dot(0,-21,6,Ink);
                    Shape(Wood,-20,-9,-9,-19,9,-19,20,-9);
                    Box(-16,-10,32,30,Gold); Box(-12,-8,24,25,0xFF8434);
                    Shape(Sun,-10,8,1,-8,3,1,7,-3,10,8,5,16,-6,16);
                    Dot(0,10,5,Light);
                    Bar(-16,-10,-12,20,4,Rust); Bar(16,-10,12,20,4,Rust);
                    Box(-20,-12,40,4,Sun); Box(-18,17,36,6,Wood); Box(-20,22,40,4,Sun);
                    break;
                case Item.Compass:
                    Dot(0,-22,9,Gold); Dot(0,-22,6,Ink);
                    Dot(0,2,26,Wood); Dot(0,0,25,Sun); Dot(0,0,22,Gold);
                    Dot(0,0,20,Shadow); Dot(0,0,18,Light);
                    for(int i=0;i<8;i++)
                    {
                        float a=i*UnityEngine.Mathf.PI/4;
                        Dot((int)(15*UnityEngine.Mathf.Sin(a)),(int)(15*UnityEngine.Mathf.Cos(a)),1,Iron);
                    }
                    Shape(0xC54227,-5,-3,9,-17,5,3);
                    Shape(Iron,-5,-3,-9,17,5,3); Dot(0,0,4,Gold); Dot(0,0,2,Shadow);
                    break;
                case Item.Silk:
                    Shape(0x913B42,-27,3,4,-19,26,-9,26,10,-4,25,-27,15);
                    Shape(0xE66C62,-27,3,4,-19,26,-9,-4,11);
                    Bar(-25,10,-3,18,3,0xE66C62); Bar(-2,18,24,4,3,0xE66C62);
                    Bar(-13,-6,11,2,6,Sun); Bar(10,1,10,18,6,Gold);
                    Dot(6,-16,9,0xE66C62); Dot(6,-16,5,0x913B42); Dot(6,-16,2,Sun);
                    break;
                case Item.Pearls:
                    for(int i=0;i<12;i++)
                    {
                        float a=i*UnityEngine.Mathf.PI/6;
                        int u=(int)(22*UnityEngine.Mathf.Cos(a)),v=(int)(17*UnityEngine.Mathf.Sin(a));
                        Dot(u,v,6,Steel); Dot(u-2,v-2,3,Light);
                    }
                    Dot(0,17,7,Gold); Dot(0,17,4,Teal); break;
            }
        }
        const int Ink=0x12333D;
    }
}
