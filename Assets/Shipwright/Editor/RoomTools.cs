using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    sealed partial class RoomFittings
    {
        void Workshop()
        {
            Frame(1.918f,Green);
            Shelf(.16f,.328f,Walnut);
            Shelf(.913f,.361f,Honey,.097f);
            for(int s=-1;s<=1;s+=2)
            {
                float z=s*1.058f;
                Box(P(.273f,.408f,z),.132f,.816f,.126f,Oak,.018f);
                Box(P(.273f,.047f,z),.154f,.093f,.142f,Iron);
                Beam(P(.274f,.489f,z),P(.274f,.819f,z-s*.302f),.094f,.10f,Walnut);
                Box(P(.269f,.774f,z),.159f,.059f,.151f,Brass);
                Box(P(-.387f,1.236f,s*.827f),.067f,.563f,.093f,Mahogany);
            }
            Box(P(.225f,.74f,0),.095f,.162f,2.062f,Walnut);
            Box(P(.382f,.87f,0),.014f,.05f,2.297f,Brass);
            for(int j=0;j<=60;j++)
            {
                float h=j%5==0 ? .038f : .018f;
                Box(P(.391f,.894f-h*.5f,(j-30)*.0375f),.005f,h,.005f,Black);
            }

            // A slotted tool rail with turned handles and polished bevels.
            Box(P(-.352f,1.443f,0),.153f,.068f,2.101f,Honey);
            for(int j=0;j<5;j++)
            {
                float z=.341f+j*.139f;
                var p=P(-.341f,1.462f,z);
                Turn(p,Y,j%2==0 ? Red : Oak,14,(0,.036f),(.052f,.036f),
                    (.09f,.025f),(.176f,.037f),(.206f,.035f),(.218f,.023f));
                Rod(p-Y*.019f,p+Y*.042f,.039f,Brass);
                Box(p-Y*.135f,.022f,.207f,.028f+j*.008f,Steel);
                Box(p-Y*.236f,.011f,.015f,.028f+j*.008f,Pewter);
            }
            // Framed bow saw with a toothed blade and a twisted tension line.
            Box(P(-.23f,1.481f,-.44f),.057f,.063f,1.09f,Oak);
            for(int s=-1;s<=1;s+=2)
            {
                float z=-.44f+s*.451f;
                Beam(P(-.211f,1.172f,z),P(-.211f,1.743f,z-s*.047f),.068f,.09f,Honey,.015f);
                Stud(P(-.178f,1.48f,z-s*.024f),.029f);
                Stud(P(-.178f,1.205f,z-s*.003f),.022f,Iron);
            }
            Box(P(-.204f,1.199f,-.44f),.018f,.069f,.877f,Steel);
            for(int j=0;j<27;j++)
                Beam(P(-.206f,1.17f,-.84f+j*.03f),P(-.206f,1.144f,-.829f+j*.03f),.015f,.017f,Pewter);
            Rod(P(-.21f,1.696f,-.85f),P(-.21f,1.696f,-.03f),.009f,Hemp);
            Beam(P(-.21f,1.481f,-.414f),P(-.21f,1.738f,-.48f),.029f,.036f,Walnut);
            for(int s=-1;s<=1;s+=2)
                Rod(P(-.281f,1.483f,-.44f+s*.35f),P(-.152f,1.483f,-.44f+s*.35f),.014f,Brass);

            // Carpenter's plane, a mallet and the brass screw of a face vise.
            Box(P(.136f,.948f,-.371f),.153f,.071f,.437f,Walnut,.014f);
            Box(P(.136f,.927f,-.371f),.16f,.027f,.44f,Brass);
            Beam(P(.136f,.975f,-.379f),P(.136f,1.09f,-.315f),.102f,.025f,Steel);
            Loop(P(.136f,1.032f,-.232f),X,.064f,.019f,Honey);
            Turn(P(.136f,.981f,-.518f),Y,Oak,14,(0,.031f),(.031f,.021f),(.063f,.037f),(.086f,.021f));
            Rod(P(.218f,.935f,.167f),P(-.057f,.994f,.541f),.022f,Honey);
            Turn(P(-.18f,.994f,.541f),X,Oak,16,(0,.069f),(.02f,.081f),(.2f,.081f),(.222f,.069f));
            Box(P(.363f,.762f,-.77f),.098f,.128f,.294f,Green);
            Rod(P(.274f,.752f,-.77f),P(.421f,.752f,-.77f),.041f,Brass);
            Rod(P(.418f,.612f,-.77f),P(.418f,.867f,-.77f),.013f,Iron);
            Rod(P(.418f,.604f,-.77f),P(.418f,.636f,-.77f),.022f,Brass);
            for(int i=0;i<5;i++)
                Box(P(-.016f,.19f+i*.061f,-.39f+i*.015f),.442f,.06f,1.047f,i%2==0 ? Pine : Ash);
            RopeCoil(P(-.024f,.16f,.584f),.258f,6);
        }

        void Pumps()
        {
            Shelf(.118f,.334f,Teal,.118f);
            var hub=P(-.083f,.693f,0);
            Rod(hub-Y*.587f,hub,.096f,Iron,18);
            Rod(hub-Z*.56f,hub+Z*.56f,.071f,Copper,18);
            Turn(hub,X,Copper,20,(0,.101f),(.138f,.126f),(.191f,.122f),
                (.22f,.086f),(.388f,.072f));
            for(int sign=-1;sign<=1;sign+=2)
            {
                float z=.654f*sign;
                var p=P(-.083f,.118f,z);
                var foot=p+Z*(sign*.286f);
                Turn(p,Y,Teal,24,(0,.26f),(.092f,.26f),(.138f,.207f),
                    (.267f,.202f),(.731f,.174f),(.77f,.202f),(.905f,.202f),(.951f,.139f));
                Turn(p+Y*.91f,Y,Copper,20,(0,.18f),(.068f,.179f),(.127f,.138f),
                    (.168f,.096f),(.224f,.096f));
                foreach(var (h,r) in new[]{(.06f,.266f),(.155f,.209f),(.704f,.184f),(.836f,.211f),(1.109f,.109f)})
                    Turn(p+h*Y,Y,Brass,24,(0,r-.004f),(.009f,r+.006f),(.054f,r+.006f),(.06f,r-.004f));
                for(int j=0;j<12;j++)
                {
                    var d=X*Cos(j*Tau/12)+Z*Sin(j*Tau/12);
                    Rod(p+Y*.093f+d*.234f,p+Y*.111f+d*.234f,.015f,Steel,6);
                }
                Dial(p+P(.174f,.458f,0),.118f,.57f*sign);
                var fulcrum=foot+Y*1.514f;
                Rod(foot,fulcrum,.052f,Iron);
                Turn(foot,Y,Brass,14,(0,.107f),(.075f,.101f),(.148f,.067f),(.216f,.061f));
                Rod(p+Y*1.124f,p+Y*1.459f,.043f,Steel);
                var lever=p+Y*1.453f;
                var grip=lever-Z*(.464f*sign)-Y*.099f;
                Beam(grip,fulcrum+Z*(sign*.116f)+Y*.025f,.095f,.092f,Honey,.016f);
                foreach(var pivot in new[]{lever,fulcrum})
                    Turn(pivot-X*.084f,X,Brass,16,(0,.071f),(.167f,.071f),(.178f,.05f),(.193f,.04f));
                Turn(grip,X,Mahogany,14,(-.073f,.054f),(.083f,.058f),(.116f,.042f),
                    (.333f,.036f),(.357f,.051f),(.39f,.046f));
                Rod(grip+.352f*X,grip+.388f*X,.053f,Brass);
                Rod(hub+.25f*sign*Z,hub+.31f*sign*Z,.096f,Brass,16);
            }

            var wheel=hub+.344f*X;
            Loop(wheel,X,.289f,.035f,Red,44,10);
            for(int i=0;i<8;i++)
            {
                var d=Y*Cos(Tau*i/8)+Z*Sin(Tau*i/8);
                Turn(wheel,d,Brass,10,(.042f,.027f),(.081f,.028f),(.098f,.016f),
                    (.245f,.013f),(.267f,.023f),(.28f,.022f));
                Stud(wheel+d*.286f+.032f*X,.014f,Gold);
            }
            Stud(wheel+X*.036f,.073f,Brass);
        }
    }
}
