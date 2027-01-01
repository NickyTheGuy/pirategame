using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Saddle the inside of a frame with two bolted futtocks, shaped
        // continuously from the turn of the bilge to the beam shelf.
        void InsideRib(Vector3 heel,Vector3 head,Vector3 inward,float belly)
        {
            frames++;
            int start=vertices.Count;
            const int steps=8, ring=8;
            Vector3 At(float t)=>Vector3.Lerp(heel,head,t)-inward*(belly*4*t*(1-t));
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                var p=At(t);
                float r=.058f+.021f*t;
                Vector3 n=Vector3.Cross(At(t+.01f)-At(t-.01f),Z).normalized*inward.x;
                Point(p-r*Z,Walnut,0x4000);
                Point(p+r*Z,Walnut,0x4000);
                Point(p+r*Z+.095f*inward,Oak,0x4000,Z);
                Point(p+(r-.006f)*Z+.109f*inward,Honey,0x4000,(Z+n).normalized);
                Point(p+(r-.019f)*Z+.114f*inward,Oak,0x4000,n);
                Point(p-(r-.019f)*Z+.114f*inward,Oak,0x4000,n);
                Point(p-(r-.006f)*Z+.109f*inward,Honey,0x4000,(n-Z).normalized);
                Point(p-r*Z+.095f*inward,Oak,0x4000,-Z);
                if(i>0) Strip(start+(i-1)*ring,ring);
            }
            Cap(start,ring); Cap(start+steps*ring,ring);
            for(int j=0;j<2;j++)
            {
                var pin=At(j==0 ? .145f : .71f)+inward*.112f;
                Round(pin,pin+.016f*inward,.028f,.021f,Iron,7);
            }
        }

        // A bolster under the original rider, stopped at the coaming or
        // mast partners. The moulding follows the bend of the wooden knee.
        void CrossFrame(Vector3 seat,Vector3 toward,float span,bool bracket)
        {
            if(span<.36f) return;
            var foot=seat-.034f*Y;
            Beam(foot,foot+toward*span,.157f,.068f,Walnut,.013f);
            if(bracket)
            {
                ShipKnee(seat-Y*.067f,toward,Min(.49f,span-.04f),.337f,.133f);
                var heel=foot+.145f*toward;
                Box(heel,.24f,.079f,.166f,Iron,.006f);
            }
            var start=foot+toward*.336f;
            if(span>.58f) Beam(start-.034f*Y,foot+toward*(span-.01f)-.034f*Y,.065f,.014f,Honey,.004f);
        }

        void LowerWorks(DeckJoinery plan)
        {
            if(plan.Pirate!=null)
            {
                if(tier==1) return;
                PirateHold(plan);
            }
            else if(plan.Lowest!=null) NavalDecks(plan);
            else { SweepBenches(plan.Naval); return; }

            int seed=tier;
            foreach(var (a,b) in plan.Hammocks)
            {
                Bunk(a,b,seed++);
                // Side rail for bedding and ditty bags on the fixed outer
                // ledge. The long rail ties the two end uprights together.
                var outboard=Sign(a.x)*X;
                var p=a+.20f*outboard+Y*((plan.Lowest?.y ?? PirateWalk.Hold)-a.y);
                var q=b+.20f*outboard+Y*((plan.Lowest?.y ?? PirateWalk.Hold)-b.y);
                var centre=(p+q)*.5f;
                var axis=(q-p).normalized;
                float space=(q-p).magnitude*.5f-.22f;
                p=centre-space*axis; q=centre+space*axis;
                // Skip the shelf where casks and loose stores use the floor.
                if(plan.Pirate!=null || Abs(centre.z+3.8f)<3.6f) continue;
                for(int j=0;j<=2;j++)
                {
                    var foot=Vector3.Lerp(p,q,j*.5f);
                    Beam(foot,foot+.452f*Y,.092f,.10f,Oak,.009f);
                }
                for(int j=-1;j<=1;j++)
                {
                    var lift=.49f*Y+.119f*j*outboard;
                    Beam(p+lift-.046f*axis,q+lift+.046f*axis,.116f,.076f,Honey,.01f);
                }
                for(int j=-1;j<=1;j+=2)
                {
                    var pos=centre+j*.54f*axis+Y*.652f;
                    var end=pos+.29f*axis;
                    Round(pos-.29f*axis,end,.121f,.121f,j<0 ? Linen : Sacking,14);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var grip=pos+s*.187f*axis;
                        Round(grip-.015f*axis,grip+.015f*axis,.126f,.126f,Hemp);
                    }
                    Round(end,end+.042f*axis,.099f,.042f,Paper);
                }
            }
        }
        static readonly Color32 Sacking=new(156,138,112,0);

        void PirateHold(DeckJoinery plan)
        {
            var h=plan.Pirate;
            float back=plan.Room!=null && plan.Room.Hold ? plan.Room.Front : -(tier==6 ? .334f : .357f)*h.length;
            float front=.355f*h.length;
            float hatch=tier==2 ? -4.788f : tier<6 ? -1.435f : .029f*h.length;
            float foot=hatch+(tier<6 ? 3.28f : 3.328f);
            foreach(float z in h.masts)
                if(z>back && z<front) MastBands(z,PirateWalk.Hold,.037f*h.beam,.032f*h.beam);
            int lights=0;
            for(int i=1;plan.Station(i)<front-.22f;i++)
            {
                float z=plan.Station(i);
                if(z<back+.29f) continue;
                float cut=z>hatch-.21f && z<foot+.22f ? .835f : 0;
                foreach(var mast in h.masts)
                    if(Abs(mast-z)<h.beam*.038f+.11f) cut=Max(cut,h.beam*.038f+.018f);
                float rail=h.HalfWidth(z);
                for(int s=-1;s<=1;s+=2)
                {
                    var inward=-s*X;
                    var seat=new Vector3(s*(rail-.328f),-.242f,z);
                    var heel=new Vector3(s*(rail-.629f),PirateWalk.Hold,z);
                    InsideRib(heel,seat-.109f*inward,inward,.078f);
                    bool bay=false;
                    foreach(var room in h.rooms)
                        if(room.x*s>0 && Abs(room.z-z)<1.37f) bay=true;
                    CrossFrame(seat,inward,Abs(seat.x)-cut,!bay);
                }
                if(i%3==1)
                {
                    int side=(lights++&1)==0 ? -1 : 1;
                    float x=Clamp(rail*.41f,1.027f,2.18f);
                    CageLamp(new(side*x,-.316f,z));
                }
            }
            // Attach the eight original side lights to iron hangers.
            for(int k=0;k<4;k++)
            for(int s=-1;s<=1;s+=2)
            {
                float z=h.length*(k-1.5f)*(.52f/3);
                var p=new Vector3(s*(h.HalfWidth(z)-.53f),-.524f,z);
                var top=p+Y*.38f;
                Round(p,top,.011f,.011f,Iron,6);
                Round(top-.015f*Y,top+.009f*Y,.044f,.044f,Brass);
            }
            float t=front-.357f;
            MessShelf(new(0,-1.53f,t),-Z,-.24f);
            if(tier>=5)
            {
                float z=back+.355f;
                MessShelf(new(-1.92f,-1.57f,z),Z,-.24f);
                for(int sign=-1;sign<=1;sign+=2)
                    HangingLine(new(sign*.41f,-.713f,back+.213f),Z,.73f);
            }
            // A plank sill and a fitted iron collar tie off each side of
            // the hatch. The well is open over the full run of the flight.
            for(int s=-1;s<=1;s+=2)
            {
                var p=new Vector3(s*.813f,-.197f,hatch);
                var q=new Vector3(p.x,p.y,foot);
                Beam(p,q,.096f,.123f,Oak,.012f);
                Box(p,.109f,.137f,.16f,Iron,.008f);
                Box(q,.109f,.137f,.16f,Iron,.008f);
            }
        }

        void NavalDecks(DeckJoinery plan)
        {
            var h=plan.Naval;
            foreach(var lower in h.decks)
            {
                if(lower.y>=0) continue;
                var above=System.Array.Find(h.decks,d=>Abs(d.y-lower.y-2.44f)<.02f);
                if(above==null) continue;
                bool hold=lower==plan.Lowest;
                float lo=lower.start+(hold && tier==3 ? 2.83f : hold ? .26f : 3.35f);
                float hi=lower.end-(hold ? .33f : h.length*.103f);
                float y=above.y-.2705f;
                int lit=0;
                for(int j=1;plan.Station(j)<hi;j++)
                {
                    float z=plan.Station(j);
                    if(z<lo) continue;
                    float cut=0;
                    foreach(var stair in h.stairs)
                        if(Abs(stair.top-above.y)<.05f && z>Min(stair.start,stair.end)-.54f &&
                           z<Max(stair.start,stair.end)+.54f) cut=1.07f;
                    foreach(var box in lower.boxes)
                        if(box.x==0 && Abs(z-box.z)<box.l*.5f+.09f) cut=Max(cut,box.w*.5f);
                    float width=lower.Rail(z);
                    float beam=above.Rail(z);
                    float inner=hold ? width-.42f : beam-.25f;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var top=new Vector3(sign*inner,y,z);
                        var inward=-sign*X;
                        float stop=.26f;
                        if(hold)
                        {
                            InsideRib(new Vector3(sign*inner,lower.y,z),top,inward,0);
                            stop=.114f;
                        }
                        else
                        {
                            bool port=false;
                            foreach(var gun in h.guns)
                                if(Abs(gun.at.y-lower.y)<1.3f && Abs(gun.at.z-z)<.88f) {port=true;break;}
                            if(!port)
                                InsideRib(new Vector3(sign*(width-.21f),lower.y,z),top,inward,.01f);
                        }
                        CrossFrame(top+inward*stop,inward,inner-stop-cut,hold);
                    }
                    if(j%3==0 && inner>1.86f)
                    {
                        // Stay clear of the central mast steps and of the
                        // working tackles and muzzle swings along the sides.
                        float at=Clamp(inner*.42f,1.34f,2.21f);
                        if(at>cut+.18f && at<inner-.48f)
                            CageLamp(new((lit++%2==0 ? 1 : -1)*at,y-.075f,z));
                    }
                }
                if(hold)
                {
                    var ledge=new Vector3(0,lower.y+1.03f,lower.end-.345f);
                    MessShelf(ledge,-Z,above.y-.161f);
                    if(tier>=4)
                    {
                        var aft=new Vector3(-1.13f,ledge.y,lower.start+.347f);
                        MessShelf(aft,Z,above.y-.161f);
                    }
                }
            }
        }

        // There is no enclosed berth deck on the Guardacosta. Fit the
        // inboard thwarts, leather sleeves and loom grips of its 24 sweeps.
        void SweepBenches(WarshipPlan h)
        {
            foreach(float z in new[]{-6.42f,-5.23f,-4.04f,-2.8f,-1.18f,-.26f,1.53f,2.47f,3.41f,4.35f,5.29f,6.23f})
            for(int sign=-1;sign<=1;sign+=2)
            {
                frames++;
                var p=new Vector3(sign*h.waist.Rail(z),.741f,z);
                var along=new Vector3(sign*.894f,-.356f,-.444f).normalized;
                Round(p-.32f*along,p-.145f*along,.073f,.072f,Walnut);
                for(int i=0;i<6;i++)
                {
                    var grip=p+(-.95f+.047f*i)*along;
                    Round(grip,grip+.034f*along,.071f,.071f,Hemp);
                }
                var seat=new Vector3(sign*1.17f,.457f,z);
                Box(seat-.094f*Y,1.008f,.089f,.179f,Oak,.012f);
                Beam(seat-.5f*X+.158f*Z,seat+.5f*X+.158f*Z,.036f,.064f,Honey,.006f);
                for(int k=-1;k<=1;k+=2)
                {
                    var pin=seat+k*.409f*X+.049f*Y;
                    Round(pin,pin+.009f*Y,.019f,.017f,Brass,8);
                }
            }
        }
    }
}
