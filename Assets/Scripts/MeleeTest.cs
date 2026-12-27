using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator MeleeTest()
        {
            helmTest=true;
            Time.captureFramerate=50;
            var me=crew[LocalId];
            var partner=Range.Practice;
            var start=partner[0].Feet;
            me.Pose.Feet=start-Vector3.forward*1.19f;
            Inventory.Move(Chest,0,Bag,2);
            Inventory.Move(Chest,3,Bag,3);
            Equip(2);
            pitch=10;
            yield return new WaitForSeconds(.5f);

            var input=new FirearmInput { Slot=2,Revision=Bag.Revision,Action=FirearmAction.Fire,
                Direction=Vector3.forward,Buffer=true };
            me.MeleeCooldown=.151f;
            Verify(!ApplyFirearm(LocalId,input) && !me.Buffered.HasValue,"early click expires");
            me.MeleeCooldown=.15f;
            Verify(ApplyFirearm(LocalId,input),"150 ms boundary");
            input.Action=FirearmAction.Parry;
            Verify(ApplyFirearm(LocalId,input),"replace cut with parry");
            StepFirearm(LocalId,me,.14f);
            Verify(me.Weapon.Remaining==0 && me.Buffered.HasValue,"no early action");
            StepFirearm(LocalId,me,.01f);
            Verify(me.Weapon.Remaining==ParrySeconds && !me.Buffered.HasValue,"one parry");
            Verify(ParryAfterRaise(),"parry shortens recovery");
            RequestFirearm(FirearmAction.Fire);
            Equip(3);
            Verify(!me.Buffered.HasValue,"switch discards buffered counter");
            testSight=true;
            RequestFirearm(FirearmAction.Fire);
            Verify(!me.Buffered.HasValue && !Bag[3].Spent,"no buffered gunfire");
            testSight=false;
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Buffered.HasValue,"bayonet queues");
            Verify(OpenInventory(false),"open inventory");
            yield return null;
            Verify(!me.Buffered.HasValue,"opening inventory clears queue");
            CloseInventory();
            Equip(2);
            Melee.Buffer=false;
            RequestFirearm(FirearmAction.Fire);
            Verify(!me.Buffered.HasValue,"disabled buffer");
            Melee.Buffer=true;
            yield return new WaitForSeconds(.4f);

            int flesh=0,blade=0,miss=0;
            deckMix.Heard=clip=>{
                if(clip=="Strike") flesh++;
                if(clip=="Parry") blade++;
                if(clip=="Cut" || clip=="Thrust") miss++;
            };
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.28f);
            yield return new WaitForEndOfFrame();
            Verify(flesh==1 && miss==0 && blade==0 && partner[0].Health.HP==65,"one flesh cue");
            Verify(me.Display.Impact.PoseAge(.28f,CutContact)==CutContact &&
                Quaternion.Angle(cameraKick,Quaternion.identity)>.2f,"contact pose and camera");
            view.Capture("PG-Test-Contact",1920);
            yield return new WaitForSeconds(.08f);
            yield return new WaitForEndOfFrame();
            Verify(me.Display.Impact.PoseAge(.36f,CutContact)>CutContact &&
                partner[0].Health.Flinch.x<0,"release and directional reaction");
            view.Capture("PG-Test-Reaction",1920);
            yield return new WaitForSeconds(.14f);
            Verify(Mathf.Abs(Vector3.Distance(start,partner[0].Feet)-.24f)<.001f,"travel in metres");
            var pushed=partner[0].Feet;
            Melee.Knockback=Melee.Camera=Melee.Hitstop=Melee.Flesh=false;
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Buffered.HasValue,"repeat click fills one slot");
            yield return new WaitForSeconds(.44f);
            yield return new WaitForEndOfFrame();
            Verify(me.Thrusts==2 && partner[0].Health.HP==30 && partner[0].Health.Flinch.x>0,
                "buffered return cut hits once from the other side");
            Verify(me.Display.Impact.PoseAge(.33f,CutContact)==.33f && cameraKick==Quaternion.identity &&
                pushed==partner[0].Feet && flesh==1,"individual toggles preserve damage and flinch");
            Melee.Reactions=false;
            yield return new WaitForSeconds(.5f);
            Verify(me.Thrusts==2 && !me.Buffered.HasValue,"no third cut");
            deckMix.Combat(CombatCue.Parry,LocalFeet);
            Melee.Blade=false;
            deckMix.Combat(CombatCue.Parry,LocalFeet);
            command.Yaw=180;
            yield return new WaitForSeconds(.1f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            Melee.Miss=false;
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            Verify(miss==1 && blade==1 && flesh==1 && me.LastHit==PistolSurface.Air,"blade and miss switches");
            deckMix.Heard=null;
            Melee.Camera=Melee.Hitstop=Melee.Flesh=Melee.Miss=true;
            InMenu=true;
            GetComponent<VoyageMenu>().OpenSettings();
            yield return null;
            yield return new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            System.IO.File.WriteAllBytes("Builds/PG-Test-Settings.png",image.EncodeToPNG());
            Destroy(image);
            Leave();
            Debug.Log("Melee feedback passed");
            Application.Quit();

            bool ParryAfterRaise()
            {
                StepFirearm(LocalId,me,.1f);
                return Parry(me,Vector3.back);
            }
        }
    }
}
