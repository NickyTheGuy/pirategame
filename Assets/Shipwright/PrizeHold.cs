using UnityEngine;

namespace PirateGame.Shipwright
{
    // British model space. The after stairs run down towards the stern from
    // the passage between the two hatches. Heights follow the tread noses.
    internal readonly struct PrizeHold
    {
        internal readonly float Floor, Rim, Foot, Rack;
        internal PrizeHold(int tier,WarshipPlan ship=null)
        {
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
        internal Vector3 Landing => new(0,Floor,Rack+.72f);
        internal Vector3 Head => new(0,0,Rim+.35f);
        internal Vector3 At(float z) => new(0,Height(z),z);
        internal Vector3 Station => new(.04f,Floor,Rack);
        internal const float Pitch=.846f, Shelf=.68f;
        internal static Vector3 Berth(int slot) => new((slot%3-1)*Pitch,.055f+Shelf*(slot/3),0);

        // Only enter or leave at a landing. The adjacent gun lanes remain on
        // the weather deck even when the ship rolls away from the Jackal.
        internal bool OnStairs(Vector3 local) => local.z<Rim+.45f && local.z>=Rack+.57f &&
            Mathf.Abs(local.x)<=(local.z<=Foot-.10f ? 1.05f : .365f);
    }
}
