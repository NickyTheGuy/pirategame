using System.Collections;
using PirateGame.Gunnery;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void ObliqueContact()
        {
            var grip=new GameObject("PG-Test angled block").transform;
            var heel=new GameObject("Crossguard").transform;
            var tip=new GameObject("Point").transform;
            heel.SetParent(grip,false);
            tip.SetParent(grip,false);
            heel.localPosition=new Vector3(.01f,0,.18f);
            tip.localPosition=new Vector3(.041f,0,.88f);
            foreach(float angle in new[]{-57f,-34f,0,35f,56f})
            {
                grip.SetPositionAndRotation(new Vector3(3,1.1f,-2),Quaternion.Euler(-18,76,13));
                var start=grip.position;
                var aim=Vector3.Lerp(heel.localPosition,tip.localPosition,.81f);
                var at=grip.TransformPoint(Quaternion.Euler(0,angle,0)*aim);
                var block=new BladeContact(at,true,true,true);
                block.Fit(grip,tip.localPosition,heel.localPosition);
                Verify(block.Gap(heel,tip)<.002f && Vector3.Distance(start,grip.position)<.18f,
                    "oblique parry meets the edge "+angle);
            }
            var before=grip.position;
            var turn=grip.rotation;
            var old=new BladeContact(before+grip.right*2,true,true);
            old.Fit(grip,tip.localPosition,heel.localPosition);
            Verify(grip.position==before && grip.rotation==turn,"a stale contact cannot pull an arm through the deck");
            Destroy(grip.gameObject);
        }

        IEnumerator MeleeTest()
        {
            helmTest=true;
            ObliqueContact();
            Time.captureFramerate=50;
            var me=crew[LocalId];
            var partner=Range.Practice;
            var start=partner[0].Feet;
            int largest=0;
            foreach(var watch in Range.Watch)
            {
                int header=12+FastBufferWriter.GetWriteSize<Shipwright.PatrolBrig>();
                int size=FastBufferWriter.GetWriteSize<PatrolRange.Watchman>();
                largest=Mathf.Max(largest,header+Mathf.Min(watch.Length,(1200-header)/size)*size);
            }
            Debug.Log($"Largest hull and watch snapshot {largest} bytes");
            Verify(largest<=1300 && FastBufferWriter.GetWriteSize<PatrolRange.BladeWounds>()==12,
                "compact wound history fits one watch packet");
            var left=new BulletMark(new Vector3(-.18f,1.48f,.22f),Vector3.back).Stagger(1);
            var right=new BulletMark(new Vector3(.18f,.86f,.22f),Vector3.back).Stagger(1);
            Verify(left.x<0 && right.x>0 && right.y>left.y && right.z>0,"bend toward the struck side and height");
            var check=new CharacterHealth();
            check.MeleeHit(35,Vector3.right);
            var foot=new Vector3(.89f,0,-4.65f);
            var motion=new DeckLayout.Motion();
            for(int tick=0;tick<20;tick++)
                motion.Step(ref foot,default,0,.02f,0,check.StepMelee(.02f,true));
            Verify(foot.x<=.91f && check.Flinch==Vector3.zero && !check.Disabled,"gun blocks the push without a stun");
            check=default;
            check.CannonHit(Vector3.right);
            check.Step(CharacterHealth.StunSeconds);
            Verify(check.StepMelee(.02f,true)==Vector3.zero,"no melee push after a cannon stun");
            me.Pose.Feet=start-Vector3.forward*1.19f;
            Equip(Inventory.Melee);
            pitch=10;
            yield return new WaitForSeconds(.5f);

            var input=new FirearmInput { Slot=Inventory.Melee,Revision=Bag.Revision,Action=FirearmAction.Fire,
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
            StepFirearm(LocalId,me,.1f);
            Verify(Parry(me,Vector3.back),"parry shortens recovery");
            RequestFirearm(FirearmAction.Fire);
            Equip(3);
            Verify(!me.Buffered.HasValue,"switch discards buffered counter");
            testSight=true;
            RequestFirearm(FirearmAction.Fire);
            Verify(!me.Buffered.HasValue && !Bag[3].Spent,"no buffered gunfire");
            testSight=false;
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Buffered.HasValue,"bayonet queues");
            StepFirearm(LocalId,me,.1f);
            Verify(me.Weapon.Thrust==ThrustSeconds && !me.Buffered.HasValue,"one buffered bayonet");
            Equip(Inventory.Melee);
            StepFirearm(LocalId,me,ThrustSeconds-.1f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Buffered.HasValue,"queue before interruption");
            Verify(OpenInventory(false),"open inventory");
            yield return null;
            Verify(!me.Buffered.HasValue,"opening inventory clears queue");
            CloseInventory();
            Melee.Buffer=false;
            RequestFirearm(FirearmAction.Fire);
            Verify(!me.Buffered.HasValue,"disabled buffer");
            Melee.Buffer=true;
            yield return new WaitForSeconds(.4f);

            int flesh=0,blade=0,miss=0;
            deckMix.Heard=clip=>{
                if(clip.StartsWith("Strike")) flesh++;
                if(clip.StartsWith("ShotBlade") || clip.StartsWith("BladeBlock") || clip.StartsWith("BladeParry")) blade++;
                if(clip.StartsWith("Cut") || clip.StartsWith("Thrust")) miss++;
            };
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.19f);
            yield return new WaitForEndOfFrame();
            Verify(steel.TrailSegments>0 && steel.Clashes==0,"sweep before contact");
            view.Capture("PG-Test-Slash",1920);
            yield return new WaitForSeconds(.06f);
            yield return new WaitForEndOfFrame();
            Verify(flesh==1 && miss==0 && blade==0 && partner[0].Health.HP==65,"one flesh cue");
            Verify(steel.Clashes==0,"no sparks on flesh");
            Verify(partner[0].Wounds.First.Stroke==PatrolRange.Stroke.Cut && practiceModel.VisibleCuts==1,
                "cut attaches to the struck sailor");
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
            Melee.Trails=false;
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Buffered.HasValue,"repeat click fills one slot");
            yield return new WaitForSeconds(.44f);
            yield return new WaitForEndOfFrame();
            Verify(me.Thrusts==2 && partner[0].Health.HP==30 && partner[0].Health.Flinch.x>0,
                "buffered return cut hits once from the other side");
            Verify(me.Display.Impact.PoseAge(.33f,CutContact)==.33f && cameraKick==Quaternion.identity &&
                pushed==partner[0].Feet && flesh==1,"individual toggles preserve damage and flinch");
            Verify(steel.TrailSegments==0,"trail toggle");
            Verify(partner[0].Wounds.Second.Stroke==PatrolRange.Stroke.Return && practiceModel.VisibleCuts==2,
                "two separate blade marks");
            Melee.Reactions=false;
            yield return new WaitForSeconds(.5f);
            Verify(me.Thrusts==2 && !me.Buffered.HasValue,"no third cut");
            view.Capture("PG-Test-Cuts",1920);
            Melee.Blood=false;
            yield return new WaitForSeconds(.06f);
            Verify(practiceModel.VisibleCuts==0 && partner[0].Health.HP==30,"hiding cuts does not heal");
            Melee.Blood=true;
            yield return new WaitForSeconds(.06f);
            Verify(practiceModel.VisibleCuts==2 && partner[0].Health.HP==30,"bleeding is cosmetic");
            partner[0].Health=default;
            partner[0].Feet=start;
            partner[0].Action=Shipwright.TaskAtSea.Block;
            Melee.Flesh=true;
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.26f);
            yield return new WaitForEndOfFrame();
            Verify(steel.Clashes==1 && steel.TrailSegments==0,"one burst with trails and hitstop off");
            Verify(Shader.GetGlobalVector("_SteelLight").w>0,"steel casts a close reflection");
            Verify(practiceModel.VisibleCuts==0 && !partner[0].Wounds.Latest.Present,"clean guard after reset");
            view.Capture("PG-Test-Block",1920);
            yield return new WaitForSeconds(.42f);
            Verify(partner[0].Health.HP==74 && me.LastHit==PistolSurface.Blade &&
                blade==1 && flesh==1 && miss==0,"held guard rings once and takes 26");
            Verify(steel.Clashes==0 && Shader.GetGlobalVector("_SteelLight").w==0,"block sparks and reflection expire");
            Melee.Blade=false;
            Melee.Hitstop=true;
            RequestFirearm(FirearmAction.Parry);
            yield return new WaitForSeconds(.1f);
            Verify(steel.Clashes==0 && Deflected(LocalId,Vector3.back,AuthorityFrame.Time),
                "lifting the sword alone produces no sparks");
            ShowCombat(CombatCue.Parry,LocalFeet,-1,LocalId);
            yield return new WaitForSeconds(.04f);
            yield return new WaitForEndOfFrame();
            Verify(steel.Clashes==1 && blade==1,"parry sparks with sound off");
            view.Capture("PG-Test-Parry",1920);
            Melee.Sparks=false;
            Melee.Trails=true;
            command.Yaw=180;
            yield return new WaitForSeconds(.1f);
            ShowCombat(CombatCue.BlockedThrust,LocalFeet,-1,LocalId);
            Verify(steel.Clashes==0 && Shader.GetGlobalVector("_SteelLight").w==0,
                "spark switch clears and suppresses clashes and reflections");
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.24f);
            yield return new WaitForEndOfFrame();
            Verify(steel.TrailSegments>0 && steel.Clashes==0,"miss draws a trail");
            yield return new WaitForSeconds(.44f);
            Verify(steel.TrailSegments==0,"recovery leaves no trail");
            Melee.Miss=false;
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            Verify(miss==1 && blade==1 && flesh==1 && me.LastHit==PistolSurface.Air,"blade and miss switches");
            deckMix.Heard=null;
            Equip(3);
            yield return new WaitForSeconds(.4f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.12f);
            yield return new WaitForEndOfFrame();
            Verify(steel.TrailSegments>0 && steel.Clashes==0,"thrust draws a trail");
            view.Capture("PG-Test-Jab",1920);
            Equip(Inventory.Melee);
            yield return new WaitForSeconds(.2f);
            Verify(steel.TrailSegments==0,"no trail across swaps");
            partner[0].Action=Shipwright.TaskAtSea.Ready;
            partner[0].Health=default;
            command.Yaw=0;
            pitch=21;
            Equip(3);
            yield return new WaitForSeconds(.5f);
            // The cutlass setup is inside the bayonet point. Check the blunt
            // attack there, then step out to test the blade on the same target.
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.12f);
            yield return new WaitForEndOfFrame();
            Verify(me.Weapon.Stock && steel.TrailSegments==0,"no blade trail during a stock blow");
            yield return new WaitForSeconds(.04f);
            yield return new WaitForEndOfFrame();
            Verify(me.Contact.Fresh && me.Display.ButtGap<.065f,"stock heel at the reported impact");
            yield return new WaitForSeconds(.58f);
            Verify(partner[0].Health.HP==85 && practiceModel.VisibleCuts==0 &&
                !partner[0].Wounds.Latest.Present,"stock hit leaves no puncture");
            partner[0].Health=default;
            partner[0].Feet=start;
            me.Pose.Feet=start-Vector3.forward*1.63f;
            RequestFirearm(FirearmAction.Fire);
            Verify(!me.Weapon.Stock,"step back into bayonet reach");
            yield return new WaitForSeconds(.18f);
            yield return new WaitForEndOfFrame();
            Verify(me.Contact.Fresh && me.Display.EdgeGap<.065f,"bayonet edge at the reported impact");
            yield return new WaitForSeconds(1.62f);
            Verify(partner[0].Wounds.First.Stroke==PatrolRange.Stroke.Jab && practiceModel.VisibleCuts==1 &&
                partner[0].Health.HP==65 && !partner[0].Health.Bullet.Present,"puncture bleeds without extra damage");
            view.Capture("PG-Test-Puncture",1920);
            Melee.Camera=Melee.Hitstop=Melee.Flesh=Melee.Miss=true;
            InMenu=true;
            var menu=GetComponent<VoyageMenu>();
            menu.OpenSettings();
            if(Application.isBatchMode)
            {
                // Without a back buffer the pause renderer never receives
                // its first deck image. Drive the same camera offscreen.
                yield return new WaitForEndOfFrame();
                view.Capture("PG-Test-Pause",1920);
            }
            yield return new WaitUntil(() => menu.SettingsWritten);
            yield return new WaitForEndOfFrame();
            if(Application.isBatchMode) view.Capture("PG-Test-Settings",1920);
            else if(Application.isFocused)
            {
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                System.IO.File.WriteAllBytes("Builds/PG-Test-Settings.png",image.EncodeToPNG());
                Destroy(image);
            }
            Leave();
            Debug.Log("Melee feedback passed");
            Application.Quit();
        }
    }
}
