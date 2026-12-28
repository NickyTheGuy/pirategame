using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static bool ClothingTrial => HasFlag("-clothingDrill") || HasFlag("-clothingTest");
        static readonly Item[] Garments={Item.Hat,Item.Shirt,Item.Pants,Item.Shoes};

        void StageClothing(ulong id)
        {
            var sailor=crew[id];
            if(HasFlag("-clothingTest")) EmptyTrialClothes(sailor.Bag);
            sailor.Pose.Feet=ChestTestPosition;
            if(solo)
            {
                var gaze=chestBounds.center-(LocalFeet+Vector3.up*EyeHeight);
                command.Yaw=Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg;
                pitch=-Mathf.Asin(gaze.normalized.y)*Mathf.Rad2Deg;
            }
            for(int i=0;i<Garments.Length;i++)
                Inventory.Move(Inventory.Parcel(new Stack(Garments[i])),0,sailor.Bag,FreePack+i);
            if(Hands.Roster.Count!=0) return;
            for(int i=0;i<Crew.Capacity;i++)
            {
                Hands.Apply(CrewAction.Hire,Hands.Offers[i].Id,id);
                if(HasFlag("-clothingTest")) Hands.Roster[i].Bag=Inventory.Hire();
                for(int j=0;j<Garments.Length;j++)
                    Inventory.Move(Inventory.Parcel(new Stack(Garments[j])),0,Chest,Chest.LootStart+3+i*Garments.Length+j);
            }
            Watch.Sync(Hands,Battery,Hull);
        }

        // The original four-slot drag drill deliberately begins with empty clothing cells.
        static void EmptyTrialClothes(Inventory bag)
        {
            for(int i=Inventory.Clothing;i<Inventory.Personal;i++)
                if(!bag[i].Empty && bag[i].PistolSlots==0)
                    Verify(Inventory.Move(bag,i,Inventory.Hire(),Inventory.PackStart),"stage sample outfit");
        }

        static void CheckModularBinding()
        {
            var test=new GameObject("PG-Test wardrobe");
            try
            {
                var model=new PirateModel(PirateModel.Player,test.transform);
                var kit=model.Wardrobe;
                for(int f=0;f<8;f++)
                {
                    for(byte style=1;style<=9;style++)
                    {
                        var bag=Inventory.Recruit(style);
                        kit.Wear(bag.Attire,f);
                        Verify(!kit.Parts["Underlayer"].enabled && !kit.Parts["BaseTop"].enabled &&
                            kit.Parts[kit.Clothes.Character.hair].enabled,"issued outfit "+style);
                        foreach(var accessory in WardrobeItems.Extras(style))
                            Verify(kit.Parts[WardrobeItems.Piece(accessory)].enabled,"issue "+accessory);
                        kit.Wear(0,f);
                        VerifyBase(kit,f);
                    }
                }
                var gunner=Inventory.Recruit(4);
                var medic=Inventory.Recruit(9);
                int top=Inventory.Clothing+1;
                Verify(Inventory.Move(gunner,top,medic,top) && medic[top].Style==4 && gunner[top].Style==9,
                    "trade differently tailored tops");
                kit.Wear(medic.Attire,4);
                Verify(kit.Parts["Gunners-Jerkin"].enabled && kit.Parts["Surgeons-Tricorn"].enabled
                    && kit.Parts["Reading-Spectacles"].enabled,"mixed garments retain their style");
                Verify(!Inventory.Move(gunner,Inventory.Accessories,medic,Inventory.Accessories+3),
                    "reject an eyepatch over spectacles");
                Debug.Log("Modular binding passed on all eight identities, nine outfits and mixed gear");
            }
            finally { Destroy(test); }
        }

        static void VerifyBase(JackalRig rig,int face)
        {
            var id=rig.Clothes.Library.identities[face];
            Verify(rig.Clothes.Character==id && rig.Parts[id.hair].enabled &&
                (string.IsNullOrEmpty(id.beard) || rig.Parts[id.beard].enabled) &&
                rig.Parts["Underlayer"].enabled && rig.Parts["BaseTop"].enabled==id.female &&
                !rig.Clothes.Worn.ContainsKey("Hat") && !rig.Clothes.Worn.ContainsKey("Shirt"),"hair, beard and linen "+id.id);
        }

        IEnumerator ClothingTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+28;
            while((!CrewReady || Bag==null || Hands.Roster.Count!=2 ||
                !solo && (crew.Count!=2 || !receivedChest)) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(CrewReady && Bag!=null && Hands.Roster.Count==2,"clothing test start");
            yield return new WaitForSeconds(.65f);
            if(!solo)
            {
                yield return SharedClothing();
                yield break;
            }
            CheckModularBinding();
            Verify(FocusedChest && OpenInventory(true),"clothing drill starts at sea chest");
            var target=new RenderTexture(1920,1080,24);
            target.Create();
            inventorySettings.targetTexture=target;
            yield return RefitPlaytest.Capture(target,"ClothingChest");
            void Drag(Vector2 start,Vector2 end)
            {
                var board=inventoryPanel.Board;
                var p=board.LocalToWorld(start);
                Verify(board.panel.Pick(p)==board,"clothing panel picks "+start);
                using var down=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=p,button=0});
                down.target=board; board.SendEvent(down);
                using var move=PointerMoveEvent.GetPooled(new Event{type=EventType.MouseDrag,mousePosition=board.LocalToWorld(end),button=0});
                move.target=board; board.SendEvent(move);
                using var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,mousePosition=board.LocalToWorld(end),button=0});
                up.target=board; board.SendEvent(up);
            }
            void Move(int a,int b) => Drag(inventoryPanel.SlotOrigin(a)+Vector2.one*24,inventoryPanel.SlotOrigin(b)+Vector2.one*24);
            int clothes=Inventory.Clothing,hire=Inventory.Personal+clothes;
            for(int i=0;i<4;i++) Move(FreePack+i,clothes+i);
            Verify(Bag.Outfit==15,"wear the four trial pieces");
            for(int i=0;i<4;i++) Move(Inventory.Personal+Chest.LootStart+3+i,FreePack+i);
            Verify(Bag[FreePack].Kind==Item.Hat && Bag[FreePack+3].Kind==Item.Shoes,"take second outfit");
            CloseInventory();
            Verify(OpenInventory(false),"inspect equipped player");
            yield return RefitPlaytest.Capture(target,"Dressed");
            Drag(new Vector2(37,268),new Vector2(253,268));
            yield return RefitPlaytest.Capture(target,"Turned");
            ToggleCrewInventory();
            Verify(ManagingCrew && ManagedHire==Hands.Roster[0],"crew management");
            yield return RefitPlaytest.Capture(target,"CrewBefore");
            var first=ManagedHire;
            Move(FreePack,hire+1);
            Verify(first.Bag.Outfit==0,"refuse a hat on shirt slot");
            Move(FreePack,FreePack); // Clear the rejected selection.
            for(int i=0;i<4;i++)
            {
                Move(FreePack+i,hire+i);
                Verify(first.Bag.Outfit==(1<<(i+1))-1,"dress hire "+i);
            }
            Verify(!Hands.Dismiss(first),"protect stored gear");
            Move(Inventory.PackStart+1,Inventory.Personal+FreePack);
            Verify(first.Bag[FreePack].Count==4 && Bag[Inventory.PackStart+1].Empty,"give coins");
            yield return RefitPlaytest.Capture(target,"CrewDressed");
            Move(Inventory.Personal+FreePack,Inventory.PackStart+1);
            Move(Inventory.Rifle,Inventory.Personal+Inventory.Rifle);
            Verify(Bag[Inventory.Rifle].Empty && first.Bag[Inventory.Rifle].Kind==Item.Musket,"give fitted musket");
            Move(Inventory.Personal+Inventory.Rifle,Inventory.Rifle);
            Move(hire,FreePack);
            Move(hire+1,FreePack+1);
            Drag(new Vector2(565,38),new Vector2(565,38));
            Verify(ManagedHire==Hands.Roster[1] && ManagedHire.Bag.Outfit==0,"select second hire");
            Move(FreePack,hire);
            Move(FreePack+1,hire+1);
            Verify(ManagedHire.Outfit==3 && first.Outfit==12,"independent looks");
            var small=new RenderTexture(960,540,24);
            small.Create();
            inventorySettings.targetTexture=small;
            yield return RefitPlaytest.Capture(small,"CrewSmall");
            ToggleCrewInventory();
            Verify(!InventoryOpen && !ManagingCrew,"close crew inventory");
            inventorySettings.targetTexture=null;
            small.Release(); Destroy(small);
            target.Release(); Destroy(target);
            yield return new WaitForSeconds(.5f);
            Verify(displayHands.Body(0).Worn==12 && displayHands.Body(1).Worn==3,"visible gear on deck");
            var model=displayHands.Body(1);
            var centre=model.Root.position+Vector3.up*.89f;
            CrewPlaytest.Picture(view,"CrewOnDeck",centre+model.Root.forward*2.25f+Vector3.up*.18f,centre,1920);
            Verify(OpenInventory(false,true) && ManagedHire==first && ManagedHire.Outfit==12,"reopen with saved clothes");
            for(int i=2;i<4;i++) Verify(MoveItem(hire+i,FreePack+i),"empty hire before dismissal");
            CloseInventory();
            GiveOrder(CrewAction.Release,first.Id);
            Verify(Hands.Roster.Count==1 && Hands.Roster[0].Outfit==3,"retained hire after list shifts");
            GiveOrder(CrewAction.Hire,Hands.Offers[3].Id);
            Verify(Hands.Roster.Count==2 && Hands.Roster[1].Owner==LocalId &&
                Hands.Roster[1].Bag[Inventory.Melee].Kind==Item.Cutlass && Hands.Roster[1].Bag[Inventory.Pistol].Kind==Item.Flintlock,"replacement hired with sidearms");
            Leave();
            Verify(!ManagingCrew && ManagedHire==null && Hands.Roster.Count==0,"clear wardrobe on leave");
            Debug.Log("Clothing test passed");
            Application.Quit();
        }

        IEnumerator SharedClothing()
        {
            var hire=Hands.Roster[0];
            bool owner=Owns(hire);
            Verify(OpenInventory(false,true) && (ManagedHire==hire)==owner,"owner access only");
            float limit=Time.realtimeSinceStartup+18;
            var req=new MoveRequest {Recruit=hire.Id,HireRevision=hire.Bag.Revision,
                PersonalRevision=Bag.Revision,From=FreePack,To=Inventory.Personal+Inventory.Clothing};
            if(owner) yield return new WaitForSeconds(1);
            Verify(SubmitMove(req),"submit crew move");
            while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
            Verify(!waitingMove && Bag[FreePack].Empty==owner,"only hiring player can transfer");
            if(owner)
            {
                req.PersonalRevision=Bag.Revision;
                req.From++; req.To++;
                Verify(SubmitMove(req),"send stale hire revision");
                while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
                Verify(!waitingMove && Bag[FreePack+1].Kind==Item.Shirt && hire.Outfit==1,"blocked stale update");
                Verify(MoveItem(FreePack+1,Inventory.Clothing+1),"wear own shirt");
            }
            while((waitingMove || hire.Outfit!=1) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(hire.Outfit==1 && hire.Bag[Inventory.Clothing].Empty!=owner,"shared look and private inventory");
            yield return new WaitForSeconds(.7f);
            if(!owner)
            {
                Verify(crew[hire.Owner].Outfit==2,"public player outfit");
                if(view) Verify(crew[hire.Owner].Figure.Rig.Worn==2,"remote player wears shirt");
            }
            if(view) Verify(displayHands.Body(0).Worn==1,"hired model wears hat");
            if(owner) yield return new WaitForSeconds(.7f);
            Debug.Log("Network clothing passed, owner "+owner);
            if(!owner)
            {
                while(crew.Count>1 && Time.realtimeSinceStartup<limit) yield return null;
                yield return new WaitForSeconds(1.3f);
                Verify(crew.Count==1 && hire.Owner==ulong.MaxValue && hire.Outfit==1 && !Owns(hire),"owner left, outfit locked");
                Debug.Log("Disconnected hire lock passed");
            }
            Application.Quit();
        }
    }
}
