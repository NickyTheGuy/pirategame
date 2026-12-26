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
                Captain=1,Bridged=true,Caught=3 };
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
            if(prizeStep==2 && cargo.Items[1].Held)
            {
                prizeClock+=Time.fixedDeltaTime;
                if(prizeClock<1.5f) return;
                foreach(var pair in crew)
                    pair.Value.Pose.Feet=new Vector3(0,DeckLayout.Hold,-3.43f+(pair.Key==1 ? -.4f : .4f));
                prizeStep++;
            }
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
            RequestCargo(new CargoRequest {Id=cargo.Items[1].Data.Id,Revision=0});
            while((!receivedShelves || !PrizeCargo.ByRack(LocalFeet)) && Time.realtimeSinceStartup<until)
                yield return null;
            Verify(receivedShelves,"arrived at rack");
            Debug.Log("Cargo race winner "+Carrying);
            if(Carrying) Verify(UseCargo(),"network delivery");
            while(cargo.Items[1].Data.Place!=Stowage.Rack && Time.realtimeSinceStartup<until) yield return null;
            LookAtCargo(cargo.Items[1]);
            Verify(UseCargo() && OpenCargo==cargo.Items[1] && cargo.Items.Count==6 && !Carrying,$"shared inspection {LocalFeet}, {cargo.Items[1].Data.Place}, received {receivedShelves}, open {OpenCargo?.Title}");
            CloseInventory();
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
                    WalkPrize(fight.Near);
                    WalkPrize(new Vector3(1.14f,0,Boarding.Lane));
                }
                else ToPrize(true);
                if(tier==1)
                {
                    CastOff();
                    Verify(Carrying && box.Home,"retain across rail");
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
                    box.Contents.Used(0,5)==0 && !MoveItem(0,1),"inspect only this parcel");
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
            // Cast off with a crate still in the carrier’s hands on the plank.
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
            Verify(ApplyGrapple(LocalId,true) && !Carrying && cargo.Items.Count==3,"leave plank cargo");
            HirePorters();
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
            // When the lines come off during a run, the sailor already on
            // the Jackal must still walk downstairs before the box opens.
            cargo.Reset();
            PrizeFixture(5);
            yield return new WaitForSeconds(.3f);
            int arrived=-1;
            for(int i=0;i<280 && arrived<0;i++)
            {
                yield return new WaitForSeconds(.08f);
                for(int j=0;j<2;j++)
                    if(cargo.Load(CrewWatch.Id(j))!=null && advance[j]<=0 && trips[j].Goal==Stop.Turn) arrived=j;
            }
            Verify(arrived>=0,"hire returned across rail");
            var delivery=cargo.Load(CrewWatch.Id(arrived));
            CastOff();
            Verify(delivery.Home && delivery.Held,"keep returning hire cargo sealed");
            yield return new WaitForSeconds(6);
            Verify(delivery.Data.Place==Stowage.Rack,"finish delivery after cast-off");
            Debug.Log("Cargo test passed");
            Application.Quit();
        }
    }
}
