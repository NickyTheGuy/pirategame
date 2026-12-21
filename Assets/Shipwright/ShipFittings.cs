using System;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    public sealed partial class ShipModel
    {
        void Rig()
        {
            var top=P(.15f,9.38f,0);
            Rod(P(.15f,0,0),top,.24f,Oak,12,.13f);
            for(int i=0;i<9;i++)
            {
                var c=P(.15f,.32f+i,0);
                Rod(c,c+Y*.095f,.27f-.012f*i,i%2==0 ? Brass : Dark);
            }
            Rod(P(6.84f,.64f,0),P(10.35f,2.07f,0),.19f,Oak,10,.09f);
            Rope(P(8.26f,-.66f,0),P(10.34f,2.01f,0),.04f);
            Rope(top-Y*.52f,P(10.34f,2.07f,0),.042f);
            Rope(top-Y*.55f,P(-7.3f,1.85f,0),.031f);
            Rod(top-Y*1.38f,top-Y*1.19f,.51f,Dark,12,.83f);
            Rod(top-Y*1.19f,top-Y*.9f,.83f,Hull,12);
            Rod(top-Y*.9f,top-Y*.82f,.86f,Brass,12);
            Rod(top-Y*.05f,top+.2f*Y,.14f,Gold,8,.035f);
            for(int i=0;i<12;i++)
            {
                V Flag(float t) => top+P(-2.86f*t,.16f*Sin(6*t),.28f*Sin(8*t));
                float u=i/12f,v=(i+1)/12f;
                float Width(float t) => .94f-.6f*t;
                Quad(Flag(u),Flag(v),Flag(v)-Y*Width(v),Flag(u)-Y*Width(u),i==2 ? Gold : Red);
            }
            foreach(int s in new[]{-1,1})
            {
                var a=Rim(-1.2f,.83f,s); var b=Rim(1.12f,.83f,s);
                var h=top-Y*1.15f+Z*(s*.34f);
                Rope(a,h,.042f); Rope(b,h,.042f);
                for(int i=0;i<12;i++)
                {
                    float f=.02f+i*.069f;
                    Rope(V.Lerp(a,h,f),V.Lerp(b,h,f),.026f);
                }
            }
            Rod(P(.15f,2.54f,0),P(-6.12f,3.33f,0),.115f,Oak,9,.078f);
            Rod(P(.15f,7.57f,0),P(-4.74f,8.2f,0),.1f,Oak,9,.075f);
            Rope(top-Y*.57f,P(-4.69f,8.2f,0),.035f);
            Rope(P(-6.04f,3.32f,0),P(-6.66f,1.45f,0));
            for(int slot=0;slot<2;slot++)
            {
                var part=fitted[slot];
                if (part==Part.Empty) continue;
                bool storm=part==Part.Storm;
                int fabric=storm ? 0x369EAA : part==Part.Racing ? 0xE34E37 : Cloth;
                int trim=part==Part.Merchant ? 0xB63829 : Gold;
                V ClothPoint(float u,float v)
                {
                    float billow=Sin(u*3.14159f)*Sin(v*3.14159f);
                    if(slot==0)
                    {
                        float width=(storm ? .73f : 1)*(5.64f-1.2f*v);
                        return P(-.14f-u*width,2.72f+v*(storm ? 3.45f : 4.68f)+u*.61f+.26f*Sin(u*3.14159f),
                            .18f+billow*1.19f);
                    }
                    return P(.54f+u*(storm ? 6.4f : 8.53f)*(1-.91f*v)+.63f*v,
                        2.22f+(storm ? 3.82f : 5.48f)*v+.19f*Sin(u*3.14159f),.07f+.94f*billow);
                }
                for(int i=0;i<18;i++)
                for(int j=0;j<16;j++)
                {
                    float u=i/18f,v=j/16f,du=1f/18,dv=1f/16;
                    int color=j==1 || (i==16 && slot==0) ? trim : Tint(fabric,i%4<2 ? 1 : .94f);
                    if (slot==0 && Math.Abs(i-8.5f)*.85f+Math.Abs(j-8f)<3.6f)
                        color = Math.Abs(i-8.5f)+Math.Abs(j-8f)<1.8f ? Brass : Hull;
                    var a=ClothPoint(u,v);var b=ClothPoint(u+du,v);
                    var d=ClothPoint(u,v+dv);var e=ClothPoint(u+du,v+dv);
                    if(slot==0) Quad(b,a,d,e,color); else Quad(a,b,e,d,color);
                    if(i%4==0) Rope(a,d,.013f);
                    if(j==0 || j==15) Beam(j==0?a:d,j==0?b:e,.034f,.034f,Oak);
                }
                Rope(ClothPoint(1,0),slot==0 ? P(-6,3.32f,0) : P(10.3f,2.07f,0));
                Rope(ClothPoint(0,1),top-Y*1.2f);
                if (storm && slot==0) Rope(ClothPoint(1,1),P(-4.67f,8.17f,0));
            }
        }

        void Guns(int slot,float x)
        {
            Part p=fitted[slot];
            foreach(int sign in new[]{-1,1})
            {
                V outwards=Z*sign;
                var foot=P(x,.15f,sign*2.26f);
                // Each real mounting pad remains on deck when its cannon is removed.
                Box(foot,1.28f,.09f,1.58f,Dark);
                foreach(int side in new[]{-1,1})
                    Box(foot+X*(side*.59f)+Y*.066f,.07f,.06f,1.58f,selection==slot ? Gold : Brass);
                if(p==Part.Empty) continue;
                float radius=p==Part.Heavy ? .38f : p==Part.Long ? .26f : .19f;
                float reach=p==Part.Long ? 2.44f : p==Part.Heavy ? 1.55f : 1.83f;
                if(p==Part.Light)
                {
                    Rod(foot,foot+Y*.98f,.15f,Oak);
                    Rod(foot,foot+Y*.18f,.37f,Brass);
                }
                else
                {
                    Box(foot+Y*.38f,.87f,.28f,1.48f,0xB44829);
                    foreach(int s in new[]{-1,1})
                    {
                        Box(foot+Y*.69f+X*(s*.39f),.14f,.6f,1.26f,Oak);
                        foreach(int z in new[]{-1,1})
                        {
                            var wheel=foot+P(.44f*s,.31f,.48f*z);
                            Rod(wheel,wheel+X*(s*.17f),.255f,Dark,10);
                            Rod(wheel+X*(s*.16f),wheel+X*(s*.2f),.1f,Brass);
                        }
                    }
                }
                var origin=foot+Y*1.04f-outwards*.69f;
                V axis=outwards+Y*.07f;
                V At(float t) => origin+axis*t;
                Rod(origin,At(reach+.74f),radius*1.23f,p==Part.Long ? 0xAD7036 : Iron,14,radius);
                foreach(float t in new[]{0,.26f,reach*.67f,reach+.62f})
                    Rod(At(t),At(t+.1f),radius*(t<.5f ? 1.31f : 1.14f),Brass,14);
                Rod(At(reach+.74f),At(reach+.76f),radius*.77f,0x0C1019,14);
                Rod(origin-axis*.14f,origin,radius*.52f,Brass);
            }
        }

        void Barrel(V p,float r,float h,int color)
        {
            V At(float t) => p+Y*h*t;
            Rod(p,At(.5f),r*.87f,color,10,r);
            Rod(At(.5f),At(1),r,color,10,r*.87f);
            foreach(float t in new[]{.08f,.43f,.83f})
                Rod(At(t),At(t+.085f),r*(t==.43f ? 1.03f : .97f),Tar,10);
            Rod(At(.998f),At(1.02f),r*.78f,Pine,10);
        }

        void Crate(V p,float w)
        {
            Box(p+Y*w*.5f,w,w,w,Oak);
            foreach(int side in new[]{-1,1})
            {
                Box(p+P(0,w*.5f,w*side*.43f),w*1.04f,w*1.03f,w*.11f,Pine);
                Box(p+P(w*side*.43f,w*.5f,0),w*.11f,w*1.04f,w,Pine);
                Beam(p+P(-.4f,1.03f,.4f*side)*w,p+P(.4f,1.03f,-.4f*side)*w,.09f,.06f,Gold);
                Beam(p+P(-.4f,.1f,.51f*side)*w,p+P(.4f,.9f,.51f*side)*w,.1f,.06f,LightWood);
            }
        }
        const int LightWood=0xE4A360;

        void Cabins()
        {
            for(int i=0;i<40;i++)
            {
                float x=-7.4f+i*.4f;
                Box(P(x,-1.96f,0),.388f,.18f,Breadth(x)*1.78f,Tint(Pine,.8f-.055f*(i%3)));
            }
            foreach(int sign in new[]{-1,1})
            {
                V Edge(float x,float y) => P(x,y,sign*Breadth(x)*.89f);
                for(int i=0;i<20;i++)
                {
                    float x=Section(i);
                    Beam(Edge(x,-1.82f),Edge(x+.8f,-1.82f),.15f,.57f,Hull);
                    Beam(Edge(x,-1.53f),Edge(x+.8f,-1.53f),.21f,.072f,Brass);
                }
                foreach(float x in new[]{-6.52f,-2.18f,2.18f,6.52f})
                {
                    V post=Edge(x,-1.79f);
                    Box(post+Y*.56f,.16f,1.43f,.16f,Dark);
                    Rod(post+Y*1.23f,post+Y*1.52f,.145f,Lamp);
                    Rod(post+Y*1.52f,post+Y*1.62f,.21f,Brass,6,.085f);
                    Beam(post,P(x,-1.79f,0),.15f,.52f,Rail);
                    Beam(post+Y*.27f,P(x,-1.52f,0),.17f,.065f,Brass);
                }
            }
            for(int i=4;i<=6;i++)
            {
                float x=Inspection.Bay(i);
                V p=P(x,-1.86f,0);
                int rim=selection==i ? Gold : fitted[i]==Part.Empty ? 0x98C5BB : 0x58D9B7;
                Box(p,3.83f,.042f,3.38f,selection==i ? 0x266E72 : 0x264254);
                foreach(int s in new[]{-1,1})
                {
                    Box(p+P(0,.034f,s*1.65f),3.84f,.045f,.06f,rim);
                    Box(p+P(s*1.88f,.034f,0),.06f,.045f,3.34f,rim);
                }
                Furnish(p+Y*.05f,fitted[i]);
            }
        }

        void Furnish(V p,Part part)
        {
            V At(float x,float y,float z) => p+P(x,y,z);
            void Table(float x,float z,int top)
            {
                foreach(float i in new[]{-.91f,.91f})
                foreach(float j in new[]{-.4f,.4f}) Box(At(x+i,.42f,z+j),.14f,.83f,.14f,Dark);
                Box(At(x,.86f,z),2.2f,.16f,1.1f,top);
            }
            switch(part)
            {
                case Part.Empty:
                    Box(At(0,.025f,0),.18f,.06f,1,Gold);
                    Box(At(0,.025f,0),1,.06f,.18f,Gold);
                    break;
                case Part.Workshop:
                    Table(-.32f,-.69f,Pine);
                    Box(At(-.32f,1.35f,-1.23f),2.25f,1.1f,.1f,Dark);
                    for(int j=0;j<3;j++)
                    {
                        float x=-1.08f+j*.61f;
                        Box(At(x,1.4f,-1.12f),.08f,.72f,.08f,Gold);
                        Box(At(x,1.66f,-1.12f),.41f,.21f,.15f,Iron);
                        Box(At(-.58f,.12f+j*.18f,.78f),1.92f,.16f,.53f,Pine);
                    }
                    Crate(At(1.06f,0,-.56f),.74f);
                    Box(At(1,.32f,.72f),.76f,.64f,.66f,Oak);
                    Box(At(1,.82f,.72f),.45f,.4f,.44f,Iron);
                    Box(At(1,1.05f,.72f),1.12f,.18f,.52f,Iron);
                    break;
                case Part.Pumps:
                    foreach(float s in new[]{-1f,1f})
                    {
                        var pump=At(.93f*s,0,-.34f);
                        Rod(pump,pump+Y*1.23f,.39f,Hull,12);
                        for(int i=0;i<3;i++) Rod(pump+Y*(.54f*i),pump+Y*(.54f*i+.13f),.44f,Brass,12);
                        Rod(pump+Y*1.2f,pump+Y*1.76f,.115f,Iron);
                        Rod(pump+Y*.86f,pump+Y*.86f+Z,.135f,Brass);
                        Rod(pump+Y*.86f+Z,pump+Y*.58f+Z,.14f,Brass);
                        Rod(pump+Z, pump+Z+Y*.22f,.46f,Iron,12);
                        Rod(pump+Z+Y*.22f,pump+Z+Y*.24f,.39f,0x52D6DE,12);
                    }
                    Beam(At(-1.66f,1.75f,-.34f),At(1.66f,1.75f,-.34f),.17f,.17f,Pine);
                    break;
                case Part.Infirmary:
                    foreach(float z in new[]{-.79f,.79f})
                    {
                        Box(At(-.31f,.27f,z),2.39f,.54f,1.09f,Oak);
                        Box(At(-.31f,.59f,z),2.37f,.19f,1.05f,Cloth);
                        Box(At(-1.13f,.75f,z),.51f,.21f,.89f,0xFFFFEE);
                        Box(At(.19f,.69f,z),1.4f,.09f,1.08f,0x5DAFAA);
                        Box(At(.19f,.76f,z),.68f,.06f,.68f,Cloth);
                        Box(At(.19f,.8f,z),.54f,.04f,.16f,Red);
                        Box(At(.19f,.8f,z),.16f,.04f,.54f,Red);
                    }
                    Box(At(1.33f,.72f,0),.6f,1.44f,1.61f,Cloth);
                    Box(At(1.33f,.94f,.82f),.39f,.13f,.05f,Red);
                    Box(At(1.33f,.94f,.82f),.13f,.39f,.05f,Red);
                    break;
                case Part.Galley:
                    Box(At(-.99f,.46f,-.55f),1.34f,.92f,1.47f,Iron);
                    Box(At(-.99f,.47f,.2f),.91f,.45f,.08f,Red);
                    Box(At(-.99f,.47f,.26f),.68f,.25f,.05f,Lamp);
                    Rod(At(-1.38f,.89f,-1),At(-1.38f,2,-1),.19f,Tar);
                    Rod(At(-.92f,.9f,-.29f),At(-.92f,1.33f,-.29f),.32f,Dark,12,.48f);
                    Rod(At(-.92f,1.33f,-.29f),At(-.92f,1.37f,-.29f),.41f,0xF78B33,12);
                    Table(.49f,.97f,Pine);
                    for(int j=0;j<3;j++) Rod(At(j*.55f,1,1),At(j*.55f,1.12f,1),.22f,Cloth);
                    Barrel(At(.94f,0,-.55f),.53f,1,Oak);
                    break;
                case Part.Magazine:
                    for(int i=0;i<3;i++)
                    for(int j=0;j<2;j++) Barrel(At(i*1.12f-1.12f,0,j*1.1f-1),.51f,1.14f,Red);
                    Box(At(0,.12f,1.12f),3.12f,.22f,.72f,Oak);
                    for(int j=0;j<6;j++) Rod(At(-1.25f+j*.5f,.23f,1.12f),At(-1.25f+j*.5f,.57f,1.12f),.22f,Iron,10,.14f);
                    break;
                case Part.Hold:
                    for(int j=0;j<3;j++) Crate(At(-1.13f+j*1.1f,0,-.88f),1.04f);
                    Crate(At(-1.13f,1.09f,-.88f),.88f);
                    Crate(At(-.1f,0,.59f),1.16f);
                    Barrel(At(1.17f,0,.72f),.48f,1.08f,Oak);
                    break;
            }
        }
    }
}
