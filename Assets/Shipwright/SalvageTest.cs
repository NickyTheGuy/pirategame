using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static int CountWood(Inventory inventory)
        {
            int n=0;
            for(int i=0;i<inventory.Capacity;i++)
                if(inventory[i].Kind==Item.Planks) n+=inventory[i].Count;
            return n;
        }

        static void CheckSalvage()
        {
            var stores=new PrizeCargo();
            var bag=Inventory.Sailor();
            var chest=Inventory.Ship(0);
            var feet=new Vector3(0,DeckLayout.Hold,PrizeCargo.Rack.z);
            var box=new Parcel { Data=new Parcel.State {Id=1,Place=Stowage.Deck,Slot=6,Kind=Freight.Rum} };
            stores.Items.Add(box);
            bool Break(int revision=0) => stores.BreakDown(1,revision,bag,chest,feet);
            Verify(!Break(),"no deck salvage");
            box.Data.Place=Stowage.Rack;
            box.Data.Slot=0;
            Verify(!Break(1) && !stores.BreakDown(1,0,bag,chest,Vector3.zero),"stale and distant salvage");
            Verify(bag.TakeFrom(Inventory.Parcel(new Stack(Item.Planks,19)),0,false),"partial pack");
            while(bag.Used(Inventory.PackStart,Inventory.Pack)<Inventory.Pack)
                Verify(bag.TakeFrom(Inventory.Parcel(new Stack(Item.Linen,20)),0,false),"fill the pack");
            Verify(Inventory.Move(chest,Inventory.PlankSlot,chest,chest.LootStart+3,true) &&
                Inventory.RecoverPlanks(2,bag,chest) && chest[Inventory.PlankSlot].Count==20 &&
                chest[chest.LootStart+3].Count==1,"salvage fills pack and reserved stack before spare");
            for(int i=Inventory.PackStart;i<bag.Capacity;i++)
                if(bag[i].Kind==Item.Planks) Verify(Inventory.Move(bag,i,Inventory.Parcel(),0,true),"one free space");
            for(int i=chest.LootStart+3;i<chest.Capacity;i++)
                Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.Planks,20)),0,chest,i),"fill sea chest");
            int start=CountWood(chest);
            Verify(!Break() && stores.Find(1)==box && CountWood(bag)==19 && CountWood(chest)==start,
                "never destroy or pay partially without room for both planks");
            Verify(Inventory.Move(chest,chest.Capacity-1,Inventory.Parcel(),0,true),"make one space");
            Verify(Break() && !Break() && stores.Space()==0 && CountWood(bag)==20 && CountWood(chest)==start,
                "split between two partial stacks, no duplicate reward");
            box.Data.Kind=Freight.TreasureChest;
            stores.Items.Add(box);
            Verify(Inventory.Move(chest,chest.Capacity-1,Inventory.Parcel(),0,true) && Break() &&
                CountWood(bag)==20 && CountWood(chest)==start,"one plank to sea chest");
        }

        IEnumerator SalvageTrial()
        {
            CheckSalvage();
            // Open a shelf while still alongside. The first run must survive
            // cast-off. The second starts under way, after player intervention.
            PrizeFixture(2);
            yield return new WaitForSeconds(.4f);
            Verify(crossing.Won,"start salvage alongside");
            var target=new RenderTexture(1280,720,24);
            target.Create();
            inventorySettings.targetTexture=target;
            for(int pass=0;pass<2;pass++)
            {
                var kind=pass==0 ? Freight.TreasureChest : Freight.Rum;
                var box=cargo.Items.Find(b=>b.Data.Place==Stowage.Rack && b.Data.Kind==kind);
                var next=cargo.Items.Find(b=>b.Data.Place==Stowage.Deck);
                int slot=box.Data.Slot;
                crew[LocalId].Pose.Feet=new Vector3(-.28f,DeckLayout.Hold,box.Data.Feet.z);
                LookAtCargo(box);
                Verify(UseCargo() && OpenCargo==box && !BreakDownCargo() &&
                    !cargo.BreakDown(box.Data.Id,box.Data.Revision,Bag,Chest,LocalFeet),"only empty containers");
                for(int i=0;i<Inventory.ParcelSlots;i++)
                    if(!box.Contents[i].Empty) Verify(TakeGood(i),"empty parcel");
                if(pass==1)
                {
                    Verify(Bag.TakeFrom(Inventory.Parcel(new Stack(Item.Planks,18)),0,false),"leave one plank space");
                    while(Bag.Used(Inventory.PackStart,Inventory.Pack)<Inventory.Pack)
                        Verify(Bag.TakeFrom(Inventory.Parcel(new Stack(Item.Linen,20)),0,false),"crowd the pack");
                    inventorySettings.targetTexture=null;
                    Destroy(target);
                    target=new RenderTexture(960,540,24);
                    target.Create();
                    inventorySettings.targetTexture=target;
                    for(int i=Chest.LootStart+3;i<Chest.Capacity;i++)
                        Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.Linen,20)),0,Chest,i),"fill loot slots");
                    inventoryPanel.Refresh();
                    yield return RefitPlaytest.Capture(target,"NoRoom");
                    Verify(!BreakDownCargo() && OpenCargo==box && CountWood(Bag)==19,"keep the empty crate");
                    Verify(Inventory.Move(Chest,Chest.Capacity-1,Inventory.Parcel(),0),"clear room for overflow");
                    inventoryPanel.Refresh();
                }
                int before=CountWood(Bag);
                yield return RefitPlaytest.Capture(target,pass==0 ? "EmptyChest" : "EmptyCrate");
                var board=inventoryPanel.Board;
                var point=board.LocalToWorld(new Vector2(558,536));
                Verify(board.panel.Pick(point)==board,"break down button");
                using(var down=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=point,button=0}))
                {
                    down.target=board;
                    board.SendEvent(down);
                }
                Verify(!InventoryOpen && cargo.Find(box.Data.Id)==null && cargo.Space()==slot &&
                    CountWood(Bag)==before+1 && CountWood(Chest)==Stack.GoodsLimit+pass,"salvage and vacate berth");
                // Step clear of the vacated berth so the returning porter can slide the next crate onto the rack.
                crew[LocalId].Pose.Feet=new Vector3(0,DeckLayout.Hold,-4.60f);
                if(pass==1)
                {
                    yield return new WaitForFixedUpdate();
                    Verify(cargo.Take(next,LocalId),"player claims the box as a porter approaches");
                    yield return new WaitForSeconds(.32f);
                    Verify(cargo.Load(LocalId)==next,"no stealing a player's load");
                    cargo.Drop(next,new Vector3(.94f,0,5.47f),180,true);
                }
                bool carried=false,stairs=false;
                float limit=Time.time+22;
                while(next.Data.Place!=Stowage.Rack && Time.time<limit)
                {
                    for(int i=0;i<Crew.Capacity;i++)
                    {
                        if(cargo.Load(CrewWatch.Id(i))!=next) continue;
                        var p=Watch.Poses[i].Feet;
                        if(!carried && p.y==0 && p.z>4)
                        {
                            carried=true;
                            if(pass==0) Verify(ApplyGrapple(LocalId,true),"recall during deck pickup");
                        }
                        if(!stairs && p.y<-.35f && p.y>DeckLayout.Hold+.35f)
                        {
                            stairs=true;
                            yield return new WaitForEndOfFrame();
                            CrewPlaytest.Picture(view,"DownStairs"+pass,new Vector3(-1.15f,1.8f,4.6f),p+Vector3.up*.9f);
                        }
                    }
                    yield return null;
                }
                Verify(!fight.Active && carried && stairs && next.Data.Place==Stowage.Rack && next.Data.Slot==slot &&
                    cargo.Items.Count==7-pass && !next.Empty,
                    $"deck to shelf {pass}: {next.Data.Place}, {Watch.Poses[0].Feet}, {Watch.Poses[1].Feet}");
                Debug.Log("Rack delivery passed "+pass);
            }
            inventorySettings.targetTexture=null;
            Destroy(target);
            Debug.Log("Salvage test passed");
            Application.Quit();
        }
    }
}
