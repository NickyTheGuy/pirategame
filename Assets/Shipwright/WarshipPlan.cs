using System;
using UnityEngine;
using PirateGame.Gunnery;

namespace PirateGame.Shipwright
{
    // Blender plans in metres. The open waist is always y=0. Both the
    // authority and clients use the same station order for a commission.
    [Serializable]
    internal sealed class WarshipPlan
    {
#pragma warning disable 0649
        [Serializable] class Book { public WarshipPlan[] plans; }
        [Serializable] internal struct Post { public Vector3 at; public int deck; public PatrolRange.WatchRole role; }
        [Serializable] internal struct Gun { public Vector3 at; public int hand,side; public bool bow; public float scale; [NonSerialized] public int lane; }
        [Serializable] internal struct Stair
        {
            public float x,start,end,top,bottom,width;
            internal Vector3 Rim => new(x,top,start);
            internal Vector3 Foot => new(x,bottom,end);
            internal float Height(float z) => Mathf.Lerp(top,bottom,Mathf.InverseLerp(start,end,z));
        }
        [Serializable] internal struct Box { public float x,z,w,l; }
        [Serializable] internal class Deck
        {
            public int id;
            public float y,start,end,first,step;
            public float[] width;
            public Box[] boxes;
            // Routes test thousands of nearby points. Keep the original
            // obstacle test, but only visit boxes overlapping this deck strip.
            const float Strip=2;
            Box[][] obstacles;
            internal void IndexBoxes()
            {
                if(boxes.Length<8)return;
                obstacles=new Box[Mathf.Max(1,Mathf.CeilToInt((end-start)/Strip))][];
                for(int i=0;i<obstacles.Length;i++)
                {
                    float centre=start+(i+.5f)*Strip;
                    obstacles[i]=Array.FindAll(boxes,b=>Mathf.Abs(b.z-centre)<=Strip*.5f+b.l*.5f+.07f);
                }
            }
            internal Box[] Nearby(float z)=>obstacles==null ? boxes :
                obstacles[Mathf.Clamp((int)((z-start)/Strip),0,obstacles.Length-1)];
            internal float Rail(float z)
            {
                float f=Mathf.Clamp((z-first)/step,0,width.Length-1.001f);
                return Mathf.Lerp(width[(int)f],width[(int)f+1],f-(int)f);
            }
        }
        [Serializable] internal struct Load { public Vector3 at; public float yaw; public Freight kind; }
        [Serializable] internal struct Spar { public float foot,height,tip,radius,deck; }
        public Load[] freight;
        public Spar[] sparData;
        public string canvas,supports;
        public int[] vertices,indices;
        public int code;
        public string key,title;
        public float gate,length,beam,water;
        public Deck[] decks;
        public Stair[] stairs;
        public Post[] posts;
        public Gun[] guns;
#pragma warning restore 0649
        internal const int FirstMerchant=20, FirstTradeSlice=27;
        internal bool Merchant=>code>=FirstMerchant;
        internal int Slice=>Merchant ? FirstTradeSlice+code-FirstMerchant : code-(code>10 ? 2 : 1);
        internal static WarshipPlan MerchantAt(int slice)=>Get(slice-FirstTradeSlice+FirstMerchant);
        internal static int MerchantCode(string key)
        {
            if(key.Length!=4 || key[0]!='M' || key[1]<'0' || key[1]>'1' ||
                key[2]<'0' || key[2]>'9' || key[3]!='A' && key[3]!='B') return 0;
            int family=10*(key[1]-'0')+key[2]-'0';
            return family is >=1 and <=15 ? FirstMerchant+2*(family-1)+key[3]-'A' : 0;
        }
        internal static WarshipPlan Named(string key)=>Get(key[0]=='M' ? MerchantCode(key) :
            (key[0]=='S' ? 10 : 0)+key[1]-'0');
        // Existing pay, clothing and weapon quality bands only. Merchant
        // length, rig, crew and armament come from the individual drawing.
        internal int Outfit=>!Merchant ? code%10 : length<16 ? 1 : length<21 ? 2 : length<26 ? 3 :
            length<30 ? 4 : length<34 ? 5 : 6;
        internal SailPlan Sheets {get;private set;}
        internal SparLine[] Spars {get;private set;}
        internal Vector2[] sections;
        internal Deck waist, quarter;
        internal DeckJoinery Joinery {get;private set;}
        internal int firstRifle;
        internal Vector3[] working;

