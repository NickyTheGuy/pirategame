using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The carving uses the same packed vertices as the baked hull. Build it
    // with the near index span, never a GameObject or a draw per spindle.
    internal sealed partial class DeckCarving
    {
        internal struct Vertex
        {
            public Vector3 p;
            public Color32 colour;
            public uint uv;
        }

        internal readonly List<Vertex> vertices=new();
        internal readonly List<int> indices=new();
        readonly float rise;
        readonly int tier;
        readonly char fleet;
        readonly Color32 paint,trim;
        static readonly Color32 Oak=new(143,77,40,0), Honey=new(190,120,60,0),
            Walnut=new(92,45,30,0), Pitch=new(46,29,25,0), Gold=new(241,177,70,0),
            Brass=new(192,122,52,0), Iron=new(57,59,63,0), Bone=new(231,205,156,0);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;

        internal DeckCarving(DeckJoinery plan,float rise)
        {
            this.rise=rise;
            tier=plan.Tier;
            fleet=plan.Fleet;
            paint=fleet switch {
                'B'=>new(34,67,95,0), 'S'=>new(153,47,29,0),
                _=>tier switch { 6=>new(97,45,32,0), 7=>new(31,63,68,0),
                    8=>new(41,79,68,0), _=>new(104,28,40,0) }
            };
            trim=tier>=8 ? Gold : tier>=6 ? Brass : Honey;
            if(plan.Room!=null) GreatCabin(plan.Room);
            foreach(var edge in plan.Edges) Rim(edge);
            foreach(var bent in plan.Frames) Support(bent);
        }

        // The untextured layer carries a material hint in UV.x (binary16).
        // Identify the axis from the actual stock, even for a horizontal board.
        uint Surface(Color32 c,Vector3 stock)
        {
            if(c.Equals(Glass) || c.Equals(SkyGlass)) return 0x4400;
            if(!c.Equals(Oak) && !c.Equals(Honey) && !c.Equals(Walnut) && !c.Equals(Pitch) &&
                !c.Equals(paint) && !c.Equals(Mahogany)) return 0;
            float x=Mathf.Abs(stock.x),y=Mathf.Abs(stock.y),z=Mathf.Abs(stock.z);
            return x>=y && x>=z ? 0x3c00u : y>=z ? 0x4000u : 0x4200u;
        }
        void Point(Vector3 p,Color32 c,uint uv=0)=>vertices.Add(new Vertex { p=p+rise*Y, colour=c, uv=uv });
        void Tri(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        void Cap(int offset,int sides)
        {
            for(int j=1;j<sides-1;j++) Tri(offset,offset+j,offset+j+1);
        }

        // All fleet materials are two-sided. The shader derives a face normal
        // from the surface, so mouldings keep crisp lands and catch the sun.
        void Strip(int first,int sides)
        {
            for(int j=0;j<sides;j++)
            {
                int a=first+j,b=first+(j+1)%sides;
                Tri(a,b,b+sides);
                Tri(b+sides,a+sides,a);
            }
        }

        void Beam(Vector3 a,Vector3 b,float width,float depth,Color32 c,float bevel=.012f,Vector3 stock=default)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.99f ? Z : Y).normalized;
            var v=Vector3.Cross(u,axis);
            var w=width*.5f*u;
            var h=depth*.5f*v;
            float r=Mathf.Min(bevel,Mathf.Min(width,depth)*.4f);
            uint uv=Surface(c,stock==default ? axis : stock);
            void Section(Vector3 p)
            {
                if(r==0)
                {
                    Point(p-w-h,c,uv); Point(p+w-h,c,uv); Point(p+w+h,c,uv); Point(p-w+h,c,uv);
                    return;
                }
                var du=r*u;
                var dv=r*v;
                Point(p-w-h+du,c,uv); Point(p+w-h-du,c,uv);
                Point(p+w-h+dv,c,uv); Point(p+w+h-dv,c,uv);
                Point(p+w+h-du,c,uv); Point(p-w+h+du,c,uv);
                Point(p-w+h-dv,c,uv); Point(p-w-h+dv,c,uv);
            }
            int start=vertices.Count,n=r>0 ? 8 : 4;
            Section(a); Section(b);
            Cap(start,n); Cap(start+n,n); Strip(start,n);
        }

        void Box(Vector3 p,float x,float y,float z,Color32 c,float bevel=0) =>
            Beam(p-Z*(z*.5f),p+Z*(z*.5f),x,y,c,bevel,new Vector3(x,y,z));

        void Round(Vector3 a,Vector3 b,float r,float s,Color32 c,int n=10)
        {
            int start=vertices.Count;
            uint uv=Surface(c,b-a);
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.99f ? Z : Y).normalized;
            var v=Vector3.Cross(u,axis);
            for(int i=0;i<n;i++)
            {
                float t=i*(2*Mathf.PI/n);
                Point(a+(u*Mathf.Cos(t)+v*Mathf.Sin(t))*r,c,uv);
            }
            for(int i=0;i<n;i++) Point(b+(vertices[start+i].p-rise*Y-a)*(s/r),c,uv);
            Cap(start,n); Cap(start+n,n); Strip(start,n);
        }

        // One continuous turned piece. Shoulder, neck and bead share rings,
        // so the profile stays closed at grazing angles and in the shadow pass.
        static readonly Vector2[] Stanchion={
            new(0,1),new(.06f,1),new(.1f,.77f),new(.16f,.73f),new(.19f,.94f),
            new(.23f,.94f),new(.27f,.72f),new(.62f,.89f),new(.79f,.86f),
            new(.84f,.74f),new(.88f,.99f),new(.93f,1),new(1,.87f)
        };
        static readonly Vector2[] Spindle={
            new(0,1),new(.09f,1),new(.13f,.64f),new(.20f,.61f),new(.29f,.96f),
            new(.38f,1),new(.55f,.72f),new(.76f,.47f),new(.82f,.48f),
            new(.86f,.81f),new(.90f,.84f),new(.94f,.65f),new(1,.8f)
        };
        void Turn(Vector3 basePoint,float height,float radius,Color32 c,Vector2[] profile,int sides=10)
        {
            int first=vertices.Count;
            uint uv=Surface(c,Y);
            foreach(var v in profile)
            {
                int row=vertices.Count;
                float r=radius*v.y;
                for(int j=0;j<sides;j++)
                {
                    float a=(j+.5f)*2*Mathf.PI/sides;
                    Point(basePoint+new Vector3(r*Mathf.Cos(a),height*v.x,r*Mathf.Sin(a)),c,uv);
                }
                if(row>first) Strip(row-sides,sides);
            }
            Cap(first,sides);
            Cap(vertices.Count-sides,sides);
        }

        // The two straight lands bear against the post and beam. The
        // concave throat has a bevel on both cheeks, cut along the grain.
        void Knee(Vector3 corner,Vector3 along,float reach,float drop,float width)
        {
            if(reach<.118f) return;
            var across=Vector3.Cross(Y,along);
            float h=width*.5f, r=Mathf.Min(.014f,h*.22f);
            int first=vertices.Count;
            uint uv=Surface(Oak,along);
            for(int i=0;i<=10;i++)
            {
                float t=i*.1f;
                var top=corner+along*(reach*t*t);
                var p=top-Y*(.042f+drop*(1-t)*(1-t));
                int row=vertices.Count;
                Point(top-h*across,Walnut,uv); Point(top+h*across,Walnut,uv);
                Point(p+h*across+r*Y,Oak,uv); Point(p+(h-r)*across,Honey,uv);
                Point(p-(h-r)*across,Honey,uv); Point(p-h*across+r*Y,Oak,uv);
                if(i>0) Strip(row-6,6);
            }
            Cap(first,6);
            Cap(vertices.Count-6,6);
            for(int j=-1;j<=1;j+=2)
            {
                var face=across*j;
                var pin=corner+face*(h-.002f)+along*(reach*.091f)-Y*(.044f+drop*.179f);
                Round(pin,pin+.015f*face,.026f,.019f,tier>=8 ? Brass : Iron,8);
            }
        }

        void Support(DeckJoinery.Frame f)
        {
            bool pirate=fleet=='P';
            float width=f.Width(tier),r=width*.5f;
            var centre=new Vector3(0,f.floor,f.z);
            var under=centre+Y*(f.height-f.Soffit(pirate));
            var deck=centre+Y*(f.height-(pirate ? .136f : .145f));
            var mid=(under+deck)*.5f;
            float depth=deck.y-under.y;
            for(int side=-1;side<=1;side+=2)
            {
                var dir=X*side;
                var foot=centre+dir*f.x;
                var top=under+dir*f.x;
                if(f.hatch)
                {
                    // Short ledge on the solid side of the hatch coaming.
                    var at=mid+dir*f.x;
                    Beam(at-.44f*Z,at+.44f*Z,.174f,depth,Walnut);
                }
                else
                {
                    // Existing naval beams have a full depth seat. The pirate
                    // hull uses narrower riders, with a moulding along the foot.
                    if(!f.rider || pirate)
                    {
                        var start=mid+dir*f.mast;
                        var end=mid+dir*f.beam;
                        if(f.rider)
                        {
                            Beam(start+Y*(depth*.5f-.011f),end+Y*(depth*.5f-.011f),.128f,.022f,Oak,.004f);
                            Beam(start-Y*(depth*.5f-.014f),end-Y*(depth*.5f-.014f),.139f,.028f,Oak,.005f);
                        }
                        else Beam(start,end,.189f,depth,Walnut,.016f);
                        if(f.mast>0)
                        {
                            var partner=mid+dir*f.mast;
                            Beam(partner-.54f*Z,partner+.54f*Z,.118f,depth-.004f,Oak);
                        }
                    }
                    // A wide seat at the top of the pillar transfers the load.
                    var cheek=top-Y*.048f;
                    Beam(cheek-dir*.242f,cheek+dir*.242f,.238f,.096f,Walnut,.016f);
                    Knee(top+dir*r,dir,Mathf.Min(.798f,f.beam-f.x-r),.481f,.167f);
                    Knee(top-dir*r,-dir,Mathf.Min(.711f,f.x-r-f.mast-.029f),.437f,.167f);
                }
                float seat=f.hatch ? 0 : .096f;
                var heel=foot+Y*(f.hatch ? .173f : .247f);
                var head=top-Y*(seat+(f.hatch ? .144f : .254f));
                // Dark end grain and iron hoops, seated on a bevelled shoe.
                float d=width+(f.hatch ? .044f : .059f);
                Beam(foot,foot+.051f*Y,d+.028f,d+.028f,Pitch,.017f);
                Beam(foot+.051f*Y,heel,d,d,Walnut,.02f);
                Beam(head,top-Y*seat,d,d,Walnut,.019f);
                foreach(var joint in new[]{heel,head})
                {
                    Beam(joint-.027f*Y,joint+.027f*Y,d+.016f,d+.016f,Iron,.021f);
                    if(tier>=6) Beam(joint-.009f*Y,joint+.009f*Y,d+.022f,d+.022f,trim,.018f);
                }
                if(tier>=6 && !f.hatch)
                    Turn(heel+.026f*Y,head.y-heel.y-.052f,r*1.112f,Oak,Stanchion,14);
                else Beam(heel+.026f*Y,head-.026f*Y,width,width,Oak,.036f);
                if(f.hatch) continue;
                for(int j=-1;j<=1;j+=2)
                {
                    var pin=head+Z*(j*d*.49f)+Y*.132f;
                    Round(pin,pin+Z*j*.024f,.032f,.023f,Brass,10);
                }
            }
        }

        void Rim(DeckJoinery.Edge e)
        {
            var outward=Z*e.sign;
            var lip=new Vector3(0,e.y,e.z);
            var centre=lip-outward*(e.step ? .115f : DeckJoinery.Edge.Setback);
            void Apron(float start,float end)
            {
                float run=end-start;
                if(run<.08f) return;
                var face=lip+X*start+outward*.027f-Y*.116f;
                var far=face+X*run;
                // The moulded breastwork bears on the ends of the deck
                // planks. Rabbet the top flush and keep the stair throat clear.
                Beam(face,far,.064f,.22f,Walnut,.009f);
                Beam(face+.043f*outward,far+.043f*outward,.033f,.141f,paint,.005f);
                foreach(int k in new[]{-1,1})
                {
                    var offset=Y*(.084f*k)+.039f*outward;
                    Beam(face+offset,far+offset,.061f,.029f,trim,.008f);
                }
                int count=e.Panels(tier,run);
                float bay=run/count;
                for(int i=0;i<count;i++)
                {
                    var p=face+X*(bay*(i+.5f))+.059f*outward;
                    Round(p,p+outward*.016f,.032f,.026f,trim,8);
                    if(tier<7) continue;
                    // A repeating leaf frieze set between the two fine beads.
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var dir=sign*X;
                        var endPoint=p+dir*(bay*.382f);
                        Round(p+.046f*dir,endPoint,.021f,.002f,trim,6);
                        for(int j=0;j<3;j++)
                        {
                            var shoot=p+dir*(bay*(.061f+j*.077f));
                            Round(shoot,shoot+dir*.082f+Y*(j==1 ? -.043f : .043f),.016f,.003f,Honey,6);
                        }
                    }
                }
            }
            // Keep the facing independent of the rail returns. The aft mast
            // and the command rigging pass through separate breaks in the lip.
            Apron(-e.apron,e.stair-e.half);
            float inner=e.stair+e.half;
            if(e.centreGap>0)
            {
                Apron(inner,-.29f);
                Apron(.29f,.78f);
                inner=.89f;
            }
            else if(tier==5 && fleet=='P')
            {
                Apron(inner,-.09f);
                inner=.09f;
            }
            Apron(inner,e.apron);
            if(e.naval) return;

            void Run(float start,float end)
            {
                float run=end-start;
                if(run<.08f) return;
                var a=centre+X*start;
                var b=centre+X*end;
                if(e.step)
                {
                    // The original post and handrail are intact. Put a knee
                    // beneath the short platform, at the existing square foot.
                    var dir=start<0 ? X : -X;
                    var post=start<0 ? a : b;
                    Knee(post+dir*.073f-Y*.136f,dir,.41f,e.y-.211f,.136f);
                    return;
                }

                int count=e.Panels(tier,run);
                float bay=run/count;
                // Continuous cap over the tenons. The lower rail and its
                // shorter mouldings terminate at each newel's shoulders.
                var extend=X*.071f;
                Beam(a-extend+.866f*Y,b+extend+.866f*Y,.159f,.083f,Honey,.023f);
                Beam(a-extend+.805f*Y,b+extend+.805f*Y,.124f,.04f,Walnut,.008f);
                int rods=e.Spindles(tier,bay);
                for(int i=0;i<=count;i++)
                {
                    var p=a+X*(bay*i);
                    Beam(p,p+Y*.129f,.166f,.166f,paint,.018f);
                    Beam(p+.129f*Y,p+.785f*Y,.131f,.131f,Walnut,.016f);
                    Beam(p+.728f*Y,p+.786f*Y,.155f,.155f,paint,.013f);
                    Beam(p+.715f*Y,p+.73f*Y,.158f,.158f,trim,.006f);
                    var bolt=p+.356f*Y+outward*.065f;
                    Round(bolt,bolt+.017f*outward,.025f,.017f,Brass,8);
                    if(i==count) continue;
                    var low=p+Y*(e.sill+.051f);
                    Beam(low+.065f*X,low+(bay-.065f)*X,.114f,.103f,paint,.014f);
                    Beam(low+Y*.065f+.065f*X,low+Y*.065f+(bay-.065f)*X,.124f,.029f,trim,.007f);
                    for(int j=1;j<=rods;j++)
                    {
                        var spindle=p+X*(bay*j/(rods+1));
                        if(tier<6)
                            Beam(spindle+(e.sill+.13f)*Y,spindle+.786f*Y,.068f,.068f,Oak,.013f);
                        else
                            Turn(spindle+(e.sill+.13f)*Y,.656f-e.sill,tier<8 ? .049f : .057f,
                                tier>=8 ? Honey : Oak,Spindle,10);
                    }
                }
            }
            e.Runs(Run);
        }
    }
}
