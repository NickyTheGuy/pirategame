using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Four bronze pillars flank the Widow's two quarter galleries. Their
        // axes stay vertical while the upper bulwark curves sharply inboard.
        // Carry the heads back to the helm deck above the lights and return
        // the feet to the solid pier below the lowest sill.
        internal void QuarterPillars()
        {
            if(fleet!='P' || tier!=9) return;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var side=sign*X;
                // Axes measured on the banded posts from Freebooters/Warpaint.py.
                Seat(new Vector3(sign*4.849f,0,-25.906f),1.15f);
                Seat(new Vector3(sign*5.431f,0,-23.126f),1.246f);

                void Seat(Vector3 axis,float reach)
                {
                    var foot=axis+Y*.509f;
                    var top=axis+Y*5.749f;
                    Beam(foot-side*.292f,foot+side*.211f,.374f,.162f,Walnut,.028f);
                    Beam(foot-side*.292f+Y*.098f,foot+side*.212f+Y*.098f,.386f,.038f,Gold,.009f);
                    Knee(foot-side*.236f-Y*.081f,side,.361f,.303f,.201f);
                    // Lower band begins at 1.120 m. Hide the socket tenon
                    // inside it and leave the original ring of gold exposed.
                    PostSocket(foot+Y*.117f,Y*.496f,.161f);
                    Beam(top-side*reach,top+side*.219f,.391f,.169f,Walnut,.031f);
                    Beam(top-side*(reach+.041f)+Y*.101f,top+side*.223f+Y*.101f,.354f,.039f,Gold,.009f);
                    var joint=top-Y*.0845f;
                    PostSocket(joint,-Y*.271f,.161f);
                    Knee(joint-side*.109f,-side,reach-.109f,.304f,.19f);
                    foreach(var p in new[]{foot,top})
                        Round(p+side*.203f,p+side*.239f,.043f,.034f,Brass,10);
                }
            }
        }
    }
}
