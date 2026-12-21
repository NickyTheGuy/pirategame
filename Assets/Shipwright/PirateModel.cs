using System;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Original costume meshes. Dimensions in metres, local forward +Z.
    public sealed partial class ShipModel
    {
        // Loft elliptical sections. The open sweep is used for split coat tails.
        void Skin(V origin, int color, float opening, params (float y,float rx,float rz,float z)[] rings)
        {
            int steps=showingHand ? 18 : 10;
            V Point(int row,int col)
            {
                var t=rings[row];
                float a=opening+(Tau-2*opening)*col/steps;
                return origin+P(t.rx*Sin(a),t.y,t.z+t.rz*Cos(a));
            }
            for(int j=1;j<rings.Length;j++)
            for(int i=1;i<=steps;i++)
                Quad(Point(j-1,i-1),Point(j-1,i),Point(j,i),Point(j,i-1),color);
        }

        void Oval(V center,float x,float y,float z,int color,int sides=10)
        {
            if(!showingHand) sides=6;
            int bands=sides/2+1;
            V Point(int j,int i)
            {
                float a=Tau*i/sides, b=Tau*(j/(float)bands-.5f)*.5f;
                return center+P(x*Cos(b)*Sin(a),y*Sin(b),z*Cos(b)*Cos(a));
            }
            for(int j=1;j<=bands;j++)
            for(int i=1;i<=sides;i++)
                Quad(Point(j-1,i-1),Point(j-1,i),Point(j,i),Point(j,i-1),color);
        }

        void Hoop(V center,float radius,float width,int color)
        {
            V Point(float angle) => center+P(radius*Cos(angle),radius*Sin(angle),0);
            for(int i=0;i<12;i++) Rod(Point(Tau*i/12),Point(Tau*(i+1)/12),width,color,5);
        }

        void Pirate(Hand hand)
        {
            int id=hand.Appearance;
            bool beard=id==1 || id==4 || id==6 || id==8 || id==11 || id==12 || id==14;
            int[] skinTones={0xF5AD72,0xAE603B,0xD78954,0x854637,0xF8C090,0xC77347};
            int[] coats={0x087E92,0xCB3728,0x323E79,0x359874,0xCE392D,0x16739A,0xAB5129,0x773D85,
                0x203E76,0xA02F46,0x197462,0xB44731,0x783787,0xDD702A,0x285581,0x008887};
            int[] hairColors={0x883723,0x301C24,0x532427,0x251A25,0xC16A2F,0x241825,0xDED1BB,0x3C2027};
            int skin=skinTones[(id*5+id/4)%6],coat=coats[id],hair=hairColors[id%8];
            int lining=Tint(coat,.52f), scarf=id%3==1 ? 0x10B5AD : 0xF14329;
            int leather=0x603426, edge=0xB36934, metal=0xFFBC41, pants=id%3==2 ? 0xB78757 : 0x344365;
            bool shortCoat=id%4==1 || id%4==2;
            float shoulder=beard ? .267f : .221f;
            int start=Faces.Count;
            for(int side=-1;side<=1;side+=2)
            {
                float s=side;
                V baseFoot=P(s*(s>0?.203f:.241f),0,s*.071f);
                V ankle=baseFoot+Y*.116f;
                V knee=P(.156f*s,.535f,.045f+s*.056f);
                V thigh=P(.112f*s,.91f,0);
                // Breeches, turned boot tops and leather heels.
                Rod(knee,thigh,.113f,pants,12,.14f);
                Oval(knee+Y*.088f,.124f,.145f,.126f,pants);
                Rod(ankle,knee,.072f,leather,10,.103f);
                Rod(V.Lerp(ankle,knee,.69f),knee,.113f,0x81442A,10,.126f);
                Rod(knee-Y*.022f,knee,.13f,edge,10);
                Rod(ankle,ankle+Y*.04f,.083f,edge);
                Skin(baseFoot,Tar,0,(0,.089f,.151f,.057f),(.036f,.092f,.153f,.057f),(.04f,0,0,.057f));
                Skin(baseFoot,leather,0,(.035f,.09f,.15f,.057f),(.084f,.091f,.15f,.058f),
                    (.115f,.081f,.086f,.006f),(.18f,.063f,.069f,0));
                Box(ankle+P(s*.07f,.015f,.041f),.037f,.044f,.047f,metal);
            }

            float hem=shortCoat?.81f:.56f;
            // Cutaway outer coat, waistcoat, linen and rolled collar.
            Skin(V.Zero,coat,.77f,(hem,.355f,.276f,-.071f),(.86f,.298f,.216f,-.046f),
                (1.035f,.213f,.152f,0),(1.32f,shoulder+.021f,.168f,0),(1.415f,shoulder+.014f,.134f,0),
                (1.495f,.104f,.088f,0));
            Skin(V.Zero,lining,.76f,(hem,.356f,.277f,-.071f),(hem+.034f,.35f,.272f,-.068f));
            Skin(V.Zero,metal,.76f,(hem+.02f,.356f,.277f,-.071f),(hem+.032f,.354f,.275f,-.069f));
            Skin(V.Zero,0xE59338,0,(.847f,.243f,.178f,0),(1.07f,.204f,.15f,0),
                (1.32f,shoulder,.159f,0),(1.416f,shoulder,.125f,0),(1.47f,.117f,.105f,0));
            Skin(V.Zero,Cloth,0,(1.32f,.037f,.02f,.146f),(1.44f,.139f,.081f,.067f),(1.48f,.089f,.093f,.022f));
            Rod(P(0,1.415f,0),P(0,1.61f,.01f),.089f,skin);
            for(int s=-1;s<=1;s+=2)
            {
                float d=s;
                V lapel=P(d*.173f,1.414f,.112f), waist=P(d*.128f,1.014f,.144f);
                V outer=P(d*(shoulder+.015f),1.357f,.075f);
                Quad(waist,lapel,outer,P(.19f*d,1.04f,.079f),coat);
                Tri(lapel,P(d*.113f,1.506f,.075f),P(.226f*d,1.468f,.053f),lining);
                Beam(waist,lapel,.019f,.021f,metal);
                Beam(waist,P(.247f*d,hem+.01f,.131f),.019f,.017f,metal);
                for(int k=0;k<6;k++)
                {
                    V p=V.Lerp(waist,lapel,k*.143f+.14f);
                    Rod(p+X*d*.003f,p+X*d*.041f,.008f,Gold,6);
                    Oval(p+P(.046f*d,0,0),.014f,.014f,.012f,metal,6);
                }
                // Asymmetric idle pose. The left hand rests on the sash.
                bool onHip=s==(id%2==0?1:-1);
                V arm=P(d*shoulder,1.362f,0);
                V elbow=onHip ? P(d*.427f,1.164f,-.022f) : P(d*(shoulder+.096f),1.10f,.042f);
                V wrist=onHip ? P(.273f*d,1.008f,.164f) : P(d*.38f,.866f,.134f);
                int sleeve=shortCoat ? Cloth : coat;
                Oval(arm,.108f,.101f,.117f,sleeve);
                Rod(arm,elbow,.106f,sleeve,10,.084f);
                Oval(elbow,.087f,.094f,.09f,sleeve);
                Rod(elbow,wrist,.085f,sleeve,10,.051f);
                V cuff=V.Lerp(elbow,wrist,.44f);
                Rod(cuff,V.Lerp(cuff,wrist,.89f),.11f,shortCoat ? 0xEBCDA6 : lining,10,.069f);
                Rod(cuff,V.Lerp(cuff,wrist,.17f),.111f,metal,10,.108f);
                Rod(V.Lerp(cuff,wrist,.86f),wrist+V.Normalize(wrist-cuff)*.009f,.079f,Cloth,10,.071f);
                V handPoint=wrist+(onHip ? P(-.055f*d,-.033f,.043f) : P(0,-.063f,0));
                Oval(handPoint,.053f,.071f,.055f,skin);
                Oval(handPoint+P(-d*.043f,.012f,.03f),.023f,.043f,.025f,skin,6);
                if(showingHand) for(int k=0;k<4;k++)
                    Oval(handPoint+P((k-1.5f)*.021f,-.035f,.026f),.012f,.041f,.025f,skin,6);
                if(hand.IsMate)
                {
                    Oval(arm+Y*.085f,.121f,.043f,.144f,Gold);
                    for(int k=0;k<7;k++) Rod(arm+P(.093f*d,.08f,(k-3)*.026f),
                        arm+P(.123f*d,-.013f,(k-3)*.026f),.009f,Brass,5);
                }
            }
            for(int k=0;k<5;k++) Oval(P(0,1.115f+.046f*k,.158f),.012f,.012f,.009f,Gold,6);
            // Diagonal baldric and brass slide.
            V strapA=P(-.181f,1.457f,.125f),strapB=P(.182f,1.054f,.171f);
            for(int k=0;k<8;k++)
            {
                V Strap(float t) => V.Lerp(strapA,strapB,t)+Z*(.038f*Sin(t*Tau*.5f));
                V a=Strap(k/8f),b=Strap((k+1)/8f),w=P(.032f,.029f,0);
                Quad(a-w,b-w,b+w,a+w,leather);
                Beam(a+w,b+w,.007f,.008f,edge);
                if(k==3) Beam(a-w*1.18f,a+w*1.18f,.021f,.017f,metal);
            }
            Beam(P(-.185f,1.454f,-.115f),P(.176f,1.054f,-.16f),.079f,.023f,leather);
            // Knotted neck cloth, sash, buckle and two loose ends.
            Skin(V.Zero,scarf,0,(1.399f,.138f,.119f,.034f),(1.458f,.146f,.144f,.014f),(1.506f,.111f,.116f,0));
            Oval(P(-.048f,1.432f,.164f),.047f,.044f,.038f,scarf);
            Tri(P(-.063f,1.436f,.181f),P(-.021f,1.412f,.18f),P(.01f,1.317f,.174f),scarf);
            Skin(V.Zero,scarf,0,(.924f,.259f,.198f,0),(.974f,.255f,.201f,0),(1.094f,.236f,.171f,0));
            Skin(V.Zero,leather,0,(.965f,.261f,.21f,0),(1.033f,.255f,.199f,0));
            Box(P(0,1,.213f),.134f,.094f,.025f,metal);
            Box(P(0,1,.231f),.095f,.056f,.015f,leather);
            Box(P(.029f,1,.244f),.067f,.01f,.014f,Gold);
            Oval(P(-.178f,.961f,.169f),.066f,.068f,.055f,scarf);
            Quad(P(-.221f,.963f,.181f),P(-.14f,.961f,.19f),P(-.211f,.64f,.24f),P(-.326f,.572f,.227f),scarf);
            Tri(P(-.2f,.94f,.19f),P(-.138f,.93f,.187f),P(-.16f,.73f,.23f),scarf);
            // Curved scabbard, basket guard, grip and pommel.
            V guard=P(-.295f,.944f,.143f),tip=P(-.448f,.42f,-.464f),mid=P(-.368f,.638f,-.13f);
            Rod(guard,mid,.043f,leather,8,.035f);
            Rod(mid,tip,.036f,leather,8,.026f);
            Rod(V.Lerp(mid,tip,.86f),tip,.033f,Brass,8,.022f);
            V pommel=guard+P(.012f,.158f,.159f);
            Rod(guard,pommel,.027f,Tar);
            Oval(pommel,.041f,.037f,.037f,metal);
            Rod(guard-X*.076f,guard+X*.063f,.024f,metal);
            V knuckle=guard+P(-.079f,.037f,.13f);
            Rod(guard-X*.074f,knuckle,.014f,metal);
            Rod(knuckle,pommel,.013f,metal);
            Equipment(hand.Specialty);
            PirateHead(id,skin,hair,scarf,beard,hand.IsMate);
            float build=id%4==1 ? 1.09f : id%4==2 ? .96f : 1;
            float stature=1-(id%3)*.017f;
            V Fit(V v) => P(v.X*build,v.Y*stature,v.Z);
            for(int i=start;i<Faces.Count;i++)
            {
                var t=Faces[i];
                t.A=Fit(t.A); t.B=Fit(t.B); t.C=Fit(t.C);
                Faces[i]=t;
            }
        }

        void Equipment(Duty specialty)
        {
            // A different kit hangs off the free side of the belt for each trade.
            V belt=P(.225f,.954f,.158f);
            Rod(belt+Y*.067f,belt-Y*.06f,.029f,0x844225);
            if(specialty==Duty.Sailor)
            {
                // Coiled line and a small brass compass.
                for(int k=0;k<4;k++)
                    Hoop(belt+P(.038f,-.115f,.009f*k),.094f-.004f*k,.011f,k%2==0?Gold:0xCD8136);
                Box(belt+P(.032f,-.018f,.009f),.038f,.08f,.09f,Dark);
                var p=P(-.127f,1.175f,.152f);
                Rod(p,p+Z*.024f,.047f,Brass,12);
                Rod(p+Z*.025f,p+Z*.03f,.036f,Cloth,12);
                Tri(p+P(-.029f,-.024f,.032f),p+P(-.006f,.007f,.032f),p+P(.024f,.021f,.032f),Red);
            }
            else if(specialty==Duty.Gunner)
            {
                // Brass-capped powder horn on a shoulder strap.
                V a=belt+P(-.075f,-.057f,.047f),b=a+P(.057f,-.147f,.02f),tip=b+P(.145f,-.107f,0);
                Rod(a,b,.057f,0xF7D69A,12,.043f);
                Rod(b,tip,.044f,0xF7D69A,12,.014f);
                Rod(a,V.Lerp(a,b,.17f),.064f,Brass,12);
                Rod(tip,V.Lerp(tip,b,.14f),.021f,Brass);
                for(int i=0;i<3;i++)
                {
                    V p=P(-.133f+.06f*i,1.405f-.065f*i,.183f+.013f*i);
                    Rod(p,p+P(.054f,.045f,0),.018f,Dark);
                    Rod(p,p+P(.019f,.016f,0),.02f,Brass);
                }
            }
            else if(specialty==Duty.Shipwright)
            {
                V top=belt+P(.059f,-.089f,.047f),end=top+P(.087f,-.358f,-.012f);
                Rod(belt+X*.021f,top,.031f,Dark);
                Rod(top,end,.024f,0x96522C);
                Beam(top-P(.125f,.029f,0),top+P(.127f,.03f,0),.104f,.107f,Oak);
                for(int d=-1;d<=1;d+=2)
                {
                    V face=top+d*P(.117f,.027f,0);
                    Beam(face,face+d*P(.034f,.008f,0),.113f,.116f,Brass);
                }
                Rod(V.Lerp(top,end,.12f),V.Lerp(top,end,.22f),.038f,Dark);
            }
            else
            {
                V bag=belt+P(.019f,-.129f,0);
                Box(bag,.241f,.193f,.118f,0x7F4023);
                Box(bag+P(0,.056f,.017f),.248f,.091f,.123f,0xB16B35);
                Box(bag+Z*.083f,.065f,.09f,.019f,Gold);
                Box(bag+Z*.094f,.044f,.057f,.016f,Dark);
                for(int k=0;k<3;k++)
                {
                    V v=bag+P((k-1)*.076f,.084f,-.022f);
                    Rod(v,v+Y*.058f,.029f,k==1 ? 0x3FBDAB:0xAC3428);
                    Rod(v+Y*.055f,v+Y*.085f,.017f,Brass);
                }
            }
        }

        void PirateHead(int id,int skin,int hair,int scarf,bool beard,bool mate)
        {
            const int black=0x241D2A, lip=0x823633;
            int shade=Tint(skin,.79f);
            Skin(V.Zero,skin,0,(1.513f,.055f,.059f,.068f),(1.56f,beard?.135f:.109f,.114f,.034f),
                (1.681f,.151f,.146f,.013f),(1.784f,.152f,.145f,.003f),(1.89f,.119f,.101f,.002f),
                (1.93f,0,0,0));
            Oval(P(0,1.73f,-.067f),.17f,.204f,.141f,hair);
            for(int i=-3;i<=3;i++)
            {
                V p=P(.048f*i,1.635f,-.157f+.009f*i*i);
                Oval(p,.06f,.198f+.037f*Cos(i*4),.077f,hair);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Oval(P(.148f*s,1.642f,.014f),.032f,.056f,.036f,shade);
                Hoop(P(.161f*s,1.574f,.04f),.032f,.006f,Gold);
                Oval(P(.145f*s,1.753f,.03f),.042f,.084f,.073f,hair);
                bool braid=!beard || s==1;
                if(braid)
                {
                    V last=P(.144f*s,1.732f,.002f);
                    for(int k=1;k<=8;k++)
                    {
                        V next=P((.151f+.029f*Sin(k*1.5f)) *s,1.75f-k*.054f,.036f+k*.013f);
                        Rod(last,next,.035f-k*.0016f,k==7?Brass:hair,7,.034f-k*.0016f);
                        last=next;
                    }
                }
                V eye=P(s*.062f,1.685f,.145f);
                Oval(eye,.038f,.018f,.012f,0xFFF1C9);
                Oval(eye+Z*.011f,.015f,.017f,.008f,black);
                Oval(eye+P(-.005f,.006f,.018f),.0045f,.0045f,.003f,Cloth,6);
                Beam(eye+P(-s*.034f,.025f,.014f),eye+P(.041f*s,.039f,-.012f),.016f,.019f,hair);
                Beam(eye+P(-s*.031f,.009f,.008f),eye+P(.037f*s,.02f,-.003f),.006f,.005f,black);
                if(s<0 && id%4==1)
                {
                    Oval(eye+Z*.02f,.053f,.04f,.021f,black);
                    Beam(P(-.143f,1.754f,.085f),eye+Z*.026f,.016f,.009f,black);
                    Beam(eye+Z*.026f,P(.132f,1.721f,.096f),.015f,.009f,black);
                }
            }
            Skin(V.Zero,skin,0,(1.62f,.027f,.018f,.164f),(1.635f,.035f,.035f,.171f),
                (1.672f,.018f,.021f,.159f),(1.715f,.012f,.011f,.147f));
            Beam(P(-.035f,1.59f,.151f),P(.04f,1.595f,.151f),.011f,.012f,lip);
            if(beard)
            {
                Skin(V.Zero,hair,0,(id%3==0?1.32f:1.431f,.039f,.05f,.164f),
                    (1.516f,.113f,.115f,.079f),(1.568f,.14f,.124f,.039f),(1.59f,.127f,.09f,.041f));
                for(int s=-1;s<=1;s+=2)
                {
                    Rod(P(s*.006f,1.613f,.171f),P(s*.102f,1.566f,.151f),.028f,hair,8,.015f);
                    Rod(P(s*.126f,1.665f,.074f),P(s*.092f,1.515f,.132f),.029f,hair,8,.046f);
                }
                if(id%3==0) Rod(P(0,1.376f,.145f),P(0,1.4f,.135f),.071f,Brass);
            }
            Skin(V.Zero,scarf,0,(1.75f,.174f,.169f,0),(1.79f,.184f,.182f,0),(1.85f,.164f,.16f,-.019f));
            if(id%4==1 || id%4==2)
            {
                int fabric=id%4==1 ? scarf : 0x157586;
                Skin(V.Zero,fabric,0,(1.789f,.187f,.189f,0),(1.862f,.18f,.178f,-.009f),
                    (1.92f,.113f,.141f,-.053f),(1.965f,.028f,.019f,-.12f));
                Oval(P(-.172f,1.797f,-.089f),.058f,.054f,.055f,scarf);
                Tri(P(-.196f,1.83f,-.098f),P(-.297f,1.58f,-.177f),P(-.147f,1.775f,-.137f),scarf);
                Tri(P(-.156f,1.847f,-.095f),P(-.36f,1.706f,-.163f),P(-.201f,1.761f,-.118f),scarf);
                if(id%4==2) Skin(V.Zero,fabric,0,(1.747f,.2f,.199f,0),(1.82f,.203f,.195f,0));
                return;
            }
            // Cocked felt hat. Curl the brim upward on three sides and bind it in gold.
            int felt=id%4==3 ? 0x70412B : 0x2C263C;
            Skin(V.Zero,felt,0,(1.8f,.20f,.20f,0),(1.96f,.172f,.168f,0),(1.987f,.144f,.144f,0),(1.991f,0,0,0));
            V Brim(int i,float t)
            {
                float a=Tau*i/42;
                float fold=id%4==3 ? .11f+.19f*Sin(a) : .5f-.5f*Cos(3*a);
                float radius=.163f+t*((id%4==3?.19f:.22f)-.143f*fold);
                return P(Sin(a)*radius,1.823f+t*(.019f+fold*.159f)-.1f*Sin(a)*radius,Cos(a)*radius);
            }
            for(int i=0;i<42;i++)
            {
                Quad(Brim(i,0),Brim(i+1,0),Brim(i+1,1),Brim(i,1),felt);
                Rod(Brim(i,1),Brim(i+1,1),.012f,mate ? Gold : Brass,6);
                Rod(Brim(i,.9f),Brim(i+1,.9f),.004f,Gold,5);
            }
            if (id%4==3)
            {
                Skin(V.Zero,scarf,0,(1.831f,.204f,.204f,0),(1.891f,.194f,.194f,0));
                Oval(P(-.121f,1.876f,.158f),.038f,.038f,.026f,Gold);
                return;
            }
            Oval(P(-.21f,1.923f,.187f),.052f,.049f,.026f,Brass);
            Oval(P(-.21f,1.926f,.21f),.026f,.027f,.013f,scarf);
            V Spine(float t) => P(-.202f-.268f*t,1.925f+.177f*Sin(2.24f*t),.163f-.14f*t);
            for(int i=0;i<15;i++)
            {
                float t=i/15f;
                V a=Spine(t),b=Spine(t+.0667f);
                Rod(a,b,.005f,Gold,5);
                float w=.065f*Sin(t*Tau*.5f);
                V dir=V.Normalize(b-a),normal=P(dir.Y,-dir.X,0);
                for(int s=-1;s<=1;s+=2)
                {
                    V off=w*(dir*.78f+s*normal);
                    Quad(a,b,b+off*.94f,a+off,s==1?0xFF6040:0xB92627);
                }
            }
        }
    }
}