        // The same lane serves the muzzle and the return behind the axle.
        // A clear spot at the rail alone can leave a musketeer in the heave.
        static float LoadingGap(in Gun g,int lane,Vector3 feet)
        {
            float along=(g.at.x-feet.x)*g.side;
            float across=(g.at.z-feet.z)*g.side*lane;
            float end=(GunBattery.Reach+.72f)*g.scale+.59f;
            float Gap(float from,float offset)
            {
                float x=along-Mathf.Clamp(along,from,end),z=across-offset;
                return Mathf.Sqrt(x*x+z*z);
            }
            return Mathf.Min(Gap(-.1f,1.23f),Gap(end-1.4f,.65f));
        }

        void PlaceGunners()
        {
            working=new Vector3[guns.Length];
            for(int i=0;i<guns.Length;i++)
            {
                var g=guns[i];
                // Prefer the open side of the tackle. A musketeer often
                // stands in just one of the two gaps beside a weather gun.
                if(!g.bow)
                {
                    float Space(int side)
                    {
                        float gap=.85f;
                        foreach(var man in posts)
                        {
                            if(man.role==PatrolRange.WatchRole.Gunner || Mathf.Abs(man.at.y-g.at.y+.79f*g.scale)>.5f) continue;
                            gap=Mathf.Min(gap,LoadingGap(g,side,man.at));
                        }
                        foreach(var gun in guns)
                        {
                            if(gun.at==g.at || gun.side!=g.side || Mathf.Abs(gun.at.y-g.at.y)>.5f) continue;
                            gap=Mathf.Min(gap,Mathf.Abs(g.at.z-g.side*side*1.23f-gun.at.z)-.92f);
                        }
                        return gap;
                    }
                    int side=g.at.z>0 ? g.side : -g.side;
                    guns[i].lane=Space(-side)>Space(side)+.12f ? -side : side;
                }
            }
            SpaceRiflemen();
            for(int i=0;i<guns.Length;i++)
            {
                var g=guns[i];
                var home=posts[g.hand].at;
                home.x=g.side*Mathf.Abs(home.x);
                // Leave an outboard lane to the forward pair beside the hatch.
                if(key=="B4" && g.hand==12) home.x=g.side*.98f;
                // The last quarterdeck gunner passes forward of this station
                // on the way back to starboard. Keep the turn clear.
                if(key=="B6" && g.hand==30 && g.side>0) home.z-=.32f;
                if(g.bow) home=new Vector3(g.at.x,0,g.at.z-1.87f);
                working[i]=home;
                for(int k=0;k<=80;k++)
                {
                    int ring=(k+7)/8;
                    float angle=k*Mathf.PI/4;
                    var at=home+new Vector3(-g.side*Mathf.Cos(angle),0,Mathf.Sin(angle))*(ring*.14f);
                    if(!Floor(at,out float y) || Mathf.Abs(y-at.y)>.01f) continue;
                    bool clear=true;
                    for(int j=0;j<posts.Length;j++)
                    {
                        if(posts[j].role==PatrolRange.WatchRole.Gunner || g.bow && j==1)continue;
                        if(CharacterBody.Blocks(at,at,posts[j].at,.79f)){clear=false;break;}
                    }
                    if(!clear)continue;
                    working[i]=at;
                    break;
                }
            }
        }

