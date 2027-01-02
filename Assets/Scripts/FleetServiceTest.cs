using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator FleetServiceTest()
        {
            Debug.Log("PG-Test combat and crew");
            yield return new WaitForSecondsRealtime(1);
            int[] limits={2,5,8,11,15,19,22,30,38};
            int[] counts={4,8,12,18,24,30,38,50,64};
            void Pick(float x,float y)
            {
                var board=Shipyard.Panel[0];
                Vector2 p=board.LocalToWorld(new Vector2(x,y));
                var widget=board.panel.Pick(p);
                Verify(widget!=null,"menu click "+p);
                using var click=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=p,button=0});
                click.target=widget;
                widget.SendEvent(click);
            }
            IEnumerator CaptureMenu(string label,int w=1360,int h=820)
            {
                var target=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
                target.Create();
                Shipyard.Settings.targetTexture=target;
                yield return RefitPlaytest.Capture(target,"PG-Test-"+label);
                Shipyard.Settings.targetTexture=null;
                target.Release();
                Destroy(target);
                yield return null;
                yield return null;
            }
            IEnumerator Board(int n)
            {
                Shipyard.Toggle();
                yield return null;
                yield return null;
                Verify(Shipyard.IsOpen,"open B before T"+n);
                Pick(302,41);
                Pick(UpgradeMenu.CardLeft(n-1)+125,UpgradeMenu.CardTop(n-1)+50);
                Verify(PirateTier==n && !Shipyard.IsOpen,"board T"+n);
                Verify(Hands.Limit==limits[n-1] && Battery.Guns.Length==counts[n-1],"capacities T"+n);
                yield return null;
            }
            for(int n=2;n<=9;n++)
            {
                yield return Board(n);
                var spec=Vessel;
                int last=spec.guns-1;
                var routes=new DeckRoutes(Outfit);
                var path=new System.Collections.Generic.List<Vector3>();
                // Check the retained graph after both removing and restoring
                // every store. Intact paths below must respect cover again.
                routes.Refresh(uint.MaxValue);
                for(int g=0;g<=last;g++)
                {
                    routes.Route(path,spec.spawn,routes.posts[g]);
                    Verify(path.Count>0,$"open crew route T{n} gun {g+1}");
                }
                routes.Refresh(Outfit.BrokenStores);
                if(spec.Joinery.Room is { } room)
                {
                    // The short holds have a person-wide aisle beside the
                    // steps. CabinTest walks that section with the player.
                    var goal=room.Hold ? new Vector3(0,0,-1.435f) :
                        new Vector3(0,room.Floor,(room.Back+room.Front)*.5f);
                    routes.Route(path,spec.spawn,goal);
                    Verify(path.Count>0 && (path[0]-goal).sqrMagnitude<.1f,$"T{n} approach to cabin from spawn");
                }
                var gunView=GetComponent<GunView>();
                Verify(gunView.CheckRopes(false),"pirate breeching T"+n);
                var me=crew[LocalId];
                yield return null;
                for(int g=0;g<=last;g++)
                {
                    var feet=routes.posts[g];
                    // A clear station can still put a shoulder through a post
                    // when the loader steps behind a traversed carriage.
                    if(spec.Joinery.Frames.Count>0)
                    {
                        for(int angle=-2;angle<=2;angle++)
                        {
                            var state=new GunBattery.State { Traverse=angle*GunCycle.MaxTraverse*.5f };
                            var loader=GunLoading.Jackal(Battery,g,state);
                            for(int k=0;k<=80;k++)
                            {
                                var p=loader.Footing(feet,k*.1f).position;
                                if(spec.Joinery.Blocks(p.x,p.z,p.y))
                                    Verify(false,$"T{n} gun {g+1} loader at {p:F3} against timber at {k*.1f}s, {state.Traverse} degrees");
                            }
                        }
                    }
                    routes.Route(path,spec.spawn,feet);
                    Verify(path.Count>0,$"crew route T{n} gun {g+1}, {feet}");
                    for(int j=1;j<path.Count;j++)
                        Verify(!StorePlan.Pirate(n).Blocks(path[j],path[j-1]),
                            $"stores on route T{n} gun {g+1} at {path[j]}");
                    me.Pose.Feet=feet;
                    var eye=feet+Vector3.up*EyeHeight;
                    eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(Battery.Centre(g)-eye));
                    Verify(gunView.FocusedGun()==g,$"sight T{n} gun {g+1}, {feet}");
                    Verify(Battery.InRange(g,feet) && Battery.Installed(g),"reach "+g);
                    Verify(Battery.Apply(LocalId,feet,new GunBattery.Request {Index=g,Kind=GunBattery.Action.Take,
                        Turn=Battery.Guns[g].Turn}),"claim "+g);
                    Battery.Release(LocalId);
                }
                me.Pose.Feet=spec.spawn;
                // Pick an actual gun above slot 31 as well as the first one.
                Shipyard.Toggle();
                yield return null;
                yield return null;
                Pick(450,42);
                Verify(Shipyard.Menu.Outfitting,"ship upgrades");
                Pick(279,258);
                Pick(1134,405);
                Pick(1220,44);
                Verify(Outfit.Gun(0)==Shipwright.Part.Heavy && Outfit.Gun(1)==Shipwright.Part.Long,"individual refit");
                Verify(Battery.Speed(0)==50 && Battery.Speed(1)==90,"fitted carronade and long gun speeds");
                if(n==9)
                {
                    Pick(639,543);
                    Pick(1134,265);
                    Pick(1220,44);
                    Verify(Outfit.Gun(last)==Shipwright.Part.Light && Outfit.Gun(last-1)==Shipwright.Part.Long,"64th gun");
                    Verify(Battery.Speed(last)==60,"fitted swivel speed");
                    yield return CaptureMenu("Guns");
                    yield return CaptureMenu("GunsSmall",960,600);
                }
                Pick(166,642);
                Pick(1100,329);
                Pick(1218,40);
                Verify(Outfit.Sail(0)==Shipwright.Part.Racing && Outfit.Drive>1,"racing canvas");
                Pick(93,739);
                Pick(1090,540);
                Pick(1218,40);
                Verify(Outfit.Room(0)==Shipwright.Part.Magazine && Battery.ReloadTime<GunCycle.Reload,"magazine");
                if(n==2) yield return CaptureMenu("Bays");
                Shipyard.Toggle();
                me.Pose.Feet=routes.posts[last];
                GunCommand(last,GunBattery.Action.Take);
                Verify(LocalGun==last,"take last gun");
                GunCommand(last,GunBattery.Action.Fire,0,6);
                Verify(Battery.Guns[last].Flying && Battery.Guns[last].Shot==1,"fire last gun");
                yield return null;
                GunCommand(last,GunBattery.Action.Fire);
                Verify(Battery.Guns[last].Shot==1,"reload gate");
                GunCommand(last,GunBattery.Action.Leave);
                me.Pose.Feet=spec.spawn;
                yield return null;
                Verify(LocalGun<0,"exit gun");
                if(n==2 || n==9) view.Capture("PG-Test-Battery"+n,1440);
                var a=new Vector3(0,-.6f,0);
                var b=new Vector3(12,-.6f,0);
                var frame=AuthorityFrame;
                Range.JackalHull.Move(frame,frame,1);
                Verify(Range.JackalHull.Sweep(frame.ToWorld(b),frame.ToWorld(a),frame.Time,frame.Time,out var contact)
                    && contact.Kind==GunCycle.Impact.Wood,"shot against fitted hull T"+n);
                bool critical=n==2 || n==9;
                int supply=Chest.SupplyCount(Item.Planks);
                Verify(HitHull(9337,contact.Mark.Point,25,critical ? 1 : .80f,-.1f,contact.Mark.Normal) &&
                    Hull.Leaks>0,"incoming hit");
                var cut=Hull.Cuts[0];
                Verify(cut.Critical==critical,"fitted breach severity");
                for(int j=0;j<(critical ? 125 : 55);j++)
                    Hull.Work(Chest,LocalId,cut.X-1,-2.49f,cut.Z,HullDamage.Repair,.1f,1);
                Verify(Hull.Leaks==0 && Chest.SupplyCount(Item.Planks)==supply-(critical ? 3 : 1),"repair");
                CheckRail(-1,-1);
                CheckRail(-1,1);
                float baseline=Outfit.Drive;
                int linen=Chest.SupplyCount(Item.Linen);
                TestSheet(-1,false);
                Verify(Mathf.Approximately(Outfit.Drive,baseline) && Chest.SupplyCount(Item.Linen)==linen-1,
                    "mend sail T"+n);
                int poles=FleetSpars.On(FleetWater.Player(n)).Length;
                for(int m=0;m<poles;m++)
                {
                    var target=Range.JackalHull;
                    StrikeHomeMast(m);
                    StrikeHomeMast(m);
                    Verify(target.Masts.Hits(m)==2 && target.Drive>0 && target.Drive<baseline,"partly drawing T"+n);
                    StrikeHomeMast(m);
                    StrikeHomeMast(m);
                    var stores=Inventory.Ship(0);
                    int fallen=0;
                    for(int p=0;p<target.Panels;p++)
                    {
                        bool lost=target.MastFor(p)==m;
                        Verify(target.Health(p)==(lost ? 0 : 100),"loss limited to mast "+m+" T"+n);
                        if(lost) fallen++;
                    }
                    Verify(fallen>0 && target.Masts.Hits(m)==4,"fallen mast T"+n);
                    target.Repair(stores,true,7,7^(1<<m));
                    Verify(target.Masts.Stage(m)==0,"cannot rebuild elsewhere");
                    for(int stage=0;stage<3;stage++) target.Repair(stores,true,6,1<<m);
                    Verify(!target.Masts.Damaged && stores.SupplyCount(Item.Planks)==14,"bare mast T"+n);
                    target.Repair(stores,true,4,7^(1<<m));
                    Verify(stores.SupplyCount(Item.Linen)==20,"cannot repair cloth elsewhere");
                    for(int p=0;p<fallen;p++) target.Repair(stores,true,4,1<<m);
                    Verify(!target.Damaged && Mathf.Approximately(target.Drive,baseline) &&
                        stores.SupplyCount(Item.Linen)==20-fallen,"repaired T"+n);
                }
                // A single topsail on a large rig can draw less than the
                // emergency crawl. Repairing it must never reduce speed.
                var rig=Range.JackalHull;
                for(int p=0;p<rig.Panels;p++)
                    for(int hit=0;hit<4;hit++) rig.Tear(new PatrolRange.Contact {Panel=p});
                float prior=rig.Drive;
                Verify(prior==FleetFit.EmergencyDrive,"fitted crawl T"+n);
                var linenStores=Inventory.Ship(0);
                for(int p=0;p<rig.Panels;p++)
                {
                    rig.Repair(linenStores,true,4);
                    Verify(rig.Drive>=prior && rig.Health(p)==100,"independent sail recovery T"+n+" panel "+p);
                    prior=rig.Drive;
                }
                Verify(!rig.Damaged && Mathf.Approximately(prior,baseline),"all sails restored T"+n);
                Debug.Log($"PG-Test T{n} {last+1} working stations, {Hands.Limit} berths, gun, sails, room, return fire, repair");
            }

            Shipyard.Toggle();
            yield return null;
            yield return null;
            Pick(648,40);
            Pick(235,204);
            Pick(145,397);
            for(int i=0;i<38;i++)
            {
                if(i==26) Pick(150,496);
                if(i==32) Pick(150,269);
                if(i==36) Pick(150,606);
                Pick(1102,730);
                Verify(Hands.Roster.Count==i+1,"hire "+(i+1));
            }
            Verify(!Hands.Hire(Hands.Offers[0]),"full roster");
            Verify(Hands.Roster[25].Specialty==Duty.Gunner && Hands.Roster[26].Specialty==Duty.Shipwright,"specialties");
            var veteran=Hands.Roster[37];
            var first=Hands.Roster[0];
            yield return CaptureMenu("Roster");
            Pick(78,657);
            Pick(277,655);
            Pick(139,427);
            Verify(Shipyard.Menu.Focus==veteran,"last page");
            Pick(1150,424);
            Verify(veteran.Order==Duty.Shipwright,"order last hire");
            Pick(1150,573);
            Shipyard.Toggle();
            int patient=34;
            int rum=Chest.RumInHold();
            Verify(rum>=0,"physician stores");
            int bottles=Chest[rum].Count;
            Watch.Poses[patient].Health.Damage(100,Vector3.back);
            int planks=Chest.SupplyCount(Item.Planks);
            Drill(new Vector3(1,0,0));
            var breach=Hull.Cuts[Hull.Cuts.Count-1];
            Verify(breach.Open && planks>0,"drill for hired shipwright");
            yield return new WaitForSeconds(1);
            view.Capture("PG-Test-Watch",1440);
            int Fired()
            {
                int shots=0;
                foreach(var gun in Battery.Guns) shots+=(int)gun.Shot;
                return shots;
            }
            float end=Time.time+22;
            while((Fired()<5 || breach.Open || Watch.Poses[patient].Health.Dead) && Time.time<end)
                yield return null;
            Verify(Watch.Poses[patient].Health.HP==50 && Chest[rum].Count<bottles,"hired physician");
            Debug.Log("PG-Test physician treated a fallen sailor in berth 35");
            if(breach.Open)
                for(int k=0;k<Hands.Roster.Count;k++)
                {
                    var p=Watch.Poses[k];
                    Debug.Log($"PG-Test duty {k} {Hands.Roster[k].Order} {p.Action} at {p.Feet:F2} {Watch.TrialRoute(k)}");
                }
            Verify(!breach.Open && Chest.SupplyCount(Item.Planks)<planks,"hired shipwright repair");
            Debug.Log("PG-Test hired shipwright reached the hold and patched the leak");
            Debug.Log($"PG-Test AI shots {Fired()-1}");
            Verify(Fired()>=2,"hired gunner fire");
            Verify(System.Array.Exists(Range.Brigs,b=>b.Health<100),"damage to target ship");
            Debug.Log("PG-Test confirmed damage to a live target");
            for(int n=8;n>=1;n--)
            {
                yield return Board(n);
                Verify(Hands.Roster.Count==limits[n-1] && Hands.Reserve==38-limits[n-1] &&
                    !Hands.Hire(Hands.Offers[0]) && Hands.Roster[0]==first,"reserve T"+n);
                if(n==2)
                {
                    Shipyard.Toggle();
                    yield return null;
                    yield return null;
                    Pick(648,40);
                    Pick(90,204);
                    yield return CaptureMenu("Reserve");
                    Shipyard.Toggle();
                }
            }
            Verify(Hands.Roster.Count==2 && Hands.Reserve==36 && Hands.Roster[0]==first,"reserve on Jackal");
            CheckRail(-1,-1);
            CheckRail(-1,1);
            yield return Board(2);
            Verify(Hands.Roster.Count==5 && Hands.Reserve==33 && !Hands.Hire(Hands.Offers[1]),"smaller hull");
            Verify(Outfit.Gun(0)==Shipwright.Part.Heavy && Outfit.Has(Shipwright.Part.Magazine),"persisted refit");
            yield return Board(9);
            Verify(Hands.Roster[37]==veteran && Hands.Reserve==0 && Hands.Roster.Count==38,"return reserve");
            Verify(Outfit.Gun(63)==Shipwright.Part.Light,"persistent last gun");
            Verify(Watch.Poses[patient].Health.HP==50,"reserve health");
            Verify(OpenInventory(false,true) && ManagedHire==first,"open travelling crew inventory");
            yield return null;
            yield return null;
            void Choose(float x)
            {
                var board=inventoryPanel.Board;
                var p=board.LocalToWorld(new Vector2(x,44));
                Verify(board.panel.Pick(p)==board,"hire inventory hit target");
                using var e=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=p,button=0});
                e.target=board;
                board.SendEvent(e);
            }
            Choose(768);
            Choose(565);
            Verify(ManagedHire==veteran,"open the last hire's equipment");
            var small=new RenderTexture(960,540,24);
            small.Create();
            inventorySettings.targetTexture=small;
            yield return RefitPlaytest.Capture(small,"PG-Test-LastHire");
            inventorySettings.targetTexture=null;
            small.Release();
            Destroy(small);
            yield return null;
            yield return null;
            Choose(894);
            Verify(ManagedHire==first,"return to the first hire's equipment");
            CloseInventory();
            Debug.Log("PG-Test hire caps T9 through T1 and return, preserved gear, crew and health");
            yield return null;
            Debug.Log("PG-Test fleet service passed");
            Application.Quit();
        }
    }
}
