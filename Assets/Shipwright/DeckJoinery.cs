using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Shared by the fitted hull, crew routing and the voyage authority.
    // Dimensions are deck-local metres, even on displays with a keel offset.
    internal sealed class DeckJoinery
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
            int tier=key[1]-'0';
            return key[0]=='P' ? PirateHull.At(tier).Joinery :
                WarshipPlan.Get(tier+(key[0]=='S' ? 10 : 0))?.Joinery;
        }

        internal DeckJoinery(PirateHull h)
        {
            Pirate=h;
            Tier=h.tier;
            Fleet='P';
            if(Tier==1) return;
            float q=h.QuarterHeight;
            if(Tier<5)
            {
                // The short wheel step already has side rails and end posts.
                Edges.Add(new Edge { z=h.quarter,y=q,sign=1,half=.936f,step=true,
                    span=h.HalfWidth(h.quarter-.115f,q)-.412f,
                    apron=h.HalfWidth(h.quarter,q)-.169f });
                if(Tier>=3)
                    Room=new Cabin(PirateWalk.Hold,Tier==3 ? -5.37f : -6.19f,-.357f*h.length+.064f,
                        Tier==3 ? 2.04f : 1.77f,-PirateWalk.Hold,hold:true);
                return;
            }

            // Place pairs on the transverse beams between the working lanes.
            // The pink's narrowing stern requires a shorter room farther forward.
            float half=Tier switch {5=>1.32f,6=>1.08f,7=>1.51f,8=>1.82f,_=>2.37f};
            Room=new Cabin(0,h.cannons[0].z-1.35f,-h.length*.5f+(Tier==6 ? 1.05f : .26f),half,q);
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
            Tier=h.key[1]-'0';
            if(Tier==3)
            {
                // The Spanish schooner's companionway lands in the room.
                // Preserve the prize rack and both approaches to it.
                Room=new Cabin(-2.44f,-8.80f,-11.11f,2.31f,2.44f,prize:true);
            }
            if(h.quarter!=null)
            {
                float half=Fleet=='B' ? Tier switch {
                    4=>1.11f,5=>1.50f,6=>1.53f,7=>1.83f,8=>2.38f,_=>2.92f
                } : Tier switch {
                    4=>1.11f,5=>1.58f,6=>1.83f,7=>2.45f,8=>2.55f,_=>3.05f
                };
                Room=new Cabin(0,-.39f*h.length-1.65f,-.5f*h.length+.2f,half,h.quarter.y);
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
            if(Room!=null && Room.Blocks(x,z,y)) return true;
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
        internal Cabin(float floor,float front,float back,float half,float rise,bool hold=false,bool prize=false)
        {
            Floor=floor; Front=front; Back=back; Half=half;
            Height=rise-(Mathf.Approximately(rise,2.44f) ? .145f : .136f);
            Hold=hold; Prize=prize;
            Door=prize ? .85f : Mathf.Clamp(half*.45f,.62f,.87f);
            Breadth=half<1.42f ? .47f : half>2.1f ? .77f : .60f;
            Length=Mathf.Min(front-back-.48f,half>2.1f ? 1.58f : 1.15f);
            // The pirate hold already contains the sea chest and port casks.
            // The Spanish rack occupies the middle of the back wall.
            if(hold) { Breadth=.58f; Length=.89f; }
            Desk=new Vector3(-half+Breadth*.5f+.13f,floor,
                hold ? front-.64f : (front+back)*.5f-.06f);
            if(!hold && !prize && half>=1.81f)
                Seat=Desk+Vector3.right*(.5f*Breadth+.275f);
            if(!hold && front-back>=2.22f && half>1.42f)
                Berth=new Vector3(half-.49f,floor,(front+back)*.5f);
        }

        internal bool Blocks(float x,float z,float y)
        {
            const float pad=CharacterBody.Radius+.065f;
            if(Hold && Mathf.Abs(y-Floor)<=.55f)
            {
                // Existing chest and port cask, measured from the fitted hold.
                bool needlefish=Half>2;
                float aft=needlefish ? -7.1035f : -8.2365f;
                if(Mathf.Abs(x-1.036f)<.429f+CharacterBody.Radius &&
                    Mathf.Abs(z-aft)<.593f+CharacterBody.Radius) return true;
                float barrel=x+(needlefish ? 1.632f : 2.194f), dz=z+(needlefish ? 7.1775f : 8.323f);
                if(barrel*barrel+dz*dz<.601f*.601f) return true;
            }
            if(z>Front+pad || z<Back-pad || Mathf.Abs(y-Floor)>.55f || Mathf.Abs(x)>Half+pad) return false;
            float dx=Mathf.Abs(x);
            if(z<Back+pad || dx>Half-pad || z>Front-pad && dx>Door-pad) return true;
            bool Touch(Vector3 p,float w,float l)=>Mathf.Abs(x-p.x)<w*.5f+CharacterBody.Radius &&
                Mathf.Abs(z-p.z)<l*.5f+CharacterBody.Radius;
            return Touch(Desk,Breadth,Length) || CanSleep && Touch(Berth,.7f,1.88f) ||
                Seat!=default && Touch(Seat,.45f,.45f);
        }
    }
}
