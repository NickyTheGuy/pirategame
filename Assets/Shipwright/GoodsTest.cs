using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckGoods()
        {
            Verify(TradeGoods.CropRank(Item.Cocoa)>TradeGoods.CropRank(Item.Tobacco) &&
                TradeGoods.CropRank(Item.Tobacco)>TradeGoods.CropRank(Item.Sugar),"crop order");
            var items=new[] {
                new[] {Item.RumBottle}, new[] {Item.Planks,Item.Linen},
                new[] {Item.Cannonball,Item.MusketAmmo,Item.PistolAmmo},
                new[] {Item.Cocoa,Item.Tobacco,Item.Sugar},
                new[] {Item.Coins,Item.Ruby,Item.Emerald,Item.Sapphire}
            };
            for(int i=0;i<items.Length;i++)
            {
                int low=int.MaxValue,high=0;
                for(int ship=0;ship<PatrolBrig.Count;ship++)
                {
                    var batch=TradeGoods.Load((Freight)i,ship,2,i);
                    var again=TradeGoods.Load((Freight)i,ship,2,i);
                    Verify(batch.Used(0,batch.Capacity)==items[i].Length,"parcel variety");
                    int sum=0;
                    for(int j=0;j<items[i].Length;j++)
                    {
                        var stack=batch[j];
                        Verify(stack.Kind==items[i][j] && stack.Count>0 && stack.Count<=stack.Limit &&
                            stack.Count==again[j].Count,"stable ship lot "+stack.Kind);
                        sum+=stack.Count;
                    }
                    low=Mathf.Min(low,sum);
                    high=Mathf.Max(high,sum);
                }
                Verify(low<high,"loads differ across ships");
            }
            var stuffed=Inventory.Sailor();
            var money=Inventory.Parcel(new Stack(Item.Coins,20));
            Verify(stuffed.TakeFrom(money,0,false) && stuffed[Inventory.PackStart+1].Count==20 && stuffed[FreePack].Count==4,
                "merge first, then fill an empty space");
            for(int i=FreePack+1;i<Inventory.Clothing;i++)
                Verify(stuffed.TakeFrom(Inventory.Parcel(new Stack(Item.Linen,20)),0,false),"fill pack");
            money=Inventory.Parcel(new Stack(Item.Coins,20));
            Verify(stuffed.TakeFrom(money,0,false) && stuffed[FreePack].Count==20 && money[0].Count==4 &&
                !stuffed.TakeFrom(money,0,true) && money[0].Count==4,"partial and full pack");
        }

        IEnumerator GoodsTrial()
        {
            bool salvage=HasFlag("-salvageTest") || HasFlag("-salvageDrill");
            bool test=HasFlag("-goodsTest") || HasFlag("-salvageTest");
            if(test) helmTest=true;
            yield return new WaitForSeconds(.7f);
            cargo.Board(0,1);
            if(test)
            {
                var sealedBox=cargo.Items[0];
                Verify(!cargo.Withdraw(sealedBox.Data.Id,sealedBox.Data.Revision,0,Bag,
                    new Vector3(0,DeckLayout.Hold,PrizeCargo.Rack.z),false),"cannot withdraw from the enemy hold");
            }
            foreach(var box in cargo.Items)
            {
                Verify(cargo.Take(box,LocalId),"pick up test lot");
                cargo.Stow(box);
            }
            crew[LocalId].Pose.Feet=new Vector3(-.25f,DeckLayout.Hold,PrizeCargo.Rack.z);
            command.Yaw=90;
            pitch=34;
            if(salvage)
            {
                cargo.Board(1,1);
                for(int i=PrizeCargo.Shelves;i<PrizeCargo.Capacity;i++)
                {
                    var box=cargo.Items[i];
                    Verify(cargo.Take(box,LocalId),"reserve deck cargo");
                    cargo.Stow(box);
                }
                cargo.Release();
                HirePorters();
                if(test) yield return SalvageTrial();
                yield break;
            }
            if(!test) yield break;
            CheckGoods();
            var finish=Resources.Load<Material>("Goods/Merchant");
            Verify(finish && finish.shader.isSupported && finish.passCount==2,"goods inspection shader");
            yield return new WaitForSeconds(.5f);
            view.Capture("GoodsRack");
            var target=new RenderTexture(1440,810,24);
            target.Create();
            inventorySettings.targetTexture=target;
            var board=inventoryPanel.Board;
            void Click(Vector2 position,int button=0,bool turn=false)
            {
                var point=board.LocalToWorld(position);
                Verify(board.panel.Pick(point)==board,"pick goods "+position);
                using var down=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=point,button=button});
                down.target=board;
                board.SendEvent(down);
                if(turn)
                {
                    point=board.LocalToWorld(position+new Vector2(152,0));
                    using var move=PointerMoveEvent.GetPooled(new Event{type=EventType.MouseDrag,mousePosition=point,button=0});
                    move.target=board;
                    board.SendEvent(move);
                }
                using var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,mousePosition=point,button=button});
                up.target=board;
                board.SendEvent(up);
            }
            for(int i=0;i<5;i++)
            {
                var box=cargo.Items[i];
                crew[LocalId].Pose.Feet=new Vector3(-.28f,DeckLayout.Hold,box.Data.Feet.z);
                LookAtCargo(box);
                Verify(UseCargo() && OpenCargo==box,"open shelf "+i);
                yield return new WaitForSeconds(.25f);
                int revision=box.Data.Revision;
                Verify(!cargo.Withdraw(box.Data.Id,revision,0,Bag,Vector3.zero,false) &&
                    !cargo.Withdraw(box.Data.Id,revision,16,Bag,LocalFeet,false) &&
                    !MoveItem(Inventory.PackStart+1,0),"out of reach, invalid slot and no returns");
                for(int j=0;j<Inventory.ParcelSlots;j++)
                {
                    var stack=box.Contents[j];
                    if(stack.Empty) continue;
                    Click(InventoryPanel.PrizeSlot(j)+Vector2.one*40);
                    Verify(TradeGoods.HasModel(stack.Kind) && ItemArt.Icon(stack.Kind),"icon "+stack.Kind);
                    yield return RefitPlaytest.Capture(target,"Goods"+stack.Kind);
                }
                Click(InventoryPanel.PrizeSlot(0)+Vector2.one*40);
                if(i==0)
                {
                    Click(new Vector2(155,300),0,true);
                    yield return RefitPlaytest.Capture(target,"GoodsTurn");
                    int bottles=box.Contents[0].Count;
                    Click(new Vector2(666,536));
                    Verify(Bag[FreePack].Kind==Item.RumBottle && Bag[FreePack].Count==1 && box.Contents[0].Count==bottles-1 &&
                        !cargo.Withdraw(box.Data.Id,revision,0,Bag,LocalFeet,false),"take one and reject stale revision");
                    Click(new Vector2(854,536));
                    Verify(box.Contents[0].Empty && Bag[FreePack].Count==bottles,"take remaining bottles");
                    CloseInventory();
                    LookAtCargo(box);
                    Verify(UseCargo() && OpenCargo==box && box.Contents[0].Empty,"empty on reopen");
                    yield return RefitPlaytest.Capture(target,"GoodsEmpty");
                }
                else if(i<4)
                {
                    for(int j=0;j<Inventory.ParcelSlots;j++)
                        if(!box.Contents[j].Empty) Click(InventoryPanel.PrizeSlot(j)+Vector2.one*40,1);
                }
                else
                {
                    var small=new RenderTexture(960,540,24);
                    small.Create();
                    inventorySettings.targetTexture=small;
                    Verify(TakeGood(0) && Bag[Inventory.PackStart+1].Count>4,"merge chest coins");
                    Verify(!TakeGood(1) && !box.Contents[1].Empty,"no room for ruby");
                    yield return RefitPlaytest.Capture(small,"GoodsFull");
                    CloseInventory();
                    crew[LocalId].Pose.Feet=ChestTestPosition;
                    Verify(OpenInventory(true) && MoveItem(FreePack,Inventory.Personal+Chest.Capacity-1) &&
                        Chest[Chest.Capacity-1].Kind==Item.RumBottle,"free a space at the sea chest");
                    CloseInventory();
                    crew[LocalId].Pose.Feet=new Vector3(-.28f,DeckLayout.Hold,box.Data.Feet.z);
                    LookAtCargo(box);
                    Verify(UseCargo() && OpenCargo==box && TakeGood(1) && Bag[FreePack].Kind==Item.Ruby &&
                        box.Contents[1].Empty && box.Contents[0].Empty,"return and take rubies");
                    inventorySettings.targetTexture=null;
                    Destroy(small);
                }
                CloseInventory();
            }
            Destroy(target);
            Debug.Log("Goods test passed");
            Application.Quit();
        }
    }
}
