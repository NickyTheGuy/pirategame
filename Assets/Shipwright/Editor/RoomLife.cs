using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    sealed partial class RoomFittings
    {
        void Infirmary()
        {
            Frame(1.951f,Teal);
            Shelf(.451f,.363f,Green,.085f);
            for(int s=-1;s<=1;s+=2)
            {
                var foot=P(.307f,0,s*1.096f);
                Turn(foot,Y,Oak,16,(0,.063f),(.082f,.063f),(.118f,.045f),(.284f,.042f),
                    (.334f,.067f),(.551f,.063f),(.584f,.04f),(.703f,.038f),(.736f,.057f));
                Turn(foot+.732f*Y,Y,Brass,16,(0,.056f),(.033f,.061f),(.065f,.044f),(.077f,.021f));
                Box(P(-.037f,.59f,s*1.102f),.709f,.102f,.063f,Teal);
                Box(P(-.037f,.707f,s*1.102f),.709f,.061f,.064f,Honey);
                Stud(foot+.061f*X+.407f*Y,.025f);
            }
            Box(P(-.059f,.21f,0),.625f,.338f,2.045f,Walnut);
            for(int i=-1;i<=1;i++)
            {
                var p=P(.268f,.209f,i*.668f);
                Box(p,.062f,.292f,.646f,Oak);
                Box(p+.033f*X,.027f,.233f,.583f,Honey);
                Box(p+.05f*X,.02f,.107f,.27f,Green);
                Handle(p+.06f*X,.135f);
            }
            Cushion(P(-.023f,.565f,0),.768f,.23f,2.08f,Linen);
            Cushion(P(-.052f,.769f,.73f),.626f,.191f,.484f,Ivory);
            Cushion(P(-.023f,.704f,-.408f),.801f,.102f,1.133f,Sail);
            Box(P(.365f,.604f,-.408f),.037f,.273f,1.062f,Sail);
            for(int j=0;j<2;j++)
            for(int s=-1;s<=1;s+=2)
            {
                float z=-.408f+s*(.454f-.063f*j);
                float w=j==0 ? .031f : .013f;
                Box(P(-.014f,.753f,z),.659f,.009f,w,Linen);
                Beam(P(.307f,.752f,z),P(.384f,.709f,z),.011f,w,Linen);
                Box(P(.386f,.589f,z),.01f,.247f,w,Linen);
            }
            // Rolled bandages in a fitted cubby above the surgeon's berth.
            Shelf(1.269f,-.104f,Green);
            for(int i=0;i<4;i++)
            {
                float z=-.941f+i*.155f;
                Bottle(P(-.275f,1.269f,z),i%2==0 ? .248f : .316f,i%2==0 ? Jade : Ruby);
            }
            for(int i=0;i<5;i++)
            {
                float z=.549f+(i%3)*.167f+(i>=3 ? .084f : 0);
                var p=P(-.375f,1.35f+(i>=3 ? .143f : 0),z);
                Rod(p,p+X*.222f,.082f,Linen,18);
                Rod(p+.094f*X,p+.125f*X,.084f,Sail,18);
                Loop(p+.223f*X,X,.049f,.007f,Canvas,14,5);
            }
            // Slender retaining rail in front of the corked bottles.
            for(int s=-1;s<=1;s+=2)
            {
                Rod(P(-.129f,1.26f,s*1.052f),P(-.129f,1.387f,s*1.052f),.013f,Brass);
                Rod(P(-.129f,1.373f,s*1.052f),P(-.129f,1.373f,s*.388f),.012f,Brass);
            }
            var chest=P(-.253f,1.514f,0);
            Box(chest,.317f,.493f,.818f,Green,.019f);
            Box(chest+X*.157f,.042f,.434f,.761f,Brass);
            Box(chest+X*.176f,.024f,.411f,.738f,Ivory);
            Box(chest+X*.195f,.018f,.306f,.096f,Teal);
            Box(chest+X*.196f,.018f,.093f,.306f,Teal);
            for(int sign=-1;sign<=1;sign+=2)
                for(int j=-1;j<=1;j+=2)
                    Stud(chest+P(.188f,sign*.161f,j*.319f),.019f);
        }

        void Galley()
        {
            Frame(1.966f,Red);
            Shelf(.107f,.338f,Iron,.107f);
            Shelf(.901f,.365f,Walnut,.085f);
            var stove=P(-.038f,.46f,-.54f);
            Box(stove,.709f,.727f,1.08f,Iron,.023f);
            Box(stove+.355f*X,.049f,.477f,.831f,Copper,.011f);
            Box(stove+.381f*X,.029f,.414f,.758f,Pitch);
            for(int j=-4;j<=4;j++)
            {
                float z=j*.076f;
                float h=.152f+.051f*Sin(17*j);
                Box(stove+P(.397f,-.14f+h*.5f,z),.017f,h,.051f,Ember);
                Box(stove+P(.398f,0,z+.037f),.033f,.379f,.024f,Steel);
            }
            Box(stove+P(.409f,-.071f,0),.025f,.036f,.736f,Iron);
            Dial(stove+P(.35f,.296f,0),.062f,-.534f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float z=sign*.474f;
                Box(stove+P(.361f,0,z),.073f,.729f,.071f,Brass);
                for(int j=-1;j<=1;j++) Stud(stove+P(.397f,.284f*j,z),.019f,Iron);
            }

            // A lidded copper stockpot on a small raised iron trivet.
            var pot=P(.059f,.921f,-.494f);
            Rod(pot-Y*.021f,pot+.017f*Y,.249f,Iron,26);
            Turn(pot,Y,Copper,32,(.013f,.163f),(.036f,.215f),(.083f,.239f),
                (.23f,.256f),(.257f,.268f),(.273f,.251f));
            Loop(pot+.233f*Y,Y,.258f,.012f,Brass,28);
            Turn(pot+.27f*Y,Y,Pewter,28,(0,.269f),(.02f,.261f),(.063f,.191f),(.087f,.048f));
            Turn(pot+.355f*Y,Y,Walnut,14,(0,.036f),(.02f,.034f),(.053f,.058f),(.072f,.046f));
            for(int s=-1;s<=1;s+=2)
                Loop(pot+P(0,.206f,s*.271f),X,.063f,.014f,Brass);
            Rod(P(-.173f,.897f,-.938f),P(-.173f,1.998f,-.938f),.091f,Iron,22);
            foreach(float h in new[]{.941f,1.321f,1.789f,1.965f})
                Loop(P(-.173f,h,-.938f),Y,.097f,.017f,Brass);

            // Copper pans hang by independent eyes from a rail on two brackets.
            Rod(P(-.193f,1.807f,-.78f),P(-.193f,1.807f,1.073f),.023f,Brass);
            foreach(float z in new[]{-.757f,1.049f})
                Rod(P(-.392f,1.807f,z),P(-.163f,1.807f,z),.026f,Brass);
            for(int i=0;i<4;i++)
            {
                var p=P(-.193f,1.416f,-.531f+i*.438f);
                Loop(p+.377f*Y,Z,.041f,.011f,Brass,16);
                Rod(p+.118f*Y,p+.349f*Y,.024f,Honey);
                Turn(p-.065f*X,X,i%2==0 ? Copper : Iron,24,(0,.119f),(.032f,.143f),(.092f,.162f));
                Loop(p+.091f*X,X,.157f,.013f,Brass,24);
                Rod(p+X*.093f,p+X*.096f,.135f,i%2==0 ? Mahogany : Black,24);
            }

            Box(P(-.036f,.464f,.56f),.682f,.712f,1.054f,Oak);
            for(int i=0;i<2;i++)
            {
                var p=P(.316f,.449f,.307f+i*.509f);
                Box(p,.066f,.656f,.49f,Walnut);
                Box(p+.039f*X,.036f,.588f,.424f,Honey);
                Box(p+.06f*X,.016f,.518f,.36f,Oak);
                Handle(p+P(.065f,.149f,0),.161f);
            }
            Box(P(.102f,.929f,.381f),.463f,.055f,.59f,Pine,.014f);
            for(int i=0;i<2;i++)
            {
                var loaf=P(.101f,1.038f,.249f+i*.242f);
                Cushion(loaf,.384f,.163f,.21f,Bread);
                for(int j=-1;j<=1;j++)
                    Beam(loaf+P(.09f*j-.019f,.081f,-.054f),
                        loaf+P(.09f*j+.019f,.081f,.054f),.016f,.008f,Pine);
            }
            Bottle(P(.031f,.901f,.88f),.292f,Jade);
            Bottle(P(.207f,.901f,.921f),.246f,Ruby);
        }
    }
}
