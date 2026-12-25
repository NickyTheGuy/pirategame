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
        PirateModel firstPerson;
        Mesh boardingArms;
        internal Boarding ActionAboard => fight;
        internal int InRangeSide => Playing && !BoardingActive && !Hull.Lost &&
            Boarding.Find(sailing.Ship,Range,out var choice) ? choice.Side : 0;
        internal bool WorkingCaptain(ulong id) => fight.Active && !fight.Bridged && !fight.Finished &&
            id==fight.Captain && AvailableHands()==0;

        internal PirateModel Caster(int slot)
        {
            if(WorkingCaptain(fight.Captain) && crew.TryGetValue(fight.Captain,out var captain) &&
                !captain.Health.Disabled && (captain.Pose.Feet-fight.Station(slot)).sqrMagnitude<.01f)
                return fight.Captain==LocalId ? firstPerson : captain.Figure?.Rig;
            for(int i=0;i<Crew.Capacity;i++)
                if((Watch.Poses[i].Action==TaskAtSea.Cast || Watch.Poses[i].Action==TaskAtSea.Haul) &&
                    displayHands.Body(i)!=null &&
                    (Watch.Poses[i].Feet-fight.Station(slot)).sqrMagnitude<.1f)
                    return displayHands.Body(i);
            return null;
        }
        internal bool BoardingActive => fight.Active;
        internal bool AwaitingResult => fight.Active && fight.Stage!=Phase.Victory;
        internal bool SaveShip { get; private set; }

        // Cast-off is a separate command, so a second order from another
        // player can never release a line or start a second attack.
        void OrderGrapple()
        {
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
                if(fight.Stage!=Phase.Victory ||
                    (crew.ContainsKey(fight.Captain) && id!=fight.Captain)) return false;
                CastOff();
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

        void CastOff()
        {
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
                if(advance[i]>0 || crossing.Away(hand.Feet))
                    hand.Feet=Watch.Home(i);
                hand.Action=TaskAtSea.Ready;
                Watch.Rejoin(i);
            }
            Watch.Stop(Battery,Hull);
            fight=default;
            crossing=default;
            SaveShip=false;
        }

        int AssignedPost(int i) => workers==3 ? i : fight.Caught is 1 or 3 ? 1 : 0;

        int CaptainPost(Vector3 feet) => fight.Caught switch {
            1=>1, 2=>0, _=>feet.z>Boarding.Lane ? 1 : 0 };

        TaskAtSea WorkAction => fight.Stage switch {
            Phase.Cast=>TaskAtSea.Cast, Phase.Haul=>TaskAtSea.Haul,
            Phase.Lay=>TaskAtSea.Plank, _=>TaskAtSea.Ready };

        // Only an unassisted order at a rack takes the captain's hands. Use the
        // same passage inside the steps as a hire, including on the return trip.
        bool GuideCaptain(Sailor sailor,float dt)
        {
            ref var pose=ref sailor.Pose;
            var work=fight.CaptainPosition(CaptainPost(pose.Feet));
            var goal=Approach(pose.Feet,work);
            if(fight.Stage==Phase.Lay && fight.Clock==0 && pose.Feet.z<Boarding.Lane-Boarding.HalfWidth)
            {
                // Cross between the mast foot and the stowed plank, then
                // turn around the short end opposite the boarding rail.
                const float aisle=-.85f;
                if(pose.Feet.z>aisle+.06f) goal=new Vector3(1.1f*fight.Side,0,aisle);
                else if((pose.Feet.x-work.x)*fight.Side>.045f) goal=new Vector3(work.x,0,aisle);
                else goal=work;
            }
            bool atWork=(pose.Feet-work).sqrMagnitude<.025f;
            pose.Yaw=atWork ? 90*fight.Side : Bearing(goal-pose.Feet);
            pose.Feet=atWork ? work : Vector3.MoveTowards(pose.Feet,goal,dt*2.64f);
            pose.Feet.y=fight.Footing(pose.Feet.x,pose.Feet.z);
            sailor.Motion=new DeckLayout.Motion { Blocked=sailor.Motion.Blocked, Crossing=crossing };
            sailor.Input.Move=Vector2.zero;
            sailor.Input.Buttons=0;
            return atWork;
        }

        // Stay on the actual deck route. Lead the hands to the next fitting,
        // track the cast, then finish facing along the bridge for the rush.
        Vector3 CaptainView(Vector3 feet)
        {
            float age=fight.Clock;
            float height=EyeHeight,back=.08f,ahead=0;
            float yaw=90*fight.Side, tilt=34;
            var work=fight.CaptainPosition(CaptainPost(feet));
            float pan=Mathf.Clamp((work.z-feet.z)*38,-68,68);
            yaw-=fight.Side*pan;
            if(fight.Stage==Phase.Cast)
            {
                float draw=Mathf.SmoothStep(0,1,(age-Boarding.Pickup)/.61f);
                float follow=Mathf.SmoothStep(0,1,(age-Boarding.Windup)/Boarding.Flight);
                tilt=41-49*draw+17*follow;
                yaw+=21*draw*(1-follow)*Mathf.SmoothStep(1,0,(age-.86f)/.4f);
                height-=.07f*(1-draw);
            }
            else if(fight.Stage==Phase.Haul)
            {
                float pull=Boarding.Heave(age);
                tilt=28+7*pull;
                back=.16f+.10f*pull;
                height-=.09f+.05f*pull;
            }
            else if(fight.Stage==Phase.Lay)
            {
                var lift=new Boarding.Lift(fight.LiftAge,true);
                // Follow the near cleat around the mast, look past the
                // upright timber on the sidestep, then sight along the bridge.
                float angle=Mathf.Atan2(-Boarding.EndCleat*Boarding.Length-feet.x*fight.Side,
                    Boarding.StowZ-feet.z)*Mathf.Rad2Deg;
                float glance=lift.Upright;
                yaw=fight.Side*(age==0 ? angle : 90-55*glance);
                tilt=47+15*lift.Grip-23*lift.Raise-10*lift.Push+7*lift.Throw;
                back=.10f;
                ahead=.23f*glance;
                height-=.69f*lift.Grip+.08f*lift.Dip;
            }
            float blend=1-Mathf.Exp(-12*Time.deltaTime);
            command.Yaw=Mathf.Repeat(command.Yaw+Mathf.Clamp(Mathf.DeltaAngle(command.Yaw,yaw)*blend,
                -195*Time.deltaTime,195*Time.deltaTime),360);
            pitch=Mathf.Lerp(pitch,tilt,blend);
            return new Vector3(-fight.Side*back,height,ahead);
        }

        void ShowCaptain(ulong id,Sailor sailor)
        {
            bool local=id==LocalId;
            if(!WorkingCaptain(id) || sailor.Health.Disabled)
            {
                if(local && firstPerson!=null) firstPerson.Root.gameObject.SetActive(false);
                return;
            }
            if(local && firstPerson==null)
            {
                firstPerson=new PirateModel(PirateModel.Player,transform);
                boardingArms=firstPerson.FirstPersonArms();
            }
            var model=local ? firstPerson : sailor.Figure?.Rig;
            if(model==null) return;
            var feet=sailor.Pose.Feet;
            bool moving=(feet-fight.CaptainPosition(CaptainPost(feet))).sqrMagnitude>.025f;
            var facing=Quaternion.Euler(0,moving && local ? command.Yaw : 90*fight.Side,0);
            var stride=feet-model.Root.position;
            if(local)
            {
                model.Root.gameObject.SetActive(true);
                model.Root.SetPositionAndRotation(feet,facing);
            }
            else if(moving) return;
            else sailor.Model.SetPositionAndRotation(feet,facing);
            if(moving) model.MovePlayer(stride,false);
            else model.Pose(WorkAction,Sea.Time,Time.deltaTime,
                actionStart:Sea.Time-(fight.Stage==Phase.Lay ? fight.LiftAge : fight.Clock));
            if(local) model.FrameSleeves(eyes.transform);
        }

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
                    if(!pirates)
                        for(int i=0;i<guards.Length;i++)
                            if(!guards[i].Health.Dead) guards[i].Action=TaskAtSea.Cheer;
                    return;
                }
            }
            if(fight.Finished)
            {
                fight.Clock+=dt;
                if(fight.Stage==Phase.Defeat && fight.Progress>=1) CastOff();
                return;
            }
            if(fight.Bridged) { fight.Clock+=dt; return; }
            if(SaveShip && workers!=0) return;
            // A single worker must visit each rack. Never complete an
            // unassisted order on behalf of a disconnected captain.
            bool ready=true;
            int cast=workers==3 ? 3 : 1<<AssignedPost(0);
            if(workers==0)
            {
                if(!crew.TryGetValue(fight.Captain,out var sailor) || sailor.Health.Dead)
                {
                    CastOff();
                    return;
                }
                if(sailor.Health.Disabled || !GuideCaptain(sailor,dt)) return;
                cast=1<<CaptainPost(sailor.Pose.Feet);
            }
            for(int i=0;i<Crew.Capacity;i++)
            {
                if((workers & (1<<i))==0) continue;
                ref var p=ref Watch.Poses[i];
                if(p.Health.Disabled || (p.Feet-fight.WorkPosition(AssignedPost(i),workers!=3)).sqrMagnitude>.025f)
                    ready=false;
            }
            if(!ready && fight.Stage!=Phase.Cast) return;
            fight.Clock+=dt;
            if(fight.Stage==Phase.Lay)
            {
                // Publish feet and plank at the same instant. Even one tick
                // of lag shows up at the fingertips on the quick sidestep.
                if(workers==0) crew[fight.Captain].Pose.Feet=fight.CaptainPosition(0);
                for(int i=0;i<Crew.Capacity;i++)
                    if((workers & (1<<i))!=0)
                        Watch.Poses[i].Feet=fight.WorkPosition(i,workers!=3);
            }
            if(fight.Stage==Phase.Muster && fight.Clock>=.32f)
            {
                fight.Casting=cast;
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
                fight.Begin(Phase.Lay,workers==0 ? Boarding.CaptainSeconds : Boarding.PlankSeconds);
            }
            else if(fight.Stage==Phase.Lay && fight.Progress>=1)
            {
                fight.Bridged=true;
                fight.Begin(Phase.Storm);
            }
        }

        internal bool HomeForRepair(int i,float dt)
        {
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
                p.Action=fight.Clock<Boarding.CheerSeconds ? TaskAtSea.Cheer : TaskAtSea.Ready;
                return;
            }
            int post=AssignedPost(i);
            if(fight.Bridged)
            {
                if(advance[i]>=1) Attack(i,dt);
                else if(i==0 || workers!=3 || fight.Clock>.62f) Cross(i,dt);
                return;
            }
            var work=fight.WorkPosition(post,workers!=3);
            var goal=Approach(p.Feet,work);
            if((p.Feet-work).sqrMagnitude<.025f)
                p.Feet=work;
            else if(WalkTo(ref p,goal,dt))
            {
                p.Feet.y=fight.Footing(p.Feet.x,p.Feet.z);
                return;
            }
            p.Facing=fight.WorkFacing(post,workers!=3);
            p.ActionStart=AuthorityFrame.Time-fight.Clock;
            p.Action=WorkAction;
        }

        Vector3 Approach(Vector3 feet,Vector3 work)
        {
            var goal=work;
            const float aft=Boarding.Lane-Boarding.HalfWidth, fore=Boarding.Lane+Boarding.HalfWidth;
            if(fight.Stage==Phase.Lay && fight.Clock==0 && feet.z<aft)
            {
                // Walk around the end to the aft handle. The other carrier
                // turns in only after clearing the foot of the mast.
                bool rear=work.z<Boarding.StowZ;
                if(feet.z>work.z+.1f)
                    return new Vector3(fight.Side*(rear ? 1.63f : 1.14f),0,work.z);
                return work;
            }
            // Pass abaft the mast and inside the guns before turning to the rail.
            if(feet.x*fight.Side<.94f)
            {
                float side=feet.x<0 ? -1 : 1;
                if(feet.z>3.31f || feet.z< -3.6f)
                    goal=new Vector3(.44f*side,0,feet.z>0 ? 3.19f : -3.33f);
                else if(feet.z>-.83f && feet.x*fight.Side<0)
                    goal=new Vector3(1.19f*side,0,Mathf.Abs(feet.x)<.88f ? feet.z : -1.1f);
                else if(feet.z>-.83f && feet.x*fight.Side>=0)
                    goal=new Vector3(fight.Side*1.18f,0,feet.z);
                else goal=new Vector3(fight.Side*1.18f,0,Mathf.Clamp(feet.z,-3.3f,-1.05f));
            }
            // Pass inboard of the fitted steps when changing racks or going
            // to pick up the plank. Leave both hands on it during the carry.
            else if(goal.z<aft && feet.z>=aft || goal.z>fore && feet.z<=fore)
            {
                goal.x=1.14f*fight.Side;
                if(feet.x*fight.Side>1.3f) goal.z=feet.z;
            }
            return goal;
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
