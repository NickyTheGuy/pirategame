using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool fleetDrill=HasFlag("-fleetTest");
        bool seeded;
        bool mendForTest;

        void FleetDrill()
        {
            if (crew.Count!=2 || seeded) return;
            seeded=true;
            float seededAt=sailing.Ship.Seconds;
            for (int i=0;i<6;i++)
            {
                Range.Tear(i,1,new Vector2(.33f,.5f),seededAt);
                // Distinct end-of-watch samples catch a short or misrouted packet.
                Range.Watch[i][^1].Health.Damage(i+1);
            }
            Range.JackalHull.Tear(new PatrolRange.Contact { Panel=0 });
            for(int i=0;i<4;i++)
            {
                StrikeHomeMast(0);
                StrikeEnemyMast(0,0);
            }
            // Exercise the reliable cut update beside the fleet and crew snapshots.
            HitHull(1,new Vector3(2,-1.59f,0),HullDamage.DrillDamage);
            // Let the existing server input path handle the repair.
            foreach (var person in crew.Values)
                person.Pose.Feet = new Vector3(1.3f,0,0);
            Debug.Log("Fleet drill staged");
        }

        void FleetPhoto(string label,Vector3 eye,Vector3 point,float fov,int width=1280)
        {
            if (!view) return;
            var save=new UnityEngine.Pose(eyes.transform.position,eyes.transform.rotation);
            float old=eyes.fieldOfView;
            eyes.transform.SetPositionAndRotation(Sea.ToDeck(eye),
                Quaternion.Inverse(Sea.Rotation)*Quaternion.LookRotation(point-eye));
            eyes.fieldOfView=fov;
            view.Capture(label,width);
            eyes.fieldOfView=old;
            eyes.transform.SetPositionAndRotation(save.position,save.rotation);
        }

        void StrikeHomeMast(int index)
        {
            var target=Range.JackalHull;
            var frame=AuthorityFrame;
            target.Move(frame,frame,0);
            var spar=FleetSpars.On(target.Slice)[index];
            var turn=Quaternion.AngleAxis(target.Masts.Lean(index),Vector3.back);
            for(float y=3.4f;y<8;y+=.4f)
            {
                var p=spar.Foot+(spar.Head-spar.Foot)*(y/spar.Head.y);
                var hinge=Vector3.up*MastState.Hinge;
                p=hinge+turn*(p-hinge);
                var a=frame.ToWorld(p+Vector3.right*1.2f);
                if(!target.Sweep(a,frame.ToWorld(p),frame.Time,frame.Time,out var hit) ||
                    hit.Kind!=GunCycle.Impact.Spar || hit.Mast!=index+1) continue;
                target.HitMast(hit);
                return;
            }
            Verify(false,$"pirate T{PirateTier} mast contact {index}");
        }

        void StrikeEnemyMast(int slot,int index)
        {
            var brig=Range.Brigs[slot];
            int slice=FleetWater.Navy(brig);
            var spar=FleetSpars.On(slice)[index];
            float time=AuthorityFrame.Time;
            var pose=brig.At(time);
            float Axis(float y) => slice<3 ? MastState.ClassicZ(slice,index,y) :
                Mathf.Lerp(spar.Foot.z,spar.Head.z,y/spar.Head.y);
            // A raised deck can leave the only exposed shaft below the
            // fracture. Hit that timber, then probe both sides of the cut.
            for(float y=3.4f;y<9;y+=.33f)
            {
                var b=pose.position+pose.rotation*new Vector3(-.25f,y,Axis(y));
                var a=b+pose.rotation*Vector3.right*1.6f;
                if(!Range.Sweep(a,b,time,time,out var hit) || hit.Index!=slot ||
                    hit.Kind!=GunCycle.Impact.Spar || MastState.Shaft(slice,hit.Mark.Point)!=index) continue;
                int before=brig.Masts.Hits(index);
                Range.Apply(hit);
                Verify(Range.Brigs[slot].Masts.Hits(index)==before+1,"exactly one hit on mast");
                if(before==3)
                {
                    float above=Mathf.Max(y,spar.Snap+.8f);
                    b=pose.position+pose.rotation*new Vector3(-.25f,above,Axis(above));
                    a=b+pose.rotation*Vector3.right*1.6f;
                    Verify(!Range.Sweep(a,b,time,time,out var next) || next.Kind!=GunCycle.Impact.Spar ||
                        MastState.Shaft(slice,next.Mark.Point)!=index,"clear shot above fracture "+brig.Code);
                    float h=spar.Snap-.8f;
                    Verify(Range.SparSurface(slot,new Vector3(.55f,h,Axis(h)),Vector3.left,out var stump) &&
                        MastState.Shaft(slice,stump.point)==index,"solid stump "+brig.Code+" mast "+index);
                }
                return;
            }
            Verify(false,$"ship {brig.Code} mast contact {index}");
        }

        void CheckDisabledPatrol()
        {
            for(int slot=1;slot<=3;slot+=2)
            {
                Range.Reset();
                ref var lead=ref Range.Brigs[1];
                lead.Position=new Vector2(0,202);
                lead.Heading=lead.TurnRate=0;
                Range.LineUp();
                var player=new Sailing.State { Position=new Vector2(0,315) };
                ref var disabled=ref Range.Brigs[slot];
                ref var next=ref Range.Brigs[slot+2];
                var origin=disabled.Position;
                for(int i=0;i<8;i++) StrikeEnemyMast(slot,i/4);
                float clearance=float.MaxValue, passed=float.MinValue;
                for(int tick=0;tick<2250;tick++)
                {
                    if(tick==80) disabled.Boarded=true;
                    if(tick==650)
                    {
                        Verify(next.Speed>0,"escorts sail on during boarding");
                        Range.ReleaseGrapple(slot);
                    }
                    player.Seconds+=.02f;
                    Range.Step(ref player,.02f);
                    var delta=next.Position-disabled.Position;
                    passed=Mathf.Max(passed,delta.y);
                    if(delta.sqrMagnitude>40*40) continue;
                    var a=PatrolBrig.Forward(disabled.Heading);
                    var b=PatrolBrig.Forward(next.Heading);
                    foreach(var x in PatrolRange.Sections(disabled))
                    foreach(var y in PatrolRange.Sections(next))
                        clearance=Mathf.Min(clearance,(delta+b*y.x-a*x.x).magnitude-x.y-y.y);
                }
                Debug.Log($"PG-Test disabled patrol {slot}, clearance {clearance:F2} m, passed {passed:F1} m");
                Verify(disabled.Afloat(player.Seconds) && disabled.Speed<.05f &&
                    Vector2.Distance(disabled.Position,origin)<12,"dismasted ship left behind "+slot);
                Verify(passed>18 && next.Speed>0,"under sail past disabled ship "+slot);
                Verify(clearance>-.15f,"escort clears disabled hull "+slot);
            }
        }

        IEnumerator CheckMasts()
        {
            Range.Reset();
            var home=Range.JackalHull;
            var stores=Inventory.Ship(0);
            StrikeHomeMast(0);
            Verify(Mathf.Approximately(home.Drive,.8f),"cracked mast still drawing");
            StrikeHomeMast(0);
            Verify(Mathf.Approximately(home.Drive,.6f),"second hit still drawing");
            StrikeHomeMast(0);
            Verify(Mathf.Approximately(home.Drive,.4f) && home.Health(0)==100,"mast stays attached under fire");
            home.Repair(stores,true,2);
            home.Repair(stores,false,.1f);
            Verify(home.Progress==0 && stores.SupplyCount(Item.Planks)==20,"interrupted brace");
            if(view)
            {
                yield return new WaitForSeconds(.6f);
                yield return new WaitForEndOfFrame();
                FleetPhoto("PG-Test-Shoulder",Sea.ToWorld(new Vector3(-1.45f,2.26f,-2.55f)),
                    Sea.ToWorld(new Vector3(0,1.78f,0)),38,1920);
                FleetPhoto("PG-Test-Lean",Sea.ToWorld(new Vector3(-1,1.6f,-7)),
                    Sea.ToWorld(new Vector3(.6f,5,0)),71,1920);
            }
            StrikeHomeMast(0);
            Verify(home.Masts.Hits(0)==4 && home.Health(0)==0 && home.Health(1)==0 &&
                home.Drive==FleetFit.EmergencyDrive,"fourth hit leaves only emergency drive");
            var poor=Inventory.Ship(0);
            for(int i=0;i<19;i++) poor.SpendSupply(Item.Planks);
            home.Repair(poor,true,7);
            Verify(poor.SupplyCount(Item.Planks)==1 && poor.SupplyCount(Item.Linen)==20 && home.Progress==0,
                "no partial charge or premature sail repair");
            if(view)
            {
                yield return new WaitForSeconds(3.6f);
                yield return new WaitForEndOfFrame();
                FleetPhoto("PG-Test-Heartwood",Sea.ToWorld(new Vector3(-.85f,3.23f,-1.55f)),
                    Sea.ToWorld(new Vector3(0,2.02f,0)),44,1920);
                FleetPhoto("PG-Test-Grain",Sea.ToWorld(new Vector3(-1.45f,2.26f,-2.55f)),
                    Sea.ToWorld(new Vector3(0,1.78f,0)),38,1920);
                FleetPhoto("PG-Test-Stump",Sea.ToWorld(new Vector3(-2,2.9f,-5)),
                    Sea.ToWorld(new Vector3(0,1.3f,0)),49,1920);
            }
            for(int stage=0;stage<3;stage++)
            {
                home.Repair(stores,true,2);
                home.Repair(stores,false,.1f);
                Verify(home.Masts.Stage(0)==stage && home.Progress==0,"save only finished stages");
                home.Repair(stores,true,5.9f);
                Verify(home.Masts.Stage(0)==stage && home.Masts.Broken &&
                    stores.SupplyCount(Item.Planks)==20-2*stage,"six seconds per stage");
                home.Repair(stores,true,.1f);
                Verify(stores.SupplyCount(Item.Planks)==18-2*stage && home.Health(0)+home.Health(1)==0 &&
                    stores.SupplyCount(Item.Linen)==20,"two planks and no cloth");
                if(view)
                {
                    yield return new WaitForSeconds(.35f);
                    yield return new WaitForEndOfFrame();
                    FleetPhoto("PG-Test-Rebuild"+(stage+1),Sea.ToWorld(new Vector3(-10,5,-15)),
                        Sea.ToWorld(new Vector3(0,5.6f,0)),57,1920);
                }
            }
            Verify(!home.Masts.Damaged && home.State(0).Hits==4 && home.State(1).Hits==4 &&
                home.Drive==FleetFit.EmergencyDrive,"bare replacement");
            home.Repair(stores,true,4);
            Verify(home.Health(0)==100 && home.Health(1)==0 && home.Drive==.5f,"one restored sail");
            home.Repair(stores,true,4);
            Verify(home.Drive==1 && !home.Damaged && stores.SupplyCount(Item.Linen)==18,"two restored sails");
            StrikeHomeMast(0);
            home.Repair(stores,true,4);
            Verify(home.Drive==1 && !home.Masts.Damaged && stores.SupplyCount(Item.Planks)==13,
                "one plank straightens a standing mast");
            for(int i=0;i<6;i+=2)
            {
                StrikeEnemyMast(i,0);
                StrikeEnemyMast(i,0);
                StrikeEnemyMast(i,0);
                Verify(Range.Brigs[i].Supported(3) && !Range.SailsDown(i),"standing mast");
                if(view && i==0)
                {
                    yield return new WaitForSeconds(.45f);
                    yield return new WaitForEndOfFrame();
                    var pose=Range.Brigs[i].At(Sea.Time);
                    FleetPhoto("PG-Test-Crack",pose.position+pose.rotation*new Vector3(6,3,-2),
                        pose.position+pose.rotation*new Vector3(0,2.4f,-4.25f),36,1920);
                }
                StrikeEnemyMast(i,0);
                Verify(Range.Brigs[i].Supported(1) && !Range.Brigs[i].Supported(3) &&
                    !Range.SailsDown(i) && Range.Brigs[i].SpeedScale<1 && Range.Brigs[i].SpeedScale>0 &&
                    !Range.Brigs[i+1].Masts.Damaged,"independent rigs and sister ships");
                if(view && i==0)
                {
                    yield return new WaitForEndOfFrame();
                    float began=Sea.Time;
                    while(Sea.Time<began+1.11f) yield return null;
                    yield return new WaitForEndOfFrame();
                    var pose=Range.Brigs[i].At(Sea.Time);
                    FleetPhoto("PG-Test-Snap",pose.position+pose.rotation*new Vector3(-3.6f,3.8f,1.4f),
                        pose.position+pose.rotation*new Vector3(.45f,2.5f,-4.25f),39,1920);
                    while(Sea.Time<began+1.45f) yield return null;
                    yield return new WaitForEndOfFrame();
                    FleetPhoto("PG-Test-Fall",new(-12,9,23),new(-38,7,0),41,1920);
                    while(Sea.Time<began+2.23f) yield return null;
                    yield return new WaitForEndOfFrame();
                    FleetPhoto("PG-Test-Splash",new(-12,9,23),new(-34,4,-1),41,1920);
                    while(Sea.Time<began+3.6f) yield return null;
                    yield return new WaitForEndOfFrame();
                    FleetPhoto("PG-Test-Loss",new(-12,9,23),new(-38,7,0),41,1920);
                    pose=Range.Brigs[i].At(Sea.Time);
                    FleetPhoto("PG-Test-Oak",pose.position+pose.rotation*new Vector3(-1.0f,3.4f,-2.6f),
                        pose.position+pose.rotation*new Vector3(0,2.08f,-4.25f),42,1920);
                    FleetPhoto("PG-Test-BrigStump",pose.position+pose.rotation*new Vector3(-3.6f,3.8f,1.4f),
                        pose.position+pose.rotation*new Vector3(0,1.7f,-4.25f),39,1920);
                }
                for(int shot=0;shot<4;shot++) StrikeEnemyMast(i,1);
                Range.MendSails(i,1000,5);
                Verify(Range.SailsDown(i) && Range.Brigs[i].SpeedScale==0 && Range.Brigs[i].Health==100,
                    "dismasted boarding target without hull damage");
            }
            CheckDisabledPatrol();
            Range.Reset();
            Verify(!Range.Brigs[0].Masts.Damaged && !Range.SailsDown(0),"fresh rig");
            Debug.Log("PG-Test mast checks passed, four shots, crawl, three paid six-second stages, separate sails and reset");
        }

        void CheckFleet()
        {
            int count=0;
            for (int i=0;i<6;i++)
            {
                for(int p=0;p<6;p++)
                {
                    bool present=i<4 ? p>=1 && p<=4 : p!=4;
                    Verify((Range.Canvas(p,i)!=null)==present,"sail inventory "+i+"/"+p);
                    if(!present) continue;
                    for (int hit=1;hit<=4;hit++)
                    {
                        Verify(SailPlaytest.Cut(Range,p,hit,0,i),"tear "+i+"/"+p+"/"+hit);
                        Verify(Range.Brigs[i].Cloth(p).Hits==hit,"hit count");
                        if ((i&1)==0) Verify(Range.Brigs[i+1].Cloth(p).Hits==0,"damage isolation");
                    }
                    count++;
                }
            }
            Range.Reset();
            Debug.Log($"Fleet cloth passed {count} panels x 4 impacts");
            // Hit the same plank twice on each hull. Wave contact must be
            // sampled independently for every berth and every moving slot.
            for (int i=0;i<PatrolBrig.Count;i++)
            {
                var pose=Range.Brigs[i].At(0);
                var centre=pose.position+pose.rotation*new Vector3(0,-1.5f,-2.8f);
                for (int j=0;j<2;j++)
                {
                    Verify(Range.Sweep(centre+pose.rotation*Vector3.right*6,centre,0,0,out var hit)
                        && hit.Index==i && hit.Kind==GunCycle.Impact.Wood,"waterline hit "+i);
                    Range.Apply(hit,.80f); // Normal penetration. The second round still finds timber.
                }
                if ((i&1)==0) Verify(Range.Brigs[i+1].Health==100,"separate hulls");
            }
            var waves=new Sailing.State();
            for (int tick=0;tick<600;tick++)
            {
                waves.Seconds+=.02f;
                Range.Step(ref waves,.02f);
            }
            for(int i=0;i<PatrolBrig.Count;i++)
                Verify(Range.Brigs[i].WaterLevel>0 && Range.Brigs[i].Afloat(waves.Seconds),"wave flooding "+i);
            Debug.Log("Fleet waterline hits and flooding passed");
            Range.Reset();
            var target=Range.JackalHull;
            var stores=Inventory.Ship(0);
            var frame=new Ocean.Frame(default);
            for (int i=0;i<2;i++)
            {
                target.Move(frame,frame,i==0 ? 1 : .5f);
                var mesh=target.Surface(i);
                var points=mesh.vertices;
                var fold=target.Fold(i);
                var p=frame.Origin+frame.Rotation*fold.TransformPoint(points[27*85+42]);
                var normal=frame.Rotation*fold.worldToLocalMatrix.transpose.MultiplyVector(mesh.normals[27*85+42]).normalized*.6f;
                Verify(target.Sweep(p-normal,p+normal,0,0,out var hit) &&
                    hit.Kind==GunCycle.Impact.Canvas && hit.Panel==i,"Jackal sail sweep "+i);
                target.Tear(hit);
                Verify(!target.Sweep(p-normal,p+normal,0,0,out _),"Jackal passage "+i);
                for (int n=0;n<3;n++) target.Tear(hit);
                Verify(target.Health(i)==0 && target.Drive==.5f,"Jackal loss of drive");
                int before=stores.SupplyCount(Item.Linen);
                target.Repair(stores,true,2);
                target.Repair(stores,false,.1f);
                Verify(target.Progress==0 && target.Health(i)==0 && stores.SupplyCount(Item.Linen)==before,"interrupted repair");
                target.Repair(stores,true,4.1f);
                Verify(stores.SupplyCount(Item.Linen)==before-1,"one linen per sail");
                Verify(target.Drive==1 && target.Sweep(p-normal,p+normal,0,0,out _),"repaired cloth");
            }
            for(int n=0;n<4;n++)
                for(int panel=0;panel<2;panel++)
                    target.Tear(new PatrolRange.Contact { Panel=panel });
            Verify(target.Drive==FleetFit.EmergencyDrive,"shredded sails");
            var bag=Inventory.Sailor();
            target.Repair(stores,true,2);
            Verify(Inventory.Move(stores,Inventory.LinenSlot,bag,FreePack),"withdraw remaining linen mid-mend");
            target.Repair(stores,true,4.1f);
            Verify(target.Progress==0 && target.Drive==FleetFit.EmergencyDrive && stores.SupplyCount(Item.Planks)==20,"no linen in ship");
            Verify(Inventory.Move(bag,FreePack,stores,stores.LootStart+3,true),"stow a spare linen");
            target.Repair(stores,true,4.1f);
            Verify(target.Drive==.5f && target.Damaged && stores.SupplyCount(Item.Linen)==0,"one repair at a time");
            target.Repair(stores,true,4.1f);
            Verify(target.Progress==0 && target.Drive==.5f,"no free second sail");
            Verify(Inventory.Move(stores,Inventory.PlankSlot,bag,FreePack+1) &&
                Inventory.Move(bag,FreePack,stores,Inventory.LinenSlot,true),"restock linen alone");
            target.Repair(stores,true,4.1f);
            Verify(target.Drive==1 && !target.Damaged,"both sails driving");
            Debug.Log("Jackal sail sweeps and repairs passed");
            Range.Reset();
            var ship=new Sailing.State();
            var leader=Range.Brigs[1];
            for (int i=1;i<=2;i++)
            {
                var slot=leader.Position-PatrolBrig.Forward(leader.Heading)*(58*i);
                Verify((Range.Brigs[2*i+1].Position-slot).magnitude<.01f,"column departure");
            }
            float gap=999;
            for(int i=0;i<6000;i++)
            {
                ship.Seconds+=.02f;
                if(i>600) ship.Position=new Vector2(0,155+40*Mathf.Sin(ship.Seconds*.12f));
                if(i==1500) Range.Tear(3,1,new Vector2(.5f,.5f),ship.Seconds);
                if(i==2600) CannonPlaytest.Flood(ref Range.Brigs[1],ship.Seconds);
                Range.Step(ref ship,.02f);
                for(int j=1;j<6;j+=2)
                {
                    ref var b=ref Range.Brigs[j];
                    Verify(Range.Brigs[j-1].Position.x==PatrolBrig.Anchor(j-1).x,"static drift");
                    if(!b.Afloat(ship.Seconds)) continue;
                    for(int k=1;k<j;k+=2)
                        if(Range.Brigs[k].Afloat(ship.Seconds))
                            gap=Mathf.Min(gap,Vector2.Distance(b.Position,Range.Brigs[k].Position));
                }
            }
            Debug.Log("Formation min gap "+gap);
            Verify(gap>36 && Range.Brigs[1].Generation==1,"patrol ordering and recovery");
            Range.Reset();
        }

        IEnumerator FleetTest()
        {
            yield return new WaitForSeconds(1);
            if(!solo)
            {
                float deadline=Time.time+50;
                while(Time.time<deadline && (crew.Count<2 || System.Array.Exists(Range.Brigs,b=>b.Fore.Hits==0)))
                    yield return null;
                for(int i=0;i<6;i++)
                {
                    Verify(Range.Brigs[i].Fore.Hits==1,"fleet snapshot "+i);
                    Verify(Range.Watch[i][^1].Health.HP==99-i,"rifleman snapshot "+i);
                }
                CheckRiflemen();
                Verify(Range.JackalHull.Health(0)==0 && Range.JackalHull.State(0).Hits==1,"player sail snapshot");
                Verify(Range.JackalHull.Masts.Hits(0)==4 && Range.Brigs[0].Masts.Hits(0)==4 &&
                    !Range.Brigs[0].Supported(3) && Range.Brigs[0].Supported(1),"separate broken rigs");
                yield return new WaitForSeconds(1);
                mendForTest=true;
                int stages=0;
                while(Time.time<deadline && Range.JackalHull.Damaged)
                {
                    stages|=1<<Range.JackalHull.Masts.Stage(0);
                    yield return null;
                }
                Verify(stages==7,"all rebuild stages replicated");
                mendForTest=false;
                Verify(Range.JackalHull.Health(0)==100 && !Range.JackalHull.Masts.Damaged &&
                    ShipLinen==18 && ShipPlanks==14,"three shared stages and two sails");
                Verify(Hull.Cuts.Count==1 && Hull.Cuts[0].Open && Hull.Leaks==1 && Hull.Water>0,
                    "mending canvas must leave the hull breach open");
                Debug.Log("Network fleet passed");
                yield return new WaitForSeconds(2);
                Application.Quit();
                yield break;
            }
            CheckFleet();
            yield return CheckMasts();
            if(view)
            {
                // Let the restored rig and its pennant draw before counting the flags.
                yield return null;
                yield return new WaitForEndOfFrame();
                yield return SailPlaytest.CheckFlags(this,view);
                yield return new WaitForEndOfFrame();
                view.Capture("FleetDeck");
                FleetPhoto("Inspection",new(-90,20,101),new(-90,8,0),46);
                FleetPhoto("PatrolClose",new(-8,9,17),new(-38,7,0),40);
                for (int i=0;i<6;i+=2)
                {
                    Verify(SailPlaytest.Cut(Range,1,1,sailing.Ship.Seconds,i),"first visible cut");
                    Verify(SailPlaytest.Cut(Range,1,2,sailing.Ship.Seconds,i),"second visible cut");
                }
                // The renderer swaps in the damaged sail in GunView.LateUpdate.
                yield return null;
                yield return new WaitForEndOfFrame();
                FleetPhoto("Torn",new(-13,8,24),new(-38,9,5),29);
            }
            Range.Reset();
            sailing.Ship.Position=new Vector2(0,120);
            if (view)
            {
                yield return new WaitForSeconds(.5f);
                yield return new WaitForEndOfFrame();
                FleetPhoto("Column",new(150,33,111),new(79,8,197),50);
            }
            float end=Time.time+65;
            while(Time.time<end && !Hull.Lost)
            {
                bool fired=true;
                for (int tier=0;tier<3;tier++)
                {
                    uint shots=0;
                    for(int n=PatrolBattery.Start(tier);n<PatrolBattery.Start(tier+1);n++) shots+=Enemy.Guns[n].Shot;
                    if (shots==0) fired=false;
                }
                if (fired)
                {
                    if(view) FleetPhoto("Attack",new(81,32,63),new(0,3,137),56);
                    Debug.Log("Fleet test passed, all tiers firing");
                    Application.Quit();
                    yield break;
                }
                yield return null;
            }
            Verify(false,"three armed tiers");
        }
    }
}
