using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase = PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool boardingTest=HasFlag("-boardingTest");
        readonly bool boardingFlood=HasFlag("-boardingTest") && HasFlag("-boardingFlood");
        readonly bool pairedBoardingTest=HasFlag("-pairedBoardingTest") || HasFlag("-soloBoardingTest");
        readonly int drillPost=HasFlag("-forwardRack") ? 1 : 0;
        readonly int drillSide=HasFlag("-portBoarding") ? -1 : 1;
        int trialStep;
        float trialClock;
        static BulletMark TrialCut=>new(new Vector3(-.14f,1.18f,.22f),Vector3.back);

        // No half-turn when the port end leads.
        static void CheckDirection(Transform plank)
        {
            var forward=plank.localRotation*Vector3.forward;
            var flat=new Vector2(forward.x,forward.z).normalized;
            Verify(flat.x>.98f && Mathf.Abs(plank.localScale.z-Boarding.Length)<.001f,
                "solid plank stays aimed across the gap");
        }

        // Check both hands against the worker's own edge, not the nearest bar.
        float worstGap;
        void CheckGrip(PirateModel worker,Transform plank,int edge)
        {
            var shown=ActionAboard;
            if(worker==null || shown.Stage!=Phase.Lay || shown.Clock<Boarding.LiftAt ||
                shown.Clock>Boarding.ReleaseAt) return;
            Verify(edge*(worker.Root.position.z-plank.position.z)>Boarding.HalfWidth &&
                edge*worker.Root.forward.z<-.95f,"carrier faces inward from assigned edge");
            float gap=GripError(worker,plank,edge);
            if(gap>worstGap+.001f) Debug.Log($"Boarding grip gap {gap:F4}m at {shown.Clock:F2}s");
            worstGap=Mathf.Max(gap,worstGap);
        }

        static float GripError(PirateModel worker,Transform plank,int edge)
        {
            float Gap(Vector3 grip)
            {
                var p=plank.InverseTransformPoint(grip);
                return new Vector3(p.x+edge*Boarding.Handle,p.y+Boarding.HandleDepth,
                    Mathf.Abs(p.z)*Boarding.Length-Boarding.GripWidth).magnitude;
            }
            return Mathf.Max(Gap(worker.CastingHand),Gap(worker.ThrowHand));
        }

        void StrikeSails(int index)
        {
            for(int p=0;p<Range.Brigs[index].SailCount;p++)
                if(Range.WorkingSail(index,p))
                    for(int n=0;n<4;n++) Range.Tear(index,p,new Vector2(.25f+n*.15f,.5f),sailing.Ship.Seconds);
        }

        void SetBoardingDrill()
        {
            Range.Brigs[0].Position=new Vector2(13.4f,-1);
            StrikeSails(0);
            PrepareRaid();
            if(!boardingFlood) return;
            Hull.ReadWater(57.5f);
            BreachTarget(0);
        }

        void BreachTarget(int ship)
        {
            Range.Apply(new PatrolRange.Contact {
                Kind=GunCycle.Impact.Wood, Index=ship, Time=AuthorityFrame.Time,
                Mark=new PatrolBrig.Mark { Point=new Vector3(-2,-2.4f,1), Normal=Vector3.left }
            },strength:HullDamage.DrillDamage);
        }

        // Match the chosen opponent with a legal solo hull and a full set of carriers.
        void FitRaidCrew(int tier)
        {
            if(tier<=2) return;
            Shipyard.Toggle();
            Verify(BoardPirate(tier-1),"drill hull for T"+tier);
            Shipyard.Menu.ChangeShip();
            while(Hands.Roster.Count<gangways.Hands) Verify(Hands.Hire(Hands.Offers[0]),"drill carriers");
            Watch.Sync(Hands,Battery,Hull);
        }

        void AlignDrill(int code)
        {
            int ship=PatrolRange.Berth(code);
            var order=new Boarding {Ship=ship,Side=1,Ahead=1,Commission=(byte)code};
            order.Alongside(Range.Brigs[ship],out var centre,out float heading,gangways);
            sailing.Ship.Position=centre-Vector2.right*1.6f;
            sailing.Ship.Heading=heading;
        }

        void PrepareRaid()
        {
            Hands.Hire(Hands.Offers[boardingFlood ? (int)Duty.Shipwright : 0]);
            if(boardingFlood) Hands.Assign(Hands.Roster[0],Duty.Shipwright);
            Hands.Hire(Hands.Offers[1]);
            Watch.Sync(Hands,Battery,Hull);
            // Leave both long edges free when the hands return from the racks.
            foreach(var entry in crew)
                entry.Value.Pose.Feet=new Vector3(entry.Key==1 ? .46f : 2,0,-3.35f);
            if(!solo) SendRoster();
        }

        // Legacy drills exercise the original single plank geometry in isolation.
        // A player order must still fail even at the correct rack with two hires.
        bool FixtureGrapple(ulong id)
        {
            Verify(OnJackal && !ApplyGrapple(id,false),"starter cannot issue a grapple order");
            return ResolveGrapple(id,false);
        }

        void StageBoarding()
        {
            if(crowdTest) return; // The matched-hull trial orders its own grapple.
            if(crew.Count<(solo ? 1 : 2)) return;
            trialClock+=Time.fixedDeltaTime;
            if(trialStep==0)
            {
                Verify(!Boarding.Find(sailing.Ship,Range,out _),"distant target");
                PrepareRaid();
                Range.Brigs[0].Position=new Vector2(13.4f,-1);
                Range.Brigs[0].Heading=18;
                foreach(var pair in crew)
                    Verify(!ApplyGrapple(pair.Key,false) && !fight.Active,"intact sails block order");
                StrikeSails(0);
                if(boardingFlood)
                {
                    Hull.ReadWater(57.5f);
                    BreachTarget(0);
                }
                Verify(Boarding.Find(sailing.Ship,Range,out var target) && target.Ship==0 && target.Side==1,"starboard reach");
                trialStep++;
            }
            if(trialStep==1 && trialClock>1.1f && !fight.Active)
                Verify(FixtureGrapple(1),"single plank drill");
            if(trialStep==1 && fight.Active)
            {
                Verify(!ApplyGrapple(fight.Captain,false),"duplicate grapple");
                Verify(Range.Brigs[0].Boarded && sailing.Ship.Pilot==0,"stations released");
                if(boardingFlood)
                {
                    Verify(Hull.Water>0 && Hull.Inflow==0,"standing water at the grapple");
                    BreachTarget(0);
                    BreachTarget(2);
                }
                trialStep++;
            }
            if(bladeTest && trialStep==2) return;
            if(trialStep==2 && fight.Stage==Phase.Storm && fight.Clock>=5.25f)
            {
                if(HasFlag("-repairPreview"))
                {
                    Verify(Hull.Sections[4].Patched && Hull.Water==0 && Hull.Leaks==0,"crew sealed the practice leak and pumped dry");
                    Debug.Log("PG-Test patched starboard midships, pumped dry and resumed boarding");
                }
                Debug.Log($"Boarding rush {advance[0]} / {advance[1]} HP {Watch.Poses[0].Health.HP} / {Watch.Poses[1].Health.HP}");
                Verify(advance[0]>=1 && advance[1]>=1,"both hires crossed");
                bool struck=false;
                foreach(var g in Range.Watch[0]) struck|=g.Health.HP<100;
                Verify(struck,"boarding cutlass damage");
                foreach(var pair in crew)
                    if(pair.Key==fight.Captain) pair.Value.Pose.Feet=new Vector3(1.2f,0,Boarding.Lane);
                if(!solo) StagePeerClimb();
                // The early exchanges can all be blocked. Give one of the
                // staged casualties a known finishing cut for both observers.
                bool finishWithBlade=HasFlag("-meleeTest");
                for(int i=0;i<Range.Watch[0].Length;i++)
                {
                    ref var guard=ref Range.Watch[0][i];
                    if(finishWithBlade && !guard.Health.Dead)
                    {
                        guard.TakeBlade(100,Vector3.back,0,PatrolRange.Stroke.Cut,TrialCut);
                        finishWithBlade=false;
                    }
                    else guard.Health.Damage(100);
                }
                trialStep++;
                trialClock=0;
            }
            if(trialStep==3 && trialClock>.35f && trialClock<1.68f)
                foreach(var pair in crew)
                {
                    if(pair.Key!=fight.Captain) continue;
                    var p=pair.Value;
                    p.Input.Move=Vector2.up;
                    p.Input.Yaw=90;
                    p.LastInput=Time.time;
                }
            if(trialStep==3 && !solo && trialClock>3.95f && climber!=0)
            {
                crew[climber].Pose.Feet=priorFeet;
                climber=0;
            }
            if(trialStep==3 && fight.Recalling)
            {
                // The release order no longer teleports the captain back.
                // Use the same movement input as on the outbound crossing.
                var captain=crew[fight.Captain];
                captain.Input.Move=captain.Pose.Feet.x>1.25f ? Vector2.up : Vector2.zero;
                captain.Input.Yaw=270;
                captain.LastInput=Time.time;
            }
            if(trialStep==3 && !fight.Active)
            {
                Verify(!Range.Brigs[0].Boarded,"cast off");
                if(boardingFlood) Verify(Range.Brigs[2].WaterLevel>0,"another ship kept flooding");
                // Stage a fresh pair for the independent port-side defeat drill.
                for(int i=0;i<2;i++)
                    if(Watch.Poses[i].Health.Dead)
                    {
                        var feet=Watch.Poses[i].Feet;
                        Verify(Mathf.Abs(feet.x)<DeckLayout.WidthAt(feet.z),"casualty returned on recall");
                        Watch.Poses[i].Health=default;
                    }
                Range.Brigs[2].Position=sailing.Ship.Position+new Vector2(-13,1);
                Range.Brigs[2].Heading=180;
                StrikeSails(2);
                Verify(Boarding.Find(sailing.Ship,Range,out var other) && other.Side==-1 && other.Ahead==-1,"opposing port approach");
                trialStep++;
                trialClock=0;
            }
            if(trialStep==4 && trialClock>2.25f)
            {
                ulong captain=0;
                foreach(var pair in crew) { captain=pair.Key; break; }
                Verify(FixtureGrapple(captain),"repeat boarding");
                trialStep++;
                trialClock=0;
            }
            if(trialStep==5 && trialClock>11 && fight.Bridged)
            {
                foreach(var sailor in crew.Values) sailor.Health.Damage(100);
                for(int i=0;i<2;i++) Watch.Poses[i].Health.Damage(100);
                trialStep++;
            }
        }

        void SetPairedDrill(Sailor captain)
        {
            Range.Brigs[0].Position=new Vector2(drillSide*13.4f,-1);
            StrikeSails(0);
            captain.Pose.Feet=new Vector3(drillSide*1.55f,0,Boarding.Post(drillPost));
            if(pairedBoardingTest)
                Verify(Boarding.Find(sailing.Ship,Range,out _) && !ApplyGrapple(1,false) && !fight.Active,
                    "no order at a rack without a hire");
            Hands.Hire(Hands.Offers[0]);
            Watch.Sync(Hands,Battery,Hull);
            if(!solo) SendRoster();
        }

        // Both observers check the same pair of casts against the plank.
        IEnumerator PairedBoardingTrial()
        {
            if(solo) SetPairedDrill(crew[LocalId]);
            bool operatorView=LocalId==1;
            command.Yaw=operatorView ? drillSide*90 : 16;
            pitch=operatorView ? 28 : 6;
            if(!pairedBoardingTest) yield break;
            helmTest=true;
            bool clip=view && solo && HasFlag("-boardingClip");
            if(clip)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Film");
                GetComponent<GunView>().HideSightForCapture();
            }
            using var mix=clip ? new CannonPlaytest.Mix("Pair") : null;
            var end=view ? new WaitForEndOfFrame() : null;
            int frame=0,casts=0;
            bool gripped=false,carried=false,hauled=false;
            float deadline=Time.realtimeSinceStartup+(clip ? 280 : 48);
            var last=Phase.Free;
            var plank=view ? view.Ship.Find("Boarding gear/Boarding plank") : null;
            // Same-host replay. Record the frame after both the crew and the
            // board have rendered. Avoid the stall from synchronous screenshots.
            var trace=!solo && view && HasFlag("-boardingSync") ?
                new System.Text.StringBuilder("utcMs,stage,source,shown,x,y,z,gripMeters,transitMs\n") : null;
            float previous=0;
            int grips=0;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return end;
                if(clip)
                {
                    mix.Render(sailing.Ship.Seconds>.42f);
                    if(sailing.Ship.Seconds>.42f) view.Capture($"Film/Frame{frame++:0000}");
                }
                if(!crew.TryGetValue(1,out var captain)) continue;
                var shown=ActionAboard;
                bool holding=shown.Stage==Phase.Lay && shown.Clock>=Boarding.LiftAt && shown.Clock<=Boarding.ReleaseAt;
                if(trace!=null && fight.Active)
                {
                    Verify(shown.Stage==fight.Stage && shown.Clock<=fight.Clock && (last!=shown.Stage ||
                        shown.Clock>=previous),"boarding playback follows server without reversing");
                    previous=shown.Clock;
                    var p=plank.localPosition;
                    float gap=0;
                    if(holding)
                    {
                        var body=operatorView ? firstPerson : captain.Figure?.Rig;
                        var other=displayHands.Body(0);
                        Verify(body!=null && other!=null,"both carriers visible");
                        int edge=Boarding.CarrierEdge(drillPost);
                        gap=Mathf.Max(GripError(body,plank,edge),GripError(other,plank,-edge));
                        var lift=new Boarding.Lift(shown.Clock);
                        Verify(Vector3.Distance(p,lift.Position(drillSide))<.001f,"plank on shared clock");
                        grips++;
                    }
                    long now=System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    trace.AppendLine(System.FormattableString.Invariant($"{now},{shown.Stage},{fight.Clock:F4},{shown.Clock:F4},{p.x:F4},{p.y:F4},{p.z:F4},{gap:F5},{boardingTransit*1000:F1}"));
                }
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    Debug.Log($"Boarding {last} frame {frame}, feet {captain.Pose.Feet}");
                    if(last==Phase.Cast)
                    {
                        casts++;
                        Verify(WorkingCaptain(LocalId)==operatorView && WorkingCaptain(1),"only operator takes the rack");
                        Verify(fight.CaptainPost==drillPost && fight.Side==drillSide &&
                            (captain.Pose.Feet-fight.Station(drillPost)).sqrMagnitude<.01f &&
                            (Watch.Poses[0].Feet-fight.Station(1-drillPost)).sqrMagnitude<.01f,
                            "captain and hire cast together at opposite racks");
                        // Simulate a blocked render thread on only the observer.
                        // The server and the other client keep playing.
                        if(trace!=null && !operatorView && HasFlag("-boardingStall"))
                        {
                            Debug.Log("PG-Test observer pausing for 3300 ms");
                            System.Threading.Thread.Sleep(3300);
                        }
                    }
                    if(last==Phase.Haul) hauled=fight.Caught;
                }
                if(fight.Bridged && fight.Clock>.72f)
                {
                    Verify(casts==1 && hauled && !WorkingCaptain(LocalId) && !StationLocked &&
                        (!view || !operatorView || firstPerson!=null && !firstPerson.Root.gameObject.activeSelf),
                        "one joint cast and captain released at landing");
                    Verify((!view || gripped && carried) && worstGap<.04f,"four hands on opposite edges");
                    if(trace!=null)
                    {
                        Verify(grips>1,"rendered the shared carry");
                        System.IO.File.WriteAllText("PG-Test-boarding.csv",trace.ToString());
                        Debug.Log($"PG-Test sync client {LocalId} grips {grips} max gap {worstGap:F5}m");
                    }
                    Debug.Log("Paired boarding passed");
                    Application.Quit();
                    yield break;
                }
                if(view)
                {
                    CheckDirection(plank);
                    var player=operatorView ? firstPerson : captain.Figure?.Rig;
                    var hire=displayHands.Body(0);
                    if(fight.Stage!=Phase.Lay || player==null || hire==null) continue;
                    int edge=Boarding.CarrierEdge(drillPost);
                    CheckGrip(player,plank,edge);
                    CheckGrip(hire,plank,-edge);
                    if(!gripped && holding)
                    {
                        gripped=true;
                        if(!operatorView && trace==null) CrewPlaytest.Picture(view,"PairGrip",
                            new Vector3(drillSide*2.14f,2.23f,-3.91f),new Vector3(0,.52f,Boarding.StowZ));
                    }
                    if(!carried && holding && shown.Clock>1.57f)
                    {
                        carried=true;
                        if(!operatorView && trace==null) CrewPlaytest.Picture(view,"PairCarry",
                            new Vector3(drillSide*2.18f,2.31f,-4.24f),new Vector3(drillSide*1.3f,1.10f,-.52f));
                    }
                }
            }
            Verify(false,"paired boarding timeout");
        }

        // Follow the crew, close on the nearest guard and swing through the
        // ordinary input path. Neither side receives scripted casualties.
        IEnumerator TacticsChecks()
        {
            helmTest=true;
            yield return null;
            if(HasFlag("-escortTest"))
            {
                CheckEscorts();
                Application.Quit();
                yield break;
            }
            SetBoardingDrill();
            int ship=HasFlag("-brigantine") ? 4 : HasFlag("-heavy") ? 2 : 0;
            if(ship!=0)
            {
                Range.Brigs[0].Position=new Vector2(-38,0);
                Range.Brigs[ship].Position=new Vector2(13.4f,-1);
                StrikeSails(ship);
                FitRaidCrew(Range.Brigs[ship].ShipTier);
            }
            var captain=crew[LocalId];
            Verify((OnJackal ? FixtureGrapple(LocalId) : ApplyGrapple(LocalId,false)) && fight.Ship==ship,"start tactical boarding");
            for(int n=0;n<1200 && !fight.Bridged;n++) Simulate(.02f);
            Verify(fight.Bridged,"tactical crossing opens");
            if(HasFlag("-lineTest"))
            {
                CheckFiringLine();
                Application.Quit();
                yield break;
            }
            captain.Pose.Feet=gangways==null ? new Vector3(1.18f,0,Boarding.Lane) : gangways.Paths[0].Base(1);
            Verify(ApplyFirearm(LocalId,new FirearmInput { Action=FirearmAction.Select,Slot=Inventory.Melee }),"draw boarding cutlass");
            int struck=0;
            var guards=Range.Watch[fight.Ship];
            for(int tick=0;tick<1800 && !fight.Finished;tick++)
            {
                var feet=captain.Pose.Feet;
                Vector3 delta=Vector3.right;
                float nearest=float.PositiveInfinity;
                foreach(var guard in guards)
                {
                    if(guard.Health.Dead) continue;
                    var offset=crossing.Here(guard.Feet)-feet;
                    if(offset.sqrMagnitude>=nearest) continue;
                    nearest=offset.sqrMagnitude;
                    delta=offset;
                }
                bool landed=feet.x>crossing.Far(0).x+.18f;
                captain.Input.Move=tick<132 || landed && nearest<1.14f ? Vector2.zero : Vector2.up;
                var here=crossing.There(feet);
                var goal=crossing.There(feet+delta);
                // Follow the same gun lane and wheel steps as the hires.
                var approach=landed && nearest>2.1f*2.1f ? crossing.Here(OnDeck(here,goal))-feet : delta;
                captain.Input.Yaw=landed ? Bearing(approach) : 90;
                captain.LastInput=Time.time;
                if(landed && nearest<1.9f && ApplyFirearm(LocalId,new FirearmInput {
                    Action=FirearmAction.Fire, Slot=Inventory.Melee, Revision=captain.Bag.Revision,
                    Direction=(delta+Vector3.up*(1.27f-EyeHeight)).normalized })) struck++;
                Simulate(.02f);
                if(tick%250==249)
                {
                    string line="";
                    foreach(var g in guards) line+=$" {g.Health.HP}/{g.Action}@{g.Feet:F1}";
                    Debug.Log($"Tactical {tick} captain {feet:F2}/{captain.Health.HP} hands {Watch.Poses[0].Health.HP}/{Watch.Poses[1].Health.HP} watch{line}");
                }
            }
            Debug.Log($"Tactical outcome {fight.Stage}, swings {struck}, captain {captain.Health.HP}, hires {Watch.Poses[0].Health.HP}/{Watch.Poses[1].Health.HP}");
            Verify(fight.Finished && (struck>0 || captain.Health.Dead),"boarding settles through combat");
            Debug.Log("Tactical checks passed");
            Application.Quit();
        }

        void StageBoardingPractice()
        {
            if(solo) PrepareKite(false,true);
        }

        void CheckEscorts()
        {
            CheckHomeEdges();
            PrepareRaid();
            int failures=0;
            for(int fleet=0;fleet<=1;fleet++)
            for(int tier=1;tier<=9;tier++)
            {
                int code=10*fleet+tier;
                sailing.Ship=default;
                crew[LocalId].Health=default;
                for(int i=0;i<Watch.Poses.Length;i++) Watch.Poses[i].Health=default;
                Range.Reset();
                Range.Deploy(code,true);
                StrikeSails(PatrolRange.Berth(code));
                if(tier<=2 && !OnJackal)
                {
                    ChangeSoloShip(1,crew[LocalId]);
                    Shipyard.Menu.ChangeShip();
                }
                FitRaidCrew(tier);
                if(!OnJackal) AlignDrill(code);
                Verify((OnJackal ? FixtureGrapple(LocalId) : ApplyGrapple(LocalId,false)) &&
                    fight.Ship==PatrolRange.Berth(code),$"commission {code} T{PirateTier} {Living()} hires {grappleHint}");
                for(int n=0;n<1300 && !fight.Bridged;n++) Simulate(.02f);
                Verify(fight.Bridged,"boarding opens "+code);
                var guards=Range.Watch[fight.Ship];
                Verify(watchCaptain>=0 && portEscort>=0 && starboardEscort>=0 && portEscort!=starboardEscort &&
                    guards[portEscort].Rifle && (tier==1 ?
                    guards[starboardEscort].Role==PatrolRange.WatchRole.Gunner : guards[starboardEscort].Rifle),
                    "two escorts "+code);
                foreach(int i in new[]{watchCaptain,portEscort,starboardEscort})
                {
                    var g=guards[i];
                    if((g.Feet-Perimeter(i)).sqrMagnitude<.09f &&
                       g.Action==(g.Rifle ? TaskAtSea.Aim : TaskAtSea.Block)) continue;
                    Debug.Log($"PG-Test post missed {code} slot {i} {g.Action} {g.Feet:F2} goal {Perimeter(i):F2}");
                    failures++;
                }
                CheckSternSights(code);
                float landed=AuthorityFrame.Time;
                int idle=0,shots=0,sternShots=0;
                // Span length varies with hull class. Allow the leading
                // files on the widest ships to reach the defenders.
                for(int tick=0;tick<200;tick++) Simulate(.02f);
                for(int i=0;i<guards.Length;i++)
                {
                    if(guards[i].FiredAt>landed)
                    {
                        shots++;
                        if(AtStern(i) || OnQuarterdeck(i)) sternShots++;
                    }
                    if(!guards[i].Health.Disabled && guards[i].Action==TaskAtSea.Ready) idle++;
                }
                Debug.Log($"PG-Test escort {code} captain {guards[watchCaptain].Feet:F2} pair {guards[portEscort].Feet:F2} {guards[starboardEscort].Feet:F2}, shots {shots}, aft {sternShots}, idle {idle}");
                Verify(shots>0 && sternShots>0 && idle==0,"opening volley, stern fire and active watch "+code);
                CastOff();
            }
            Verify(failures==0,$"{failures} stern posts missed");
            Debug.Log("PG-Test escorts passed both fleets T1 to T9");
        }

        void CheckFiringLine()
        {
            UpdateCrossing();
            var guards=Range.Watch[fight.Ship];
            Verify(guards[watchCaptain].Action==TaskAtSea.Block && guards[portEscort].Rifle &&
                (guards[starboardEscort].Rifle || guards.Length==4),"defensive captain and correct escort weapons");
            foreach(int i in new[]{watchCaptain,portEscort,starboardEscort})
                Verify((guards[i].Feet-Perimeter(i)).sqrMagnitude<.09f,
                    $"stern post {i} at {guards[i].Feet:F2} expected {Perimeter(i):F2}");
            for(int n=0;n<=28;n++)
            {
                var point=crossing.Here(new Vector3(0,0,Mathf.Lerp(fight.QuarterFoot+.3f,fight.QuarterRim-.3f,n/28f)));
                Verify(crossing.Floor(point,out float y) &&
                    Mathf.Abs(crossing.There(new Vector3(point.x,y,point.z)).y-fight.QuarterFloor(crossing.There(point).z))<.12f,
                    $"open path up wheel steps at {n}");
            }
            if(fight.Tier==1)
            {
                // Follow a hire through the single-file gap beside the aft gun.
                var player=crew[LocalId];
                var pose=player.Pose;
                var input=player.Input;
                var saved=Watch.Poses[0];
                player.Pose.Feet=crossing.Here(new Vector3(1.42f,0,-3.81f));
                player.Input.Move=Vector2.up;
                player.Input.Yaw=Bearing(crossing.Here(Vector3.back)-crossing.Here(Vector3.zero));
                Watch.Poses[0].Feet=crossing.Here(new Vector3(1.81f,0,-4.41f));
                for(int n=0;n<8;n++) GiveWay(0,ref Watch.Poses[0],.02f);
                var clear=crossing.There(Watch.Poses[0].Feet);
                Verify(clear.z<-4.71f && fight.OpenDeck(clear),"lead the captain past the aft gun");
                Watch.Poses[0]=saved;
                player.Pose=pose;
                player.Input=input;
            }
            // Isolate a two-man file after their first volley. The closer
            // sailor is a swordsman. A second pirate can bypass him.
            int rear=portEscort,front=1;
            watchCaptain=-1;
            float start=AuthorityFrame.Time;
            invasion=start-4;
            for(int i=0;i<guards.Length;i++)
            {
                if(i!=front && i!=rear) { guards[i].Health.Damage(100); continue; }
                guards[i].Action=TaskAtSea.Fence;
                guards[i].FiredAt=start-1;
                defence[i]=new Defender { Empty=true };
            }
            ref var loader=ref guards[rear];
            guards[front].Feet=fight.Entry+Vector3.forward*1.12f;
            loader.Feet=fight.Entry-Vector3.forward*3.65f;
            var home=Watch.Poses[1].Feet;
            Watch.Poses[0].Feet=crossing.Here(fight.Entry);
            void At(float seconds)
            {
                sailing.Ship.Seconds=start+seconds;
                Defend(.02f);
            }
            At(0);
            Verify(Cutting(guards[front].Action) && loader.Action==TaskAtSea.LoadMusket,
                "nearest fights while the second reloads");
            Watch.Poses[1].Feet=crossing.Here(loader.Feet+Vector3.forward*2.4f);
            At(.1f);
            Verify(defence[rear].Empty && !defence[rear].Withdrawing && loader.Action==TaskAtSea.Rush,
                "a charge interrupts the reload outside cutlass range");
            Watch.Poses[1].Feet=home;
            At(3);
            Verify(loader.Action==TaskAtSea.LoadMusket,"restarts behind the line");
            At(3+MusketReload-.05f);
            Verify(defence[rear].Empty,"interrupted time cannot finish a cartridge");
            At(3+MusketReload+.01f);
            Verify(loader.Action==TaskAtSea.Aim && !defence[rear].Empty,"ready round gets a sight picture");
            At(3+MusketReload+.69f);
            Verify(loader.FiredAt>start && defence[rear].Empty,"real follow-up shot");
            At(4+MusketReload+.4f);
            Verify(loader.Action==TaskAtSea.LoadMusket,"second reload under cover");
            guards[front].Health.Damage(100);
            At(4+MusketReload+.5f);
            Verify(!defence[rear].Withdrawing && loader.Action==TaskAtSea.Rush,
                "surviving loader takes the lost front");
            Debug.Log("PG-Test firing line passed, escort, wheel steps, melee, charge, full reload, shot and lost cover");
        }

        IEnumerator BoardingTrial()
        {
            if(!boardingTest)
            {
                StageBoardingPractice();
                yield break;
            }
            helmTest=true;
            command.Yaw=26;
            pitch=13;
            if(bladeTest)
            {
                yield return BladeTrial();
                yield break;
            }
            bool clip=view && solo && HasFlag("-boardingClip");
            if(clip)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Film");
                GetComponent<GunView>().HideSightForCapture();
            }
            using var mix=clip ? new CannonPlaytest.Mix("Boarding") : null;
            int frame=0;
            var end=view ? new WaitForEndOfFrame() : null;
            float deadline=Time.realtimeSinceStartup+(clip ? 300 : 110);
            bool ordered=false,won=false,lost=false,walked=false,cast=false,haul=false,lay=false,storm=false;
            bool footwork=false,loading=false;
            bool liftedOff=false,climbed=false,dropped=false;
            var fleetView=view ? GetComponent<GunView>() : null;
            int pistolHands=0,bladeHands=0;
            bool ready=false,volley=false,sternVolley=false,stood=false,rush=false;
            bool lifted=false,port=false;
            float heldWater=-1;
            bool pumping=false;
            Transform plank=null;
            var gear=view ? view.Ship.Find("Boarding gear") : null;
            Phase last=Phase.Free;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return end;
                if(clip)
                {
                    bool record=HasFlag("-alignmentView")
                        ? fight.Active && fight.Ship==0 && !fight.Finished && (!fight.Bridged || fight.Clock<2.4f)
                        : fight.Active && (fight.Ship==0 || fight.Stage==Phase.Defeat) ||
                            won && !lost && fight.Stage==Phase.Free;
                    mix.Render(record);
                    if(record) BoardingPicture(frame++);
                }
                if(!CrewReady || !WatchReady(0) || Watch.Poses[1].Recruit==0) continue;
                if(!ordered && sailing.Ship.Seconds>1 && Range.Brigs[0].Position.x>0 &&
                    (!boardingFlood || Range.Brigs[0].WaterLevel>0 && Hull.Water>0))
                {
                    ordered=true;
                    if(view)
                    {
                        int count=0;
                        foreach(Transform part in gear)
                            if(part.name.EndsWith(" plank")) { count++; plank=part; }
                        Verify(count==1 && plank.localPosition==Boarding.Stow,"one plank centered on deck");
                        CrewPlaytest.Picture(view,"Stowed",new Vector3(1.24f,2.38f,-4.03f),new Vector3(0,.14f,-1.44f));
                        CrewPlaytest.Picture(view,"Hatch",new Vector3(-1.53f,1.87f,1.72f),new Vector3(0,.02f,1.91f));
                        CrewPlaytest.Picture(view,"Steps",new Vector3(1.11f,1.78f,3.22f),new Vector3(2.02f,.57f,1.23f));
                    }
                    Verify(InRangeSide==0,"no starter ship boarding prompt");
                }
                if(boardingFlood && Range.Brigs[0].Boarded)
                {
                    var target=Range.Brigs[0];
                    if(heldWater<0) heldWater=target.WaterLevel;
                    Verify(heldWater>0 && target.WaterLevel==heldWater && target.Flow==0,"boarded target stays level");
                    if(!pumping && Watch.Poses[0].Action==TaskAtSea.Bail && Hull.Water>0)
                    {
                        pumping=true;
                        if(view) CrewPlaytest.Picture(view,"PG-Test-Bailing",new Vector3(-.93f,-1,2.91f),
                            new Vector3(-1.1f,-1.62f,1.21f));
                    }
                    if(fight.Bridged) Verify(pumping && Hull.Water==0,"shipwright emptied the hold before crossing");
                }
                if(view && ordered)
                {
                    CheckDirection(plank);
                    if(fight.Stage==Phase.Muster) Verify(plank.localPosition==Boarding.Stow,"shared plank recovered");
                    for(int i=0;i<Crew.Capacity;i++)
                    {
                        if(Watch.Poses[i].Health.Dead) continue;
                        CheckGrip(displayHands.Body(i),plank,Boarding.CarrierEdge(i));
                    }
                    Verify(plank.gameObject.activeInHierarchy &&
                        gear.Find("Port steps").gameObject.activeInHierarchy &&
                        gear.Find("Starboard steps").gameObject.activeInHierarchy,"permanent boarding fittings");
                    if(fight.Ship==2 && fight.Bridged && !port)
                    {
                        port=true;
                        Verify(plank.localPosition.x< -3,"same plank deployed to port");
                        CrewPlaytest.Picture(view,"PortBridge",new Vector3(-1,4.42f,4.62f),new Vector3(-2.7f,.43f,.56f));
                    }
                }
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    Debug.Log($"Boarding {last} at {sailing.Ship.Seconds:F2}, ship {fight.Ship} side {fight.Side}, hands {Watch.Poses[0].Feet} / {Watch.Poses[1].Feet}");
                }
                if(fight.Ship==0 && fight.Active)
                {
                    if(!cast && fight.Stage==Phase.Cast && fight.Clock>Boarding.Windup+.18f)
                    {
                        cast=true;
                        if(view && boardingFlood) CrewPlaytest.Picture(view,"PG-Test-Dry",new Vector3(-.93f,-1,2.91f),
                            new Vector3(-1.1f,-1.62f,1.21f));
                        if(view) view.Capture("ChainCast");
                    }
                    if(!haul && fight.Stage==Phase.Haul && fight.Progress>.57f)
                    {
                        haul=true;
                        Verify(fight.Caught && sailing.Ship.Position.x>1,"both caught and hauling");
                        if(view) view.Capture("Hauling");
                    }
                    if(!lifted && fight.Stage==Phase.Lay && fight.Clock>1.29f)
                    {
                        lifted=true;
                        if(view)
                        {
                            Verify(plank.localPosition.y>.8f && plank.localPosition.x>1,"lift to starboard");
                            CrewPlaytest.Picture(view,"Lift",new Vector3(1.99f,3.8f,-4.35f),new Vector3(1.29f,.86f,-.8f));
                        }
                    }
                    if(!lay && fight.Stage==Phase.Lay && fight.Progress>.89f)
                    {
                        lay=true;
                        if(view) view.Capture("Laying");
                    }
                    if(!storm && fight.Stage==Phase.Storm && fight.Clock>1.54f)
                    {
                        storm=true;
                        if(view) view.Capture("Storm");
                        CrewPlaytest.Picture(view,"Crossing",new Vector3(2,3.1f,5.68f),new Vector3(4.2f,1.1f,Boarding.Lane));
                    }
                    if(fight.Stage==Phase.Lay || fight.Stage==Phase.Storm)
                    {
                        int kneeling=0,stern=0;
                        var span=new BoardingDeck(fight,AuthorityFrame,Range.Brigs[0]);
                        var guards=Range.Watch[0];
                        foreach(var h in Watch.Poses)
                            footwork|=h.Action is TaskAtSea.Circle or TaskAtSea.Dodge or TaskAtSea.GuardStep;
                        for(int j=0;j<guards.Length;j++)
                        {
                            var g=guards[j];
                            if(fleetView && !g.Health.Disabled)
                            {
                                var actor=fleetView.WatchModel(0,j);
                                if(actor.Kit.Held)
                                {
                                    Verify(actor.GunDrawn!=actor.BladeDrawn,"single visible weapon on guard "+j);
                                    Verify(actor.WatchGap<.002f,"guard wrist contact "+j);
                                    if(g.Rifle) Verify(actor.MusketDrawn && actor.Kit.Held.transform.Find("Bayonet"),"rifleman fixed socket");
                                    else if(actor.GunDrawn && g.FiredAt>0) pistolHands|=1<<j;
                                    else if(actor.BladeDrawn) bladeHands|=1<<j;
                                }
                            }
                            footwork|=g.Action is TaskAtSea.Circle or TaskAtSea.Dodge or TaskAtSea.GuardStep;
                            loading|=g.Action==TaskAtSea.LoadMusket;
                            if(g.Action==TaskAtSea.Kneel && g.Crouch(AuthorityFrame.Time)>.95f &&
                                (g.Feet-Perimeter(j)).sqrMagnitude<.03f) kneeling++;
                            // Only the authority owns the escort indices. Check
                            // the three actual poses that reached this client.
                            bool aft=g.Feet.z<=fight.QuarterRim && Mathf.Abs(g.Feet.y-fight.QuarterHeight)<.1f;
                            if(aft && g.Action==(g.Rifle ? TaskAtSea.Aim : TaskAtSea.Block)) stern++;
                            if(g.FiredAt>0 && fight.Stage==Phase.Storm)
                            {
                                if(aft) sternVolley=true;
                                else volley=true;
                            }
                            stood|=g.Action==TaskAtSea.Rise;
                            if(g.Action==TaskAtSea.Rush && !rush)
                            {
                                rush=true;
                                CrewPlaytest.Picture(view,"Countercharge",span.Here(new Vector3(-1.62f,3.84f,-.23f)),span.Here(new Vector3(.4f,.72f,.75f)));
                            }
                        }
                        if(!ready && kneeling==1 && stern==3)
                        {
                            ready=true;
                            CrewPlaytest.Picture(view,"PG-Test-Escort",span.Here(new Vector3(-.45f,2.35f,-4.95f)),
                                span.Here(new Vector3(0,1.4f,-8.75f)),1600);
                            CrewPlaytest.Picture(view,"Perimeter",span.Here(new Vector3(-1.92f,4.91f,.74f)),span.Here(new Vector3(0,.68f,.75f)));
                            CrewPlaytest.Picture(view,"Kneeling",span.Here(new Vector3(-.26f,1.27f,-.88f)),span.Here(new Vector3(1.08f,.72f,-.28f)));
                        }
                    }
                    if(fight.Stage==Phase.Victory)
                    {
                        if(!won && fight.Clock>1.45f)
                        {
                            if(view && HasFlag("-meleeTest"))
                            {
                                int wounds=0;
                                bool finishingCut=false;
                                for(int i=0;i<Range.Watch[0].Length;i++)
                                {
                                    int visible=GetComponent<GunView>().WatchModel(0,i).VisibleCuts;
                                    var guard=Range.Watch[0][i];
                                    wounds+=visible;
                                    finishingCut|=visible>0 && guard.Health.Dead && guard.Wounds.Latest.Key==TrialCut.Key;
                                }
                                Debug.Log($"Visible boarding cuts {wounds}, finishing cut {finishingCut}");
                                Verify(finishingCut,"known boarding cut remains on fallen defender");
                            }
                            CrewPlaytest.Picture(view,"Victory",new Vector3(3,2.66f,3.88f),new Vector3(6.8f,1.04f,Boarding.Lane));
                            won=true;
                        }
                        if(view && !solo) ObservePeerClimb(ref liftedOff,ref climbed,ref dropped);
                        if(LocalFeet.x>5) walked=true;
                        if(!fight.Recalling && fight.Clock>4.6f && LocalId==fight.Captain)
                        {
                            Verify(walked,"player crossed bridge");
                            OrderGrapple();
                        }
                    }
                }
                if(fight.Stage==Phase.Defeat && fight.Clock>.4f && !lost)
                {
                    lost=true;
                    Verify(LocalHealth.Dead,"wiped out");
                    Verify(Range.Watch[2][0].Action==TaskAtSea.Cheer,"enemy cheer");
                    var span=new BoardingDeck(fight,AuthorityFrame,Range.Brigs[fight.Ship]);
                    CrewPlaytest.Picture(view,"Defeat",span.Here(new Vector3(-6.5f,3.3f,2.1f)),span.Here(new Vector3(0,1,2.1f)));
                }
                if(lost && !fight.Active && !LocalHealth.Dead)
                {
                    if(boardingFlood)
                    {
                        var target=Range.Brigs[0];
                        Verify(pumping && heldWater>0 && target.WaterLevel>heldWater,"target floods again after release");
                        Debug.Log($"PG-Test crew pumped 57.5 L to zero, target held {heldWater:P2}, then rose to {target.WaterLevel:P2}");
                    }
                    if(view && !solo)
                    {
                        Verify(liftedOff && climbed && dropped,$"peer climb {liftedOff} up {climbed} down {dropped}");
                        Debug.Log("PG-Test observed network quarterdeck ascent and descent");
                    }
                    Verify(won && cast && haul && lifted && lay && storm && (!view || port),"full sequence");
                    Debug.Log($"Boarding perimeter {ready}, opening fire {volley}, stern fire {sternVolley}, rose {stood}, charged {rush}");
                    Debug.Log($"Boarding footwork {footwork}, loading behind the line {loading}");
                    Verify(ready && volley && sternVolley && stood && rush,"kneeling file, stern fire and charge");
                    if(fleetView)
                    {
                        Debug.Log($"PG-Test guard masks after fire {pistolHands}, melee {bladeHands}");
                        Verify((pistolHands&bladeHands)!=0,"a firing guard switched to melee");
                    }
                    Verify(worstGap<.04f,"crew's hands on the plank");
                    Debug.Log("Boarding test passed, both hooks, tow, crossing, victory, release, port reversal, defeat and ransom");
                    Application.Quit();
                    yield break;
                }
            }
            Verify(false,"boarding timeout "+fight.Stage);
        }

        void BoardingPicture(int frame)
        {
            if(HasFlag("-alignmentView"))
            {
                // A continuous shot from the same place shows the change in
                // closing speed without a camera cut between cast and haul.
                CrewPlaytest.Picture(view,$"Film/Frame{frame:0000}",
                    new Vector3(5.4f,12.5f,-10),new Vector3(5.4f,.7f,1),1600);
                return;
            }
            var span=new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship]);
            Vector3 OnBrig(float x,float y,float z) => span.Here(new Vector3(x,y,z));
            var from=new Vector3(1.56f,2.85f,5.65f);
            var at=new Vector3(4.13f,1.22f,Boarding.Lane);
            if(fight.Stage==Phase.Free || fight.Stage==Phase.Lay || fight.Stage==Phase.Muster && fight.Clock<.3f)
            {
                var lift=new Boarding.Lift(fight.Stage==Phase.Lay ? fight.Clock : 0);
                from=new Vector3(1.94f,3.22f,-4.75f+lift.Carry*2.67f);
                at=new Vector3(.18f+1.1f*lift.Shift+.44f*lift.Carry+lift.Throw*1.18f,.71f+lift.Raise*.44f,lift.Z);
            }
            else if(fight.Stage==Phase.Muster || fight.Stage==Phase.Cast)
            {
                float flight=Mathf.SmoothStep(0,1,(fight.Clock-Boarding.Windup)/Boarding.Flight);
                from=new Vector3(2.12f,1.98f,4.64f+flight*1.58f);
                at=new Vector3(2.58f+flight*3.71f,1.23f+flight*.55f,Boarding.Lane);
            }
            if(fight.Stage==Phase.Haul)
            {
                from=new Vector3(2.09f,2.47f,4.85f);
                at=Vector3.Lerp(new Vector3(2,1.05f,Boarding.Lane),span.End,.15f);
            }
            if(fight.Stage==Phase.Haul && fight.Progress>.37f)
            {
                from=OnBrig(-1.92f,4.91f,.74f);
                at=OnBrig(0,.68f,.75f);
            }
            if(fight.Stage==Phase.Haul && fight.Progress>.75f)
            {
                from=OnBrig(-.44f,1.44f,-.93f);
                at=OnBrig(1.08f,.72f,-.28f);
            }
            if(fight.Stage==Phase.Storm && fight.Clock>2.21f)
            {
                from=OnBrig(-1.62f,3.84f,-.23f);
                at=OnBrig(.4f,.72f,.75f);
            }
            if(fight.Stage==Phase.Victory)
            {
                from=OnBrig(-1.38f,2.39f,-1.98f);
                at=OnBrig(.35f,1,.75f);
            }
            if(fight.Stage==Phase.Defeat)
            {
                from=OnBrig(-6.5f,3.3f,2.1f);
                at=OnBrig(0,1,2.1f);
            }
            var camera=Camera.main;
            float saved=camera.nearClipPlane;
            camera.nearClipPlane=.64f;
            CrewPlaytest.Picture(view,$"Film/Frame{frame:0000}",from,at);
            camera.nearClipPlane=saved;
        }

        IEnumerator GrappleChecks()
        {
            helmTest=true;
            yield return null;
            var sailor=crew[LocalId];
            for(int side=-1;side<=1;side+=2)
            {
                var fitted=new Boarding { Side=side };
                fitted.Begin(Phase.Lay);
                // Sample the bottom and the inboard end through the whole
                // carry, including the frames between the two high poses.
                for(int tick=0;tick<=248;tick++)
                {
                    fitted.Clock=tick*.01f;
                    var lift=new Boarding.Lift(fitted.Clock);
                    var centre=lift.Position(side);
                    var end=centre+lift.Rotation(side)*new Vector3(0,0,-side*Boarding.Length*.5f);
                    var bottom=end-lift.Rotation(side)*Vector3.up*Boarding.Thickness;
                    Verify(bottom.y>=-.001f,"plank stays above the deck");
                    float dz=Mathf.Max(0,Mathf.Abs(end.z)-Boarding.HalfWidth);
                    float dx=Mathf.Max(0,side*end.x);
                    Verify(dx*dx+dz*dz>.51f*.51f,"plank clears the mast");
                    for(int i=0;i<2;i++)
                    {
                        var worker=fitted.WorkPosition(i);
                        Verify(worker.sqrMagnitude>.73f*.73f,"carrier clears the mast");
                        if(worker.z>.78f) Verify(worker.x*side>1.08f,"carrier clears hold handrail");
                    }
                }
                var motion=new DeckLayout.Motion();
                // Test the new strip of solid deck and then the opening beside it.
                var lip=new Vector3(side*.72f,0,1.8f);
                motion.Step(ref lip,Vector3.zero,0,.02f);
                Verify(lip.y==0,"solid decking beside narrowed hatch");
                motion.Step(ref lip,-side*Vector3.right,0,.02f);
                Verify(lip.y<0,"enter hold inside the new rim");
                motion=default;
                var feet=new Vector3(side*1.23f,0,Boarding.Lane);
                for(int n=0;n<18;n++) motion.Step(ref feet,side*Vector3.right,0,.02f);
                Verify(feet.y>.8f && Mathf.Abs(feet.x)<Boarding.Rail,"climb permanent steps and stop at rail");
                for(int n=0;n<13;n++) motion.Step(ref feet,-side*Vector3.right,0,.02f);
                Verify(feet.y==0,"step back down");
                feet=Boarding.Stow;
                feet.y=0;
                motion.Step(ref feet,Vector3.zero,0,.02f);
                Verify(feet.y==Boarding.Thickness,"walk on stowed plank");
                fitted=default;
                Verify(fitted.Footing(feet.x-side*.64f,feet.z)==Boarding.Thickness &&
                    fitted.Footing(feet.x,feet.z-.64f)==0,"stowed plank runs athwartships");
                fitted.Side=side;
                fitted.Begin(Phase.Lay);
                fitted.Clock=Boarding.LiftAt+.01f;
                Verify(fitted.Footing(.64f,feet.z)==0 && fitted.Footing(-.64f,feet.z)==0,
                    "both halves leave the deck together");
            }
            CheckApproaches();
            CheckSailWindow();
            Range.Brigs[0].Position=new Vector2(-12,0);
            StrikeSails(0);
            sailor.Pose.Feet=new Vector3(-1.72f,0,Boarding.Post(1));
            Verify(InRangeSide==0 && !ApplyGrapple(LocalId,false) && !StationLocked,"no hire, no grapple");
            Hands.Hire(Hands.Offers[0]);
            Watch.Sync(Hands,Battery,Hull);
            var healthy=Watch.Poses[0].Health;
            Watch.Poses[0].Health.Damage(100);
            Verify(!FixtureGrapple(LocalId),"a dead hire cannot take a chain");
            Watch.Poses[0].Health=healthy;
            Verify(FixtureGrapple(LocalId),"pair order at forward port rack");
            for(int i=0;i<400 && !fight.Caught;i++) Simulate(.02f);
            Verify(fight.Caught && WorkingCaptain(LocalId) && fight.CaptainPost==1 &&
                Watch.Poses[0].Feet==fight.Station(0),"forward captain shares both throws with aft hire");
            Range.Brigs[0].FounderedAt=AuthorityFrame.Time;
            Simulate(.02f);
            Verify(!fight.Active && !StationLocked && sailor.Motion.Blocked!=null,"interrupted captain released");
            Range.Reset();
            Range.Brigs[0].Position=new Vector2(12,0);
            StrikeSails(0);
            Verify(!FixtureGrapple(LocalId),"wrong rail with one hire");
            sailor.Pose.Feet=new Vector3(1.72f,0,Boarding.Post(0));
            Verify(FixtureGrapple(LocalId),"paired grapple at rack");
            Verify(!ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=-1}),"occupied hands");
            for(int i=0;i<1100 && !fight.Bridged;i++) Simulate(.02f);
            Verify(fight.Bridged && fight.Caught && !WorkingCaptain(LocalId),"paired crossing");
            Verify(Mathf.Abs(sailor.Pose.Feet.z-Boarding.Lane-fight.CaptainLane)<.01f &&
                Mathf.Abs(Mathf.DeltaAngle(sailor.Pose.Yaw,90))<1,"captain finishes facing the steps");
            // Use the normal equipment and cutlass trace against the last defender.
            var guards=Range.Watch[0];
            for(int i=0;i<guards.Length;i++) guards[i].Health.Damage(i==2 ? 75 : 100);
            BeginMorale(guards);
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=Inventory.Melee}),"draw cutlass");
            sailor.Input.Move=Vector2.up;
            sailor.Input.Yaw=90;
            sailor.LastInput=Time.time;
            for(int i=0;i<84;i++)
            {
                Simulate(.02f);
                if(advance[0]<.74f)
                    Verify(Vector3.Distance(sailor.Pose.Feet,Watch.Poses[0].Feet)>=2*CharacterBody.Radius,
                        "partner leaves room for immediate crossing");
            }
            sailor.Input.Move=default;
            // The escort now holds the stern. Put the last defender in reach
            // for this isolated finish after checking the actual crossing.
            guards[2].Feet=crossing.There(sailor.Pose.Feet+Vector3.right*1.05f);
            guards[2].Action=TaskAtSea.Ready;
            var mark=crossing.Here(guards[2].Feet+Vector3.up);
            var aim=mark-sailor.Pose.Feet-Vector3.up*EyeHeight;
            Debug.Log($"Captain on deck at {sailor.Pose.Feet}, defender {mark}, reach {aim.magnitude}");
            Verify(ApplyFirearm(LocalId,new FirearmInput { Action=FirearmAction.Fire,Slot=Inventory.Melee,
                Revision=sailor.Bag.Revision,Direction=aim.normalized }),"cut on enemy deck");
            for(int i=0;i<26;i++) Simulate(.02f);
            Verify(fight.Stage==Phase.Victory && guards[2].Health.Dead,"captain strikes final blow");
            Range.Brigs[0].FounderedAt=AuthorityFrame.Time;
            Simulate(.02f);
            Verify(!fight.Active && !Range.Brigs[0].Boarded,"sinking breaks the chains");
            Range.Reset();
            Range.Brigs[0].Position=sailing.Ship.Position+new Vector2(-13,0);
            StrikeSails(0);
            sailor.Pose.Feet=HelmStance;
            ApplyHelm(LocalId,new Sailing.Request { Order=Sailing.Order.Take,Turn=sailing.Ship.Turn });
            Verify(Piloting && !FixtureGrapple(LocalId) && Piloting,"one hire needs a captain at a rack");
            ReleaseSailor(LocalId,sailor);
            sailor.Pose.Feet=new Vector3(-1.72f,0,Boarding.Post(0));
            Verify(FixtureGrapple(LocalId),"pair order before flooding");
            ApplyGun(LocalId,new GunBattery.Request { Index=2,Kind=GunBattery.Action.Take,Turn=Battery.Guns[2].Turn });
            Verify(Battery.Held(LocalId)<0,"cannot take cannon during boarding");
            bool both=false,working=false;
            for(int i=0;i<2300 && !fight.Bridged;i++)
            {
                Simulate(.02f);
                if(!both && fight.Caught)
                {
                    both=true;
                    Drill(new Vector3(.7f,0,-4.65f));
                }
                working|=Watch.Poses[0].Action==TaskAtSea.Repair;
            }
            Debug.Log($"After leak: {fight.Stage}, water {Hull.Water}, leaks {Hull.Leaks}, hand {Watch.Poses[0].Feet}");
            Verify(both && working && Hull.Leaks==0 && Hull.Water==0 && fight.Bridged,"hire patches, bails dry and resumes with captain");
            CastOff();
            sailor.Pose.Feet=new Vector3(.7f,0,-4.65f);
            ApplyGun(LocalId,new GunBattery.Request { Index=2,Kind=GunBattery.Action.Take,Turn=Battery.Guns[2].Turn });
            Verify(Battery.Held(LocalId)==2,"gun released after interruption");
            Battery.Release(LocalId);
            Hands.Hire(Hands.Offers[1]);
            Watch.Sync(Hands,Battery,Hull);
            // A single living hire can occupy either berth. Losing the
            // partner before landing must release the captain's controls.
            var first=Watch.Poses[0];
            var second=Watch.Poses[1];
            Watch.Poses[0].Health.Damage(100);
            sailor.Pose.Feet=new Vector3(-1.72f,0,Boarding.Post(1));
            Verify(FixtureGrapple(LocalId) && fight.HirePost(1)==0,"second berth takes the aft chain");
            for(int i=0;i<550 && fight.Stage!=Phase.Lay;i++) Simulate(.02f);
            Verify(fight.Stage==Phase.Lay && WorkingCaptain(LocalId),"surviving hire reaches paired lift");
            Watch.Poses[1].Health.Damage(100);
            Simulate(.02f);
            Verify(!fight.Active && !StationLocked && !Range.Brigs[0].Boarded,"lost partner releases the order");
            Watch.Poses[0]=first;
            Watch.Poses[1]=second;
            sailor.Pose.Feet=HelmStance;
            ApplyHelm(LocalId,new Sailing.Request { Order=Sailing.Order.Take,Turn=sailing.Ship.Turn });
            Verify(Piloting && FixtureGrapple(LocalId) && !Piloting && !WorkingCaptain(LocalId),
                "two hires take both chains from a helm order");
            CastOff();
            for(int tier=0;tier<3;tier++) CheckMovingGrapple(tier);
            Debug.Log("Grapple checks passed");
            Application.Quit();
        }

        static void CheckApproaches()
        {
            foreach(int side in new[]{-1,1})
            foreach(int ahead in new[]{-1,1})
            foreach(int angle in new[]{-43,43})
            foreach(bool moored in new[]{true,false})
            {
                var ship=new Sailing.State {Heading=359};
                var enemy=PatrolBrig.Fresh();
                enemy.Position=new Vector2(side*13,angle>0 ? -4 : 4);
                enemy.Heading=ship.Heading+angle+(ahead<0 ? 180 : 0);
                var order=new Boarding {Side=side,Ahead=ahead};
                var approach=new BoardingApproach(order,ship,enemy,moored,null);
                float Gap() => Mathf.Abs(Mathf.DeltaAngle(ship.Heading,enemy.Heading+(ahead<0 ? 180 : 0)));
                order.Begin(Phase.Muster);
                for(int i=0;i<50;i++) approach.Step(ref ship,ref enemy,order,.02f);
                float first=43-Gap();
                Verify(first>0 && first<2,"gentle first second across north");
                order.Begin(Phase.Cast,Boarding.CastSeconds);
                order.Clock=Boarding.CastSeconds;
                approach.Step(ref ship,ref enemy,order,.02f);
                float caught=Gap();
                Verify(43-first-caught>first*Boarding.Flight,"faster during hook flight");
                order.Begin(Phase.Haul,approach.HaulSeconds);
                approach.Step(ref ship,ref enemy,order,.02f);
                Verify(Mathf.Abs(caught-Gap())<.001f,"no jump on catch");
                order.Clock=approach.HaulSeconds;
                approach.Step(ref ship,ref enemy,order,.02f);
                order.Alongside(enemy,out var centre,out _);
                Verify(Gap()<.001f && Vector2.Distance(centre,ship.Position)<.001f,"centred on the chosen rail");
            }
            Debug.Log("PG-Test 16 angled approaches passed");
        }

        void CheckSailWindow()
        {
            ref var brig=ref Range.Brigs[0];
            brig.Position=new Vector2(12,0);
            for(int p=1;p<=4;p++)
            for(int n=1;n<=4;n++)
            {
                Verify(!Boarding.Find(sailing.Ship,Range,out _),"one working sail prevents boarding");
                Verify(SailPlaytest.Cut(Range,p,n,10*p),"cloth hit "+p+"/"+n);
            }
            Verify(Boarding.Find(sailing.Ship,Range,out _),"all four sails down");
            Range.Tear(0,1,Vector2.zero,75); // A redundant hit must not reset the timer.
            Range.MendSails(0,190,150);
            Range.MendSails(0,193.75f,3.75f);
            Verify(Range.SailsDown(0),"180 seconds must pass before the four seconds of work");
            brig.Boarded=true;
            Range.MendSails(0,198,4.25f);
            Verify(Range.SailsDown(0),"no mending during a grapple");
            brig.Boarded=false;
            Range.MendSails(0,198.25f,.25f);
            Verify(brig.Fore.Health==100 && !Boarding.Find(sailing.Ship,Range,out _),"first mend closes boarding");
            for(int n=1;n<=4;n++) Verify(SailPlaytest.Cut(Range,1,n,199),"restored cloth can be struck");
            Range.MendSails(0,203,4);
            Verify(Range.SailsDown(0),"second sail waits for its own deadline");
            Range.MendSails(0,204,1);
            Verify(brig.ForeTop.Health==100 && brig.Fore.Health==0,"redestruction starts a new timer");
            Range.Reset();
            Range.Tear(0,1,Vector2.one,210);
            Range.MendSails(0,400,190);
            Verify(brig.Fore.Hits==1,"new watch inherits no repair jobs");
            Range.Reset();
            Debug.Log("PG-Test independent sail clocks, interruption, repeat hit and reset passed");
        }

        void VerifyAligned()
        {
            fight.Alongside(Range.Brigs[fight.Ship],out var centre,out var heading,gangways);
            Verify(Vector2.Distance(sailing.Ship.Position,centre)<.01f &&
                Mathf.Abs(Mathf.DeltaAngle(sailing.Ship.Heading,heading))<.01f,"parallel at plank placement");
        }

        void CheckMovingGrapple(int tier)
        {
            Range.Reset();
            Range.Deploy(tier+1);
            sailing=new Sailing();
            Enemy=new PatrolBattery();
            ref var lead=ref Range.Brigs[1];
            lead.Heading=6;
            lead.Position=new Vector2(14,0)+PatrolBrig.Forward(6)*(58*tier);
            lead.TurnRate=0;
            lead.Speed=4;
            Range.LineUp();
            sailing.Ship.Speed=3;
            Simulate(.02f);
            int ship=2*tier+1;
            StrikeSails(ship);
            if(tier==2)
            {
                Verify(!ApplyGrapple(LocalId,false) && InRangeSide==0,"Jackal cannot board T3");
                FitRaidCrew(3);
            }
            Verify((OnJackal ? FixtureGrapple(LocalId) : ApplyGrapple(LocalId,false)) && fight.Ship==ship,"moving target "+ship);
            var shots=System.Array.ConvertAll(Enemy.Guns,gun=>gun.Shot);
            var anchor=Range.Brigs[ship].Position;
            float heading=Range.Brigs[ship].Heading;
            var start=Range.Watch[ship][1].Feet;
            Simulate(.02f);
            Verify(sailing.Ship.Heading>0 && sailing.Ship.Heading<.1f && Range.Brigs[ship].Heading<heading,
                "both hulls ease into alignment on the first tick");
            Verify(Vector3.Distance(start,Range.Watch[ship][1].Feet)>.02f*2.8f,"defenders sprint to the rail");
            for(int j=0;j<1400 && !fight.Bridged;j++) Simulate(.02f);
            Verify(fight.Bridged && Range.Brigs[ship].Position!=anchor,"both ships hauled "+ship);
            VerifyAligned();
            anchor=Range.Brigs[ship].Position;
            for(int g=PatrolBattery.Start(tier);g<PatrolBattery.Start(tier+1);g++)
                Verify(Enemy.Guns[g].Shot==shots[g],"no new shot after grapple "+g);
            var defenders=Range.Watch[ship];
            int ready=0;
            for(int i=0;i<defenders.Length;i++)
                if(AtStern(i) ? defenders[i].Action is TaskAtSea.Block or TaskAtSea.Aim :
                    defenders[i].Action==TaskAtSea.Kneel) ready++;
            Debug.Log($"Moving boarding check tier {tier+1}, {ready}/{defenders.Length} in position before crossing");
            Verify(ready>=defenders.Length/2,"perimeter on moving ship "+ship);
            CastOff();
            Simulate(.02f);
            Verify(Vector2.Distance(Range.Brigs[ship].Position,anchor)<.1f,"no jump on release");
            for(int j=0;j<10;j++) Simulate(.02f);
            Verify(Range.Brigs[ship].Position!=anchor,"patrol underway "+ship);
        }
    }
}
