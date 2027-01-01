using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Pin centres along the sloping mizzen yard, plus the local
        // mast radius. In pirate rigs use the raised heights from FleetRig.
        static readonly Vector4[] LateenPins={
            new(.384f,9.206f,-11.360f,.161f), new(.384f,9.914f,-12.399f,.167f), // B4, B5
            new(.385f,11.069f,-13.802f,.178f), new(.386f,12.348f,-15.214f,.187f),
            new(.389f,12.569f,-16.734f,.188f), new(.390f,14.374f,-18.517f,.2f),
            new(.381f,10.256f,-11.055f,.167f), new(.385f,10.130f,-12.561f,.169f), // S4, S5
            new(.386f,11.215f,-13.313f,.173f), new(.386f,12.473f,-15.400f,.185f),
            new(.390f,12.973f,-16.960f,.187f), new(.391f,14.871f,-18.771f,.2f)
        };

        internal void SparJaws()
        {
            if(fleet!='P')
            {
                // The small brigs already have trusses. S2 carries its
                // bare yard across the mast itself.
                if(tier>=4)
                {
                    int ship=tier-4+(fleet=='S' ? 6 : 0);
                    Lateen(LateenPins[ship],.081f);
                    NavalTrusses(ship);
                }
                else if(fleet=='S' && tier==3)
                {
                    var axis=new Vector3(.82f,0,-.572f).normalized;
                    Truss(new(0,13.62f,6.572f),axis,.413f,.135f,1.96f,.65f);
                    Truss(new(0,19.89f,6.340f),axis,.413f,.1f,3.32f,.8f);
                }
                return;
            }
            if(tier>=4) PirateTrusses();
            switch(tier)
            {
                case 5:
                    // The snow's boom and gaff meet the slender trysail
                    // post abaft the mainmast. Set the pins back from the ends.
                    Heel(new Vector3(.223f,5.302f,-5.792f),new Vector3(.14f,.051f,-.989f),.119f,-5.832f);
                    Heel(new Vector3(.234f,12.381f,-6.097f),new Vector3(.073f,.28f,-.957f),.137f,-6.108f);
                    break;
                case 6: Lateen(new(.451f,10.470f,-11.954f,.194f),.097f); break;
                case 8: Lateen(new(.462f,12.232f,-16.407f,.211f),.097f); break;
                case 9: Lateen(new(.456f,16.212f,-18.231f,.216f),.097f); break;
            }
        }

        // Sails.py and Navios.py rig fixed horizontal yards, with the
        // canvas gathered independently by FleetRig. The lower fighting top
        // and the upper shroud ends give two points on the raked mast.
        void NavalTrusses(int ship)
        {
            float yaw=tier switch {4=>.407f,5=>.417f,6=>.45f,7=>.49f,8=>.432f,_=>.5f};
            var axis=X*Mathf.Cos(yaw)-Z*Mathf.Sin(yaw);
            for(int j=0;j<3;j++)
            {
                var ends=ShroudEnds[3*ship+j];
                var top=new Vector3(0,ends.x,ends.y+.823f);
                var upper=new Vector3(0,ends.z,ends.w)-top;
                float low=j==0 ? .495f : j==1 ? .505f : .53f;
                var mast=upper/(.781f-low);
                Truss(top-.818f*upper/upper.y,axis,.752f,j==2 ? .107f : .175f);
                Truss(top+(.759f-low)*mast,axis,.6f,.136f);
                if(j!=2 || tier>=8) Truss(top+(.925f-low)*mast,axis,.448f,.097f);
                if(fleet=='S' && tier==9 && j<2)
                {
                    float royal=j==0 ? 4.333f : 3.707f;
                    Truss(top+(1-low+royal/mast.y)*mast,axis,.376f,.097f);
                }
            }
            if(fleet=='B' && tier==9)
                Truss(new(0,16.447f,37.663f),new Vector3(.997f,0,.078f).normalized,.249f,.136f);
        }

        // Match the courses and royals in Freebooters/Rig.py. FleetSpars
        // lists pirate masts from aft to forward, after the two naval fleets.
        void PirateTrusses()
        {
            var masts=FleetSpars.On(17+tier);
            float yaw=tier switch {4=>.549f,5=>.625f,6=>.467f,7=>.679f,8=>.539f,_=>.586f};
            for(int j=0;j<3;j++)
            {
                if(j==0 && (tier==4 || tier==8) || j==2 && tier!=9) continue;
                var spar=masts[tier<6 ? j : (j+1)%3];
                float angle=yaw+.032f*j;
                var axis=X*Mathf.Cos(angle)-Z*Mathf.Sin(angle);
                int count=3;
                if(tier==4 || tier==6 && j==1) count=2;
                if(tier==9 && j!=2) count=4;
                for(int g=j==2 ? 1 : 0;g<count;g++)
                {
                    float level=j==2 ? (g==1 ? .855f : .943f) :
                        tier==9 ? g switch {0=>.456f,1=>.704f,2=>.866f,_=>.956f} :
                        g switch {0=>.501f,1=>.763f,_=>.921f};
                    var foot=Vector3.Lerp(spar.Foot,spar.Head,level);
                    // The courses hang just below the fighting tops. Set
                    // the fore topsail arms wide to leave room for the jib.
                    if(g==0 && tier<9) foot-=Y*.085f;
                    Truss(foot,axis,.499f-.067f*g,.156f-.035f*g,j==1 && g==1 ? 3.32f : 1.96f,.65f);
                }
            }
        }

        // An iron-bound pair of oak arms, sunk into the mast and meeting
        // the yard on its own axis, inside the first pair of robands.
        void Truss(Vector3 mast,Vector3 axis,float offset,float stock,float span=.81f,float seat=.5f)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var a=mast+stock*(side*seat*X+.25f*Z);
                var b=mast+offset*Z+side*span*stock*axis;
                // Extend the tenon into the thinner, welded dock masts too.
                Beam(a-(b-a).normalized*(.46f*stock),b,.385f*stock,.425f*stock,Oak,.11f*stock);
                Round(Vector3.Lerp(a,b,.46f),Vector3.Lerp(a,b,.59f),.30f*stock,.30f*stock,Iron);
            }
        }

        void Heel(Vector3 end,Vector3 along,float radius,float station)
        {
            var mast=new Vector3(0,end.y,station);
            var pin=end+.093f*along;
            Round(pin-.057f*along,pin+.057f*along,radius+.012f,radius+.011f,Iron);
            Jaw(mast,.039f,.086f,pin,radius+.012f);
        }

        void Lateen(Vector4 seat,float rake)
        {
            // Land just forward of the crossing so the jaws clear the
            // diagonal knees beneath the fighting top.
            var mast=new Vector3(0,seat.y,seat.z-.373f);
            Jaw(mast,rake,seat.w,seat,.126f,.088f);
        }

        void Jaw(Vector3 mast,float rake,float radius,Vector3 pin,float stock,float forward=0)
        {
            var up=Y-rake*Z;
            Round(mast-.101f*up,mast+.101f*up,radius+.021f,radius+.019f,Iron);
            Beam(mast+X*(radius-.055f)+Z*forward,pin-X*.046f,.13f,.139f,Oak,.029f);
            Round(pin-X*.062f,pin+X*(stock+.012f),.038f,.038f,Iron);
            Round(pin+X*(stock+.006f),pin+X*(stock+.029f),.046f,.033f,Brass);
        }
    }
}
