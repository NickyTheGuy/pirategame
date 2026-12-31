using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool bladeTest=HasFlag("-boardingTest") && HasFlag("-bladeTest");
        int beat;

        // Once the real plank lands, stand two pairs in the open gun lanes.
        // Stage only the commitments. Resolve with the live hit tests and
        // send the ordinary reports, damage and snapshots to both cameras.
        void StageBlades()
        {
            if(crowdTest) { StageCutlassCrew(); return; }
            if(gunnerTest) { StageGunner(); return; }
            float now=AuthorityFrame.Time,t=fight.Clock,z=fight.Gate;
            var guards=Range.Watch[0];
            ref var hire=ref Watch.Poses[0];
            ref var captain=ref guards[0];
            ref var axe=ref guards[1];
            int rifle=guards.Length-1;
            var front=new Vector3(-2.32f,0,z);
            var flank=new Vector3(1.38f,0,z-.54f);
            // The first client can exit the drill while the observer is
            // still finishing its last frame on the server.
            if(!crew.TryGetValue(1,out var player)) return;
            player.Pose.Feet=crossing.Here(front);
            if(crew.TryGetValue(2,out var observer))
                observer.Pose.Feet=crossing.Here(new Vector3(-1.75f,0,z-1.92f));
            hire.Feet=crossing.Here(flank);
            hire.Facing=Bearing(crossing.Here(flank+Vector3.forward)-hire.Feet);
            captain.Feet=front+Vector3.right*1.18f;
            captain.Facing=-90;
            axe.Feet=flank+Vector3.forward*(t<4.6f ? 1.11f : 3.3f);
            axe.Facing=180;
            guards[rifle].Feet=flank+Vector3.forward*(t<4.6f ? 4.5f : t<7.45f ? 1.83f : 1.03f);
            guards[rifle].Facing=180;
            if(beat==0)
            {
                for(int i=0;i<guards.Length;i++) guards[i].Action=TaskAtSea.Fence;
                hire.Action=TaskAtSea.Fence;
                beat++;
            }
            if(t<3.52f) captain.Action=t>1.69f && t<2.63f ? TaskAtSea.Block : TaskAtSea.Fence;
            if(!hire.Health.Disabled) hire.Action=t>=1.1f && t<2.1f ? TaskAtSea.Slash :
                t>3.04f && t<3.98f ? TaskAtSea.Block :
                t>6.09f && t<7.34f ? TaskAtSea.Guard : TaskAtSea.Fence;
            void StrikeAt(int slot,TaskAtSea blow,ulong target)
            {
                ref var guard=ref guards[slot];
                guard.Action=defence[slot].Feet.Blow=blow;
                guard.ActionStart=now;
                guard.Take=beat%CombatMotion.TakeCount;
                BoarderPosition(target,out var feet);
                stabs[slot]=new Strike { Target=target,Contact=now+ContactTime(blow),
                    Direction=feet-crossing.Here(guard.Feet) };
                beat++;
            }
            if(beat==1 && t>=1.1f)
            {
                hire.Action=swords[0].Blow=TaskAtSea.Slash;
                hire.ActionStart=now;
                hire.Take=2;
                cuts[0]=new Strike { Target=2,Contact=now+ContactTime(hire.Action),Direction=axe.Feet-flank };
                beat++;
            }
            if(beat==2 && t>=1.94f) StrikeAt(1,TaskAtSea.Chop,CrewWatch.Id(0));
            if(beat==3 && t>=3.04f) StrikeAt(1,TaskAtSea.Chop,CrewWatch.Id(0));
            if(beat==4 && t>=4.05f) StrikeAt(0,TaskAtSea.Backcut,1);
            if(beat==5 && t>=5.02f) StrikeAt(0,TaskAtSea.Slash,1);
            if(beat==6 && t>=5.13f) StrikeAt(rifle,TaskAtSea.LowThrust,CrewWatch.Id(0));
            if(beat==7 && t>=6.14f) StrikeAt(rifle,TaskAtSea.Thrust,CrewWatch.Id(0));
            if(beat==8 && t>=7.85f) StrikeAt(rifle,TaskAtSea.ButtStrike,CrewWatch.Id(0));
            FinishCut(0,flank,now);
            for(int i=0;i<guards.Length;i++)
                if(stabs[i].Target!=0) FinishThrust(i,now);
        }

        IEnumerator BladeTrial()
        {
            if(crowdTest) { yield return CutlassTrial(); yield break; }
            if(gunnerTest) { yield return GunnerTrial(); yield break; }
            bool clip=solo && HasFlag("-boardingClip");
            if(solo) Time.captureFramerate=clip ? 30 : 50;
            int film=0;
            if(clip) System.IO.Directory.CreateDirectory("Builds/Film");
            using var mix=clip ? new CannonPlaytest.Mix("Boarding") : null;
            bool captain=LocalId==1,ordered=false,parried=false;
            int strikes=0,takes=0,frames=0;
            bool crewHit=false,steelHit=false,gunHit=false,swordHit=false,buttHit=false,lowHit=false;
            float limit=Time.realtimeSinceStartup+(clip ? 470 : 150);
            var end=new WaitForEndOfFrame();
            var guns=GetComponent<GunView>();
            while(Time.realtimeSinceStartup<limit)
            {
                yield return end;
                mix?.Render(fight.Bridged);
                if(!CrewReady || !WatchReady(0) || Watch.Poses[1].Recruit==0) continue;
                if(!ordered && sailing.Ship.Seconds>1 && Range.Brigs[0].Position.x>0)
                {
                    ordered=true;
                    if(captain) { Equip(Inventory.Melee); OrderGrapple(); }
                }
                if(!fight.Bridged) continue;
                float t=fight.Clock,z=fight.Gate;
                var deck=new BoardingDeck(fight,Sea,Range.Brigs[0]);
                command.Yaw=Bearing(deck.Here(captain ? Vector3.right : Vector3.forward)-deck.Here(Vector3.zero));
                pitch=captain ? 16 : 12;
                if(captain && strikes<3 && t>.83f+strikes)
                {
                    RequestFirearm(FirearmAction.Fire);
                    strikes++;
                }
                if(captain && !parried && t>4.17f)
                {
                    RequestFirearm(FirearmAction.Parry);
                    parried=true;
                }
                var player=crew[1];
                if(player.Weapon.Thrust>0) takes|=1<<player.Weapon.Take;
                var guards=Range.Watch[0];
                var hire=displayHands.Body(0);
                var axe=guns.WatchModel(0,1);
                var sword=guns.WatchModel(0,0);
                var rifle=guns.WatchModel(0,guards.Length-1);
                if(clip)
                {
                    string frame=$"Film/Frame{film++:0000}";
                    if(t<1.33f || t>=1.88f && t<3.29f || t>=4 && t<5.59f) view.Capture(frame,1920);
                    else CrewPlaytest.Picture(view,frame,deck.Here(new Vector3(-1.14f,1.59f,z+.23f)),
                        deck.Here(new Vector3(1.38f,1.16f,z+.23f)),1920);
                }
                void Check(string label,float gap,float second=0)
                {
                    Debug.Log($"PG-Test {label} at {t:F3} gap {gap:F3}m / {second:F3}m, trail {steel.TrailSegments}, sparks {steel.Clashes}");
                    Verify(gap<.065f && second<.065f,label+" edge within 6.5 cm");
                    bool metal=label is "block" or "enemy" or "bayonet" or "axe";
                    Verify(steel.Clashes==(metal ? 1 : 0),label+" sparks only on steel");
                    if(!solo && label!="enemy") { frames++; return; }
                    if(label=="player" || label=="enemy" || label=="block") view.Capture($"PG-Test-{label}-{frames++}",1920);
                    else CrewPlaytest.Picture(view,$"PG-Test-{label}-{frames++}",
                        deck.Here(new Vector3(-.67f,1.54f,z+.18f)),deck.Here(new Vector3(1.38f,1.16f,z+.18f)),1920);
                }
                if(player.Contact.Fresh && frames==0) Check("player",player.Display.EdgeGap);
                if(player.Contact.Fresh && frames==2 && t>1.97f && t<2.34f) Check("block",player.Display.EdgeGap,sword.EdgeGap);
                if(hire.Contact.Fresh && !crewHit && t<2)
                {
                    Check("hire",hire.EdgeGap);
                    crewHit=true;
                }
                if(axe.Contact.Fresh && !steelHit && t>3.23f)
                {
                    Check("axe",axe.EdgeGap,hire.EdgeGap);
                    steelHit=steel.Clashes>0;
                }
                if(sword.Contact.Fresh && !sword.Contact.Defending && steel.Clashes>0 && !swordHit && t>4.2f)
                {
                    Check("enemy",sword.EdgeGap,player.Display.EdgeGap);
                    swordHit=true;
                }
                if(rifle.Contact.Fresh && !lowHit && t>5.6f && t<6)
                {
                    Check("low",rifle.EdgeGap);
                    lowHit=true;
                }
                if(rifle.Contact.Fresh && !gunHit && t>6.4f && t<7.4f)
                {
                    Check("bayonet",rifle.EdgeGap,hire.EdgeGap);
                    gunHit=steel.Clashes>0;
                }
                if(rifle.Contact.Fresh && !buttHit && t>8)
                {
                    Debug.Log($"PG-Test stock at {t:F3} gap {rifle.ButtGap:F3}m");
                    Verify(rifle.ButtGap<.075f && steel.Clashes==0,"blunt contact at the butt without sparks");
                    buttHit=true;
                }
                if(t<9) continue;
                Debug.Log($"PG-Test boarding HP player {player.Health.HP}, hire {Watch.Poses[0].Health.HP}, captain {guards[0].Health.HP}, axe {guards[1].Health.HP}. Takes {takes}, marks {hire.VisibleCuts}, {sword.VisibleCuts}");
                Verify(player.Thrusts==3 && takes==7 && guards[0].Health.HP==4,"all takes, one guarded cut");
                Verify(player.Health.HP==65 && guards[1].Health.HP==65,"one parry, one return and a hire cut");
                Verify(Watch.Poses[0].Health.HP==1 && hire.VisibleCuts==2 && sword.VisibleCuts==2,
                    "block, parry and stock leave no extra marks");
                Verify(crewHit && steelHit && swordHit && gunHit && lowHit && buttHit && frames==7,"hire, axe, sword and bayonet contact");
                Debug.Log("Boarding blade test passed");
                Application.Quit();
                yield break;
            }
            Verify(false,"boarding blade timeout");
        }
    }

    internal sealed partial class FirearmView
    {
        internal float EdgeGap=>Contact.Gap(edgeBase,edgeTip);
        internal float ButtGap=>Vector3.Distance(Contact.Point,butt.position);
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal float ButtGap=>Vector3.Distance(Contact.Point,stockEnd.position);
        internal float EdgeGap=>Contact.Gap(edgeBase,edgeTip);
    }
}
