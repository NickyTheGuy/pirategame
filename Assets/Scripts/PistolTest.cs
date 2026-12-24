using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool testSight;

        IEnumerator PistolTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+55;
            while((Bag==null || !crew.ContainsKey(LocalId) || (!solo && crew.Count<2)) &&
                  Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && (solo || crew.Count>=2),"pistol crew joined");
            var me=crew[LocalId];
            var set=new[]{Item.Flintlock,Item.FineFlintlock,Item.OfficerFlintlock};
            yield return new WaitForSeconds(.8f);
            for(int i=0;i<3;i++)
                Verify(Bag[i+2].Kind==set[i] && !Bag[i+2].Spent,"fresh key "+(i+3));
            if(solo)
            {
                var origin=me.Pose.Feet+Vector3.up*EyeHeight;
                var metal=Range.TraceFirearm(origin,(GunBattery.Pivot(0)-origin).normalized,AuthorityFrame,Battery);
                var water=Range.TraceFirearm(origin,new Vector3(-1,-.26f,0).normalized,AuthorityFrame,Battery);
                var wood=Range.TraceFirearm(origin,Vector3.down,AuthorityFrame,Battery);
                Debug.Log($"Pistol surfaces {metal.Surface} {water.Surface} {wood.Surface}");
                Verify(metal.Surface==PistolSurface.Metal && water.Surface==PistolSurface.Water &&
                    wood.Surface==PistolSurface.Wood,"pistol impacts");
                Verify(!ApplyFirearm(LocalId,new FirearmInput{Action=FirearmAction.Fire,Slot=2,Direction=Vector3.forward}),"holstered");
                Verify(!ApplyFirearm(LocalId,new FirearmInput{Action=FirearmAction.Select,Slot=5}),"pack key");
            }
            for(int key=2;key<=4;key++)
            {
                pitch=key==2?12:5;
                command.Yaw=key==2?270:8;
                Equip(key);
                yield return new WaitForSeconds(.55f);
                Verify(InHand==set[key-2] && (!view || me.Display.Visible && me.Display.Shown==InHand),"draw "+key);
                if(view && solo) view.Capture("Draw"+(key+1));
                if(solo && view && key==4)
                {
                    testSight=true;
                    yield return new WaitForSeconds(.3f);
                    view.Capture("PistolAim");
                }
                if(solo && view && key==3)
                {
                    var look=GunBattery.Pivot(0)-eyes.transform.position;
                    command.Yaw=Mathf.Repeat(Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,360);
                    pitch=-Mathf.Asin(look.normalized.y)*Mathf.Rad2Deg;
                    yield return new WaitForSeconds(.16f);
                    eyes.transform.LookAt(GunBattery.Pivot(0));
                }
                int before=me.Shots;
                RequestFirearm(FirearmAction.Fire);
                RequestFirearm(FirearmAction.Fire);
                while((!Bag[key].Spent || me.Shots==before) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(Bag[key].Spent && me.Shots==before+1,"one shot per load");
                if(view && solo) { yield return new WaitForEndOfFrame(); view.Capture("Fire"+(key+1)); }
                testSight=false;
                if(solo && view)
                {
                    Debug.Log("Fired into "+me.LastHit);
                    yield return new WaitForSeconds(.165f);
                    yield return new WaitForEndOfFrame();
                    view.Capture("Impact"+(key+1));
                    yield return new WaitForSeconds(.3f);
                }
                else yield return new WaitForSeconds(.42f);
                if(view && solo && key==4) view.Capture("Spent");
                RequestFirearm(FirearmAction.Fire);
                yield return new WaitForSeconds(.15f);
                Verify(me.Shots==before+1 && Bag[key].Spent,"cannot shoot empty");
                if(solo && key==2)
                {
                    RequestFirearm(FirearmAction.Reload);
                    Verify(me.Weapon.Remaining>0,"reload starts");
                    Equip(key);
                    Verify(me.Weapon.Remaining==0 && Bag[key].Spent,"holster interrupts");
                    Verify(OpenInventory(false) && MoveItem(key,8) && Bag[8].Spent &&
                        MoveItem(8,key) && Bag[key].Spent,"spent pistol follows moves");
                    CloseInventory();
                    Equip(key);
                    Verify(!ApplyFirearm(LocalId,new FirearmInput{Action=FirearmAction.Reload,Slot=key,
                        Revision=Bag.Revision-1}),"stale request");
                }
                RequestFirearm(FirearmAction.Reload);
                yield return new WaitForSeconds(.5f);
                if(view && solo && key==4) view.Capture("Reload");
                RequestFirearm(FirearmAction.Fire);
                Verify(Bag[key].Spent,"unavailable during reload");
                while(Bag[key].Spent && Time.realtimeSinceStartup<limit) yield return null;
                Verify(!Bag[key].Spent && me.Shots==before+1,"free reload");
                if(!solo && view && key==3)
                {
                    foreach(var entry in crew)
                        if(entry.Key!=LocalId)
                        {
                            var peer=entry.Value;
                            Verify(peer.Display!=null && peer.Display.Visible,"remote gun visible");
                            var pose=eyes.transform;
                            pose.LookAt(peer.Pose.Feet+Vector3.up*1.3f+Vector3.forward*.38f);
                            view.Capture("CrewPistol");
                        }
                }
            }
            if(solo)
            {
                var balls=Chest[Chest.Armory].Count;
                var original=me.Pose.Feet;
                me.Pose.Feet=ChestTestPosition;
                Verify(OpenInventory(true) && MoveItem(Inventory.Personal+Chest.Armory,7,true),"carry ammunition");
                CloseInventory();
                me.Pose.Feet=original;
                RequestFirearm(FirearmAction.Fire);
                Verify(me.Shots==4 && Bag[4].Spent,"second shot after reload");
                me.Pose.Feet=ChestTestPosition;
                Verify(OpenInventory(true) && MoveItem(4,17) && Chest[2].Spent &&
                    MoveItem(17,4) && Bag[4].Spent,"chest preserves empty chamber");
                CloseInventory();
                me.Pose.Feet=original;
                Equip(4);
                RequestFirearm(FirearmAction.Reload);
                yield return new WaitForSeconds(ReloadSeconds+.15f);
                Verify(!Bag[4].Spent && Bag[7].Count==1 && Chest[Chest.Armory].Count==balls-1,"ammo untouched");
                Equip(4);
                yield return null;
                Verify(!view || !me.Display.Visible,"holster");
                Leave();
                Verify(Equipped==-1 && crew.Count==0 && !Playing,"pistol voyage reset");
            }
            else
            {
                Sailor other=null;
                foreach(var entry in crew) if(entry.Key!=LocalId) other=entry.Value;
                Verify(other!=null,"other player present");
                while(other.Shots<3 && Time.realtimeSinceStartup<limit) yield return null;
                Verify(other.Shots==3 && other.Weapon.Kind==Item.OfficerFlintlock,"remote sidearm");
                Debug.Log("Peer confirmed three pistol shots");
                yield return new WaitForSeconds(1.4f);
            }
            Debug.Log("Pistol test passed");
            Application.Quit();
        }
    }
}
