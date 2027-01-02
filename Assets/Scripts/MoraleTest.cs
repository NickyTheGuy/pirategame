using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool moraleTest=HasFlag("-moraleTest");
        readonly bool escapeTest=HasFlag("-escape"), lateTest=HasFlag("-leftBehind"), fallTestMorale=HasFlag("-downed");

        IEnumerator StartKiteDrill()
        {
            // Let the new solo session finish spawning its ship and crew.
            yield return null;
            if(PatrolBoard) StrikeSails(PatrolRange.Berth(PatrolChoice));
            if(PassingDrill || PatrolBoard && HasFlag("-matchBoard")) { MatchBoardingDrill(); yield break; }
            if(PatrolBoard && PatrolOutfit>3)
            {
                PrepareRaid();
                FitRaidCrew(PatrolOutfit);
                AlignDrill(PatrolChoice);
            }
            else PrepareKite(!PatrolBoard && !HasFlag("-boardingDrill"),!PatrolBoard);
            if(!PatrolBoard) yield break;
            command.Yaw=36;
            pitch=PatrolOutfit>=8 ? -12 : PatrolOutfit>=5 ? -2 : 6;
            if(HasFlag("-raidTest")) StartCoroutine(RaidTest());
        }

        void PrepareKite(bool paired,bool moored)
        {
            if(moored) { Range.Brigs[0].Position=new Vector2(13.4f,-1); StrikeSails(0); }
            ChangeSoloShip(2,crew[LocalId]);
            Shipyard.Menu?.ChangeShip();
            PrepareParty(LocalId,paired);
            command.Yaw=90;
            pitch=10;
        }

        void PrepareParty(ulong captain,bool paired)
        {
            int required=gangways.Hands-(paired ? 1 : 0);
            while(Hands.Roster.Count<required) Verify(Hands.Hire(Hands.Offers[0]),"hire boarding party");
            Watch.Sync(Hands,Battery,Hull);
            var path=gangways.Paths[0];
            crew[captain].Pose.Feet=paired ? path.Station(1,0) :
                PatrolChoice>=WarshipPlan.FirstMerchant ? MerchantLookout() : path.Base(1)-Vector3.right*.89f;
            if(!solo) SendRoster();
        }

        // Stage only the casualties and the captain's starting position. Crew movement,
        // breaking ranks, return, cargo, damage and cast-off run on the voyage authority.
        void StageMorale()
        {
            if(crew.Count<(solo ? 1 : 2) || !crew.TryGetValue(1,out var captain)) return;
            trialClock+=Time.fixedDeltaTime;
            if(trialStep==0 && trialClock>1)
            {
                if(solo && PatrolBoard)
                {
                    Verify(!OnJackal && InRangeSide!=0,"selected patrol alongside the Black Kite");
                }
                else if(solo)
                {
                    SetBoardingDrill();
                    Verify(InRangeSide==0 && !ApplyGrapple(1,false),"T1 locked with hires and a target");
                    PrepareKite(false,true);
                }
                else
                {
                    if(OnJackal) return;
                    if(PatrolChoice>=WarshipPlan.FirstMerchant)
                    {
                        Range.Deploy(PatrolChoice,true);
                        AlignDrill(PatrolChoice);
                        Verify(!ApplyGrapple(1,false),"intact merchant cannot be boarded");
                        StrikeSails(PatrolRange.Berth(PatrolChoice));
                    }
                    else
                    {
                        Range.Brigs[0].Position=new Vector2(13.4f,-1);
                        StrikeSails(0);
                    }
                    PrepareParty(1,false);
                }
                if(escapeTest || lateTest || fallTestMorale)
                {
                    foreach(var id in crew.Keys) Verify(TryCreditSilver(id,17),"previous earnings");
                    cargo.Items.Add(new Parcel(Inventory.Parcel(new Stack(Item.Coins,5),new Stack(Item.PistolAmmo,10),
                        new Stack(Item.Linen,3),new Stack(Item.Hat))) {
                        Data=new Parcel.State { Id=300,Origin=-1,Place=Stowage.Rack,Slot=0,Feet=cargo.Berth(0) }
                    });
                }
                Verify(ApplyGrapple(1,false),"T2+ order");
                trialStep++;
            }
            if(trialStep==1 && fight.Stage==Phase.Storm && fight.Clock>.35f)
            {
                Verify(fight.PirateMorale==100 && fight.EnemyMorale==100,"fresh morale");
                captain.Health.Damage(1);
                Range.Watch[fight.Ship][0].Health.Damage(1);
                trialStep++;
            }
            if(trialStep==2 && fight.Clock>.54f)
            {
                Verify(fight.PirateMorale==100 && fight.EnemyMorale==100,"wounds cost no morale");
                var guards=Range.Watch[fight.Ship];
                if(escapeTest || lateTest || fallTestMorale)
                {
                    if(!solo) crew[2].Health.Damage(100);
                    for(int i=0;i<pirateLimit-(solo ? 1 : 2);i++) Watch.Poses[berthAt[i]].Health.Damage(100);
                }
                else guards[0].Health.Damage(100);
                trialStep++;
            }
            if(trialStep==3 && fight.Clock>(lateTest ? 3.1f : 1.06f))
            {
                if(escapeTest || lateTest || fallTestMorale)
                {
                    Verify(fight.PirateMorale==MoralePercent(pirateLimit-1,pirateLimit),"one loss per casualty");
                    if(!escapeTest) captain.Pose.Feet=crossing.Here(fight.Entry)+Vector3.forward*1.2f;
                    Watch.Poses[berthAt[pirateLimit-(solo ? 1 : 2)]].Health.Damage(100);
                }
                else
                {
                    Verify(fight.EnemyMorale==MoralePercent(2,enemyLimit),"captain double loss");
                    for(int i=1;i<=enemyLimit-2;i++) Range.Watch[fight.Ship][i].Health.Damage(100);
                }
                trialStep++;
                trialClock=0;
            }
            if(trialStep==4 && fight.Stage==Phase.Retreat)
            {
                Verify(!HiresAboard(),"survivor still across");
                if(fallTestMorale) captain.Health.Damage(100);
                trialStep++;
            }
            if(trialStep==5 && fight.Stage==Phase.Defeat)
            {
                Verify(HiresAboard() && captain.Health.Dead==!escapeTest,"race resolved at home");
                trialStep++;
            }
            if(trialStep==6 && !fight.Active)
            {
                Verify(!captain.Health.Dead && (escapeTest || captain.Health.HP==100),"returned to ship");
                var crate=cargo.Find(300).Contents;
                Verify(crate[0].Empty && crate[1].Count==10 && crate[2].Count==3 && crate[3].Kind==Item.Hat,
                    "selective loss in mixed cargo");
                Verify(captain.Bag[Inventory.PackStart+1].Empty && Chest[Chest.LootStart].Empty &&
                    Chest[Chest.LootStart+2].Empty && Chest[Inventory.PlankSlot].Count>0 &&
                    Chest[Inventory.JackalArms].Count>0 && Stack.IsCutlass(captain.Bag[Inventory.Melee].Kind),"loot loss and exemptions");
                Debug.Log("PG-Test authority verified race, ransom and supplies");
                trialStep++;
            }
        }

        IEnumerator MoraleTrial()
        {
            helmTest=true;
            command.Yaw=90;
            pitch=11;
            var last=Phase.Free;
            bool cheer=false, retreat=false, defeat=false, broken=false;
            float stop=Time.realtimeSinceStartup+100;
            while(Time.realtimeSinceStartup<stop)
            {
                if(view) yield return new WaitForEndOfFrame();
                else yield return null;
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    if(last==Phase.Muster) { command.Yaw=90; pitch=7; }
                    Debug.Log($"PG-Test {last} T{PirateTier} morale {fight.PirateMorale}/{fight.EnemyMorale}");
                }
                if(view && !broken && last==Phase.Storm && (fight.PirateMorale<100 || fight.EnemyMorale<100))
                {
                    view.Capture("PG-Test-Morale");
                    broken=true;
                }
                if(last==Phase.Retreat && !retreat)
                {
                    Verify(fight.PirateMorale==0,"retreat replicated");
                    retreat=true;
                    if(view) view.Capture("PG-Test-Retreat");
                }
                if(last==Phase.Defeat && fight.Clock>.6f)
                {
                    Verify(crew[1].Health.Dead==!escapeTest,"captain result replicated");
                    defeat=true;
                }
                if(defeat && !fight.Active && (!solo || trialStep==7) && !crew[1].Health.Dead && Bag[Inventory.PackStart+1].Empty)
                {
                    Verify(retreat,"retreat before cast-off");
                    Verify(Silver==17,"a lost boarding neither pays nor forfeits earlier silver");
                    Debug.Log("PG-Test morale retreat passed");
                    Application.Quit();
                    yield break;
                }
                if(last!=Phase.Victory) continue;
                if(!cheer && fight.Clock>1.3f)
                {
                    int reward=Purse.VictoryPay(Range.Brigs[fight.Ship].ShipTier);
                    Verify(Silver==Purse.Share(reward,crew.Count,(int)LocalId-1),"one boarding reward before looting");
                    Debug.Log($"PG-Test boarding awarded {Silver} pieces of eight");
                    int yielded=0;
                    var guards=Range.Watch[fight.Ship];
                    for(int i=0;i<guards.Length;i++)
                    {
                        var g=guards[i];
                        if(g.Health.Dead) continue;
                        Verify(g.Action==TaskAtSea.Surrender && g.InHand(true)==Item.Empty && !g.Combatant,"living enemies yielded");
                        if(view)
                        {
                            var model=GetComponent<GunView>().WatchModel(fight.Ship,i);
                            Verify(!model.Kit.Held && !model.GunDrawn && !model.BladeDrawn,"weapon stowed");
                            var bones=model.Wardrobe.Clothes.Surface.bones;
                            float Height(string joint) => Vector3.Dot(System.Array.Find(bones,b=>b.name==joint).position-
                                model.Root.position,model.Root.up);
                            float head=Height("Head");
                            foreach(string side in new[]{"Left","Right"})
                            {
                                Verify(Mathf.Abs(Height(side+"LowerLeg")-.09f)<.045f,"both knees on deck");
                                Verify(Height(side+"Hand")>head && Height(side+"MiddleDistal")>Height(side+"Hand"),"both hands up");
                            }
                            if(i==guards.Length-(PatrolBoard ? 2 : 1))
                            {
                                var actor=model.Root;
                                var at=actor.position+actor.up*.66f;
                                var offset=PatrolBoard ? new Vector3(-.26f,1.2f,1.46f) : new Vector3(-1.85f,.71f,1.13f);
                                CrewPlaytest.Picture(view,"PG-Test-Yield",at+actor.rotation*offset,at,1600);
                            }
                        }
                        yielded++;
                    }
                    Verify(yielded>0 && fight.EnemyMorale==0 && (fight.Plan?.Merchant==true ? cargo.Items.Count==fight.Plan.freight.Length : PatrolBoard ? cargo.Items.Count>0 : cargo.Items.Count==6) &&
                        System.Array.Exists(Watch.Poses,p=>p.Action==TaskAtSea.Cheer),"shared surrender, cheer and prizes");
                    Debug.Log($"PG-Test {yielded} {Range.Brigs[fight.Ship].Fleet} survivors disarmed, both knees down and hands raised");
                    if(view) view.Capture("PG-Test-Surrender");
                    cheer=true;
                }
                if(cheer && fight.Clock>Boarding.CheerSeconds && cargo.Items.Exists(box=>box.Held || box.Home))
                {
                    if(fight.Plan?.Merchant==true)
                    {
                        if(!cargo.Items.Exists(box=>box.Home))continue;
                        Debug.Log($"PG-Test {fight.Plan.key} {cargo.Items.Count} parcels, one or more carried home on {LocalId}");
                    }
                    Debug.Log("PG-Test morale surrender and looting passed");
                    Application.Quit();
                    yield break;
                }
            }
            Verify(false,"morale timeout "+fight.Stage+" step "+trialStep);
        }
    }
}
