using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // The four original hulls already have their own frames, beams, sole,
    // lamps and fittings. These pieces hang from those timbers in deck space.
    internal sealed partial class DeckCarving
    {
        internal void ClassicHold()
        {
            if(fleet=='P')
            {
                MastBands(0,-2.32f,.349f,.245f);
                // The open hammock follows the narrowing starboard cheek
                // beside the ladder. The bolts land on the two sloping knees.
                var a=new Vector3(2.269f,-.53f,.64f);
                var b=new Vector3(1.943f,-.53f,3.32f);
                Round(a+Y*.056f,a,.033f,.032f,Iron);
                Round(b+Y*.056f,b,.033f,.032f,Iron);
                Bunk(a,b,2);
                // Leave the port refit bay free. The spare berth is bundled
                // high over the prize rack, clear even with both rows full.
                Bunk(new(1.42f,-.299f,-4.32f),new(1.42f,-.299f,-1.12f),1,true);
                CageLamp(new(1.036f,-.299f,-2.63f));
                CageLamp(new(1.422f,-.299f,-5.8f));
                HangingLine(new(1.412f,-.219f,-4.404f),-Z,.45f);
                MessShelf(new(.085f,-1.046f,-7.42f),Z,-.295f);
                return;
            }

            // The lantern at each companionway hangs above the ladder
            // rail, clear of the sailor's head on the rising flight.
            if(tier==1)
            {
                MastBands(-4.14f,-2.32f,.36f,.244f);
                MessShelf(new(-1.803f,-1.01f,-3.668f),X,-.125f);
                Bunk(new(-1.39f,-.296f,-6.92f),new(-1.39f,-.296f,-4.14f),4,true);
                CageLamp(new(-1.419f,-.296f,-2.837f));
                CageLamp(new(1.29f,-.296f,-6.92f));
                CageLamp(new(1.108f,.312f,-7.752f));
                HangingLine(new(-1.065f,-.833f,-8.312f),Z,.548f);
            }
            else if(tier==2)
            {
                MastBands(-6.14f,-2.39f,.36f,.244f);
                MessShelf(new(-2.245f,-1.041f,-3.791f),X,-.125f);
                Bunk(new(-1.72f,-.296f,-8.642f),new(-1.72f,-.296f,-6.115f),3,true);
                CageLamp(new(-1.459f,-.296f,-1.81f));
                CageLamp(new(-1.36f,-.296f,-8.617f));
                CageLamp(new(1.31f,.762f,-9.514f));
                HangingLine(new(-1.065f,-.435f,-10.244f),Z,.671f);
                HangingLine(new(1.065f,-.435f,-10.244f),Z,.478f);
            }
            else
            {
                MastBands(-4.61f,-2.42f,.44f,.311f);
                MessShelf(new(2.524f,-1.067f,-.64f),-X,-.125f);
                Bunk(new(3.048f,-.315f,-2.24f),new(3.048f,-.315f,1.08f),5,true);
                CageLamp(new(.8f,-.315f,-3.74f));
                CageLamp(new(1.877f,-.315f,-8.27f));
                CageLamp(new(-1.41f,.962f,-11.22f));
                // Fit the inboard cheeks of the original turned posts.
                // Their forward faces carry the ship's own lamp brackets.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var inward=-sign*X;
                    ShipKnee(new(sign*1.896f,-.315f,-2.24f),inward,.466f,.235f,.117f);
                    ShipKnee(new(sign*1.896f,-.315f,-6.37f),inward,.466f,.235f,.117f);
                    ShipKnee(new(sign*1.759f,-.315f,-9.98f),inward,.466f,.235f,.117f);
                    HangingLine(new(sign*1.969f,-.776f,-6.453f),-Z,sign>0 ? .644f : .546f);
                }
                HangingLine(new(1.832f,-.788f,-10.063f),-Z,.505f);
            }
        }

        // A wrought shoe around the existing mast step and two narrow
        // wooldings, below the deck partners and above the turned heel.
        void MastBands(float z,float floor,float foot,float radius)
        {
            var heel=new Vector3(0,floor,z);
            Round(heel+.012f*Y,heel+.064f*Y,foot+.012f,foot+.009f,Iron);
            for(int i=0;i<12;i++)
            {
                float t=i*PI/6;
                var d=X*Cos(t)+Z*Sin(t);
                var p=heel+.037f*Y+d*(foot+.006f);
                Round(p,p+.015f*d,.014f,.01f,Brass,6);
            }
            for(int end=0;end<2;end++)
            {
                float y=end==0 ? floor+.56f : -.62f;
                var seat=new Vector3(0,y,z);
                for(int j=0;j<5;j++)
                {
                    var p=seat+.024f*j*Y;
                    Round(p,p+.011f*Y,radius+.009f,radius+.018f,Hemp);
                    Round(p+.011f*Y,p+.024f*Y,radius+.018f,radius+.009f,Hemp);
                }
                var seam=seat-X*.04f+Z*(radius+.014f);
                Round(seam,seam+.08f*X+.119f*Y,.014f,.014f,Walnut,6);
            }
        }

        // Three overlapping bights on a turned pin. The upper section
        // narrows around the peg, the lower one opens out under its weight.
        void HangingLine(Vector3 face,Vector3 outwards,float fall)
        {
            var p=face+outwards*.008f;
            Round(face-outwards*.004f,p,.052f,.045f,Iron);
            Round(p,p+outwards*.127f,.026f,.022f,Oak);
            Round(p+outwards*.123f,p+outwards*.149f,.037f,.029f,Honey);
            const int rows=22, sides=5;
            for(int turn=0;turn<3;turn++)
            {
                var origin=p+outwards*(.029f+.032f*turn)+Y*.034f;
                var width=.125f-.009f*turn;
                float h=fall*(.5f-.034f*turn);
                int first=vertices.Count;
                for(int row=0;row<=rows;row++)
                {
                    float a=(row%rows)*2*PI/rows;
                    float reach=width*(1-.36f*Cos(a));
                    var centre=origin+X*(reach*Sin(a))+Y*(h*(Cos(a)-1));
                    var tangent=X*(reach*Cos(a)+.36f*width*Sin(a)*Sin(a))-Y*(h*Sin(a));
                    var edge=Vector3.Cross(tangent,Z).normalized;
                    for(int j=0;j<sides;j++)
                    {
                        float f=j*2*PI/sides;
                        var n=Cos(f)*edge+Sin(f)*Z;
                        Point(centre+n*.013f,turn==1 ? Honey : Hemp,0x4000,n);
                    }
                    if(row>0) Strip(first+(row-1)*sides,sides);
                }
            }
        }

        static readonly Vector2[] JugProfile={
            new(0,.69f),new(.065f,.78f),new(.21f,.94f),new(.39f,1),
            new(.55f,.97f),new(.65f,.86f),new(.74f,.62f),new(.8f,.39f),
            new(.92f,.39f),new(.94f,.47f),new(1,.47f)
        };

        // A suspended crockery shelf. The fiddle and the two cross rods
        // retain the jugs and nested bowls as the ship rolls.
        void MessShelf(Vector3 basePoint,Vector3 front,float ceiling)
        {
            var along=Vector3.Cross(Y,front);
            var top=basePoint+Y*(ceiling-basePoint.y);
            void Board(Vector3 p,float span,float depth,float height,Color32 stain) =>
                Beam(p-along*(span*.5f),p+along*(span*.5f),depth,height,stain,.006f);
            Board(basePoint-Y*.028f,1.53f,.344f,.056f,Walnut);
            Board(top-Y*.039f,1.486f,.158f,.078f,Oak);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var edge=basePoint+front*(sign*.157f);
                Board(edge+Y*.026f,1.515f,.035f,.061f,Honey);
                var bar=edge+Y*.145f;
                Round(bar-.708f*along,bar+.708f*along,.012f,.012f,Brass,7);
                var lower=basePoint+sign*.688f*along;
                var upper=top+sign*.688f*along;
                // Each end has a broad cheek to receive the two rods.
                Beam(lower+Y*.107f-front*.159f,lower+Y*.107f+front*.159f,.063f,.218f,Oak,.008f);
                Beam(lower+.186f*Y,upper-.042f*Y,.076f,.076f,Oak,.009f);
                Round(lower+.204f*Y,lower+.232f*Y,.056f,.056f,Iron);
                Round(upper-.110f*Y,upper-.075f*Y,.056f,.056f,Iron);
                var pin=lower+.102f*Y+front*.15f;
                Round(pin,pin+.029f*front,.018f,.012f,Brass);
            }

            var ceramic=tier==1 ? new Color32(158,79,47,0) : new Color32(49,109,123,0);
            for(int i=0;i<2;i++)
            {
                var p=basePoint+along*(-.518f+i*.259f);
                float height=i==0 ? .36f : .295f;
                Turn(p,height,.108f,i==0 ? ceramic : Honey,JugProfile);
                Round(p+Y*(height*.49f),p+Y*(height*.55f),.109f,.107f,Linen);
                Round(p+Y*height,p+Y*(height+.029f),.029f,.032f,Walnut);
            }
            for(int i=0;i<4;i++)
            {
                var p=basePoint+along*.039f+Y*(i*.052f);
                Round(p,p+Y*.066f,.074f,.121f,i%2==0 ? Bone : ceramic,12);
                Round(p+Y*.066f,p+Y*.079f,.124f,.124f,Honey,12);
                if(i==3) Round(p+Y*.079f,p+Y*.081f,.113f,.112f,Walnut,12);
            }
            for(int i=0;i<2;i++)
            {
                var p=basePoint+along*(.273f+.218f*i);
                Round(p,p+.166f*Y,.072f,.064f,Iron,10);
                Round(p+.159f*Y,p+.176f*Y,.067f,.066f,Brass,10);
                Round(p+.176f*Y,p+.178f*Y,.058f,.057f,Pitch,10);
                EyeBolt(p+.085f*Y+.089f*along,front,.039f,Brass);
            }
        }
    }
}
