using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    sealed partial class RoomFittings
    {
        // The same yard built all six frames. The cabinet backs are self
        // supporting so the fittings can be turned to either side of a hull.
        void Frame(float height,int stain,bool panel=true)
        {
            for(int s=-1;s<=1;s+=2)
            {
                var basePoint=P(-.413f,0,1.106f*s);
                Box(basePoint+Y*(height*.5f),.093f,height,.095f,Walnut);
                foreach(float y in new[]{.062f,height-.08f})
                    Box(basePoint+Y*y,.103f,.058f,.107f,Brass,.004f);
            }
            if(panel)
                for(int i=0;i<7;i++)
                    Box(P(-.443f,height-.495f,.30f*(i-3)),.052f,.908f,.297f,
                        i%3==1 ? Mahogany : Walnut,.006f);
            Box(P(-.393f,height-.08f,0),.133f,.139f,2.322f,stain,.016f);
            Box(P(-.391f,height-.015f,0),.159f,.03f,2.364f,Honey);
            Box(P(-.318f,height-.123f,0),.021f,.016f,2.33f,Brass,.004f);
            for(int j=-3;j<=3;j++) Stud(P(-.329f,height-.067f,j*.34f),.017f);
        }

        void Shelf(float height,float front,int c,float thick=.065f)
        {
            float back=-.412f;
            float width=(front-back)/3;
            for(int i=0;i<3;i++)
                Box(P(back+width*(i+.5f),height-thick*.5f,0),width-.001f,thick,2.338f,
                    i==1 ? Ash : Oak,.006f);
            Box(P(front+.009f,height-thick*.5f,0),.022f,thick,2.355f,c,.005f);
            for(int s=-1;s<=1;s+=2)
                Stud(P(front+.019f,height-.5f*thick,s*1.073f),.015f);
        }

        void Handle(Vector3 p,float span,int c=Brass)
        {
            for(int sign=-1;sign<=1;sign+=2)
            {
                var lug=p+Z*(sign*span*.5f);
                Rod(lug-X*.004f,lug+X*.043f,.014f,c);
                Stud(lug,.025f,c);
            }
            Turn(p+X*.042f-Z*(span*.5f+.012f),Z,c,10,(0,.018f),(.022f,.019f),
                (.033f,.014f),(span-.009f,.014f),(span+.002f,.019f),(span+.024f,.018f));
        }

        void Bottle(Vector3 p,float h,int c)
        {
            Turn(p,Y,c,16,(0,.19f*h),(.05f*h,.209f*h),(.52f*h,.205f*h),
                (.61f*h,.176f*h),(.71f*h,.096f*h),(.82f*h,.095f*h),
                (.835f*h,.117f*h),(.894f*h,.117f*h),(.92f*h,.095f*h));
            Rod(p+Y*(.914f*h),p+Y*h,.076f*h,Ash);
            Rod(p+Y*(.18f*h),p+Y*(.41f*h),.213f*h,Ivory,16);
            Stud(p+X*(.21f*h)+Y*(.30f*h),.057f*h,Red);
        }

        // A soft, squared pillow or an overfilled sailcloth sack. Smooth the
        // cheeks and taper them into the stitched seam at the ends.
        void Cushion(Vector3 centre,float w,float h,float l,int c)
        {
            var profile=new[]{(-.5f,.62f),(-.416f,.89f),(-.225f,.982f),(.06f,1f),
                (.305f,.956f),(.448f,.84f),(.5f,.48f)};
            const int n=32;
            for(int j=0;j<profile.Length;j++)
            {
                var (a,r)=profile[j];
                int first=vertices.Count;
                for(int i=0;i<=n;i++)
                {
                    float t=Tau*i/n;
                    float x=Cos(t),z=-Sin(t);
                    float dx=Sign(x)*Pow(Abs(x),.4f),dz=Sign(z)*Pow(Abs(z),.4f);
                    var normal=P(x*Abs(x),a*a*a*24,z*Abs(z)).normalized;
                    var offset=P(.5f*w*dx*r,a*h,.5f*l*dz*r);
                    Point(centre+offset,normal,c,.5f+.48f*r*dz,.5f+.46f*dx*r);
                }
                if(j>0) Strip(first-n-1,n);
                if(j==0 || j==profile.Length-1)
                    for(int i=1;i<n-1;i++)
                        if(j==0) Tri(first,first+i+1,first+i);
                        else Tri(first,first+i,first+i+1);
            }
        }

        void RopeCoil(Vector3 centre,float radius,int turns)
        {
            // Lay one continuous Flemish coil, from the eye out to the tail.
            const int steps=32,sides=6;
            float r=radius/(2*turns+2);
            for(int j=0;j<=turns*steps;j++)
            {
                float a=Tau*j/steps;
                float distance=r*(1.04f+1.98f*j/steps);
                var radial=Cos(a)*X+Sin(a)*Z;
                int first=vertices.Count;
                for(int i=0;i<=sides;i++)
                {
                    float t=Tau*i/sides;
                    var normal=radial*Cos(t)+Y*Sin(t);
                    Point(centre+radial*distance+Y*r+normal*r,normal,
                        j/steps%2==0 ? Hemp : Canvas,j/(float)(turns*steps),(float)i/sides);
                }
                if(j>0) Strip(first-sides-1,sides);
            }
        }

        void Dial(Vector3 p,float radius,float angle)
        {
            Turn(p,X,Brass,24,(0,radius),(.024f,radius*1.06f),(.041f,radius));
            Rod(p+X*.04f,p+X*.045f,radius*.87f,Ivory,24);
            Loop(p+X*.042f,X,radius*.9f,.009f,Gold,24);
            for(int j=-5;j<=5;j++)
            {
                var d=Y*Cos(.411f*j)+Z*Sin(.411f*j);
                var a=p+X*.046f;
                Beam(a+d*(radius*.62f),a+d*(radius*.81f),.003f,.007f,j>=4 ? Red : Pitch);
            }
            var pivot=p+X*.05f;
            var hand=Y*Cos(angle)+Z*Sin(angle);
            Beam(pivot-hand*(radius*.19f),pivot+hand*(radius*.70f),.008f,.012f,Red);
            Stud(pivot,.016f,Iron);
        }
    }
}
