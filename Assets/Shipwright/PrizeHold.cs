using UnityEngine;

namespace PirateGame.Shipwright
{
    // British model space. The after stairs run down towards the stern from
    // the passage between the two hatches. Heights follow the tread noses.
    internal readonly struct PrizeHold
    {
        internal readonly float Floor, Rim, Foot, Rack;
        readonly float x;
        readonly WarshipPlan merchant;
        internal Vector3 Position(int slot)=>merchant!=null ? merchant.freight[slot].at : Station+Berth(slot);
        internal PrizeHold(int tier,WarshipPlan ship=null)
        {
            merchant=ship?.Merchant==true ? ship : null;
            x=0;
            if(merchant!=null)
            {
                if(ship.stairs.Length==0)
                {
                    Floor=0;
                    Foot=Rim=Rack=ship.gate;
                    return;
                }
                var flight=ship.stairs[0];
                x=flight.x;
                Floor=flight.bottom;
                Rim=flight.start;
                Foot=flight.end;
                Rack=Foot+Mathf.Sign(Foot-Rim)*.76f;
                return;
            }
            if(ship!=null)
            {
                foreach(var s in ship.stairs)
                    if(s.top==0 && s.start<0 && s.x==0)
                    { Floor=s.bottom;Rim=s.start;Foot=s.end;Rack=Foot-1.5f;return; }
                Floor=0;Rim=ship.gate;Foot=Rim-1;Rack=Foot-1.5f;
                return;
            }
            (Floor,Rim,Foot,Rack)=tier switch {
                0 => (-2.32f, .015f,-2.07f,-3.34f),
                1 => (-2.39f, 1.25f,-1.03f,-2.43f),
                _ => (-2.42f,-.42f,-2.84f,-3.79f)
            };
        }

        internal float Height(float z) => Floor*Mathf.InverseLerp(Rim,Foot,z);
        internal Vector3 Landing => merchant!=null ? new(x,Floor,Rack) : new(0,Floor,Rack+.72f);
        internal Vector3 Head => new(x,0,Rim+Mathf.Sign(Rim-Foot)*.35f);
        internal Vector3 At(float z) => new(x,Height(z),z);
        internal Vector3 Station => merchant!=null ? Landing : new(.04f,Floor,Rack);
        internal const float Pitch=.846f, Shelf=.68f;
        internal static Vector3 Berth(int slot) => new((slot%3-1)*Pitch,.055f+Shelf*(slot/3),0);

        // Only enter or leave at a landing. The adjacent gun lanes remain on
        // the weather deck even when the ship rolls away from the Jackal.
        internal bool OnStairs(Vector3 local) => local.z<Rim+.45f && local.z>=Rack+.57f &&
            Mathf.Abs(local.x)<=(local.z<=Foot-.10f ? 1.05f : .365f);
    }
}
