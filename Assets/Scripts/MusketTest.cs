using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    internal sealed partial class FirearmView
    {
        // A live report shares its mesh builder with the stern watch,
        // broadsides and bow spray. A zero box at the world origin can
        // hide all of them when the camera looks away from midships.
        internal bool PowderInBounds()
        {
            var mesh=effects.GetComponent<MeshFilter>().sharedMesh;
            var box=effects.GetComponent<MeshRenderer>().bounds;
            if(mesh.vertexCount==0 || box.extents.sqrMagnitude<.001f) return false;
            box.Expand(.002f);
            foreach(var point in mesh.vertices)
                if(!box.Contains(effects.transform.TransformPoint(point))) return false;
            return true;
        }

        // Camera drill only. Sweep the cuffs and linen against the stock,
        // guard, lock, barrel and each other in the musket's local frame.
        // Exclude the grasping fingers, which must touch the weapon.
        internal float SleeveClearance(out string nearest)
        {
            nearest="";
            if(!usingRight || reloadPose<=0) return 1;
            var leftWrist=root.InverseTransformPoint(support.TransformPoint(WristPoint(false)));
            var rightWrist=root.InverseTransformPoint(handPivot.TransformPoint(WristPoint(true)));
            var leftEnd=root.InverseTransformPoint(supportElbow);
            var rightEnd=root.InverseTransformPoint(elbow);
            var hand=Vector3.Lerp(rightWrist,root.InverseTransformPoint(handPivot.TransformPoint(RodCentre(true))),.57f);
            var bracePoint=Vector3.Lerp(leftWrist,root.InverseTransformPoint(support.TransformPoint(0,.026f,.393f)),.57f);
            var cap=root.InverseTransformPoint(rammer.position);
            var tail=cap-root.InverseTransformDirection(rammer.forward)*(rodTip.z-.194f);
            float clearance=1;
            string part="";
            void Test(float d,string name)
            {
                if(d>=clearance) return;
                clearance=d;
                part=name;
            }
            float Distance(Vector3 p,Vector3 a,Vector3 b)
            {
                var dir=b-a;
                return (p-a-dir*Mathf.Clamp01(Vector3.Dot(p-a,dir)/dir.sqrMagnitude)).magnitude;
            }
            void SleeveGap(Vector3 p,float radius,bool right)
            {
                // The butt is deep but only 56 mm wide. Cover its comb,
                // middle and toe separately to preserve that side clearance.
                float stock=Distance(p,new(0,-.029f,-.081f),new(0,.014f,.12f));
                for(int j=-1;j<=1;j++)
                    stock=Mathf.Min(stock,Distance(p,new(0,-.08f+j*.038f,-.322f),new(0,-.029f+j*.009f,-.081f)));
                Test(stock-.029f-radius,right ? "R stock" : "L stock");
                Test(Distance(p,new(0,-.04f,.017f),new(0,-.032f,.113f))-.015f-radius,right ? "R guard" : "L guard");
                Test(Distance(p,new(.027f,.041f,.045f),new(.023f,.048f,.145f))-.023f-radius,right ? "R lock" : "L lock");
                Test(Distance(p,new(0,.024f,.12f),muzzle)-.022f-radius,right ? "R barrel" : "L barrel");
                Test(Distance(p,muzzle+new Vector3(.049f,-.022f,0),muzzle+new Vector3(.049f,-.022f,.44f))-.016f-radius,
                    right ? "R bayonet" : "L bayonet");
                Test(Distance(p,cap,tail)-.007f-radius,right ? "R rod" : "L rod");
            }
            for(int i=0;i<=12;i++)
            {
                float a=Mathf.Lerp(.13f,1,i/12f);
                float radius=Mathf.Lerp(.034f,.054f,Mathf.Clamp01((a-.13f)*3));
                var p=Vector3.Lerp(leftWrist,leftEnd,a);
                var q=Vector3.Lerp(rightWrist,rightEnd,a);
                SleeveGap(p,radius,false);
                SleeveGap(q,radius,true);
                Test(Distance(q,leftWrist,leftEnd)-.047f-radius,"sleeves");
                Test(Distance(p,rightWrist,rightEnd)-.047f-radius,"sleeves");
                Test((p-hand).magnitude-.044f-radius,"L cuff-hand");
                Test((q-bracePoint).magnitude-.044f-radius,"R cuff-hand");
            }
            nearest=part;
            return clearance;
        }
    }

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
                if(i>0) Verify(MoveItem(FirstMusket+i,FreePack+i),"pack alternate musket");
            }
            CloseInventory();
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            yield return new WaitForSeconds(.5f);
            int balls=Chest[Chest.Armory].Count;
            for(int i=0;i<3;i++)
            {
                if(i==0) Equip(Inventory.Rifle);
                else
                {
                    Verify(OpenInventory(false) && MoveItem(FreePack+i,Inventory.Rifle),"change musket grade");
                    CloseInventory();
                }
                Verify(InHand==(Item)((int)Item.Musket+i) && !Bag[Inventory.Rifle].Spent,"fresh musket");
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
                Verify(Bag[Inventory.Rifle].Spent && me.Shots==i+1,"service and fine fire independently");
                RequestFirearm(FirearmAction.Fire);
                yield return new WaitForSeconds(.69f);
                Verify(Bag[Inventory.Rifle].Spent && me.Thrusts==i+1,"empty service and fine accept a thrust");
            }

            int previousShots=me.Shots, previousThrusts=me.Thrusts;
            // Reach, cover, friendly safety and a real gunner on the moored brig.
            var sea=AuthorityFrame;
            var eye=me.Pose.Feet+Vector3.up*EyeHeight;
            var target=Range.Practice;
            var here=target[0].Feet;
            var centre=here+Vector3.up*1.32f;
            var dir=(centre-eye).normalized;
            Range.FirearmHit(eye,dir,sea,Battery,InHand,true);
            Verify(target[0].Health.HP==100,"too far for bayonet");
            target[0].Feet=new Vector3(0,0,1.5f);
            var bore=Range.FirearmHit(new Vector3(0,1.25f,-1.5f),Vector3.forward,sea,Battery,InHand,false);
            Verify(bore.Surface==PistolSurface.Wood && target[0].Health.HP==100,"mast stops musket ball");
            target[0].Feet=here;
            var ship=Range.Brigs[0].At(sea.Time);
            bool reached=false;
            for(float z=-6;z<-1 && !reached;z+=.5f)
            {
                var start=new Vector3(-1.05f,EyeHeight,z);
                var gunner=sea.ToDeck(ship.position+ship.rotation*(Range.Watch[0][2].Feet+Vector3.up*1.59f));
                var hit=Range.FirearmHit(start,(gunner-start).normalized,sea,Battery,InHand,false);
                reached=hit.Surface==PistolSurface.Character && Range.Watch[0][2].Health.HP==25;
            }
            Verify(reached && Range.Watch[0][2].Health.Bullet.Present && Range.Brigs[0].Health==100,"British gunner took 75, ship intact");
            Debug.Log("Musket stopped at mast and struck exposed moored gunner for 75.");

            me.Pose.Feet=here-Vector3.forward*1.22f;
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.42f);
            float stockStart=me.Pose.Feet.z;
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Weapon.Stock && target[0].Health.HP==100,"commit close stock before contact");
            yield return new WaitForSeconds(.18f);
            if(view) view.Capture("MusketStock");
            Verify(target[0].Health.HP==85 && target[0].Health.Staggered && !Bag[Inventory.Rifle].Spent,"loaded stock deals 15");
            yield return new WaitForSeconds(.52f);
            Verify(me.Pose.Feet.z<stockStart-.15f && target[0].Feet.z>here.z+.27f && target[0].Feet.z<=here.z+.35f &&
                !target[0].Health.Disabled && !me.Weapon.Stock && target[0].Health.Travel==Vector3.zero &&
                !target[0].Wounds.Latest.Present,"one stock shove, no blade wound or lingering impulse");
            target[0].Feet=here;
            me.Pose.Feet=here-Vector3.forward*1.22f;
            yield return new WaitForSeconds(.22f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Weapon.Stock,"commit second stock");
            target[0].Feet+=Vector3.forward*.45f;
            yield return new WaitForSeconds(.68f);
            Verify(target[0].Health.HP==85 && Mathf.Abs(me.Pose.Feet.z-stockStart)<.01f,
                "stepping clear spoils stock without recoil or late thrust");
            target[0].Health=default;
            target[0].Feet=here;
            previousThrusts=me.Thrusts;
            me.Pose.Feet=here-Vector3.forward*1.63f;
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.42f);
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.21f);
            if(view) view.Capture("Bayonet");
            Verify(me.Thrusts==previousThrusts+1 && target[0].Health.HP==65 && !target[0].Health.Bullet.Present &&
                !Bag[Inventory.Rifle].Spent,"one loaded thrust deals 35 without a bullet hole");
            yield return new WaitForSeconds(.48f);
            target[0].Health=default;
            target[0].Feet=here;
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            pitch=5;
            testSight=true;
            testGuard=true;
            yield return new WaitForSeconds(.4f);
            Verify(SightingFirearm && !me.Weapon.Guarding,"loaded musket aims instead of guarding");
            if(view) { view.Capture("MusketAim"); yield return new WaitForSeconds(.15f); }
            RequestFirearm(FirearmAction.Fire);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+1 && target[0].Health.HP==100,"musket leaves the barrel before impact");
            yield return new WaitForFixedUpdate();
            Verify(me.Shots==previousShots+1 && Bag[Inventory.Rifle].Spent && target[0].Health.HP==25 &&
                target[0].Health.Bullet.Present,"one aimed shot leaves a wound");
            if(view)
            {
                yield return new WaitForEndOfFrame();
                yield return new WaitForSeconds(GunEffects.FlashAt);
                yield return new WaitForEndOfFrame();
                view.Capture("MusketFire");
                yield return new WaitForSeconds(.17f);
                Verify(me.Display.PowderInBounds(),"musket smoke has visible bounds");
                view.Capture("MusketSmoke");
            }
            yield return new WaitForSeconds(.35f);
            Verify(!SightingFirearm && me.Weapon.Guarding && ThrustDamage(LocalId,Vector3.back)==26 &&
                !Parry(me,Vector3.back),"spent musket guards without aiming or parrying");
            if(view) view.Capture("MusketGuard");
            testSight=testGuard=false;
            RequestFirearm(FirearmAction.Reload);
            Verify(me.Weapon.Remaining==12 && !me.Weapon.Guarding,"twelve second reload drops guard");
            me.Pose.Feet=here-Vector3.forward*1.63f;
            pitch=10;
            yield return new WaitForSeconds(.96f);
            if(view) view.Capture("MusketReload");
            yield return new WaitForSeconds(MusketReload*.69f-.96f);
            if(view) Verify(me.Display.HandlingSound,"ramrod audible during the stroke");
            if(view) view.Capture("MusketRod");
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.12f);
            if(view) Verify(!me.Display.HandlingSound,"thrust stops the ramrod sound");
            yield return new WaitForSeconds(.58f);
            Verify(target[0].Health.Dead && me.Thrusts==previousThrusts+2 && me.Weapon.Remaining==0 &&
                Bag[Inventory.Rifle].Spent && LocalHealth.HP==100,"thrust interrupts reload and finishes target");
            RequestFirearm(FirearmAction.Reload);
            Equip(Inventory.Pistol);
            Verify(Bag[Inventory.Rifle].Spent && me.Weapon.Remaining==0,"switch cancels reload");
            me.Pose.Feet=ChestTestPosition;
            Verify(OpenInventory(true) && MoveItem(Inventory.Rifle,FirstMusket+2) && Chest[5].Spent &&
                MoveItem(FirstMusket+2,Inventory.Rifle) && Bag[Inventory.Rifle].Spent,"stow empty, retrieve empty");
            CloseInventory();
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            Equip(Inventory.Rifle);
            testSight=true;
            RequestFirearm(FirearmAction.Reload);
            yield return new WaitForSeconds(MusketReload-.5f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+1 && Bag[Inventory.Rifle].Spent,"cannot shoot early");
            yield return new WaitForSeconds(.62f);
            RequestFirearm(FirearmAction.Fire);
            Verify(me.Shots==previousShots+2 && Bag[Inventory.Rifle].Spent && Chest[Chest.Armory].Count==balls,"free reload and second shot");
            testSight=false;
            RequestFirearm(FirearmAction.Fire);
            Equip(Inventory.Pistol);
            yield return new WaitForSeconds(.7f);
            Verify(me.Thrusts==previousThrusts+2,"holstering cancels pending hit");
            me.Health.CannonHit(Vector3.right);
            Verify(!ApplyFirearm(LocalId,new FirearmInput { Slot=Inventory.Pistol,Revision=Bag.Revision,
                Action=FirearmAction.Fire,Direction=Vector3.forward,Aiming=true }),"no shots while stunned");
            Leave();
            Verify(Chest[3].Kind==Item.Musket && !Chest[5].Spent && Range.Practice==null,"reset musket stores");
            Debug.Log("Musket test passed");
            Application.Quit();
        }

        // Off the line between the two clients. Only the server needs a
        // practice target. Both clients should see the same stock and kick.
        static Vector3 StockTarget=>new(.04f,DeckLayout.Hold,2.12f);
        void StageStockTarget()
        {
            PracticeOnDeck(false);
            Range.Practice[0].Feet=StockTarget;
        }

        IEnumerator SharedMusket(float limit)
        {
            Verify(crew.Count==2 && OpenInventory(true),"both clients at the chest");
            const int slot=FirstMusket+2;
            Verify(MoveItem(slot,Inventory.Rifle),"request officer musket");
            while((waitingMove || Chest[5].Kind==Item.OfficerMusket) && Time.realtimeSinceStartup<limit) yield return null;
            bool won=Bag[Inventory.Rifle].Kind==Item.OfficerMusket;
            Verify(!waitingMove && Chest[5].Kind==Item.Musket,"shared swap visible");
            CloseInventory();
            var me=crew[LocalId];
            Sailor other=null;
            foreach(var pair in crew) if(pair.Key!=LocalId) other=pair.Value;
            var weapon=won ? me : other;
            command.Yaw=LocalFeet.z<other.Pose.Feet.z ? 0 : 180;
            pitch=11;
            if(won)
            {
                Equip(Inventory.Rifle);
                command.Yaw+=60;
            }
            yield return new WaitForSeconds(.84f);
            Verify(weapon.Weapon.Kind==Item.OfficerMusket && (!view || weapon.Display.Visible),"visible on both clients");
            if(view && !won)
            {
                Verify(weapon.Display.WristGap<.006f,$"other player's musket wrists {weapon.Display.WristGap:F4} m");
                view.Capture("CrewMusket");
            }
            if(won) command.Yaw-=60;
            yield return new WaitForSeconds(.34f);
            if(won)
            {
                testSight=true;
                RequestFirearm(FirearmAction.Fire);
                RequestFirearm(FirearmAction.Fire);
            }
            while((weapon.Shots==0 || !weapon.Weapon.Spent || (won && !Bag[Inventory.Rifle].Spent)) &&
                Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Shots==1 && weapon.Weapon.Spent,"one replicated shot");
            if(won) testGuard=true;
            // Observe the replicated guard before the owner lowers it to
            // attack. Peers may receive the preceding shot on different frames.
            while(!weapon.Weapon.Guarding && Time.realtimeSinceStartup<limit) yield return null;
            yield return new WaitForSeconds(won ? .78f : .26f);
            Verify(weapon.Weapon.Guarding && (!won || !SightingFirearm),"shared empty musket guard");
            if(view && !won)
            {
                Verify(weapon.Display.WristGap<.006f,"both wrists seated on guarding musket");
                view.Capture("CrewMusketGuard");
            }
            // The observer's captures can take longer than the owner's wait.
            // Signal readiness with a replicated draw, as in SharedCutlass.
            if(!won) Equip(2);
            if(won)
            {
                while(other.Weapon.Kind!=Item.Flintlock && Time.realtimeSinceStartup<limit) yield return null;
                Verify(other.Weapon.Kind==Item.Flintlock,"observer saw the empty musket guard");
                testSight=testGuard=false;
                RequestFirearm(FirearmAction.Fire);
                RequestFirearm(FirearmAction.Fire);
            }
            bool sawTrail=false;
            while(weapon.Thrusts==0 && Time.realtimeSinceStartup<limit)
            {
                yield return null;
                if(view && steel.TrailSegments>0) sawTrail=true;
            }
            if(view && HasFlag("-meleeTest")) Verify(sawTrail,"both players see the bayonet trail");
            Verify(weapon.Thrusts==1 && me.Health.HP==100 && other.Health.HP==100,"one thrust, friendly crew safe");
            yield return new WaitForSeconds(.78f);
            if(won) RequestFirearm(FirearmAction.Reload);
            while(weapon.Weapon.Remaining<=0 && Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Weapon.Remaining>0,"reload visible");
            if(view && !won)
            {
                yield return new WaitForSeconds(MusketReload*.71f);
                Verify(weapon.Display.HandlingSound,"hear the other sailor's ramrod");
                Verify(weapon.Display.WristGap<.006f,$"other player loading, wrists {weapon.Display.WristGap:F4} m");
                view.Capture("CrewMusketReload");
            }
            while((weapon.Weapon.Spent || (won && Bag[Inventory.Rifle].Spent)) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(!weapon.Weapon.Spent && weapon.Shots==1 && weapon.Thrusts==1,"shared reload");
            var start=weapon.Pose.Feet;
            if(won)
            {
                command.Yaw=Bearing(StockTarget-start);
                pitch=10;
                testSight=false;
            }
            yield return new WaitForSeconds(.45f);
            if(won) RequestFirearm(FirearmAction.Fire);
            while(!weapon.Weapon.Stock && Time.realtimeSinceStartup<limit) yield return null;
            Verify(weapon.Weapon.Stock && !weapon.Weapon.Spent,"shared stock selection");
            yield return new WaitForSeconds(.13f);
            if(view && !won)
            {
                Verify(weapon.Display.WristGap<.006f,"both wrists seated during stock strike");
                view.Capture("CrewMusketStock");
            }
            yield return new WaitForSeconds(.68f);
            Verify(weapon.Thrusts==2 && weapon.LastHit==PistolSurface.Character &&
                Vector3.Dot(weapon.Pose.Feet-start,(start-StockTarget).normalized)>.12f &&
                me.Health.HP==100 && other.Health.HP==100,"shared stock separates attacker and spares crew");
            Verify(OpenInventory(true),"reopen chest");
            if(won) Verify(MoveItem(Inventory.Rifle,slot),"return musket");
            while((waitingMove || Chest[5].Kind!=Item.OfficerMusket) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Chest[5].Kind==Item.OfficerMusket && !Chest[5].Spent && Chest.Revision==2 &&
                Bag[Inventory.Rifle].Kind==Item.Musket,"exactly one returned, no duplicate");
            Debug.Log("Network musket test passed. Took officer musket "+won);
            yield return new WaitForSeconds(.65f);
            Application.Quit();
        }
    }
}
