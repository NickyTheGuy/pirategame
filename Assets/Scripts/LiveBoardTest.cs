using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Advance the regular solo authority at its normal timestep. Only make
        // inputs for the captain. The crew and watch run their own combat AI.
        static readonly bool liveBoardTest=HasFlag("-liveBoardTest");
        const float TrialStep=.02f;

        BoardingPassage captainRoute;
        void TrialCaptain(Sailor me,int lane,ref int leg,int tick)
        {
            me.LastInput=Time.time;
            me.Input=default;
            if(!fight.Bridged || me.Health.Disabled) return;
            if(me.Key!=Inventory.Melee)
            {
                ApplyFirearm(LocalId,new FirearmInput {Slot=Inventory.Melee,Action=FirearmAction.Select});
                Equipped=Inventory.Melee;
            }
            var feet=me.Pose.Feet;
            var to=leg switch {
                0=>OnJackal ? new Vector3(fight.Side*1.33f,0,Boarding.Lane) : gangways.Paths[lane].Base(fight.Side),
                1=>crossing.Near(lane),
                2=>crossing.Far(lane),
                _=>OnJackal ? crossing.Here(fight.Entry) : crossing.Entry(lane)
            };
            var delta=to-feet;
            delta.y=0;
            if(leg<4 && delta.sqrMagnitude<.0324f) leg++;
            bool aboard=crossing.Away(feet) && !crossing.Home(feet);
            float nearest=float.PositiveInfinity, remote=float.PositiveInfinity;
            var destination=Vector3.zero;
            var threat=Vector3.zero;
            int foe=-1;
            var guards=Range.Watch[fight.Ship];
            if(aboard)
            for(int j=0;j<guards.Length;j++)
            {
                if(guards[j].Health.Dead) continue;
                var v=crossing.Here(guards[j].Feet)-feet;
                if(v.sqrMagnitude<remote) { remote=v.sqrMagnitude; destination=guards[j].Feet; }
                if(Mathf.Abs(v.y)>1.1f || v.sqrMagnitude>=nearest) continue;
                nearest=v.sqrMagnitude;
                threat=v;
                foe=j;
            }
            float yaw=Bearing(delta);
            if(foe>=0 && (leg>=4 || nearest<1.45f*1.45f))
            {
                yaw=Bearing(threat);
                delta=threat;
                delta.y=0;
                if(nearest<1.17f*1.17f) delta=Vector3.zero;
                bool danger=false;
                foreach(var stab in stabs)
                    if(stab.Target==LocalId && stab.Contact-AuthorityFrame.Time<.32f && stab.Contact>=AuthorityFrame.Time) danger=true;
                me.Input.Buttons=GuardButton;
                if(tick%5==0 && (danger || nearest<1.34f*1.34f) && me.MeleeCooldown==0)
                    ApplyFirearm(LocalId,new FirearmInput {Slot=Inventory.Melee,Revision=me.Bag.Revision,
                        Action=danger ? FirearmAction.Parry : FirearmAction.Fire,
                        Direction=(threat-Vector3.up*.32f).normalized});
            }
            else if(leg>=4) delta=Vector3.zero;
            if(leg>=4 && captainRoute!=null && nearest>1.65f*1.65f && remote<float.PositiveInfinity)
            {
                // Follow the deck plan through hatches. The normal walk
                // still decides whether a step actually succeeds.
                var next=captainRoute.Next(crossing.There(feet),foe>=0 ? guards[foe].Feet : destination);
                delta=crossing.Here(next)-feet;
                delta.y=0;
                yaw=Bearing(delta);
            }
            me.Input.Yaw=yaw;
            var local=Quaternion.Euler(0,-yaw,0)*Vector3.ClampMagnitude(delta/(DeckLayout.Speed*TrialStep),1);
            me.Input.Move=new Vector2(local.x,local.z);
        }

        static void QuitOnLiveError(string message,string trace,LogType type)
        {
            if(type==LogType.Exception) Application.Quit(1);
        }

        void HireBoarders(int count)
        {
            for(int h=0;h<count;h++)
            {
                int offer=h==count-1 && count>=2 ? (int)Duty.Surgeon : h%3;
                Verify(Hands.Hire(Hands.Offers[offer]),"hire");
            }
            Watch.Sync(Hands,Battery,Hull);
        }

        // Leave the narrow stair down to the cargo rack clear for a laden
        // hand, even when a captain stands still during a solo or co-op trial.
        Vector3 MerchantLookout()
        {
            var path=gangways.Paths[gangways.Paths.Length/2];
            return gangways.Tier==2 ? path.Base(-1) : path.Base(1)-Vector3.right*.89f;
        }

        // Reuse the existing patrol drill. This variant starts the player
        // alongside the selected commission in a fully hired matching hull.
        void MatchBoardingDrill()
        {
            if(crowdTest) Hands=new Crew(1710);
            // The starter has no player boarding order, even against T1.
            int tier=Mathf.Max(2,PatrolOutfit);
            Shipyard.Toggle();
            Verify(BoardPirate(tier),"select matching pirate ship");
            Shipyard.Menu.ChangeShip();
            if(!PassingDrill) AlignDrill(PatrolChoice);
            crew[LocalId].Pose.Feet=PatrolChoice>=WarshipPlan.FirstMerchant ?
                MerchantLookout() : gangways.Paths[gangways.Paths.Length/2].Base(1);
            deckWalk=new PirateWalk(Vessel,0,Outfit);
            HireBoarders(Hands.Limit);
            command.Yaw=90;
            pitch=4;
            Debug.Log($"PG-Test ready T{tier} with {Living()} hires vs {PatrolChoice}");
        }

        // Walk the same treatment route between each landing and the
        // main-deck stations. No combatants or health values are moved.
        int CheckRescueRoutes(int lanes)
        {
            if(fight.Plan==null || gangways==null) return 0;
            int checkedPaths=0;
            foreach(var post in fight.Plan.posts)
            {
                if(post.deck!=1) continue;
                for(int lane=0;lane<lanes;lane++)
                {
                    var from=gangways.Entry(fight,lane);
                    captainRoute.EndRescue(lane);
                    for(int step=0;step<750 && (post.at-from).sqrMagnitude>1.6f;step++)
                    {
                        var at=captainRoute.RescueStep(lane,from,post.at,TrialStep*3.35f);
                        Verify((at-from).magnitude<=TrialStep*3.35f+.001f,"continuous rescue route");
                        from=at;
                    }
                    Verify((post.at-from).sqrMagnitude<=1.6f,"reach casualty's station");
                    checkedPaths++;
                }
            }
            return checkedPaths;
        }

        // Recreate the S6 run 6 crowd at surrender. The log recorded rolling
        // home-space positions. These are their rounded prize-deck equivalents.
        // Only the initial pose is staged. The normal watch moves every hire.
        void RescueCluster(Sailor me)
        {
            const int doctor=18, neighbour=11;
            Verify(solo && fight.Commission==16 && fight.Stage==Phase.Storm &&
                Watch.Poses.Length==19 && Living()==19,"matched S6 rescue party");
            UpdateCrossing(); // The plank landed at the end of the previous tick.
            void Place(int i,float x,float z)
            {
                var at=new Vector3(x,0,z);
                Verify(fight.OpenDeck(at) && BoardingParty(i),"S6 rescue berth "+i);
                Watch.Poses[i].Feet=crossing.Here(at);
                advance[i]=1;
            }
            Place(0,-.25f,-4.27f);   Place(1,-4.64f,-2.39f);  Place(3,-1.83f,-1.34f);
            Place(4,-2.55f,-3.64f);  Place(5,-1.51f,-3.28f);  Place(7,-.78f,-3.32f);
            Place(8,-3.16f,-3.32f);  Place(10,-1.91f,-3.86f); Place(neighbour,-3.05f,-2.66f);
            Place(14,-3.14f,-4f);    Place(15,-1.19f,-3.86f); Place(16,-2.46f,-2.97f);
            Place(17,-2.55f,-1.10f); Place(doctor,-3.598f,-2.277f);
            EndBoardingFight(true);

            me.Pose.Feet=crossing.Here(new Vector3(-1.221f,0,-3.96f));
            var head=crossing.Here(new Vector3(-1.708f,0,-2.919f));
            me.Pose.Yaw=Bearing(head-me.Pose.Feet)+36; // fall to port
            me.Health.Damage(CharacterHealth.Maximum,Quaternion.Euler(0,me.Pose.Yaw,0)*Vector3.forward);
            ReleaseSailor(LocalId,me);
            var patient=new Casualty(this,LocalId,me.Pose.Feet,me.Pose.Yaw,me.Health);
            var from=Watch.Poses[doctor].Feet;
            var next=Vector3.MoveTowards(from,patient.Head,3.35f*TrialStep);
            Verify(crossing.Away(patient.Feet) && (patient.Head-head).magnitude<.05f &&
                CharacterBody.Blocks(from,next,Watch.Poses[neighbour].Feet,CharacterBody.Spacing+.02f) &&
                Blocked(CrewWatch.Id(doctor),from,next),"hire 11 blocks the physician's first stride");

            int bottle=Chest.RumInHold();
            Verify(bottle>=0,"rum in hold");
            int stock=Chest[bottle].Count;
            var previous=crossing.There(from);
            float peak=0, treatment=0;
            int ticks=0;
            while(me.Health.Dead && ticks<900)
            {
                Simulate(TrialStep);
                ticks++;
                var p=Watch.Poses[doctor];
                var here=crossing.There(p.Feet);
                peak=Mathf.Max(peak,(here-previous).magnitude);
                previous=here;
                if(p.Aid.Target==LocalId) treatment=Mathf.Max(treatment,p.Aid.Seconds);
                if(ticks==1 || ticks%120==0 || ticks==900 || !me.Health.Dead)
                    Debug.Log($"PG-Test rescue cluster S6 t{ticks} doctor {here:F3} hire11 {crossing.There(Watch.Poses[neighbour].Feet):F3} peak {peak:F4} aid {treatment:F2} hp {me.Health.HP} rum {stock}->{Chest[bottle].Count}");
            }
            Verify(me.Health.HP==50 && Chest[bottle].Count==stock-1,"physician revived captain with one bottle");
            Verify(treatment>=Treatment.Duration-.03f && peak<=3.35f*DeckLayout.SprintFactor*TrialStep+.001f,
                "continuous rescue walk and full treatment");
            Debug.Log("PG-Test rescue cluster passed");
        }

        IEnumerator LiveBoardTest()
        {
            yield return new WaitForSecondsRealtime(1);
            helmTest=true;
            var args=System.Environment.GetCommandLineArgs();
            Application.logMessageReceived+=QuitOnLiveError;
            int option=System.Array.IndexOf(args,"-liveBoardTest");
            int repeats=option+1<args.Length && int.TryParse(args[option+1],out int n) ? Mathf.Clamp(n,1,12) : 1;
            int tierArg=System.Array.IndexOf(args,"-liveTier");
            int only=tierArg>=0 && tierArg+1<args.Length && int.TryParse(args[tierArg+1],out int selection) ? selection : 0;
            int total=0, routesChecked=0, staged=0;
            bool rescueBoard=HasFlag("-rescueBoard");
            bool cluster=HasFlag("-rescueCluster");
            // Preserve the matched hull, crew seed, side and swell of run 6.
            if(cluster) { only=6; repeats=7; }
            Debug.Log("PG-Test live tier,code,run,hires,defenders,result,seconds,down,dead,hp,landed,swings,damage,waistLeft,revivals,doctorHP,afterSeconds,afterHP");
            for(int tier=2;tier<=9;tier++)
            for(int fleet=0;fleet<2;fleet++)
            for(int run=0;run<repeats;run++)
            {
                if(only>0 && tier!=only) continue;
                if(cluster && (fleet!=1 || run!=6)) continue;
                int code=tier+10*fleet;
                int ship=PatrolRange.Berth(code);
                int side=run%4<2 ? 1 : -1;
                int ahead=run%4<2 ? 1 : -1;
                if(fight.Active) CastOff();
                cargo.Reset();
                HideCargo();
                Range.Reset();
                Range.Deploy(code);
                Enemy=new PatrolBattery();
                sailing.Ship=default;
                sailing.Ship.Seconds=run/2*3.71f;
                crew[LocalId].Display?.Dispose();
                Equipped=-1;
                Chest=Inventory.Ship(0);
                var me=crew[LocalId]=JoinDeck(LocalId);
                if(tier!=PirateTier)
                {
                    Shipyard.Toggle();
                    Verify(BoardPirate(tier),"select T"+tier);
                    Shipyard.Menu.ChangeShip();
                }
                Hands=new Crew(7919*tier+run/2);
                Hands.Embark(OnJackal ? Crew.Capacity : Vessel.hires);
                Watch=new CrewWatch(this,Hands.Limit);
                Hull=new HullDamage {Ship=Vessel};
                if(!OnJackal)
                {
                    if(Range.JackalHull.Outfit==null) Range.JackalHull.Change(Outfit,view.FittedModel);
                    ApplyFleet();
                }
                int size=gangways?.Hands ?? 2;
                int hires=HasFlag("-liftOnly") ? size : run%4==3 ? size-1 : Hands.Limit;
                HireBoarders(hires);
                int lane=(size/4+run/2)%(size/2);
                me.Pose.Feet=OnJackal ? (hires<2 ? new Vector3(side*1.7f,0,Boarding.Post(0)) : new Vector3(.46f,0,-3.35f)) :
                    hires<size ? gangways.Paths[lane].Station(side,0) : gangways.Paths[lane].Base(side);
                if(!OnJackal) deckWalk=new PirateWalk(Vessel,0,Outfit);
                var order=new Boarding {Ship=ship,Side=side,Ahead=ahead,Commission=(byte)code};
                for(int i=0;i<Range.Brigs.Length;i++) Range.Brigs[i].Position=new Vector2(300+100*i,300);
                Range.Brigs[ship].Position=new Vector2(side*(order.Beam+(OnJackal ? Boarding.Rail : Vessel.beam*.5f)+4.4f),
                    -(gangways?.Centre(order) ?? order.Gate*ahead-Boarding.Lane));
                Range.Brigs[ship].Heading=ahead>0 ? 0 : 180;
                StrikeSails(ship);
                aligned=false;
                yield return null;
                var guards=Range.Watch[ship];
                foreach(var guard in guards) Verify(guard.Health.HP==100,"fresh defenders");
                Verify(ApplyGrapple(LocalId,false) && fight.Ship==ship,"grapple "+tier+" vs "+code);
                captainRoute=fight.Plan==null ? null : new BoardingPassage(fight.Plan);
                if(run==0) routesChecked+=CheckRescueRoutes(size/2);
                var rackOrigin=me.Pose.Feet;
                float roomRequested=rackRoom,peakStep=0;
                int leg=0,tick=0,landed=0;
                float start=-1;
                bool passive=run%4==1;
                bool pictured=false;
                int revivals=0;
                bool fallen=false;
                for(;tick<5000 && fight.Active && !fight.Finished;tick++)
                {
                    if(fight.Bridged)
                    {
                        if(cluster)
                        {
                            RescueCluster(me);
                            Application.Quit();
                            yield break;
                        }
                        if(start<0) start=AuthorityFrame.Time;
                        if(!passive && (OnJackal || fight.Clock>.95f)) TrialCaptain(me,lane,ref leg,tick);
                        if(fallen && !me.Health.Dead) revivals++;
                        fallen=me.Health.Dead;
                        if(!pictured && HasFlag("-raidPictures") && run==0 && fight.Clock>=(tier==1 ? 1.36f : 5.7f) && (tier==1 || tier==5 || tier==9) && fleet==0)
                        {
                            pictured=true;
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            for(int frame=0;frame<5;frame++) yield return null;
                        yield return new WaitForEndOfFrame();
                        var mid=(crossing.Near(0)+crossing.Far(size/2-1))*.5f;
                            me.Display?.Draw(Item.Empty,false,0,0,0,Sea,false);
                            CrewPlaytest.Picture(view,"PG-Test-Rush"+tier,mid+new Vector3(.65f,5.4f+tier*.15f,.01f),mid,1600);
                            var rail=crossing.Here(fight.Entry);
                        CrewPlaytest.Picture(view,"PG-Test-Charge"+tier,rail+new Vector3(-2.4f,4.3f,-3),rail,1600);
                        }
                        int arrived=0;
                        foreach(float t in advance) if(t>=.99f) arrived++;
                        landed=Mathf.Max(landed,arrived);
                        if(AuthorityFrame.Time-start>=(passive ? 30 : 90)) break;
                    }
                    var before=me.Pose.Feet;
                    Simulate(TrialStep);
                    if(roomRequested>0 && tick<45)
                    {
                        var motion=me.Pose.Feet-before;
                        peakStep=Mathf.Max(peakStep,motion.magnitude);
                        Verify(side*motion.x<=.0001f && Mathf.Abs(motion.z)<.0001f && peakStep<.038f,
                            "continuous inboard step");
                        if(tick==44)
                        {
                            float travel=(rackOrigin.x-me.Pose.Feet.x)*side;
                            Verify(travel<=roomRequested+.001f,"bounded step at the rack");
                            Debug.Log($"PG-Test rack T{tier} {code}/{run} travel {travel:F4} of {roomRequested:F4} m, peak {peakStep:F4} m");
                        }
                    }
                }
                int down=0,damage=0,waistLeft=0;
                for(int member=0;member<guards.Length;member++)
                {
                    var g=guards[member];
                    if(g.Health.Dead) down++;
                    else if(fight.Plan==null || fight.Plan.posts[member].deck==1) waistLeft++;
                    damage+=100-g.Health.HP;
                }
                string outcome=fight.Stage==Phase.Victory ? (down==guards.Length ? "Cleared" : "Surrender") :
                    fight.Stage==Phase.Defeat ? "Defeat" : start<0 ? "NoBridge" : passive ? "Hold" : "Timeout";
                if(start<0)
                {
                    Debug.Log($"Stalled {fight.Stage} player {me.Pose.Feet:F2}");
                    for(int k=0;k<Watch.Poses.Length;k++)
                    {
                        var p=Watch.Poses[k];
                        if(p.Recruit==0) continue;
                        var role=Carrier(k) ? "carrier" : "standby";
                        Debug.Log($"PG-Test muster {role} {k} feet {p.Feet:F3} {p.Action} {Watch.TrialRoute(k)}");
                        if(!Carrier(k) || OnJackal || (WorkAt(postOf[k])-p.Feet).sqrMagnitude<.001f) continue;
                        var id=CrewWatch.Id(k);
                        var d=WorkAt(postOf[k])-p.Feet;
                        string room="";
                        for(int j=-6;j<=6;j++)
                        {
                            var tryStep=p.Feet+Quaternion.Euler(0,j*15,0)*d.normalized*(TrialStep*CrewWatch.SprintSpeed);
                            room+=Blocked(id,p.Feet,tryStep) ? "x" : ClearLandingStep(id,p.Feet,tryStep) ? "o" : "#";
                        }
                        Debug.Log($"PG-Test station {k} goal {WorkAt(postOf[k]):F3} delta {d:F3} space {room} direct {Blocked(id,p.Feet,p.Feet+d)}");
                    }
                }
                Verify(start>=0,"boarding stalled for "+code);
                if(outcome=="Surrender") foreach(var g in guards)
                    Verify(g.Health.Dead || g.Action==TaskAtSea.Surrender,"survivors stood down");
                float seconds=start<0 ? tick*TrialStep : AuthorityFrame.Time-start;
                int hp=me.Health.HP, casualties=hires-Living();
                int doctor=hires<2 ? -1 : Watch.Poses[hires-1].Health.HP;
                int recovery=0;
                if(fight.Stage==Phase.Victory)
                {
                    me.Input=default;
                    // A separate stress pass exercises real returns and
                    // bottle use on victories that left both sailors alive.
                    // Leave the ordinary trial and the result above intact.
                    if(rescueBoard && !me.Health.Dead && doctor>0)
                    {
                        me.Health.Damage(CharacterHealth.Maximum,Vector3.back);
                        ReleaseSailor(LocalId,me);
                        staged++;
                        Debug.Log($"PG-Test rescue drill T{code} from {me.Pose.Feet:F2}");
                    }
                    while(me.Health.Dead && doctor>0 && recovery<900)
                    {
                        Simulate(TrialStep);
                        recovery++;
                        if((recovery==1 || recovery%120==0) && gangways!=null && me.Health.Dead)
                        {
                            int i=hires-1;
                            var p=Watch.Poses[i];
                            var goal=gangways.Paths[PathFor(i)].Base(fight.Side)+Vector3.forward*LaneOffset(i);
                            Debug.Log($"PG-Test rescue T{code} t{recovery} medic {i} {p.Action} post {postOf[i]} path {PathFor(i)} advance {advance[i]:F3} from {p.Feet:F2} to {goal:F2} patient {me.Pose.Feet:F2} aid {p.Aid.Seconds:F2} carrying {cargo.Load(CrewWatch.Id(i))!=null} {Watch.TrialRoute(i)}");
                            for(int j=0;j<Watch.Poses.Length;j++)
                            {
                                var q=Watch.Poses[j];
                                if(i==j || q.Recruit==0 || q.Health.Dead || (p.Feet-q.Feet).sqrMagnitude>14.5f && (q.Feet-me.Pose.Feet).sqrMagnitude>4f) continue;
                                Debug.Log($"PG-Test rescue neighbour {j} {q.Action} advance {advance[j]:F3} at {q.Feet:F2} post {postOf[j]} path {PathFor(j)} goal {trips[j].Goal} inbound {!trips[j].Returning} load {cargo.Load(CrewWatch.Id(j))!=null} {Watch.TrialRoute(j)}");
                            }
                        }
                    }
                    if(recovery>0)
                    {
                        if(me.Health.Dead)
                        {
                            var medic=Watch.Poses[hires-1];
                            var patient=new Casualty(this,LocalId,me.Pose.Feet,me.Pose.Yaw,me.Health);
                            bool abroad=crossing.Away(patient.Feet);
                            Vector3 Local(Vector3 p) => abroad ? crossing.There(p) : p;
                            var place=KneelingPlace(hires-1,medic.Feet,patient,abroad);
                            Debug.Log($"PG-Test rescue blocked {code} at {Local(medic.Feet):F3} to {Local(me.Pose.Feet):F3}, head {Local(patient.Head):F3} kneel {Local(place):F3} abroad {abroad}, treatment {medic.Aid.Seconds} rum {Chest.RumInHold()}");
                        }
                        Verify(me.Health.HP==50,"physician revived captain");
                    }
                    if(outcome=="Surrender" && HasFlag("-raidPictures") && run==0 && tier==9 && fleet==0)
                    {
                        for(int i=0;i<52;i++) Simulate(TrialStep);
                        for(int i=0;i<6;i++) yield return null;
                        yield return new WaitForEndOfFrame();
                        me.Display?.Draw(Item.Empty,false,0,0,0,Sea,false);
                        foreach(var survivor in guards)
                        {
                            if(survivor.Health.Dead || Mathf.Abs(survivor.Feet.y)>.3f) continue;
                            var point=crossing.Here(survivor.Feet+Vector3.up*1.16f);
                            var face=Quaternion.Euler(0,survivor.Facing,0)*Vector3.forward;
                            CrewPlaytest.Picture(view,"PG-Test-Colours",point+face*2.55f+Vector3.up*.62f,point,1600);
                            break;
                        }
                    }
                }
                Debug.Log(System.FormattableString.Invariant($"PG-Test live {tier},{code},{run},{hires},{guards.Length},{outcome},{seconds:F2},{down},{casualties},{hp},{landed},{me.Thrusts},{damage},{waistLeft},{revivals},{doctor},{recovery*TrialStep:F2},{me.Health.HP}"));
                if(!fight.Finished) Debug.Log($"PG-Test limit {fight.Stage} leg {leg} feet {crossing.There(me.Pose.Feet):F1}");
                total++;
                if(fight.Active) CastOff();
                yield return null;
            }
            if(rescueBoard)
            {
                Verify(staged>0,"live-captain rescue exercise");
                Debug.Log($"PG-Test rescue drill passed {staged}");
            }
            Debug.Log($"PG-Test rescue routes {routesChecked}");
            Debug.Log($"PG-Test live complete {total}");
            Application.Quit();
        }
    }
}
namespace PirateGame.Shipwright
{
    internal sealed partial class CrewWatch
    {
        internal string TrialRoute(int i)
        {
            var w=team[i];
            int n=w.waypoints.Count;
            var next=n>0 ? w.waypoints[n-1] : Poses[i].Feet;
            return $"route {w.routed} {w.destination:F2} via {next:F2} left {n} wait {w.blocked:F2}";
        }
    }
}
