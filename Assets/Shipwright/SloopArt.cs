using System;
using static PirateGame.Shipwright.UpgradeMenu;

namespace PirateGame.Shipwright
{
    // Icons for slot selectors and the refit controls.
    static class SloopArt
    {
        public static void Wheel(Chart c,int x,int y)
        {
            c.Disc(x,y,22,Gold); c.Disc(x,y,18,Paper);
            for(int i=0;i<8;i++)
            {
                int u=x+(int)Math.Round(29*Math.Cos(i*Math.PI/4));
                int v=y+(int)Math.Round(29*Math.Sin(i*Math.PI/4));
                c.Line(x,y,u,v,3,Gold); c.Disc(u,v,3,Gold);
            }
            c.Disc(x,y,8,Gold); c.Disc(x,y,4,Paper);
        }

        public static void Icon(Chart c,Part p,int x,int y,int col)
        {
            void L(int a,int b,int d,int e,int w=3) => c.Line(x+a,y+b,x+d,y+e,w,col);
            void B(int a,int b,int w,int h) => c.Box(x+a,y+b,w,h,col);
            void D(int a,int b,int r) => c.Disc(x+a,y+b,r,col);
            switch (p)
            {
                case Part.Workshop:
                    L(-12,14,8,-10,5); L(0,-16,15,-3,8); L(-13,-7,8,14); D(-12,-8,4); break;
                case Part.Pumps:
                    c.Shape(col,x,y-17,x+10,y-2,x+10,y+4,x+5,y+10,x-5,y+10,x-10,y+4,x-10,y-2);
                    L(-15,15,15,15); break;
                case Part.Infirmary:
                    B(-5,-15,10,30); B(-15,-5,30,10); break;
                case Part.Galley:
                    B(-12,-2,24,12); B(-8,10,16,3); B(-17,-3,34,3);
                    for(int i=-8;i<=8;i+=8) { L(i,-7,i+2,-11,2); L(i+2,-11,i,-16,2); }
                    break;
                case Part.Magazine:
                    D(0,-8,7); D(-8,6,7); D(8,6,7); B(-17,14,34,2); break;
                case Part.Hold:
                    B(-14,-14,28,3); B(-14,11,28,3); B(-14,-14,3,28); B(11,-14,3,28);
                    L(-12,-12,12,12); L(-12,12,12,-12); break;
                case Part.Merchant: case Part.Racing: case Part.Storm:
                    L(-4,-16,-4,12); L(-15,13,14,13);
                    c.Shape(col,x-1,y-16,x+15,y+8,x-1,y+8);
                    if (p != Part.Storm) c.Shape(col,x-8,y-9,x-16,y+8,x-8,y+8);
                    if (p == Part.Racing) L(-4,-15,-15,-15);
                    break;
                default:
                    L(-14,4,p==Part.Long ? 18 : 12,-8,p==Part.Heavy ? 12 : 8);
                    D(-6,8,7); c.Disc(x-6,y+8,3,Paper); B(2,8,14,3); break;
            }
        }
    }
}
