using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The compass, coins and hammer occupy the first three pack spaces.
        internal const int FreePack=Inventory.HammerSlot+1;
        static Vector3 ChestTestPosition=>new(1,DeckLayout.Hold,2.5f);

        static void CheckRepairStores()
        {
            const int wood=Inventory.PlankSlot, cloth=Inventory.LinenSlot;
            var stores=Inventory.Ship(0);
            var bag=Inventory.Sailor();
            int spare=stores.LootStart+3;
            Verify(stores.Capacity==cloth+1+Inventory.BaseLoot && stores[wood].Kind==Item.Planks && stores[wood].Count==20 &&
                stores[cloth].Kind==Item.Linen && stores[cloth].Count==20,"starter supplies");
            Verify(!Inventory.Move(stores,wood,stores,cloth) && !Inventory.Move(stores,spare-1,stores,wood) &&
                !Inventory.Move(stores,0,stores,cloth),"typed repair slots");
            Verify(Inventory.Move(stores,cloth,bag,FreePack+1) && Inventory.Move(stores,wood,bag,FreePack) &&
                Inventory.Move(bag,FreePack,stores,wood,true) && Inventory.Move(bag,FreePack,stores,spare,true),"split reserve and spare");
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
                stores.SupplyCount(Item.Planks)==0 && stores.Revision==revision+2 && bag[FreePack].Count==18,
                "two sailors cannot spend the same spare plank");
            Verify(Inventory.Move(bag,FreePack,stores,wood,true),"resupply");
            Patch(1,1,2);
            Verify(Inventory.Move(stores,wood,bag,FreePack),"withdraw last plank mid-patch");
            Patch(1,1,2);
            Verify(hull.Leaks==1 && hull.Sections[4].Progress==0 && hull.Sections[4].Worker==0,"release blocked patch");
            Verify(Inventory.Move(bag,FreePack,stores,spare,true) &&
                stores.ResizeLoot(Inventory.BaseLoot+Inventory.HoldBonus) && stores.ResizeLoot(Inventory.BaseLoot),
                "carry stock through refits");
            Patch(1,1,3);
            Verify(hull.Leaks==0 && stores.SupplyCount(Item.Planks)==0 && stores.SupplyCount(Item.Linen)==0,
                "patch without linen");
        }

        static void CheckEquipment()
        {
            var bag=Inventory.Sailor();
            var chest=Inventory.Ship(0);
            const int belt=Inventory.Accessories;
            Verify(bag.KeyCount==7 && bag.Used(0,7)==7 && bag.Holster==belt &&
                bag[2].Kind==Item.Flintlock && bag[3].Kind==Item.Musket && bag[4].Kind==Item.Cutlass,
                "starting hotbar");
            var clothes=new[]{Item.Hat,Item.Shirt,Item.Pants,Item.Shoes};
            for(int i=0;i<4;i++)
            {
                int slot=Inventory.Clothing+i;
                var piece=new Stack(clothes[i]);
                Verify(piece.Limit==1 && bag.TakeFrom(Inventory.Parcel(piece),0,false) &&
                    !Inventory.Move(bag,FreePack,bag,Inventory.Clothing+(i+1)%4) &&
                    Inventory.Move(bag,FreePack,bag,slot),"matching clothing only");
            }
            Verify(bag[Inventory.HammerSlot].Kind==Item.Hammer &&
                Inventory.Move(bag,Inventory.HammerSlot,bag,1) && bag[1].Kind==Item.Hammer &&
                Inventory.Move(bag,1,bag,Inventory.HammerSlot) && bag[1].Kind==Item.Lantern,"swap hand tools");
            Verify(bag.RoomFor(new Stack(Item.Linen))==(Inventory.Pack-3)*Stack.GoodsLimit &&
                !Inventory.Move(bag,0,bag,Inventory.Clothing) && !Inventory.Move(bag,6,bag,0) &&
                !Inventory.Move(bag,3,bag,6) && !Inventory.Move(bag,4,bag,3) &&
                !Inventory.Move(bag,2,bag,belt+1),"clothing, tools, guns and melee stay separate");
            for(int i=1;i<5;i++) Verify(Inventory.Move(bag,belt+i-1,bag,belt+i),"move worn holster");
            Verify(!Inventory.Move(Inventory.Parcel(new Stack(Item.PistolHolster)),0,bag,belt) &&
                !Inventory.Move(bag,belt+4,chest,7) && chest.Revision==0,"no stacking or stowing an occupied holster");
            bag.SetSpent(5,true);
            Verify(Inventory.Move(bag,6,bag,FreePack) && !Inventory.Move(bag,belt+4,bag,FreePack+1) &&
                Inventory.Move(bag,5,bag,FreePack+1) && Inventory.Move(bag,belt+4,chest,7),"empty both extra keys first");
            Verify(bag.KeyCount==5 && !Inventory.Move(bag,FreePack+1,bag,5) &&
                !Inventory.Move(bag,FreePack,bag,6) && bag[FreePack+1].Spent,"locked until re-equipped");
            Verify(Inventory.Move(chest,7,bag,belt) && Inventory.Move(bag,FreePack+1,bag,6) &&
                bag[6].Spent && !bag[2].Spent,"spent pistol follows its new key");
        }

        IEnumerator NetworkEquipment()
        {
            IEnumerator Send(int from,int to,bool accepted)
            {
                int revision=Bag.Revision;
                Verify(MoveItem(from,to),"send equipment move");
                float until=Time.realtimeSinceStartup+5;
                while(waitingMove && Time.realtimeSinceStartup<until) yield return null;
                Verify(!waitingMove && Bag.Revision==revision+(accepted ? 1 : 0),"server validates equipment move");
            }
            const int belt=Inventory.Accessories;
            yield return Send(belt,FreePack+2,false);
            yield return Send(5,FreePack,true);
            yield return Send(belt,FreePack+2,false);
            Equip(6);
            yield return Send(6,FreePack+1,true);
            Verify(Equipped==-1,"moving a drawn pistol releases it");
            yield return Send(belt,FreePack+2,true);
            Verify(Bag.KeyCount==5,"network holster off");
            yield return Send(FreePack,5,false);
            yield return Send(FreePack+2,belt+4,true);
            yield return Send(FreePack,5,true);
            yield return Send(FreePack+1,6,true);
            Verify(Bag.KeyCount==7 && Bag[6].Kind==Item.OfficerFlintlock,"network holster on");
            Debug.Log("Network equipment passed");
        }

        static void CheckChestCatalog(Inventory stores)
        {
            // Start with an empty test chest. Use the same typed moves as a real transfer.
            for(int i=0;i<stores.Capacity;i++)
                if(!stores[i].Empty) Verify(Inventory.Move(stores,i,Inventory.Parcel(),0),"clear sample chest");
            int count=0, weapons=0;
            void Store(Stack item)
            {
                int slot=0;
                while(slot<stores.Capacity && (!stores[slot].Empty || !stores.Accepts(slot,item))) slot++;
                Verify(slot<stores.Capacity && Inventory.Move(Inventory.Parcel(item),0,stores,slot) &&
                    stores[slot].Kind==item.Kind && stores[slot].Style==item.Style,"store "+item.Name);
                if(Stack.IsWeapon(item.Kind))
                {
                    Verify(slot<stores.Armory,"weapon in armory");
                    weapons++;
                }
                count++;
            }
            var kinds=(Item[])System.Enum.GetValues(typeof(Item));
            foreach(Item kind in kinds) if(Stack.IsWeapon(kind)) Store(new Stack(kind));
            foreach(Item kind in kinds)
                if(kind!=Item.Empty && !Stack.IsWeapon(kind) && !new Stack(kind).Garment) Store(new Stack(kind));
            // Garments keep their issued cut. Some crews have no hat.
            for(byte style=1;style<WardrobeItems.Looks.Length;style++)
            {
                var outfit=Inventory.Recruit(style);
                for(int i=Inventory.Clothing;i<Inventory.Accessories;i++)
                    if(!outfit[i].Empty) Store(outfit[i]);
            }
            Verify(weapons==9 && stores.Used(0,stores.Armory)==17 && stores.Armory>=18,"all weapons, tools and slings");
            Verify(stores.Used(0,stores.Capacity)==count && stores.Loot>=count+10,"whole catalog plus ten spaces");
            Debug.Log($"PG-Test stored {count} items including {weapons} weapons with {stores.Loot} general spaces");
        }

        void CheckInventory()
        {
            CheckRepairStores();
            CheckEquipment();
            Verify(Bag.Capacity==Inventory.Personal && Chest.Armory==Inventory.JackalArms && Chest.Cannonballs==2 &&
                Chest.Loot==Inventory.BaseLoot && Chest.LootStart==Inventory.LinenSlot+1,"starter stores");
            // The classic patrol fixture alone only exercises the first three tiers.
            for(int tier=1;tier<=9;tier++)
            {
                var ship=Inventory.Ship(tier);
                Verify(ship.Armory==Inventory.JackalArms && ship.Cannonballs==2+tier &&
                    ship.Loot>=Inventory.BaseLoot,"stores on tier "+tier);
            }
            for(int i=0;i<Range.Stores.Length;i++)
            {
                var hold=Range.Stores[i];
                Verify(hold.Armory==Inventory.JackalArms && hold.Cannonballs==2+Range.Brigs[i].ShipTier &&
                    hold.Loot>=Inventory.BaseLoot,"patrol capacity");
                Verify(Inventory.Move(hold,0,hold,2) && Range.Stores[i^1][0].Kind==Item.Cutlass,"independent hulls");
                Inventory.Move(hold,2,hold,0);
            }
            var sample=Inventory.Ship(0);
            int ball=sample.Armory, loot=sample.LootStart, coin=loot+1;
            Verify(!Inventory.Move(sample,ball,sample,2) && !Inventory.Move(sample,0,sample,loot),"typed storage");
            Verify(Inventory.Move(sample,ball,sample,ball+1,true) && sample[ball+1].Count==1 && sample[ball].Count==29,"split");
            Verify(Inventory.Move(sample,ball+1,sample,ball) && sample[ball+1].Empty && sample[ball].Count==30,"merge");
            Verify(sample.ResizeLoot(Inventory.BaseLoot+Inventory.HoldBonus),"expand");
            int last=sample.Capacity-1;
            for(int i=loot+3;i<loot+Inventory.BaseLoot;i++)
                Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.Linen)),0,sample,i),"fill base hold");
            Verify(Inventory.Move(sample,coin,sample,last,true) && !sample.ResizeLoot(Inventory.BaseLoot) &&
                sample[last].Count==1,"reject overflow");
            Verify(Inventory.Move(sample,loot+3,sample,loot+4) && sample.ResizeLoot(Inventory.BaseLoot) &&
                sample[loot+3].Kind==Item.Coins,"compact from last slot");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=Inventory.Personal,To=FreePack}),"no chest from deck");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=5,To=int.MaxValue}),"reject invalid index");
            Verify(OpenInventory(false) && !MoveItem(Inventory.Personal,FreePack) && !MoveItem(Inventory.PackStart+1,3),"bag only and no loot in equipment");
            CloseInventory();
            Debug.Log("Inventory rules passed for all nine tiers, split, merge, shrink and restricted access");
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
            int wood=Inventory.Personal+Inventory.PlankSlot, spare=Inventory.Personal+Chest.Capacity-1;
            float limit=Time.realtimeSinceStartup+28;
            if(took)
            {
                yield return new WaitForSeconds(.6f);
                Verify(MoveItem(wood,FreePack),"take planks");
                while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
                Verify(Bag[FreePack].Count==20 && MoveItem(FreePack,spare,true),"leave a single plank in loot");
            }
            while((waitingMove || ShipPlanks!=1 || Chest[Chest.Capacity-1].Count!=1 || Hull.Leaks!=2) &&
                Time.realtimeSinceStartup<limit) yield return null;
            Verify(ShipPlanks==1 && Chest[Chest.Capacity-1].Kind==Item.Planks && Chest[Chest.Capacity-1].Count==1 &&
                Hull.Leaks==2,"shared spare in last slot and two holes");
            CloseInventory();
            mendForTest=true;
            while((ShipPlanks!=0 || Hull.Leaks!=1) && Time.realtimeSinceStartup<limit) yield return null;
            yield return new WaitForSeconds(Hull.PatchSeconds+.35f);
            Verify(Hull.Leaks==1 && Hull.Sections[5].Worker==0 && Chest.SupplyCount(Item.Planks)==0 &&
                ShipPlanks==0 && ShipLinen==20,"no free repair after the last plank");
            if(took)
            {
                Verify(OpenInventory(true) && Bag[FreePack].Count==19 && MoveItem(FreePack,wood),"restock from pack");
                while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
                CloseInventory();
            }
            while((Hull.Leaks>0 || Chest.SupplyCount(Item.Planks)!=18) && Time.realtimeSinceStartup<limit) yield return null;
            mendForTest=false;
            Verify(Hull.Leaks==0 && ShipPlanks==18 && Chest[Inventory.PlankSlot].Count==18 &&
                Chest.Revision==7 && ShipLinen==20,"restock and resume");
            Debug.Log("Network repair depletion and restock passed");
        }

        static void CheckItemIcons()
        {
            var icons=new System.Collections.Generic.HashSet<Texture2D>();
            void Check(Stack stack)
            {
                var icon=ItemArt.Icon(stack.Kind,stack.Style);
                Verify(icon!=null && icon.width==icon.height,"inventory icon "+stack.Name);
                icons.Add(icon);
            }
            foreach(Item kind in System.Enum.GetValues(typeof(Item)))
                if(kind!=Item.Empty && !new Stack(kind).Garment) Check(new Stack(kind));
            for(byte style=1;style<WardrobeItems.Looks.Length;style++)
            {
                var bag=Inventory.Recruit(style);
                for(int i=Inventory.Clothing;i<Inventory.Accessories;i++)
                    if(!bag[i].Empty) Check(bag[i]);
            }
            foreach(var kind in Garments)
                Verify(ItemArt.Icon(kind)==ItemArt.Icon(kind,1),"default garment "+kind);
            Verify(icons.Count==92,"distinct item icons "+icons.Count);
            Debug.Log("Inventory icons passed for all items and outfits");
        }

        IEnumerator InventoryTest()
        {
            float limit=Time.realtimeSinceStartup+35;
            if(!solo)
            {
                while((crew.Count<2 || Bag==null || !receivedChest) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(crew.Count==2 && OpenInventory(true),"both players below deck");
                // Race for the sole cutlass. Only the winner's private pack should change.
                Verify(MoveItem(Inventory.Personal,FreePack),"request cutlass");
                while((waitingMove || !Chest[0].Empty) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(!waitingMove && Chest[0].Empty && Bag[Inventory.PackStart].Kind==Item.Compass,"shared chest update");
                bool took=Bag[FreePack].Kind==Item.Cutlass;
                Debug.Log("Personal cutlass "+took);
                // Only the holder delays the return. The other client must observe it
                // before the next phase moves supplies and advances the chest revision.
                if(took)
                {
                    yield return new WaitForSeconds(1.6f);
                    Verify(MoveItem(FreePack,Inventory.Personal),"return cutlass");
                }
                while((waitingMove || Chest[0].Empty) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(Chest[0].Kind==Item.Cutlass && Bag[FreePack].Empty && Chest.Revision==2,"one shared return");
                yield return NetworkEquipment();
                yield return SharedRepairs(took);
                Debug.Log("Network inventory passed");
                yield return new WaitForSeconds(.5f);
                Application.Quit();
                yield break;
            }

            helmTest=true;
            yield return new WaitForSeconds(.7f);
            CheckInventory();
            void Click(int slot,int dragTo=-1,int button=0) =>
                Press(inventoryPanel.SlotOrigin(slot)+new Vector2(28,28),dragTo,button);
            void Page(int step) => Press(InventoryPanel.LootButton(step).center);
            void Press(Vector2 position,int dragTo=-1,int button=0)
            {
                var board=inventoryPanel.Board;
                var point=board.LocalToWorld(position);
                var picked=board.panel.Pick(point);
                Verify(picked==board,"inventory picks "+position);
                using var click=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=point,button=button});
                click.target=picked;
                picked.SendEvent(click);
                if(dragTo>=0) point=board.LocalToWorld(inventoryPanel.SlotOrigin(dragTo)+new Vector2(40,40));
                using var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,mousePosition=point,button=button});
                up.target=picked;
                picked.SendEvent(up);
            }
            RenderTexture target=null;
            if(view)
            {
                CheckItemIcons();
                target=new RenderTexture(1280,720,24);
                target.Create();
                inventorySettings.targetTexture=target;
                Verify(OpenInventory(false),"open bag");
                yield return RefitPlaytest.Capture(target,"Personal");
                Click(Inventory.Accessories,button:1);
                Verify(Bag.Holster==Inventory.Accessories,"quick unequip blocked");
                yield return RefitPlaytest.Capture(target,"HolsterBlocked");
                Click(5,button:1);
                Click(6,FreePack+1);
                Click(Inventory.Accessories,button:1);
                Verify(Bag.KeyCount==5 && Bag[FreePack+2].Kind==Item.PistolHolster,"put holster in pack");
                yield return RefitPlaytest.Capture(target,"WithoutHolster");
                Click(FreePack+2,Inventory.Personal-1);
                Click(FreePack,button:1);
                Click(FreePack+1);
                inventoryPanel.Number(6);
                Verify(Bag[5].Kind==Item.FineFlintlock && Bag[6].Kind==Item.OfficerFlintlock,"restore holstered pistols");
                Click(Inventory.Personal-1,Inventory.Accessories);
                Click(0,button:1);
                Verify(Bag[FreePack].Kind==Item.Spyglass && Bag[0].Empty,"stow spyglass");
                Click(Inventory.PackStart);
                inventoryPanel.Number(0);
                Verify(Bag[0].Kind==Item.Compass && Bag[Inventory.PackStart].Empty,"assign compass");
                inventoryPanel.Number(0);
                Verify(InHand==Item.Compass,"select gear");
                Click(0); Click(Inventory.PackStart);
                Verify(Equipped==-1 && Bag[Inventory.PackStart].Kind==Item.Compass,"unequip");
                Click(Inventory.PackStart,FreePack+1);
                Verify(Bag[FreePack+1].Kind==Item.Compass && Bag[Inventory.PackStart].Empty,"drag between pack slots");
                Click(FreePack+1,button:1);
                Verify(Bag[0].Kind==Item.Compass,"quick equip");
                Click(0,button:1);
                Verify(Bag[Inventory.PackStart].Kind==Item.Compass,"quick unequip");
                Click(FreePack,button:1);
                Verify(Bag[0].Kind==Item.Spyglass && Bag[FreePack].Empty,"restore spyglass");
                Click(Inventory.Accessories);
                yield return RefitPlaytest.Capture(target,"ItemSelected");
                CloseInventory();
                Equip(1);
                // Replace the previous inventory image under the transparent quick bar.
                yield return null;
                eyes.targetTexture=target;
                eyes.Render();
                eyes.targetTexture=null;
                yield return RefitPlaytest.Capture(target,"QuickKeys");
                Verify(LanternLit,"lantern on");
                Equip(1);
                yield return null;
                Verify(!LanternLit,"lantern off");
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
            if(view)
            {
                yield return RefitPlaytest.Capture(target,"Inventory");
                int lastArm=Inventory.Personal+Chest.Armory-1;
                Click(Inventory.Personal,lastArm);
                Verify(Chest[0].Empty && Chest[Chest.Armory-1].Kind==Item.Cutlass,"drag to end of second armory row");
                Click(lastArm,Inventory.Personal);
                Verify(Chest[0].Kind==Item.Cutlass && Chest[Chest.Armory-1].Empty,"restore first weapon");
                int firstSlot=Inventory.Personal+Chest.LootStart, lastSlot=Inventory.Personal+Chest.Capacity-1;
                Click(firstSlot);
                Page(-1); // Disabled arrows leave the selected stack alone.
                Page(1);
                Page(1);
                Click(lastSlot);
                Verify(Chest[Chest.LootStart].Empty && Chest[Chest.Capacity-1].Kind==Item.Silk,"move to last page");
                yield return RefitPlaytest.Capture(target,"InventoryLast");
                Click(lastSlot);
                Page(-1);
                Click(firstSlot);
                Verify(Chest[Chest.LootStart].Kind==Item.Silk && Chest[Chest.Capacity-1].Empty,"move back to first page");
                Verify(MoveItem(Inventory.Personal+4,FreePack),"take fine musket");
                CloseInventory();
                Verify(OpenInventory(false),"open personal equipment");
                yield return new WaitForEndOfFrame();
                Click(FreePack,button:1);
                Verify(Bag[Inventory.Rifle].Kind==Item.FineMusket && Bag[FreePack].Kind==Item.Musket,
                    $"quick equip replaces the only rifle: {Bag[Inventory.Rifle].Kind} / {Bag[FreePack].Kind}");
                Click(FreePack,button:1);
                CloseInventory();
                Verify(OpenInventory(true) && MoveItem(FreePack,Inventory.Personal+4),"restore musket to shared chest");
            }
            int ball=Inventory.Personal+Chest.Armory, coin=Inventory.Personal+Chest.LootStart+1;
            int blade=Inventory.Personal+1;
            Verify(MoveItem(blade,Inventory.Melee) && !MoveItem(ball,blade) && MoveItem(ball,FreePack,true),"take gear and one ball");
            Verify(Chest[Chest.Armory].Count==29 && Bag[FreePack].Count==1 && MoveItem(FreePack,ball),"return ammunition");
            Verify(!ApplyMove(LocalId,new MoveRequest{From=blade,To=Inventory.Melee,PersonalRevision=Bag.Revision,ChestRevision=0}),
                "reject stale manifest");
            Verify(MoveItem(blade,Inventory.Melee) && MoveItem(Inventory.PackStart,0),"restore cutlass and swap tools");
            for(int i=0;i<7;i++) { Equip(i); Verify(Equipped==i,"seven working keys"); }
            CloseInventory();
            var plan=new Refit();
            plan.Fit(Berth.LowerDeck,Part.Hold);
            const int expanded=Inventory.BaseLoot+Inventory.HoldBonus;
            Verify(TryRefit(plan) && Chest.Loot==expanded && Chest.Capacity==Inventory.LinenSlot+1+expanded,"cargo hold bonus");
            Verify(OpenInventory(true),"reopen chest");
            int last=Inventory.Personal+Chest.Capacity-1;
            for(int i=Chest.LootStart+3;i<Chest.Capacity;i++)
                Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.Linen)),0,Chest,i),"fill expanded hold");
            Verify(Chest.Used(Chest.LootStart,Chest.Loot)==expanded,"full expanded chest");
            if(view)
            {
                var small=new RenderTexture(960,540,24);
                small.Create();
                inventorySettings.targetTexture=small;
                inventoryPanel.Refresh();
                yield return RefitPlaytest.Capture(small,"CargoSmall");
                Page(1);
                yield return RefitPlaytest.Capture(small,"CargoSmallLast");
                Click(last,button:1);
                Verify(Chest[Chest.Capacity-1].Empty && Bag[FreePack].Kind==Item.Linen,"take from final fitted slot");
                Click(FreePack);
                Click(last);
                Verify(Bag[FreePack].Empty && Chest[Chest.Capacity-1].Kind==Item.Linen,"return to final fitted slot");
                Page(-1);
            }
            for(int i=0;i<Inventory.HoldBonus;i++) Verify(MoveItem(last-i,coin+2),"merge overflow");
            if(view)
            {
                var small=inventorySettings.targetTexture;
                int wood=Inventory.Personal+Inventory.PlankSlot;
                Verify(MoveItem(wood,FreePack) && MoveItem(FreePack,last,true) && MoveItem(wood+1,FreePack+1),"empty supply slots");
                yield return RefitPlaytest.Capture(small,"Restock");
                Click(FreePack,button:1);
                Click(FreePack+1,wood+1);
                Verify(Chest[Inventory.PlankSlot].Count==19 && Chest[Inventory.LinenSlot].Count==20 &&
                    MoveItem(last,wood),"quick stow before merging spares and drag to restock");
                inventorySettings.targetTexture=null;
                small.Release(); Destroy(small);
                target.Release(); Destroy(target);
            }
            Verify(MoveItem(coin,last,true),"use last slot");
            CloseInventory();
            plan.Revert();
            Verify(!TryRefit(plan) && Chest.Loot==expanded && Chest[Chest.Capacity-1].Count==1,"no lost cargo");
            Verify(OpenInventory(true) && MoveItem(last,coin),"clear overflow");
            CloseInventory();
            Verify(TryRefit(plan) && Chest.Loot==Inventory.BaseLoot,"remove hold");
            CheckChestCatalog(Chest);
            if(view)
            {
                var catalog=new RenderTexture(1920,1080,24);
                catalog.Create();
                inventorySettings.targetTexture=catalog;
                Verify(OpenInventory(true),"inspect all issued items in one chest");
                yield return RefitPlaytest.Capture(catalog,"Catalog");
                Page(1);
                yield return RefitPlaytest.Capture(catalog,"CatalogLast");
                CloseInventory();
                inventorySettings.targetTexture=null;
                catalog.Release(); Destroy(catalog);
            }
            Leave();
            Verify(Chest[0].Kind==Item.Cutlass && !InventoryOpen && Equipped==-1,"voyage reset");
            Debug.Log("Inventory test passed");
            Application.Quit();
        }
    }
}
