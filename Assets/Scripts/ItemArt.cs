using PirateGame.Shipwright;

namespace PirateGame
{
    // Original slot illustrations in a 64 by 64 design space.
    internal static class ItemArt
    {
        const int Shadow=0x081E29, Gold=0xE9A745, Sun=0xFFE39C, Wood=0xB56636,
            Rust=0x753624, Steel=0xA3C5CB, Light=0xF7F6D2, Iron=0x496875, Teal=0x35BDAA;
        internal static void Draw(Chart c,Item item,int x,int y)
        {
            void Dot(int u,int v,int r,int color) => c.Disc(x+u,y+v,r,color);
            void Bar(int u,int v,int a,int b,int w,int color) => c.Line(x+u,y+v,x+a,y+b,w,color);
            void Box(int u,int v,int w,int h,int color) => c.Box(x+u,y+v,w,h,color);
            void Shape(int color,params int[] points)
            {
                for(int i=0;i<points.Length;i+=2) { points[i]+=x; points[i+1]+=y; }
                c.Shape(color,points);
            }
            void Ball(int u,int v)
            {
                Dot(u,v,14,Shadow); Dot(u,v-1,12,Iron);
                Dot(u+3,v+2,9,0x253F51); Dot(u-5,v-6,4,Steel); Dot(u-6,v-7,2,Light);
            }
            void Coin(int u,int v)
            {
                Dot(u,v+3,12,Rust); Dot(u,v,12,Sun); Dot(u,v,10,Gold); Dot(u,v,7,0xC17821);
                Shape(Sun,u,v-6,u+3,v,u,v+6,u-3,v);
            }
            switch(item)
            {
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
                case Item.Cutlass:
                    Shape(Steel,-16,8,6,-11,25,-26,23,-13,15,-4,-8,16);
                    Shape(Light,-8,16,19,-10,25,-26,23,-12,16,-3);
                    Bar(-25,24,-12,10,8,Rust);
                    Bar(-26,21,-14,9,3,Wood);
                    Bar(-24,25,-12,27,4,Gold); Bar(-12,27,-4,18,4,Gold);
                    Bar(-22,1,-2,20,6,Gold); Bar(-20,-1,0,18,2,Sun);
                    Dot(-25,24,4,Sun);
                    break;
                case Item.Flintlock:
                    Dot(-1,7,9,Gold); Dot(-1,7,6,Ink);
                    Shape(Wood,-28,21,-22,3,-4,-6,19,-13,20,-5,-11,8,-16,24);
                    Bar(-21,4,-10,-1,5,Gold); Bar(-26,20,-16,24,6,Gold);
                    Bar(-14,1,26,-17,9,Iron); Bar(-15,-3,24,-21,3,Steel);
                    Bar(23,-23,28,-12,4,Sun); Bar(-10,-4,-15,-15,5,Gold);
                    Dot(-8,-3,5,Sun); Dot(-8,-3,2,Rust);
                    break;
                case Item.Cannonball: Ball(0,-11); Ball(-13,10); Ball(13,10); break;
                case Item.Coins: Coin(-10,7); Coin(-10,1); Coin(-10,-5); Coin(8,-13); Coin(10,10); break;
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
