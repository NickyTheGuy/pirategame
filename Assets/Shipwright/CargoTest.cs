using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool lootTest=HasFlag("-lootTest"),lootDrill=HasFlag("-lootDrill");
        readonly bool deliveryTest=HasFlag("-deliveryTest");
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
            StrikeSails(ship);
            target.Boarded=true;
            target.Speed=target.TurnRate=0;
            target.SampleTime=sailing.Ship.Seconds;
            fight.Alongside(target,out sailing.Ship.Position,out sailing.Ship.Heading);
            // The final combat tick clears each defeated guard's attack.
            stabs=new Strike[Range.Watch[ship].Length];
            attackers=new ulong[stabs.Length];
            defence=new Defender[stabs.Length];
            BeginMorale(Range.Watch[ship]);
            for(int i=0;i<stabs.Length;i++) Range.Watch[ship][i].Health.Damage(100);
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
                if(deliveryTest || solo && HasFlag("-lootCrew")) HirePorters();
                if(!solo && deliveryTest)
                {
                    crew[2].Pose.Feet=new Vector3(0,DeckLayout.Hold,PrizeCargo.Rack.z);
                    SendRoster();
                }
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
                (Bag[FreePack].Empty || Bag[FreePack].Kind==Item.Planks && Bag[FreePack].Count==first.Count),"shared withdrawal");
            int before=CountWood(Bag);
            Debug.Log("Network cargo planks "+before);
            Verify(!BreakDownCargo(),"cannot dismantle with linen inside");
            int revision=OpenCargo.Data.Revision;
            yield return new WaitForSeconds(.7f);
            if(LocalId==1) Verify(TakeGood(1),"take last goods");
            bool delay=HasFlag("-lateSalvage");
            while(Time.realtimeSinceStartup<until)
            {
                var box=OpenCargo;
                if(box!=null) revision=box.Data.Revision;
                if(!waitingMove && (box==null || (box.Empty && !delay))) break;
                yield return null;
            }
            // Both snapshots can arrive in one frame. The peer may already
            // have removed the crate and closed this client's inspection.
            bool late=OpenCargo==null;
            if(late)
            {
                Verify(!waitingMove && !InventoryOpen && cargo.Find(id)==null,"peer cleared the rack");
                Verify(SubmitMove(new MoveRequest {Salvage=true,PersonalRevision=Bag.Revision,
                    ParcelId=id,ParcelRevision=revision}),"submit stale salvage claim");
            }
            else Verify(!delay && BreakDownCargo(),"race to salvage the same empty crate");
            while((waitingMove || InventoryOpen || cargo.Find(id)!=null) &&
                Time.realtimeSinceStartup<until) yield return null;
            int gained=CountWood(Bag)-before;
            Verify(!waitingMove && !InventoryOpen && cargo.Find(id)==null &&
                (gained==0 || (!late && gained==2)),"rack cleared on both clients");
            if(late) Debug.Log("Late salvage claim awarded no planks");
            Debug.Log("Network salvage gained "+gained);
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
            // Start each porter on their own side of the landing. The outer
            // route is longer, so allow half a second between departures.
            for(int i=0;i<2;i++)
            {
                advance[i]=1;
                Watch.Poses[i].Feet=Landing(i);
                trips[i]=new Trip { Goal=Stop.Gate, Pause=i*.5f };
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
            // Follow the actual carrier through the stair slowdown. Use the
            // same 22-second budget as the two-porter delivery trial below.
            float released=Time.fixedTime;
            while(delivery.Held && Time.fixedTime-released<22) yield return new WaitForFixedUpdate();
            Debug.Log($"PG-Test mixed recall after {Time.fixedTime-released:F2}s: {delivery.Data.Place}, "+
                $"{trips[0].Goal} at {Watch.Poses[0].Feet:F2}");
            Verify(delivery.Data.Place==Stowage.Rack && cargo.Items.Count==1 &&
                cargo.Items[0]==delivery && delivery.Data.Feet==cargo.Berth(delivery.Data.Slot),
                "finish delivery after cast-off");
            Debug.Log("Mixed recall passed");
        }

        static bool NearestPair(Parcel a,Parcel b) =>
            a.Home && b.Home && a.Data.Place==Stowage.Rack && b.Data.Place==Stowage.Rack &&
            a.Data.Slot!=b.Data.Slot && a.Data.Slot is 2 or 5 && b.Data.Slot is 2 or 5;

        IEnumerator DeliveryChecks()
        {
            helmTest=true;
            if(!solo)
            {
                float until=Time.realtimeSinceStartup+50;
                while((!VisibleSpan.Won || cargo.Items.Count!=6 || !cargo.Items[0].Held || !cargo.Items[1].Held)
                      && Time.realtimeSinceStartup<until) yield return null;
                Verify(cargo.Items.Count==6 && cargo.Items[0].Held && cargo.Items[1].Held,"both hires carrying online");
                int a=cargo.Items[0].Data.Id,b=cargo.Items[1].Data.Id;
                if(LocalId==fight.Captain) OrderGrapple();
                while((fight.Active || cargo.Items.Count!=2 || cargo.Items[0].Held || cargo.Items[1].Held)
                      && Time.realtimeSinceStartup<until) yield return null;
                Verify(!fight.Active && cargo.Items.Count==2 && cargo.Find(a)!=null && cargo.Find(b)!=null &&
                    NearestPair(cargo.Find(a),cargo.Find(b)),"both deliveries replicated after recall");
                Debug.Log("Network delivery checks passed");
                yield return new WaitForSeconds(.5f);
                Application.Quit();
                yield break;
            }
            yield return null;
            HirePorters();
            var captain=crew[LocalId];
            for(int trial=0;trial<4;trial++)
            {
                cargo.Reset();
                PrizeFixture(trial==1 ? 2 : 0);
                for(int i=0;i<2;i++)
                {
                    Watch.Poses[i].Feet=Watch.Home(i);
                    Watch.Rejoin(i);
                }
                Simulate(.02f);
                Simulate(.02f);
                var first=cargo.Items[0];
                var second=cargo.Items[1];
                for(int n=0;n<900 && !(first.Held && second.Held);n++) Simulate(.02f);
                Verify(first.Held && second.Held,"two loaded porters");
                if(trial>=2)
                {
                    // A player inspecting the middle of the rack or standing
                    // at the foot of the stairs can obstruct the nominal route.
                    captain.Pose.Feet=new Vector3(0,DeckLayout.Hold,trial==2 ? -2.83f : 1.55f);
                }
                if(trial==1)
                {
                    for(int n=0;n<470 && (advance[0]>0 || Watch.Poses[0].Feet.y>-.5f);n++) Simulate(.02f);
                    Verify(advance[0]==0 && Watch.Poses[0].Feet.y<=-.5f && cargo.Load(CrewWatch.Id(0))!=null,"recall on the home stairs");
                }
                Verify(ApplyGrapple(LocalId,true),"recall loaded pair");
                for(int n=0;n<1100 && (fight.Active || first.Held || second.Held);n++) Simulate(.02f);
                string result=$"Delivery {trial}: {first.Data.Place} {first.Data.Slot} / {second.Data.Place} {second.Data.Slot}, {trips[0].Goal} {Watch.Poses[0].Feet:F2}, {trips[1].Goal} {Watch.Poses[1].Feet:F2}";
                Debug.Log(result);
                Verify(!fight.Active && !first.Held && !second.Held && cargo.Items.Count==2,result);
                Verify(cargo.Items.Contains(first) && cargo.Items.Contains(second) && first.Home && second.Home,"retain both original parcels");
                if(trial<3) Verify(NearestPair(first,second),"nearest distinct berths after recall");
                else Verify(first.Data.Place==Stowage.Deck && second.Data.Place==Stowage.Deck &&
                    first.Data.Slot!=second.Data.Slot && first.Data.Feet.y==0 && second.Data.Feet.y==0,"blocked stairs leave both on deck");
                for(int n=0;n<200;n++) Simulate(.02f);
                Verify(!first.Held && !second.Held && cargo.DeckLoad()==null,"no repeated pickup after fallback");
            }
            CheckInterruptedDelivery();
            Debug.Log("Delivery checks passed");
            Application.Quit();
        }

        void CheckInterruptedDelivery()
        {
            // Fill both deck berths and reserve two shelves. An interruption
            // must not evict another load, lose the manifest or stack boxes.
            cargo.Reset();
            cargo.Board(0,1);
            cargo.Board(1,1);
            for(int j=0;j<PrizeCargo.Capacity;j++)
            {
                var box=cargo.Items[j];
                if(j<Crew.Capacity)
                {
                    Verify(cargo.Take(box,CrewWatch.Id(j)),"reserve a berth per hire");
                    cargo.Retain(box);
                }
                else
                {
                    Verify(cargo.Take(box,LocalId),"fill remaining berths");
                    cargo.Stow(box);
                }
            }
            cargo.Release();
            var a=cargo.Items[0];
            var b=cargo.Items[1];
            for(int i=0;i<2;i++)
            {
                Watch.Poses[i].Feet=new Vector3(i==0 ? -.94f : .94f,DeckLayout.Hold,-.77f);
                trips[i]=new Trip {Goal=Stop.Mast,AfterCastOff=1,Returning=true};
                StopDelivery(i);
            }
            Verify(a.Data.Place==Stowage.Loose && b.Data.Place==Stowage.Loose &&
                a.Data.Feet.y==0 && b.Data.Feet.y==0 && (a.Data.Feet-b.Data.Feet).sqrMagnitude>.8f &&
                cargo.Space()==-1 && cargo.DeckLoad()==null && cargo.Items.Count==PrizeCargo.Capacity,
                "interrupted loads clear the hold even with a full deck");
            Verify(cargo.Take(a,LocalId) && cargo.Shelve(a,null) && a.Data.Slot==0,"recover emergency drop");
            Verify(cargo.Take(b,CrewWatch.Id(1)),"resume a delivery");
            Watch.Poses[1].Feet=new Vector3(.3f,DeckLayout.Hold,PrizeCargo.Rack.z);
            Verify(RecallPorter(1,.02f) && b.Data.Place==Stowage.Rack && b.Data.Slot==1,"stow within reach before repairs");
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
