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
            bool close=shot=="Pair";
            bool orders=shot=="Board" || shot=="Hooks" || shot=="Passage" || captain || close;
            bool rally=shot=="Rally";
            bool stern=shot=="Quarterdeck";
            bool period=stern && HasFlag("-voyageWindow");
            bool below=shot=="Axe" || shot=="Hatch";
            bool lead=shot=="Finish" || shot=="Lead" || stern || below;
            if(!orders && !rally && !lead && !push && !spectator && shot!="Rush" && shot!="Skirmish" && shot!="Volley")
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
            if(push)
            {
                yield return FilmPlayerPush(shoot,lane);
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
            if(shot=="Rush") me.Pose.Feet=crossing.Here(stand);
            var mate=lead ? FilmPartner(crossing.Here(stand),270) : null;
            if(lead)
            {
                SelectFirearm(mate,Inventory.Melee);
                mate.Look=mate.Bag.Look(mate.Key);
                mate.Strap=mate.Bag.Stowed(mate.Key);
                captainRoute=fight.Plan==null ? null : new BoardingPassage(fight.Plan);
            }
            var centre=spot+new Vector3(.97f*fight.Side*fight.Ahead,1.04f,0);
            Debug.Log($"PG-Test stand {stand} entry {spot}, centre {centre}");
            FilmLook(crossing.Here(centre));
            var guards=Range.Watch[fight.Ship];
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

        // As in LiveBoardTest, approach a standing foe and ask the ordinary
        // attack code for a cut. No team receives scripted hits or immunity.
        void FilmLead(Sailor mate,int frame,PatrolRange.Watchman[] guards)
        {
            mate.LastInput=Time.time;
            mate.Input=new Command{Yaw=mate.Pose.Yaw};
            if(fight.Stage!=Phase.Storm || mate.Health.Disabled || !crossing.Away(mate.Pose.Feet)) return;
            var feet=mate.Pose.Feet;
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
            if(foe<0) return;
            var line=crossing.Here(guards[foe].Feet)-feet;
            var direction=(line-Vector3.up*.31f).normalized;
            mate.Input.Pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;
            mate.Input.Yaw=Bearing(line);
            mate.Input.Buttons=GuardButton;
            if(nearest>1.29f*1.29f)
            {
                if(captainRoute!=null && nearest>1.88f*1.88f)
                    line=crossing.Here(captainRoute.Next(crossing.There(feet),guards[foe].Feet))-feet;
                line.y=0;
                var local=Quaternion.Euler(0,-mate.Input.Yaw,0)*Vector3.ClampMagnitude(line/.09f,1);
                mate.Input.Move=new Vector2(local.x,local.z);
            }
            else if(frame%6==0 && mate.MeleeCooldown<=0)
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
                if(shot=="Quarterdeck")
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
