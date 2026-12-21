using System;
using System.Collections.Generic;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Original low-poly inspection model. One indexed-by-order triangle stream,
    // rebuilt on fitting, deck or crew changes only. It never touches DeckSession.
    public sealed partial class ShipModel
    {
        public struct Face
        {
            public V A,B,C;
            public int Color;
        }

        public readonly List<Face> Faces = new List<Face>(20000);
        const int Pine=0xD79151, Oak=0x955033, Dark=0x4B2830, Tar=0x20202C,
            Brass=0xF9AF47, Gold=0xFFDC83, Hull=0x126072, Rail=0x133848,
            Cloth=0xFFEDD0, Red=0xC94635, Iron=0x364354, Lamp=0xFFDA74;
        static readonly V X=V.UnitX,Y=V.UnitY,Z=V.UnitZ;
        static readonly V Sun=V.Normalize(new V(-.43f,.82f,.45f));
        const float Tau=(float)(2*Math.PI);
        static float Sin(float a) => (float)Math.Sin(a);
        static float Cos(float a) => (float)Math.Cos(a);
        static V P(float x,float y,float z) => new V(x,y,z);
        static int Tint(int c,float light)
        {
            int Tone(int shift) => Math.Min(255,(int)(((c>>shift)&255)*light));
            return Tone(16)<<16 | Tone(8)<<8 | Tone(0);
        }

        void Tri(V a,V b,V c,int rgb)
        {
            var n=V.Cross(b-a,c-a);
            if (n.LengthSquared()<1e-13f) return;
            n=V.Normalize(n);
            float lit=.70f + .13f*n.Y + .36f*Math.Max(0,V.Dot(n,Sun));
            Faces.Add(new Face{A=a,B=b,C=c,Color=rgb==Lamp ? Lamp : Tint(rgb,lit)});
        }

        void Quad(V a,V b,V c,V d,int color)
        {
            Tri(a,b,c,color); Tri(a,c,d,color);
        }

        void Block(V p,V u,V v,V w,int color)
        {
            void Side(V s,V a,V b)
            {
                var o=p+s;
                Quad(o-a-b,o+a-b,o+a+b,o-a+b,color);
            }
            Side(w,u,v); Side(-w,v,u);
            Side(u,v,w); Side(-u,w,v);
            Side(v,w,u); Side(-v,u,w);
        }
        void Box(V p,float x,float y,float z,int color) => Block(p,X*(x/2),Y*(y/2),Z*(z/2),color);

        static void Basis(V axis,out V u,out V v)
        {
            u=V.Normalize(V.Cross(Math.Abs(axis.Y)>.95f ? X : Y,axis));
            v=V.Cross(axis,u);
        }
        void Beam(V a,V b,float w,float h,int color)
        {
            Basis(V.Normalize(b-a),out V u,out V v);
            Block((a+b)/2,u*(w/2),v*(h/2),(b-a)/2,color);
        }

        void Rod(V a,V b,float r,int color,int steps=8,float end=-1)
        {
            Basis(V.Normalize(b-a),out V u,out V v);
            if (end<0) end=r;
            V e=u;
            for(int i=1;i<=steps;i++)
            {
                float t=Tau*i/steps;
                V f=u*Cos(t)+v*Sin(t);
                Quad(a+r*e,a+r*f,b+end*f,b+end*e,color);
                Tri(a,a+r*f,a+r*e,color); Tri(b,b+end*e,b+end*f,color);
                e=f;
            }
        }
        void Rope(V a,V b,float w=.022f) => Beam(a,b,w,w,Tar);

        readonly Part[] fitted=new Part[7];
        readonly int[] onDeck=new int[Crew.Capacity];
        bool inside,ready,showingHand;
        Hand subject;
        bool mate;
        int selection;
        public int Version { get; private set; }

        public void Sync(UpgradeMenu menu)
        {
            if (menu.ManagingCrew)
            {
                var hand=menu.Focus;
                if (showingHand && hand==subject && mate==hand.IsMate) return;
                showingHand=true;
                subject=hand;
                mate=hand.IsMate;
                Faces.Clear();
                Pirate(hand);
                Version++;
                return;
            }
            bool dirty=showingHand || !ready || inside!=menu.View.Interior || selection!=(int)menu.Selected;
            showingHand=false;
            inside=menu.View.Interior;
            selection=(int)menu.Selected;
            for (int i=0;i<7;i++)
            {
                Part p=menu.Plan[(Berth)i];
                dirty |= p!=fitted[i];
                fitted[i]=p;
            }
            var crew=menu.Hands.Roster;
            for (int i=0;i<onDeck.Length;i++)
            {
                int key=0;
                if (!inside && i<crew.Count)
                {
                    Hand h=crew[i];
                    key=1+h.Appearance*16+(int)Post(h)+(h.IsMate ? 8 : 0);
                }
                dirty |= onDeck[i]!=key;
                onDeck[i]=key;
            }
            if (!dirty) return;
            Faces.Clear();
            Shell();
            if (inside) Cabins();
            else { Deck(); Rig(); Guns(2,-2.75f); Guns(3,2.65f); PlaceCrew(menu.Hands); }
            ready=true;
            Version++;
        }

        static Duty Post(Hand h) => h.Order==Duty.Auto ? h.Specialty : h.Order;

        void PlaceCrew(Crew crew)
        {
            int sailors=0, guns=0, repairs=0, medics=0, idle=0;
            int battery=fitted[2]==Part.Empty ? 3 : 2;
            foreach (Hand h in crew.Roster)
            {
                V feet, forward;
                Duty job=Post(h);
                if (job==Duty.Sailor && sailors++<2)
                {
                    feet=sailors==1 ? P(-6.35f,1.15f,0) : P(.15f,.12f,1.02f);
                    forward=sailors==1 ? X : -Z;
                }
                else if (job==Duty.Gunner && fitted[battery]!=Part.Empty && guns<4 &&
                    (guns<2 || (battery==2 && fitted[3]!=Part.Empty)))
                {
                    float side=guns%2==0 ? 1 : -1;
                    feet=P(battery==2 && guns<2 ? -2.75f : 2.65f,.12f,side*.99f);
                    forward=side*Z;
                    guns++;
                }
                else if (job==Duty.Shipwright && repairs++<2)
                {
                    forward=repairs==1 ? Z : -Z;
                    feet=P(-1.55f,.12f,forward.Z*2.28f);
                }
                else if (job==Duty.Surgeon && medics++<2)
                {
                    forward=medics==1 ? -Z : Z;
                    feet=P(1.68f,.12f,-forward.Z*1.4f);
                }
                else
                {
                    feet=P(-3.15f+(idle/2)*2.1f,.12f,idle%2==0 ? .22f : -.46f);
                    forward=idle%2==0 ? Z : -Z;
                    idle++;
                }
                Deckhand(h,feet,forward);
            }
        }

        void Deckhand(Hand h,V feet,V forward)
        {
            // Reuse the inspection figure on the refit model.
            int start=Faces.Count;
            Pirate(h);
            V side=V.Cross(Y,forward);
            V Place(V p) => feet+.85f*(p.X*side+p.Y*Y+p.Z*forward);
            for(int i=start;i<Faces.Count;i++)
            {
                Face t=Faces[i];
                t.A=Place(t.A); t.B=Place(t.B); t.C=Place(t.C);
                Faces[i]=t;
            }
        }

        // Sections lofted along a keel. Taper the bilge further than the sheer.
        static float Breadth(float x)
        {
            float bow=Math.Max(x,0)/8.4f, aft=Math.Max(-x,0)/7.6f;
            return 3.12f*(1-.96f*bow*bow*bow-.31f*aft*aft*aft);
        }
        static float Rise(float x) => .012f*x*x + Math.Max(0,-x-4)*.14f;
        static V Rim(float x,float h,float sign) => P(x,h+Rise(x),sign*Breadth(x));
        static float Section(int i) => -7.6f+i*.8f;

        void Shell()
        {
            float[] hs={-3.55f,-3.35f,-2.96f,-2.48f,-2.05f,-1.62f,-1.26f,-1.13f,-.77f,-.4f,-.23f,0,.3f,.59f,.72f};
            float[] ws={.035f,.35f,.61f,.78f,.88f,.95f,.985f,1,1.01f,1.01f,1.02f,1,1,1,1.025f};
            int[] paint={Dark,0x532C2D,0x743C2D,0x914631,0xA14F35,0x74352B,Brass,Rail,0x144A58,Brass,Hull,0x1F7680,Hull,Brass};
            int layers=inside ? 4 : paint.Length;
            V At(int i,int j,float sign)
            {
                float x=Section(i), q=ws[j];
                float taper=Math.Max(0,Math.Abs(x)-5)*.32f;
                return P(x*(1-.11f*(1-q)*taper),hs[j]+Rise(x)*(inside ? .35f : .55f+.45f*q),
                    sign*Breadth(x)*q);
            }
            for(int j=0;j<layers;j++)
            {
                for(int i=0;i<20;i++)
                {
                    foreach(int s in new[]{-1,1})
                    {
                        V a=At(i,j,s),b=At(i+1,j,s),d=At(i,j+1,s),e=At(i+1,j+1,s);
                        int color=Tint(paint[j],1-.024f*((i*7+j*13)%4));
                        if(s>0) Quad(a,b,e,d,color); else Quad(b,a,d,e,color);
                        if (j!=6 && j!=9 && j!=13) Beam(a,b,.022f,.022f,Dark);
                    }
                }
                foreach(int i in new[]{0,20})
                    Quad(At(i,j,-1),At(i,j,1),At(i,j+1,1),At(i,j+1,-1),paint[j]);
            }
            Box(P(0,-3.45f,0),13.6f,.3f,.24f,Dark);
            if (inside) return;
            for(int i=0;i<20;i++)
            {
                float l=Section(i),r=Section(i+1);
                V Edge(float x,float side) => P(x,.03f,side*Breadth(x));
                Quad(Edge(l,1),Edge(r,1),Edge(r,-1),Edge(l,-1),Oak);
                foreach(int sign in new[]{-1,1})
                {
                    if(Math.Abs(l)<5.8f && (i%2==0))
                    {
                        var port=Rim(l,-.81f,sign);
                        Rod(port,port+Z*.12f*sign,.18f,Brass,12);
                        Rod(port+Z*.12f*sign,port+Z*.14f*sign,.125f,Tar,12);
                    }
                    if(Math.Abs(Math.Abs(l)-2.7f)>.76f && Math.Abs(Math.Abs(r)-2.7f)>.25f)
                        Beam(Rim(l,.91f,sign),Rim(r,.91f,sign),.16f,.13f,Oak);
                    Beam(Rim(l,.72f,sign),Rim(r,.72f,sign),.17f,.09f,Gold);
                    if(i%2==0 && Math.Abs(Math.Abs(l)-2.7f)>.45f)
                        Box(Rim(l,.63f,sign),.14f,.68f,.16f,Oak);
                }
            }
            // Individual deck planks, clipped to the curved bow.
            for(int i=0;i<40;i++)
            {
                float x=-7.4f+i*.4f;
                float w=Breadth(x+.2f)-.08f;
                Box(P(x,.076f,0),.386f,.08f,2*w,Tint(Pine,1-.034f*((i*7)%5)));
            }
            for(int i=0;i<5;i++)
            {
                float z=(i-2)*.78f;
                Box(P(-7.64f,.47f,z),.13f,.83f,.71f,Dark);
                Box(P(-7.73f,.47f,z),.07f,.61f,.54f,Lamp);
                Box(P(-7.78f,.47f,z),.06f,.64f,.05f,Oak);
                Box(P(-7.78f,.47f,z),.06f,.05f,.57f,Oak);
            }
            Box(P(-7.65f,-.03f,0),.35f,.15f,4.58f,Brass);
            Box(P(-7.65f,1.05f,0),.34f,.18f,4.54f,Brass);
            Box(P(-7.67f,-2.02f,0),.9f,2.84f,.2f,Oak);
            for(int i=0;i<3;i++) Box(P(-7.69f,-1.1f-.88f*i,0),.92f,.1f,.22f,Brass);
        }

        void Deck()
        {
            Box(P(-6.15f,.53f,0),2.96f,.85f,4.38f,Hull);
            Box(P(-6.16f,.99f,0),3.06f,.12f,4.54f,Gold);
            for(int i=0;i<9;i++) Box(P(-7.51f+i*.34f,1.09f,0),.327f,.12f,4.46f,Pine);
            Box(P(-7.46f,1.47f,0),.13f,.64f,4.35f,Rail);
            Box(P(-7.46f,1.83f,0),.23f,.1f,4.5f,Brass);
            for(int i=0;i<5;i++) Box(P(-4.47f+i*.25f,.98f-.18f*i,0),.28f,.14f,1.5f,Oak);
            Box(P(-5.62f,1.61f,0),.32f,.94f,.29f,Dark);
            V hub=P(-5.75f,2.0f,0);
            for(int i=0;i<10;i++)
            {
                V Spoke(float a) => Z*Cos(a)+Y*Sin(a);
                var a=Spoke(i*Tau/10);var b=Spoke((i+1)*Tau/10);
                Rod(hub,hub+a*.77f,.046f,Oak,6);
                Beam(hub+a*.57f,hub+b*.57f,.081f,.091f,Brass);
            }
            Rod(hub-X*.17f,hub+X*.15f,.16f,Brass);
            foreach(int s in new[]{-1,1})
            {
                var post=P(-7.33f,1.62f,s*2.05f);
                Rod(post-Y*.54f,post+Y*.55f,.09f,Dark);
                Rod(post+Y*.52f,post+Y*.91f,.21f,Lamp,6);
                Rod(post+Y*.91f,post+Y*1.14f,.31f,Brass,6,.055f);
                Beam(post-Y*.06f,P(-4.7f,1.56f,s*2.07f),.12f,.12f,Oak);
                for(int i=0;i<5;i++) Box(P(-7+i*.57f,1.34f,s*2.06f),.09f,.5f,.09f,Brass);
                Barrel(P(-5.06f,1.15f,1.48f*s),.35f,.86f,Oak);
                Barrel(P(4.43f,.12f,1.15f*s),.36f,.93f,Oak);
            }
            Box(P(1.94f,.18f,0),1.85f,.18f,1.56f,Dark);
            for(int i=-3;i<=3;i++)
            {
                Box(P(1.94f+i*.23f,.28f,0),.084f,.06f,1.54f,Pine);
                Box(P(1.94f,.28f,i*.21f),1.8f,.06f,.07f,Pine);
            }
            Rod(P(6.28f,.16f,0),P(6.28f,1.1f,0),.33f,Oak);
            Rod(P(6.28f,.92f,0),P(6.28f,1.11f,0),.48f,Brass);
            Rod(P(6.28f,.82f,-.95f),P(6.28f,.82f,.95f),.062f,Dark);
        }
    }
}