        // Re-seat only overlapping fixed posts, on the same deck and beam.
        // Do this once before both sides choose their mirrored gun stations.
        void SpaceRiflemen()
        {
            bool Clear(Vector3 at)
            {
                // Keep the crossing just aft of the quarterdeck furniture open.
                if(key=="B6" && at.y>0 && at.x<0 && at.z is >-11.68f and <-10.12f) return false;
                foreach(var g in guns)
                {
                    if(g.bow || Mathf.Abs(at.y-g.at.y+.79f*g.scale)>.5f) continue;
                    if(LoadingGap(g,g.lane,at)<.83f) return false;
                    float depth=(g.at.x-at.x)*g.side;
                    // Allow for the tackle on the unworked cheek as well.
                    if(depth>-.4f && depth<2.66f && Mathf.Abs(g.at.z-at.z)<1.14f) return false;
                }
                return true;
            }
            for(int i=0;i<posts.Length;i++)
            {
                var post=posts[i];
                if(post.role!=PatrolRange.WatchRole.Rifleman || Clear(post.at)) continue;
                for(int k=0;k<20*32;k++)
                {
                    float angle=(k%32)*Mathf.PI/16;
                    var at=post.at+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.17f*(1+k/32));
                    if(at.x*post.at.x<=0 || !Clear(at) || !Floor(at,out float y) || Mathf.Abs(y-at.y)>.01f) continue;
                    bool free=true;
                    for(int j=0;j<posts.Length;j++)
                        if(j!=i && CharacterBody.Blocks(at,at,posts[j].at,.83f)){free=false;break;}
                    if(!free)continue;
                    posts[i].at=at;
                    break;
                }
            }
        }
        internal float Rail => waist.Rail(gate);
        internal float Inset=>stairs.Length==0 ? .63f : Mathf.Min(1.38f,beam*.21f);
        internal float LandingX(float z)=>Mathf.Max(.12f,waist.Rail(z)-Inset);
        internal float Aisle => Merchant ? LandingX(gate) : Mathf.Max(1.08f,Rail-2.62f);
        // The ship's berth only identifies the formation slot. Its actual
        // gun positions determine where the extra planks can land.
        float[] crossings;
        internal float Crossing(int index) => crossings[index];
        void PlaceCrossings()
        {
            crossings=new float[4];
            if(Merchant)
            {
                // Spread the four possible landings over real waist planks,
                // including on a shallop shorter than the normal four lanes.
                float aft=Mathf.Min(2.95f,(gate-waist.start-.4f)/2);
                float fore=Mathf.Min(2.95f,waist.end-gate-.4f);
                for(int j=0;j<4;j++) crossings[j]=gate+(j-2)*(j<2 ? aft : fore);
                return;
            }
            for(int i=0;i<crossings.Length;i++)
            {
                float centre=gate+(i-2)*2.95f;
                crossings[i]=centre;
                for(int j=0;j<35;j++)
                {
                    float z=centre+j*.05f*(j%2==0 ? -1 : 1);
                    if(waist.Rail(z)<Aisle+.35f) continue;
                    bool blocked=false;
                    foreach(var box in waist.boxes)
                        if(Mathf.Abs(box.x)+box.w*.5f+.06f>Aisle && Mathf.Abs(box.z-z)<box.l*.5f+.19f)
                        { blocked=true; break; }
                    if(blocked) continue;
                    crossings[i]=z;
                    break;
                }
            }
        }
        internal float Rise => Ocean.Level-water;
        internal FleetSupport Support {get;private set;}
        internal float Span => Mathf.Max(2.2f,(Rise-Boarding.RailHeight)*1.65f+.65f);
        internal const int Capacity=FirstMerchant+30;
        static WarshipPlan[] library;
        internal static WarshipPlan Get(int id)
        {
            if(id<4) return null;
            if(library==null)
            {
                library=new WarshipPlan[Capacity];
                foreach(string source in new[]{"Warships/Plans","Warships/Merchants"})
                foreach(var p in JsonUtility.FromJson<Book>(Resources.Load<TextAsset>(source).text).plans)
                {
                    library[p.code]=p;
                    if(p.Merchant)
                    {
                        p.Sheets=new SailPlan(p.canvas,p.supports);
                        p.Spars=Array.ConvertAll(p.sparData,m=>new SparLine(m.foot,m.height,m.tip,radius:m.radius,deck:m.deck));
                    }
                    p.Support=new FleetSupport(p);
                    p.waist=Array.Find(p.decks,d=>d.id==1);
                    p.quarter=Array.Find(p.decks,d=>d.id==2);
                    foreach(var deck in p.decks)deck.IndexBoxes();
                    p.Joinery=new DeckJoinery(p);
                    p.PlaceCrossings();
                    p.PlaceGunners();
                    p.firstRifle=Array.FindIndex(p.posts,h=>h.role==PatrolRange.WatchRole.Rifleman);
                    p.sections=new Vector2[8];
                    for(int i=0;i<8;i++){
                        float z=p.length*(i-3.5f)/8;
                        p.sections[i]=new Vector2(z,Mathf.Min(p.beam*.5f,p.waist.Rail(z)+.22f));
                    }
                }
            }
            return library[id];
        }

