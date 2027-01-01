using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    sealed partial class RoomFittings
    {
        void Magazine()
        {
            Frame(1.921f,Red,false);
            for(int s=-1;s<=1;s+=2)
            {
                var p=P(.305f,0,s*1.108f);
                Box(p+.94f*Y,.094f,1.88f,.105f,Walnut,.012f);
                foreach(float h in new[]{.084f,.94f,1.789f})
                {
                    Box(p+h*Y,.112f,.098f,.121f,Copper);
                    Stud(p+h*Y+.056f*X,.025f);
                }
                Beam(P(-.38f,.202f,s*1.099f),p+.791f*Y,.069f,.093f,Oak);
                Beam(P(-.38f,1.071f,s*1.099f),p+1.681f*Y,.069f,.093f,Oak);
            }
            foreach(float h in new[]{.113f,.964f,1.819f})
            {
                Shelf(h,.345f,Red,.08f);
                Box(P(.35f,h+.036f,0),.046f,.078f,2.325f,Red);
                Box(P(.375f,h+.029f,0),.014f,.023f,2.31f,Brass);
                for(int j=-3;j<=3;j++) Stud(P(.381f,h+.028f,j*.344f),.013f,Gold);
            }
            for(int j=-1;j<=1;j++)
            {
                PowderKeg(P(-.036f,.113f,.702f*j),.011f*j);
                PowderKeg(P(-.036f,.964f,.702f*j),-.009f*j);
            }
            Box(P(.384f,1.819f,0),.044f,.167f,.546f,Indigo);
            for(int j=-2;j<=2;j++)
                Stud(P(.406f,1.819f,j*.097f),.037f,Gold);
        }

        void PowderKeg(Vector3 p,float offset)
        {
            // Dark head and body show through the joints between the staves.
            const int n=20;
            Turn(p,Y,Walnut,n,(0,.242f),(.158f,.28f),(.375f,.305f),
                (.594f,.28f),(.752f,.242f));
            var profile=new[]{(0f,.254f),(.158f,.291f),(.375f,.317f),(.594f,.291f),(.752f,.254f)};
            for(int j=0;j<n;j++)
            {
                float t=Tau*(j+.5f)/n+offset;
                var normal=X*Cos(t)+Z*Sin(t);
                for(int i=0;i<profile.Length;i++)
                {
                    var (h,r)=profile[i];
                    var slope=(normal+Y*((h-.375f)*.646f)).normalized;
                    int index=vertices.Count;
                    for(int k=0;k<2;k++)
                    {
                        float a=t+(.5f-k)*Tau*.966f/n;
                        var pos=p+Y*h+r*(X*Cos(a)+Z*Sin(a));
                        Point(pos,slope,j%3==1 ? Honey : Oak,h+.135f,k*.42f+.19f);
                    }
                    if(i>0) Strip(index-2,1);
                }
            }
            foreach(var (h,r,d) in new[]{(0f,.261f,.012f),(.151f,.297f,.007f),
                (.546f,.303f,-.006f),(.701f,.274f,-.012f)})
            {
                Turn(p+h*Y,Y,Iron,24,(0,r-.003f),(.007f,r),(.046f,r+d),(.051f,r+d-.003f));
                Stud(p+Y*(h+.024f)+X*(r+.5f*d-.003f),.012f,Brass);
            }
            Turn(p+.274f*Y,Y,Red,28,(0,.313f),(.098f,.324f),(.202f,.313f));
            var cross=p+P(.327f,.376f,0);
            for(int s=-1;s<=1;s+=2)
            for(int end=-1;end<=1;end+=2)
                Beam(cross+X*(.001f*s),cross+P(-.015f,.065f*end,s*.078f*end),
                    .015f,.029f,Ivory,.003f);
            Loop(p+.744f*Y,Y,.241f,.014f,Brass,22);
            Rod(p+.749f*Y,p+.755f*Y,.228f,Ash,20);
            Rod(p+P(0,.754f,.112f),p+P(0,.774f,.112f),.041f,Walnut);
        }

        void Hold()
        {
            Shelf(.113f,.339f,Teal,.113f);
            for(int j=-1;j<=1;j++)
            {
                Crate(P(-.036f,.113f,j*.768f),.696f,j==0 ? Teal : Oak);
                if(j<=0) Crate(P(-.056f,.83f,j*.768f+.019f),.642f,j==0 ? Red : Ash);
            }
            for(int j=0;j<4;j++)
            {
                var bundle=P(-.041f,1.581f,-.886f+.338f*j);
                Cushion(bundle,.546f,.193f,.323f,j==2 ? Sail : Canvas);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float x=sign*.133f;
                    Rod(bundle+P(x,.094f,-.099f),bundle+P(x,.094f,.102f),.011f,Hemp,8);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Rod(bundle+P(x,.095f,k*.1f),bundle+P(x,.039f,k*.158f),.011f,Hemp,8);
                        Rod(bundle+P(x,.042f,k*.158f),bundle+P(x,-.056f,k*.151f),.011f,Hemp,8);
                    }
                }
            }
            RopeCoil(P(-.022f,.832f,.764f),.291f,7);
            // A cargo lantern hangs from the end of a knee-braced gallows.
            var heel=P(-.427f,0,.732f);
            Box(heel+.904f*Y,.083f,1.808f,.091f,Oak);
            Box(heel+P(.213f,1.799f,0),.516f,.082f,.085f,Honey);
            Beam(heel+P(.018f,1.49f,0),heel+P(.283f,1.784f,0),.056f,.062f,Walnut);
            var p=P(-.018f,1.078f,.732f);
            Rod(p+.598f*Y,p+.73f*Y,.016f,Iron);
            Loop(p+.552f*Y,Z,.061f,.013f,Brass);
            Turn(p,Y,Brass,12,(0,.144f),(.036f,.162f),(.088f,.143f),(.101f,.127f));
            Rod(p+.1f*Y,p+.388f*Y,.129f,Ember,10);
            for(int i=0;i<8;i++)
            {
                var post=p+.139f*(X*Cos(i*Tau/8)+Z*Sin(i*Tau/8));
                Rod(post+.058f*Y,post+.415f*Y,.012f,Iron,8);
            }
            Turn(p+.385f*Y,Y,Copper,16,(0,.171f),(.031f,.169f),(.072f,.117f),
                (.096f,.061f),(.127f,.056f));
            Loop(p+.411f*Y,Y,.164f,.013f,Brass);
        }

        void Crate(Vector3 p,float size,int stain)
        {
            float r=size*.5f;
            for(int i=0;i<4;i++)
                Box(p+Y*((i+.5f)*size*.25f),size-.073f,size*.25f-.003f,size-.069f,
                    i%2==0 ? stain : Walnut,.009f);
            for(int s=-1;s<=1;s+=2)
            {
                for(int k=-1;k<=1;k+=2)
                    Box(p+P(s*(r-.041f),r,k*(r-.036f)),.069f,size,.069f,Walnut);
                foreach(float h in new[]{.037f,size-.037f})
                {
                    Box(p+P(s*(r-.021f),h,0),.052f,.074f,size,Honey);
                    Box(p+P(0,h,s*(r-.021f)),size-.085f,.074f,.052f,Honey);
                    Stud(p+P(r+.005f,h,s*(r-.06f)),.015f,Iron);
                }
                float z=s*size*.322f;
                Box(p+P(r+.018f,r,z),.024f,size,.04f,Teal);
                Box(p+P(.012f,size+.008f,z),size+.037f,.019f,.04f,Teal);
                Box(p+P(r+.032f,.19f,z),.014f,.091f,.054f,Brass);
                Box(p+P(r+.041f,.19f,z),.011f,.063f,.029f,Leather);
            }
            Beam(p+P(r-.016f,.076f,-r+.07f),p+P(r-.016f,size-.076f,r-.07f),.041f,.092f,Pine);
            var latch=p+P(r+.009f,size-.074f,0);
            Box(latch,.028f,.112f,.124f,Iron);
            Loop(latch+X*.024f-Y*.032f,X,.036f,.01f,Brass,16);
            Stud(latch+X*.014f,.021f,Gold);
        }
    }
}
