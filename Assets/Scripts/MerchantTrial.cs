using System.Collections;
using UnityEngine;
using PirateGame.Gunnery;
using PirateGame.Shipwright;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Use live deck actors and the normal shared master for the fitting plates.
        IEnumerator TradeFitting()
        {
            var stage=new Vector3(83,4,81);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.GetComponent<Collider>().enabled=false;
            floor.transform.position=stage-Vector3.up*.1f;
            floor.transform.localScale=new Vector3(10,.2f,4);
            var finish=new Material(Resources.Load<Material>("DeckPaint")){color=new Color(.46f,.34f,.23f)};
            floor.GetComponent<Renderer>().sharedMaterial=finish;
            foreach(int code in new[]{40,38,30,36})
            {
                var nation=MerchantCrew.Nation(code);
                for(int c=0;c<6;c++)
                {
                    var clip=TradeLine(code,(TradeCue)c);
                    Verify(clip && clip.length>1 && clip.channels==1 && clip.frequency==48000,"merchant speech "+clip.name);
                }
                var actors=new PirateModel[5];
                for(int j=0;j<actors.Length;j++)
                {
                    var role=j==0 ? PatrolRange.WatchRole.Captain : j==2 ? PatrolRange.WatchRole.Shipwright :
                        j==3 ? PatrolRange.WatchRole.Gunner : PatrolRange.WatchRole.Rifleman;
                    var model=actors[j]=new PirateModel(PirateModel.British(role),transform,j,duty:role,
                        fleet:nation==Registry.Spanish ? "Spanish" : "British",trade:code);
                    model.Root.SetPositionAndRotation(stage+Vector3.right*(2-j)*.91f,Quaternion.Euler(0,5*(j-2),0));
                    var wardrobe=model.Wardrobe.Clothes;
                    Verify(wardrobe.Character.id==model.Civilian.Face && model.Kit.clothing.enabled &&
                        wardrobe.Mask!=0 && wardrobe.Fit==(wardrobe.Character.female?1:0),"master "+model.Civilian.Name);
                    var clothing=model.Kit.clothing;
                    Verify(model.Kit.Current.id==model.Civilian.Cut && clothing.bones.Length==clothing.sharedMesh.bindposes.Length &&
                        clothing.sharedMaterial.name=="Merchant homespun","exclusive merchant cut "+model.Civilian.Name);
                    foreach(var garment in wardrobe.Worn)
                        Verify(garment.Key is "Hair" or "FacialHair" || garment.Value==clothing.name,
                            "no shared garment "+garment.Value);
                }
                for(int k=0;k<5;k++)
                {
                    foreach(var actor in actors)
                    {
                        actor.Pose(TaskAtSea.Ready,10+k*.034f,.034f,weapon:Item.Empty);
                        actor.Wardrobe.Resolve();
                        actor.Wardrobe.DressNow();
                    }
                    yield return new WaitForEndOfFrame();
                }
                foreach(var actor in actors)Verify(!actor.GunDrawn && !actor.BladeDrawn,"peaceful hands");
                CrewPlaytest.Picture(view,"PG-Test-"+nation,stage+new Vector3(0,1.03f,2.65f),stage+Vector3.up*.95f,1920);
                foreach(var actor in actors)Destroy(actor.Root.gameObject);
                Debug.Log("PG-Test five civilian fits and six native calls "+nation);
            }
            Destroy(floor);
            Destroy(finish);
        }

        void CheckTradeCourse(int code)
        {
            int slot=PatrolRange.Berth(code);
            Range.Reset();
            Range.Deploy(code);
            Range.PassingMerchant(code);
            ref var b=ref Range.Brigs[slot];
            var ship=new Sailing();
            var defence=new PatrolBattery();
            var start=b.Position;
            for(int tick=0;tick<45;tick++)
            {
                ship.Step(.02f,0);
                Range.Step(ref ship.Ship,.02f,defence);
            }
            Verify(b.Peaceful && !Range.Engaged && !Range.EngagedAt(slot) && Vector2.Distance(start,b.Position)>1,"friendly passing ship "+code);
            var pose=b.At(ship.Ship.Seconds);
            Vector3 Near(float x,float y,float z)=>pose.position+pose.rotation*new Vector3(x,y,z);
            float side=b.Plan.beam*.5f;
            void Pass(float x,float height)=>Range.PassingShot(slot,Near(x,height,-1),Near(x,height,1),ship.Ship.Seconds);
            Pass(side+6,1);
            Pass(0,14);
            Verify(b.Peaceful,"distant shot and high over "+code);
            Pass(side+1,1);
            Verify(b.Fleeing && Range.EngagedAt(slot) && Range.Defending(slot,this),"near miss "+code);
            CheckRigPacket(b);
            float gap=Vector2.Distance(ship.Ship.Position,b.Position);
            for(int tick=0;tick<450;tick++)
            {
                ship.Step(.02f,0);
                Range.Step(ref ship.Ship,.02f,defence);
            }
            Verify(b.Fleeing && Vector2.Distance(ship.Ship.Position,b.Position)>gap+5 &&
                Vector2.Dot(PatrolBrig.Forward(b.Heading),(b.Position-ship.Ship.Position).normalized)>.5f,"escape "+code);
            b.Commission(slot,code);
            Verify(b.Peaceful && !Range.EngagedAt(slot),"merchant alarm reset "+code);
            Debug.Log($"PG-Test civilian course {b.Plan.key} {MerchantCrew.Nation(code)} neutral, close miss, escape, replacement");
        }

        IEnumerator MerchantTrial()
        {
            yield return TradeFitting();
            int total=0,missed=0;
            for(int code=WarshipPlan.FirstMerchant;code<WarshipPlan.Capacity;code++)
            {
                int slot=PatrolRange.Berth(code);
                CheckTradeCourse(code);
                Range.Reset();
                Range.Deploy(code,true);
                var plan=Range.Brigs[slot].Plan;
                Debug.Log($"PG-Test beginning {plan.key} {plan.title}");
                Verify(plan.Merchant && WarshipPlan.MerchantCode(plan.key)==code,"commission "+code);
                CheckCommission(slot);
                CheckPlunge(slot);
                TestTimber(slot);
                CheckRigPacket(Range.Brigs[slot]);
                yield return new WaitForEndOfFrame();
                if(code is 20 or 40 or 49)
                {
                    var at=Range.Ships[slot].Root;
                    float l=plan.length;
                    CrewPlaytest.Picture(view,"PG-Test-"+plan.key,at.TransformPoint(new Vector3(-l*1.34f,l*.67f,l*.72f)),
                        at.TransformPoint(new Vector3(0,l*.38f,0)),1920);
                }
                var sailer=new Sailing();
                var defence=new PatrolBattery();
                Range.PassingMerchant(code);
                var start=Range.Brigs[slot].Position;
                for(int tick=0;tick<40;tick++)
                {
                    sailer.Step(.02f,0);
                    Range.Step(ref sailer.Ship,.02f,defence);
                }
                Verify(Vector2.Distance(start,Range.Brigs[slot].Position)>1,"under way "+plan.key);
                Range.Deploy(code,true);
                for(int p=0;p<plan.Sheets.Count;p++) TestSheet(slot,p);
                StrikeSails(slot);
                var routes=new BoardingRoutes(PirateHull.At(Mathf.Max(2,plan.Outfit)));
                var order=new Boarding {Ship=slot,Commission=(byte)code,Side=1,Ahead=1};
                order.Alongside(Range.Brigs[slot],out var centre,out float heading,routes);
                var state=sailing.Ship;
                state.Position=centre-Vector2.right*1.6f;
                state.Heading=heading;
                Verify(Boarding.Find(state,Range,out var pick,routes) && pick.Ship==slot,"hooks "+plan.key);
                var paths=new BoardingPassage(plan);
                for(int side=-1;side<=1;side+=2)
                {
                    pick.Side=side;
                    for(int lane=0;lane<routes.Paths.Length;lane++)
                        Verify(pick.OpenDeck(routes.Entry(pick,lane)),"landing "+plan.key+" "+lane);
                    foreach(var bay in plan.freight)
                        if(!paths.Berth(pick.Entry,bay.at,pick.Hold.Floor,out _))missed++;
                }
                foreach(var s in plan.stairs)
                    for(int i=0;i<=30;i++)
                    {
                        var foot=Vector3.Lerp(s.Rim,s.Foot,i/30f);
                        Verify(plan.Floor(foot,out float y) && Mathf.Abs(y-foot.y)<.1f,"stair "+plan.key+" "+foot);
                    }
                var cargoTest=new PrizeCargo();
                cargoTest.Board(slot,1,plan);
                int count=plan.freight.Length;
                total+=count;
                Verify(cargoTest.Items.Count==count,"manifest "+plan.key);
                for(int source=count-1;source>=0;source--)
                {
                    var box=cargoTest.Items[source];
                    Verify(box.Data.Feet==plan.freight[source].at && !box.Empty && cargoTest.Take(box,1) &&
                        !cargoTest.Take(box,2),"exclusive pickup "+plan.key);
                    cargoTest.Stow(box);
                    cargoTest.Items.Remove(box);
                }
                cargoTest.Release();
                cargoTest.Board(slot,1,plan);
                Verify(cargoTest.Items.Count==0,"no duplicate cargo "+plan.key);
                cargoTest.Board(slot,2,plan);
                Verify(cargoTest.Items.Count==count,"new manifest "+plan.key);
                Range.Brigs[slot].Commission(slot,code);
                Range.Sync(slot);
                for(int m=0;m<plan.Spars.Length;m++)
                    for(int hit=0;hit<4;hit++) StrikeEnemyMast(slot,m);
                CheckRigPacket(Range.Brigs[slot]);
                Verify(Range.SailsDown(slot) && Range.Brigs[slot].SpeedScale==0,"dismasted "+plan.key);
                CheckCriticalTimber(slot);
                if(plan.guns.Length>0 && HasFlag("-merchantGuns"))TestWarshipFire(code);
                Debug.Log($"PG-Test checked {plan.key} crew {plan.posts.Length} panels {plan.Sheets.Count} loads {count} missed approaches so far {missed}");
                yield return null;
            }
            Verify(total==542 && missed==0,"cargo approaches "+missed);
            Debug.Log("PG-Test merchant fleet passed 30 commissions, 542 loads");
        }
    }
}
