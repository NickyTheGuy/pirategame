using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const int FleetBoardSeed=73;

        IEnumerator FleetBoardTest()
        {
            Debug.Log("PG-Test fleet boarding");
            CheckPrizeProgression();
            var saved=new SavedManifest[10];
            // Repeat the same hires and dispersion for the long pump trip.
            Hands=new Shipwright.Crew(FleetBoardSeed);
            yield return new WaitForSecondsRealtime(1);
            var me=crew[LocalId];
            int problems=0;
            int Shelved() => cargo.Items.FindAll(b=>b.Data.Place==Stowage.Rack).Count;
            void Hire()
            {
                Verify(Hands.Hire(Hands.Offers[0]),"boarder hire");
                Watch.Sync(Hands,Battery,Hull);
            }
            void StepTo(Vector3 goal)
            {
                var feet=me.Pose.Feet;
                deckWalk.Crossing=crossing;
                for(int n=0;n<170;n++)
                {
                    var d=goal-feet;
                    d.y=0;
                    if(d.sqrMagnitude<.00016f) break;
                    deckWalk.Step(ref feet,Vector3.ClampMagnitude(d/(DeckLayout.Speed*.02f),1),0,.02f,default);
                }
                if((goal-feet).sqrMagnitude>=.06f)
                {
                    Debug.LogError($"PG-Test walk failed T{PirateTier} from {me.Pose.Feet:F2} to {goal:F2} stopped {feet:F2}");
                    StartAt(goal);
                    problems++;
                    return;
                }
                me.Pose.Feet=feet;
            }
            void StartAt(Vector3 at)
            {
                me.Pose.Feet=at;
                deckWalk=new PirateWalk(Vessel,at.y,Outfit);
            }
            void Picture(string name,Vector3 eye,Vector3 look) =>
                CrewPlaytest.Picture(view,"PG-Test-"+name,eye,look,1600);
            for(int tier=2;tier<=9;tier++)
            {
                Range.Reset();
                Enemy=new Gunnery.PatrolBattery();
                sailing.Ship=default;
                me.Health=default;
                while(Hands.Roster.Count>0) Hands.Dismiss(Hands.Roster[0]);
                Watch.Sync(Hands,Battery,Hull);
                Shipyard.Toggle();
                Verify(BoardPirate(tier),"switch before boarding T"+tier);
                Shipyard.Menu.ChangeShip();
                Verify(cargo.Items.Count==0,$"T{tier} fresh hold");
                // The patrol reset reuses enemy generation numbers.
                // Only reset after checking the fresh hull's manifest.
                cargo.Reset();
                HideCargo();
                int ship=2*((tier-2)%3);
                int side=tier%2==0 ? -1 : 1;
                Range.Brigs[ship].Position=new Vector2(side*14,0);
                Range.Brigs[ship].Heading=tier%3==0 ? 180 : 0;
                StrikeSails(ship);
                int required=tier<=4 ? 4 : tier<=7 ? 6 : 8;
                Verify(gangways.Hands==required,"plank count");
                for(int i=0;i<required-2;i++) Hire();
                Verify(!ApplyGrapple(LocalId,false),"understaffed");
                Hire();
                StartAt(gangways.Paths[0].Station(-side,0));
                Verify(!ApplyGrapple(LocalId,false),"missing captain");
                var path=gangways.Paths[required/2-1];
                StartAt(path.Station(side,1));
                Verify(ApplyGrapple(LocalId,false) && fight.Paired && fight.Ship==ship,"paired order T"+tier);
                Verify(rackRoom==0,"paired captain keeps the handle");
                Watch.Poses[berthAt[0]].Health.Damage(100);
                Simulate(.02f);
                Verify(!fight.Active && !WorkingCaptain(LocalId),"lost carrier");
                for(int k=0;k<Watch.Poses.Length;k++) Watch.Poses[k].Health=default;
                bool paired=tier%2==0;
                if(!paired)
                {
                    Hire();
                    if(tier==9) while(Hands.Roster.Count<Hands.Limit) Hire();
                    StartAt(Vessel.spawn);
                }
                if(tier==2 || tier==3 || tier==9)
                {
                    Verify(Hands.Assign(Hands.Roster[0],Duty.Shipwright),"assign damage control");
                    Watch.Sync(Hands,Battery,Hull);
                }
                if(tier==2)
                {
                    Hull.ReadWater(26.5f);
                    for(int n=0;n<500 && Hull.Stroke(CrewWatch.Id(0))<.25f;n++) Simulate(.02f);
                    Verify(Hull.Stroke(CrewWatch.Id(0))>=.25f,"shipwright started pumping");
                }
                Verify(ApplyGrapple(LocalId,false) && fight.Paired==paired,"re-grapple");
                if(tier==2) Verify(Carrier(0) && Hull.Stroke(CrewWatch.Id(0))>=.25f,"muster keeps partial stroke");
                if(tier==9) Verify(!Carrier(0),"spare shipwright stays aboard");
                if(tier==7)
                {
                    // The new command must win on the same tick. Leave the
                    // actual order and pose intact for the cargo run below.
                    var at=me.Pose.Feet;
                    StartAt(gangways.Paths[0].Base(side));
                    MakeRackRoom(fight,me,LocalId);
                    Verify(rackRoom>0 && RackStep(LocalId,me,Vector3.forward,.02f)==Vector3.forward &&
                        RackStep(LocalId,me,Vector3.zero,.02f)==Vector3.zero,"movement cancels the rack step");
                    StartAt(at);
                    MakeRackRoom(fight,me,LocalId);
                }
                Debug.Log($"PG-Test T{tier} muster {required} carriers, captain {paired}, target {ship}");
                bool liftPicture=false;
                for(int n=0;n<1500 && fight.Active && !fight.Bridged;n++)
                {
                    Simulate(.02f);
                    if(tier==9 && !liftPicture && fight.Stage==Phase.Lay && fight.Clock>=1.4f)
                    {
                        liftPicture=true;
                        aligned=false;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Picture("Lifting",new Vector3(1,5.5f,.18f),new Vector3(4,1,.18f));
                    }
                }
                if(fight.Stage==Phase.Muster)
                    foreach(int i in berthAt) if(i>=0)
                        Debug.Log($"PG-Test T{tier} hand {i} at {Watch.Poses[i].Feet:F2} heading to {WorkAt(PostFor(i)):F2}");
                Verify(fight.Bridged && !WorkingCaptain(LocalId),$"muster T{tier} {fight.Stage} {fight.Clock}");
                VerifyAligned();
                if(tier==2) Verify(Hull.Water==0,"required carrier finished pumping before the lift");
                if(tier==3 || tier==9)
                {
                    if(tier==3)
                    {
                        for(int n=0;n<200 && advance[0]<.3f;n++) Simulate(.02f);
                        Verify(advance[0]>=.3f && advance[0]<1,"shipwright on the plank");
                    }
                    Hull.ReadWater(13.5f);
                    bool bailed=false;
                    for(int n=0;n<600 && Hull.Water>0;n++)
                    {
                        Simulate(.02f);
                        bailed|=advance[0]==0 && Watch.Poses[0].Action==TaskAtSea.Bail;
                    }
                    Verify(bailed && Hull.Water==0 && fight.Stage is Phase.Storm or Phase.Victory,$"pumped dry during combat T{tier} bail={bailed} water={Hull.Water} phase={fight.Stage} hand={Watch.Poses[0].Feet} job={Watch.Poses[0].Action}");
                    // A required carrier has a return trip from the hold before crossing.
                    if(Carrier(0))
                    {
                        for(int n=0;n<400 && advance[0]==0;n++) Simulate(.02f);
                        Verify(advance[0]>0,"shipwright returned to the boarding party");
                    }
                    Debug.Log($"PG-Test T{tier} pumped dry in combat, carrier {Carrier(0)}");
                }
                Simulate(.02f);
                var guards=Range.Watch[ship];
                for(int j=0;j<gangways.Paths.Length;j++)
                {
                    var a=gangways.Paths[j].Base(side);
                    StartAt(a);
                    StepTo(crossing.Near(j));
                    StepTo(crossing.Far(j));
                    StepTo(crossing.Entry(j));
                    Verify(crossing.Away(me.Pose.Feet),"far deck");
                    StepTo(crossing.Far(j));
                    StepTo(crossing.Near(j));
                    StepTo(a);
                }
                StartAt(Vessel.spawn);
                for(int tick=0;tick<158;tick++)
                {
                    Simulate(.02f);
                    if(tick==42 && (tier==2 || tier==6 || tier==9))
                    {
                        aligned=false;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var mid=(crossing.Near(0)+crossing.Far(gangways.Paths.Length-1))*.5f;
                        Picture("Crossing"+tier,mid+new Vector3(0,7,-5),mid);
                        if(tier==9) Picture("AllPlanks",mid+new Vector3(-side*1.1f,9.15f,0),mid);
                    }
                }
                for(int j=0;j<required;j++) if(berthAt[j]>=0)
                {
                    int berth=berthAt[j];
                    var hand=Watch.Poses[berth];
                    if(advance[berth]<.95f && !hand.Health.Disabled)
                    {
                        var origin=crossing.There(hand.Feet);
                        var next=FleetPoint(berth,advance[berth],0,.118f,out _);
                        Debug.Log($"PG-Test rush {berth} path {PathFor(berth)} from {origin:F3} to {crossing.There(next):F3} near {crossing.There(Landing(berth)):F3} blocked {Blocked(CrewWatch.Id(berth),hand.Feet,next)}");
                        for(int k=0;k<Watch.Poses.Length;k++)
                        {
                            var q=Watch.Poses[k];
                            if(q.Recruit==0 || (hand.Feet-q.Feet).sqrMagnitude>10) continue;
                            Debug.Log($"PG-Test rush C{k} {q.Action} adv {advance[k]:F3} path {PathFor(k)} at {crossing.There(q.Feet):F3}");
                        }
                        for(int k=0;k<guards.Length;k++)
                            if((guards[k].Feet-origin).sqrMagnitude<8)
                                Debug.Log($"PG-Test rush W{k} at {guards[k].Feet:F3} HP {guards[k].Health.HP}");
                    }
                    Verify(advance[berth]>=.95f || hand.Health.Disabled,
                        $"T{tier} carrier {j} progress {advance[berth]} berth {berth} action {hand.Action} at {hand.Feet:F2} "+
                        $"health {hand.Health.HP} aid {hand.Aid.Target} repair {OnRepairs(berth)} "+
                        $"stage {fight.Stage} {fight.Clock:F2} captain {me.Health.HP}");
                }
                if(tier==9)
                {
                    for(int j=0;j<185 && !System.Array.Exists(guards,g=>g.Health.HP<100);j++) Simulate(.02f);
                    Verify(System.Array.Exists(guards,g=>g.Health.HP<100),"boarding party attacks");
                    Debug.Log("PG-Test live boarding hit on T9");
                }
                // As in the original loot trial, stage the end of the fight.
                for(int j=0;j<guards.Length;j++) guards[j].Health.Damage(100);
                me.Health=default;
                Simulate(.02f);
                Simulate(.02f);
                Verify(fight.Stage==Phase.Victory && cargo.Items.Count==6,"victory");
                int lane=gangways.Paths.Length-1;
                var start=gangways.Paths[lane].Base(side);
                StartAt(start);
                var hold=new PrizeHold(fight.Tier);
                var gate=crossing.Here(new Vector3(0,0,fight.Gate));
                var aisle=crossing.Here(gangways.Aisle(fight));
                StepTo(crossing.Near(lane));
                StepTo(crossing.Far(lane));
                StepTo(crossing.Entry(lane));
                StepTo(aisle);
                StepTo(gate);
                StepTo(crossing.Here(hold.At(hold.Foot-.05f)));
                var prize=cargo.Items[0];
                Verify(ApplyCargo(LocalId,new CargoRequest {Id=prize.Data.Id,Revision=prize.Data.Revision}) && Carrying,"take");
                StepTo(gate);
                StepTo(aisle);
                StepTo(crossing.Entry(lane));
                StepTo(crossing.Far(lane));
                StepTo(crossing.Plank(.5f,lane));
                SetDown(prize,me.Pose.Feet,0);
                Verify(prize.Data.Place==Stowage.Plank && (int)prize.Data.Feet.z==lane && ApplyCargo(LocalId,
                    new CargoRequest {Id=prize.Data.Id,Revision=prize.Data.Revision}),"recover dropped crate");
                StepTo(crossing.Near(lane));
                StepTo(start);
                // Go around the hatch, down our own steps and alongside the starboard rack.
                float rim=tier==2 ? -4.788f : tier<6 ? -1.435f : .029f*Vessel.length;
                float bottom=rim+(tier<6 ? 3.28f : 3.328f);
                // Stay outside the raised forecastle stairs until abreast of the hatch.
                float walkX=side*(tier>=8 ? 2.2f : 1.08f);
                StepTo(new Vector3(walkX,0,start.z));
                StepTo(new Vector3(walkX,0,rim-.2f));
                StepTo(new Vector3(0,0,rim-.2f));
                StepTo(new Vector3(0,cargo.Shelf.y,bottom+.12f));
                float turn=tier<6 ? .68f : 1.18f;
                StepTo(new Vector3(turn,cargo.Shelf.y,bottom+.12f));
                StepTo(new Vector3(turn,cargo.Shelf.y,cargo.Shelf.z));
                StepTo(new Vector3(Mathf.Max(.68f,cargo.Shelf.x-1),cargo.Shelf.y,cargo.Shelf.z));
                Verify(ApplyCargo(LocalId,new CargoRequest {Id=prize.Data.Id,Revision=prize.Data.Revision,
                    SetDown=true,AtRack=true}) && Shelved()==1,"rack");
                if(tier==7)
                {
                    // Stage a second delivery left topside while the ships are still attached.
                    var handoff=cargo.Items[1];
                    Verify(cargo.Take(handoff,LocalId),"handoff");
                    SetDown(handoff,start,0);
                    Verify(cargo.DeckLoad()==handoff,"waiting deck load");
                }
                // Repeat the old stationary case for the full original
                // interval as a separate obstruction trial. A captain who
                // remains in the slot must never be walked through.
                bool occupied=HasFlag("-occupiedShelf");
                if(occupied)
                {
                    float nearest=float.MaxValue;
                    for(int wait=0;wait<3300 && Shelved()<6;wait++)
                    {
                        Simulate(.02f);
                        foreach(var hand in Watch.Poses)
                        {
                            if(hand.Recruit==0 || hand.Health.Disabled ||
                                Mathf.Abs(hand.Feet.y-me.Pose.Feet.y)>.24f) continue;
                            var gap=Vector3.ProjectOnPlane(hand.Feet-me.Pose.Feet,Vector3.up);
                            nearest=Mathf.Min(nearest,gap.magnitude);
                        }
                    }
                    Debug.Log($"PG-Test occupied T{tier} stowed {Shelved()} closest boots {nearest:F3}");
                    Verify(nearest>=CharacterBody.Spacing-.001f && cargo.Items.Count==6 &&
                        !cargo.Items.Exists(b=>b.Data.Place==Stowage.Foreign),"intact queue at a blocked shelf");
                }
                bool picture=false;
                int count=Shelved();
                var observation=new Vector3(cargo.Shelf.x-.866f,cargo.Shelf.y,cargo.Shelf.z+1.615f);
                bool ClearingRack()=>occupied && (observation-me.Pose.Feet).sqrMagnitude>=.06f;
                for(int tick=0;tick<3300 && (Shelved()<6 || ClearingRack());tick++)
                {
                    // The captain stays on the centre mark through their
                    // set-down, then steps to the end to watch the shelf.
                    // Walk under player collision, including the mast and
                    // fittings. Keep the original 66 s delivery deadline.
                    if(occupied)
                    {
                        // A waiting porter can stand between us and the end
                        // of the rack. Walk with the crew still moving.
                        var step=observation-me.Pose.Feet;
                        if(Mathf.Abs(step.x)>.05f) step.z=0;
                        step.y=0;
                        deckWalk.Crossing=crossing;
                        deckWalk.Step(ref me.Pose.Feet,Vector3.ClampMagnitude(step/(DeckLayout.Speed*.02f),1),0,.02f,default);
                    }
                    else if(tick==135)
                    {
                        StepTo(new Vector3(cargo.Shelf.x-.866f,cargo.Shelf.y,cargo.Shelf.z));
                        StepTo(observation);
                    }
                    Simulate(.02f);
                    if(Shelved()!=count)
                    {
                        count=Shelved();
                        Debug.Log($"PG-Test T{tier} rack {count} tick {tick}");
                    }
                    if(!picture && tier==9 && cargo.Items.Exists(b=>b.Held))
                    {
                        picture=true;
                        if(!occupied) for(int j=0;j<99;j++) Simulate(.02f);
                        aligned=false;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var mid=(crossing.Near(0)+crossing.Far(gangways.Paths.Length-1))*.5f;
                        Picture("Carrying",mid+new Vector3(0,5,-4),mid);
                    }
                }
                if(Shelved()!=6)
                {
                    for(int b=0;b<Watch.Poses.Length;b++)
                    {
                        var actor=Watch.Poses[b];
                        if(actor.Recruit==0) continue;
                        var trip=trips[b];
                        var load=cargo.Load(CrewWatch.Id(b));
                        var point=advance[b]>=1 ? crossing.There(actor.Feet) : actor.Feet;
                        Debug.Log($"PG-Test trip {b} {trip.Goal} returning {trip.Returning} progress {advance[b]:F2} feet {point:F3} to {Waypoint(b,trip.Goal,0,fight.Side):F2} HP {actor.Health.HP} admitted {trip.Admitted} pass {trip.Pass} leaving {trip.ClearShelf} claim {trip.Prize} held {load?.Data.Id} {actor.Action} {Watch.TrialRoute(b)}");
                    }
                }
                Verify(Shelved()==6,$"T{tier} crew delivery {Shelved()}");
                Verify(!ClearingRack(),$"walk clear of occupied rack T{tier} at {me.Pose.Feet:F2} to {observation:F2}");
                if(tier==7) Debug.Log("PG-Test crew recovered deck load before cast-off");
                eyes.transform.position=me.Pose.Feet+Vector3.up*EyeHeight;
                eyes.transform.LookAt(cargo.Berth(4)+Vector3.up*.24f);
                Verify(UseCargo() && InventoryOpen && OpenCargo?.Data.Place==Stowage.Rack,"inspect stowed cargo T"+tier);
                CloseInventory();
                if(tier==9)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Picture("PrizeRack",cargo.Shelf+new Vector3(-2.8f,1.33f,.4f),cargo.Shelf+Vector3.up*.74f);
                }
                Verify(ApplyGrapple(LocalId,true),"recall");
                for(int j=0;j<950 && fight.Active;j++) Simulate(.02f);
                if(fight.Active) FilmReturnQueue(900,0);
                Verify(!fight.Active && !Range.Brigs[ship].Boarded && Shelved()==6,
                    $"release T{tier}, phase {fight.Stage}, attached {Range.Brigs[ship].Boarded}, stowed {Shelved()}");
                saved[tier]=new SavedManifest(cargo);
                Debug.Log($"PG-Test T{tier} passed {required/2} paths both ways, captain {paired}, player carry, plank drop, 6 prizes, recall");
                yield return null;
            }
            Shipyard.Toggle();
            Verify(BoardPirate(1) && cargo.Items.Count==0 && cargo.Shelf==PrizeCargo.Rack,"Jackal kept its empty hold");
            for(int tier=2;tier<=9;tier++)
            {
                Shipyard.Toggle();
                Verify(BoardPirate(tier) && Shelved()==6,$"T{tier} six prizes on return");
                saved[tier].Check(cargo,tier);
            }
            yield return CheckFullPortRack();
            Verify(problems==0,"walking failures "+problems);
            Debug.Log("PG-Test fleet boarding passed");
            Application.Quit();
        }
    }
}
