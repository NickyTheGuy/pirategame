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
        BoardingApproach approach;
        float[] advance=new float[Crew.Capacity];
        float[] nextCut=new float[Crew.Capacity];
        float[] thrust,fire;
        struct Strike
        {
            internal ulong Target;
            internal float Contact;
            internal Vector3 Direction;
        }
        Strike[] stabs;
        Strike[] cuts=new Strike[Crew.Capacity];
        float[] braceAgain=new float[Crew.Capacity];
        Vector3[] volleyAim;
        int workers;
        PirateModel firstPerson;
        Mesh boardingArms;
        // Sample once per frame, on the same smoothed voyage time as the hull.
        // Only interpolate confirmed motion. A blocked carrier, a new phase or
        // a lost packet must never let a client finish a throw on its own.
        Boarding presented;
        bool boardingMoving;
        float boardingTransit;
        internal Boarding ActionAboard => solo || !Playing ? fight : presented;
        internal BoardingDeck CutlassCrossing => solo ? crossing :
            new BoardingDeck(fight,AuthorityFrame,Range.Brigs[fight.Ship],gangways);

        bool TimingBoarding => fight.Active && !fight.Bridged;
        static uint ClockMillis => unchecked((uint)(long)(Time.realtimeSinceStartupAsDouble*1000));

        // The transport's last reliable acknowledgement can predate the order.
        // Measure the path used by the poses instead. Each client reads only
        // its own echo, with the server's wait for the next snapshot removed.
        void ReadBoardingTiming(FastBufferReader reader,int count,int local)
        {
            if(!TimingBoarding)
            {
                boardingTransit=0;
                return;
            }
            if(local<0 || !reader.TryBeginRead(count*sizeof(uint))) return;
            reader.Seek(reader.Position+local*sizeof(uint));
            reader.ReadValueSafe(out uint sent);
            uint elapsed=unchecked(ClockMillis-sent);
            if(sent==0 || elapsed>1000) return;
            // Spend at most one update of the smoothing buffer on transit.
            float transit=Mathf.Min(.04f,.0005f*elapsed);
            boardingTransit=Mathf.Lerp(boardingTransit,transit,.2f);
        }

        void PresentBoarding()
        {
            if(solo) return;
            var last=presented;
            presented=fight;
            if(!boardingMoving || fight.Stage is not (Phase.Cast or Phase.Haul or Phase.Lay)) return;
            float lag=Mathf.Clamp(sailing.Ship.Seconds-Sea.Time-boardingTransit,0,.08f);
            float floor=last.Stage==fight.Stage && last.Ship==fight.Ship ? last.Clock : 0;
            presented.Clock=Mathf.Clamp(fight.Clock-lag,Mathf.Min(floor,fight.Clock),fight.Clock);
        }

        // Both ends of the rigid plank follow the same sampled lift as the
        // timber. Leave the walk to the handles and the server poses alone.
        internal void PresentHire(int berth,ref WatchPose pose)
        {
            if(!solo && presented.Stage==Phase.Lay && presented.Clock>0 && pose.Action==TaskAtSea.Plank)
                pose.Feet=presented.WorkPosition(presented.HirePost(berth));
        }

        Vector3 CaptainFeet(Vector3 feet) =>
            !solo && presented.Stage==Phase.Lay && presented.Clock>0 && feet==CaptainAt
                ? presented.CaptainPosition : feet;
        internal int InRangeSide => Playing && PirateTier>=2 && !BoardingActive && !Hull.Lost && Living()>=(gangways?.Hands ?? 2)-1 &&
            Boarding.Find(sailing.Ship,Range,out var choice,gangways) ? choice.Side : 0;
        bool WorkingCaptain(ulong id) => fight.Paired && !fight.Bridged && !fight.Finished && id==fight.Captain;

        internal PirateModel Caster(int slot)
        {
            if(WorkingCaptain(fight.Captain) && crew.TryGetValue(fight.Captain,out var captain) &&
                !captain.Health.Disabled && (captain.Pose.Feet-Station(slot)).sqrMagnitude<.01f)
                return fight.Captain==LocalId ? firstPerson : captain.Figure?.Rig;
            for(int i=0;i<Watch.Poses.Length;i++)
                if((Watch.Poses[i].Action==TaskAtSea.Cast || Watch.Poses[i].Action==TaskAtSea.Haul) &&
                    displayHands.Body(i)!=null &&
                    (Watch.Poses[i].Feet-Station(slot)).sqrMagnitude<.1f)
                    return displayHands.Body(i);
            return null;
        }
        internal bool BoardingActive => fight.Active;
        internal bool AwaitingResult => fight.Active && fight.Stage!=Phase.Victory;
        int repairTeam;
        internal bool SaveShip => repairTeam!=0;
        internal bool OnRepairs(int slot) => gangways==null
            ? (repairTeam & (1<<slot))!=0
            : Watch.AssignedToRepairs(slot) && (Hull.NeedsBailing || FinishingPatch(slot));

        bool FinishingPatch(int slot) => Watch.FinishingPatch(slot,Hull) && ShipPlanks>0;

        // Keep the same repairer for the entire trip. A second breach or a
        // rising bilge calls both hands back until the emergency is over.
        int RepairTeam(int available)
        {
            // An empty bucket and a trough can coincide mid-patch. Let the
            // repairer seal the opening before releasing the crew to board.
            if(!Hull.NeedsBailing && !(SaveShip && (FinishingPatch(0) || FinishingPatch(1)))) return 0;
            if(!fight.Bridged || fight.Finished || available!=3 || Hull.Leaks>=2 ||
                Hull.Water>=HullDamage.Capacity*.4f || repairTeam==3) return available;
            if((available & repairTeam)!=0) return repairTeam;
            double Skill(int slot)
            {
                ref var hand=ref Watch.Poses[slot];
                if(hand.Health.Disabled) return 0;
                return Hands.Find(hand.Recruit).Rate(Duty.Shipwright);
            }
            return Skill(1)>Skill(0) ? 2 : 1;
        }

        // Cast-off is a separate command, so a second order from another
        // player can never release a line or start a second attack.
        void OrderGrapple()
        {
            if(fight.Recalling || OnJackal && !fight.Active) return;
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

        bool ApplyGrapple(ulong id,bool release) => (release || PirateTier>=2) && ResolveGrapple(id,release);

        bool ResolveGrapple(ulong id,bool release)
        {
            if(!crew.TryGetValue(id,out var sailor) || sailor.Health.Disabled || Hull.Lost ||
                Battery.Held(id)>=0) return false;
            if(release)
            {
                if(fight.Stage!=Phase.Victory || fight.Recalling ||
                    (crew.TryGetValue(fight.Captain,out var leader) && !leader.Health.Dead && id!=fight.Captain)) return false;
                fight.Recalling=true;
                if(EveryoneAboard()) CastOff();
                return true;
            }
            if(fight.Active || cargo.Load(id)!=null) return false;
            if(gangways!=null && Living()<gangways.Hands-1)
                return Hint($"{gangways.Paths.Length} planks need {gangways.Hands} carriers. Hire at least {gangways.Hands-1} and take a rack.");
            if(!Boarding.Find(sailing.Ship,Range,out var choice,gangways))
                return gangways!=null && Hint($"Come alongside a ship up to T{Mathf.Min(9,PirateTier+1)} with all sails down.");
            if(gangways!=null)
            {
                if(!Muster(ref choice,sailor,id)) return false;
            }
            else
            {
                workers=AvailableHands();
                if(workers==0) return false;
                choice.CaptainPost=-1;
                if(workers!=3)
                {
                    // A shipmate must take the other chain. Pick the nearest
                    // station on the engaged rail, including for the second berth.
                    var feet=sailor.Pose.Feet;
                    if(feet.y<0 || sailing.Ship.Pilot==id || cargo.Load(id)!=null) return false;
                    int post=feet.z>Boarding.Lane ? 1 : 0;
                    if((feet-choice.Station(post)).sqrMagnitude>1.55f*1.55f) return false;
                    choice.CaptainPost=post;
                }
            }
            for(int i=0;i<Watch.Poses.Length;i++) StopDelivery(i);
            fight=choice;
            fight.Captain=id;
            fight.Begin(Phase.Muster);
            ref var brig=ref Range.Brigs[fight.Ship];
            Range.AlarmTrader(fight.Ship,sailing.Ship.Seconds);
            brig.Boarded=true;
            brig.Speed=brig.TurnRate=0;
            brig.SampleTime=sailing.Ship.Seconds;
            ref var ship=ref sailing.Ship;
            approach=new BoardingApproach(fight,ship,brig,Range.Moored(fight.Ship),gangways);
            ship.Setting=0;
            ship.Speed=ship.Wheel=ship.TurnRate=0;
            ship.Slide=default;
            foreach(var entry in crew)
            {
                if(entry.Key==ship.Pilot && !Blocked(entry.Key,entry.Value.BeforeHelm,entry.Value.BeforeHelm))
                    entry.Value.Pose.Feet=entry.Value.BeforeHelm;
                ReleaseSailor(entry.Key,entry.Value);
            }
            Watch.Stop(Battery,Hull,keepRepairs:true);
            System.Array.Clear(advance,0,advance.Length);
            System.Array.Clear(nextCut,0,nextCut.Length);
            var guards=Range.Watch[fight.Ship];
            BeginMorale(guards);
            System.Array.Fill(opponent,-1);
            attackers=new ulong[guards.Length];
            AssignLanding(guards);
            defence=new Defender[guards.Length];
            System.Array.Clear(swords,0,swords.Length);
            guardPaths=new CrewPath[guards.Length];
            captainPath=default;
            System.Array.Clear(hirePaths,0,hirePaths.Length);
            System.Array.Clear(passing,0,passing.Length);
            System.Array.Clear(switched,0,switched.Length);
            stabs=new Strike[guards.Length];
            System.Array.Clear(cuts,0,cuts.Length);
            System.Array.Clear(braceAgain,0,braceAgain.Length);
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
            repairTeam=0;
            invasion=controlTime=0;
            return true;
        }

        void Tow(float dt)
        {
            ref var ship=ref sailing.Ship;
            ship.Canvas=Mathf.MoveTowards(ship.Canvas,0,dt/Sailing.SetSailSeconds);
            if(fight.Stage is Phase.Muster or Phase.Cast or Phase.Haul)
                approach.Step(ref ship,ref Range.Brigs[fight.Ship],fight,SaveShip ? 0 : dt);
            Ocean.Step(ref ship,dt,Hull.Water/HullDamage.Capacity,Hull.Heel,sailing.Hull);
        }

        void UpdateCrossing()
        {
            ref var b=ref Range.Brigs[fight.Ship];
            if(!b.Afloat(AuthorityFrame.Time) || crew.Count==0)
            {
                CastOff();
                return;
            }
            fight.BrokenStores=b.BrokenStores;
            var prior=crossing;
            crossing=new BoardingDeck(fight,AuthorityFrame,b,gangways);
            if(prior.Fight.Bridged)
            {
                foreach(var entry in crew)
                {
                    var sailor=entry.Value;
                    float air=OnJackal ? sailor.Motion.Air : WalkFor(entry.Key,sailor).Air;
                    sailor.Pose.Feet=crossing.Carry(prior,sailor.Pose.Feet,air);
                }
                for(int i=0;i<Watch.Poses.Length;i++)
                    Watch.Poses[i].Feet=crossing.Carry(prior,Watch.Poses[i].Feet);
            }
            if(gangways==null)
            {
                workers=AvailableHands();
                int next=RepairTeam(workers);
                for(int i=0;i<Watch.Poses.Length;i++)
                    if(((next^repairTeam)&(1<<i))!=0 && advance[i]==0) Watch.Rejoin(i);
                repairTeam=next;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
                if(OnRepairs(i) || Watch.Poses[i].Health.Disabled || Watch.Poses[i].Aid.Target!=0)
                {
                    cuts[i]=default;
                    swords[i]=default;
                }
        }

        // The moving plank and the steps must be clear before the board comes
        // in. Bring casualties home still down so the crew can treat them later.
        bool EveryoneAboard()
        {
            foreach(var sailor in crew.Values)
                if(!sailor.Health.Dead && crossing.Away(sailor.Pose.Feet)) return false;
            return HiresAboard();
        }

        bool HiresAboard()
        {
            for(int i=0;i<Watch.Poses.Length;i++)
                if(Watch.Poses[i].Recruit!=0 && !Watch.Poses[i].Health.Dead && (gangways==null || BoardingParty(i)) &&
                    (advance[i]>0 || crossing.Away(Watch.Poses[i].Feet))) return false;
            return true;
        }

        void CastOff()
        {
            if(fight.Stage==Phase.Victory) FinishCargo();
            if((fight.Stage==Phase.Defeat || fight.Routed) && !Hull.Lost) SettleBoardingLoss();
            Range.ReleaseGrapple(fight.Ship);
            if(Range.Brigs[fight.Ship].Afloat(AuthorityFrame.Time)) Range.StandDownBoarders(fight.Ship);
            foreach(var entry in crew)
            {
                var sailor=entry.Value;
                if(crossing.Away(sailor.Pose.Feet))
                    sailor.Pose.Feet=Vessel?.spawn ?? FreeSpawn(entry.Key,DeckLayout.Spawn(entry.Key));
                if(gangways!=null)
                {
                    sailor.Walk=new PirateWalk(Vessel,sailor.Pose.Feet.y,Outfit);
                    if(solo && entry.Key==LocalId) deckWalk=sailor.Walk;
                }
                sailor.Motion.Crossing=default;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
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
            Watch.Stop(Battery,Hull,keepRepairs:true);
            if(gangways!=null) System.Array.Clear(advance,0,advance.Length);
            fight=default;
            crossing=default;
            repairTeam=0;
        }

        TaskAtSea WorkAction => fight.Stage switch {
            Phase.Cast=>TaskAtSea.Cast, Phase.Haul=>TaskAtSea.Haul,
            Phase.Lay=>TaskAtSea.Plank, _=>TaskAtSea.Ready };

        // A captain with one hire follows the same path as the sailor
        // who would normally work this rack and the corresponding handle.
        bool GuideCaptain(Sailor sailor,float dt)
        {
            ref var pose=ref sailor.Pose;
            var work=CaptainAt;
            if(gangways!=null)
            {
                pose.Yaw=fight.CaptainFacing;
                pose.Feet=Vector3.MoveTowards(pose.Feet,ApproachPlank(pose.Feet,work),dt*3.35f);
                sailor.Input=default;
                return pose.Feet==work;
            }
            var goal=Approach(pose.Feet,work);
            bool atWork=(pose.Feet-work).sqrMagnitude<.025f;
            pose.Yaw=atWork ? fight.CaptainFacing : Bearing(goal-pose.Feet);
            pose.Feet=StepPast(fight.Captain,pose.Feet,atWork ? work : goal,dt*2.64f);
            pose.Feet.y=fight.Footing(pose.Feet.x,pose.Feet.z);
            sailor.Motion=new DeckLayout.Motion { Blocked=sailor.Motion.Blocked, Crossing=crossing };
            sailor.Input.Move=Vector2.zero;
            sailor.Input.Buttons=0;
            return pose.Feet==work;
        }

        // Stay on the actual deck route. Lead the hands to the next fitting,
        // track the cast, then finish facing along the bridge for the rush.
        Vector3 CaptainView(Vector3 feet)
        {
            float age=ActionAboard.Clock;
            float height=EyeHeight,back=.08f,ahead=0;
            float yaw=90*fight.Side, tilt=34;
            var work=solo ? CaptainAt : presented.CaptainPosition;
            float pan=Mathf.Clamp((work.z-feet.z)*38,-68,68);
            yaw-=fight.Side*pan;
            if(fight.Stage==Phase.Muster)
            {
                // Glance down the rail while the other sailor comes up.
                // Settle back on our own hook before the shared wind-up.
                int berth=gangways==null ? (AvailableHands()==2 ? 1 : 0) : berthAt[fight.CaptainPost^1];
                float distance=Vector3.Distance(Watch.Poses[berth].Feet,Station(fight.CaptainPost^1));
                float glance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,1.65f,distance));
                yaw+=fight.Side*Boarding.CarrierEdge(fight.CaptainPost)*78*glance;
                tilt-=19*glance;
            }
            else if(fight.Stage==Phase.Cast)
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
                var lift=new Boarding.Lift(age);
                // Look across the opposite sailor's shoulders, then turn
                // outboard with the push. Both rack choices mirror to port.
                int edge=Boarding.CarrierEdge(fight.CaptainPost);
                float angle=gangways!=null ? fight.WorkFacing(fight.CaptainPost) : Mathf.Atan2(-feet.x,Boarding.StowZ+edge*Boarding.Handle-feet.z)*Mathf.Rad2Deg;
                float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.16f,Boarding.PlankSeconds-.08f,age));
                yaw=age==0 ? angle : Mathf.LerpAngle(fight.WorkFacing(fight.CaptainPost),90*fight.Side,turn);
                tilt=45+22*lift.Grip-17*lift.Raise-13*lift.Push+7*lift.Throw;
                back=.04f;
                ahead=edge*.12f*(1-turn);
                height-=.69f*lift.Grip+.08f*lift.Dip;
            }
            float blend=1-Mathf.Exp(-12*Time.deltaTime);
            command.Yaw=Mathf.Repeat(command.Yaw+Mathf.Clamp(Mathf.DeltaAngle(command.Yaw,yaw)*blend,
                -195*Time.deltaTime,195*Time.deltaTime),360);
            pitch=Mathf.Lerp(pitch,tilt,blend);
            return new Vector3(-fight.Side*back,height,ahead);
        }

        PirateModel CaptainArms()
        {
            if(firstPerson==null)
            {
                firstPerson=new PirateModel(PirateModel.Player,transform,armsOnly:true);
                boardingArms=firstPerson.FirstPersonArms();
            }
            firstPerson.RestoreCameraWrists();
            firstPerson.Dress(Bag?.Outfit ?? 0,attire:Bag?.Attire ?? 0,face:LocalFace);
            return firstPerson;
        }

        void ShowCaptain(ulong id,Sailor sailor)
        {
            bool local=id==LocalId;
            if(!WorkingCaptain(id) || sailor.Health.Disabled)
            {
                if(local && firstPerson!=null && InHand!=Item.RumBottle) firstPerson.Root.gameObject.SetActive(false);
                return;
            }
            var model=local ? CaptainArms() : sailor.Figure?.Rig;
            if(model==null) return;
            model.FleetRack=FleetRack(fight.CaptainPost);
            var feet=CaptainFeet(sailor.Pose.Feet);
            bool moving=(sailor.Pose.Feet-CaptainAt).sqrMagnitude>.025f;
            var facing=Quaternion.Euler(0,moving && local ? command.Yaw : ActionAboard.CaptainFacing,0);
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
                actionStart:Sea.Time-ActionAboard.Clock);
            if(local) model.FrameCaptain(eyes.transform,haul:WorkAction==TaskAtSea.Haul ?
                Mathf.SmoothStep(0,1,ActionAboard.Clock/.26f) : 0);
        }

        float controlTime;
        // The waist is the contested deck. Gun crews below and the hands
        // on raised decks survive when the ship strikes its colours.
        bool StruckColours(Gunnery.PatrolRange.Watchman[] defenders,float dt)
        {
            if(!fight.Bridged || invasion==0) return false;
            int initial=0,standing=0,aboard=0;
            for(int i=0;i<defenders.Length;i++)
            {
                if(fight.Plan!=null && fight.Plan.posts[i].deck!=1) continue;
                initial++;
                if(!defenders[i].Health.Dead) standing++;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var p=Watch.Poses[i];
                if(p.Recruit!=0 && !p.Health.Disabled && advance[i]>=1) aboard++;
            }
            bool led=false;
            foreach(var sailor in crew.Values)
            {
                if(sailor.Health.Disabled || !crossing.Away(sailor.Pose.Feet) ||
                    crossing.There(sailor.Pose.Feet).x*fight.Bank>fight.Beam-.35f) continue;
                led=true;
                aboard++;
            }
            // A party holding the near rail waits for a living captain's push.
            // After a fall it can still secure the prize on its own.
            if(initial==0 || aboard==0 || standing*3>initial || aboard<standing*2 ||
                (!led && AnyPlayerStanding() && standing>0))
            {
                controlTime=0;
                return false;
            }
            controlTime+=dt;
            if(controlTime<3f) return false;
            return true;
        }

        void StepBoarding(float dt)
        {
            var guards=Range.Watch[fight.Ship];
            // Resolve the last shove even if the boarders just lost.
            for(int i=0;i<guards.Length;i++)
            {
                ref var guard=ref guards[i];
                if(!guard.Health.Staggered) continue;
                if(guard.Action!=TaskAtSea.Surrender) guard.Action=TaskAtSea.Stunned;
                ShoveGuard(i,guard.Health.Step(dt));
            }
            if(fight.Stage==Phase.Retreat)
            {
                fight.Clock+=dt;
                Defend(dt);
                StepRetreat();
                return;
            }
            if(!fight.Finished)
            {
                // Resolve a final cut or shot before the next defending volley.
                fight.EnemyMorale=System.Array.Exists(guards,g=>g.Combatant) ?
                    MoralePercent(EnemyLosses(guards)-initialEnemyLosses,enemyLimit) : (byte)0;
                if(fight.Bridged && (fight.EnemyMorale==0 || StruckColours(guards,dt)))
                {
                    if(Living()==0 && !AnyPlayerStanding()) { CastOff(); return; }
                    EndBoardingFight(true);
                    return;
                }
                if(bladeTest && fight.Bridged) StageBlades();
                else Defend(dt);
                CountPirates();
                fight.PirateMorale=MoralePercent(pirateLosses,pirateLimit);
                if(fight.Bridged && fight.PirateMorale==0)
                {
                    BreakRanks();
                    return;
                }
                if(Living()==0 && !AnyPlayerStanding())
                {
                    EndBoardingFight(false);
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
            // Do not promote a spectator or silently take a second chain
            // when a carrier dies or disconnects before the plank lands.
            if(LostCarrier())
            {
                CastOff();
                return;
            }
            Sailor captain=null;
            if(fight.Paired && (!crew.TryGetValue(fight.Captain,out captain) || captain.Health.Dead))
            {
                CastOff();
                return;
            }
            if(SaveShip) return;
            bool ready=true;
            if(captain!=null && (captain.Health.Disabled || !GuideCaptain(captain,dt))) return;
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                if(!Carrier(i)) continue;
                if(OnRepairs(i)) return;
                ref var p=ref Watch.Poses[i];
                if(p.Health.Disabled || (p.Feet-WorkAt(PostFor(i))).sqrMagnitude>.025f)
                    ready=false;
            }
            if(!ready && fight.Stage!=Phase.Cast) return;
            if(gangways==null && fight.Stage==Phase.Lay)
            {
                // A carried plank is rigid. Wait with both hands on it if
                // either carrier would walk through a spectator this tick.
                var next=fight;
                next.Clock+=dt;
                if(captain!=null && Blocked(fight.Captain,captain.Pose.Feet,next.CaptainPosition)) return;
                for(int i=0;i<Watch.Poses.Length;i++)
                    if((workers & (1<<i))!=0 && Blocked(CrewWatch.Id(i),Watch.Poses[i].Feet,
                        next.WorkPosition(fight.HirePost(i)))) return;
            }
            fight.Clock+=dt;
            if(fight.Stage==Phase.Lay)
            {
                // Publish feet and plank at the same instant. Even one tick
                // of lag shows up at the fingertips on the quick sidestep.
                if(captain!=null)
                {
                    captain.Pose.Feet=CaptainAt;
                    captain.Pose.Yaw=fight.CaptainFacing;
                }
                for(int i=0;i<Watch.Poses.Length;i++)
                    if(Carrier(i))
                        Watch.Poses[i].Feet=WorkAt(PostFor(i));
            }
            if(fight.Stage==Phase.Muster && fight.Clock>=.32f)
            {
                fight.Begin(Phase.Cast,Boarding.CastSeconds);
            }
            else if(fight.Stage==Phase.Cast && fight.Progress>=1)
            {
                fight.Begin(Phase.Haul,approach.HaulSeconds);
            }
            else if(fight.Stage==Phase.Haul && fight.Progress>=1)
            {
                Tow(0);
                fight.Begin(Phase.Lay,Boarding.PlankSeconds);
            }
            else if(fight.Stage==Phase.Lay && fight.Progress>=1)
            {
                fight.Bridged=true;
                SendBoarders();
                fight.Begin(Phase.Storm);
            }
        }

        internal bool HomeForRepair(int i,float dt)
        {
            if(fight.Stage==Phase.Victory && advance[i]>0) return RecallPorter(i,dt);
            if(advance[i]<=0) return true;
            ReturnToRamp(i,dt,true);
            return false;
        }

        // Return by the nearest aisle to the assigned file. Routes for
        // fetching prizes converge on the hold hatch and cannot double as
        // a muster point for everyone leaving an ended battle.
        void ReturnToRamp(int i,float dt,bool sprint)
        {
            ref var p=ref Watch.Poses[i];
            if(advance[i]>=1)
            {
                var here=crossing.There(p.Feet);
                var landing=crossing.There(Landing(i));
                if(passage!=null && Mathf.Abs(here.y-landing.y)>.12f)
                {
                    FollowPrize(i,here,landing,dt);
                    return;
                }
                var goal=OnDeck(here,landing);
                // The final hop must end at the deck height, even when a
                // previous detour rounded the corner on the lowest step.
                if((goal-landing).sqrMagnitude<.0225f) goal=landing;
                if(WalkTo(i,crossing.Here(goal),dt,sprint)) return;
                if((p.Feet-Landing(i)).sqrMagnitude>.01f) return;
            }
            Cross(i,-dt,sprint);
            if(advance[i]==0) Watch.Rejoin(i);
        }

        static float Bearing(Vector3 d) => Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;

        bool WalkTo(int i,Vector3 goal,float dt,bool sprint=false)
        {
            ref var p=ref Watch.Poses[i];
            Vector3 d=goal-p.Feet;
            if(d.sqrMagnitude<.0025f && (p.Feet==goal || !Blocked(CrewWatch.Id(i),p.Feet,goal)))
            {
                // Finish on the landing itself. A foot left a few millimetres
                // below deck still uses the hold walls for its next detour.
                p.Feet=goal;
                return false;
            }
            var next=StepPast(CrewWatch.Id(i),p.Feet,goal,dt*3.35f*(sprint ? DeckLayout.SprintFactor : 1));
            p.Action=next==p.Feet ? TaskAtSea.Ready : TaskAtSea.Walk;
            if(next!=p.Feet) p.Facing=Bearing(next-p.Feet);
            p.Feet=next;
            return true;
        }

        internal void BoardingDuty(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            if(fight.Stage==Phase.Defeat) return;
            if(fight.Stage==Phase.Retreat)
            {
                if(HomeForRepair(i,dt))
                {
                    // Every file shares a ramp, but not a stopping point.
                    // Move the leading sailor off the apron before the next
                    // file arrives at exactly the same foot of the stairs.
                    if(!OnJackal) Watch.ReturnToWatch(i,dt);
                    else GiveWay(i,ref p,dt);
                }
                return;
            }
            if(fight.Stage==Phase.Victory)
            {
                if(!fight.Recalling && fight.Clock<Boarding.CheerSeconds) p.Action=TaskAtSea.Cheer;
                else HaulPrize(i,dt);
                return;
            }
            if(gangways!=null && !fight.Bridged) { FleetWork(i,dt); return; }
            int post=PostFor(i);
            if(fight.Bridged)
            {
                if(bladeTest) return;
                if(advance[i]>=1) Attack(i,dt);
                else
                {
                    float delay=post%2==0 || fight.Paired ? 0 : .62f;
                    if(gangways!=null) delay+=post/gangways.Hands*1.08f;
                    if(fight.Clock>=delay) Cross(i,dt,sprint:true);
                }
                return;
            }
            var work=fight.WorkPosition(post);
            var goal=Approach(p.Feet,work);
            if(p.Feet==work || (p.Feet-work).sqrMagnitude<.025f && !Blocked(CrewWatch.Id(i),p.Feet,work))
                p.Feet=work;
            else if(WalkTo(i,goal,dt,sprint:fight.Stage==Phase.Muster))
            {
                p.Feet.y=fight.Footing(p.Feet.x,p.Feet.z);
                return;
            }
            p.Facing=fight.WorkFacing(post);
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
                if(feet.z>work.z+.1f && (feet.x*fight.Side>1.35f || feet.z>-.78f))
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

        float LaneOffset(int i) => gangways!=null ? Boarding.CarrierEdge(FileFor(i))*Boarding.PassingLane : fight.Paired ? -fight.CaptainLane : (i==0 ? -1 : 1)*Boarding.PassingLane;
        Vector3 Landing(int i) => crossing.Here((gangways?.Entry(fight,PathFor(i)) ?? fight.Entry)+Vector3.forward*(fight.Ahead*LaneOffset(i)));

        // A lane change is real lateral travel. Keep the offset on recall
        // and blend it out at the landings where the paths fan apart.
        float[] passing=new float[Crew.Capacity];
        bool[] switched=new bool[Crew.Capacity];

        Vector3 CrossingPoint(int i,float t,float lateral)
        {
            if(gangways!=null) return FleetPoint(i,t,lateral,0,out _);
            float lane=LaneOffset(i);
            float edge=Mathf.Sign(lane);
            var start=new Vector3(1.45f*fight.Side,0,Boarding.Lane+edge*.9f);
            var foot=new Vector3(2*fight.Side,0,Boarding.Lane+edge*.45f);
            var offset=Vector3.forward*(lane+lateral);
            var step=t<.1f ? Vector3.Lerp(start,foot,t/.1f) :
                t<.22f ? Vector3.Lerp(foot,fight.Near+offset,(t-.1f)/.12f) :
                t<.74f ? crossing.Plank((t-.22f)/.52f)+offset :
                Vector3.Lerp(crossing.End+offset,Landing(i),(t-.74f)/.26f);
            if(t<.22f) step.y=Boarding.StepHeight(step.x);
            return step;
        }

        void Cross(int i,float dt,bool sprint)
        {
            if(gangways!=null) { CrossFleet(i,dt,sprint); return; }
            ref var p=ref Watch.Poses[i];
            var prev=p.Feet;
            if(advance[i]==0 && WalkTo(i,CrossingPoint(i,0,0),dt,sprint)) return;
            var id=CrewWatch.Id(i);
            float duration=2.15f+Mathf.Max(0,(crossing.End-fight.Near).magnitude-Boarding.Length)/3.3f;
            float t=Mathf.Clamp01(advance[i]+dt*(sprint ? DeckLayout.SprintFactor : 1)/duration);
            float lane=LaneOffset(i);
            float ahead=Mathf.Clamp01(t+Mathf.Sign(dt)*.18f);
            float offset=passing[i];
            var step=CrossingPoint(i,t,offset);
            float desired=switched[i] ? -2*lane : 0;
            if(t>.11f && t<.85f && (desired!=offset || Blocked(id,prev,CrossingPoint(i,ahead,offset))))
            {
                // Don't force a following hand into the other porter's lane.
                // Switch only if it actually gets us past the obstruction.
                float other=desired!=offset ? desired : switched[i] ? 0 : -2*lane;
                var exit=CrossingPoint(i,ahead,other);
                if(!Blocked(id,exit,exit))
                {
                    var shift=Mathf.MoveTowards(offset,other,Mathf.Abs(dt)*2.4f);
                    var sidestep=CrossingPoint(i,advance[i],shift);
                    if(!Blocked(id,prev,sidestep))
                    {
                        switched[i]=other!=0;
                        passing[i]=shift;
                        p.Feet=sidestep;
                        p.Action=TaskAtSea.Walk;
                        return;
                    }
                }
            }
            if(Blocked(id,prev,step))
            {
                // A defender or captain can occupy the assigned landing.
                // Once both feet are on the far deck, join the fight there.
                if(dt>0 && fight.Stage==Phase.Storm && advance[i]>.81f &&
                    fight.OpenDeck(crossing.There(prev)))
                {
                    passing[i]=0;
                    switched[i]=false;
                    advance[i]=1;
                }
                return;
            }
            if(t<=0 || t>=1) { passing[i]=0; switched[i]=false; }
            advance[i]=t;
            p.Feet=step;
            p.Facing=Bearing(p.Feet-prev);
            p.Action=TaskAtSea.Charge;
        }
    }
}
