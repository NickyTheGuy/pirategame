using System;
using static PirateGame.Shipwright.UpgradeMenu;

namespace PirateGame.Shipwright
{
    // Painted harbour behind the transparent inspection viewport.
    static class Harbour
    {
        static int Mix(int a,int b,float t)
        {
            int Channel(int n) => (int)(((a>>n)&255)*(1-t)+((b>>n)&255)*t);
            return Channel(16)<<16 | Channel(8)<<8 | Channel(0);
        }

        static void Sail(Chart c,int x,int y,int scale)
        {
            int U(int u)=>x+u*scale/100;
            int V(int u)=>y+u*scale/100;
            c.Shape(0x327D84,U(-69),V(-16),U(63),V(-12),U(44),y,U(-43),y);
            c.Line(U(-85),V(-26),U(49),V(-9),2,0x5D7274);
            c.Line(U(-46),V(-8),U(36),V(-6),3,0xE59848);
            for(int m=0;m<2;m++)
            {
                int a=m*45-18,h=m==0?125:94;
                c.Line(U(a),V(-h),U(a),V(-10),2,0x81735B);
                c.Line(U(a),V(-h),U(-75),V(-21),1,0x698787);
                for(int i=0;i<3;i++)
                {
                    int top=-h+16+i*(h-35)/3,w=12+i*4,b=top+(h-37)/3;
                    c.Shape(0xFFF9D7,U(a-w),V(top),U(a+w),V(top),U(a+w+3),V(b),U(a-2),V(b-3),U(a-w-5),V(b));
                    c.Shape(0xFFE1A5,U(a-w),V(top),U(a-w-5),V(b),U(a-w+4),V(b-2));
                    c.Line(U(a-w-3),V(top),U(a+w+3),V(top),2,0x8B8160);
                }
                c.Shape(0xEA5733,U(a),V(-h),U(a+22),V(-h+5),U(a),V(-h+9));
            }
            c.Shape(0xFFF6D3,U(-29),V(-85),U(-74),V(-27),U(-39),V(-31));
            c.Line(U(-64),y,U(57),y,2,0xE6FFFF);
        }

        static void Palm(Chart c,int x,int y,int h)
        {
            int u=x+h/6,v=y-h;
            c.Shape(0x935731,x-h/15,y,x+h/15,y,u+h/35,v,u-h/35,v);
            for(int i=0;i<9;i++)
            {
                double ang=i*2*Math.PI/9;
                int dx=(int)(Math.Cos(ang)*h*.63),dy=(int)(Math.Sin(ang)*h*.39);
                int col=i%3==0?0x218C68:i%3==1?0x40AF5D:0x147D69;
                c.Shape(col,u,v,u+dx/2-dy/5,v+dy/2-h/6,u+dx,v+dy+h/10,u+dx/2+dy/5,v+dy/2);
            }
        }

        public static void Paint(Chart c,bool crew)
        {
            int horizon=crew?441:465;
            for(int y=88;y<horizon;y+=5)
                c.Box(0,y,Width,6,Mix(0x36B8E6,0xFFF6C6,(y-88f)/(horizon-88)));
            // Backlit clouds, gulls and distant headlands.
            for(int i=0;i<8;i++)
            {
                int x=i*196-28,y=232+i*79%131;
                for(int j=0;j<5;j++)
                    c.Disc(x+j*32,y,22+(i*13+j*33)%36,0xFFFBE6);
                c.Shape(0xFFFBE6,x-101,y+18,x+182,y-8,x+224,y+24,x+36,y+33);
            }
            for(int i=0;i<8;i++)
            {
                int x=176+i*121,y=169+i*23%91;
                c.Shape(0x367991,x-15,y-6,x-5,y-5,x,y,x+10,y-8,x+18,y-8,x+6,y-3,x,y+5);
            }
            for(int i=0;i<11;i++)
            {
                int x=i*144-60,y=horizon-49-(i*41%90);
                c.Shape(0x7FBCB1,x-143,horizon,x-14,y+11,x+21,y,x+44,y+20,x+170,horizon);
                c.Shape(0x66B2A3,x+21,y,x+44,y+20,x+170,horizon,x+6,horizon,x+32,y+30);
            }
            for(int y=horizon;y<Height;y+=4)
                c.Box(0,y,Width,5,Mix(0x028FAF,0x65E8CB,Math.Min(1,(y-horizon)/190f)));
            for(int i=0;i<290;i++)
            {
                int x=i*347%1360,y=horizon+i*61%203,w=4+(i*7%35);
                c.Shape(i%5==0?0xFCFFF0:i%2==0?0x76E8DB:0x30B5BF,x,y,x+w,y-1,x+w+6,y+1,x+5,y+2);
            }
            int coast=crew?834:714;
            c.Shape(0x419662,coast-48,horizon+9,coast+39,horizon-73,coast+136,horizon-81,coast+239,horizon+11);
            c.Shape(0xFFDC8F,coast-80,horizon+13,coast+123,horizon-14,coast+300,horizon+15);
            for(int i=0;i<5;i++)
            {
                int x=coast+i*29,y=horizon-28-i*7%25;
                c.Box(x,y,29,30,0xFFF4CE);
                c.Box(x+8,y+8,9,17,0x408DA3);
                c.Shape(0xE8683E,x-5,y,x+15,y-14,x+34,y);
            }
            Palm(c,coast+72,horizon-12,112);
            Palm(c,coast-5,horizon+5,71);
            Sail(c,crew?433:151,horizon+41,crew?118:93);
            if(!crew) return;

            // Pier and rope railing recede towards the water.
            for(int i=0;i<=16;i++)
            {
                int x=340+i*37;
                int y=567+i*(16-i)/2;
                c.Line(x,y,x+37,567+(i+1)*(15-i)/2,8,0x885525);
                c.Line(x,y-3,x+37,564+(i+1)*(15-i)/2,3,0xEDB059);
            }
            for(int i=0;i<4;i++)
            {
                int x=348+i*189;
                c.Box(x-21,534,42,126,0x8D4C2C);
                c.Box(x-19,535,19,125,0xC37337);
                c.Box(x-16,536,6,120,0xE49749);
                for(int k=0;k<4;k++) c.Line(x-24,551+7*k,x+24,555+7*k,6,0xEBB25D);
                c.Box(x-22,530,44,8,0xFFD386);
            }
            for(int i=0;i<8;i++)
            {
                int y=632+i*18+i*i*2;
                c.Box(0,y,Width,22+4*i,0xA95B35);
                c.Box(0,y+3,Width,18+4*i,i%2==0?0xE79B54:0xF5B865);
                c.Box(0,y+3,Width,2,0xFFD28B);
                for(int j=0;j<12;j++)
                {
                    int x=j*139+(i*79)%151;
                    c.Line(x,y+10+j*7%11,x+68,y+10+j*7%11,1,0xCA803E);
                }
                int joint=348+(i*178)%483;
                c.Line(joint,y,joint+12,y+22+4*i,3,0xA95B35);
                c.Disc(joint-8,y+11,2,0x8A4D28);
            }
            // Sagging line with bright signal flags.
            for(int i=0;i<22;i++)
            {
                int x=-6+i*65;
                int Drop(int n)=>87+(int)(Math.Sin(n*.44)*31)+18;
                int y=Drop(i),v=Drop(i+1);
                c.Line(x,y,x+65,v,3,0x926033);
                int col=i%4==0?0xEC5632:i%4==1?0xFFBB31:i%4==2?0xFFF1BD:0x079386;
                c.Shape(col,x+6,y+1,x+56,v+1,x+40,(v+y)/2+40);
            }
        }
    }
}
