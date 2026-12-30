using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        // Observers reuse the same interpolated attack, reload and pressure
        // clocks as the weapon prop, including a hit between network snapshots.
        int drawnOn=-1;
        Item held;
        float draw,guard,remain,attack,shot,reload,cut;
        bool reverse,second,stock;
        MeleeImpact blow;
        BladeContact contact;

        internal void Drawn(Item kind,float drawn,float brace,float timeLeft,float thrust,
            float sinceShot,float cycle,float cutAge,bool backhand,bool pair,bool butt,
            in MeleeImpact result,in BladeContact bindContact)
        {
            drawnOn=Time.frameCount;
            held=kind; draw=drawn; guard=brace; remain=timeLeft;
            attack=thrust; shot=sinceShot; reload=cycle; cut=cutAge;
            reverse=backhand; second=pair; stock=butt;
            blow=result; contact=bindContact;
        }
    }
}
