using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static Vector3 ChestTestPosition=>new(1,DeckLayout.Hold,2.5f);

        static void CheckRepairStores()
        {
            const int wood=Inventory.PlankSlot, cloth=Inventory.LinenSlot;
            var stores=Inventory.Ship(0);
            var bag=Inventory.Sailor();
            int spare=stores.LootStart+2;
            Verify(stores.Capacity==18 && stores[wood].Kind==Item.Planks && stores[wood].Count==20 &&
                stores[cloth].Kind==Item.Linen && stores[cloth].Count==20,"starter supplies");
            Verify(!Inventory.Move(stores,wood,stores,cloth) && !Inventory.Move(stores,spare-1,stores,wood) &&
                !Inventory.Move(stores,0,stores,cloth),"typed repair slots");
            Verify(Inventory.Move(stores,cloth,bag,8) && Inventory.Move(stores,wood,bag,7) &&
                Inventory.Move(bag,7,stores,wood,true) && Inventory.Move(bag,7,stores,spare,true),"split reserve and spare");
            var hull=new HullDamage();
            hull.Hit(1,2,0,55);
            hull.Hit(2,-2,0,55);
            void Patch(ulong id,float x,float dt) => hull.Work(stores,id,x,HullDamage.Floor,0,HullDamage.Repair,dt);
            int revision=stores.Revision;
            Patch(1,1,3);
            Verify(stores[wood].Empty && stores[spare].Count==1 && stores.Revision==revision+1,"dedicated stack first");
            hull.Hit(3,2,0,55);
            Patch(1,1,2);
            Patch(2,-1,2);
            Patch(2,-1,1);
            Patch(1,1,1);
            Verify(hull.Leaks==1 && hull.Sections[4].Progress==0 && hull.Sections[4].Worker==0 &&
                stores.SupplyCount(Item.Planks)==0 && stores.Revision==revision+2 && bag[7].Count==18,
                "two sailors cannot spend the same spare plank");
            Verify(Inventory.Move(bag,7,stores,wood,true),"resupply");
            Patch(1,1,2);
            Verify(Inventory.Move(stores,wood,bag,7),"withdraw last plank mid-patch");
            Patch(1,1,2);
            Verify(hull.Leaks==1 && hull.Sections[4].Progress==0 && hull.Sections[4].Worker==0,"release blocked patch");
            Verify(Inventory.Move(bag,7,stores,spare,true) && stores.ResizeLoot(13) && stores.ResizeLoot(5),
                "carry stock through refits");
            Patch(1,1,3);
            Verify(hull.Leaks==0 && stores.SupplyCount(Item.Planks)==0 && stores.SupplyCount(Item.Linen)==0,
                "patch without linen");
        }

        void CheckInventory()
        {
            CheckRepairStores();
            Verify(Bag.Capacity==15 && Chest.Armory==9 && Chest.Cannonballs==2 && Chest.Loot==5,"starter stores");
            for(int i=0;i<Range.Stores.Length;i++)
            {
                var hold=Range.Stores[i];
                Verify(hold.Armory==4+i/2 && hold.Cannonballs==3+i/2 && hold.Loot==7+2*(i/2),"tier capacity");
                Verify(Inventory.Move(hold,0,hold,2) && Range.Stores[i^1][0].Kind==Item.Cutlass,"independent hulls");
                Inventory.Move(hold,2,hold,0);
            }
            var sample=Inventory.Ship(0);
            int ball=sample.Armory, loot=sample.LootStart, coin=loot+1;
            Verify(!Inventory.Move(sample,ball,sample,2) && !Inventory.Move(sample,0,sample,loot),"typed storage");
            Verify(Inventory.Move(sample,ball,sample,ball+1,true) && sample[ball+1].Count==1 && sample[ball].Count==29,"split");
            Verify(Inventory.Move(sample,ball+1,sample,ball) && sample[ball+1].Empty && sample[ball].Count==30,"merge");
            Verify(sample.ResizeLoot(13),"expand");
            for(int i=coin+1;i<=coin+4;i++) Verify(Inventory.Move(sample,coin,sample,i,true),"spread coins");
            Verify(!sample.ResizeLoot(5) && sample[coin+4].Count==1,"reject overflow");
            Verify(Inventory.Move(sample,coin+1,sample,coin) && sample.ResizeLoot(5) && sample[coin+1].Count==1,"compact");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=15,To=7}),"no chest from deck");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=5,To=int.MaxValue}),"reject invalid index");
            Verify(OpenInventory(false) && !MoveItem(15,7) && !MoveItem(6,3),"bag only and no loot in equipment");
            CloseInventory();
            Debug.Log("Inventory rules passed for seven ships, split, merge, shrink and restricted access");
        }

        void WalkToChest()
        {
            var sailor=crew[LocalId];
            void Walk(Vector3 direction,int ticks)
            {
                for(int i=0;i<ticks;i++)
                    sailor.Motion.Step(ref sailor.Pose.Feet,direction,0,.02f);
            }
            Walk(Vector3.right,18);
            Walk(Vector3.forward,81);
            Walk(Vector3.left,3);
            Walk(Vector3.zero,30);
            Walk(Vector3.right,5);
            Walk(Vector3.forward,14);
            Verify(InReachOfChest(LocalFeet),"walk to forward sea chest "+LocalFeet);
        }

        // Both clients stand within reach of the forward repair station and chest.
        void StageRepairTest(ulong id)
        {
            crew[id].Pose.Feet=ChestTestPosition;
            if(crew.Count!=2) return;
            HitHull(101,new Vector3(2,-.64f,1.75f),55);
            HitHull(102,new Vector3(2,-.64f,2.65f),55);
        }

        IEnumerator SharedRepairs(bool took)
        {
            int wood=Inventory.Personal+Inventory.PlankSlot, spare=Inventory.Personal+Chest.LootStart+2;
            float limit=Time.realtimeSinceStartup+28;
            if(took)
            {
                yield return new WaitForSeconds(.6f);
                Verify(MoveItem(wood,7),"take planks");
                while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
                Verify(Bag[7].Count==20 && MoveItem(7,spare,true),"leave a single plank in loot");
            }
            while((waitingMove || ShipPlanks!=1 || Hull.Leaks!=2) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(ShipPlanks==1 && Hull.Leaks==2,"shared spare and two holes");
            CloseInventory();
            mendForTest=true;
            while((ShipPlanks!=0 || Hull.Leaks!=1) && Time.realtimeSinceStartup<limit) yield return null;
            yield return new WaitForSeconds(Hull.PatchSeconds+.35f);
            Verify(Hull.Leaks==1 && Hull.Sections[5].Worker==0 && Chest.SupplyCount(Item.Planks)==0 &&
                ShipPlanks==0 && ShipLinen==20,"no free repair after the last plank");
            if(took)
            {
                Verify(OpenInventory(true) && Bag[7].Count==19 && MoveItem(7,wood),"restock from pack");
                while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
                CloseInventory();
            }
            while((Hull.Leaks>0 || Chest.SupplyCount(Item.Planks)!=18) && Time.realtimeSinceStartup<limit) yield return null;
            mendForTest=false;
            Verify(Hull.Leaks==0 && ShipPlanks==18 && Chest[Inventory.PlankSlot].Count==18 &&
                Chest.Revision==7 && ShipLinen==20,"restock and resume");
            Debug.Log("Network repair depletion and restock passed");
        }

        IEnumerator InventoryTest()
        {
            float limit=Time.realtimeSinceStartup+35;
            if(!solo)
            {
                while((crew.Count<2 || Bag==null || !receivedChest) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(crew.Count==2 && OpenInventory(true),"both players below deck");
                // Race for the sole cutlass. Only the winner's private pack should change.
                Verify(MoveItem(15,7),"request cutlass");
                while((waitingMove || !Chest[0].Empty) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(!waitingMove && Chest[0].Empty && Bag[5].Kind==Item.Compass,"shared chest update");
                bool took=Bag[7].Kind==Item.Cutlass;
                Debug.Log("Personal cutlass "+took);
                yield return new WaitForSeconds(1.6f);
                if(took) Verify(MoveItem(7,15),"return cutlass");
                while((waitingMove || Chest[0].Empty) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(Chest[0].Kind==Item.Cutlass && Bag[7].Empty && Chest.Revision==2,"one shared return");
                yield return SharedRepairs(took);
                Debug.Log("Network inventory passed");
                yield return new WaitForSeconds(.5f);
                Application.Quit();
                yield break;
            }

            helmTest=true;
            yield return new WaitForSeconds(.7f);
            CheckInventory();
            void Click(int slot,int dragTo=-1,int button=0)
            {
                var board=inventoryPanel.Board;
                var point=board.LocalToWorld(InventoryPanel.SlotOrigin(slot)+new Vector2(40,40));
                var picked=board.panel.Pick(point);
                Verify(picked==board,"inventory picks "+slot);
                using var click=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=point,button=button});
                click.target=picked;
                picked.SendEvent(click);
                if(dragTo>=0) point=board.LocalToWorld(InventoryPanel.SlotOrigin(dragTo)+new Vector2(40,40));
                using var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,mousePosition=point,button=button});
                up.target=picked;
                picked.SendEvent(up);
            }
            RenderTexture target=null;
            if(view)
            {
                target=new RenderTexture(1280,720,24);
                target.Create();
                inventorySettings.targetTexture=target;
                Verify(OpenInventory(false),"open bag");
                yield return RefitPlaytest.Capture(target,"Personal");
                Click(2,button:1);
                Verify(Bag[7].Kind==Item.Flintlock && Bag[2].Empty,"stow service pistol");
                Click(5);
                inventoryPanel.Number(2);
                Verify(Bag[2].Kind==Item.Compass && Bag[5].Empty,"assign compass");
                inventoryPanel.Number(2);
                Verify(InHand==Item.Compass,"select gear");
                Click(2); Click(5);
                Verify(Equipped==-1 && Bag[5].Kind==Item.Compass,"unequip");
                Click(5,9);
                Verify(Bag[9].Kind==Item.Compass && Bag[5].Empty,"drag between pack slots");
                Click(9,button:1);
                Verify(Bag[2].Kind==Item.Compass,"quick equip");
                Click(2,button:1);
                Verify(Bag[5].Kind==Item.Compass,"quick unequip");
                Click(7,button:1);
                Verify(Bag[2].Kind==Item.Flintlock && Bag[7].Empty,"restore service pistol");
                Click(4);
                yield return RefitPlaytest.Capture(target,"ItemSelected");
                CloseInventory();
                Equip(1);
                // Replace the previous inventory image under the transparent quick bar.
                yield return null;
                eyes.targetTexture=target;
                eyes.Render();
                eyes.targetTexture=null;
                yield return RefitPlaytest.Capture(target,"QuickKeys");
                Verify(lantern.enabled,"lantern on");
                Equip(1);
                yield return null;
                Verify(!lantern.enabled,"lantern off");
            }
            WalkToChest();
            if(view)
            {
                Vector3 gaze=chestBounds.center-(LocalFeet+Vector3.up*EyeHeight);
                command.Yaw=Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg;
                pitch=-Mathf.Asin(gaze.normalized.y)*Mathf.Rad2Deg;
                yield return new WaitForSeconds(.6f);
                Verify(FocusedChest,"hand over chest "+chestBounds);
                view.Capture("SeaChest");
            }
            Verify(OpenInventory(true),"open hold");
            if(view) yield return RefitPlaytest.Capture(target,"Inventory");
            int ball=Inventory.Personal+Chest.Armory, coin=Inventory.Personal+Chest.LootStart+1;
            Verify(MoveItem(15,2) && !MoveItem(ball,15) && MoveItem(ball,7,true),"take gear and one ball");
            Verify(Chest[Chest.Armory].Count==29 && Bag[7].Count==1 && MoveItem(7,ball),"return ammunition");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=16,To=3,PersonalRevision=Bag.Revision,ChestRevision=0}),
                "reject stale manifest");
            Verify(MoveItem(16,3) && MoveItem(5,4),"fill hotbar");
            for(int i=0;i<5;i++) { Equip(i); Verify(Equipped==i,"five working keys"); }
            CloseInventory();
            var plan=new Refit();
            plan.Fit(Berth.LowerDeck,Part.Hold);
            Verify(TryRefit(plan) && Chest.Loot==13,"cargo hold bonus");
            Verify(OpenInventory(true),"reopen chest");
            for(int i=coin+1;i<=coin+4;i++) Verify(MoveItem(coin,i,true),"fill hold");
            if(view)
            {
                var small=new RenderTexture(960,540,24);
                small.Create();
                inventorySettings.targetTexture=small;
                yield return RefitPlaytest.Capture(small,"CargoSmall");
                int wood=Inventory.Personal+Inventory.PlankSlot;
                Verify(MoveItem(wood,7) && MoveItem(7,coin+5,true) && MoveItem(wood+1,8),"empty supply slots");
                yield return RefitPlaytest.Capture(small,"Restock");
                Click(7,button:1);
                Click(8,wood+1);
                Verify(Chest[Inventory.PlankSlot].Count==19 && Chest[Inventory.LinenSlot].Count==20 &&
                    MoveItem(coin+5,wood),"quick stow before merging spares and drag to restock");
                inventorySettings.targetTexture=null;
                small.Release(); Destroy(small);
                target.Release(); Destroy(target);
            }
            CloseInventory();
            plan.Revert();
            Verify(!TryRefit(plan) && Chest.Loot==13 && Chest[coin+4-Inventory.Personal].Count==1,"no lost cargo");
            Verify(OpenInventory(true) && MoveItem(coin+4,coin),"clear overflow");
            CloseInventory();
            Verify(TryRefit(plan) && Chest.Loot==5,"remove hold");
            Leave();
            Verify(Chest[0].Kind==Item.Cutlass && !InventoryOpen && Equipped==-1,"voyage reset");
            Debug.Log("Inventory test passed");
            Application.Quit();
        }
    }
}
