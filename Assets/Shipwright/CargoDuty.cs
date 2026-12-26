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
            internal bool Returning,Overflow;
            internal float Pause;
            internal int AfterCastOff,Pickup;
            internal bool NearPickup,ToHatch;
        }
        readonly Trip[] trips=new Trip[Crew.Capacity];

        void BeginCargo()
        {
            cargo.Board(fight.Ship,Range.Brigs[fight.Ship].Generation);
            for(int i=0;i<trips.Length;i++)
            {
                trips[i]=new Trip { Goal=advance[i]>=1 ? Stop.Gate : Stop.Board, Pause=i*.66f };
                if(advance[i]==0) Watch.Rejoin(i);
            }
        }

        Parcel WaitingCargo()
        {
            if(fight.Recalling || cargo.Space()<0 || cargo.DeckLoad()!=null) return null;
            foreach(var box in cargo.Items)
                if(box.Data.Place==Stowage.Enemy || box.Data.Place==Stowage.Foreign &&
                    Reachable(box,crossing.Here(new PrizeHold(fight.Tier).Landing),crossing)) return box;
            return null;
        }

        // One hand approaches at a time. The box stays available to players
        // until the hand actually lifts it and reserves the free shelf.
        internal bool FetchDeckLoad(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(trip.AfterCastOff!=0 || Hull.Lost || Hull.Inflow>0 ||
                fight.Active && (fight.Stage!=Boarding.Phase.Victory || fight.Recalling || SaveShip ||
                    fight.Clock<Boarding.CheerSeconds || advance[i]!=0 || trip.Goal!=Stop.Board))
            {
                trip.Pickup=0;
                return false;
            }
            if(trips[1-i].Pickup!=0) return false;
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
            }
            ref var hand=ref Watch.Poses[i];
            var goal=box.Data.Feet;
            if(!trip.NearPickup)
            {
                if(Watch.WalkLane(i,goal,dt)) return true;
                trip.NearPickup=true;
            }
            if((goal-hand.Feet).sqrMagnitude>.65f*.65f)
            {
                WalkTo(i,goal,dt);
                return true;
            }
            hand.Facing=Bearing(goal-hand.Feet);
            trip.Pickup=0;
            if(!cargo.Take(box,CrewWatch.Id(i))) return false;
            Watch.Rejoin(i);
            trip=new Trip { Goal=Stop.Hatch,Returning=true,ToHatch=true,Pause=.36f,
                AfterCastOff=fight.Active ? 0 : 1 };
            return true;
        }

        Vector3 Waypoint(int i,Stop stop,int slot,float side)
        {
            var hold=new PrizeHold(fight.Tier);
            float floor=DeckLayout.Hold;
            // Keep the same side of each stair on the return journey so
            // a loaded hand can pass a second hand coming the other way.
            float lane=LaneOffset(i);
            var stair=Vector3.right*(lane*side);
            switch(stop)
            {
                case Stop.Shelf:
                    var p=PrizeCargo.Stowed(slot);
                    return slot<PrizeCargo.Shelves ? new Vector3(.40f,floor,p.z) : new Vector3(.36f*Mathf.Sign(p.x),0,p.z);
                case Stop.Aisle: return new Vector3(.38f,floor,-1.14f);
                case Stop.Mast: return new Vector3(.94f,floor,-.77f);
                case Stop.Foot: return new Vector3(.94f,floor,1.16f);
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
            ref var p=ref Watch.Poses[i];
            if(advance[i]==0)
            {
                SetDown(cargo.Load(CrewWatch.Id(i)),p.Feet,p.Facing);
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

        void StopDelivery(int i)
        {
            if(trips[i].AfterCastOff==0) return;
            var p=Watch.Poses[i];
            SetDown(cargo.Load(CrewWatch.Id(i)),p.Feet,p.Facing);
            trips[i].AfterCastOff=0;
            Watch.Rejoin(i);
        }

        internal bool FinishDelivery(int i,float dt)
        {
            ref var trip=ref trips[i];
            if(trip.AfterCastOff==0) return false;
            if(Hull.Inflow>0 || trip.Goal==Stop.Board)
            {
                StopDelivery(i);
                return false;
            }
            HaulPrize(i,dt);
            return true;
        }

        internal bool OnCargoRoute(int i) => fight.Stage==Boarding.Phase.Victory && trips[i].Goal<Stop.Board;

        void HaulPrize(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            ref var trip=ref trips[i];
            p.Action=TaskAtSea.Ready;
            if(fight.Recalling && !trip.Returning)
            {
                if(advance[i]==0) return;
                TurnHome(i);
            }
            if(trip.Pause>0) { trip.Pause-=dt; return; }
            var id=CrewWatch.Id(i);
            var box=cargo.Load(id);
            if(trip.Goal==Stop.Board)
            {
                if(!trip.Returning && advance[i]==0 && WaitingCargo()==null)
                {
                    WalkTo(i,new Vector3(1.18f*fight.Side,0,-1.35f-i*.81f),dt);
                    return;
                }
                Cross(i,trip.Returning ? -dt : dt);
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
            int slot=box?.Data.Slot ?? 0;
            var target=Waypoint(i,trip.Goal,slot,trip.AfterCastOff==0 ? fight.Side : trip.AfterCastOff);
            // After delivery, rejoin the central walking lane before turning
            // towards the next job. Leave the approach to the bow guns free.
            if(trip.Goal==Stop.Hatch && !trip.Returning && trip.AfterCastOff!=0) target.x=0;
            if(trip.ToHatch)
            {
                if(Watch.WalkLane(i,target,dt*.79f)) return;
                trip.ToHatch=false;
            }
            if(WalkTo(i,target,dt*(box==null ? 1 : .79f))) return;
            if(trip.Goal==Stop.Prize)
            {
                box=WaitingCargo();
                if(box!=null && cargo.Take(box,id))
                {
                    p.Facing=Bearing(crossing.Here(box.Data.Feet)-p.Feet);
                    trip.Pause=.36f;
                    trip.Overflow=box.Data.Slot>=PrizeCargo.Shelves;
                }
                trip.Returning=true;
                trip.Goal=Stop.Bottom;
            }
            else if(trip.Goal==Stop.Shelf)
            {
                if(box!=null)
                {
                    p.Facing=Bearing(PrizeCargo.Stowed(slot)-p.Feet);
                    cargo.Stow(box);
                    trip.Pause=.38f;
                }
                trip.Goal=trip.Overflow ? Stop.Hatch : Stop.Aisle;
                trip.Returning=false;
            }
            else if(trip.Goal==Stop.Hatch && trip.Overflow && trip.Returning) trip.Goal=Stop.Shelf;
            else if(trip.Goal==Stop.Hatch && !trip.Returning && trip.AfterCastOff!=0) StopDelivery(i);
            else if(trip.Returning) trip.Goal--;
            else trip.Goal++;
        }
    }
}
