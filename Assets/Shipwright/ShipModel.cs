using System;
using System.Collections.Generic;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Crew geometry for the roster and the ship inspection overlay.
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
            if (!inside) PlaceCrew(menu.Hands);
            ready=true;
            Version++;
        }

        static Duty Post(Hand h) => h.Order==Duty.Auto ? h.Specialty : h.Order;

        void PlaceCrew(Crew crew)
        {
            int sailors=0, guns=0, repairs=0, medics=0, idle=0;
            var stations=new List<int>();
            for (int i=0;i<4;i++) if (fitted[2+i]!=Part.Empty) stations.Add(i);
            foreach (Hand h in crew.Roster)
            {
                V feet, forward;
                Duty job=Post(h);
                if (job==Duty.Sailor && sailors++<2)
                {
                    feet=sailors==1 ? P(-9.56f,.45f,0) : P(.15f,.12f,1.02f);
                    forward=sailors==1 ? X : -Z;
                }
                else if (job==Duty.Gunner && guns<stations.Count)
                {
                    int gun=stations[guns++];
                    float side=gun<2 ? -1 : 1;
                    feet=P(gun%2==0 ? -4.65f : 4.1f,0,side*.57f);
                    forward=side*Z;
                }
                else if (job==Duty.Shipwright && repairs++<2)
                {
                    forward=repairs==1 ? Z : -Z;
                    feet=P(-1.55f,.12f,forward.Z*2.28f);
                }
                else if (job==Duty.Surgeon && medics++<2)
                {
                    forward=medics==1 ? -Z : Z;
                    feet=P(1.68f,0,-forward.Z*1.55f);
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

    }
}
