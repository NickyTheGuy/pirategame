using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // One reversible walking route. Cross supplies the moving section.
        enum Stop { Shelf, Aisle, Mast, Foot, Stair, Rim, Hatch, Turn, Rail, Board, Entry, Gate, Head, Bottom, Prize }
        struct Trip
        {
            internal Stop Goal;
            internal bool Returning;
            internal float Pause;
            internal int AfterCastOff,Pickup;
            internal bool NearPickup,ToHatch,BackToDeck,ChangedLane,Admitted,Pass,ClearShelf,InAisle;
            internal Vector3 PickupPost;
            internal float Settle;
            internal int Prize,Exit;
            internal float Remaining,Wait;
            internal Vector3 From,To;
            internal float SlideTime;
            internal bool Unloading;
            internal Stop ProgressLeg;
            internal float BestDistance,Stalled;

            // Only count progress towards the actual waypoint. Walking in
            // circles or sidestepping in the aisle must not restart the clock.
            internal bool BlockedByTraffic(float distance,float dt)
            {
                if(ProgressLeg!=Goal || BestDistance==0 || distance<BestDistance-.08f)
                {
                    ProgressLeg=Goal;
                    BestDistance=distance;
                    Stalled=0;
                }
                else Stalled+=dt;
                // Allow longer for turns on the prize, the plank and deck lanes.
                return Stalled>(Goal>=Stop.Board || ToHatch ? 4f : 1.5f);
            }
        }
        Trip[] trips=new Trip[Crew.Capacity];

        // Lower the case in front of the lip and advance with it. Reverse
        // the same path when drawing a prize off the enemy shelves.
        internal const float ShelfSeconds=1.06f;
        internal static float OnShelf(bool small)=>small ? .61f : .703f;
        internal static float SlideLength(bool small)=>small ? .54f : .682f;
        static float SlideFraction(float seconds,bool unloading)
        {
            float start=unloading ? .393f : .298f;
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,start+.347f,seconds));
        }
        void WorkShelf(int i,bool unloading,bool small,bool port=false)
        {
            ref var trip=ref trips[i];
            ref var p=ref Watch.Poses[i];
            trip.Pause=ShelfSeconds;
            trip.SlideTime=0;
            trip.Unloading=unloading;
            var from=unloading ? p.Feet : crossing.There(p.Feet);
            trip.From=from;
            trip.To=from+(unloading ? (port ? Vector3.left : Vector3.right) : Vector3.forward)*SlideLength(small);
        }
        bool ShiftFreight(int i,ref Trip trip,float dt)
        {
            if(trip.Pause<=0) return false;
            trip.Pause-=dt;
            if(trip.From!=trip.To && (trip.Unloading || fight.Bridged))
            {
                trip.SlideTime+=dt;
                float u=SlideFraction(trip.SlideTime,trip.Unloading);
                var point=Vector3.Lerp(trip.From,trip.To,u);
                if(!trip.Unloading) point=crossing.Here(point);
                ref var p=ref Watch.Poses[i];
                if(!Blocked(CrewWatch.Id(i),p.Feet,point)) p.Feet=point;
                if(trip.Pause<=0) trip.From=trip.To=default;
            }
            return true;
        }

        // Claim only the half-step needed to slide a load under the beam.
        // The second carrier must not step into the first one's knees. A
        // passing player can still interrupt before the crew commits a load.
        bool SlideBlocked(int i,Vector3 from,Vector3 to)
        {
            ref var work=ref trips[i];
            if(work.Pause<=0 || work.From==work.To || !work.Unloading && !fight.Bridged) return false;
            var a=work.Unloading ? work.From : crossing.Here(work.From);
            var b=work.Unloading ? work.To : crossing.Here(work.To);
            return CharacterBody.Blocks(from,to,b) || CharacterBody.Blocks(from,to,(a+b)*.5f);
        }

        void BeginCargo()
        {
            cargo.Board(fight.Ship,Range.Brigs[fight.Ship].Generation,fight.Plan);
            for(int i=0;i<trips.Length;i++)
            {
                trips[i]=new Trip { Goal=advance[i]>=1 ? Stop.Gate : Stop.Board, Pause=(OnJackal ? i : Mathf.Max(0,postOf[i]))*.66f };
                if(advance[i]==0) Watch.Rejoin(i);
            }
        }

        // Merchant prizes can fill both sides of a long hold. Follow the
        // boarding graph back up the same flight with a physical load.
        bool WalkTrade(int i,Vector3 here,Vector3 goal,float dt)
        {
            ref var p=ref Watch.Poses[i];
            ref var work=ref trips[i];
            int route=~i; // Positive slots are reserved for the surgeon.
            var next=passage.RescueStep(route,here,goal,dt*2.54f);
            var dest=crossing.Here(next);
            if(Blocked(CrewWatch.Id(i),p.Feet,dest))
            {
                if(work.Stalled==0)
                {
                    bool Clear(Vector3 a,Vector3 b)=>!Blocked(CrewWatch.Id(i),crossing.Here(a),crossing.Here(b));
                    passage.DivertRescue(route,here,goal,Clear);
                }
                work.Stalled+=dt;
                return work.Stalled<5;
            }
            work.Stalled=0;
            p.Facing=Bearing(dest-p.Feet);
            p.Feet=dest;
            p.Action=TaskAtSea.Walk;
            return true;
        }

        void HaulTrade(int i,float dt,Parcel box)
        {
            ref var trip=ref trips[i];
            ref var pose=ref Watch.Poses[i];
            var here=crossing.There(pose.Feet);
            var entry=gangways?.Entry(fight,PathFor(i)) ?? fight.Entry;
            if(!trip.Returning)
            {
                var parcel=cargo.Find(trip.Prize);
                if(parcel==null || parcel.Data.Place!=Stowage.Enemy || cargo.Space()<0)
                {
                    parcel=null;
                    if(!fight.Recalling && cargo.Space()>=0)
                    foreach(var candidate in cargo.Items)
                    {
                        if(candidate.Data.Place!=Stowage.Enemy || candidate.Deferred)continue;
                        bool claimed=false;
                        for(int j=0;j<trips.Length;j++)
                            if(i!=j && trips[j].Prize==candidate.Data.Id && !Watch.Poses[j].Health.Disabled)
                                {claimed=true;break;}
                        if(claimed || !passage.Berth(entry,candidate.Data.Feet,fight.Hold.Floor,out trip.PickupPost))continue;
                        parcel=candidate;
                        break;
                    }
                    passage.EndRescue(~i);
                    trip.Prize=parcel?.Data.Id ?? 0;
                    trip.Settle=trip.Stalled=trip.BestDistance=0;
                }
                if(parcel!=null)
                {
                    if(!Reachable(parcel,pose.Feet,crossing) || (here-trip.PickupPost).sqrMagnitude>.23f)
                    {
                        if(WalkTrade(i,here,trip.PickupPost,dt))return;
                        parcel.Deferred=true;
                    }
                    else
                    {
                        if(FaceCargo(ref pose,crossing.Here(parcel.Data.Feet),ref trip,dt))return;
                        if(cargo.Take(parcel,CrewWatch.Id(i),Landing(i),Outward(parcel,pose.Facing))) trip.Pause=.68f;
                    }
                }
                passage.EndRescue(~i);
                trip.Returning=true;
                trip.Prize=0;
                return;
            }
            if((here-entry).sqrMagnitude>.18f)
            {
                if(!WalkTrade(i,here,entry,box!=null ? dt*.79f : dt))
                {
                    passage.EndRescue(~i);
                    trip.Stalled=0;
                }
            }
            else
            {
                passage.EndRescue(~i);
                trip.Goal=Stop.Board;
            }
        }

        Parcel WaitingCargo()
        {
            if(fight.Recalling || cargo.Space()<0 || cargo.DeckLoad()!=null) return null;
            foreach(var box in cargo.Items)
                if(box.Data.Place==Stowage.Enemy && !box.Deferred || box.Data.Place==Stowage.Foreign &&
                    Reachable(box,crossing.Here(fight.Hold.Landing),crossing)) return box;
            return null;
        }

        // After a large boarding the prize may already have more willing
        // porters than there are cases. Keep spare hands clear of the
        // landing and of laden mates crossing in the opposite direction.
        bool FullParty(int slot)
        {
            int spots=0;
            foreach(var b in cargo.Items)
                if(b.Data.Place==Stowage.Enemy || b.Data.Place==Stowage.Foreign) spots++;
            if(spots==0) return true;
            if(fight.Plan?.Merchant==true)
            {
                // Merchant hatches have one narrow flight. Wait on the
                // home deck while a carrier climbs back out with a crate.
                spots=1;
                if(advance[slot]==0)
                    for(int j=0;j<trips.Length;j++)
                        if(j!=slot && advance[j]>0 && !Watch.Poses[j].Health.Disabled) return true;
            }
            for(int j=0;j<trips.Length;j++)
            {
                if(j==slot || Watch.Poses[j].Recruit==0 || Watch.Poses[j].Health.Disabled ||
                    postOf[j]<0 || trips[j].Returning || advance[j]<=0 ||
                    advance[j]<advance[slot] || advance[j]==advance[slot] && j>slot) continue;
                if(--spots==0) return true;
            }
            return false;
        }

        bool ShareFile(int i,int j)
        {
            int path=PathFor(i);
            if(path!=PathFor(j)) return false;
            float width=Mathf.Abs(LaneOffset(i)-LaneOffset(j));
            if(width==0) return true;
            // Each file is offset fore and aft on the deck. On a slanting
            // plank only the component normal to the walk is usable, even
            // if the two end marks are a full seventy centimetres apart.
            var across=crossing.Far(path)-crossing.Near(path);
            float spacing=width*Mathf.Abs(across.x)/
                Mathf.Max(.01f,Mathf.Sqrt(across.x*across.x+across.z*across.z));
            return spacing<CharacterBody.Spacing+.034f;
        }

        bool NeededBelow(int i) => Hull.Inflow>0 || Hull.Water>0 && Watch.AssignedToRepairs(i);

        // A porter can pull a case out of the opposite column. Do not send
        // the next pair of boots down the same .7 m stair until there is a
        // clear lane back out. The bridge and both aisles remain in use.
        bool WaitForLanding(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(trip.Admitted || trip.Goal!=Stop.Gate || trip.Returning || OnJackal) return false;
            if(WaitingCargo()==null)
            {
                TurnHome(i);
                return true;
            }
            // Keep the next porters off the stair until the loaded pair
            // have cleared its upper end. A queue on the first tread would
            // block them nose to nose before they could reach the aisle.
            float lane=LaneOffset(i);
            // After a fight the former file order need not match the order
            // on deck. Let the nearest waiting sailor in each narrow aisle
            // go first, including a mate still finishing a short cheer.
            float arrival=crossing.There(Watch.Poses[i].Feet).z-fight.Gate;
            for(int j=0;j<trips.Length;j++)
            {
                if(i==j || Watch.Poses[j].Recruit==0 || Watch.Poses[j].Health.Disabled ||
                    trips[j].Returning || trips[j].Admitted || trips[j].Goal!=Stop.Gate) continue;
                float nearer=crossing.There(Watch.Poses[j].Feet).z-fight.Gate;
                if(nearer*arrival>0 && Mathf.Abs(nearer)+.39f<Mathf.Abs(arrival))
                {
                    Watch.Poses[i].Facing=Bearing(crossing.Here(fight.Hold.Head)-Watch.Poses[i].Feet);
                    return true;
                }
            }
            for(int j=0;j<trips.Length;j++)
            {
                ref var other=ref trips[j];
                if(i==j || Watch.Poses[j].Recruit==0 || Watch.Poses[j].Health.Disabled ||
                    other.Goal<Stop.Board || other.Goal==Stop.Board && (advance[j]<.69f || !other.Returning) ||
                    other.Goal==Stop.Entry && !other.Returning ||
                    other.Goal==Stop.Gate && !other.Admitted && !other.Returning) continue;
                if(!other.Returning && LaneOffset(j)*lane<0) continue;
                ref var p=ref Watch.Poses[i];
                var here=crossing.There(p.Feet);
                float x=gangways.Entry(fight,PathFor(i)).x;
                // Stand in the longitudinal aisle, not in the transverse
                // opening used to get from the hold to both gangways.
                float side=Mathf.Abs(here.z-fight.Gate)<.09f ? Mathf.Sign(lane) : Mathf.Sign(here.z-fight.Gate);
                // The outer alley beside some guns has space for only one
                // shoulder. Walk ahead of the load until its turning point
                // is clear, then let it pass onto its selected bridge.
                float first=1.26f;
                int ahead=0;
                float z=(here.z-fight.Gate)*side;
                for(int k=0;k<trips.Length;k++)
                {
                    if(i==k || Watch.Poses[k].Recruit==0 || Watch.Poses[k].Health.Disabled ||
                        advance[k]<.69f) continue;
                    if(trips[k].Returning)
                    {
                        float exit=crossing.There(Landing(k)).z;
                        first=Mathf.Max(first,(exit-fight.Gate)*side+.99f);
                    }
                    else if(trips[k].Goal==Stop.Gate && !trips[k].Admitted)
                    {
                        float prior=(crossing.There(Watch.Poses[k].Feet).z-fight.Gate)*side;
                        if(prior>0 && prior<z) ahead++;
                    }
                }
                float mark=first+.81f*ahead;
                var wait=new Vector3(x,0,fight.Gate+side*mark);
                for(int n=1;n<7 && !fight.OpenDeck(wait);n++)
                    wait.z=fight.Gate+side*(mark+.28f*n);
                if(!fight.OpenDeck(wait)) wait.z=fight.Gate+side*1.17f;
                if(fight.OpenDeck(wait) && (fight.Plan==null || !fight.Plan.CrossesCompanionway(here,wait)) &&
                    (here-wait).sqrMagnitude>.015f) WalkTo(i,crossing.Here(wait),dt);
                else p.Facing=Bearing(crossing.Here(fight.Hold.Head)-p.Feet);
                return true;
            }
            trip.Admitted=true;
            return false;
        }

        bool LoadingAcrossStairs(int i)
        {
            float side=LaneOffset(i)*fight.Side;
            for(int j=0;j<trips.Length;j++)
            {
                if(i==j || Watch.Poses[j].Recruit==0 || Watch.Poses[j].Health.Disabled) continue;
                ref var other=ref trips[j];
                if(!(other.Goal==Stop.Prize || other.Returning && other.Goal==Stop.Bottom)) continue;
                var crate=other.Goal==Stop.Prize ? cargo.Find(other.Prize) : cargo.Load(CrewWatch.Id(j));
                if(crate==null) continue;
                float column=fight.Hold.Station.x+PrizeHold.Berth(crate.Data.Source).x;
                if(column*Mathf.Sign(side)>-.18f) return true;
            }
            return false;
        }

        // The two rings and the corner battens are different distances from
        // the boots. Approach the nearest clear face of the object, never
        // its centre. The far side is useful behind a mast or the hatch.
        Vector3 CargoPost(Parcel box,Vector3 from)
        {
            var goal=box.Data.Feet;
            var fore=Quaternion.Euler(0,box.Data.Yaw,0)*Vector3.forward;
            var across=fore*(box.Small ? .519f : .738f);
            bool Clear(Vector3 p)=>OnJackal
                ? DeckLayout.Clear(p.x,p.z,false,Battery.EmptyMask,broken:Range.JackalHull.BrokenStores)
                    && !DeckLayout.Opening(p.x,p.z)
                : deckWalk.ClearOnLevel(p.x,p.z,p.y);
            if(Vector3.Dot(from-goal,across)<0) across=-across;
            if(Clear(goal+across)) return goal+across;
            if(Clear(goal-across)) return goal-across;
            return goal+Vector3.ProjectOnPlane(from-goal,Vector3.up).normalized*.52f;
        }

        static bool FaceCargo(ref WatchPose hand,Vector3 box,ref Trip trip,float dt)
        {
            var yaw=Bearing(box-hand.Feet);
            hand.Action=TaskAtSea.Ready;
            hand.Facing=Mathf.MoveTowardsAngle(hand.Facing,yaw,dt*535);
            if(Mathf.Abs(Mathf.DeltaAngle(hand.Facing,yaw))>.5f) return true;
            trip.Settle+=dt;
            if(trip.Settle<.105f) return true;
            trip.Settle=0;
            return false;
        }

        // One hand approaches at a time. The box stays available to players
        // until the hand actually lifts it and reserves the free shelf.
        internal bool FetchDeckLoad(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(cargo.Load(CrewWatch.Id(i))!=null || trip.ClearShelf || trip.Unloading && trip.Pause>0) return false;
            if(trip.AfterCastOff!=0 || Hull.Lost || NeededBelow(i) ||
                fight.Active && (fight.Stage!=Boarding.Phase.Victory || fight.Recalling || SaveShip ||
                    fight.Clock<Boarding.CheerSeconds || advance[i]!=0 || trip.Goal!=Stop.Board))
            {
                trip.Pickup=0;
                return false;
            }
            for(int j=0;j<trips.Length;j++) if(i!=j && trips[j].Pickup!=0) return false;
            var box=cargo.DeckLoad();
            if(box==null)
            {
                if(trip.Pickup!=0) Watch.Rejoin(i);
                trip.Pickup=0;
                return false;
            }
            if(trip.Pickup!=box.Data.Id)
            {
                Watch.LeaveStation(i);
                trip.Pickup=box.Data.Id;
                trip.NearPickup=false;
                trip.PickupPost=CargoPost(box,Watch.Poses[i].Feet);
                trip.Settle=0;
            }
            ref var hand=ref Watch.Poses[i];
            var goal=trip.PickupPost;
            if(!trip.NearPickup)
            {
                if((goal-hand.Feet).sqrMagnitude>1.44f &&
                    (OnJackal ? Watch.WalkLane(i,goal,dt) : Watch.Travel(i,goal,dt))) return true;
                trip.NearPickup=true;
            }
            if((goal-hand.Feet).sqrMagnitude>.0001f && trip.Settle==0)
            {
                if(!trip.BlockedByTraffic((goal-hand.Feet).magnitude,dt) ||
                    (box.Data.Feet-hand.Feet).sqrMagnitude>.95f)
                {
                    WalkTo(i,goal,dt);
                    return true;
                }
            }
            if(FaceCargo(ref hand,box.Data.Feet,ref trip,dt)) return true;
            trip.Pickup=0;
            if(!cargo.Take(box,CrewWatch.Id(i),hand.Feet,Outward(box,hand.Facing))) return false;
            Watch.Rejoin(i);
            trip=new Trip { Goal=Stop.Hatch,Returning=true,ToHatch=true,Pause=box.Small ? .58f : .68f,
                AfterCastOff=fight.Active ? 0 : 1 };
            return true;
        }

        Vector3 Waypoint(int i,Stop stop,int slot,float side)
        {
            var hold=fight.Hold;
            float floor=DeckLayout.Hold;
            // Keep the same side of each stair on the return journey so
            // a loaded hand can pass a second hand coming the other way.
            float lane=LaneOffset(i);
            var stair=Vector3.right*(lane*side);
            if(stop<=Stop.Hatch && trips[i].ChangedLane) stair.x=-stair.x;
            // Circle the mast in one direction. An empty porter turning
            // back from the rack must leave the inbound aisle clear.
            float route=trips[i].Returning ? 1 : -1;
            switch(stop)
            {
                case Stop.Shelf:
                    var p=PrizeCargo.Stowed(slot);
                    return slot<PrizeCargo.Shelves ? new Vector3(.58f,floor,p.z) : new Vector3(.36f*Mathf.Sign(p.x),0,p.z);
                case Stop.Aisle: return new Vector3(.32f*route,floor,-1.14f);
                case Stop.Mast: return new Vector3(.94f*route,floor,-.77f);
                case Stop.Foot: return new Vector3(.94f*route,floor,1.16f);
                case Stop.Stair: return new Vector3(0,floor,1.55f)+stair;
                case Stop.Rim: return new Vector3(0,0,2.94f)+stair;
                case Stop.Hatch: return new Vector3(0,0,3.18f)+stair;
                case Stop.Turn: return new Vector3(1.15f*side,0,3.18f);
                case Stop.Rail: return new Vector3(1.45f*side,0,Boarding.Lane+.72f);
                case Stop.Entry: return Landing(i);
                case Stop.Gate: return crossing.Here(new Vector3(stair.x,0,fight.Gate+lane*fight.Ahead));
                case Stop.Head: return crossing.Here(hold.Head+stair);
                case Stop.Bottom: return crossing.Here(hold.At(hold.Foot)+stair);
                default: return crossing.Here(hold.Landing+stair);
            }
        }

        // Flooding interrupts the run. Come up the companionway and back over
        // the board before handing control to the normal repair navigator.
        bool RecallPorter(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(advance[i]==0)
            {
                EndDelivery(i);
                if(trip.Goal!=Stop.Board) Watch.Rejoin(i);
                trip=new Trip {Goal=Stop.Board};
                return true;
            }
            TurnHome(i);
            HaulPrize(i,dt);
            return false;
        }

        // Reverse the current leg. On the stairs retrace the last landing,
        // on the bridge keep the exact crossing progress, and in the gun
        // lanes reach the clear strip between hatches before heading out.
        void TurnHome(int i)
        {
            ref var trip=ref trips[i];
            if(trip.Returning || advance[i]==0) return;
            if(fight.Plan?.Merchant==true) passage?.EndRescue(~i);
            trip.Pause=0;
            trip.Returning=true;
            if(advance[i]<1) trip.Goal=Stop.Board;
            else if(trip.Goal>Stop.Gate) trip.Goal--;
            else
            {
                var here=crossing.There(Watch.Poses[i].Feet);
                trip.Goal=Mathf.Abs(here.z-fight.Gate)>.45f ? Stop.Gate : Stop.Entry;
            }
        }

        internal void RejoinBoarding(int i)
        {
            advance[i]=0;
            trips[i]=new Trip {Goal=Stop.Board};
        }

        // A new grapple or a repair order can cut a trip short. A living
        // porter never abandons a crate in the hold to take another job.
        void EndDelivery(int i)
        {
            var box=cargo.Load(CrewWatch.Id(i));
            if(box==null) return;
            var feet=Watch.Poses[i].Feet;
            if(!StoreWithinReach(box,feet)) cargo.LeaveOnDeck(box,feet);
        }

        bool StoreWithinReach(Parcel box,Vector3 feet)
        {
            if(!cargo.NearShelf(feet)) return false;
            cargo.ReserveNearest(box,feet);
            if(box.Data.Slot>=cargo.RackSlots || !cargo.NearShelf(feet,box.Data.Slot) ||
                Mathf.Abs(cargo.Berth(box.Data.Slot).z-feet.z)>.8f) return false;
            cargo.Stow(box);
            return true;
        }

        void StopDelivery(int i)
        {
            if(trips[i].AfterCastOff==0) return;
            EndDelivery(i);
            trips[i]=new Trip { Goal=Stop.Board };
            Watch.Rejoin(i);
        }

        internal bool FinishDelivery(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(trip.AfterCastOff==0)
            {
                // Recover an interrupted job before normal duty takes the hand.
                EndDelivery(i);
                return false;
            }
            if(NeededBelow(i) || trip.Goal==Stop.Board)
            {
                StopDelivery(i);
                return false;
            }
            HaulPrize(i,dt);
            return true;
        }

        internal bool OnCargoRoute(int i) => fight.Stage==Boarding.Phase.Victory && trips[i].Goal<Stop.Board;

        // A fitted pirate hull has one narrow flight connecting the
        // weather deck to its stores. Wait clear of the hatch until the
        // sailor coming up has cleared the head. No changes to cargo state.
        bool DownToShelf(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(trip.Pass) return true;
            var h=deckWalk.Hull;
            float head=h.tier==2 ? -4.788f : h.tier<6 ? -1.435f : .029f*h.length;
            ref var p=ref Watch.Poses[i];
            for(int j=0;j<trips.Length;j++)
            {
                if(i==j || Watch.Poses[j].Recruit==0 || Watch.Poses[j].Health.Dead ||
                    !trips[j].Pass && !trips[j].ClearShelf) continue;
                var near=p.Feet;
                if(Mathf.Abs(near.y)>.16f) return false;
                float side=Mathf.Sign(near.x);
                // Form up beside the head rather than walking the whole
                // length of the hatch a second time when the step clears.
                var wait=new Vector3(side*1.386f,0,head-.22f+(i%4)*.943f);
                if(!deckWalk.ClearOnLevel(wait.x,wait.z,0)) wait.x=side*1.10f;
                if(Watch.Travel(i,wait,.49f*dt)) return false;
                p.Facing=Bearing(new Vector3(0,0,head)-near);
                return false;
            }
            trip.Pass=true;
            return true;
        }

        bool LeaveShelf(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(!trip.ClearShelf) return false;
            var h=deckWalk.Hull;
            float head=h.tier==2 ? -4.788f : h.tier<6 ? -1.435f : .029f*h.length;
            var goal=new Vector3(0,0,head-1.215f);
            var feet=Watch.Poses[i].Feet;
            if(feet.y<-.035f || (feet-goal).sqrMagnitude>.74f*.74f)
            {
                if(Watch.Travel(i,goal,dt)) return true;
                if(feet.y<-.08f)
                {
                    Watch.Rejoin(i);
                    return true;
                }
            }
            trip.ClearShelf=false;
            Watch.Rejoin(i);
            return false;
        }

        // The captain may still be inspecting the column just cleared by
        // salvage. Reach from beside it, keeping the case aligned with the
        // reserved berth and a full stride clear for the sailor's hands.
        Vector3 ShelfApproach(int i,Parcel box,Vector3 target,Vector3 toward)
        {
            var feet=Watch.Poses[i].Feet;
            if(Mathf.Abs(feet.y-target.y)>.06f) return target;
            var id=CrewWatch.Id(i);
            var slide=toward*SlideLength(box.Small);
            if(!Blocked(id,target,target) && !Blocked(id,target,target+slide)) return target;
            bool Clear(Vector3 p)=>OnJackal
                ? DeckLayout.Clear(p.x,p.z,true,Battery.EmptyMask,broken:Range.JackalHull.BrokenStores)
                : deckWalk.ClearOnLevel(p.x,p.z,p.y);
            float step=Mathf.Sign(feet.z-target.z)*(CharacterBody.Spacing+.025f);
            for(int sign=1;sign>=-1;sign-=2)
            {
                var side=target+Vector3.forward*(sign*step);
                if(cargo.NearShelf(side,box.Data.Slot) && !Blocked(id,side,side) &&
                    !Blocked(id,side,side+slide) && Clear(side) && Clear(side+slide*.5f) &&
                    Clear(side+slide*.998f)) return side;
            }
            return target;
        }

        void DeliverFleet(int i,Parcel box,float dt)
        {
            int slot=box.Data.Slot;
            var target=cargo.Berth(slot);
            bool down=slot<cargo.RackSlots;
            var toward=cargo.Port(slot) ? Vector3.left : Vector3.right;
            if(down && !DownToShelf(i,dt)) return;
            if(down) target=new Vector3(target.x-toward.x*(OnShelf(box.Small)+SlideLength(box.Small)),
                cargo.Shelf.y,target.z);
            if(down) target=ShelfApproach(i,box,target,toward);
            // Use the same loaded walk on both flat decks. Slow for
            // the stair, then use the careful final turn at the shelf.
            float height=Watch.Poses[i].Feet.y;
            bool level=height>=-.04f || Mathf.Abs(height-target.y)<.04f;
            if(Watch.Travel(i,target,dt*(level ? .664f : .58f))) return;
            ref var hand=ref Watch.Poses[i];
            ref var trip=ref trips[i];
            float distance=Vector3.Distance(hand.Feet,target);
            if(down && distance>.016f && distance<1.12f && Mathf.Abs(hand.Feet.y-target.y)<.06f)
            {
                WalkTo(i,target,dt*.58f);
                return;
            }
            bool slide=down && distance<=.016f && cargo.NearShelf(hand.Feet,slot);
            if(slide)
            {
                if(Blocked(CrewWatch.Id(i),hand.Feet,hand.Feet+toward*SlideLength(box.Small))) return;
                if(FaceCargo(ref hand,cargo.Berth(slot),ref trip,dt)) return;
            }
            if(down && !slide)
            {
                // A yielding route can end short of the intended berth.
                // Keep hold of the parcel, even below the weather deck.
                Watch.Rejoin(i);
                return;
            }
            if(!down && distance>.95f) cargo.LeaveOnDeck(box,hand.Feet);
            else cargo.Stow(box);
            hand.Facing=Bearing(box.Data.Feet-hand.Feet);
            RejoinBoarding(i);
            Watch.Rejoin(i);
            if(slide)
            {
                trips[i].ClearShelf=true;
                WorkShelf(i,true,box.Small,cargo.Port(slot));
            }
            else trips[i].Pause=.59f;
        }

        void FinishStowing(int i,Parcel box,bool upstairs)
        {
            ref var hand=ref Watch.Poses[i];
            ref var trip=ref trips[i];
            hand.Facing=Bearing(box.Data.Feet-hand.Feet);
            trip.Pause=.59f;
            if(!upstairs && box.Data.Place==Stowage.Rack) WorkShelf(i,true,box.Small);
            trip.Goal=upstairs ? Stop.Hatch : Stop.Aisle;
            trip.Returning=trip.BackToDeck=trip.ToHatch=false;
            trip.Stalled=trip.BestDistance=0;
        }

        void BlockedDelivery(int i,Parcel box)
        {
            ref var trip=ref trips[i];
            var feet=Watch.Poses[i].Feet;
            if(spacingTest) Debug.Log($"PG-Test porter {i} stalled on {trip.Goal} at {feet:F2}, slot {box.Data.Slot}");
            if(trip.Goal>=Stop.Board)
            {
                // A blocked crossing cannot award cargo still on the prize.
                // Leave it at the upper landing on the carrier's side.
                if(advance[i]>.5f)
                    cargo.Drop(box,new Vector3(i==0 ? -.55f : .55f,0,fight.Gate),180,false);
                else cargo.LeaveOnDeck(box,feet);
                return;
            }
            if(!trip.BackToDeck && feet.y<0 && trip.Goal<Stop.Hatch)
            {
                // Retrace the last safe leg, then climb the same stair lane.
                trip.BackToDeck=true;
                trip.Goal++;
                trip.BestDistance=trip.Stalled=0;
                return;
            }
            // A player can block the entire width of the only hatch. If
            // even the way back is impassable, secure the load topside.
            EndDelivery(i);
            RejoinBoarding(i);
            Watch.Rejoin(i);
        }

        void HaulPrize(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            ref var trip=ref trips[i];
            p.Action=TaskAtSea.Ready;
            var id=CrewWatch.Id(i);
            var box=cargo.Load(id);
            if(box!=null) trip.Returning=true;
            if(trip.Unloading && ShiftFreight(i,ref trip,dt)) return;
            if(!OnJackal && LeaveShelf(i,dt)) return;
            if(fight.Recalling && !trip.Returning)
            {
                if(advance[i]==0)
                {
                    // During a recall every returning file shares the same
                    // two ends of its ramp. A sailor already back aboard
                    // must keep clearing the landing until the last one is in.
                    if(!OnJackal) Watch.ReturnToWatch(i,dt);
                    else GiveWay(i,ref p,dt);
                    return;
                }
                TurnHome(i);
            }
            if(ShiftFreight(i,ref trip,dt)) return;
            // The unladen watch can leave directly from their own part
            // of the prize. Routing everyone past the same hatch would
            // jam the stair with the very last load still below them.
            if(!OnJackal && box==null && advance[i]>0 &&
                (fight.Recalling || trip.Returning && WaitingCargo()==null) &&
                trip.Goal is Stop.Board or Stop.Entry or Stop.Gate)
            {
                if(advance[i]>=1 && GiveWay(i,ref p,dt)) return;
                ChooseExit(i,dt);
                ReturnToRamp(i,dt,false);
                if(advance[i]==0) RejoinBoarding(i);
                return;
            }
            if(fight.Plan?.Merchant==true && passage!=null && advance[i]>=1 && trip.Goal>=Stop.Entry)
            {
                HaulTrade(i,dt,box);
                return;
            }
            if(WaitForLanding(i,dt)) return;
            if(trip.Goal==Stop.Bottom && !trip.Returning && LoadingAcrossStairs(i))
            {
                // A centre case needs space for both the withdrawal and
                // the turn. If we are on the last treads already, make
                // room by retracing this flight in our own lane.
                var rim=Waypoint(i,Stop.Head,0,fight.Side);
                if(!OnJackal && (p.Feet-rim).sqrMagnitude>.08f) WalkTo(i,rim,dt);
                return;
            }
            if(passage!=null && advance[i]>=1 && trip.Goal is Stop.Gate or Stop.Entry)
            {
                var here=crossing.There(p.Feet);
                if(Mathf.Abs(here.y)>.12f)
                {
                    FollowPrize(i,here,fight.Entry,dt);
                    return;
                }
            }
            // When the melee ends at the landing, give a returning captain
            // room to get between the two empty-handed boarding lanes.
            if(fight.Recalling && trip.Goal==Stop.Entry && box==null && GiveWay(i,ref p,dt)) return;
            bool sprint=OnRepairs(i) && box==null;
            if(!OnJackal && trip.Goal<Stop.Board)
            {
                if(box!=null) DeliverFleet(i,box,dt);
                else RejoinBoarding(i);
                return;
            }
            if(trip.Goal==Stop.Board)
            {
                trip.ChangedLane=false;
                // Yield to a laden sailor coming back in the same file.
                // A short retrace along the boards keeps both feet on wood.
                if(!OnJackal && !trip.Returning && advance[i]>0 && advance[i]<1)
                {
                    bool reverse=WaitingCargo()==null || FullParty(i);
                    for(int j=0;j<trips.Length && !reverse;j++)
                        if(j!=i && trips[j].Returning && advance[j]>=advance[i] &&
                            ShareFile(i,j) && cargo.Load(CrewWatch.Id(j))!=null) reverse=true;
                    if(reverse) trip.Returning=true;
                }
                if(OnJackal && box!=null && trip.BlockedByTraffic(advance[i],dt))
                {
                    BlockedDelivery(i,box);
                    return;
                }
                if(!trip.Returning && advance[i]==0 && (WaitingCargo()==null || !OnJackal && FullParty(i)))
                {
                    if(OnJackal) WalkTo(i,new Vector3(1.18f*fight.Side,0,-1.35f-i*.81f),dt);
                    else Watch.ReturnToWatch(i,dt);
                    return;
                }
                Cross(i,trip.Returning ? -dt : dt,sprint);
                if(p.Action==TaskAtSea.Charge) p.Action=TaskAtSea.Walk;
                if(!trip.Returning && advance[i]>=1) trip.Goal=Stop.Entry;
                else if(trip.Returning && advance[i]<=0)
                {
                    Watch.Rejoin(i);
                    if(box!=null) trip.Goal=Stop.Rail;
                    else trip.Returning=false;
                }
                return;
            }
            if(box!=null && trip.Goal<Stop.Board)
            {
                // Finish on the selected berth. The first step into the
                // aisle can still be more than a metre from the shelf.
                if(trip.Goal==Stop.Hatch && !trip.BackToDeck) cargo.ReserveNearest(box,p.Feet);
            }
            // Leave by a clear opening near the hold. The gun alley
            // leading to a porter's old hook may now be full of survivors.
            if(!OnJackal && trip.Goal==Stop.Entry && trip.Returning && gangways.Paths.Length>=4 &&
                trip.Exit==0 && Mathf.Abs(gangways.Target(fight,PathFor(i))-fight.Gate)>2)
            {
                // Use an open ramp on the line of the hatch. Retain the
                // left/right file already chosen while climbing the steps.
                for(int lane=0;lane<gangways.Paths.Length;lane++)
                {
                    if(Mathf.Abs(gangways.Target(fight,lane)-fight.Gate)>.14f) continue;
                    trip.Exit=lane*2+(LaneOffset(i)<0 ? 1 : 2);
                    break;
                }
            }
            int slot=box?.Data.Slot ?? 0;
            var target=Waypoint(i,trip.Goal,slot,trip.AfterCastOff==0 ? fight.Side : trip.AfterCastOff);
            if(trip.Goal==Stop.Shelf && box!=null && slot<PrizeCargo.Shelves)
            {
                target.x=cargo.Shelf.x-OnShelf(box.Small)-SlideLength(box.Small);
                target=ShelfApproach(i,box,target,Vector3.right);
            }
            if(trip.Goal==Stop.Prize)
            {
                // Choose the actual slot before entering the hold. Do not
                // grab the next box from a different column without walking.
                var assigned=cargo.Find(trip.Prize);
                if(assigned==null || assigned.Held || assigned.Data.Place is not (Stowage.Enemy or Stowage.Foreign))
                {
                    assigned=WaitingCargo();
                    trip.Prize=assigned?.Data.Id ?? 0;
                    trip.Settle=0;
                }
                if(assigned!=null && assigned.Data.Place==Stowage.Enemy)
                {
                    var spot=assigned.Data.Feet+Vector3.forward*OnShelf(assigned.Small);
                    spot.y=fight.Hold.Floor;
                    target=crossing.Here(spot);
                }
            }
            // Keep to the prize's outer aisle until level with the chosen bridge.
            if(!OnJackal && trip.Goal is Stop.Entry or Stop.Gate)
            {
                var at=crossing.There(p.Feet);
                var entry=gangways.Entry(fight,PathFor(i));
                bool outward=trip.Goal==Stop.Gate && !trip.Returning && Mathf.Abs(at.z-fight.Gate)>Boarding.HalfWidth;
                if(trip.Returning && Mathf.Abs(at.x-entry.x)<=.12f) trip.InAisle=true;
                bool inward=trip.Goal==Stop.Entry && trip.Returning && !trip.InAisle;
                if(outward || inward)
                {
                    WalkTo(i,crossing.Here(new Vector3(entry.x,0,fight.Gate)),dt);
                    return;
                }
            }
            // Sidestep on the slope when a sailor occupies just one
            // landing. Commit to the new lane until clear of the hatch.
            if(OnJackal && (trip.Goal is Stop.Stair or Stop.Rim or Stop.Hatch) && !trip.ChangedLane &&
                (p.Feet-target).sqrMagnitude<1 && Blocked(id,target,target))
            {
                var other=new Vector3(-target.x,target.y,target.z);
                if(!Blocked(id,other,other))
                {
                    trip.ChangedLane=true;
                    target=other;
                    trip.BestDistance=0;
                }
            }
            if(trip.ToHatch)
            {
                // Once on the bow side of the hatch, aim for the assigned
                // stair lane. The shared centre waypoint blocks the other lane.
                bool nearHatch=p.Feet.y==0 && p.Feet.z>=2.94f && (p.Feet-target).sqrMagnitude<=1.44f;
                if(!nearHatch && Watch.WalkLane(i,target,dt*.79f))
                {
                    if(box!=null && trip.BlockedByTraffic(Vector3.Distance(p.Feet,target),dt)) BlockedDelivery(i,box);
                    return;
                }
                trip.ToHatch=false;
                trip.BestDistance=trip.Stalled=0;
            }
            if(OnJackal && box!=null && trip.BlockedByTraffic(Vector3.Distance(p.Feet,target),dt))
            {
                BlockedDelivery(i,box);
                return;
            }
            float pace=box==null ? 1 : .79f;
            if(OnJackal && trip.Goal is Stop.Stair or Stop.Rim && Mathf.Abs(p.Feet.y-target.y)>.012f)
            {
                // This route advances in 3D instead of using DeckLayout.Step.
                // Account for the steep climb and the extra handhold needed
                // for a load. Only the span between the two lips slows down.
                pace=(box==null ? 1.424f : 1.176f)/3.35f;
                sprint=false;
            }
            if(WalkTo(i,target,dt*pace,sprint)) return;
            if(trip.Goal==Stop.Prize)
            {
                box=cargo.Find(trip.Prize);
                bool fromRack=box?.Data.Place==Stowage.Enemy;
                if(fromRack && Blocked(id,p.Feet,p.Feet+crossing.Here(Vector3.forward*SlideLength(box.Small))-crossing.Here(Vector3.zero))) return;
                if(box!=null && !box.Held && FaceCargo(ref p,crossing.Here(box.Data.Feet),ref trip,dt)) return;
                if(box!=null && !box.Held && cargo.Take(box,id,Landing(i),Outward(box,p.Facing)))
                {
                    p.Facing=Bearing(crossing.Here(box.Data.Feet)-p.Feet);
                    if(fromRack) WorkShelf(i,false,box.Small);
                    else trip.Pause=box.Small ? .58f : .68f;
                }
                trip.Prize=0;
                trip.Returning=true;
                trip.Goal=Stop.Bottom;
            }
            else if(trip.BackToDeck && box!=null)
            {
                if(trip.Goal==Stop.Hatch)
                {
                    cargo.LeaveOnDeck(box,p.Feet);
                    FinishStowing(i,box,true);
                }
                else trip.Goal++;
            }
            else if(trip.Goal==Stop.Shelf)
            {
                if(box==null)
                {
                    RejoinBoarding(i);
                    Watch.Rejoin(i);
                    return;
                }
                if(slot<PrizeCargo.Shelves && Blocked(id,p.Feet,p.Feet+Vector3.right*SlideLength(box.Small))) return;
                if(FaceCargo(ref p,cargo.Berth(slot),ref trip,dt)) return;
                cargo.Stow(box);
                FinishStowing(i,box,slot>=PrizeCargo.Shelves);
            }
            else if(trip.Goal==Stop.Hatch && slot>=PrizeCargo.Shelves && trip.Returning) trip.Goal=Stop.Shelf;
            else if(trip.Goal==Stop.Hatch && !trip.Returning && trip.AfterCastOff!=0) StopDelivery(i);
            else if(trip.Returning) trip.Goal--;
            else trip.Goal++;
        }
    }
}
