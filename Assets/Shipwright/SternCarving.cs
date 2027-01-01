using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // The counters are at the original builders' stations. Dimensions in
        // metres: stern Z, three half breadths before tumblehome, inward slope.
        // The Jackal's sockets put its transom a metre aft of nominal half length.
        readonly struct CounterLine
        {
            internal readonly float aft, beam, next, shoulder, lean;
            internal CounterLine(float aft,float beam,float next,float shoulder,float lean)
            {
                this.aft=aft; this.beam=beam; this.next=next;
                this.shoulder=shoulder; this.lean=lean;
            }

            internal float Width(float distance,float height,bool pirate=false)
            {
                float u=distance/(-2*aft);
                float first=pirate ? .032f : .04f;
                float w=u<first ? Lerp(beam,next,u/first) :
                    Lerp(next,shoulder,(u-first)/(pirate ? .065f : .055f));
                return w*(1-Min(pirate ? .226f : .142f,Max(0,height)*lean));
            }
        }

        static readonly CounterLine[] FreebooterCounters={
            new(-10.50f,1.410f,1.569f,1.925f,0),
            new(-10.50f,1.5271f,1.8847f,2.2513f,.037f),
            new(-12.375f,1.4572f,1.8419f,2.4222f,.037f),
            new(-14.35f,2.3344f,2.7751f,2.7751f,.037f),
            new(-15.45f,2.6443f,3.1476f,3.1689f,.037f),
            new(-17.40f,1.5462f,2.1504f,3.3485f,.037f),
            new(-19.60f,2.7706f,3.3482f,3.6370f,.037f),
            new(-22.40f,2.7709f,3.4046f,3.9899f,.037f),
            new(-26.20f,4.6357f,5.4051f,5.3399f,.037f)
        };
        static readonly CounterLine[] AdmiraltyCounters={
            new(-10.5f,1.870f,2.065f,2.304f,0),
            new(-13,2.570f,2.812f,3.103f,0),
            new(-15,2.980f,3.221f,3.505f,0),
            new(-16.50f,2.6602f,2.9890f,3.3562f,.016f),
            new(-18,3.1749f,3.4510f,3.8750f,.019f),
            new(-20,3.4295f,3.6540f,4.1029f,.020f),
            new(-22,3.9712f,4.0880f,4.5902f,.021f),
            new(-24,4.5880f,4.9195f,5.2112f,.017f),
            new(-26.50f,5.4805f,5.6874f,6.0247f,.016f)
        };
        static readonly CounterLine[] ArmadaCounters={
            new(-10.5f,1.258f,1.4629f,1.7882f,.020f),
            new(-12,1.9376f,2.5479f,2.7380f,.020f),
            new(-14.50f,2.4226f,2.9949f,3.2183f,.020f),
            new(-16,2.6957f,3.3005f,3.5467f,.020f),
            new(-18,3.3474f,3.8926f,4.1830f,.021f),
            new(-19,3.7778f,4.2822f,4.6017f,.021f),
            new(-22,4.7909f,5.2067f,5.5951f,.022f),
            new(-24,5.0903f,5.3938f,5.7963f,.019f),
            new(-26.50f,5.9212f,6.0967f,6.5516f,.017f)
        };

        internal void SternCarving()
        {
            if(fleet=='P')
            {
                PirateLights(FreebooterCounters[tier-1]);
                if(tier>=6) new Figure(this).SternMask();
            }
            else if(fleet=='B') AdmiraltyLights(AdmiraltyCounters[tier-1]);
            else IndiesLights(ArmadaCounters[tier-1]);
            if((fleet=='P' && tier is 3 or 4) || (fleet=='S' && tier==3)) HoldLights();
            afterLights=indices.Count;
            // These shells meet the corner lights. Cut them with the rest
            // of the hull so no raised timber can blank off an aperture.
            if(fleet=='S' && tier>=5) CladTurrets(ArmadaCounters[tier-1]);
        }

        Color32 Gilding=>tier>=6 ? Gold : tier>=3 ? Brass : Honey;

        // Every successive ring sits at a different depth. A dark outer case
        // keys into the original timber, a rolled reveal returns into the glass.
        // The local horizontal is reversed on port so the same tooling can follow
        // the two quarter galleries as well as the transverse windows.
        void SternLight(Vector3 centre,Vector3 right,float width,float height,float arch,
            float back=.14f,float lean=0,bool warm=false,bool finial=false)
        {
            var outboard=Vector3.Cross(Y,right).normalized;
            var up=Y-lean*outboard;
            float bead=Min(.067f,Min(width,height)*.112f);
            float depth=Min(.144f,bead*2.23f);
            var sash=fleet=='B' ? Bone : fleet=='P' ? Oak : Brass;
            if(warm && fleet!='B') sash=Honey;
            int n=arch<.001f ? 1 : fleet=='S' && tier==6 ? 2 : tier>=7 ? 12 : 8;
            int size=n+3;
            int first=vertices.Count;
            void Ring(float inset,float z,Color32 c,uint uv)
            {
                float w=width*.5f-inset, h=height*.5f-inset;
                var p=centre+z*outboard;
                Point(p-w*right-h*up,c,uv);
                Point(p+w*right-h*up,c,uv);
                for(int j=0;j<=n;j++)
                {
                    float a=PI*j/n;
                    Point(p+right*(w*Cos(a))+up*(h-arch*(1-Sin(a))),c,uv);
                }
                if(vertices.Count>first+size) Strip(vertices.Count-2*size,size);
            }
            Ring(0,-back,Pitch,0x4000);
            Ring(0,depth*.61f,Walnut,0x4000);
            Ring(.23f*bead,depth*.90f,Gilding,0x4500);
            Ring(.49f*bead,depth,Gilding,0x4500);
            Ring(.77f*bead,depth*.89f,sash,0x4000);
            Ring(bead,depth*.48f,Walnut,0x4000);
            Ring(bead,0,Pitch,0x4000);

            // Cut the old hull to this exact inner ring, then glaze the
            // opening separately. Keep the stiles and bars in the opaque hull.
            var rim=new Vector3[size];
            for(int j=0;j<size;j++) rim[j]=vertices[vertices.Count-size+j].p-Y*rise;
            Glaze(centre,rim);
            Reveal(centre,rim,outboard);

            float radius=Min(.022f,bead*.34f), opening=width*.5f-bead;
            var mid=centre+outboard*(depth*.53f);
            float top=height*.5f-bead;
            int rows=height>=1 ? 3 : 2;
            int bars=fleet=='S' && width>.79f ? 2 : 1;
            for(int i=1;i<=bars;i++)
            {
                float f=2f*i/(bars+1)-1;
                var p=mid+right*(f*opening);
                float end=top-arch*(n==2 ? Abs(f) : 1-Sqrt(1-f*f));
                Round(p-up*top,p+up*end,radius*1.04f,radius,sash,6);
                if(height<.72f) continue;
                foreach(int sign in new[]{-1,1})
                {
                    var edge=p+up*(sign<0 ? -top : end);
                    Round(edge,edge-up*sign*.076f,2*radius,radius,Gilding,8);
                }
            }
            for(int i=1;i<rows;i++)
            {
                var p=mid+outboard*.005f+up*((2*top-arch*.42f)*i/rows-top);
                Round(p-right*opening,p+right*opening,radius*.86f,radius*.86f,sash,6);
            }
            if(!finial) return;
            var root=centre+up*(height*.5f-bead*.48f)+outboard*depth;
            float size0=Min(.14f,width*.17f);
            for(int j=-1;j<=1;j++)
            {
                var tip=root+(up*(j==0 ? 1.17f : .65f)+right*(j*.87f))*size0;
                Round(root,tip,size0*.285f,.006f,Gilding,7);
            }
            Round(root-outboard*.011f,root+outboard*.046f,size0*.44f,size0*.31f,Brass,9);
        }

        // Roll the end of a length of gilt stock into a return scroll. Taper
        // into its eye and keep the back of the scroll sunk in the frieze.
        void CounterScroll(Vector3 eye,Vector3 along,float reach,float radius)
        {
            var outboard=Vector3.Cross(Y,along).normalized;
            int first=vertices.Count;
            int steps=tier>=6 ? 36 : 25;
            for(int i=0;i<=steps;i++)
            {
                float u=(float)i/steps, a=u*PI*2.46f-.43f;
                var ray=along*Cos(a)+Y*Sin(a);
                float r=reach*(.09f+.91f*u);
                var p=eye+ray*r;
                for(int k=0;k<7;k++)
                {
                    float angle=2*PI*k/7;
                    var n=outboard*Cos(angle)+ray*Sin(angle);
                    Point(p+n*radius*(.49f+.51f*u),Gilding,0x4500,n);
                }
                if(i>0) Strip(vertices.Count-14,7);
            }
            Cap(first,7);
            Cap(vertices.Count-7,7);
        }

        // A shallow bay on the solid rear pier. Follow each end of the plank
        // separately, including the sharp change of rake on the boar's hull.
        void QuarterBadge(CounterLine s,int count,float start,float pitch,float y,float height,
            float projection=.133f,float level=0)
        {
            for(int sign=-1;sign<=1;sign+=2)
            for(int i=0;i<count;i++)
            {
                Vector3 At(float d)=>new(sign*s.Width(d,y+level,fleet=='P'),y,s.aft+d);
                float d=start+i*pitch;
                var lo=At(d-pitch*.47f); var hi=At(d+pitch*.47f);
                var along=(hi-lo).normalized*sign;
                var n=Vector3.Cross(Y,along);
                var p=At(d)+n*projection;
                float w=(hi-lo).magnitude;
                SternLight(p,along,w,height,height*(fleet=='S' ? .26f : .14f),
                    projection+.095f,Abs(p.x)*s.lean,tier>=7 && i%2==0,tier>=6);
                var sill=p-Y*(height*.51f)+n*.037f;
                Beam(sill-along*(w*.51f),sill+along*(w*.51f),.215f,.068f,Oak,.012f);
                foreach(int side in new[]{-1,1})
                {
                    var q=sill+side*along*(w*.32f);
                    Beam(q+n*.046f,q-n*(projection+.056f)-Y*(height*.31f),.066f,.072f,Walnut,.014f);
                }
            }
        }

        // A solid field for the cast skull and cutlasses. The bracket has
        // to reach past the old gallery mouldings to carry the trophy.
        void TrophyPier(CounterLine s,float width)
        {
            var p=new Vector3(0,1.462f,s.aft-.259f);
            Box(p,width,1.484f,.175f,Walnut,.027f);
            Box(p-Z*.094f,width-.087f,1.417f,.048f,paint,.019f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var stem=p+X*(sign*(width*.5f-.041f))-Z*.104f;
                Round(stem-.65f*Y,stem+.65f*Y,.038f,.038f,Gilding,9);
                Box(p+Y*(sign*.682f)-Z*.091f,width+.017f,.08f,.073f,Gilding,.018f);
                CounterScroll(p+sign*X*.179f+Y*.493f-Z*.122f,sign*X,.156f,.023f);
            }
        }

        // The exported pirate transom has the width of the quarterdeck.
        // At the sole the hull is wider. Scribe a return into both corners
        // from the last vertical board out to the sloping inner planking.
        void CounterReturns(CounterLine s,float height)
        {
            float width=s.Width(0,height,true);
            for(int sign=-1;sign<=1;sign+=2)
            {
                int start=vertices.Count;
                void End(float y)
                {
                    var p=Y*y+Z*s.aft;
                    var side=X*sign;
                    float inside=width-.019f;
                    float Skin(float z)=>Max(inside+.018f,s.Width(z,y,true)-.10f);
                    Point(p+side*inside,Oak,0x4000);
                    Point(p+side*Skin(0),Mahogany,0x4000);
                    Point(p+side*Skin(.168f)+Z*.168f,Mahogany,0x4000);
                    Point(p+side*inside+Z*.168f,Walnut,0x4000);
                }
                End(0);
                End(height);
                Strip(start,4);
                Cap(start,4); Cap(start+4,4);
            }
        }

        // A single continuous ledge picks up the separate inner window
        // linings. The counter itself remains exposed above and below it.
        void WindowSeat(Cabin room)
        {
            if(room.Floor<0) return;
            bool pirate=fleet=='P';
            var s=pirate ? FreebooterCounters[tier-1] :
                fleet=='B' ? AdmiraltyCounters[tier-1] : ArmadaCounters[tier-1];
            float sill=pirate ? .745f : fleet=='B' ? .476f : .397f;
            float waist=tier>=8 ? 4.88f : tier==4 && fleet=='S' ? 0 : 2.44f;
            float half=pirate ? s.Width(0,room.Height+.136f,true)-.033f :
                s.Width(0,waist+sill)-.28f;
            var p=Z*(s.aft+(fleet=='B' ? .12f : .19f));
            void Rail(float y,float depth,float h,Color32 stain,float extra=0)
            {
                var a=p+Y*y+Z*(depth*.5f-.046f);
                var span=X*(half+extra);
                Beam(a-span,a+span,depth,h,stain,.013f);
            }
            Rail(sill-.043f,.176f,.068f,Honey);
            Rail(sill-.088f,.152f,.022f,trim);
            Rail(sill-.122f,.128f,.046f,Walnut);
            Rail(.046f,.111f,.092f,Pitch);
            Rail(.102f,.107f,.022f,trim);
            float top=room.Height-.266f;
            Rail(top,.114f,.09f,paint,-.13f);
            Rail(top-.058f,.133f,.026f,trim,-.133f);
            if(tier<6) return;
            int count=2*Mathf.Max(1,Mathf.RoundToInt(half/1.21f));
            float bay=2*half/count;
            float h=sill-.293f;
            Rail(.13f+.5f*h,.097f,h+.018f,Walnut);
            for(int j=0;j<count;j++)
            {
                var at=p+X*(bay*(j+.5f)-half)+Y*(.13f+.5f*h)+Z*.056f;
                if(h>.187f) Field(at,bay-.048f,h,j==count/2-1 || j==count/2);
                else
                {
                    var band=at-Z*.011f;
                    Beam(band-X*(bay*.5f-.013f),band+X*(bay*.5f-.013f),.076f,.117f,paint);
                    Round(band+.038f*Z,band+.056f*Z,.045f,.035f,trim,12);
                }
            }
        }

        void PirateLights(CounterLine s)
        {
            // There are only balusters behind the Jackal's wheel. Put both
            // pairs in the solid cheeks beside the helmsman instead.
            if(tier==1)
            {
                for(int sign=-1;sign<=1;sign+=2)
                    CounterScroll(new Vector3(sign*.85f,.265f,s.aft-.028f),X*sign,.102f,.022f);
                QuarterBadge(s,2,.742f,.594f,.914f,.362f);
                return;
            }
            if(tier<=4)
            {
                // In the solid band between the wheel platform and its cap.
                (float x,float y,float depth,float w,float h)=tier switch {
                    2=>(.635f,.763f,.122f,.465f,.238f),
                    3=>(.671f,.804f,.129f,.533f,.265f),
                    _=>(.576f,.987f,.126f,.738f,.238f)
                };
                for(int sign=-1;sign<=1;sign+=2)
                {
                    for(int i=0;i<(tier==4 ? 2 : 1);i++)
                        SternLight(new Vector3(sign*(x+i*.838f),y,s.aft-depth),X,w,h,.053f,.103f);
                    var end=new Vector3(sign*(tier==4 ? 2.019f : x+w*.5f+.158f),y,s.aft-.09f);
                    CounterScroll(end,X*sign,tier==4 ? .13f : .102f,.022f);
                }
                if(tier==2) QuarterBadge(s,1,1.474f,.612f,.749f,.416f);
                else if(tier==3) QuarterBadge(s,2,1.298f,.561f,.789f,.446f);
                else QuarterBadge(s,2,1.505f,.72f,1.013f,.317f);
                return;
            }
            (int count,float quarter)=tier switch {
                5=>(5,2.52f),6=>(3,2.79f),7=>(6,2.51f),8=>(7,2.78f),_=>(9,2.934f)
            };
            CounterReturns(s,quarter);
            float half=s.Width(0,quarter,true);
            float pitch=1.632f*half/(count-1);
            bool trophy=tier is 6 or 7 or 8;
            if(trophy) TrophyPier(s,tier==7 ? 1.212f : .924f);
            for(int i=0;i<count;i++)
            {
                float x=(i-(count-1)*.5f)*pitch;
                float width=pitch*.94f;
                if(trophy)
                {
                    if(Abs(x)<.55f) continue;
                    // Fit the adjacent lights between the sword tips and
                    // the hanging flags. Leave the outer corner views intact.
                    if(tier==6) (x,width)=(Sign(x)*.936f,.865f);
                    else if(tier==7 && Abs(x)<1.6f) (x,width)=(Sign(x)*1.154f,.973f);
                    else if(tier==8 && Abs(x)<1) (x,width)=(Sign(x)*.732f,.446f);
                    else if(tier==8 && Abs(x)<1.8f) (x,width)=(Sign(x)*1.288f,.567f);
                }
                SternLight(new Vector3(x,1.462f,s.aft-.269f),X,width,1.394f,
                    tier==6 ? .162f : .113f,.122f,0,tier==9 || (i+tier)%3==0,tier>=7);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var start=new Vector3(sign*.238f,.431f,s.aft-.067f);
                var end=new Vector3(sign*(half-.167f),.431f,s.aft-.067f);
                Beam(start,end,.119f,.282f,paint,.021f);
                for(int i=0;i<(tier<7 ? 1 : tier==9 ? 4 : 2);i++)
                    CounterScroll(end-X*sign*(.203f+.51f*i)-Z*.049f,X*sign,.155f,.031f);
            }
            if(tier==5) QuarterBadge(s,1,1.592f,.953f,1.416f,1.093f);
            else if(tier==6) QuarterBadge(s,2,.81f,1.01f,1.266f,1.168f);
            else if(tier==7) QuarterBadge(s,3,.625f,.733f,1.347f,1.156f);
            else if(tier==8) QuarterBadge(s,3,.735f,.864f,1.352f,1.296f);
            else
            {
                // Widow's Crown has two straight sets of glazed boxes above
                // one another, not a continuous slope on this part of the hull.
                for(int j=-4;j<=4;j++)
                    SternLight(new Vector3(j*half*.19f,quarter+1.684f,s.aft-.457f),
                        X,.177f*half,1.287f,.183f,.182f,0,true,j%2==0);
                for(int sign=-1;sign<=1;sign+=2)
                for(int row=0;row<2;row++)
                for(int j=0;j<(row==0 ? 2 : 5);j++)
                {
                    float d=row==0 ? .876f+j*1.375f : .55f+j*.71025f;
                    float y=row==0 ? 1.315f : quarter+1.367f;
                    float x=s.Width(d,y,true)+(row==0 ? .321f : .485f);
                    // Stop the upper aft pane at the bronze corner post.
                    bool corner=row==1 && j==0;
                    SternLight(new Vector3(sign*x,y,s.aft+d+(corner ? .084f : 0)),Z*sign,
                        row==0 ? 1.152f : corner ? .486f : .654f,row==0 ? 1.18f : 1.56f,.193f,.184f,0,true,true);
                }
            }
        }

        void AdmiraltyLights(CounterLine s)
        {
            if(tier==1)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    if(exhibitBow)
                    {
                        // The mooring alone has a projecting backboard with
                        // three carved birds. Seat each light between the wings.
                        SternLight(new Vector3(sign*.669f,.707f,s.aft-.292f),X,.324f,.392f,.07f,.092f);
                        CounterScroll(new Vector3(sign*1.475f,.634f,s.aft-.261f),sign*X,.126f,.026f);
                    }
                    else
                    {
                        SternLight(new Vector3(sign*.841f,.728f,s.aft-.057f),X,.75f,.487f,.077f,.078f);
                        CounterScroll(new Vector3(sign*1.461f,.728f,s.aft-.034f),sign*X,.171f,.031f);
                    }
                }
                QuarterBadge(s,1,.675f,.677f,.728f,.424f);
                return;
            }
            if(tier<=3)
            {
                // The heavy brig was built from a reduced seven-light counter,
                // scaled in breadth and height but retaining full-depth joinery.
                float x=tier==2 ? .863f : 1, y=tier==2 ? .89f : 1;
                for(int i=-3;i<=3;i++)
                    SternLight(new Vector3(i*.758f*x,.297f*y,s.aft-.131f),
                        X,.705f*x,.978f*y,.066f,.147f,0,false,i%2==0);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var p=new Vector3(sign*1.303f*x,.943f*y,s.aft-.139f);
                    for(int i=0;i<(tier==3 ? 3 : 2);i++)
                        CounterScroll(p+X*sign*(i*.437f),X*sign,.126f,.029f);
                }
                if(tier==2) QuarterBadge(s,2,.544f,.706f,.451f,.703f);
                else QuarterBadge(s,2,.58f,.79f,.404f,.823f,.352f);
                return;
            }

            int rows=tier>=8 ? 3 : tier>=6 ? 2 : 1;
            float waist=tier>=8 ? 4.88f : 2.44f;
            for(int j=0;j<rows;j++)
            {
                float floor=-2.44f*j;
                float half=s.Width(0,waist+floor);
                int n=tier+1;
                float pitch=(2*half-.23f)/n;
                for(int i=0;i<n;i++)
                {
                    var p=new Vector3((i-(n-1)*.5f)*pitch,floor+1.132f,s.aft-.249f);
                    SternLight(p,X,pitch-.064f,1.226f,tier<6 ? .087f : .155f,
                        .116f,0,tier==5 || tier==9,tier>=6 && (i+j)%2==0);
                }
                // The lower lip of the original tier stays visible beneath
                // the gallery. Fit the carving into the frieze above the glass.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var origin=new Vector3(sign*.19f,floor+2.123f,s.aft-.331f);
                    Beam(origin,origin+sign*(half-.28f)*X,.125f,.149f,paint,.023f);
                    for(int i=0;i<(tier>=8 ? 5 : tier>=6 ? 4 : 2);i++)
                        CounterScroll(origin+X*sign*(.287f+.514f*i)-Z*.054f,X*sign,.151f,.029f);
                }
                if(tier==4)
                {
                    // Three rectangular panes set in one shallow quarter box.
                    float face=s.Width(.571f,waist+1.14f)+.391f;
                    for(int sign=-1;sign<=1;sign+=2)
                    for(int i=-1;i<=1;i++)
                        SternLight(new Vector3(sign*face,1.14f,s.aft+.571f+i*.467f),Z*sign,
                            .433f,1.107f,.089f,.129f);
                    continue;
                }
                (float reach,float over)=tier switch {
                    5=>(1.69f,.569f),6=>(2.36f,.726f),7=>(2.85f,.933f),
                    8=>(3.51f,1.01f),_=>(4.08f,1.29f)
                };
                GlazedBay(s,floor,waist,reach,over,tier-2);
            }
        }

        float TurretRadius=>tier switch { 5=>.509f,6=>.59f,7=>.705f,8=>.827f,_=>.946f };

        // The round towers stand outboard of every deck. Replace their
        // blind painted panes with fluted panels between the gilt columns.
        void CladTurrets(CounterLine s)
        {
            void Casing(Vector3 p,int facets,float radius,float low,float high)
            {
                int count=facets*4, first=vertices.Count;
                void Course(float y,float lift,Color32 colour)
                {
                    for(int i=0;i<count;i++)
                    {
                        float angle=i*(2*PI/count);
                        float flute=lift*(i%4==0 ? 1 : i%2==0 ? .65f : .82f);
                        var ray=X*Cos(angle)+Z*Sin(angle);
                        Point(p+Y*y+ray*(radius+flute),colour,0x4000);
                    }
                    if(vertices.Count>first+count) Strip(vertices.Count-2*count,count);
                }
                Course(low-.044f,.026f,Walnut);
                Course(low,.068f,Brass);
                Course(low+.045f,.074f,paint);
                Course(high-.045f,.074f,paint);
                Course(high,.068f,Brass);
                Course(high+.044f,.026f,Walnut);
            }
            float waist=tier>=8 ? 4.88f : 2.44f;
            int rows=tier>=8 ? 3 : tier>=6 ? 2 : 1;
            for(int sign=-1;sign<=1;sign+=2)
            for(int j=0;j<rows;j++)
            {
                float floor=-2.44f*j;
                float half=s.Width(0,waist+floor+1.2f)*1.045f;
                var p=new Vector3(sign*half,floor,s.aft-.26f);
                Casing(p,12,TurretRadius*.864f,.463f,1.788f);
                // Castilla carries an extra octagonal castle above each bay.
                if(tier==8 && j==0) Casing(p,8,.87f,2.83f,4.17f);
            }
        }

        void IndiesLights(CounterLine s)
        {
            float curve=tier switch { 1=>.056f,2=>.096f,3=>.151f,4=>.262f,
                5=>.328f,6=>.36f,7=>.461f,8=>.569f,_=>.623f };
            if(tier<4)
            {
                // The lower counter ends in dead space behind the hold.
                // Light the actual helm deck through the curved crest instead.
                // Leave Rosario's two large gold volutes intact and carry the
                // final pair round to the sides, between the iron bosses.
                float span=s.beam*1.025f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    for(int j=0;j<Min(tier,2);j++)
                    {
                        float u=tier==1 ? .584f : tier==2 ? .388f+.302f*j : .275f+.488f*j;
                        float y=tier==1 ? .329f : tier==2 ? .354f : .417f;
                        float depth=.448f+curve*(1-u*u);
                        var p=new Vector3(sign*u*span,y,s.aft-depth);
                        SternLight(p,X,tier==1 ? .395f : .477f,tier==1 ? .349f : tier==2 ? .383f : .434f,
                            .081f,.225f,0,tier==2);
                    }
                    if(tier==1) continue;
                    // Cap the old painted lights below with a solid carved
                    // fascia. Leave a channel at centre for the turning stock.
                    float outer=span*(tier==2 ? .731f : .948f);
                    float face=s.aft-.448f-curve;
                    float z=s.aft-.251f;
                    var centre=new Vector3(sign*(.189f+outer)*.5f,-.463f,face);
                    Box(centre+Z*((z-face)*.5f),outer-.189f,.606f,z-face,paint,.029f);
                    foreach(int edge in new[]{-1,1})
                        Box(centre+Y*(edge*.253f),outer-.187f,.049f,.069f,Brass,.012f);
                    for(int j=0;j<tier;j++)
                    {
                        var eye=centre+sign*X*((j-(tier-1)*.5f)*(outer-.19f)/tier)-Z*.014f;
                        CounterScroll(eye,X*sign,.195f,.031f);
                    }
                }
                if(tier==1) QuarterBadge(s,1,.83f,.564f,.438f,.359f,.169f);
                else if(tier==2) QuarterBadge(s,1,.612f,.723f,.627f,.528f,.169f);
                else QuarterBadge(s,2,.674f,.782f,.796f,.497f,.201f);
                return;
            }

            int rows=tier>=8 ? 3 : tier>=6 ? 2 : 1;
            int count=tier switch {4=>4,5=>5,6=>7,7=>6,8=>7,_=>9};
            float waist=tier==4 ? 0 : tier>=8 ? 4.88f : 2.44f;
            float arch=tier switch {4=>.087f,6=>.413f,7=>.109f,8=>.231f,_=>.392f};
            float h=tier switch {4=>1.18f,6=>1.425f,7=>1.18f,8=>1.305f,_=>1.322f};
            for(int j=0;j<rows;j++)
            {
                float floor=-2.44f*j;
                float half=s.Width(0,waist+floor+1.2f)*1.045f;
                float pitch=(2*half-.24f)/count;
                for(int i=0;i<count;i++)
                {
                    float x=(i-(count-1)*.5f)*pitch;
                    float z=s.aft-.517f-curve*(1-x*x/(half*half));
                    float width=.854f*pitch;
                    float offset=0;
                    // The round corner towers overlap the end lights by a
                    // growing amount. Preserve the exposed part of each bay.
                    if(tier>=5 && (i==0 || i==count-1))
                    {
                        float cut=Max(0,Abs(x)+width*.5f-half+TurretRadius*.84f+.039f);
                        width-=cut;
                        offset=-Sign(x)*cut*.5f;
                    }
                    var p=new Vector3(x+offset,floor+.445f+h*.5f,z);
                    SternLight(p,X,width,h+.056f,arch,.19f,0,tier is 5 or 7 or 9,tier>=5);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float dx=sign*.235f*pitch;
                        float face=s.aft-.452f-curve*(1-(x+dx)*(x+dx)/(half*half));
                        CounterScroll(new Vector3(x+dx,floor+2.089f,face),X*sign,.15f,.031f);
                    }
                }
                if(tier<7)
                {
                    int lights=tier==4 ? 1 : 2;
                    QuarterBadge(s,lights,tier==4 ? .867f : .813f,.74f,floor+1.147f,1.14f,.148f,waist);
                    continue;
                }
                float reach=-2*s.aft*(j==0 ? .082f : .102f);
                float firstPort=j==0 ? .11f : rows==3 && j==1 ? .105f : .125f;
                reach=Min(reach,-2*s.aft*firstPort-1.316f);
                GlazedBay(s,floor,waist,reach,tier==7 ? .714f : .965f,tier==9 ? 4 : 3);
            }
        }

        // Span the same tumbled, convex quarter as the underlying glazing.
        // Orient each light to the chord of its own bay, pushing its centre
        // out to the face of the original glass at the crown of that chord.
        void GlazedBay(CounterLine s,float floor,float waist,float reach,float over,int panes)
        {
            bool british=fleet=='B';
            // Ten pilasters on the first rate divide the original seven-pane
            // side gallery into nine narrower lights between the ruby bosses.
            bool pilasters=british && tier==9;
            if(pilasters) panes=9;
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector3 At(float u)
                {
                    if(pilasters) u=.04f+.916f*u;
                    float d=reach*u-(british ? .256f : 0);
                    float shoulder=british ? .157f+over*(.377f+.623f*Pow(Max(0,Sin(PI*u)),.642f)) :
                        over*(.44f+.576f*(1-u)+.229f*Sin(PI*u));
                    float h=floor+(british ? 1.144f : 1.063f);
                    return new Vector3(sign*(s.Width(d,h+waist)+shoulder),h,s.aft+d);
                }
                for(int i=0;i<panes;i++)
                {
                    float edge=pilasters ? .136f : !british && floor==0 ? .123f : .086f;
                    var a=At((i+edge)/panes);
                    var b=At((i+1-edge)/panes);
                    var along=sign*(b-a).normalized;
                    var normal=Vector3.Cross(Y,along);
                    var crown=At((i+.5f)/panes);
                    var mid=(a+b)*.5f;
                    float lift=Max(Vector3.Dot(crown-mid,normal),0)+.096f;
                    float width=(b-a).magnitude;
                    var p=mid+normal*lift;
                    SternLight(p,along,width,british ? 1.381f : 1.343f,british ? .11f : .265f,
                        lift+.087f,(Abs(crown.x)-over*.75f)*s.lean,tier==9 || !british && tier==7,tier>=7);
                }
            }
        }
    }
}
