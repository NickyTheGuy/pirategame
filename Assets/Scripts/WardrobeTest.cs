using System.Collections;
using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void StageWardrobe(ulong id)
        {
            if(Hands.Roster.Count!=0) return;
            foreach(int role in new[]{1,3})
            {
                int face=role==1 ? 1 : 7;
                for(int i=0;i<60 && Hands.Offers[role].Appearance!=face;i++) Hands.Refresh();
                Verify(Hands.Offers[role].Appearance==face && Hands.Apply(CrewAction.Hire,Hands.Offers[role].Id,id),"hire both wardrobe fits");
            }
            Watch.Sync(Hands,Battery,Hull);
        }

        IEnumerator WardrobeTest()
        {
            helmTest=true;
            float deadline=Time.realtimeSinceStartup+65;
            while((!CrewReady || Bag==null || Hands.Roster.Count!=2 || !solo && crew.Count<2)
                && Time.realtimeSinceStartup<deadline) yield return null;
            Verify(Bag!=null && Hands.Roster.Count==2 && (solo || crew.Count==2),"wardrobe network startup");
            yield return new WaitForSecondsRealtime(1);
            var gunner=Hands.Roster[0];var physician=Hands.Roster[1];
            bool owner=Owns(gunner);
            var player=crew[gunner.Owner];
            foreach(var h in Hands.Roster)
            {
                Verify(h.Outfit==15 && h.Attire!=0 && !h.NeedsUnloading,"new hire dressed");
                if(owner) Verify(h.Bag[Inventory.Melee].Kind==Item.Cutlass &&
                    h.Bag[Inventory.Pistol].Kind==Item.Flintlock && !h.Bag[Inventory.Pistol].Spent,"issue charged service weapons");
                else Verify(h.PrivateBag && h.Bag.Used(0,Inventory.Personal)==0,"private hire contents");
            }
            Verify(physician.Face==4 && gunner.Face==1,"both hire identities");
            var original=new[]{owner ? Bag.Attire : player.Attire,gunner.Attire,physician.Attire};
            var events=new List<(int from,int to)>();
            int personal=Inventory.Personal;
            IEnumerator Exchange(int a,int b)
            {
                Verify(MoveItem(a,b),"request move "+a+" to "+b);
                while(waitingMove && Time.realtimeSinceStartup<deadline) yield return null;
                Verify(!waitingMove,"move acknowledgement");
            }
            PirateModel Model(int i)=>i==0 ? player.Figure.Rig : displayHands.Body(i-1);
            void Picture(int i,string label)
            {
                if(!view || owner && i==0) return;
                var model=Model(i);
                var centre=model.Root.position+Vector3.up*.86f;
                var offset=i==0 ? model.Root.forward*2.04f+model.Root.right*.42f+Vector3.up*.18f :
                    new Vector3(i==1 ? 1.44f : -1.44f,.56f,1.54f);
                CrewPlaytest.Picture(view,"Wardrobe"+label+i,centre+offset,centre,1600);
            }
            if(owner)
            {
                Verify(OpenInventory(false,true),"open owned inventory");
                SelectHire(gunner);
                if(view)
                {
                    var canvas=new RenderTexture(1920,1080,24);
                    canvas.Create();
                    inventorySettings.targetTexture=canvas;
                    yield return RefitPlaytest.Capture(canvas,"IssuedKit");
                    SelectHire(physician);
                    yield return RefitPlaytest.Capture(canvas,"PhysicianKit");
                    SelectHire(gunner);
                    inventorySettings.targetTexture=null;
                    canvas.Release();Destroy(canvas);
                }
                // Empty the loaded carrier before taking it off. Keep the pistols in the hire's pack.
                for(int i=0;i<2;i++) events.Add((Inventory.BaseKeys+i,personal+Inventory.PackStart+i));
                events.Add((Inventory.Accessories,personal+Inventory.PackStart+2));
                // Make room for all eight worn pieces while inspecting the base outfit.
                events.Add((Inventory.HammerSlot,personal+Inventory.PackStart+3));
                int empty=Inventory.HammerSlot;
                for(int i=Inventory.Clothing;i<Inventory.Personal;i++)
                    if(i!=Inventory.Accessories && !Bag[i].Empty) events.Add((i,empty++));
                yield return new WaitForSecondsRealtime(1);
                foreach(var move in events) yield return Exchange(move.from,move.to);
                Verify(Bag.Attire==0&&Bag.Stowed()==0,"player stripped to linen");
                yield return new WaitForSecondsRealtime(1.3f);
                for(int i=events.Count-1;i>=0;i--) yield return Exchange(events[i].to,events[i].from);
                Verify(Bag.Attire==original[0] && gunner.Attire==original[1],"restore initial loadout");
            }
            else
            {
                Picture(0,"Issued");
                while(player.Attire!=0 && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(.25f);
                Verify(player.Attire==0 && player.Strap==0,"remote wearables cleared");
                if(view)
                {
                    VerifyBase(Model(0).Wardrobe,WardrobeItems.PlayerFace(gunner.Owner));
                    Verify(Model(0).WornStrap==0,"remote harness removed");
                }
                Picture(0,"Linen");
                while((player.Attire!=original[0] || player.Strap==0 || gunner.Attire!=original[1])
                    && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(.15f);
                Verify(player.Attire==original[0] && player.Strap!=0,"remote equipment restored");
                if(view) Verify(Model(0).Wardrobe.Parts["Emerald-Signet"].enabled &&
                    Model(0).Wardrobe.Parts["Captains-Coat"].enabled,"player coat and signet rendered");
                Picture(0,"Restored");
            }
            for(int i=1;i<3;i++)
            {
                var h=Hands.Roster[i-1];Picture(i,"Issued");
                if(owner)
                {
                    SelectHire(h);events.Clear();
                    for(int slot=Inventory.Clothing,j=0;slot<Inventory.Personal;slot++)
                        if(!h.Bag[slot].Empty) events.Add((personal+slot,personal+Inventory.PackStart+j++));
                    foreach(var move in events) yield return Exchange(move.from,move.to);
                }
                while(h.Attire!=0 && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(.32f);
                Verify(h.Attire==0 && h.Outfit==0 && h.NeedsUnloading,"public hire emptied");
                if(view) VerifyBase(Model(i).Wardrobe,h.Face);
                Picture(i,"Linen");
                if(owner)
                {
                    yield return new WaitForSecondsRealtime(.9f);
                    for(int j=events.Count-1;j>=0;j--) yield return Exchange(events[j].to,events[j].from);
                }
                while(h.Attire!=original[i] && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(.32f);
                Verify(h.Attire==original[i] && h.Outfit==15,"public hire restoration");
                if(view)
                {
                    var rig=Model(i).Wardrobe;
                    Verify(rig.Parts[i==1?"Leather-Eyepatch":"Reading-Spectacles"].enabled &&
                        rig.Parts[i==1?"Yellow-Headcloth":"Surgeons-Tricorn"].enabled && !rig.Parts["Underlayer"].enabled,"restored visible hire equipment");
                }
                Picture(i,"Restored");
            }
            if(owner) CloseInventory();
            Debug.Log("PG-Test Wardrobe passed. Owner "+owner+" graphics "+(bool)view+" with service gear, clothing, accessories and both bases");
            yield return new WaitForSecondsRealtime(owner?1.8f:.15f);
            Application.Quit();
        }
    }
}
