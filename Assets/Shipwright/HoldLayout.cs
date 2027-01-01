using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // The original decks are individually planked. Use the same centres as
    // the existing riders in Body.py, Hull.py and Casco.py, including the
    // unequal margins at the ends. Feet, hooks and the camera share metres.
    internal sealed partial class DeckJoinery
    {
        internal readonly List<(Vector3 a,Vector3 b)> Hammocks=new();
        internal WarshipPlan.Deck Lowest;
        internal float BeamStart,Spacing;
        internal float Station(int i)=>BeamStart+i*Spacing;
        internal float LowerSide(float z)=>Pirate!=null ? Pirate.HalfWidth(z) : Lowest.Rail(z)-.42f;

        void LayOutHold()
        {
            if(Pirate!=null && Tier==1) return;
            float length=Pirate?.length ?? Naval.length;
            float y;
            if(Pirate!=null)
            {
                BeamStart=.35f-.5f*length;
                Spacing=(length-.67f)/RoundToInt(length/1.49f);
                y=-.242f;
            }
            else
            {
                Lowest=System.Array.Find(Naval.decks,d=>d.id==4);
                if(Lowest==null) return; // Open rowing benches on the galliot
                BeamStart=.43f-.5f*length;
                Spacing=(length-.89f)/Floor(length/1.62f);
                y=Lowest.y+2.44f-.2705f;
            }

            // Shifts are paired over stores and away from the stair landings,
            // lanterns, fitted room sockets, prize approaches and cabin lights.
            void Pair(float middle)
            {
                int n=RoundToInt((middle-BeamStart)/Spacing);
                float lo=Station(n-1),hi=Station(n+1);
                bool byLamp=Tier==8 && middle>10 || Tier==9 && middle< -12;
                float setback=Pirate==null ? .75f : byLamp ? 1.075f : .95f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 Seat(float z)=>new(sign*(LowerSide(z)-setback),y,z);
                    Hammocks.Add((Seat(lo),Seat(hi)));
                }
            }
            if(Pirate!=null)
            {
                switch(Tier)
                {
                    case 2: Pair(4.37f); break;
                    case 3: Pair(-3.53f); break;
                    case 4: Pair(-.72f); break;
                    case 5: Pair(-.70f); Pair(6.49f); break;
                    case 6: Pair(6.69f); Pair(-9.63f); break;
                    case 7: Pair(7.42f); Pair(-8.88f); break;
                    case 8: Pair(-5.87f); Pair(2.96f); Pair(11.78f); break;
                    case 9: Pair(-6.64f); Pair(3.71f); Pair(15.53f); Pair(-14.03f); break;
                }
            }
            else
            {
                Pair(1.18f);
                if(Tier>=3) Pair(-3.55f);
                if(Tier>=5) Pair(6.2f);
                if(Tier>=7) Pair(-9.65f);
                if(Tier>=8) Pair(11.3f);
            }
        }
        bool UnderHammock(float x,float z,float floor)
        {
            if(Hammocks.Count==0 || Abs(floor-(Lowest?.y ?? PirateWalk.Hold))>.48f) return false;
            foreach(var (a,b) in Hammocks)
            {
                if(x*a.x<0 || z<a.z || z>b.z) continue;
                float t=(z-a.z)/(b.z-a.z);
                if(Abs(x)>Abs(Lerp(a.x,b.x,t))-(.31f+.24f*4*t*(1-t))) return true;
            }
            return false;
        }
    }
}
