using System;
using System.Collections.Generic;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Crew geometry for the roster and the ship inspection overlay.
    public sealed class ShipModel
    {
        public readonly List<(Duty role,V feet,V forward,ulong outfit,ushort strap,int face)> Figures=new();
        static readonly V X=V.UnitX, Z=V.UnitZ;
        static V P(float x,float y,float z) => new(x,y,z);
        readonly Part[] fitted=new Part[7];
        readonly (int,ulong,ushort)[] onDeck=new (int,ulong,ushort)[Crew.Capacity];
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
                if (showingHand && hand==subject && mate==hand.IsMate && Figures[0].outfit==hand.Attire && Figures[0].strap==hand.Strap) return;
                showingHand=true;
                subject=hand;
                mate=hand.IsMate;
                Figures.Clear();
                Figures.Add((hand.Specialty,V.Zero,Z,hand.Attire,hand.Strap,hand.Face));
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
                (int,ulong,ushort) key=default;
                if (!inside && i<crew.Count)
                {
                    Hand h=crew[i];
                    key=(1+h.Appearance*16+(int)Post(h)+(h.IsMate ? 8 : 0),h.Attire,h.Strap);
                }
                dirty |= onDeck[i]!=key;
                onDeck[i]=key;
            }
            if (!dirty) return;
            Figures.Clear();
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
                Figures.Add((h.Specialty,feet,forward,h.Attire,h.Strap,h.Face));
            }
        }

    }
}