        // Same-level combat movement must not shortcut the stair rail.
        // Sweep the actual stride, including a diagonal with both endpoints
        // clear of the aperture. A sailor on the lip can still step out.
        internal bool CrossesCompanionway(Vector3 from,Vector3 to)
        {
            // Guard the foot as well as the head of every flight. Several
            // of the lower gun decks share the same opening in plan view.
            foreach(var stair in stairs)
            {
                // The raised stairs and the open hatch share the waist.
                // Drifting *up* the first step is just as dangerous as
                // backing down a hatch. A flank can leave through the
                // rail at mid-flight and carry that height across deck.
                bool top=Mathf.Abs(stair.top-from.y)<.16f;
                bool foot=Mathf.Abs(stair.bottom-from.y)<.16f;
                if(!top && !foot) continue;
                float mid=(stair.start+stair.end)*.5f;
                // On the open side of the hatch allow a full lateral
                // plant. On raised stairs keep the outside gun lane clear.
                float width=stair.top<=0 ? 1.216f : 1.033f;
                float centre=stair.top<=0 || Merchant ? stair.x : stair.x-Mathf.Sign(stair.x)*.126f;
                if(Merchant) width=stair.width*.5f;
                float reach=Mathf.Abs(stair.start-stair.end)*.5f+(stair.top<=0 ? .775f : .504f);
                if(Merchant) reach=Mathf.Abs(stair.start-stair.end)*.5f;
                float Edge(Vector3 p)=>Mathf.Max(Mathf.Abs(p.x-centre)-width,Mathf.Abs(p.z-mid)-reach);
                float outside=Edge(from);
                var delta=to-from;
                if(outside<=0)
                {
                    // From inside the buffer, at least one nearest edge
                    // must stay level or get closer. Comparing endpoints
                    // alone permits a dash clear through the whole rail.
                    float across=from.x-centre,along=from.z-mid;
                    bool exitX=Mathf.Abs(across)-width>=outside-.00001f && across*delta.x>=-.000001f;
                    bool exitZ=Mathf.Abs(along)-reach>=outside-.00001f && along*delta.z>=-.000001f;
                    if(!exitX && !exitZ) return true;
                    continue;
                }
                if(outside>Mathf.Max(Mathf.Abs(delta.x),Mathf.Abs(delta.z))) continue;
                var rail=new Bounds(new Vector3(centre,from.y,mid),new Vector3(width*2,2,reach*2));
                if(rail.IntersectRay(new Ray(from,delta),out float distance) && distance<=delta.magnitude) return true;
            }
            return false;
        }

