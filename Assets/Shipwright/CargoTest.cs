using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool lootTest=HasFlag("-lootTest"),lootDrill=HasFlag("-lootDrill");
        int prizeStep;
        float prizeClock;

        // Start one tick before victory. Let the normal fight, crew and cargo
        // simulations handle all subsequent changes, including the cheer.
        void PrizeFixture(int ship)
        {
            aligned=false; // Do not interpolate the test camera between distant patrols.
            fight=new Boarding { Ship=ship,Side=ship==2 ? -1 : 1,Ahead=ship==2 ? -1 : 1,
                Captain=1,CaptainPost=-1,Bridged=true };
            fight.Begin(Phase.Storm);
            ref var target=ref Range.Brigs[ship];
            target.Boarded=true;
            target.Speed=target.TurnRate=0;
            target.SampleTime=sailing.Ship.Seconds;
            fight.Alongside(target,out sailing.Ship.Position,out sailing.Ship.Heading);
            for(int i=0;i<Range.Watch[ship].Length;i++) Range.Watch[ship][i].Health.Damage(100);
            System.Array.Clear(advance,0,advance.Length);
            foreach(var pair in crew)
                pair.Value.Pose.Feet=new Vector3(1.14f*fight.Side,0,Boarding.Lane);
        }

        void StagePrize()
        {
            if(crew.Count<(solo ? 1 : 2)) return;
            if(prizeStep==0)
            {
                PrizeFixture(0);
                if(solo && HasFlag("-lootCrew")) HirePorters();
                prizeStep++;
                return;
            }
            if(solo || !lootTest || !crossing.Won) return;
            if(prizeStep==1)
            {
                foreach(var pair in crew)
                    pair.Value.Pose.Feet=crossing.Here(new PrizeHold(0).Landing+Vector3.right*(pair.Key==1 ? -.41f : .41f));
                prizeStep++;
            }
            if(prizeStep!=2 || !fight.Recalling) return;
            // Stage the captain back first. The second player is still on the
            // plank for a full second, with no second release order.
            prizeClock+=Time.fixedDeltaTime;
            if(prizeClock<.5f) return;
            crew[1].Pose.Feet=new Vector3(0,DeckLayout.Hold,-3.83f);
            if(prizeClock<1.5f)
            {
                crew[2].Pose.Feet=crossing.Plank(.54f);
                return;
            }
            crew[2].Pose.Feet=new Vector3(0,DeckLayout.Hold,-3.03f);
            prizeStep++;
        }

        void HirePorters()
        {
            for(int i=0;i<2;i++) Hands.Hire(Hands.Offers[0]);
            Watch.Sync(Hands,Battery,Hull);
        }

        void LookAtCargo(Parcel box)
        {
            var point=Location(box,VisibleSpan)+Vector3.up*(box.Small ? .19f : .23f);
            if(box.Data.Place==Stowage.Enemy)
                point+=fight.Relative(Sea,Range.Brigs[fight.Ship]).rotation*Vector3.forward*(box.Small ? .16f : .31f);
            if(box.Data.Place==Stowage.Rack) point+=Vector3.left*(box.Small ? .16f : .31f);
            eyes.transform.SetPositionAndRotation(LocalFeet+Vector3.up*EyeHeight,
                Quaternion.LookRotation(point-LocalFeet-Vector3.up*EyeHeight));
        }

        IEnumerator NetworkPrizeTest()
        {
            float until=Time.realtimeSinceStartup+40;
            while((!VisibleSpan.Won || cargo.Items.Count!=6 || Bag==null ||
                cargo.Items[1].Data.Place==Stowage.Enemy && !Reachable(cargo.Items[1],LocalFeet,VisibleSpan))
                && Time.realtimeSinceStartup<until) yield return null;
            Verify(cargo.Items.Count==6,"network prize aboard");
            // Send the original shelf revision even if the competing claim
            // already arrived. A slow second client must exercise stale pickup.
            int id=cargo.Items[1].Data.Id;
            RequestCargo(new CargoRequest {Id=id,Revision=0});
            while(cargo.Find(id)?.Held!=true && Time.realtimeSinceStartup<until) yield return null;
            if(LocalId==fight.Captain) OrderGrapple();
            while(!fight.Recalling && Time.realtimeSinceStartup<until) yield return null;
            Verify(fight.Recalling && fight.Bridged,"shared recall");
            while((fight.Active || cargo.Items.Count!=1 || !receivedShelves || !PrizeCargo.ByRack(LocalFeet)) &&
                Time.realtimeSinceStartup<until) yield return null;
            Verify(!fight.Active && receivedShelves && cargo.Items.Count==1,"release after second player");
            Debug.Log("Cargo race winner "+Carrying);
            if(Carrying) Verify(UseCargo(),"network delivery");
            while(cargo.Find(id)?.Data.Place!=Stowage.Rack && Time.realtimeSinceStartup<until) yield return null;
            LookAtCargo(cargo.Find(id));
            Verify(UseCargo() && OpenCargo==cargo.Find(id) && !Carrying,"shared inspection after recall");
            var first=OpenCargo.Contents[0];
            if(!first.Empty) Verify(TakeGood(0),"race for the same planks");
            while((waitingMove || !OpenCargo.Contents[0].Empty) && Time.realtimeSinceStartup<until) yield return null;
            Verify(!waitingMove && OpenCargo.Contents[0].Empty && OpenCargo.Contents[1].Kind==Item.Linen &&
                (Bag[7].Empty || Bag[7].Kind==Item.Planks && Bag[7].Count==first.Count),"shared withdrawal");
            int before=Bag[7].Count;
            Debug.Log("Network cargo planks "+before);
            Verify(!BreakDownCargo(),"cannot dismantle with linen inside");
            yield return new WaitForSeconds(.7f);
            if(LocalId==1) Verify(TakeGood(1),"take last goods");
            while((waitingMove || !OpenCargo.Empty) && Time.realtimeSinceStartup<until) yield return null;
            Verify(OpenCargo.Empty && BreakDownCargo(),"race to salvage the same empty crate");
            while((waitingMove || InventoryOpen || cargo.Find(id)!=null) &&
                Time.realtimeSinceStartup<until) yield return null;
            int planks=0;
            for(int i=Inventory.Keys;i<Inventory.Personal;i++) if(Bag[i].Kind==Item.Planks) planks+=Bag[i].Count;
            Verify(!waitingMove && !InventoryOpen && cargo.Find(id)==null &&
                (planks==before || planks==before+2),"rack cleared on both clients");
            Debug.Log("Network salvage gained "+(planks-before));
            Debug.Log("Network cargo passed");
            yield return new WaitForSeconds(.75f);
            Application.Quit();
        }

        // Walk with the same collision checks and step length as normal input.
        void WalkPrize(Vector3 target)
        {
            var player=crew[LocalId];
            ref var p=ref player.Pose.Feet;
            player.Motion.Crossing=crossing;
            for(int i=0;i<130;i++)
            {
                var d=target-p;
                d.y=0;
                if(d.sqrMagnitude<.0016f) break;
                player.Motion.Step(ref p,Vector3.ClampMagnitude(d/.09f,1),0,.02f,Battery.EmptyMask);
            }
            Verify((target-p).sqrMagnitude<.09f,$"prize walk {p:F3} to {target:F3}, enemy {crossing.There(p):F3}");
        }

        void ToPrize(bool inbound)
        {
            var hold=new PrizeHold(fight.Tier);
            var points=new[] {fight.Near,crossing.End,crossing.Here(fight.Entry),
                crossing.Here(new Vector3(0,0,fight.Gate)),crossing.Here(hold.At(hold.Foot-.04f))};
            if(inbound) System.Array.Reverse(points);
            foreach(var p in points) WalkPrize(p);
            if(inbound) WalkPrize(new Vector3(fight.Side*1.14f,0,Boarding.Lane));
        }

        void CheckEmptyRecall()
        {
            PrizeFixture(2);
            Simulate(.02f);
            Simulate(.02f);
            Verify(crossing.Won,"port recall fixture");
            // One outbound hand halfway over, the other waiting on our deck.
            advance[0]=.5f;
            Watch.Poses[0].Feet=crossing.Plank(.54f);
            Verify(ApplyGrapple(LocalId,true) && fight.Recalling,"recall on outbound plank");
            for(int n=0;fight.Active && n<90;n++)
            {
                float before=advance[0];
                Simulate(.02f);
                Verify(advance[0]<before && advance[1]==0,"turn back immediately, no fresh trip");
            }
            Verify(!fight.Active && cargo.Items.Count==3,"no empty return takes a prize");
            Debug.Log("Empty recall passed");
        }

        IEnumerator MixedRecall()
        {
            cargo.Reset();
            PrizeFixture(5);
            yield return new WaitForSeconds(.3f);
            // Stagger the second hand so the first has lifted a crate and the
            // second is still descending when the captain calls them home.
            for(int i=0;i<2;i++)
            {
                advance[i]=1;
                Watch.Poses[i].Feet=crossing.Here(fight.Entry);
                trips[i]=new Trip { Goal=Stop.Gate, Pause=i*.8f };
            }
            for(int n=0;n<500 && cargo.Load(CrewWatch.Id(0))==null;n++) Simulate(.02f);
            var delivery=cargo.Load(CrewWatch.Id(0));
            Verify(delivery!=null && cargo.Load(CrewWatch.Id(1))==null &&
                trips[1].Goal==Stop.Bottom,"one loaded hire and one on stairs");
            Verify(ApplyGrapple(LocalId,true) && fight.Recalling && WaitingCargo()==null,"recall in hold");
            Simulate(.02f);
            Verify(trips[1].Returning && trips[1].Goal==Stop.Head,"turn around on stairs");
            bool pictured=false;
            for(int i=0;i<150 && fight.Active;i++)
            {
                Verify(cargo.Load(CrewWatch.Id(1))==null && Range.Brigs[5].Boarded,"return empty over live bridge");
                if(!pictured && advance[0]>.3f && advance[0]<.74f)
                {
                    pictured=true;
                    yield return new WaitForEndOfFrame();
                    var p=Watch.Poses[0].Feet;
                    CrewPlaytest.Picture(view,"Recall",p+new Vector3(-2.4f,2.5f,3.1f),p+Vector3.up*1.2f);
                }
                yield return new WaitForSeconds(.06f);
            }
            Verify(!fight.Active && advance[0]==0 && advance[1]==0 && cargo.Items.Count==1 &&
                delivery.Home && delivery.Held,"release with only the load already taken");
            yield return new WaitForSeconds(6);
            Verify(delivery.Data.Place==Stowage.Rack,"finish delivery after cast-off");
            Debug.Log("Mixed recall passed");
        }

        IEnumerator CargoTrial()
        {
            helmTest=true;
            if(!solo) { yield return NetworkPrizeTest(); yield break; }
            yield return new WaitForSeconds(.65f);
            int chest=Chest.Revision;
            for(int tier=0;tier<3;tier++)
            {
                if(tier>0)
                {
                    PrizeFixture(tier*2);
                    yield return new WaitForSeconds(.22f);
                }
                Verify(crossing.Won && cargo.Items.Count==6+tier,"victory and retained cargo");
                int source=tier switch { 0=>1, 1=>3, _=>4 };
                var box=cargo.Items[tier+source];
                var stale=new CargoRequest { Id=box.Data.Id };
                Verify(!ApplyCargo(LocalId,stale),"no looting at range");
                ToPrize(false);
                yield return new WaitForSeconds(.22f);
                LookAtCargo(box);
                view.Capture("PrizeHold"+tier);
                Verify(AimCargo()==box && UseCargo() && Carrying && !InventoryOpen,
                    $"lift in enemy hold {tier}, feet {crossing.There(LocalFeet)}, got {AimCargo()?.Title}");
                Verify(!ApplyCargo(LocalId,stale) && !OpenInventory(true),"stale claim and occupied hands");
                if(tier==0)
                {
                    Verify(UseCargo() && !Carrying && !box.Home,"set down in enemy hold");
                    LookAtCargo(box);
                    Verify(UseCargo() && Carrying,"recover where dropped");
                    var hold=new PrizeHold(0);
                    WalkPrize(crossing.Here(new Vector3(0,0,fight.Gate)));
                    WalkPrize(crossing.Here(fight.Entry));
                    WalkPrize(crossing.End);
                    WalkPrize(crossing.Plank(.52f));
                    command.Yaw=270;
                    pitch=12;
                    yield return new WaitForSeconds(.32f);
                    yield return new WaitForEndOfFrame();
                    view.Capture("OnPlank");
                    Verify(UseCargo() && box.Data.Place==Stowage.Plank,"drop on plank");
                    LookAtCargo(box);
                    Verify(UseCargo() && Carrying,"recover on plank");
                    Verify(ApplyGrapple(LocalId,true) && fight.Recalling && fight.Bridged && Carrying,
                        "captain still carrying on plank");
                    Verify(!ApplyGrapple(LocalId,true) && fight.Active,"no release override");
                    WalkPrize(fight.Near);
                    WalkPrize(new Vector3(1.14f,0,Boarding.Lane));
                    yield return new WaitForFixedUpdate();
                    Verify(!fight.Active && Carrying && box.Home,"release after captain returns");
                }
                else ToPrize(true);
                if(tier==1)
                {
                    Verify(ApplyGrapple(LocalId,true) && !fight.Active && Carrying && box.Home,
                        "immediate cast-off with everyone aboard");
                }
                WalkPrize(new Vector3((tier==1 ? -1 : 1)*1.14f,0,3.16f));
                WalkPrize(new Vector3(0,0,3.16f));
                WalkPrize(new Vector3(0,DeckLayout.Hold,1.13f));
                WalkPrize(new Vector3(.95f,DeckLayout.Hold,1.13f));
                WalkPrize(new Vector3(.95f,DeckLayout.Hold,-.85f));
                WalkPrize(new Vector3(.32f,DeckLayout.Hold,-1.2f));
                WalkPrize(new Vector3(0,DeckLayout.Hold,-3.1f));
                Verify(UseCargo() && box.Data.Place==Stowage.Rack && !Carrying,"deliver to hold");
                yield return new WaitForSeconds(.2f);
                LookAtCargo(box);
                view.Capture("JackalRack"+tier);
                Verify(UseCargo() && OpenCargo==box && InventoryOpen && !ChestOpen &&
                    box.Contents.Used(0,Inventory.ParcelSlots)==2+tier && !MoveItem(0,1),"inspect only this parcel");
                if(tier==0)
                {
                    var target=new RenderTexture(960,540,24);
                    target.Create();
                    inventorySettings.targetTexture=target;
                    yield return RefitPlaytest.Capture(target,"PrizeInventory");
                    inventorySettings.targetTexture=null;
                    Destroy(target);
                }
                CloseInventory();
                if(fight.Active) CastOff();
                Verify(cargo.Items.Count==tier+1,"leave remaining prize");
                Debug.Log("Cargo walk passed tier "+tier);
            }
            // Unclaimed cargo stays behind. No new claim after the recall.
            PrizeFixture(3);
            yield return new WaitForSeconds(.18f);
            ToPrize(false);
            yield return new WaitForSeconds(.25f);
            LookAtCargo(cargo.Items[4]);
            Verify(UseCargo() && Carrying,$"claim before cast-off {crossing.There(LocalFeet)} / {VisibleSpan.There(LocalFeet)}");
            WalkPrize(crossing.Here(new Vector3(0,0,fight.Gate)));
            WalkPrize(crossing.Here(fight.Entry));
            WalkPrize(crossing.End);
            WalkPrize(crossing.Plank(.32f));
            Verify(UseCargo() && !Carrying,"leave a crate on the plank");
            Verify(ApplyGrapple(LocalId,true) && fight.Recalling && !UseCargo(),"recall closes pickup");
            WalkPrize(fight.Near);
            WalkPrize(new Vector3(1.14f,0,Boarding.Lane));
            yield return new WaitForFixedUpdate();
            Verify(!fight.Active && cargo.Items.Count==3,"leave loose plank cargo");
            HirePorters();
            CheckEmptyRecall();
            PrizeFixture(1);
            Time.timeScale=2;
            bool pictured=false;
            for(int i=0;i<690;i++)
            {
                yield return new WaitForSeconds(.1f);
                var p=Watch.Poses[0];
                if(!pictured && cargo.Load(CrewWatch.Id(0))!=null && advance[0]>.27f && advance[0]<.72f)
                {
                    pictured=true;
                    yield return new WaitForEndOfFrame();
                    CrewPlaytest.Picture(view,"Porters",p.Feet+new Vector3(-2.27f,2.03f,2.16f),p.Feet+Vector3.up*1.25f);
                }
                if(cargo.Items.FindAll(b=>b.Data.Place is Stowage.Rack or Stowage.Deck).Count==8) break;
            }
            Verify(pictured && cargo.Items.FindAll(b=>b.Data.Place==Stowage.Rack).Count==6 &&
                cargo.Items.FindAll(b=>b.Data.Place==Stowage.Deck).Count==2 &&
                WaitingCargo()==null && cargo.Space()==-1 && Chest.Revision==chest,"crew respect full rack + two");
            yield return new WaitForEndOfFrame();
            CrewPlaytest.Picture(view,"FullRack",new Vector3(-.47f,-.84f,-2.83f),PrizeCargo.Rack+Vector3.up*.65f);
            CrewPlaytest.Picture(view,"Overflow",new Vector3(0,2.75f,2.96f),new Vector3(0,.32f,5.5f));
            // Stand between the two pieces. Neither should be inspectable here.
            crew[LocalId].Pose.Feet=new Vector3(0,0,5.47f);
            var deckBox=cargo.Items.Find(b=>b.Data.Place==Stowage.Deck);
            var shelf=cargo.Items[0];
            LookAtCargo(deckBox);
            Verify(UseCargo() && cargo.Load(LocalId)==deckBox && !InventoryOpen,"overflow stays sealed");
            crew[LocalId].Pose.Feet=new Vector3(0,DeckLayout.Hold,shelf.Data.Feet.z);
            LookAtCargo(shelf);
            Verify(UseCargo() && cargo.Load(LocalId)==shelf && deckBox.Data.Place==Stowage.Rack,"exchange overflow");
            crew[LocalId].Pose.Feet=new Vector3(0,0,5.47f);
            Verify(UseCargo() && shelf.Data.Place==Stowage.Loose,"put down displaced cargo");
            CastOff();
            Verify(cargo.Items.Count==8,"retain exactly eight after cast-off");
            yield return MixedRecall();
            Debug.Log("Cargo test passed");
            Application.Quit();
        }
    }
}
