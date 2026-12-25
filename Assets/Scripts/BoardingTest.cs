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
        readonly bool soloBoardingTest=HasFlag("-soloBoardingTest");
        readonly int drillSide=HasFlag("-portBoarding") ? -1 : 1;
        int trialStep;
        float trialClock;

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
            if(worker==null || fight.Stage!=Phase.Lay || fight.LiftAge<Boarding.LiftAt ||
                fight.LiftAge>Boarding.ReleaseAt) return;
            if(edge==0) Verify(worker.Root.forward.x*fight.Side>.99f &&
                (plank.position.x-worker.Root.position.x)*fight.Side>0,"captain pushes from the inboard end");
            else Verify(edge*(worker.Root.position.z-plank.position.z)>Boarding.HalfWidth &&
                edge*worker.Root.forward.z<-.95f,"carrier faces inward from assigned edge");
            float Gap(Vector3 grip,int hand)
            {
                var p=plank.InverseTransformPoint(grip);
                if(edge==0) return new Vector3(p.x-hand*fight.Side*Boarding.EndGrip,p.y-Boarding.CleatHeight,
                    (p.z+fight.Side*Boarding.EndCleat)*Boarding.Length).magnitude;
                return new Vector3(p.x+edge*Boarding.Handle,p.y+Boarding.HandleDepth,
                    Mathf.Abs(p.z)*Boarding.Length-Boarding.GripWidth).magnitude;
            }
            float gap=Mathf.Max(Gap(worker.CastingHand,1),Gap(worker.ThrowHand,-1));
            if(gap>worstGap+.001f)
            {
                worstGap=gap;
                Debug.Log($"Boarding grip gap {gap:F4}m at {fight.Clock:F2}s");
            }
        }

        void SetBoardingDrill()
        {
            Range.Brigs[0].Position=new Vector2(13.4f,-1);
            Hands.Hire(Hands.Offers[0]);
            Hands.Hire(Hands.Offers[1]);
            Watch.Sync(Hands,Battery,Hull);
            // Leave both long edges free when the hands return from the racks.
            foreach(var entry in crew)
                entry.Value.Pose.Feet=new Vector3(entry.Key==1 ? .46f : 2,0,-3.35f);
            if(!solo) SendRoster();
        }

        // Only the authority stages the ships and the last casualties. Clients
        // submit real orders and check the replicated phases and surviving crews.
        void StageBoarding()
        {
            if(crew.Count<(solo ? 1 : 2)) return;
            trialClock+=Time.fixedDeltaTime;
            if(trialStep==0)
            {
                Verify(!Boarding.Find(sailing.Ship,Range,out _),"distant target");
                SetBoardingDrill();
                Verify(Boarding.Find(sailing.Ship,Range,out var target) && target.Ship==0 && target.Side==1,"starboard reach");
                trialStep++;
            }
            if(trialStep==1 && fight.Active)
            {
                Verify(!ApplyGrapple(fight.Captain,false),"duplicate grapple");
                Verify(Range.Brigs[0].Boarded && sailing.Ship.Pilot==0,"stations released");
                trialStep++;
            }
            if(trialStep==2 && fight.Stage==Phase.Storm && fight.Clock>=5.25f)
            {
                Debug.Log($"Boarding rush {advance[0]} / {advance[1]} HP {Watch.Poses[0].Health.HP} / {Watch.Poses[1].Health.HP}");
                Verify(advance[0]>=1 && advance[1]>=1,"both hires crossed");
                bool struck=false;
                foreach(var g in Range.Watch[0]) struck|=g.Health.HP<100;
                Verify(struck,"boarding cutlass damage");
                foreach(var pair in crew)
                    if(pair.Key==fight.Captain) pair.Value.Pose.Feet=new Vector3(1.2f,0,Boarding.Lane);
                for(int i=0;i<Range.Watch[0].Length;i++) Range.Watch[0][i].Health.Damage(100);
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
            if(trialStep==3 && !fight.Active)
            {
                Verify(!Range.Brigs[0].Boarded,"cast off");
                Range.Brigs[2].Position=sailing.Ship.Position+new Vector2(-13,1);
                Range.Brigs[2].Heading=180;
                Verify(Boarding.Find(sailing.Ship,Range,out var other) && other.Side==-1 && other.Ahead==-1,"opposing port approach");
                trialStep++;
                trialClock=0;
            }
            if(trialStep==4 && trialClock>2.25f)
            {
                ulong captain=0;
                foreach(var pair in crew) { captain=pair.Key; break; }
                Verify(ApplyGrapple(captain,false),"repeat boarding");
                foreach(var sailor in crew.Values) sailor.Health.Damage(100);
                trialStep++;
                trialClock=0;
            }
            if(trialStep==5 && trialClock>11 && fight.Bridged)
            {
                foreach(var sailor in crew.Values) Verify(sailor.Health.Dead,"respawn held");
                for(int i=0;i<2;i++) Watch.Poses[i].Health.Damage(100);
                trialStep++;
            }
        }

        void SetSoloDrill(Sailor captain)
        {
            Range.Brigs[0].Position=new Vector2(drillSide*13.4f,-1);
            captain.Pose.Feet=new Vector3(drillSide*1.55f,0,Boarding.Post(0));
            Inventory.Move(Chest,0,captain.Bag,2);
        }

        // Same camera, route, equipment and control handoff as an actual G
        // order. A second human can observe the operator from the deck.
        IEnumerator SoloBoardingTrial()
        {
            if(solo) SetSoloDrill(crew[LocalId]);
            bool operatorView=LocalId==1;
            command.Yaw=operatorView ? drillSide*90 : 16;
            pitch=operatorView ? 28 : 6;
            if(!soloBoardingTest) yield break;
            helmTest=true;
            bool clip=view && solo && HasFlag("-boardingClip");
            if(clip)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Film");
                GetComponent<GunView>().HideSightForCapture();
            }
            using var mix=clip ? new CannonPlaytest.Mix("Solo") : null;
            var end=view ? new WaitForEndOfFrame() : null;
            int frame=0,mask=0;
            bool ordered=false,gripped=false,carried=false;
            float deadline=Time.realtimeSinceStartup+(clip ? 280 : 48);
            var last=Phase.Free;
            var plank=view ? view.Ship.Find("Boarding gear/Boarding plank") : null;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return end;
                if(clip)
                {
                    mix.Render(sailing.Ship.Seconds>.42f);
                    if(sailing.Ship.Seconds>.42f) view.Capture($"Film/Frame{frame++:0000}");
                }
                if(!crew.TryGetValue(1,out var captain)) continue;
                if(operatorView && !ordered && sailing.Ship.Seconds>1 && InRangeSide==drillSide && captain.Pose.Feet.x*drillSide>1.4f)
                {
                    OrderGrapple();
                    ordered=true;
                }
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    Debug.Log($"Boarding {last} frame {frame}, feet {captain.Pose.Feet}");
                    if(last==Phase.Cast)
                    {
                        Verify(WorkingCaptain(LocalId)==operatorView && WorkingCaptain(1),"only operator takes the rack");
                        Verify(fight.Casting==(mask==0 ? 1 : 2),"sequential throws");
                        mask|=fight.Casting;
                    }
                }
                if(fight.Bridged && fight.Clock>.72f)
                {
                    Verify(mask==3 && !WorkingCaptain(LocalId) && !StationLocked &&
                        (!view || !operatorView || firstPerson!=null && !firstPerson.Root.gameObject.activeSelf),"captain released at landing");
                    Verify((!view || gripped && carried) && worstGap<.04f,"both hands on the narrow end");
                    Debug.Log("Solo boarding passed");
                    Application.Quit();
                    yield break;
                }
                if(view)
                {
                    CheckDirection(plank);
                    var worker=operatorView ? firstPerson : captain.Figure?.Rig;
                    CheckGrip(worker,plank,0);
                    if(fight.Stage==Phase.Lay && worker!=null)
                    {
                        if(!gripped && fight.LiftAge>=Boarding.LiftAt)
                        {
                            gripped=true;
                            if(!operatorView) CrewPlaytest.Picture(view,"EndGrip",
                                new Vector3(drillSide*.1f,1.7f,-3.95f),new Vector3(-drillSide*1.28f,.55f,-1.82f));
                        }
                        if(!carried && fight.LiftAge>1.54f)
                        {
                            carried=true;
                            if(!operatorView) CrewPlaytest.Picture(view,"EndCarry",
                                new Vector3(drillSide*2.18f,2.31f,-4.24f),new Vector3(drillSide*1.3f,1.49f,-1.25f));
                        }
                    }
                }
            }
            Verify(false,"solo boarding timeout");
        }

        IEnumerator BoardingTrial()
        {
            if(!boardingTest)
            {
                if(solo)
                {
                    SetBoardingDrill();
                    Inventory.Move(Chest,0,crew[LocalId].Bag,2);
                }
                command.Yaw=26;
                pitch=13;
                yield break;
            }
            helmTest=true;
            command.Yaw=26;
            pitch=13;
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
            bool ready=false,volley=false,stood=false,rush=false;
            bool lifted=false,port=false;
            Transform plank=null;
            var gear=view ? view.Ship.Find("Boarding gear") : null;
            Phase last=Phase.Free;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return end;
                if(clip)
                {
                    bool record=fight.Active && (fight.Ship==0 || fight.Stage==Phase.Defeat) ||
                        won && !lost && fight.Stage==Phase.Free;
                    mix.Render(record);
                    if(record) BoardingPicture(frame++);
                }
                if(!CrewReady || !WatchReady(0) || Watch.Poses[1].Recruit==0) continue;
                if(!ordered && sailing.Ship.Seconds>1 && Range.Brigs[0].Position.x>0)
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
                    if(LocalId==1) OrderGrapple();
                }
                if(view && ordered)
                {
                    CheckDirection(plank);
                    if(fight.Stage==Phase.Muster) Verify(plank.localPosition==Boarding.Stow,"shared plank recovered");
                    bool single=AvailableHands()!=3;
                    for(int i=0;i<Crew.Capacity;i++)
                    {
                        if(Watch.Poses[i].Health.Dead) continue;
                        CheckGrip(displayHands.Body(i),plank,single || i==1 ? 1 : -1);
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
                        if(view) view.Capture("ChainCast");
                    }
                    if(!haul && fight.Stage==Phase.Haul && fight.Progress>.57f)
                    {
                        haul=true;
                        Verify(fight.Caught==3 && sailing.Ship.Position.x>1,"both caught and hauling");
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
                        int kneeling=0;
                        var span=new BoardingDeck(fight,AuthorityFrame,Range.Brigs[0]);
                        var guards=Range.Watch[0];
                        for(int j=0;j<guards.Length;j++)
                        {
                            var g=guards[j];
                            if(g.Action==TaskAtSea.Kneel && g.Crouch(AuthorityFrame.Time)>.95f &&
                                (g.Feet-Perimeter(j)).sqrMagnitude<.03f) kneeling++;
                            volley|=g.FiredAt>0;
                            stood|=g.Action==TaskAtSea.Rise;
                            if(g.Action==TaskAtSea.Rush && !rush)
                            {
                                rush=true;
                                CrewPlaytest.Picture(view,"Countercharge",span.Here(new Vector3(-1.62f,3.84f,-.23f)),span.Here(new Vector3(.4f,.72f,.75f)));
                            }
                        }
                        if(!ready && kneeling==guards.Length)
                        {
                            ready=true;
                            CrewPlaytest.Picture(view,"Perimeter",span.Here(new Vector3(-1.92f,4.91f,.74f)),span.Here(new Vector3(0,.68f,.75f)));
                            CrewPlaytest.Picture(view,"Kneeling",span.Here(new Vector3(-.26f,1.27f,-.88f)),span.Here(new Vector3(1.08f,.72f,-.28f)));
                        }
                    }
                    if(fight.Stage==Phase.Victory)
                    {
                        if(!won && fight.Clock>1.45f)
                        {
                            CrewPlaytest.Picture(view,"Victory",new Vector3(3,2.66f,3.88f),new Vector3(6.8f,1.04f,Boarding.Lane));
                            won=true;
                        }
                        if(LocalFeet.x>5) walked=true;
                        if(fight.Clock>4.6f && LocalId==fight.Captain)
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
                    Verify(won && cast && haul && lifted && lay && storm && (!view || port),"full sequence");
                    Debug.Log($"Boarding perimeter {ready}, musket fire {volley}, rose {stood}, charged {rush}");
                    Verify(ready && volley && stood && rush,"kneeling fire and charge");
                    Verify(worstGap<.04f,"crew's hands on the plank");
                    Debug.Log("Boarding test passed, both hooks, tow, crossing, victory, release, port reversal, defeat and recovery");
                    Application.Quit();
                    yield break;
                }
            }
            Verify(false,"boarding timeout "+fight.Stage);
        }

        void BoardingPicture(int frame)
        {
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
                // Walk the mirrored solo lift through both short ends. The
                // same cleat must stay beneath the hands even at full pitch.
                fitted.Begin(Phase.Lay,Boarding.CaptainSeconds);
                for(int tick=0;tick<=248;tick++)
                {
                    fitted.Clock=tick*.01f*Boarding.CaptainSeconds/Boarding.PlankSeconds;
                    var lift=new Boarding.Lift(fitted.LiftAge,true);
                    var feetAtEnd=fitted.CaptainPosition(0);
                    var centre=lift.Position(side);
                    var rotation=lift.Rotation(side);
                    var corner=centre+rotation*new Vector3(0,-Boarding.Thickness,-side*Boarding.Length*.5f);
                    Verify(corner.y>=-.001f && feetAtEnd.sqrMagnitude>.73f*.73f,"solo lift clears deck and mast");
                    if(Mathf.Abs(centre.z)<1.04f)
                        Verify(centre.x*side>1.38f && feetAtEnd.x*side>1.01f,"pass the collar and hatch");
                    for(int hand=-1;hand<=1;hand+=2)
                    {
                        var cleat=centre+rotation*new Vector3(side*hand*Boarding.EndGrip,
                            Boarding.CleatHeight,-side*Boarding.EndCleat*Boarding.Length);
                        var palm=feetAtEnd+Quaternion.Euler(0,90*side,0)*lift.EndHand(hand);
                        Verify((palm-cleat).sqrMagnitude<.000001f,"captain holds the inside short end");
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
            Range.Brigs[0].Position=new Vector2(-12,0);
            sailor.Pose.Feet=new Vector3(-1.72f,0,Boarding.Post(1));
            Verify(ApplyGrapple(LocalId,false),"solo order at forward port rack");
            for(int i=0;i<200 && fight.Caught==0;i++) Simulate(.02f);
            Verify(fight.Caught==2 && WorkingCaptain(LocalId),"forward hook first");
            Range.Brigs[0].FounderedAt=AuthorityFrame.Time;
            Simulate(.02f);
            Verify(!fight.Active && !StationLocked && sailor.Motion.Blocked!=null,"interrupted captain released");
            Range.Reset();
            Range.Brigs[0].Position=new Vector2(12,0);
            Verify(!ApplyGrapple(LocalId,false),"lone captain out of reach of rack");
            sailor.Pose.Feet=new Vector3(1.72f,0,Boarding.Post(0));
            Verify(ApplyGrapple(LocalId,false),"solo grapple at rack");
            Verify(!ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=-1}),"occupied hands");
            for(int i=0;i<1100 && !fight.Bridged;i++) Simulate(.02f);
            Verify(fight.Bridged && fight.Caught==3,"unassisted crossing");
            Verify(Mathf.Abs(sailor.Pose.Feet.z-Boarding.Lane)<.01f,"solo carry finishes at the steps");
            // Come across alone against the last wounded defender. Use the
            // captain's normal movement, equipment, wind-up and cutlass trace.
            var guards=Range.Watch[0];
            for(int i=0;i<guards.Length;i++) guards[i].Health.Damage(i==2 ? 75 : 100);
            Inventory.Move(Chest,0,sailor.Bag,2);
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=2}),"draw cutlass");
            sailor.Pose.Feet=new Vector3(1.25f,0,Boarding.Lane);
            sailor.Input.Move=Vector2.up;
            sailor.Input.Yaw=90;
            sailor.LastInput=Time.time;
            for(int i=0;i<82;i++) Simulate(.02f);
            sailor.Input.Move=default;
            var mark=crossing.Here(guards[2].Feet+Vector3.up);
            var aim=mark-sailor.Pose.Feet-Vector3.up*EyeHeight;
            Debug.Log($"Captain on deck at {sailor.Pose.Feet}, defender {mark}, reach {aim.magnitude}");
            Verify(ApplyFirearm(LocalId,new FirearmInput { Action=FirearmAction.Fire,Slot=2,
                Revision=sailor.Bag.Revision,Direction=aim.normalized }),"cut on enemy deck");
            for(int i=0;i<26;i++) Simulate(.02f);
            Verify(fight.Stage==Phase.Victory && guards[2].Health.Dead,"captain strikes final blow");
            Range.Brigs[0].FounderedAt=AuthorityFrame.Time;
            Simulate(.02f);
            Verify(!fight.Active && !Range.Brigs[0].Boarded,"sinking breaks the chains");
            Range.Reset();
            Range.Brigs[0].Position=sailing.Ship.Position+new Vector2(-13,0);
            Hands.Hire(Hands.Offers[0]);
            Watch.Sync(Hands,Battery,Hull);
            sailor.Pose.Feet=HelmStance;
            ApplyHelm(LocalId,new Sailing.Request { Order=Sailing.Order.Take,Turn=sailing.Ship.Turn });
            Verify(Piloting && ApplyGrapple(LocalId,false) && !Piloting,"grapple from the wheel");
            sailor.Pose.Feet=new Vector3(.7f,0,-4.65f);
            ApplyGun(LocalId,new GunBattery.Request { Index=2,Kind=GunBattery.Action.Take,Turn=Battery.Guns[2].Turn });
            Verify(Battery.Held(LocalId)<0,"cannot take cannon during boarding");
            bool both=false,working=false;
            for(int i=0;i<2300 && !fight.Bridged;i++)
            {
                Simulate(.02f);
                if(!both && fight.Caught==3)
                {
                    both=true;
                    Drill(sailor.Pose.Feet);
                }
                working|=Watch.Poses[0].Action==TaskAtSea.Repair;
            }
            Debug.Log($"After leak: {fight.Stage}, water {Hull.Water}, leaks {Hull.Leaks}, hand {Watch.Poses[0].Feet}");
            Verify(both && working && Hull.Leaks==0 && fight.Bridged,"one hand catches both lines, patches and resumes");
            CastOff();
            ApplyGun(LocalId,new GunBattery.Request { Index=2,Kind=GunBattery.Action.Take,Turn=Battery.Guns[2].Turn });
            Verify(Battery.Held(LocalId)==2,"gun released after interruption");
            Battery.Release(LocalId);
            for(int tier=0;tier<3;tier++) CheckMovingGrapple(tier);
            Debug.Log("Grapple checks passed");
            Application.Quit();
        }

        void CheckMovingGrapple(int tier)
        {
            Range.Reset();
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
            Verify(ApplyGrapple(LocalId,false) && fight.Ship==ship,"moving target "+ship);
            var anchor=Range.Brigs[ship].Position;
            for(int j=0;j<1400 && !fight.Bridged;j++) Simulate(.02f);
            Verify(fight.Bridged && Range.Brigs[ship].Position==anchor,"held alongside "+ship);
            for(int g=PatrolBattery.Start(tier);g<PatrolBattery.Start(tier+1);g++)
                Verify(Enemy.Guns[g].Shot==0,"moving battery held "+g);
            var defenders=Range.Watch[ship];
            int ready=0;
            foreach(var guard in defenders) if(guard.Action==TaskAtSea.Kneel) ready++;
            Debug.Log($"Moving boarding check tier {tier+1}, {ready}/{defenders.Length} kneeling before crossing");
            Verify(ready>=defenders.Length/2,"perimeter on moving ship "+ship);
            CastOff();
            for(int j=0;j<10;j++) Simulate(.02f);
            Verify(Range.Brigs[ship].Position!=anchor,"patrol underway "+ship);
        }
    }
}
