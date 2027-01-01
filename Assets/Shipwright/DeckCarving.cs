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
        internal readonly List<Color32> normals=new();
        readonly float rise;
        readonly int tier;
        readonly char fleet;
        readonly Color32 paint,trim;
        static readonly Color32 Oak=new(143,77,40,0), Honey=new(190,120,60,0),
            Walnut=new(92,45,30,0), Pitch=new(46,29,25,0), Gold=new(241,177,70,0),
            Brass=new(192,122,52,0), Iron=new(57,59,63,0), Bone=new(231,205,156,0);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;

        DeckCarving(char fleet,int tier,float rise)
        {
            this.rise=rise;
            this.tier=tier;
            this.fleet=fleet;
            paint=fleet switch {
                'B'=>new(34,67,95,0), 'S'=>new(153,47,29,0),
                _=>tier switch { 6=>new(97,45,32,0), 7=>new(31,63,68,0),
                    8=>new(41,79,68,0), _=>new(104,28,40,0) }
            };
            trim=tier>=8 ? Gold : tier>=6 ? Brass : Honey;
        }

        internal DeckCarving(DeckJoinery plan,float rise) : this(plan.Fleet,plan.Tier,rise)
        {
            LowerWorks(plan);
            if(plan.Room!=null) GreatCabin(plan.Room);
            foreach(var edge in plan.Edges) Rim(edge);
            foreach(var bent in plan.Frames) Support(bent);
            FinishStairs(plan);
            PortSurrounds(plan);
            TopCleats();
            QuarterPillars();
            SparJaws();
            CarveEnds();
        }

        internal DeckCarving(string classic,bool exhibit=false) : this(classic[0],classic[1]-'0',0)
        {
            exhibitBow=exhibit;
            CarveEnds();
        }

        int headStart;
        internal int headTriangles, sternTriangles;
        void CarveEnds()
        {
            int start=headStart=indices.Count;
            Figurehead();
            headTriangles=(indices.Count-start)/3;
            start=indices.Count;
            SternCarving();
            sternTriangles=(indices.Count-start)/3;
        }

        // The untextured layer carries a material hint in UV.x (binary16).
        // Identify the axis from the actual stock, even for a horizontal board.
        uint Surface(Color32 c,Vector3 stock)
        {
            if(c.Equals(Wick)) return 0x4680;
            if(c.Equals(Glass) || c.Equals(SkyGlass)) return 0x4400;
            if(c.Equals(Gold) || c.Equals(Brass)) return 0x4500;
            if(c.Equals(Bone) || c.Equals(Amber) || c.Equals(Linen) || c.Equals(Paper)) return 0x4600;
            if(!c.Equals(Oak) && !c.Equals(Honey) && !c.Equals(Walnut) && !c.Equals(Pitch) &&
                !c.Equals(paint) && !c.Equals(Mahogany)) return 0;
            float x=Mathf.Abs(stock.x),y=Mathf.Abs(stock.y),z=Mathf.Abs(stock.z);
            return x>=y && x>=z ? 0x3c00u : y>=z ? 0x4000u : 0x4200u;
        }
        // Pack directions in the existing static binding, keeping both
        // the vertex stride and the number of draws unchanged.
        static byte Encode(float x)=>(byte)(128+Mathf.RoundToInt(x*126));
        void Point(Vector3 p,Color32 c,uint uv=0,Vector3 normal=default)
        {
            vertices.Add(new Vertex { p=p+rise*Y, colour=c, uv=uv });
            normals.Add(normal==default ? default : new Color32(0,Encode(normal.x),Encode(normal.y),Encode(normal.z)));
        }
        void Tri(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        void Cap(int offset,int sides)
        {
            for(int j=1;j<sides-1;j++) Tri(offset,offset+j,offset+j+1);
        }

        // The hull uses a two-sided material. Join adjacent section rings.
        void Strip(int first,int sides)
        {
            for(int j=0;j<sides;j++)
            {
                int a=first+j,b=first+(j+1)%sides;
                Tri(a,b,b+sides);
                Tri(b+sides,a+sides,a);
            }
        }

        // The faces of a spar remain planar. Only the quarter rounds
        // change tangent, so the arris still reads clearly down its length.
        void Beam(Vector3 a,Vector3 b,float width,float depth,Color32 c,float bevel=.012f,Vector3 stock=default)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.99f ? Z : Y).normalized;
            var v=Vector3.Cross(u,axis);
            float r=Mathf.Min(bevel,Mathf.Min(width,depth)*.435f);
            int cuts=r>=.018f ? 4 : r>=.008f ? 3 : r>0 ? 1 : 0;
            uint uv=Surface(c,stock==default ? axis : stock);
            int first=vertices.Count;
            void Section(Vector3 p)
            {
                for(int j=0;j<4;j++)
                {
                    var du=j==0 || j==3 ? -u : u;
                    var dv=j<2 ? -v : v;
                    var centre=p+du*(width*.5f-r)+dv*(depth*.5f-r);
                    if(cuts==0) { Point(centre,c,uv); continue; }
                    var from=(j&1)==0 ? du : dv;
                    var to=(j&1)==0 ? dv : du;
                    for(int i=0;i<=cuts;i++)
                    {
                        float angle=(Mathf.PI*.5f/cuts)*i;
                        var normal=i==0 ? from : i==cuts ? to : Mathf.Cos(angle)*from+Mathf.Sin(angle)*to;
                        Point(centre+normal*r,c,uv,cuts>1 ? normal : default);
                    }
                }
            }
            Section(a); Section(b);
            int n=(cuts+1)*4;
            Cap(first,n); Cap(first+n,n); Strip(first,n);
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
            float size=Mathf.Max(r,s);
            // Preserve the faceted lantern glass and the tiny engraved marks.
            bool smooth=size>.014f && !c.Equals(Amber) && n>=7;
            if(smooth) n=Mathf.Max(n,size>=.18f ? 32 : size>=.082f ? 24 : size>=.035f ? 16 : 10);
            float length=(b-a).magnitude;
            for(int j=0;j<2;j++)
            for(int i=0;i<n;i++)
            {
                float t=i*(2*Mathf.PI/n);
                var dir=u*Mathf.Cos(t)+v*Mathf.Sin(t);
                var normal=smooth ? (dir*length+axis*(r-s)).normalized : default;
                Point(j==0 ? a+dir*r : b+dir*s,c,uv,normal);
            }
            Cap(start,n); Cap(start+n,n); Strip(start,n);
        }

        // Shoulder, astragal and neck rings share vertices. The shoulder
        // lands remain full width, while the long stems swell at mid-height.
        static readonly Vector2[] Stanchion={
            new(0,1),new(.026f,1),new(.04f,.994f),new(.061f,.93f),new(.081f,.795f),
            new(.103f,.74f),new(.119f,.722f),new(.137f,.733f),new(.154f,.821f),
            new(.169f,.972f),new(.184f,1),new(.202f,.975f),new(.22f,.879f),
            new(.238f,.732f),new(.255f,.71f),new(.324f,.736f),new(.556f,.865f),
            new(.661f,.895f),new(.748f,.881f),new(.796f,.831f),new(.83f,.735f),
            new(.845f,.735f),new(.865f,.81f),new(.885f,.975f),new(.9f,1),
            new(.918f,.983f),new(.937f,.899f),new(.961f,.862f),new(1,.862f)
        };
        static readonly Vector2[] Spindle={
            new(0,1),new(.037f,1),new(.066f,.948f),new(.11f,.678f),
            new(.14f,.603f),new(.175f,.604f),new(.211f,.673f),new(.269f,.895f),
            new(.312f,.983f),new(.36f,1),new(.419f,.962f),new(.533f,.753f),
            new(.70f,.487f),new(.756f,.456f),new(.803f,.481f),new(.848f,.764f),
            new(.875f,.838f),new(.902f,.827f),new(.938f,.646f),new(.97f,.657f),new(1,.82f)
        };

        void Turn(Vector3 basePoint,float height,float radius,Color32 c,Vector2[] profile,int sides=10)
        {
            int first=vertices.Count;
            uint uv=Surface(c,Y);
            sides=Mathf.Max(sides,radius>.093f ? 24 : radius>=.042f ? 16 : 12);
            for(int i=0;i<profile.Length;i++)
            {
                var sample=profile[i];
                var delta=profile[Mathf.Min(i+1,profile.Length-1)]-profile[Mathf.Max(i-1,0)];
                var slope=new Vector2(delta.x*height,-delta.y*radius).normalized;
                int row=vertices.Count;
                for(int j=0;j<sides;j++)
                {
                    float a=(j+.5f)*2*Mathf.PI/sides;
                    var ray=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var normal=ray*slope.x+Y*slope.y;
                    Point(basePoint+Y*(height*sample.x)+ray*(radius*sample.y),c,uv,normal);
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
            int slices=reach>.38f ? 18 : 10;
            for(int i=0;i<=slices;i++)
            {
                float t=i/(float)slices;
                var top=corner+along*(reach*t*t);
                var p=top-Y*(.042f+drop*(1-t)*(1-t));
                int row=vertices.Count;
                Point(top-h*across,Walnut,uv); Point(top+h*across,Walnut,uv);
                var outwards=(along*(drop*(1-t))-Y*(reach*t)).normalized;
                Point(p+h*across+r*Y,Oak,uv,across);
                Point(p+(h-.293f*r)*across+.293f*r*Y,Oak,uv,(across+outwards).normalized);
                Point(p+(h-r)*across,Honey,uv,outwards);
                Point(p-(h-r)*across,Honey,uv,outwards);
                Point(p-(h-.293f*r)*across+.293f*r*Y,Oak,uv,(outwards-across).normalized);
                Point(p-h*across+r*Y,Oak,uv,-across);
                if(i>0) Strip(row-8,8);
            }
            Cap(first,8);
            Cap(vertices.Count-8,8);
            for(int j=-1;j<=1;j+=2)
            {
                var face=across*j;
                var pin=corner+face*(h-.002f)+along*(reach*.091f)-Y*(.044f+drop*.179f);
                Round(pin,pin+.015f*face,.026f,.019f,tier>=8 ? Brass : Iron,8);
            }
        }

        // A broad, square bearing at the deck opens into a round socket
        // around the turned post. The head uses the same piece inverted.
        static readonly Vector3[] Socket={
            new(0,1,.18f),new(.09f,1,.18f),new(.17f,.967f,.20f),
            new(.26f,.898f,.31f),new(.32f,.879f,.41f),new(.61f,.878f,.53f),
            new(.72f,.904f,.72f),new(.86f,.975f,.93f),new(1,1,1)
        };
        void PostSocket(Vector3 p,Vector3 axis,float radius)
        {
            int first=vertices.Count;
            const int sides=16;
            for(int i=0;i<Socket.Length;i++)
            {
                var cut=Socket[i];
                var at=p+cut.x*axis;
                float r=cut.y*radius;
                // Blend a rounded square into a circle without collapsing
                // adjacent vertices at the round end of the socket.
                for(int j=0;j<sides;j++)
                {
                    float a=(j+.5f)*(2*Mathf.PI/sides);
                    var ray=X*Mathf.Cos(a)+Z*Mathf.Sin(a);
                    var corner=X*Mathf.Sign(ray.x)+Z*Mathf.Sign(ray.z);
                    var dir=Vector3.Lerp(corner,ray,cut.z);
                    var normal=(ray+Y*(Mathf.Sign(axis.y)*(i<4 ? .23f : -.22f))).normalized;
                    Point(at+dir*r,i==0 || i==Socket.Length-1 ? Pitch : Walnut,0x4000,normal);
                }
                if(i>0) Strip(vertices.Count-2*sides,sides);
            }
            Cap(first,sides);
            Cap(vertices.Count-sides,sides);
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
                if(tier>=6 && !f.hatch)
                {
                    PostSocket(foot+.051f*Y,heel-foot-.078f*Y,d*.5f);
                    PostSocket(top-Y*seat,head-top+(seat+.027f)*Y,d*.5f);
                    foreach(var joint in new[]{heel,head})
                    {
                        Round(joint-.027f*Y,joint+.027f*Y,d*.516f,d*.516f,Iron,24);
                        Round(joint-.009f*Y,joint+.009f*Y,d*.54f,d*.54f,trim,24);
                    }
                    Turn(heel+.027f*Y,head.y-heel.y-.054f,r*1.112f,Oak,Stanchion);
                }
                else
                {
                    Beam(foot+.051f*Y,heel-.027f*Y,d,d,Walnut,.03f);
                    Beam(head+.027f*Y,top-Y*seat,d,d,Walnut,.03f);
                    foreach(var joint in new[]{heel,head})
                    {
                        Beam(joint-.027f*Y,joint+.027f*Y,d+.016f,d+.016f,Iron,.031f);
                        if(tier>=6) Beam(joint-.009f*Y,joint+.009f*Y,d+.022f,d+.022f,trim,.03f);
                    }
                    Beam(heel+.027f*Y,head-.027f*Y,width,width,Oak,.041f);
                }
                if(f.hatch) continue;
                for(int j=-1;j<=1;j+=2)
                {
                    var pin=head+Z*(j*d*.401f)+Y*.132f;
                    Round(pin,pin+Z*j*.028f,.032f,.023f,Brass,10);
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
            // Keep the facing independent of the rail returns. Leave room
            // for the mast, accounting for the rake above the command deck.
            Apron(-e.apron,e.stair-e.half);
            float inner=e.stair+e.half;
            if(e.centreGap>0)
            {
                Apron(inner,-.29f);
                inner=.29f;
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
                Beam(a-extend+.866f*Y,b+extend+.866f*Y,.168f,.083f,Honey,.036f);
                Beam(a-extend+.805f*Y,b+extend+.805f*Y,.124f,.04f,Walnut,.017f);
                int rods=e.Spindles(tier,bay);
                for(int i=0;i<=count;i++)
                {
                    var p=a+X*(bay*i);
                    Beam(p,p+Y*.129f,.166f,.166f,paint,.028f);
                    Beam(p+.129f*Y,p+.715f*Y,.131f,.131f,Walnut,.027f);
                    Beam(p+.73f*Y,p+.785f*Y,.155f,.155f,paint,.024f);
                    Beam(p+.715f*Y,p+.73f*Y,.158f,.158f,trim,.021f);
                    if(tier>=7)
                    {
                        // A pair of fine beads on both
                        // faces of the newel. The lower one collars the sill.
                        Beam(p+.247f*Y,p+.274f*Y,.143f,.143f,paint,.029f);
                        Beam(p+.274f*Y,p+.285f*Y,.148f,.148f,trim,.028f);
                        foreach(int side in new[]{-1,1})
                        {
                            var bead=p+X*(side*.034f)+Z*.065f;
                            Round(bead+Y*.306f,bead+Y*.698f,.007f,.007f,Oak,6);
                            bead-=.13f*Z;
                            Round(bead+Y*.306f,bead+Y*.698f,.007f,.007f,Oak,6);
                        }
                    }
                    var bolt=p+.497f*Y+outward*.065f;
                    Round(bolt,bolt+.017f*outward,.025f,.017f,Brass,12);
                    if(i==count) continue;
                    var low=p+Y*(e.sill+.051f);
                    Beam(low+.065f*X,low+(bay-.065f)*X,.114f,.103f,paint,.014f);
                    Beam(low+Y*.065f+.065f*X,low+Y*.065f+(bay-.065f)*X,.124f,.029f,trim,.007f);
                    for(int j=1;j<=rods;j++)
                    {
                        var spindle=p+X*(bay*j/(rods+1));
                        if(tier<6)
                            Beam(spindle+(e.sill+.13f)*Y,spindle+.785f*Y,.068f,.068f,Oak,.022f);
                        else
                            Turn(spindle+(e.sill+.13f)*Y,.655f-e.sill,tier<8 ? .049f : .057f,
                                tier>=8 ? Honey : Oak,Spindle,10);
                    }
                }
            }
            e.Runs(Run);
        }
    }
}
