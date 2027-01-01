using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Centres of the mizzen yard at the raked mast, plus the local
        // mast radius. In pirate rigs use the raised heights from FleetRig.
        static readonly Vector4[] LateenCrossings={
            new(.398f,9.520f,-11.760f,.161f), new(.397f,10.239f,-12.799f,.167f), // B4, B5
            new(.396f,11.406f,-14.202f,.178f), new(.396f,12.692f,-15.614f,.187f),
            new(.398f,12.877f,-17.134f,.188f), new(.398f,14.705f,-18.917f,.2f),
            new(.395f,10.653f,-11.455f,.167f), new(.397f,10.465f,-12.961f,.169f), // S4, S5
            new(.398f,11.576f,-13.713f,.173f), new(.396f,12.822f,-15.800f,.185f),
            new(.399f,13.298f,-17.360f,.187f), new(.399f,15.220f,-19.171f,.2f)
        };

        internal void SparJaws()
        {
            if(fleet!='P')
            {
                if(tier>=4) Lateen(LateenCrossings[tier-4+(fleet=='S' ? 6 : 0)],.081f);
                return;
            }
            switch(tier)
            {
                case 5:
                    // The snow's boom and gaff meet the slender trysail
                    // post abaft the mainmast. Set the pins back from the ends.
                    Heel(new Vector3(.223f,5.302f,-5.792f),new Vector3(.14f,.051f,-.989f),.119f,-5.832f);
                    Heel(new Vector3(.234f,12.381f,-6.097f),new Vector3(.073f,.28f,-.957f),.137f,-6.108f);
                    break;
                case 6: Lateen(new(.463f,10.765f,-12.354f,.194f),.097f); break;
                case 8: Lateen(new(.472f,12.543f,-16.807f,.211f),.097f); break;
                case 9: Lateen(new(.464f,16.507f,-18.631f,.216f),.097f); break;
            }
        }

        void Heel(Vector3 end,Vector3 along,float radius,float station)
        {
            var mast=new Vector3(0,end.y,station);
            var pin=end+.093f*along;
            Round(pin-.057f*along,pin+.057f*along,radius+.012f,radius+.011f,Iron);
            Jaw(mast,.039f,.086f,pin,radius+.012f);
        }

        void Lateen(Vector4 crossing,float rake)
        {
            // Land just forward of the crossing so the jaws clear the
            // diagonal knees beneath the fighting top.
            var mast=new Vector3(0,crossing.y,crossing.z)-.18f*(Y-rake*Z);
            var pin=new Vector3(crossing.x-.005f,mast.y,crossing.z+.218f);
            Jaw(mast,rake,crossing.w,pin,.126f);
        }

        void Jaw(Vector3 mast,float rake,float radius,Vector3 pin,float stock)
        {
            var up=Y-rake*Z;
            Round(mast-.101f*up,mast+.101f*up,radius+.021f,radius+.019f,Iron);
            Beam(mast+X*(radius-.042f),pin-X*.046f,.13f,.139f,Oak,.029f);
            Round(pin-X*.062f,pin+X*(stock+.012f),.038f,.038f,Iron);
            Round(pin+X*(stock+.006f),pin+X*(stock+.029f),.046f,.033f,Brass);
        }
    }
}
