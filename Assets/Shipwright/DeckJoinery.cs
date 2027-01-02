using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Shared by the fitted hull, crew routing and the voyage authority.
    // Dimensions are deck-local metres, even on displays with a keel offset.
    internal sealed partial class DeckJoinery
    {
        internal readonly int Tier;
        internal readonly char Fleet;
        internal readonly PirateHull Pirate;
        internal readonly WarshipPlan Naval;
        internal readonly List<Frame> Frames=new();
        internal readonly List<Edge> Edges=new();
        internal readonly Cabin Room;
        DeckCover cover;
        internal DeckCover Cover=>cover??=new DeckCover(this);

        internal struct Frame
        {
            internal float x,z,floor,height,beam,mast;
            internal bool hatch, rider;
            internal float Width(int tier)=>hatch ? .156f : tier>=8 ? .246f : .214f;
            // Distance from the upper walking surface to the header's lower face.
            internal float Soffit(bool pirate)=>hatch ? .274f : pirate ? (rider ? .263f : .306f) :
                rider ? .2705f : .305f;
        }
        internal struct Edge
        {
            internal float z,y,span,stair,half,sign;
            internal bool naval,step;
            // Leave a real opening around the raked mizzen on the upper
            // helm, and carry the short balusters over the T8 grating.
            internal float centreGap,sill,apron;
            internal const float Setback=.17f;
            internal void Runs(System.Action<float,float> run)
            {
                run(-span,stair-half);
                float inner=stair+half;
                if(centreGap>0)
                {
                    run(inner,-centreGap);
                    inner=centreGap;
                }
                run(inner,span);
            }
            internal int Panels(int tier,float run)=>Mathf.CeilToInt(run/(tier>=8 ? 1.29f : 1.52f));
            internal int Spindles(int tier,float bay)=>Mathf.Max(0,Mathf.RoundToInt(bay/(tier>=8 ? .266f : tier>=6 ? .32f : .36f))-1);
        }

        internal static DeckJoinery Get(string key)
        {
            if(key[0]=='M') return WarshipPlan.Named(key).Joinery;
            int tier=key[1]-'0';
            return key[0]=='P' ? PirateHull.At(tier).Joinery :
                WarshipPlan.Get(tier+(key[0]=='S' ? 10 : 0))?.Joinery;
        }

        internal DeckJoinery(PirateHull h)
        {
            Pirate=h;
            Tier=h.tier;
            Fleet='P';
            LayOutHold();
            if(Tier==1) return;
            float q=h.QuarterHeight;
            if(Tier<5)
            {
                // The short wheel step already has side rails and end posts.
                Edges.Add(new Edge { z=h.quarter,y=q,sign=1,half=.936f,step=true,
                    span=h.HalfWidth(h.quarter-.115f,q)-.412f,
                    apron=h.HalfWidth(h.quarter,q)-.169f });
                if(Tier>=3)
                    Room=new Cabin(this,PirateWalk.Hold,Tier==3 ? -5.37f : -6.19f,
                        -.357f*h.length+.064f,-PirateWalk.Hold);
                return;
            }

            Room=new Cabin(this,0,h.cannons[0].z-1.35f,-h.length*.5f+(Tier==6 ? 1.05f : .26f),q);
            void Raised(float z,float y,float sign,float stair,float gap,float x,params float[] ribs)
            {
                float apron=h.HalfWidth(z,y)-.199f;
                float returnWidth=y>q ? .125f : Tier switch {5=>.28f,6=>.30f,7=>.32f,8=>.33f,_=>.36f};
                Edges.Add(new Edge { z=z,y=y,sign=sign,stair=stair,half=gap,apron=apron,
                    span=apron-returnWidth,centreGap=y>q ? .36f : 0,sill=.13f });
                // Reuse the riders in the imported hull where a gun lane
                // permits it. Match the plank limits in Freebooters/Body.py.
                float low=sign>0 ? -h.length*.5f : z, high=sign>0 ? z : h.length*.5f;
                int bays=Mathf.Max(1,Mathf.RoundToInt((high-low)/1.49f));
                float pitch=(high-low-.67f)/bays;
                foreach(float station in ribs)
                {
                    float centre=low+.35f+Mathf.Round((station-low-.35f)/pitch)*pitch;
                    bool rider=Mathf.Abs(centre-station)<.11f;
                    float at=rider ? centre : station;
                    float mast=0;
                    foreach(float axis in h.masts)
                        if(Mathf.Abs(axis-at)<h.beam*.037f+.119f) mast=h.beam*.037f+.033f;
                    Frames.Add(new Frame {x=x,z=at,floor=y-q,height=q,beam=h.HalfWidth(at,y)-.157f,
                        rider=rider,mast=mast});
                }
            }
            var aft=Tier switch {
                5=>new[]{-6.83f,-9.98f}, 6=>new[]{-5.57f,-9.88f,-12.75f},
                7=>new[]{-6.60f,-11.12f,-13.39f}, 8=>new[]{-7f,-10.86f,-15.47f},
                _=>new[]{-5.19f,-9.10f,-14.05f,-18.47f}
            };
            Raised(h.quarter,q,1,-1.336f,.605f,Tier==5 ? 1.05f : 1.25f,aft);
            if(Tier>=8)
                Raised(h.forecastle,q,-1,1.34f,.607f,1.30f,Tier==8 ?
                    new[]{8.68f,12.49f} : new[]{6.27f,10.47f,14.67f,20.95f});
            if(Tier==9) Raised(-h.length*.338f,2*q,1,-1.371f,.618f,1.30f,-18.55f,-21.94f);
        }

        internal DeckJoinery(WarshipPlan h)
        {
            Naval=h;
            Fleet=h.key[0];
            Tier=h.Outfit;
            if(h.Merchant) return;
            LayOutHold();
            if(Tier==3)
            {
                // The Spanish schooner's companionway lands in the room.
                // Preserve the prize rack and both approaches to it.
                Room=new Cabin(this,-2.44f,-8.80f,-11.11f,2.44f);
            }
            if(h.quarter!=null)
            {
                Room=new Cabin(this,0,-.39f*h.length-1.65f,-.5f*h.length+.2f,h.quarter.y);
            }
            foreach(var s in h.stairs)
            {
                if(s.top<=0)
                {
                    // The hatch sides already reserve this space in the floor
                    // plan. Keep the B4 after gunner's loading lane clear.
                    if(h.key=="B4" && s.start<0 || Tier<=3) continue;
                    Frames.Add(new Frame { x=.93f,z=Mathf.Lerp(s.start,s.end,.48f),
                        floor=s.bottom,height=s.top-s.bottom,hatch=true });
                    continue;
                }
                var deck=System.Array.Find(h.decks,d=>d.y==s.top && (d.start==s.start || d.end==s.start));
                if(deck==null) continue;
                float dir=Mathf.Sign(s.end-s.start);
                Edges.Add(new Edge { z=s.start,y=s.top,sign=dir,apron=deck.Rail(s.start)-.205f,span=deck.Rail(s.start)-.205f,
                    stair=s.x,half=.722f,naval=true });
                // Tight lower batteries share the mast's existing footprint.
                bool quarter=dir>0;
                bool tight=Tier<(quarter ? 5 : 6);
                float at=s.start+(quarter ? -.46f : .43f);
                // On the Spanish flagship the watch changes sides just
                // behind the stairs. Carry the next beam, one bay aft.
                if(h.key=="S9" && quarter)
                {
                    float span=deck.end-deck.start;
                    at-=(span-.89f)/Mathf.Floor(span/1.62f);
                }
                if(tight)
                    foreach(var b in h.waist.boxes)
                        if(b.x==0 && (b.z-s.start)*dir<0) {at=b.z;break;}
                Frames.Add(new Frame {x=tight ? .603f : quarter ? .94f : .90f,
                    z=at,floor=s.bottom,height=s.top-s.bottom,beam=deck.Rail(at)-.12f,
                    rider=!tight,mast=tight ? .395f : 0});
            }
        }

        internal bool Blocks(float x,float z,float y)
        {
            if(Naval?.Merchant==true) return false;
            if(Room!=null && Room.Blocks(x,z,y) || UnderHammock(x,z,y)) return true;
            float dx=Mathf.Abs(x);
            foreach(var frame in Frames)
            {
                if(Mathf.Abs(frame.z-z)>.44f || Mathf.Abs(frame.floor-y)>.6f) continue;
                float offset=frame.x-dx,along=frame.z-z;
                float limit=frame.hatch ? .375f : .44f;
                if(offset*offset+along*along<limit*limit) return true;
            }
            return false;
        }
    }

    internal sealed class Cabin
    {
        internal readonly float Floor,Front,Back,Half,Door,Height;
        internal readonly Vector3 Desk,Berth,Seat;
        internal readonly bool Hold,Prize;
        internal readonly float Breadth,Length;
        internal bool CanSleep=>Berth!=default;
        internal float ClearHeight=>Mathf.Min(2.10f,Height-.175f);
        // Beam at the forward bulkhead, measured on the inside faces of the
        // imported shell at floor and soffit. The third column is the useful
        // half-width at the furniture, clear of inward rake, knees and reveals.
        // The two pirate holds flare sharply just above the lower sole.
        static (float foot,float head,float clear) Station(char fleet,int tier)=>(fleet,tier) switch {
            ('P',3)=>(2.67f,2.88f,2.33f), ('P',4)=>(3.13f,3.47f,2.82f),
            ('P',5)=>(3.00f,2.72f,2.42f), ('P',6)=>(3.37f,3.06f,1.83f),
            ('P',7)=>(3.37f,3.06f,2.52f), ('P',8)=>(3.66f,3.33f,2.59f),
            ('P',9)=>(5.19f,4.72f,4.12f),
            ('B',4)=>(2.81f,2.69f,2.14f), ('B',5)=>(3.28f,3.12f,2.53f),
            ('B',6)=>(3.51f,3.33f,2.77f), ('B',7)=>(3.97f,3.76f,3.19f),
            ('B',8)=>(4.49f,4.30f,3.68f), ('B',9)=>(5.27f,5.05f,4.43f),
            ('S',3)=>(2.81f,2.90f,2.22f), ('S',4)=>(3.19f,3.04f,2.39f),
            ('S',5)=>(3.62f,3.43f,2.78f), ('S',6)=>(4.02f,3.80f,3.11f),
            ('S',7)=>(4.95f,4.68f,3.89f), ('S',8)=>(4.94f,4.69f,3.99f),
            ('S',9)=>(5.69f,5.44f,4.63f),
            _=>throw new System.ArgumentOutOfRangeException(nameof(tier))
        };

        internal readonly float Foot,Head;
        readonly bool needlefish;
        internal float Inside(float y)
        {
            if(Hold)
            {
                float turn=needlefish ? 2.84f : 3.37f;
                if(y<=.7f) return Mathf.Lerp(Foot,turn,y/.7f);
                return Mathf.Lerp(turn,Head,Mathf.Clamp01((y-.7f)/.9f));
            }
            return Mathf.Lerp(Foot,Head,y/Height);
        }

        internal Cabin(DeckJoinery hull,float floor,float front,float back,float rise)
        {
            int tier=hull.Tier;
            var station=Station(hull.Fleet,tier);
            Floor=floor; Front=front; Back=back;
            Foot=station.foot; Head=station.head;
            Half=Mathf.Min(Foot,Head);
            Height=rise-(hull.Pirate==null ? .145f : .136f);
            Hold=floor<0 && hull.Pirate!=null;
            Prize=floor<0 && hull.Naval!=null;
            needlefish=Hold && tier==3;
            Door=Prize ? .85f : tier<=4 ? .69f : tier<=6 ? .78f : .87f;

            float span=station.clear;
            Breadth=Hold ? .58f : tier<6 ? .65f : .77f;
            Length=Hold ? .89f : Mathf.Min(front-back-.48f,tier<6 ? 1.21f : 1.58f);
            // Leave the lower hold's chest, port casks and prize approach in
            // place. The writing desk stands forward of the cask in each hold.
            float centre=(front+back)*.5f;
            Desk=new Vector3(-span+Breadth*.5f+.055f,floor,Hold ? front-.68f : centre-.045f);
            if(tier>=6 && span>2.1f)
                Seat=Desk+Vector3.right*(.5f*Breadth+.275f);
            if(!Hold && front-back>=2.22f)
                Berth=new Vector3(span-.46f,floor,centre);
        }

        internal bool Blocks(float x,float z,float y)
        {
            const float pad=CharacterBody.Radius+.065f;
            if(Hold && Mathf.Abs(y-Floor)<=.55f)
            {
                // Existing chest and port cask, measured from the fitted hold.
                float aft=needlefish ? -7.1035f : -8.2365f;
                if(Mathf.Abs(x-1.036f)<.429f+CharacterBody.Radius &&
                    Mathf.Abs(z-aft)<.593f+CharacterBody.Radius) return true;
                float barrel=x+(needlefish ? 1.632f : 2.194f), dz=z+(needlefish ? 7.1775f : 8.323f);
                if(barrel*barrel+dz*dz<.601f*.601f) return true;
            }
            // The deck footprint already follows the stern and both hull
            // sides. Only the entrance and the actual furnishings add solids.
            if(z>Front+pad || z<Back-pad || Mathf.Abs(y-Floor)>.55f) return false;
            if(z>Front-pad && Mathf.Abs(x)>Door-pad) return true;
            bool Touch(Vector3 p,float w,float l)=>Mathf.Abs(x-p.x)<w*.5f+CharacterBody.Radius &&
                Mathf.Abs(z-p.z)<l*.5f+CharacterBody.Radius;
            return Touch(Desk,Breadth,Length) || CanSleep && Touch(Berth,.7f,1.88f) ||
                Seat!=default && Touch(Seat,.45f,.45f);
        }
    }
}
