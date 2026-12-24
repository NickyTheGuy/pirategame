using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const int FirstMusket=Inventory.Personal+3;
        IEnumerator MusketTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+55;
            while((Bag==null || !crew.ContainsKey(LocalId) || (!solo && (crew.Count<2 || !receivedChest))) &&
                  Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && crew.ContainsKey(LocalId),"musket crew joined");
            if(!solo)
            {
                yield return SharedMusket(limit);
                yield break;
            }

            var me=crew[LocalId];
            WalkToChest();
            Verify(OpenInventory(true),"sea chest accessible on foot");
            for(int i=0;i<3;i++)
            {
                Verify(Chest[3+i].Kind==(Item)((int)Item.Musket+i) && !Chest[3+i].Spent,"loaded in chest");
                Verify(MoveItem(FirstMusket+i,i+2) && Chest[3+i].Gear,"swap pistol for musket");
            }
            CloseInventory();
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            yield return new WaitForSeconds(.5f);
            int balls=Chest[Chest.Armory].Count;
            for(int i=0;i<3;i++)
            {
                Equip(i+2);
                command.Yaw=i==0 ? 281 : 10;
                pitch=i==0 ? 8 : 4;
                yield return new WaitForSeconds(.45f);
                Verify(Stack.IsMusket(InHand) && (!view || me.Display.Visible && me.Display.Shown==InHand),"draw musket");
                if(view) view.Capture("Musket"+(i+1));
                if(i==2) continue;
                testSight=true;
                pitch=29;
                yield return new WaitForSeconds(.25f);
                RequestFirearm(FirearmAction.Fire);
                testSight=false;
                Verify(Bag[i+2].Spent && me.Shots==i+1,"service and fine fire independently");
                RequestFirearm(FirearmAction.Fire);
                yield return new WaitForSeconds(.69f);
                Verify(Bag[i+2].Spent && me.Thrusts==i+1,"empty service and fine accept a thrust");
            }

            int previousShots=me.Shots, previousThrusts=me.Thrusts;
            // Reach, cover, friendly safety and a real gunner on the moored brig.
            var sea=AuthorityFrame;
            var eye=me.Pose.Feet+Vector3.up*EyeHeight;
            var target=Range.Practice;
            var here=target[0].Feet;
            var centre=here+Vector3.up*1.32f;
            var dir=(centre-eye).normalized;
            Range.MusketHit(eye,dir,sea,Battery,true);
            Verify(target[0].Health.HP==100,"too far for bayonet");
            target[0].Feet=new Vector3(0,0,1.5f);
            var bore=Range.MusketHit(new Vector3(0,1.25f,-1.5f),Vector3.forward,sea,Battery,false);
            Verify(bore.Surface==PistolSurface.Wood && target[0].Health.HP==100,"mast stops musket ball");
            target[0].Feet=here;
            var ship=Range.Brigs[0].At(sea.Time);
            bool reached=false;
            for(float z=-6;z<-1 && !reached;z+=.5f)
            {
                var start=new Vector3(-1.05f,EyeHeight,z);
                var gunner=sea.ToDeck(ship.position+ship.rotation*(Range.Watch[0][2].Feet+Vector3.up*1.59f));
                var hit=Range.MusketHit(start,(gunner-start).normalized,sea,Battery,false);
                reached=hit.Surface==PistolSurface.Character && Range.Watch[0][2].Health.HP==25;
            }
            Verify(reached && Range.Brigs[0].Health==100,"British gunner took 75, ship intact");
            Debug.Log("Musket stopped at mast and struck exposed moored gunner for 75.");

            me.Pose.Feet=here-Vector3.forward*1.63f;
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.42f);
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.21f);
            if(view) view.Capture("Bayonet");
            Verify(me.Thrusts==previousThrusts+1 && target[0].Health.HP==65 && !Bag[4].Spent,"one loaded thrust deals 35");
            yield return new WaitForSeconds(.48f);
            target[0].Health=default;
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            pitch=5;
            testSight=true;
            yield return new WaitForSeconds(.4f);
            if(view) { view.Capture("MusketAim"); yield return new WaitForSeconds(.15f); }
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+1 && Bag[4].Spent && target[0].Health.HP==25,"one aimed shot");
            if(view)
            {
                yield return new WaitForEndOfFrame();
                view.Capture("MusketFire");
                yield return new WaitForSeconds(.17f);
                view.Capture("MusketSmoke");
            }
            testSight=false;
            RequestFirearm(FirearmAction.Reload);
            Verify(me.Weapon.Remaining==4,"four second reload");
            me.Pose.Feet=here-Vector3.forward*1.63f;
            pitch=10;
            yield return new WaitForSeconds(.96f);
            if(view) view.Capture("MusketReload");
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.7f);
            Verify(target[0].Health.Dead && me.Thrusts==previousThrusts+2 && me.Weapon.Remaining==0 &&
                Bag[4].Spent && LocalHealth.HP==100,"thrust interrupts reload and finishes target");
            RequestFirearm(FirearmAction.Reload);
            Equip(3);
            Verify(Bag[4].Spent && me.Weapon.Remaining==0,"switch cancels reload");
            me.Pose.Feet=ChestTestPosition;
            Verify(OpenInventory(true) && MoveItem(4,17) && Chest[2].Spent &&
                MoveItem(17,4) && Bag[4].Spent,"stow empty, retrieve empty");
            CloseInventory();
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            Equip(4);
            testSight=true;
            RequestFirearm(FirearmAction.Reload);
            yield return new WaitForSeconds(3.5f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+1 && Bag[4].Spent,"cannot shoot early");
            yield return new WaitForSeconds(.62f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+2 && Bag[4].Spent && Chest[Chest.Armory].Count==balls,"free reload and second shot");
            testSight=false;
            RequestFirearm(FirearmAction.Fire);
            Equip(3);
            yield return new WaitForSeconds(.7f);
            Verify(me.Thrusts==previousThrusts+2,"holstering cancels pending hit");
            me.Health.CannonHit(Vector3.right);
            Verify(!ApplyFirearm(LocalId,new FirearmInput { Slot=3,Revision=Bag.Revision,
                Action=FirearmAction.Fire,Direction=Vector3.forward,Aiming=true }),"no shots while stunned");
            Leave();
            Verify(Chest[3].Kind==Item.Musket && !Chest[5].Spent && Range.Practice==null,"reset musket stores");
            Debug.Log("Musket test passed");
            Application.Quit();
        }

        IEnumerator SharedMusket(float limit)
        {
            Verify(crew.Count==2 && OpenInventory(true),"both clients at the chest");
            const int slot=FirstMusket+2;
            Verify(MoveItem(slot,4),"request officer musket");
            while((waitingMove || Chest[5].Kind==Item.OfficerMusket) && Time.realtimeSinceStartup<limit) yield return null;
            bool won=Bag[4].Kind==Item.OfficerMusket;
            Verify(!waitingMove && Chest[5].Kind==Item.OfficerFlintlock,"shared swap visible");
            CloseInventory();
            var me=crew[LocalId];
            Sailor other=null;
            foreach(var pair in crew) if(pair.Key!=LocalId) other=pair.Value;
            var weapon=won ? me : other;
            command.Yaw=LocalFeet.z<other.Pose.Feet.z ? 0 : 180;
            pitch=11;
            if(won)
            {
                Equip(4);
                command.Yaw+=60;
            }
            yield return new WaitForSeconds(.84f);
            Verify(weapon.Weapon.Kind==Item.OfficerMusket && (!view || weapon.Display.Visible),"visible on both clients");
            if(view && !won) view.Capture("CrewMusket");
            if(won) command.Yaw-=60;
            yield return new WaitForSeconds(.34f);
            if(won)
            {
                testSight=true;
                RequestFirearm(FirearmAction.Fire);
                RequestFirearm(FirearmAction.Fire);
            }
            while((weapon.Shots==0 || !weapon.Weapon.Spent || (won && !Bag[4].Spent)) &&
                Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Shots==1 && weapon.Weapon.Spent,"one replicated shot");
            if(won)
            {
                testSight=false;
                RequestFirearm(FirearmAction.Fire);
                RequestFirearm(FirearmAction.Fire);
            }
            while(weapon.Thrusts==0 && Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Thrusts==1 && me.Health.HP==100 && other.Health.HP==100,"one thrust, friendly crew safe");
            yield return new WaitForSeconds(.78f);
            if(won) RequestFirearm(FirearmAction.Reload);
            while(weapon.Weapon.Remaining<=0 && Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Weapon.Remaining>0,"reload visible");
            while((weapon.Weapon.Spent || (won && Bag[4].Spent)) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(!weapon.Weapon.Spent && weapon.Shots==1 && weapon.Thrusts==1,"shared reload");
            Verify(OpenInventory(true),"reopen chest");
            if(won) Verify(MoveItem(4,slot),"return musket");
            while((waitingMove || Chest[5].Kind!=Item.OfficerMusket) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Chest[5].Kind==Item.OfficerMusket && !Chest[5].Spent && Chest.Revision==2 &&
                Bag[4].Kind==Item.OfficerFlintlock,"exactly one returned, no duplicate");
            Debug.Log("Network musket test passed. Took officer musket "+won);
            yield return new WaitForSeconds(.65f);
            Application.Quit();
        }
    }
}
