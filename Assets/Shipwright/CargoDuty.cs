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
            internal bool NearPickup,ToHatch,BackToDeck,ChangedLane;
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
        void WorkShelf(int i,bool unloading,bool small)
        {
            ref var trip=ref trips[i];
            ref var p=ref Watch.Poses[i];
            trip.Pause=ShelfSeconds;
            trip.SlideTime=0;
            trip.Unloading=unloading;
            var from=unloading ? p.Feet : crossing.There(p.Feet);
            trip.From=from;
            trip.To=from+(unloading ? Vector3.right : Vector3.forward)*SlideLength(small);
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

        Parcel WaitingCargo()
        {
            if(fight.Recalling || cargo.Space()<0 || cargo.DeckLoad()!=null) return null;
            foreach(var box in cargo.Items)
                if(box.Data.Place==Stowage.Enemy || box.Data.Place==Stowage.Foreign &&
                    Reachable(box,crossing.Here(fight.Hold.Landing),crossing)) return box;
            return null;
        }

        bool NeededBelow(int i) => Hull.Inflow>0 || Hull.Water>0 && Watch.AssignedToRepairs(i);

        // A porter can pull a case out of the opposite column. Do not send
        // the next pair of boots down the same .7 m stair until there is a
        // clear lane back out. The bridge and both aisles remain in use.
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
            if(cargo.Load(CrewWatch.Id(i))!=null) return false;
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
            if(!cargo.Take(box,CrewWatch.Id(i),hand.Feet)) return false;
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
            if(box.Data.Slot>=PrizeCargo.Shelves ||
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

        void DeliverFleet(int i,Parcel box,float dt)
        {
            int slot=box.Data.Slot;
            var target=cargo.Berth(slot);
            bool down=slot<PrizeCargo.Shelves;
            if(down) target=new Vector3(cargo.Shelf.x-.72f,cargo.Shelf.y,target.z);
            if(Watch.Travel(i,target,dt*.55f)) return;
            ref var hand=ref Watch.Poses[i];
            if((hand.Feet-target).sqrMagnitude>.9f || down && !cargo.NearShelf(hand.Feet))
                cargo.LeaveOnDeck(box,hand.Feet);
            else cargo.Stow(box);
            hand.Facing=Bearing(box.Data.Feet-hand.Feet);
            RejoinBoarding(i);
            Watch.Rejoin(i);
            trips[i].Pause=.45f;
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
            if(fight.Recalling && !trip.Returning)
            {
                if(advance[i]==0)
                {
                    // During a recall every returning file shares the same
                    // two ends of its ramp. A sailor already back aboard
                    // must keep clearing the landing until the last one is in.
                    if(!OnJackal) Watch.Travel(i,Watch.Home(i),dt,muster:true);
                    else GiveWay(i,ref p,dt);
                    return;
                }
                TurnHome(i);
            }
            if(ShiftFreight(i,ref trip,dt)) return;
            if(!OnJackal && fight.Recalling && box==null && advance[i]>0 &&
                trip.Goal is Stop.Board or Stop.Entry or Stop.Gate)
            {
                if(advance[i]>=1 && GiveWay(i,ref p,dt)) return;
                ChooseExit(i,dt);
                ReturnToRamp(i,dt,false);
                if(advance[i]==0) RejoinBoarding(i);
                return;
            }
            if(trip.Goal==Stop.Bottom && !trip.Returning && LoadingAcrossStairs(i)) return;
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
                if(box!=null && trip.BlockedByTraffic(advance[i],dt))
                {
                    BlockedDelivery(i,box);
                    return;
                }
                if(!trip.Returning && advance[i]==0 && WaitingCargo()==null)
                {
                    if(OnJackal) WalkTo(i,new Vector3(1.18f*fight.Side,0,-1.35f-i*.81f),dt);
                    else Watch.Travel(i,Watch.Home(i),dt,muster:true);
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
            int slot=box?.Data.Slot ?? 0;
            var target=Waypoint(i,trip.Goal,slot,trip.AfterCastOff==0 ? fight.Side : trip.AfterCastOff);
            if(trip.Goal==Stop.Shelf && box!=null && slot<PrizeCargo.Shelves)
                target.x=cargo.Shelf.x-OnShelf(box.Small)-SlideLength(box.Small);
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
                bool inward=trip.Goal==Stop.Entry && trip.Returning && Mathf.Abs(at.x-entry.x)>.12f;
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
                if(Watch.WalkLane(i,target,dt*.79f))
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
            if(WalkTo(i,target,dt*(box==null ? 1 : .79f),sprint)) return;
            if(trip.Goal==Stop.Prize)
            {
                box=cargo.Find(trip.Prize);
                bool fromRack=box?.Data.Place==Stowage.Enemy;
                if(fromRack && Blocked(id,p.Feet,p.Feet+crossing.Here(Vector3.forward*SlideLength(box.Small))-crossing.Here(Vector3.zero))) return;
                if(box!=null && !box.Held && FaceCargo(ref p,crossing.Here(box.Data.Feet),ref trip,dt)) return;
                if(box!=null && !box.Held && cargo.Take(box,id,Landing(i)))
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