        // Follow the nearest continuous floor. Repeated flights go down at
        // the same longitudinal position, so never choose by x/z alone.
        internal const float WeatherLip=.445f;
        internal bool Floor(Vector3 at,out float y,bool avoid=true,uint broken=0,Vector3 plumb=default)
        {
            float gap=1.14f;
            y=0;
            if(Merchant)
            {
                foreach(var s in stairs)
                {
                    if(Mathf.Abs(at.x-s.x)>s.width*.5f-.065f || (at.z-s.start)*(at.z-s.end)>0) continue;
                    float level=s.Height(at.z);
                    if(Mathf.Abs(level-at.y)<.41f){y=level;return true;}
                }
                // A plank ends at the local beam. Keep the side passage free
                // without making the centre of the open hatch a walkable lid.
                if(Mathf.Abs(at.y)<.24f && Mathf.Abs(at.x)<=waist.Rail(at.z)+.18f &&
                    (stairs.Length==0 || Mathf.Abs(at.x)>=Mathf.Max(.06f,waist.Rail(at.z)-Inset-.16f)))
                    foreach(float landing in crossings)
                        if(Mathf.Abs(at.z-landing)<.55f) return true;
                gap=.42f;
            }
            if(avoid && StorePlan.Navy(code).Blocks(at,at,broken)) return false;
            if(!Merchant && Mathf.Abs(at.z-gate)<.58f && Mathf.Abs(at.y)<.68f &&
                Mathf.Abs(at.x)<Rail+.36f && Mathf.Abs(at.x)>Rail-1.4f) return true;
            foreach(var s in stairs)
            {
                // Stair and landing must meet beyond the last raised tread.
                // Leave room for both shoulders between the handrails.
                // The width of the tread itself includes the two balusters.
                if(Merchant || Mathf.Abs(at.x-s.x)>.302f || (at.z-s.start)*(at.z-s.end)>0 &&
                    (s.top<=0 || Mathf.Abs(at.z-s.start)>WeatherLip+.02f)) continue;
                float level=s.Height(at.z);
                float delta=Mathf.Abs(at.y-level);
                if(delta<.44f){y=level;return true;}
            }
            bool found=false;
            foreach(var d in decks)
            {
                float dist=Mathf.Abs(at.y-d.y);
                if(dist>=gap) continue;
                // A sailor may be in the air on a deck pitched relative to
                // their ship. Test the footprint where they would land.
                var p=at+plumb*(d.y-at.y);
                // A sentry at the edge still needs space for the forward
                // boot when bracing or working the lock.
                float inset=Merchant ? .025f : d.y>0 ? WeatherLip : .14f;
                if(p.z<d.start+inset || p.z>d.end-inset || Mathf.Abs(p.x)>d.Rail(p.z)-.29f) continue;
                if(avoid && Joinery.Blocks(p.x,p.z,d.y)) continue;
                bool blocked=false;
                if(avoid) foreach(var box in d.Nearby(p.z))
                {
                    if(Mathf.Abs(p.x-box.x)>=box.w*.5f+.06f || Mathf.Abs(p.z-box.z)>=box.l*.5f+.06f) continue;
                    // La Gloria's fore mast rakes aft. Its foot ends at
                    // Z 2.340. Keep .292 m around the timber so the .44 m
                    // navigation row at 2.64 can still reach the hatch.
                    if(key=="S2" && d.y==0 && box.x==0 && Mathf.Abs(box.z-2.112f)<.001f &&
                        Mathf.Abs(box.l-1.07f)<.001f && p.z>=2.632f) continue;
                    blocked=true;
                    break;
                }
                if(blocked) continue;
                foreach(var s in stairs)
                {
                    float across=Mathf.Abs(p.x-s.x);
                    if(Merchant)
                    {
                        if(d.y==s.bottom && across<s.width*.5f &&
                            (p.z-s.start)*(p.z-s.end)<0 && s.Height(p.z)-d.y<1.88f)
                        { blocked=true;break; }
                        continue;
                    }
                    // The low coaming projects past the first tread. Give
                    // an entering foot a straight approach on either side.
                    // A through route still has the whole central opening.
                    if(d.y==s.top && s.top<=0 && across>.302f && across<1.126f &&
                        (p.z-s.start)*Mathf.Sign(s.end-s.start) is >-.596f and <=0)
                    {
                        blocked=true;
                        break;
                    }
                    float margin=s.top>0 && (p.x-s.x)*s.x<0 ? 1.134f : .905f;
                    if(across>margin || (p.z-s.start)*(p.z-s.end)>=0) continue;
                    // No lateral shortcut through a rail. Beneath a flight
                    // keep only the part with full standing headroom.
                    if(d.y==s.top || d.y==s.bottom && s.Height(p.z)-d.y<1.964f)
                    {
                        blocked=true;
                        break;
                    }
                }
                if(blocked) continue;
                y=d.y;
                gap=dist;
                found=true;
            }
            return found;
        }
    }
}
