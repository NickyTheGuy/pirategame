using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        static readonly Color32 Linen=new(223,195,149,0), Paper=new(247,221,167,0),
            Glass=new(72,118,129,0), Ink=new(63,80,77,0), Amber=new(255,218,125,0);

        void GreatCabin(Cabin c)
        {
            float w=c.Half, d=c.Front-c.Back, h=c.Height;
            var aft=new Vector3(0,c.Floor,c.Back);
            var face=aft+Z*d;
            var centre=aft+Z*(d*.5f);
            // Run boards right up to the underside of the planks. Leave the
            // original stern door, latch and lanterns in the two pirate holds.
            void Wall(Vector3 a,Vector3 b,bool transverse)
            {
                float span=Vector3.Distance(a,b);
                int n=Mathf.CeilToInt(span/.213f);
                for(int j=0;j<n;j++)
                {
                    var point=Vector3.Lerp(a,b,(j+.5f)/n);
                    float wide=span/n;
                    Beam(point,point+h*Y,transverse ? wide : .102f,transverse ? .102f : wide,
                        j%4==0 ? Walnut : Mahogany,.005f);
                }
                Beam(a+.082f*Y,b+.082f*Y,.143f,.164f,Pitch);
                Beam(a+.167f*Y,b+.167f*Y,.154f,.032f,Oak,.008f);
                Beam(a+.736f*Y,b+.736f*Y,.157f,.083f,Oak);
                Beam(a+.786f*Y,b+.786f*Y,.161f,.023f,trim);
                Beam(a+(h-.11f)*Y,b+(h-.11f)*Y,.165f,.174f,paint);
                Beam(a+(h-.20f)*Y,b+(h-.20f)*Y,.175f,.026f,trim);
            }

            if(!c.Hold) Wall(aft-X*(w-.051f),aft+X*(w-.051f),true);
            float clear=c.ClearHeight;
            Box(face+Y*((h+clear)*.5f),2*c.Door,h-clear,.134f,paint,.016f);
            Beam(face-c.Door*X+Y*clear,face+c.Door*X+Y*clear,.193f,.084f,trim);
            foreach(int sign in new[]{-1,1})
            {
                var side=X*sign;
                var corner=face+w*side;
                var jamb=face+side*c.Door;
                Wall(aft+w*side,corner-Z*.067f,false);
                if(c.Hold)
                {
                    var sole=aft+side*(w-.041f)+Y*.013f;
                    Beam(sole,sole+Z*(d-.063f),.237f,.026f,Oak,.009f);
                }
                Wall(jamb+.069f*side,corner-.077f*side,true);
                Beam(corner,corner+h*Y,.172f,.172f,Oak,.026f);
                Beam(jamb,jamb+Y*h,.155f,.19f,Oak,.022f);
                Beam(jamb,jamb+Y*.205f,.189f,.23f,Pitch);
                Beam(jamb+Y*.20f,jamb+Y*.239f,.19f,.235f,trim);
                Knee(jamb+Y*(clear-.042f)-side*.077f,-side,.211f,.169f,.171f);
                Beam(jamb+side*.011f+Z*.098f+Y*.251f,
                    jamb+side*.011f+Z*.098f+Y*(clear-.12f),.074f,.029f,paint,.009f);
                var span=w-c.Door;
                var p=(jamb+corner)*.5f;
                if(span>.37f)
                {
                    float width=span-.236f;
                    Field(p+.429f*Y+.064f*Z,width,.433f,tier>=6);
                    if(tier>=6 && span>.643f)
                    {
                        LightFrame(p+Z*.051f+Y*.906f,width,Mathf.Min(.891f,h-1.36f));
                        Box(p+Z*.106f+Y*.865f,width+.048f,.082f,.155f,Honey,.016f);
                        Lantern(jamb+.147f*Z+Y*1.553f);
                        if(tier>=8)
                            Scroll(jamb+Z*.059f+Y*1.862f+side*.104f,side,span-.208f,.084f);
                    }
                    else
                    {
                        Field(p+1.375f*Y+.064f*Z,width,.848f,false);
                        Lantern(p+.146f*Z+Y*1.459f);
                    }
                }
                if(tier>=7)
                {
                    Beam(jamb+Z*.115f+Y*.23f,jamb+Z*.115f+Y*(clear-.054f),.03f,.023f,trim);
                    Beam(jamb+Y*(clear-.108f),jamb+Y*(clear-.013f),.213f,.234f,trim);
                }
                for(int j=1;j<=Mathf.FloorToInt(d/.8f);j++)
                {
                    var p0=aft+side*w+Z*(j*d/(Mathf.FloorToInt(d/.8f)+1));
                    Beam(p0,p0+Y*(h-.16f),.157f,.081f,Oak);
                }
            }
            // A brass wind rose over the entrance. The trim follows the
            // header even aboard the lower naval gun decks.
            if(tier>=5)
            {
                // A naval rider can cross the lintel at 2.17 m above the sole.
                // Keep the entire boss below its lower face.
                float lintel=fleet=='P' ? Mathf.Min(h-.256f,clear+.09f) : 2.021f;
                var seal=face+.112f*Z+Y*lintel;
                Beam(face-X*c.Door+Y*(lintel+.03f),face+X*c.Door+Y*(lintel+.03f),
                    .233f,.066f,Walnut,.016f);
                Round(seal,seal+.022f*Z,.141f,.129f,trim,16);
                Round(seal+.022f*Z,seal+.026f*Z,.112f,.112f,paint,16);
                Star(seal+.027f*Z,X,Y,.097f,Gold,Bone);
            }
            if(c.Prize) ChartBoard(aft+Z*.09f+Y*1.38f);
            else if(!c.Hold) SternLights(aft,w,h);
            ChartTable(c);
            Backstaff(c);
            if(c.Seat!=default) Navigator(c);
            if(c.CanSleep) Bed(c.Berth);
            if(tier>=5)
            {
                float width=Mathf.Min(w*.92f,1.8f);
                float len=d-.26f;
                Box(centre+Y*.009f,width,.015f,len,trim);
                Box(centre+Y*.018f,width-.049f,.005f,len-.049f,paint);
                Box(centre+Y*.022f,width-.14f,.004f,len-.14f,trim);
                Box(centre+Y*.025f,width-.173f,.004f,len-.173f,paint);
                if(tier>=7) Star(centre+Y*.028f,X,Z,width*.326f,Bone,trim);
            }
        }

        void Star(Vector3 p,Vector3 u,Vector3 v,float r,Color32 light,Color32 shade)
        {
            Vector3 Ray(int i)
            {
                float t=i*Mathf.PI/8;
                float length=i%2!=0 ? .286f : i%4!=0 ? .65f : 1;
                return p+(u*Mathf.Cos(t)+v*Mathf.Sin(t))*length*r;
            }
            for(int i=0;i<16;i++)
            {
                var c=i%2==0 ? light : shade;
                var hub=p+(v==Y ? Mathf.Min(.021f,r*.17f)*Z : Vector3.zero);
                Point(hub,c); Point(Ray(i),c); Point(Ray(i+1),c);
                int j=vertices.Count;
                Tri(j-3,j-2,j-1);
            }
        }

        void Lantern(Vector3 p)
        {
            // Wall shoe and curved hook carrying the cage.
            var bracket=p-.07f*Z;
            Box(bracket,.082f,.198f,.068f,Iron,.017f);
            Beam(bracket+.064f*Y,p+.223f*Y,.031f,.029f,Brass,.008f);
            Beam(p+.223f*Y,p+.223f*Y+.069f*Z,.031f,.029f,Brass,.008f);
            var a=p-Y*.13f+Z*.066f;
            var b=a+Y*.275f;
            Round(a,b,.076f,.099f,Amber,8);
            for(int i=0;i<6;i++)
            {
                float t=i*Mathf.PI/3;
                var dir=X*Mathf.Cos(t)+Z*Mathf.Sin(t);
                Beam(a+dir*.076f,b+dir*.1f,.014f,.014f,Walnut,0);
            }
            Round(a-Y*.062f,a-Y*.024f,.028f,.096f,Iron);
            Round(a-Y*.027f,a,.09f,.09f,Brass);
            Round(a+.087f*Y,a+.098f*Y,.089f,.09f,Brass,12);
            Round(b,b+.016f*Y,.112f,.126f,Iron,18);
            Round(b+.016f*Y,b+.034f*Y,.126f,.115f,Brass);
            Round(b+.034f*Y,b+.051f*Y,.115f,.077f,Brass);
            Round(b+.051f*Y,b+.065f*Y,.077f,.055f,Brass);
            Round(b+.063f*Y,b+.092f*Y,.037f,.022f,Iron);
        }

        // The shallow Spanish hold has a chart board over the rack.
        void ChartBoard(Vector3 p)
        {
            Box(p,1.5f,.91f,.04f,Oak,.02f);
            Box(p+.023f*Z,1.42f,.83f,.013f,Paper);
            Star(p+.031f*Z+.39f*X+.06f*Y,X,Y,.185f,Ink,paint);
            Islands(p+.031f*Z-.15f*X,X,Y,1.19f,1.28f);
            foreach(int sign in new[]{-1,1})
            {
                var roll=p+Y*(.412f*sign)+Z*.027f;
                Round(roll-X*.75f,roll+X*.75f,.046f,.046f,Honey);
            }
        }

        void Islands(Vector3 p,Vector3 u,Vector3 v,float w,float h)
        {
            for(int i=0;i<6;i++)
            {
                var middle=p+u*((i%3-1.25f)*w*.143f)+v*((i-2)*h*.064f);
                float size=w*(i==2 ? .106f : .068f);
                int first=vertices.Count;
                for(int j=0;j<11;j++)
                {
                    float angle=j*(Mathf.PI*2/11);
                    float radius=size*(1-.42f*Mathf.Sin(j*3.5f+i));
                    Point(middle+radius*(u*Mathf.Cos(angle)+v*(Mathf.Sin(angle)*.56f)),Ink);
                }
                Point(middle,Ink);
                for(int j=0;j<11;j++) Tri(first+11,first+j,first+(j+1)%11);
            }
        }

        // The three ensigns have distinct cabin furniture. A compass and
        // crossed blades, a fouled anchor or a scallop shell in relief.
        void Badge(Vector3 p,float r)
        {
            void Stroke(float x,float y,float u,float v,float w,Color32 colour) =>
                Beam(p+r*(X*x+Y*y),p+r*(X*u+Y*v),r*w,r*w,colour,.004f);
            if(fleet=='S')
            {
                for(int i=-4;i<=4;i++)
                {
                    float t=i*.275f;
                    var eye=p+Y*(-.64f*r);
                    Round(eye,eye+(X*Mathf.Sin(t)+Y*Mathf.Cos(t))*r*1.49f,.013f*r,r*.164f,
                        i%2==0 ? Gold : Honey,7);
                }
            }
            else if(fleet=='B')
            {
                Stroke(0,.65f,0,-.74f,.174f,Gold);
                Stroke(-.68f,.43f,.68f,.43f,.14f,Bone);
                for(int side=-1;side<=1;side+=2)
                {
                    Stroke(0,-.79f,.48f*side,-.56f,.17f,Gold);
                    Stroke(.48f*side,-.56f,.77f*side,-.23f,.16f,Gold);
                    Stroke(.81f*side,-.10f,.49f*side,-.18f,.145f,Gold);
                }
                var eye=p+Y*(r*.71f);
                Round(eye,eye+.014f*Z,.204f*r,.204f*r,Gold);
                Round(eye+.014f*Z,eye+.016f*Z,.11f*r,.11f*r,paint);
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                {
                    Stroke(-s*.82f,-.62f,s*.62f,.54f,.151f,Bone);
                    Stroke(s*.62f,.54f,s*.737f,.823f,.126f,Bone);
                    Stroke(-s*.73f,-.17f,-s*.34f,-.67f,.127f,Gold);
                }
                Round(p,p+.018f*Z,r*.395f,r*.351f,paint,12);
                Star(p+.019f*Z,X,Y,r*.32f,Gold,Honey);
            }
        }

        void Scroll(Vector3 centre,Vector3 side,float length,float height)
        {
            Vector3 Curve(float t)=>centre+side*(length*t)+Y*(height*Mathf.Sin(t*Mathf.PI));
            for(int j=0;j<10;j++)
            {
                float t=j*.1f;
                Beam(Curve(t),Curve(t+.102f),.021f,.026f,trim,.005f);
            }
            for(int j=1;j<=3;j++)
            {
                var p=Curve(.15f*j);
                Round(p,p+side*.095f+Y*.087f,.036f,.005f,Honey,7);
            }
        }

        void Navigator(Cabin room)
        {
            // A captain's stool tucked against the desk. Both the seat and
            // the hand-rest stay outside the central route from the doors.
            var seat=room.Seat;
            for(int i=0;i<4;i++)
            {
                var s=(i<2 ? -1 : 1)*X+(i%2==0 ? Z : -Z);
                Round(seat+s*.16f,seat+.44f*Y+s*.13f,.037f,.028f,Oak,8);
            }
            Round(seat+Y*.402f,seat+Y*.458f,.233f,.234f,Honey,16);
            Round(seat+Y*.458f,seat+Y*.468f,.228f,.229f,trim,24);
            Round(seat+Y*.468f,seat+Y*.488f,.229f,.212f,paint,32);
            Round(seat+Y*.488f,seat+Y*.506f,.212f,.162f,paint,32);
            for(int j=-1;j<=1;j+=2)
            {
                var basePoint=seat+.145f*X+(j*.128f)*Z;
                var peak=basePoint+Y*.983f+.056f*X;
                Round(basePoint+Y*.42f,peak,.031f,.025f,Oak,8);
                Round(peak,peak+.035f*Y,.044f,.025f,trim);
            }
            Box(seat+.19f*X+.86f*Y,.066f,.163f,.333f,paint,.018f);
            Box(seat+.19f*X+.942f*Y,.081f,.024f,.342f,Brass,.007f);

            // A tabletop brass telescope on a pivot and three splayed legs.
            var swivel=room.Desk+.82f*Y+Z*(.405f*room.Length);
            for(int i=0;i<3;i++)
            {
                float t=i*2*Mathf.PI/3;
                var leg=swivel+.043f*Y+.11f*(X*Mathf.Cos(t)+Z*Mathf.Sin(t));
                Round(leg,swivel+.269f*Y,.014f,.009f,Oak,7);
            }
            var barrel=swivel+.289f*Y;
            var axis=new Vector3(-.89f,.19f,-.31f);
            Round(barrel-.249f*axis,barrel-.073f*axis,.032f,.032f,Brass);
            Round(barrel-.077f*axis,barrel+.288f*axis,.046f,.059f,Ink);
            Round(barrel+.25f*axis,barrel+.296f*axis,.064f,.064f,Gold);
            Round(barrel-.063f*axis,barrel-.04f*axis,.053f,.053f,Gold);
            Round(barrel+.296f*axis,barrel+.302f*axis,.053f,.05f,Pitch);
            Round(barrel+.302f*axis,barrel+.307f*axis,.047f,.042f,Glass,20);
        }


        // A working backstaff hung above the charts. The two graduated
        // arcs share a pivot. Dimensions follow Greenwich NAV0048, c.1700.
        void Backstaff(Cabin c)
        {
            var pivot=new Vector3(-c.Half+.119f,c.Floor+(tier<6 ? 1.334f : 1.802f),c.Desk.z+.311f);
            const float radius=.612f;
            Vector3 At(float r,float angle)=>pivot+r*(Mathf.Sin(angle*Mathf.Deg2Rad)*Y-Mathf.Cos(angle*Mathf.Deg2Rad)*Z);
            var bottom=At(radius,0);
            var peak=At(radius,30);
            var joint=At(radius*.79f,0);
            // Brass hooks are anchored in the planking behind the rule.
            foreach(float r in new[]{.142f,.469f})
            {
                var hook=At(r,0)-Y*.023f;
                Round(hook-.069f*X,hook+.021f*X,.012f,.012f,Brass,8);
                Round(hook+.021f*X,hook+.021f*X+.029f*Y,.012f,.009f,Brass,8);
            }
            Beam(bottom-Z*.021f,pivot,.021f,.029f,Oak,.004f);
            Beam(peak,pivot,.021f,.025f,Oak,.004f);
            Beam(joint,At(radius*.84f,30),.015f,.024f,Oak,.004f);
            Beam(At(.15f,0)+X*.011f,At(.349f,0)+X*.011f,.002f,.015f,Bone,0);
            void Arc(float size,float width,int sweep,int count)
            {
                int start=vertices.Count;
                for(int i=0;i<=count;i++)
                {
                    float theta=(float)sweep*i/count;
                    var inner=At(size-width,theta);
                    var outer=At(size,theta);
                    Point(inner-.012f*X,Honey); Point(outer-.012f*X,Honey);
                    Point(outer+.012f*X,Bone); Point(inner+.012f*X,Bone);
                    if(i!=0) Strip(vertices.Count-8,4);
                }
                Cap(start,4);
                Cap(vertices.Count-4,4);
                for(int i=1;i<count;i++)
                {
                    float theta=(float)sweep*i/count;
                    float len=width*(i%5==0 ? .8f : .42f);
                    Beam(At(size-.002f,theta)+.013f*X,At(size-len,theta)+.013f*X,.002f,.002f,Ink,0);
                }
            }
            Arc(radius,.039f,30,30);
            Arc(.084f,.02f,-60,10);
            Beam(pivot,At(.084f,-60),.017f,.021f,Oak,.003f);
            foreach(var pin in new[]{pivot,bottom,peak,joint,At(radius*.84f,30)})
                Round(pin+.011f*X,pin+.017f*X,.012f,.009f,Gold,4);
        }

        void ChartTable(Cabin c)
        {
            var p=c.Desk;
            float w=c.Breadth,l=c.Length;
            var top=p+Y*.82f;
            foreach(int i in new[]{-1,1})
            foreach(int j in new[]{-1,1})
            {
                var a=p+X*(i*(w*.5f-.081f))+Z*(j*(l*.5f-.081f));
                Turn(a,.59f,.058f,Oak,Stanchion,10);
                Round(a+Y*.118f,a+Y*.17f,.063f,.063f,trim,8);
            }
            Box(top-.139f*Y,w-.083f,.187f,l-.083f,Walnut,.014f);
            Slab(top-.054f*Y,w-.029f,.023f,l-.029f,.053f,trim);
            Slab(top,w,.085f,l,.066f,Honey);
            int drawers=l>1.3f ? 3 : 2;
            for(int j=0;j<drawers;j++)
            {
                float size=(l-.142f)/drawers;
                var drawer=top+X*(w*.5f-.033f)-Y*.142f+Z*(size*(j-(drawers-1)*.5f));
                Box(drawer,.028f,.126f,size-.017f,Oak,.009f);
                var handle=drawer+X*.013f;
                Round(handle,handle+.019f*X,.021f,.019f,Iron);
                Round(handle+.019f*X,handle+.042f*X,.024f,.026f,Brass);
            }
            var map=top+Y*.047f;
            Box(map,w*.81f,.008f,l*.66f,Paper);
            for(int j=-1;j<=1;j+=2)
            {
                var roll=map+Z*(j*.326f*l)+Y*.015f;
                Round(roll-X*(.418f*w),roll+X*(.418f*w),.024f,.024f,Linen);
            }
            Star(map+X*(.18f*w)+Y*.005f-Z*(.134f*l),X,Z,w*.139f,Ink,paint);
            Islands(map+Y*.005f,X,Z,w,l);
            var inkwell=top+Y*.043f+Z*((c.Seat==default ? .415f : -.415f)*l);
            Round(inkwell,inkwell+.083f*Y,.049f,.033f,Iron);
            Beam(inkwell+.08f*Y,inkwell+Y*.293f-X*.094f,.013f,.016f,Bone,0);
            if(tier<6) return;
            // Bound logbooks and a rolled chart over the writing desk.
            var shelf=p+Y*1.37f-X*(w*.5f);
            Box(shelf,.31f,.046f,l-.026f,Honey,.009f);
            foreach(int end in new[]{-1,1})
            {
                var stop=shelf+Z*(end*(l*.5f-.056f));
                Box(stop+Y*.142f,.277f,.302f,.035f,Walnut,.011f);
                Knee(stop-.023f*Y-.043f*X,X,.185f,.137f,.058f);
            }
            int count=tier>=8 ? 9 : 5;
            for(int j=0;j<count;j++)
            {
                float h=.211f+((j*7)%5)*.019f;
                var spine=shelf+Z*(j-(count-1)*.5f)*.081f+Y*(.024f+h*.5f);
                var binding=j%3==1 ? paint : j%3==0 ? Walnut : Ink;
                Beam(spine+X*.08f-Y*(h*.5f),spine+X*.08f+Y*(h*.5f),.067f,.076f,binding,.031f);
                Box(spine-X*.027f,.164f,h-.016f,.058f,Linen,.004f);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(spine-X*.02f+Z*(k*.032f),.182f,h,.008f,binding,.006f);
                    Box(spine+.113f*X+Y*(k*h*.337f),.006f,.009f,.04f,Gold);
                }
            }
        }

        // Sweep a rounded rectangle through the section of a writing
        // board, or the softer roll at the edge of a cushion. The flat
        // inner land stays level for charts, feet and the bed linen.
        static readonly Vector2[] BoardEdge={
            new(-1,.61f),new(-.85f,.24f),new(-.56f,.16f),new(-.4f,.26f),
            new(-.2f,.32f),new(.11f,.09f),new(.36f,0),new(.62f,.075f),
            new(.866f,.36f),new(1,.79f)
        };
        static readonly Vector2[] PadEdge={
            new(-1,1),new(-.91f,.54f),new(-.67f,.226f),new(-.39f,.06f),
            new(-.12f,0),new(.09f,.015f),new(.37f,.10f),new(.7f,.299f),
            new(.904f,.66f),new(1,1.25f)
        };
        void Slab(Vector3 centre,float width,float height,float length,float corner,Color32 colour,bool soft=false)
        {
            float radius=Mathf.Min(height*.5f,corner*.71f);
            var profile=soft ? PadEdge : BoardEdge;
            uint uv=Surface(colour,Z);
            int first=vertices.Count;
            const int steps=6,n=4*(steps+1);
            for(int row=0;row<profile.Length;row++)
            {
                var q=profile[row];
                float r=corner-radius*q.y;
                var tangent=profile[Mathf.Min(profile.Length-1,row+1)]-profile[Mathf.Max(0,row-1)];
                var slope=new Vector2(tangent.x*height*.5f,tangent.y*radius).normalized;
                for(int k=0;k<4;k++)
                {
                    var p=centre+new Vector3((k==0 || k==3 ? 1 : -1)*(width*.5f-corner),
                        height*.5f*q.x,(k<2 ? 1 : -1)*(length*.5f-corner));
                    for(int j=0;j<=steps;j++)
                    {
                        float t=(k+j/(float)steps)*Mathf.PI*.5f;
                        var ray=X*Mathf.Cos(t)+Z*Mathf.Sin(t);
                        var direction=row==0 ? -Y : row==profile.Length-1 ? Y : slope.x*ray+slope.y*Y;
                        Point(p+r*ray,colour,uv,direction);
                    }
                }
                if(row>0) Strip(vertices.Count-2*n,n);
            }
            Cap(first,n);
            Cap(vertices.Count-n,n);
        }

        // A short scalloped valance hangs from the open side of the
        // canopy. Continue the piping along the hem as the cloth sags.
        void Valance(Vector3 p)
        {
            const int folds=7,steps=folds*12;
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                float wave=Mathf.Sin(t*folds*Mathf.PI);
                var at=p+Z*((t-.5f)*1.83f)+Y*1.848f-X*.369f;
                var hem=at-Y*(.075f+.092f*wave*wave)-X*(.008f+.018f*wave*wave);
                var dye=(Color)paint;
                dye*=.73f+.31f*wave*wave;
                int k=vertices.Count;
                Point(at,paint); Point(hem+Y*.015f,dye); Point(hem,trim);
                if(i==0) continue;
                Tri(k-3,k,k+1); Tri(k-3,k+1,k-2);
                Tri(k-2,k+1,k+2); Tri(k-2,k+2,k-1);
            }
        }

        void Bed(Vector3 p)
        {
            Box(p+Y*.226f,.70f,.404f,1.86f,Oak,.03f);
            Box(p+Y*.051f,.707f,.102f,1.86f,Pitch,.024f);
            foreach(int side in new[]{-1,1})
            {
                var drawer=p-X*.354f+Z*(side*.423f)+Y*.242f;
                Box(drawer,.041f,.241f,.796f,Walnut,.014f);
                Box(drawer-X*.026f,.025f,.185f,.734f,Mahogany,.012f);
                Round(drawer-X*.037f,drawer-X*.076f,.029f,.024f,Brass,10);
            }
            Slab(p+Y*.475f,.698f,.094f,1.806f,.069f,Linen,true);
            Slab(p+Y*.54f+Z*.194f,.717f,.102f,1.383f,.079f,paint,true);
            Slab(p+Y*.585f-.688f*Z,.533f,.141f,.316f,.113f,Paper,true);
            Slab(p+Y*.591f-.384f*Z,.67f,.012f,.051f,.018f,trim,true);
            foreach(int end in new[]{-1,1})
            {
                var at=p+Z*(end*.94f);
                Box(at+Y*.35f,.769f,.66f,.069f,Walnut,.033f);
                for(int i=-1;i<=1;i+=2)
                {
                    var t=at+i*.35f*X;
                    float h=tier>=8 ? 1.94f : .77f;
                    Round(t,t+.708f*Y,.045f,.045f,Oak);
                    if(tier>=8) Turn(t+.708f*Y,h-.708f,.046f,Oak,Stanchion);
                    else Round(t+.708f*Y,t+Y*h,.045f,.04f,Oak);
                    Round(t+h*Y,t+(h+.027f)*Y,.05f,.064f,trim);
                    Round(t+(h+.027f)*Y,t+(h+.058f)*Y,.064f,.052f,trim);
                    Round(t+(h+.058f)*Y,t+(h+.075f)*Y,.052f,.023f,trim);
                }
            }
            if(tier>=8)
            {
                Slab(p+1.91f*Y,.805f,.095f,1.982f,.071f,paint);
                Slab(p+1.855f*Y,.815f,.027f,1.992f,.067f,trim);
                Valance(p);
                Curtain(p);
            }
        }

        // Gathered curtain with a scalloped hem and a tied waist.
        void Curtain(Vector3 bed)
        {
            const int folds=50,steps=24;
            for(int j=0;j<=steps;j++)
            {
                float t=j/(float)steps;
                float pinch=Mathf.SmoothStep(1,0,Mathf.Abs(t-.43f)*2);
                for(int i=0;i<=folds;i++)
                {
                    float s=i/(float)folds;
                    float wave=Mathf.Cos(s*10*Mathf.PI);
                    var v=bed+new Vector3(-.366f-.023f*wave-.029f*(1-pinch),
                        .585f+t*1.279f+.025f*wave*(1-t),-.825f+(s-.25f)*(.463f-.291f*pinch));
                    var c=(Color)paint;
                    c*=.84f+.18f*wave;
                    Point(v,j==10 || j==0 ? trim : (Color32)c);
                    int n=vertices.Count-1;
                    if(i==0 || j==0) continue;
                    Tri(n-folds-2,n-1,n);
                    Tri(n,n-folds-1,n-folds-2);
                }
            }
        }
    }
}
