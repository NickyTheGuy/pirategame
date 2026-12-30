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
            bool close=shot=="Pair";
            bool orders=shot=="Board" || shot=="Hooks" || captain || close;
            bool rally=shot=="Rally";
            if(!orders && !rally && shot!="Rush" && shot!="Skirmish" && shot!="Volley" && shot!="Finish")
                throw new ArgumentException("Unknown automated voyage take "+shot);
            if(captain || close)
            {
                Hands=new Crew(1710);
                PrepareKite(captain,true);
            }
            Verify(!OnJackal && gangways!=null,"working party aboard");
            int lane=gangways.Paths.Length/2;
            var path=gangways.Paths[lane];
            if(!captain)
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
                yield break;
            }

            var end=new WaitForEndOfFrame();
            for(int f=0;f<65;f++) yield return end;
            Order();
            for(int f=0;f<1800 && !fight.Bridged;f++) yield return end;
            Verify(fight.Bridged,"bridged before action");
            // Place the observing captain on deck just before recording. The
            // attackers and guards keep their actual formation and combat AI.
            var spot=gangways.Entry(fight,lane);
            var stand=spot+new Vector3(2.79f*fight.Side*fight.Ahead,0,-3.26f);
            if(!fight.OpenDeck(stand)) stand=new Vector3(.24f,0,-.26f);
            if(shot=="Rush") me.Pose.Feet=crossing.Here(stand);
            var centre=spot+new Vector3(.97f*fight.Side*fight.Ahead,1.04f,0);
            Debug.Log($"PG-Test stand {stand} entry {spot}, centre {centre}");
            FilmLook(crossing.Here(centre));
            var guards=Range.Watch[fight.Ship];
            int injuries=0,wonAt=-1;
            yield return shoot(rally ? 1020 : shot=="Rush" ? 1310 : 2380,f=>
            {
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
                if(!fight.Active) return;
                var point=centre;
                point.y-=wonAt>=0 ? .36f*Fade(wonAt,wonAt+91,f) : 0;
                FilmLook(crossing.Here(point));
            },0,()=>wonAt>=0 && fight.Clock>4.5f);
            Debug.Log($"PG-Test battle {shot} {fight.Stage}, victory {wonAt}, {injuries} staged distant casualties, HP {me.Health.HP}, morale {fight.PirateMorale}/{fight.EnemyMorale}");
            if(rally) Verify(wonAt>=0 && wonAt<840,"witnessed surrender");
        }

        void FilmBoardCamera(string shot,int frame)
        {
            Vector3 from,at;
            float fov;
            if(shot=="Hooks")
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
                if(shot=="Skirmish")
                {
                    // Turn from the bridge mouth towards the main deck.
                    from=new Vector3(.87f-1.26f*advance,2.26f-.36f*advance,-.94f+2.61f*pursuit);
                    at=new Vector3(-3.54f+3.29f*advance+1.87f*pursuit,1.04f-.42f*resolve,1.21f+2.06f*advance);
                    fov=57;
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
