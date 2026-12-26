using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Phase = PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string GrappleMessage="deck.grapple";
        Boarding fight;
        BoardingDeck crossing;
        Vector2 startPosition;
        float startHeading;
        readonly float[] advance=new float[Crew.Capacity];
        readonly float[] nextCut=new float[Crew.Capacity];
        float[] thrust,fire;
        Vector3[] volleyAim;
        int workers;
        internal Boarding ActionAboard => fight;
        internal int InRangeSide => Playing && !BoardingActive && !Hull.Lost &&
            Boarding.Find(sailing.Ship,Range,out var choice) ? choice.Side : 0;
        internal Vector3 Caster(int slot,Vector3 fallback)
        {
            for(int i=0;i<Crew.Capacity;i++)
                if((Watch.Poses[i].Action==TaskAtSea.Cast || Watch.Poses[i].Action==TaskAtSea.Haul) &&
                    displayHands.Body(i)!=null &&
                    (Watch.Poses[i].Feet-fight.Station(slot)).sqrMagnitude<.1f)
                    return displayHands.Body(i).ThrowHand;
            return fallback;
        }
        internal bool BoardingActive => fight.Active;
        internal bool AwaitingResult => fight.Active && fight.Stage!=Phase.Victory;
        internal bool SaveShip { get; private set; }

        // Cast-off is a separate command, so a second order from another
        // player can never release a line or start a second attack.
        void OrderGrapple()
        {
            if(fight.Recalling) return;
            bool release=fight.Stage==Phase.Victory;
            if(solo) ApplyGrapple(LocalId,release);
            else if(network.IsConnectedClient)
            {
                using var packet=new FastBufferWriter(1,Allocator.Temp);
                packet.WriteValueSafe(release);
                network.CustomMessagingManager.SendNamedMessage(GrappleMessage,NetworkManager.ServerClientId,
                    packet,NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveGrapple(ulong id,FastBufferReader reader)
        {
            if(!network.IsServer || !reader.TryBeginRead(1)) return;
            reader.ReadValueSafe(out bool release);
            ApplyGrapple(id,release);
        }

        int AvailableHands()
        {
            int mask=0;
            for(int i=0;i<Crew.Capacity;i++)
                if(Watch.Poses[i].Recruit!=0 && !Watch.Poses[i].Health.Dead) mask|=1<<i;
            return mask;
        }

        bool ApplyGrapple(ulong id,bool release)
        {
            if(!crew.TryGetValue(id,out var sailor) || sailor.Health.Disabled || Hull.Lost ||
                Battery.Held(id)>=0) return false;
            if(release)
            {
                if(fight.Stage!=Phase.Victory || fight.Recalling ||
                    (crew.ContainsKey(fight.Captain) && id!=fight.Captain)) return false;
                fight.Recalling=true;
                if(EveryoneAboard()) CastOff();
                return true;
            }
            if(fight.Active || !Boarding.Find(sailing.Ship,Range,out var choice)) return false;
            workers=AvailableHands();
            if(workers==0)
            {
                var feet=sailor.Pose.Feet;
                bool NearChain(int i) => (feet-choice.Station(i)).sqrMagnitude<=1.55f*1.55f;
                if(feet.y<0 || (!NearChain(0) && !NearChain(1))) return false;
            }
            for(int i=0;i<Crew.Capacity;i++) StopDelivery(i);
            fight=choice;
            fight.Captain=id;
            fight.Begin(Phase.Muster);
            ref var brig=ref Range.Brigs[fight.Ship];
            brig.Boarded=true;
            brig.Speed=brig.TurnRate=0;
            brig.SampleTime=sailing.Ship.Seconds;
            ref var ship=ref sailing.Ship;
            startPosition=ship.Position;
            startHeading=ship.Heading;
            ship.Setting=0;
            ship.Speed=ship.Wheel=ship.TurnRate=0;
            ship.Slide=default;
            foreach(var entry in crew)
            {
                if(entry.Key==ship.Pilot && !Blocked(entry.Key,entry.Value.BeforeHelm,entry.Value.BeforeHelm))
                    entry.Value.Pose.Feet=entry.Value.BeforeHelm;
                ReleaseSailor(entry.Key,entry.Value);
            }
            Watch.Stop(Battery,Hull);
            System.Array.Clear(advance,0,advance.Length);
            System.Array.Clear(nextCut,0,nextCut.Length);
            var guards=Range.Watch[fight.Ship];
            thrust=new float[guards.Length];
            fire=new float[guards.Length];
            volleyAim=new Vector3[guards.Length];
            for(int i=0;i<guards.Length;i++)
            {
                guards[i].Gun=-1;
                guards[i].Action=TaskAtSea.Ready;
                guards[i].Reaction=default;
                fire[i]=ship.Seconds+1.2f+i*.14f;
            }
            SaveShip=false;
            invasion=0;
            return true;
        }

        void Tow(float dt)
        {
            ref var ship=ref sailing.Ship;
            ship.Canvas=Mathf.MoveTowards(ship.Canvas,0,dt/Sailing.SetSailSeconds);
            if(fight.Stage==Phase.Haul)
            {
                fight.Alongside(Range.Brigs[fight.Ship],out var centre,out var heading);
                float ratio=Mathf.SmoothStep(0,1,fight.Progress);
                ship.Position=Vector2.Lerp(startPosition,centre,ratio);
                ship.Heading=Mathf.LerpAngle(startHeading,heading,ratio);
            }
            Ocean.Step(ref ship,dt,Hull.Water/HullDamage.Capacity,Hull.Heel);
        }

        void UpdateCrossing()
        {
            ref var b=ref Range.Brigs[fight.Ship];
            if(!b.Afloat(AuthorityFrame.Time) || crew.Count==0)
            {
                CastOff();
                return;
            }
            var prior=crossing;
            crossing=new BoardingDeck(fight,AuthorityFrame,b);
            if(prior.Fight.Bridged)
            {
                foreach(var sailor in crew.Values)
                    sailor.Pose.Feet=crossing.Carry(prior,sailor.Pose.Feet);
                for(int i=0;i<Crew.Capacity;i++)
                    Watch.Poses[i].Feet=crossing.Carry(prior,Watch.Poses[i].Feet);
            }
            bool urgent=Hull.Inflow>0 || SaveShip && Hull.Water>0;
            if(urgent!=SaveShip)
            {
                SaveShip=urgent;
                for(int i=0;i<Crew.Capacity;i++)
                    if(advance[i]==0) Watch.Rejoin(i);
            }
            workers=AvailableHands();
        }

        // The moving plank and the steps must be clear before the board comes
        // in. Players walk back under their own control. A fallen sailor can
        // respawn aboard normally during victory, and disconnects leave crew.
        bool EveryoneAboard()
        {
            foreach(var sailor in crew.Values)
                if(crossing.Away(sailor.Pose.Feet)) return false;
            for(int i=0;i<Crew.Capacity;i++)
                if(Watch.Poses[i].Recruit!=0 && (advance[i]>0 || crossing.Away(Watch.Poses[i].Feet))) return false;
            return true;
        }

        void CastOff()
        {
            if(fight.Stage==Phase.Victory) FinishCargo();
            Range.Brigs[fight.Ship].Boarded=false;
            if(Range.Brigs[fight.Ship].Afloat(AuthorityFrame.Time)) Range.StandDownBoarders(fight.Ship);
            foreach(var entry in crew)
            {
                var sailor=entry.Value;
                if(crossing.Away(sailor.Pose.Feet))
                    sailor.Pose.Feet=FreeSpawn(entry.Key,DeckLayout.Spawn(entry.Key));
                sailor.Motion.Crossing=default;
            }
            for(int i=0;i<Crew.Capacity;i++)
            {
                ref var hand=ref Watch.Poses[i];
                if(hand.Recruit==0) continue;
                // Leave the strip of deck beside the steps clear while the
                // plank is coming back aboard.
                if(trips[i].AfterCastOff==0 && (advance[i]>0 || crossing.Away(hand.Feet)))
                    hand.Feet=Watch.Home(i);
                hand.Action=TaskAtSea.Ready;
                Watch.Rejoin(i);
            }
            Watch.Stop(Battery,Hull);
            fight=default;
            crossing=default;
            SaveShip=false;
        }

        int AssignedPost(int i) => workers==3 ? i : fight.Caught==1 ? 1 : 0;

        void StepBoarding(float dt)
        {
            var guards=Range.Watch[fight.Ship];
            if(!fight.Finished)
            {
                Defend(dt);
                bool pirates=AvailableHands()!=0, british=false;
                foreach(var sailor in crew.Values) pirates|=!sailor.Health.Dead;
                foreach(var hand in guards) british|=!hand.Health.Dead;
                // A finishing pistol shot during the haul still lets the
                // hands secure both lines and land the plank before celebrating.
                if(!pirates || !british && fight.Bridged)
                {
                    if(!british && !pirates) { CastOff(); return; }
                    fight.Begin(pirates ? Phase.Victory : Phase.Defeat,Boarding.CheerSeconds);
                    if(pirates) BeginCargo();
                    else
                        for(int i=0;i<guards.Length;i++)
                            if(!guards[i].Health.Dead) guards[i].Action=TaskAtSea.Cheer;
                    return;
                }
            }
            if(fight.Finished)
            {
                fight.Clock+=dt;
                if(fight.Stage==Phase.Defeat && fight.Progress>=1 || fight.Recalling && EveryoneAboard()) CastOff();
                return;
            }
            if(fight.Bridged) { fight.Clock+=dt; return; }
            if(SaveShip && workers!=0) return;
            // A captain working alone triggers both lines at the selected rack.
            // One hire works the two racks in turn. Two can throw in parallel.
            bool ready=true;
            for(int i=0;i<Crew.Capacity;i++)
            {
                if((workers & (1<<i))==0) continue;
                ref var p=ref Watch.Poses[i];
                if(p.Health.Disabled || (p.Feet-fight.WorkPosition(AssignedPost(i))).sqrMagnitude>.025f)
                    ready=false;
            }
            if(!ready && fight.Stage!=Phase.Cast) return;
            fight.Clock+=dt;
            if(fight.Stage==Phase.Muster && fight.Clock>=.32f)
            {
                fight.Casting=workers==1 || workers==2 ? (fight.Caught==1 ? 2 : 1) : 3;
                fight.Begin(Phase.Cast,Boarding.CastSeconds);
            }
            else if(fight.Stage==Phase.Cast && fight.Progress>=1)
            {
                fight.Caught|=fight.Casting;
                fight.Casting=0;
                if(fight.Caught!=3) { fight.Begin(Phase.Muster); return; }
                fight.Alongside(Range.Brigs[fight.Ship],out var end,out _);
                fight.Begin(Phase.Haul,Mathf.Clamp((startPosition-end).magnitude/1.65f,2.5f,8));
            }
            else if(fight.Stage==Phase.Haul && fight.Progress>=1)
            {
                Tow(0);
                fight.Begin(Phase.Lay,Boarding.PlankSeconds);
            }
            else if(fight.Stage==Phase.Lay && fight.Progress>=1)
            {
                fight.Bridged=true;
                fight.Begin(Phase.Storm);
            }
        }

        internal bool HomeForRepair(int i,float dt)
        {
            if(fight.Stage==Phase.Victory) return RecallPorter(i,dt);
            if(advance[i]<=0) return true;
            ref var p=ref Watch.Poses[i];
            if(advance[i]>=1 && WalkTo(ref p,crossing.Here(fight.Entry),dt)) return false;
            Cross(i,-dt);
            if(advance[i]==0) Watch.Rejoin(i);
            return false;
        }

        static float Bearing(Vector3 d) => Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;

        static bool WalkTo(ref WatchPose p,Vector3 goal,float dt)
        {
            Vector3 d=goal-p.Feet;
            if(d.sqrMagnitude<.0025f) return false;
            p.Action=TaskAtSea.Walk;
            p.Facing=Bearing(d);
            p.Feet=Vector3.MoveTowards(p.Feet,goal,dt*3.35f);
            return true;
        }

        internal void BoardingDuty(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            if(fight.Stage==Phase.Victory)
            {
                if(!fight.Recalling && fight.Clock<Boarding.CheerSeconds) p.Action=TaskAtSea.Cheer;
                else HaulPrize(i,dt);
                return;
            }
            int post=AssignedPost(i);
            if(fight.Bridged)
            {
                if(advance[i]>=1) Attack(i,dt);
                else if(i==0 || workers!=3 || fight.Clock>.62f) Cross(i,dt);
                return;
            }
            var work=fight.WorkPosition(post);
            var goal=work;
            const float aft=Boarding.Lane-Boarding.HalfWidth, fore=Boarding.Lane+Boarding.HalfWidth;
            // Pass abaft the mast and inside the guns before turning to the rail.
            if(p.Feet.x*fight.Side<.94f)
            {
                float side=p.Feet.x<0 ? -1 : 1;
                if(p.Feet.z>3.31f || p.Feet.z< -3.6f)
                    goal=new Vector3(.44f*side,0,p.Feet.z>0 ? 3.19f : -3.33f);
                else if(p.Feet.z>-.83f && p.Feet.x*fight.Side<0)
                    goal=new Vector3(1.19f*side,0,Mathf.Abs(p.Feet.x)<.88f ? p.Feet.z : -1.1f);
                else if(p.Feet.z>-.83f && p.Feet.x*fight.Side>=0)
                    goal=new Vector3(fight.Side*1.18f,0,p.Feet.z);
                else goal=new Vector3(fight.Side*1.18f,0,Mathf.Clamp(p.Feet.z,-3.3f,-1.05f));
            }
            // Pass inboard of the fitted steps when changing racks or going
            // to pick up the plank. Leave both hands on it during the carry.
            else if(goal.z<aft && p.Feet.z>=aft || goal.z>fore && p.Feet.z<=fore)
            {
                goal.x=1.14f*fight.Side;
                if(p.Feet.x*fight.Side>1.3f) goal.z=p.Feet.z;
            }
            if(fight.Stage==Phase.Lay && (p.Feet-work).sqrMagnitude<.025f)
                p.Feet=work;
            else if(WalkTo(ref p,goal,dt))
            {
                p.Feet.y=fight.Footing(p.Feet.x,p.Feet.z);
                return;
            }
            p.Facing=90*fight.Side;
            p.ActionStart=AuthorityFrame.Time-fight.Clock;
            p.Action=fight.Stage switch {
                Phase.Cast=>TaskAtSea.Cast, Phase.Haul=>TaskAtSea.Haul,
                Phase.Lay=>TaskAtSea.Plank, _=>TaskAtSea.Ready };
        }

        void Cross(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            var prev=p.Feet;
            var start=new Vector3(1.51f*fight.Side,0,Boarding.Lane);
            if(advance[i]==0 && WalkTo(ref p,start,dt)) return;
            float t=advance[i]=Mathf.Clamp01(advance[i]+dt/2.15f);
            var end=crossing.Here(fight.Entry+Vector3.forward*(i==0 ? -.38f : .38f));
            p.Feet=t<.22f ? Vector3.Lerp(start,fight.Near,t/.22f) :
                t<.74f ? crossing.Plank((t-.22f)/.52f) : Vector3.Lerp(crossing.End,end,(t-.74f)/.26f);
            p.Feet.z+=(i==0 ? -.17f : .17f)*Mathf.Sin(t*Mathf.PI);
            p.Facing=Bearing(p.Feet-prev);
            p.Action=TaskAtSea.Charge;
        }
    }
}
