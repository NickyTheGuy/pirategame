using System;
using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The patrol and its matched crew are the normal -matchBoard drill.
        // A second take uses a short-handed Kite so the local player must haul.
        IEnumerator VoyageBoardingFilm(string shot,FilmFrames shoot)
        {
            var me=crew[LocalId];
            bool captain=shot=="Chain";
            bool push=shot=="Press";
            bool spectator=shot=="Return";
            bool footing=shot=="Footing";
            bool close=shot=="Pair";
            bool orders=shot=="Board" || shot=="Hooks" || shot=="Passage" || captain || close;
            bool rally=shot=="Rally";
            bool stern=shot=="Quarterdeck";
            bool period=stern && HasFlag("-voyageWindow");
            bool below=shot=="Axe" || shot=="Hatch";
            bool lead=shot=="Finish" || shot=="Lead" || stern || below;
            if(!orders && !rally && !lead && !push && !footing && !spectator && shot!="Rush" && shot!="Skirmish" && shot!="Volley")
                throw new ArgumentException("Unknown automated voyage take "+shot);
            if(captain || close)
            {
                Hands=new Crew(1710);
                PrepareKite(captain,true);
            }
            Verify(!OnJackal && gangways!=null,"working party aboard");
            int lane=gangways.Paths.Length/2;
            var path=gangways.Paths[lane];
            if(push) FilmStartingStep(path.Base(1));
            if(!captain && !push)
            {
                me.Pose.Feet=new Vector3(close ? -.31f : .62f,0,path.z-(close ? 1.66f : 2.83f));
                FilmLook(path.Base(1)+Vector3.up);
            }
            void Order()
            {
                Verify(ApplyGrapple(LocalId,false),"boarding order");
                Verify(fight.Paired==captain,"captain took correct post");
                Debug.Log($"PG-Test boarding {shot} side {fight.Side}, post {fight.CaptainPost}, lane {lane}, {Hands.Roster.Count} hands, {Range.Watch[fight.Ship].Length} defenders");
            }
            if(orders)
            {
                Phase stage=Phase.Free;
                bool hooks=false,chain=false,plank=false;
                yield return shoot(1164,f=>
                {
                    if(f==31) Order();
                    if(fight.Stage!=stage)
                    {
                        stage=fight.Stage;
                        Debug.Log($"PG-Test boarding {stage} at {f}");
                        hooks|=stage==Phase.Cast;
                        chain|=stage==Phase.Haul;
                        plank|=stage==Phase.Lay;
                    }
                    if(captain || !fight.Active) return;
                    // Turn at eye level from the tackle to the landing. The
                    // observer's feet stay clear of the carriers and gun lanes.
                    var target=path.Base(fight.Side)+Vector3.up;
                    if(stage==Phase.Cast) target.y+=.21f*Fade(.31f,.87f,fight.Clock);
                    if(stage==Phase.Haul) target.y+=.21f*(1-Fade(0,.63f,fight.Clock));
                    if(stage==Phase.Lay)
                    {
                        var lift=new Boarding.Lift(fight.Clock);
                        target=Vector3.Lerp(target,path.Carry(fight.Side,lift)+Vector3.up*.52f,Fade(0,.8f,fight.Clock));
                        target=Vector3.Lerp(target,crossing.Near(lane)+Vector3.up*.88f,Fade(2.05f,2.94f,fight.Clock));
                    }
                    if(fight.Bridged)
                        target=Vector3.Lerp(crossing.Near(lane),crossing.Entry(lane),Fade(.12f,2.41f,fight.Clock))+Vector3.up*.88f;
                    FilmLook(target);
                });
                Verify(hooks && chain && plank && fight.Bridged,"hook, chain, plank, charge");
                if(shot=="Passage") Verify(crossing.Away(Watch.Poses[4].Feet),"carrier reached the other ship");
                yield break;
            }

            var end=new WaitForEndOfFrame();
            for(int f=0;f<65+filmOffset;f++) yield return end;
            Order();
            for(int f=0;f<1800 && !fight.Bridged;f++) yield return end;
            Verify(fight.Bridged,"bridged before action");
            // The grapple can finish during the step after the moving-deck
            // snapshot was taken. Validate floors against the first snapshot
            // that also contains a bridge.
            if(footing || lead)
            {
                for(int f=0;f<12 && !crossing.Fight.Bridged;f++) yield return end;
                Verify(crossing.Fight.Bridged,"bridged floor sample");
            }
            if(push)
            {
                yield return FilmPlayerPush(shoot,lane);
                yield break;
            }
            if(footing)
            {
                yield return FilmFooting(shoot);
                yield break;
            }
            if(spectator)
            {
                yield return FilmHomeward(shoot,lane);
                yield break;
            }
            // Rush is seen through the captain's eyes. Finish and Lead leave
            // the observing captain at home and send a second player forward.
            var spot=gangways.Entry(fight,lane);
            var stand=spot+new Vector3(2.79f*fight.Side*fight.Ahead,0,-3.26f);
            if(!fight.OpenDeck(stand)) stand=new Vector3(.24f,0,-.26f);
            var guards=Range.Watch[fight.Ship];
            float facing=270;
            if(below)
            {
                // This pair starts in the lower hold, clear of the aft store.
                // Validate the actual deck and crew after the grapple settles.
                stand=new Vector3(1.55f,guards[3].Feet.y,-1.18f);
                Verify(stand.y<0,"lower-deck watch on station");
                var start=FilmClearFloor(stand);
                facing=Bearing(crossing.Here(guards[3].Feet)-start);
            }
            if(shot=="Rush") me.Pose.Feet=crossing.Here(stand);
            var mateFeet=crossing.Here(stand);
            filmLeg=4;
            if(lead && !below)
            {
                filmLane=lane;
                filmLeg=0;
                mateFeet=FilmOpenStep(path.Base(fight.Side),2,fight.Side);
                facing=Bearing(crossing.Near(lane)-mateFeet);
                Debug.Log($"PG-Test partner starts {mateFeet:F3}, lane {lane} on {path.Base(fight.Side):F3}");
            }
            var mate=lead ? FilmPartner(mateFeet,facing) : null;
            if(lead)
            {
                SelectFirearm(mate,Inventory.Melee);
                mate.Look=mate.Bag.Look(mate.Key);
                mate.Strap=mate.Bag.Stowed(mate.Key);
                captainRoute=fight.Plan==null ? null : new BoardingPassage(fight.Plan);
            }
            var centre=spot+new Vector3(.97f*fight.Side*fight.Ahead,1.04f,0);
            if(lead && !below) Debug.Log($"PG-Test entry {spot}, centre {centre}");
            else Debug.Log($"PG-Test stand {stand} entry {spot}, centre {centre}");
            FilmLook(crossing.Here(centre));
            int injuries=0,wonAt=-1,warmup=0;
            int retreatAt=-1,defeatAt=-1,surrenderAt=-1;
            // Wait off camera for the opening volley and first push. Neither
            // the captain nor the flanking rifles are given a surrender cue.
            if(stern)
            {
                // A small patrol can lose morale in less than eight seconds.
                // Keep enough lead time to see the captain before the break.
                float start=PatrolChoice%10<=3 ? 2 : 10;
                while(fight.Stage==Phase.Storm && fight.Clock<start)
                {
                    FilmLead(mate,warmup++,guards);
                    yield return end;
                }
                Debug.Log($"PG-Test quarterdeck watch {guards[0].Feet}, centre {guards[0].Facing} after {warmup}");
            }
            yield return shoot(rally ? 1020 : shot=="Rush" ? 1310 : below ? 468 : period ? 1872 : lead ? 2830 : 1070,f=>
            {
                if(lead) FilmLead(mate,warmup+f,guards);
                if(below && f%60==0)
                    Debug.Log($"PG-Test hold {f} player {crossing.There(mate.Pose.Feet)} W4 {guards[4].Feet} {guards[4].Action} W5 {guards[5].Feet} {guards[5].Action}");
                // The second take exercises the normal morale break on cue.
                // Use distant casualties only. Stand-down, surrender and the
                // crew's cheer are all consequences of the real loss counter.
                if(rally && fight.Stage==Phase.Storm && f>=595)
                {
                    while(EnemyLosses(guards)-initialEnemyLosses<enemyLimit)
                    {
                        float furthest=0;
                        int pick=-1;
                        for(int i=0;i<guards.Length;i++)
                        {
                            if(guards[i].Health.Dead) continue;
                            float d=(guards[i].Feet-stand).sqrMagnitude;
                            if(d>furthest){pick=i;furthest=d;}
                        }
                        if(pick<0) break;
                        guards[pick].Health.Damage(100);
                        injuries++;
                    }
                }
                if(wonAt<0 && fight.Stage==Phase.Victory) wonAt=f;
                if(retreatAt<0 && fight.Stage==Phase.Retreat) retreatAt=f;
                if(defeatAt<0 && fight.Stage==Phase.Defeat) defeatAt=f;
                if(stern && surrenderAt<0 && guards[0].Action==TaskAtSea.Surrender) surrenderAt=f;
                if(!fight.Active) return;
                var point=centre;
                point.y-=wonAt>=0 ? .36f*Fade(wonAt,wonAt+91,f) : 0;
                FilmLook(crossing.Here(point));
            },0,()=>wonAt>=0 && fight.Clock>4.5f || lead && (retreatAt>=0 || defeatAt>=0) &&
                (!fight.Active || fight.Stage==Phase.Defeat || fight.Clock>4.5f));
            if(lead && !below)
            {
                Debug.Log($"PG-Test partner reached leg {filmLeg}, attacks {mate.Thrusts}, HP {mate.Health.HP}, parries requested {filmParries}");
                Verify(filmLeg>=2,"partner walked onto the centre plank");
            }
            Debug.Log($"PG-Test battle {shot} {fight.Stage}, victory {wonAt}, {injuries} staged distant casualties, HP {me.Health.HP}, morale {fight.PirateMorale}/{fight.EnemyMorale}");
            if(rally) Verify(wonAt>=0 && wonAt<840,"witnessed surrender");
            if(stern)
            {
                // The matched drill is a real battle. A retreat should leave
                // a complete take and report, never a false surrender marker.
                Debug.Log($"PG-Test quarterdeck result victory {wonAt}, retreat {retreatAt}, defeat {defeatAt}, surrender {surrenderAt}, captain HP {guards[0].Health.HP}");
                if(wonAt>=0)
                    Verify(surrenderAt>=wonAt || guards[0].Health.Dead,"captain surrendered or fell");
                else if(period && fight.Stage==Phase.Storm)
                {
                    Verify(surrenderAt<0,"patrol still defending");
                    Debug.Log("PG-Test battle still in progress at the end of the observation window");
                }
                else Verify((retreatAt>=0 || defeatAt>=0) && surrenderAt<0,"natural retreat or loss");
            }
        }

        Vector3 FilmClearFloor(Vector3 stand)
        {
            var start=crossing.Here(stand);
            bool free=fight.OpenDeck(stand);
            bool floor=crossing.Floor(start,out var y);
            bool occupied=Blocked(2,start,start);
            Debug.Log($"PG-Test start {stand}, foot {start}, open {free}, floor {floor} at {y:F4}, occupied {occupied}");
            Verify(free,"open start on patrol");
            Verify(floor && Mathf.Abs(y-start.y)<.02f,"level start on patrol");
            Verify(!occupied,"clear of other sailors on patrol");
            return start;
        }

        WarshipPlan.Stair filmFlight;

        // Start a second player on an actual clear spot in the after hold.
        // A living player over the rail is enough to lead a boarding party.
        // The ordinary crew decide who fights and who follows down the stairs.
        IEnumerator FilmFooting(FilmFrames shoot)
        {
            var args=Environment.GetCommandLineArgs();
            int option=Array.IndexOf(args,"-voyageTumble");
            int tumble=0,downed=-1;
            if(option>=0 && (option+1>=args.Length || !int.TryParse(args[option+1],out tumble) ||
                tumble<1 || tumble>2)) throw new ArgumentException("Expected -voyageTumble 1 (forward) or 2 (backward)");
            var plan=fight.Plan;
            Verify(plan!=null,"patrol with open hatch");
            filmFlight=Array.Find(plan.stairs,s=>s.top==0 && s.bottom<0 && s.start<0);
            Verify(filmFlight.bottom<0,"aft flight");
            var low=filmFlight.Foot;
            foreach(var s in plan.stairs)
                if(s.top==filmFlight.bottom && s.start<0 && s.bottom<low.y) low=s.Foot;
            var stand=low-Vector3.forward*1.56f;
            var feet=FilmClearFloor(stand);
            var mate=FilmPartner(feet,Bearing(crossing.Here(low)-feet));
            SelectFirearm(mate,Inventory.Melee);
            mate.Look=mate.Bag.Look(mate.Key);
            mate.Strap=mate.Bag.Stowed(mate.Key);
            var run=new int[Watch.Poses.Length];
            var enter=new Vector3[run.Length];
            var last=new Vector3[run.Length];
            // Stage only the optional paired fall. Normal Footing starts
            // every follower at its real post and still checks the full walk.
            const int subject=13;
            if(tumble!=0)
            {
                var start=Vector3.Lerp(filmFlight.Rim,filmFlight.Foot,.45f);
                var post=crossing.Here(start);
                Verify(plan.Floor(start,out float y) && Mathf.Abs(y-start.y)<.002f &&
                    !Blocked(CrewWatch.Id(subject),post,post),"free stair centre on the physical flight");
                var actor=Watch.Poses[subject];
                Verify(actor.Recruit!=0 && !actor.Health.Disabled,"active subject for the staged fall");
                actor.Feet=post;
                actor.Facing=Bearing(crossing.Here(filmFlight.Foot)-post);
                actor.Action=TaskAtSea.Walk;
                Watch.Poses[subject]=actor;
                advance[subject]=1;
                Debug.Log($"PG-Test staged footing C{subject} start {start:F4}, heading {actor.Facing:F2}");
            }
            float best=0;
            int slot=-1,reached=-1,frame=-1;
            Debug.Log($"PG-Test footing at {stand}, flight {filmFlight.Rim} to {filmFlight.Foot}");
            yield return shoot(2040,f=>
            {
                frame=f;
                if(!fight.Bridged) return;
                mate.LastInput=Time.time;
                mate.Input=new Command{Yaw=Bearing(crossing.Here(low)-mate.Pose.Feet),Buttons=GuardButton};
                FilmLook(crossing.Here(filmFlight.Rim)+Vector3.up*.8f);
                if(tumble!=0 && f==8)
                {
                    // Leave the ordinary boarding duty in control between
                    // setup and contact. Never alter the falling animation.
                    ref var actor=ref Watch.Poses[subject];
                    var at=crossing.There(actor.Feet);
                    Verify(!actor.Health.Disabled && Mathf.Abs(at.x-filmFlight.x)<=.302f &&
                        Mathf.Abs(filmFlight.Height(at.z)-at.y)<.10f && at.y<-.70f && at.y> -1.55f,
                        $"staged impact over the middle boards {at:F4}");
                    reached=f;
                    downed=subject;
                    int hp=actor.Health.HP;
                    var travel=Quaternion.Euler(0,actor.Facing,0)*(tumble==1 ? Vector3.forward : Vector3.back);
                    WoundBoarder(CrewWatch.Id(subject),CharacterHealth.Maximum,travel);
                    Debug.Log($"PG-Test staged tumble {tumble} f{f} C{subject} recruit {actor.Recruit} feet {at:F4} heading {actor.Facing:F2} travel {actor.Health.Travel:F4} HP {hp} to {actor.Health.HP}");
                    Verify(actor.Health.Dead && Vector3.Dot(actor.Health.Travel,travel)>.999f,"staged tumble retained damage and travel");
                }
                for(int i=0;tumble==0 && i<run.Length;i++)
                {
                    ref var hire=ref Watch.Poses[i];
                    if(hire.Recruit==0 || hire.Health.Disabled || !crossing.Away(hire.Feet))
                    {run[i]=0;continue;}
                    var local=crossing.There(hire.Feet);
                    if(Mathf.Abs(local.x-filmFlight.x)>.66f ||
                        (local.z-filmFlight.start)*(local.z-filmFlight.end)>0 ||
                        Mathf.Abs(filmFlight.Height(local.z)-local.y)>.14f)
                    {run[i]=0;continue;}
                    if(run[i]>0 && Vector3.Distance(last[i],local)>.32f) run[i]=0;
                    if(run[i]++==0) enter[i]=local;
                    last[i]=local;
                    float drop=enter[i].y-local.y;
                    if(drop<=best || run[i]<14 || Mathf.Abs(local.z-enter[i].z)<1)continue;
                    best=drop;
                    slot=i;
                    if(drop>1 && reached<0)
                    {
                        reached=f;
                        Debug.Log($"PG-Test footing C{i} {f-run[i]+1} to {f}, {enter[i]} to {local}");
                    }
                }
#if !PG_TEST_PRE_VOYAGE
                int since=f-reached;
                if(downed>=0 && (since is 15 or 30 or 45 or 60 or 84 or 120 or 210))
                {
                    var body=displayHands?.Body(downed);
                    if(body!=null)
                    {
                        body.FilmBody(out var hip,out _,out var head,out _,out _);
                        var key=body.Wardrobe?.Motion?.Id ?? 0;
                        Debug.Log($"PG-Test tumble {tumble} f{f} +{since} C{downed} V{key} hip {crossing.There(hip):F4} head {crossing.There(head):F4}");
                    }
                }
#endif
            },0,()=>!fight.Bridged || reached>=0 && frame>=reached+282 ||
                (fight.Stage==Phase.Victory || fight.Stage==Phase.Defeat) && fight.Clock>2);
            if(tumble!=0) Verify(downed>=0 && frame>=reached+84,"staged fall and landing observed");
            else
            {
                Debug.Log($"PG-Test footing C{slot} descended {best:F4} m, at {reached}, last {frame}, stage {fight.Stage}");
                Verify(reached>=0 && best>1,"a follower descended at least a metre along the aft flight");
            }
        }

        int filmLane,filmLeg,filmParries;

        // As in LiveBoardTest, approach a standing foe and ask the ordinary
        // attack code for a cut. No team receives scripted hits or immunity.
        void FilmLead(Sailor mate,int frame,PatrolRange.Watchman[] guards)
        {
            mate.LastInput=Time.time;
            mate.Input=new Command{Yaw=mate.Pose.Yaw};
            if(fight.Stage!=Phase.Storm || mate.Health.Disabled) return;
            var feet=mate.Pose.Feet;
            if(filmLeg<4)
            {
                // Walk just behind the first file, using actual command input.
                // Never move a recruit to make room for the player.
                if(fight.Clock<.91f) return;
                var gate=filmLeg switch {
                    0=>gangways.Paths[filmLane].Base(fight.Side),
                    1=>crossing.Near(filmLane),
                    2=>crossing.Far(filmLane),
                    _=>crossing.Entry(filmLane)
                };
                var across=gate-feet;
                across.y=0;
                if(across.sqrMagnitude<.0324f)
                {
                    filmLeg++;
                    Debug.Log($"PG-Test partner f{frame} leg {filmLeg}, position {feet:F3}");
                }
                mate.Input.Yaw=Mathf.MoveTowardsAngle(mate.Pose.Yaw,Bearing(across),4.5f);
                var move=Quaternion.Euler(0,-mate.Input.Yaw,0)*Vector3.ClampMagnitude(across/.09f,1);
                mate.Input.Move=new Vector2(move.x,move.z);
                mate.Input.Buttons=GuardButton;
                if(filmLeg<3)return;
            }
            if(!crossing.Away(feet) || crossing.Home(feet))return;
            float nearest=float.PositiveInfinity;
            int foe=-1;
            for(int j=0;j<guards.Length;j++)
            {
                if(!guards[j].Combatant) continue;
                var delta=crossing.Here(guards[j].Feet)-feet;
                if(Mathf.Abs(delta.y)>1 || delta.sqrMagnitude>=nearest) continue;
                nearest=delta.sqrMagnitude;
                foe=j;
            }
            if(foe<0 || filmLeg<4 && nearest>1.5f*1.5f) return;
            var line=crossing.Here(guards[foe].Feet)-feet;
            mate.Input.Move=Vector2.zero;
            var direction=(line-Vector3.up*.31f).normalized;
            mate.Input.Pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;
            float target=Bearing(line);
            mate.Input.Yaw=Mathf.MoveTowardsAngle(mate.Pose.Yaw,target,5);
            mate.Input.Buttons=GuardButton;
            bool facing=Mathf.Abs(Mathf.DeltaAngle(mate.Input.Yaw,target))<32;
            if(facing && mate.MeleeCooldown<=0 && frame%5==0)
                foreach(var strike in stabs)
                    if(strike.Target==2 && strike.Contact-AuthorityFrame.Time<.29f &&
                        strike.Contact>=AuthorityFrame.Time)
                    {
                        ApplyFirearm(2,new FirearmInput{Slot=mate.Key,Action=FirearmAction.Parry,
                            Revision=mate.Bag.Revision,Direction=direction});
                        filmParries++;
                        return;
                    }
            if(nearest>1.29f*1.29f)
            {
                if(captainRoute!=null && nearest>1.88f*1.88f)
                    line=crossing.Here(captainRoute.Next(crossing.There(feet),guards[foe].Feet))-feet;
                line.y=0;
                var local=Quaternion.Euler(0,-mate.Input.Yaw,0)*Vector3.ClampMagnitude(line/.09f,1);
                mate.Input.Move=new Vector2(local.x,local.z);
            }
            else if(facing && frame%6==0 && mate.MeleeCooldown<=0)
                ApplyFirearm(2,new FirearmInput{Slot=mate.Key,Action=FirearmAction.Fire,
                    Revision=mate.Bag.Revision,Direction=direction});
        }

        Vector3 leadCentre,leadSpeed;

        // After the first clash either side can push down the gun deck.
        // Keep the same camera rule in the archived player and the rebuild.
        // Work in prize coordinates so rolling hulls don't steer the lens.
        void FollowBoarders(int frame,float resolve,ref Vector3 from,ref Vector3 at)
        {
            if(frame==0)
            {
                leadCentre=new Vector3(0,0,1.8f);
                leadSpeed=Vector3.zero;
            }
            // Raise the viewing position over the first ranks. A guard can
            // extend a blade above head height during the countercharge.
            from.y+=.77f*Fade(229,423,frame);
            if(frame<616) return;
            var sum=Vector3.zero;
            int living=0;
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit==0 || p.Health.Dead || !crossing.Away(p.Feet)) continue;
                var foot=crossing.There(p.Feet);
                if(Mathf.Abs(foot.y)>.43f) continue;
                sum+=foot;
                living++;
            }
            var focus=living>0 ? sum/living : leadCentre;
            focus.x=Mathf.Clamp(focus.x,-.66f,2.21f);
            focus.z=Mathf.Clamp(focus.z,-7.6f,7.6f);
            focus.y=0;
            leadCentre=Vector3.SmoothDamp(leadCentre,focus,ref leadSpeed,.58f,3.45f,1f/60);
            float pan=Fade(795,1023,frame);
            // The upper stair occupies the port run. Pass over the
            // starboard trucks, short of the raised stern and bow decks.
            var eye=new Vector3(3.24f,2.83f-.32f*resolve,Mathf.Clamp(leadCentre.z-2.43f,-6.84f,7.82f));
            from=Vector3.Lerp(from,eye,pan);
            at=Vector3.Lerp(at,leadCentre+Vector3.up*(1.02f-.21f*resolve),pan);
        }

        void FilmBoardCamera(string shot,int frame)
        {
            if(FilmFocus(frame)) return;
            if(shot=="Return")
            {
                FilmDeckReturn();
                return;
            }
            Vector3 from,at;
            float fov;
            if(shot=="Passage")
            {
                // In the fixed T6 roster the fifth hire carries the centre
                // plank. Follow the same actor through the entire crossing.
                var centre=Watch.Poses[4].Feet;
                float close=Fade(84,199,frame);
                float enter=Fade(674,817,frame);
                float engage=Fade(809,941,frame);
                float lift=Fade(505,612,frame)-Fade(864,933,frame);
                from=centre+new Vector3(-1.18f+.68f*close+.82f*enter-1.06f*engage,
                    3.05f-.86f*close+.22f*enter+.47f*engage+1.14f*lift,-3.42f+1.16f*close-.43f*enter);
                at=centre+new Vector3(.26f,.98f,.04f);
                fov=56;
            }
            else if(shot=="Hooks")
            {
                float drift=Fade(72,719,frame);
                float lift=Fade(539,649,frame);
                float go=Fade(675,835,frame);
                var lane=gangways.Paths[gangways.Paths.Length/2];
                from=new Vector3(1.72f-.6f*lift+1.54f*go,1.54f+.58f*lift+.22f*go,lane.z-.96f+1.36f*drift);
                at=new Vector3(lane.rail-.78f-.71f*lift,1.11f-.34f*lift,lane.z);
                at.y+=.49f*(Fade(283,325,frame)-Fade(348,396,frame));
                if(fight.Bridged) at=Vector3.Lerp(at,crossing.Entry(gangways.Paths.Length/2)+Vector3.up*.96f,go);
                fov=52;
            }
            else
            {
                float advance=Fade(141,642,frame);
                float pursuit=Fade(609,1218,frame);
                float resolve=fight.Stage==Phase.Victory ? Fade(.22f,1.51f,fight.Clock) : 0;
                if(shot=="Footing")
                {
                    var top=filmFlight.Rim;
                    var bottom=filmFlight.Foot;
                    from=filmReverse ? top+new Vector3(.16f,2.23f,1.62f) :
                        bottom+new Vector3(.21f,1.38f,-2.19f);
                    at=Vector3.Lerp(top,bottom,filmReverse ? .36f : .58f)+Vector3.up*.92f;
                    fov=60;
                }
                else if(shot=="Quarterdeck")
                {
                    var centre=Range.Watch[fight.Ship][0].Feet;
                    float close=Fade(0,729,frame);
                    // Along the transom, clear of the wheel and pin rail.
                    from=centre+new Vector3(2.77f-.27f*close,1.43f-.33f*resolve,.33f+.38f*close);
                    at=centre+new Vector3(0,1.01f-.35f*resolve,.07f);
                    fov=51;
                    if(PatrolChoice%10<=3)
                    {
                        // Stand inboard of the narrower transom's shrouds.
                        from=centre+new Vector3(1.98f-.21f*close,1.42f-.34f*resolve,.06f+.51f*close);
                        at=centre+new Vector3(0,.96f-.31f*resolve,.28f);
                        fov=64;
                    }
                }
                else if(shot=="Axe" || shot=="Hatch")
                {
                    // The shipwrights fight under the upper gun deck.
                    // Film the actual lower-deck defence from either end.
                    var watch=Range.Watch[fight.Ship];
                    var centre=crossing.There(crew[2].Pose.Feet);
                    float lift=Fade(21,139,frame);
                    float second=Fade(221,333,frame);
                    float floor=watch[4].Feet.y;
                    var guard=Vector3.Lerp(watch[4].Feet,watch[5].Feet,second);
                    at=Vector3.Lerp(centre,guard,.38f);
                    at.y=floor+1.01f;
                    from=shot=="Axe" ? new Vector3(-.94f+1.71f*lift+.86f*second,floor+1.39f,-1.96f+2.08f*second) :
                        new Vector3(.84f-1.07f*lift,floor+1.47f,4.87f+.34f*second);
                    fov=57;
                }
                else if(shot=="Skirmish" || shot=="Lead")
                {
                    // Turn from the bridge mouth towards the main deck.
                    from=new Vector3(.87f-1.26f*advance,2.26f-.36f*advance,-.94f+2.61f*pursuit);
                    at=new Vector3(-3.54f+3.29f*advance+1.87f*pursuit,1.04f-.42f*resolve,1.21f+2.06f*advance);
                    fov=57;
                    if(PatrolChoice%10<=3)
                    {
                        from=new Vector3(1.05f-.93f*advance,2.38f-.44f*advance,-3.57f+.49f*pursuit);
                        at=new Vector3(-1.79f+1.63f*advance,.94f-.34f*resolve,.75f+.64f*advance);
                        fov=54;
                    }
                    else if(shot=="Lead") FollowBoarders(frame,resolve,ref from,ref at);
                }
                else if(shot=="Volley")
                {
                    // A reverse angle for the other watch and the gun line.
                    from=new Vector3(3.18f-1.73f*advance,2.55f-.49f*pursuit,6.82f+.82f*pursuit);
                    at=new Vector3(-2.48f+3.06f*advance,.95f-.42f*resolve,1.69f+2.12f*pursuit);
                    fov=54;
                }
                else
                {
                    from=new Vector3(-2.12f+.78f*pursuit,2.32f-.58f*resolve,3.14f-.77f*pursuit);
                    at=new Vector3(1.12f+1.13f*pursuit,1.02f-.39f*resolve,4.98f);
                    fov=51;
                }
                from=crossing.Here(from);
                at=crossing.Here(at);
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=fov;
        }
    }
}
