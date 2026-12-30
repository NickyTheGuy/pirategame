using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator CutlassTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+50;
            while((Bag==null || !crew.ContainsKey(LocalId) || (!solo && (crew.Count<2 || !receivedChest))) &&
                Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && crew.ContainsKey(LocalId),"cutlass crew joined");
            if(!solo)
            {
                yield return SharedCutlass(limit);
                yield break;
            }

            var me=crew[LocalId];
            var grades=new[]{Item.Cutlass,Item.FineCutlass,Item.OfficerCutlass};
            var damage=new[]{35,40,50};
            WalkToChest();
            Verify(OpenInventory(true),"reach the shared armory");
            for(int i=0;i<3;i++)
            {
                int copies=0;
                for(int j=0;j<Chest.Capacity;j++) if(Chest[j].Kind==grades[i]) copies+=Chest[j].Count;
                Verify(copies==1 && Chest[i].Kind==grades[i] && Chest[3+i].Kind==(Item)((int)Item.Musket+i),
                    "one of each, muskets unchanged");
                if(i>0) Verify(MoveItem(Inventory.Personal+i,FreePack+i),"pack alternate cutlass");
            }
            CloseInventory();
            var target=Range.Practice;
            var here=target[0].Feet;
            var sea=AuthorityFrame;
            target[0].Feet=new Vector3(0,0,.56f);
            var cover=Range.FirearmHit(new Vector3(0,1.25f,-.62f),Vector3.forward,sea,Battery,Item.Cutlass,true);
            Verify(cover.Surface==PistolSurface.Wood && target[0].Health.HP==100,"mast shields the sparring partner");
            target[0].Feet=here;
            var centre=here+Vector3.up*1.34f;
            Range.FirearmHit(centre-Vector3.forward*1.83f,Vector3.forward,sea,Battery,Item.Cutlass,true);
            Verify(target[0].Health.HP==100,"shorter than a bayonet");
            Range.FirearmHit(centre-Vector3.forward*1.15f,Quaternion.Euler(0,27,0)*Vector3.forward,sea,Battery,Item.Cutlass,true);
            Verify(target[0].Health.HP==65,"edge of the arc only hits once");
            target[0].Health=default;
            var prior=target[0];
            target[0].Facing=180;
            target[0].Action=Shipwright.TaskAtSea.Block;
            var front=Range.FirearmHit(centre-Vector3.forward*1.05f,Vector3.forward,sea,Battery,Item.FineCutlass,true);
            Verify(target[0].Health.HP==70 && front.Surface==PistolSurface.Blade,"front guard stops one cut on steel");
            target[0].Facing=90;
            var flank=Range.FirearmHit(centre-Vector3.forward*1.05f,Vector3.forward,sea,Battery,Item.FineCutlass,true);
            Verify(target[0].Health.HP==30 && flank.Surface==PistolSurface.Character,"flanking the guard deals full damage");
            target[0]=prior;
            target[0].Action=Shipwright.TaskAtSea.GuardStep;
            target[0].Facing=180;
            Range.FirearmHit(centre-Vector3.forward*1.05f,Vector3.forward,sea,Battery,Item.Musket,false);
            Verify(target[0].Health.HP==25,"a ball passes the guard");
            target[0]=prior;
            var second=target[0];
            second.Feet+=Vector3.right*.49f;
            Range.Practice=new[]{target[0],second};
            Range.FirearmHit(centre-Vector3.forward*1.05f,Vector3.forward,sea,Battery,Item.FineCutlass,true,true);
            Verify(Range.Practice[0].Health.HP==60 && Range.Practice[1].Health.HP==100,"one sailor per cut");
            Range.Practice=target;
            me.Pose.Feet=here-Vector3.forward*1.15f;
            command.Yaw=0;
            pitch=11;
            yield return new WaitForSeconds(.45f);
            bool study=view && HasFlag("-gripStudy");
            if(study) Time.captureFramerate=30;
            for(int i=0;i<3;i++)
            {
                if(i==0) Equip(Inventory.Melee);
                else
                {
                    Verify(OpenInventory(false) && MoveItem(FreePack+i,Inventory.Melee),"change cutlass grade");
                    CloseInventory();
                }
                Verify(InHand==grades[i],"one melee slot");
                yield return new WaitForSeconds(.37f);
                Verify(WeaponDrawn && !SightingFirearm && (!view || me.Display.Visible && me.Display.Shown==grades[i]),
                    "visible cutlass");
                if(view) view.Capture("Cutlass"+(i+1));
                if(i==0)
                {
                    var parry=new FirearmInput { Action=FirearmAction.Parry,Slot=Inventory.Melee,Revision=Bag.Revision };
                    Verify(ApplyFirearm(LocalId,parry) && !ApplyFirearm(LocalId,parry),"no repeat parry");
                    Verify(!Parry(me,Vector3.back),"raising the blade takes time");
                    yield return new WaitForSeconds(.15f);
                    if(view)
                    {
                        DrawFirearm(LocalId,me);
                        view.Capture("CutlassParry");
                    }
                    Verify(!Parry(me,Vector3.forward) && Parry(me,Vector3.back) && !Parry(me,Vector3.back),
                        "one frontal parry only");
                    yield return new WaitForSeconds(.16f);
                    Verify(ApplyFirearm(LocalId,parry),"early recovery on a successful guard");
                    testGuard=true;
                    yield return new WaitForSeconds(.48f);
                    Verify(!Parry(me,Vector3.back) && !ApplyFirearm(LocalId,parry),"missed guard leaves an opening");
                    Verify(me.Weapon.Guarding && ThrustDamage(LocalId,Vector3.back)==26 &&
                        ThrustDamage(LocalId,Vector3.right)==35,"held guard after parry, open flank");
                    if(view) view.Capture("CutlassGuard");
                    yield return new WaitForSeconds(.4f);
                    Verify(me.Weapon.Guarding && !Parry(me,Vector3.back),"hold cannot rearm parry");
                    testGuard=false;
                    yield return new WaitForSeconds(.08f);
                    Verify(!me.Weapon.Guarding,"release lowers guard");
                }
                var cut=new FirearmInput{Slot=Inventory.Melee,Direction=Quaternion.Euler(11,0,0)*Vector3.forward,
                    Action=FirearmAction.Fire,Revision=Bag.Revision,Aiming=true};
                cut.Revision--;
                Verify(!ApplyFirearm(LocalId,cut),"stale swing rejected");
                cut.Revision++;
                Verify(ApplyFirearm(LocalId,cut) && !ApplyFirearm(LocalId,cut) && target[0].Health.HP==100,
                    "one swing, delayed hit, no duplicate or aimed gunshot");
                Verify(me.Weapon.Backhand==(i==1) && me.Weapon.SecondPair==(i==2),"alternate edge and change swing");
                if(study && i==2) yield return CaptureGrip(0,8);
                else yield return new WaitForSeconds(.27f);
                Verify(target[0].Health.HP==100-damage[i] && !target[0].Health.Bullet.Present &&
                    me.Thrusts==i+1 && me.Shots==0 && !Bag[Inventory.Melee].Spent,"grade damage once with no ammunition");
                if(view) view.Capture("CutlassStrike"+(i+1));
                if(study && i==2) yield return CaptureGrip(8,20);
                else yield return new WaitForSeconds(.4f);
                // Reset the partner's distance as well as HP between grades.
                if(i<2) { target[0].Health=default; target[0].Feet=here; }
            }
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Weapon.Backhand && me.Weapon.SecondPair,"level return after the chop");
            if(study) yield return CaptureGrip(20,44);
            else yield return new WaitForSeconds(.66f);
            Verify(target[0].Health.Dead && me.Thrusts==4,"two officer cuts defeat a British target");
            target[0].Health=default;
            RequestFirearm(FirearmAction.Reload);
            Verify(me.Weapon.Remaining==0,"no reloading");
            RequestFirearm(FirearmAction.Fire);
            Equip(2);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.67f);
            Verify(me.Thrusts==4 && target[0].Health.HP==100,"switch cancels contact and preserves cooldown");
            Equip(2);
            yield return null;
            Verify(!WeaponDrawn && (!view || !me.Display.Visible || me.Display.Stowing || me.Display.Resting),
                "return to the belt frees the hands immediately");
            Equip(2);
            yield return null;
            Verify(InHand==Item.Flintlock && (!view || me.Display.Visible && !me.Display.Stowing &&
                me.Display.Shown==InHand),"draw again during a return to the belt");
            Equip(2);
            yield return new WaitForSeconds(.24f);
            Verify(!WeaponDrawn && (!view || !me.Display.Visible || me.Display.Resting && Stack.IsMusket(me.Display.Shown)),"holster");
            me.Pose.Feet=ChestTestPosition;
            yield return new WaitForSeconds(.27f);
            Verify(OpenInventory(true) && !MoveItem(Inventory.Melee,Inventory.Rifle),"typed weapon keys");
            CloseInventory();
            Equip(Inventory.Rifle);
            yield return new WaitForSeconds(.28f);
            Verify(InHand==Item.Musket && (!view || me.Display.Shown==InHand),"return to a long arm");
            Equip(Inventory.Melee);
            Verify(OpenInventory(true) && MoveItem(Inventory.Melee,Inventory.Personal),"restore blade");
            CloseInventory();
            yield return new WaitForSeconds(.28f);
            Verify(InHand==Item.Cutlass && (!view || me.Display.Shown==InHand),"replace equipped cutlass");
            Equip(Inventory.Pistol);
            yield return new WaitForSeconds(.28f);
            Verify(InHand==Item.Flintlock && (!view || me.Display.Shown==InHand),"pistol grip restored");
            me.Health.CannonHit(Vector3.right);
            Verify(!ApplyFirearm(LocalId,new FirearmInput{Slot=4,Action=FirearmAction.Select}),"stunned sailor cannot equip");
            Leave();
            Verify(Chest[0].Kind==grades[0] && Chest[1].Kind==grades[1] && Chest[2].Kind==grades[2],"fresh voyage");
            Debug.Log("Cutlass test passed");
            Application.Quit();
        }

        IEnumerator CaptureGrip(int start,int end)
        {
            for(int frame=start;frame<end;frame++)
            {
                yield return null;
                view.Capture("Grip"+frame.ToString("D2"));
            }
        }

        IEnumerator SharedCutlass(float limit)
        {
            const int slot=Inventory.Personal+2;
            Verify(crew.Count==2 && OpenInventory(true),"both players at chest");
            Verify(MoveItem(slot,4),"request officer cutlass");
            while((waitingMove || Chest[2].Kind==Item.OfficerCutlass) && Time.realtimeSinceStartup<limit) yield return null;
            bool won=Bag[4].Kind==Item.OfficerCutlass;
            Verify(!waitingMove && Chest[2].Kind==Item.Cutlass,"single shared swap");
            CloseInventory();
            var me=crew[LocalId];
            Sailor other=null;
            foreach(var entry in crew) if(entry.Key!=LocalId) other=entry.Value;
            var owner=won ? me : other;
            command.Yaw=LocalFeet.z<other.Pose.Feet.z ? 0 : 180;
            pitch=12;
            if(won) Equip(4);
            yield return new WaitForSeconds(1);
            Verify(owner.Weapon.Kind==Item.OfficerCutlass && (!view || owner.Display.Visible),"replicated grip");
            // Rendering and saving the observer's capture can take longer than
            // the guard. Signal readiness with a replicated draw, without firing.
            if(!won)
            {
                if(view) view.Capture("CrewCutlass");
                Equip(2);
            }
            else
            {
                while(other.Weapon.Kind!=Item.Flintlock && Time.realtimeSinceStartup<limit) yield return null;
                Verify(other.Weapon.Kind==Item.Flintlock,"observer ready for parry");
                testGuard=true;
                RequestFirearm(FirearmAction.Parry);
            }
            float wait=Time.realtimeSinceStartup+2;
            while(owner.Weapon.Remaining<=0 && Time.realtimeSinceStartup<wait) yield return null;
            Verify(owner.Weapon.Remaining>0 && owner.Weapon.Thrust==0,"both clients see the parry");
            if(!won) Equip(2);
            yield return new WaitForSeconds(.84f);
            Verify(owner.Weapon.Guarding && owner.Weapon.Remaining==0,"both clients see held guard after parry");
            if(view && !won) view.Capture("CrewGuard");
            testGuard=false;
            yield return new WaitForSeconds(.32f);
            Verify(!owner.Weapon.Guarding,"both clients see guard lowered");
            bool buffered=HasFlag("-meleeTest");
            bool sawTrail=false;
            for(int i=1;i<=4;i++)
            {
                if(won && (!buffered || i!=2))
                {
                    RequestFirearm(FirearmAction.Fire);
                    RequestFirearm(FirearmAction.Fire);
                }
                while(owner.Thrusts<i && Time.realtimeSinceStartup<limit)
                {
                    yield return null;
                    if(view && steel.TrailSegments>0) sawTrail=true;
                }
                Verify(owner.Thrusts==i && owner.Shots==0 && owner.Weapon.Take==(i-1)%CombatMotion.TakeCount &&
                    owner.Weapon.Backhand==(i%2==0) && owner.Weapon.SecondPair==(i>2) &&
                    me.Health.HP==100 && other.Health.HP==100,"one cut on both clients, friendly crew safe");
                if(buffered && i==1)
                {
                    if(won)
                    {
                        // Send during the final 150 ms and let the server start
                        // the second swing. The observer must see exactly two.
                        while(owner.Weapon.Thrust>.14f && Time.realtimeSinceStartup<limit) yield return null;
                        Verify(owner.Weapon.Thrust>0,"press before recovery");
                        RequestFirearm(FirearmAction.Fire);
                    }
                    continue;
                }
                if(view && !won) view.Capture("CrewCut"+i);
                yield return new WaitForSeconds(.55f);
            }
            if(view && buffered) Verify(sawTrail,"both players see the owner's cutlass trail");
            Verify(OpenInventory(true),"return to chest");
            if(won) Verify(MoveItem(4,slot),"return sword");
            while((waitingMove || Chest[2].Kind!=Item.OfficerCutlass) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Chest[2].Kind==Item.OfficerCutlass && Chest.Revision==2 && Bag[4].Kind==Item.Cutlass,
                "returned once");
            Debug.Log("Network cutlass test passed. Took officer cutlass "+won);
            yield return new WaitForSeconds(.6f);
            Application.Quit();
        }
    }
}
