using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool testSight;

        IEnumerator PistolTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+55+3*ReloadSeconds;
            while((Bag==null || !crew.ContainsKey(LocalId) || (!solo && crew.Count<2)) &&
                  Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && (solo || crew.Count>=2),"pistol crew joined");
            foreach(bool rifle in new[]{false,true})
            {
                var flash=new PowderKick(GunEffects.FlashAt,rifle);
                var impulse=new PowderKick(GunEffects.FlashAt+.044f,rifle);
                var high=new PowderKick(GunEffects.FlashAt+.1f,rifle);
                var catchUp=new PowderKick(GunEffects.FlashAt+.36f,rifle);
                var rest=new PowderKick(GunEffects.FlashAt+.56f,rifle);
                Verify(flash.slide==0 && flash.rise==0 && impulse.slide>.99f && high.rise>impulse.rise &&
                    high.brace>impulse.brace && catchUp.rise<0 && rest.slide==0 && rest.rise==0 && rest.roll==0,
                    "recoil follows flash and settles without aim drift");
            }
            var me=crew[LocalId];
            if(view && HasFlag("-impactStudy"))
            {
                yield return ImpactStudy();
                yield break;
            }
            if(solo && view && HasFlag("-handFit"))
            {
                yield return HandFit();
                yield break;
            }
            if(solo && view && HasFlag("-crewStudy"))
            {
                yield return CrewStudy();
                yield break;
            }
            if(solo && view && (HasFlag("-actionClip") || HasFlag("-powderFrames")))
            {
                yield return PowderCheck();
                yield break;
            }
            var set=new[]{Item.Flintlock,Item.FineFlintlock,Item.OfficerFlintlock};
            int[] keys={Inventory.Pistol,Inventory.BaseKeys,Inventory.BaseKeys+1};
            yield return new WaitForSeconds(.8f);
            for(int i=0;i<3;i++)
                Verify(Bag[keys[i]].Kind==set[i] && !Bag[keys[i]].Spent,"fresh key "+(keys[i]+1));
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
                Verify(!ApplyFirearm(LocalId,new FirearmInput{Action=FirearmAction.Select,Slot=Inventory.PackStart}),"pack key");
            }
            for(int i=0;i<keys.Length;i++)
            {
                int key=keys[i];
                pitch=key==2?12:5;
                command.Yaw=key==2?270:8;
                Equip(key);
                yield return new WaitForSeconds(.55f);
                Verify(InHand==set[i] && (!view || me.Display.Visible && me.Display.Shown==InHand),"draw "+key);
                if(view && solo && i==0)
                {
                    InMenu=true;
                    yield return new WaitForEndOfFrame();
                    Verify(GripVisible && me.Display.Shown==InHand,"grip visible in pause exposure");
                    InMenu=false;
                    yield return new WaitForEndOfFrame();
                    Verify(GripVisible && me.Display.Shown==InHand,"grip visible after interrupted pause");
                }
                if(view && solo) view.Capture("Draw"+(key+1));
                if(solo && view && i==2)
                {
                    testSight=true;
                    yield return new WaitForSeconds(.3f);
                    view.Capture("PistolAim");
                }
                if(solo && view && i==1)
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
                if(view && solo)
                {
                    yield return new WaitForSeconds(GunEffects.FlashAt);
                    yield return new WaitForEndOfFrame();
                    view.Capture("Fire"+(key+1));
                }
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
                if(view && solo && i==2) view.Capture("Spent");
                RequestFirearm(FirearmAction.Fire);
                yield return new WaitForSeconds(.15f);
                Verify(me.Shots==before+1 && Bag[key].Spent,"cannot shoot empty");
                if(solo && key==2)
                {
                    RequestFirearm(FirearmAction.Reload);
                    Verify(me.Weapon.Remaining>0,"reload starts");
                    Equip(key);
                    Verify(me.Weapon.Remaining==0 && Bag[key].Spent,"holster interrupts");
                    Verify(OpenInventory(false) && MoveItem(key,FreePack) && Bag[FreePack].Spent &&
                        MoveItem(FreePack,key) && Bag[key].Spent,"spent pistol follows moves");
                    CloseInventory();
                    Equip(key);
                    Verify(!ApplyFirearm(LocalId,new FirearmInput{Action=FirearmAction.Reload,Slot=key,
                        Revision=Bag.Revision-1}),"stale request");
                }
                RequestFirearm(FirearmAction.Reload);
                if(solo) Verify(me.Weapon.Remaining==15,"fifteen second pistol reload");
                yield return new WaitForSeconds(.5f);
                if(view && solo && i==2) view.Capture("Reload");
                RequestFirearm(FirearmAction.Fire);
                Verify(Bag[key].Spent,"unavailable during reload");
                if(solo)
                {
                    yield return new WaitForSeconds(ReloadSeconds-1);
                    RequestFirearm(FirearmAction.Fire);
                    Verify(me.Shots==before+1 && Bag[key].Spent,"blocked just before pistol is ready");
                }
                while(Bag[key].Spent && Time.realtimeSinceStartup<limit) yield return null;
                Verify(!Bag[key].Spent && me.Shots==before+1,"free reload");
                if(!solo && view && i==1)
                {
                    foreach(var entry in crew)
                        if(entry.Key!=LocalId)
                        {
                            var peer=entry.Value;
                            Verify(peer.Display!=null && peer.Display.Visible,"remote gun visible");
                            Verify(peer.Display.WristGap<.006f,$"other player pistol wrist {peer.Display.WristGap:F4} m");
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
                Verify(OpenInventory(true) && MoveItem(Inventory.Personal+Chest.Armory,FreePack,true),"carry ammunition");
                CloseInventory();
                me.Pose.Feet=original;
                RequestFirearm(FirearmAction.Fire);
                Verify(me.Shots==4 && Bag[keys[2]].Spent,"second shot after reload");
                me.Pose.Feet=ChestTestPosition;
                int spare=0;
                while(spare<Chest.Armory && !Chest[spare].Empty) spare++;
                Verify(spare<Chest.Armory && OpenInventory(true) && MoveItem(keys[2],Inventory.Personal+spare) &&
                    Chest[spare].Spent && Equipped==-1 && MoveItem(Inventory.Personal+spare,keys[2]) && Bag[keys[2]].Spent,
                    "stowing holsters the pistol and preserves its empty chamber");
                CloseInventory();
                me.Pose.Feet=original;
                Equip(keys[2]);
                RequestFirearm(FirearmAction.Reload);
                if(view)
                {
                    yield return new WaitForSeconds(.93f);
                    Equip(keys[2]);
                    yield return new WaitForEndOfFrame();
                    Verify(!WeaponDrawn && me.Weapon.Remaining==0 && Bag[keys[2]].Spent &&
                        !me.Display.HandlingSound && (me.Display.Stowing || !me.Display.Visible || me.Display.Resting),
                        "abort the reload immediately while the hands lower");
                    yield return new WaitForSeconds(.24f);
                    Verify(!me.Display.Stowing,"interrupted reload finishes lowering");
                    Equip(keys[2]);
                    RequestFirearm(FirearmAction.Reload);
                }
                yield return new WaitForSeconds(ReloadSeconds+.15f);
                Verify(!Bag[keys[2]].Spent && Bag[FreePack].Count==1 && Chest[Chest.Armory].Count==balls-1,"ammo untouched");
                Equip(keys[2]);
                yield return null;
                Verify(!WeaponDrawn && (!view || !me.Display.Visible || me.Display.Stowing || me.Display.Resting),
                    "stowing a spare clears its slot immediately");
                yield return new WaitForSeconds(.24f);
                Verify(!view || !me.Display.Visible || me.Display.Resting && Stack.IsMusket(me.Display.Shown),"holster");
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

        // Check the actual rendered skeleton after LateUpdate, including a
        // reload interrupted by holstering, independently of the pose driver.
        IEnumerator HandFit()
        {
            yield return new WaitForSeconds(.65f);
            GetComponent<GunView>().HideSightForCapture();
            var frame=new WaitForEndOfFrame();
            var actor=view.MakeSailor(1,new Vector3(.55f,0,-1.46f));
            actor.Root.rotation=Quaternion.Euler(0,196,0);
            var gun=new FirearmView(eyes,actor,transform);
            var rig=actor.Rig.Wardrobe;
            var body=rig.Clothes.Surface;
            var mesh=body.sharedMesh;
            var bones=body.bones;
            Transform Joint(string name)=>System.Array.Find(bones,b=>b.name==name);
            var right=Joint("RightHand");
            var left=Joint("LeftHand");
            var index=Joint("RightIndexDistal");
            var middle=Joint("RightMiddleIntermediate");
            // Fingers keep moving at rest. Compare against the same unarmed
            // pose on this frame, including the breathing phase of the hand.
            var free=view.MakeSailor(1,actor.Root.position+Vector3.down*40);
            var reference=System.Array.Find(free.Rig.Wardrobe.Clothes.Surface.bones,
                b=>b.name=="RightMiddleIntermediate");
            var grip=actor.Root.Find("Firearm grip");
            void CloseUp(string name,Vector3 focus,Vector3 offset) =>
                CrewPlaytest.Picture(view,name,focus+actor.Root.rotation*offset,focus,1280);
            void Pose(Item kind,float remaining=0)
            {
                actor.Rig.MovePlayer(Vector3.zero,false);
                free.Rig.MovePlayer(Vector3.zero,false);
                gun.Draw(kind,remaining>0,remaining,0,0,Sea,false);
            }
            for(int face=0;face<rig.Clothes.portraits.Length;face++)
            {
                rig.Wear(Bag.Attire,face);
                free.Rig.Wardrobe.Wear(Bag.Attire,face);
                Pose(Item.Empty);
                yield return frame;
                var rest=middle.localRotation;
                var skin=body.sharedMaterial;
                bool photo=face==3 || face==5;
                if(photo) CloseUp("Rest"+face,right.position+right.up*.087f,new(.37f,.024f,.11f));
                foreach(var kind in new[]{Item.Flintlock,Item.Musket})
                {
                    bool longArm=Stack.IsMusket(kind);
                    float age=0;
                    do { Pose(kind); age+=Time.deltaTime; yield return frame; } while(age<.25f);
                    void Check(bool both)
                    {
                        Verify(body.enabled && body.sharedMesh==mesh && body.sharedMaterial==skin &&
                            skin==rig.Clothes.portraits[face],"same 02U body and skin through draw");
                        Verify(rig.Joined(true) && rig.Joined(false)==both && right.localScale==Vector3.one &&
                            left.localScale==Vector3.one && right.IsChildOf(rig.transform),"full size wrists");
                    }
                    Check(longArm);
                    Verify(Quaternion.Angle(middle.localRotation,rest)>15,"fingers closed");
                    var tip=grip.InverseTransformPoint(index.position+index.up*.016f);
                    var trigger=longArm ? new Vector3(0,-.027f,.080f) : new Vector3(0,.016f,.071f);
                    Verify(Vector3.Distance(tip,trigger)<.012f,"index pad at trigger");
                    Debug.Log($"PG-Test hand {face} {kind} index {tip.ToString("F4")} wrist {grip.InverseTransformPoint(right.position).ToString("F4")}");
                    if(photo)
                    {
                        var focus=grip.TransformPoint(.01f,longArm ? -.022f : 0,0);
                        CloseUp(kind+"Grip"+face,focus,new(.39f,-.116f,.086f));
                        CloseUp(kind+"Palm"+face,focus,new(-.38f,.104f,.06f));
                        if(longArm) CloseUp("Support"+face,grip.TransformPoint(0,.02f,.393f),new(-.32f,.04f,.17f));
                    }
                    foreach(float phase in new[]{.25f,.62f,.7f,.85f})
                    {
                        Pose(kind,ReloadTime(kind)*(1-phase));
                        yield return frame;
                        Check(true);
                        if(photo) CloseUp(kind+"Load"+face+"-"+Mathf.RoundToInt(phase*100),
                            (longArm ? right : left).position+(longArm ? right : left).up*.08f,
                            new(longArm ? .36f : -.36f,.08f,.24f));
                    }
                    Pose(Item.Empty);
                    yield return frame;
                    Verify(!rig.Joined(true) && !rig.Joined(false) && Quaternion.Angle(middle.localRotation,reference.localRotation)<.1f &&
                        body.sharedMesh==mesh && body.sharedMaterial==skin && right.localScale==Vector3.one,
                        "release on interrupted reload");
                }
            }
            gun.Dispose();
            Destroy(free.Root.gameObject);
            Destroy(actor.Root.gameObject);
            Debug.Log("PG-Test hand fit passed");
            Application.Quit();
        }

        // Photograph the same player and equipment that a second client sees.
        IEnumerator CrewStudy()
        {
            yield return new WaitForSeconds(.65f);
            var frame=new WaitForEndOfFrame();
            var actor=view.MakeSailor(2,new Vector3(-.3f,0,-1.65f));
            var gun=new FirearmView(eyes,actor,transform);
            var mates=new PirateModel[4];
            for(int i=0;i<4;i++) mates[i]=new PirateModel(i,transform,i+1);
            void Shot(string name,Vector3 eye,Vector3 focus)
            {
                CrewPlaytest.Picture(view,name,actor.Root.TransformPoint(eye),actor.Root.TransformPoint(focus));
            }
            actor.Root.SetPositionAndRotation(new Vector3(-.45f,0,-4.76f),Quaternion.Euler(0,90,0));
            for(int i=0;i<4;i++)
            {
                var mate=mates[i];
                mate.Root.SetPositionAndRotation(actor.Root.TransformPoint(-(i+1)*.875f,0,0),actor.Root.rotation);
                mate.Pose(TaskAtSea.Ready,2.5f-i*1.18f,.2f);
            }
            yield return frame;
            Shot("Line",new Vector3(-1.75f,1.15f,2.63f),new Vector3(-1.75f,.91f,0));
            for(int i=0;i<=4;i++)
            {
                float x=-i*.875f;
                Shot("Face"+i,new Vector3(x+.17f,1.47f,.69f),new Vector3(x,1.412f,.04f));
            }
            foreach(var mate in mates) Destroy(mate.Root.gameObject);
            actor.Root.SetPositionAndRotation(new Vector3(.55f,0,-1.46f),Quaternion.Euler(0,196,0));
            yield return frame;
            Shot("Player",new Vector3(.64f,1.13f,1.81f),new Vector3(0,.902f,0));
            int num=0;
            float worst=0;
            foreach(var kind in new[]{Item.Flintlock,Item.FineFlintlock,Item.OfficerFlintlock,
                Item.Musket,Item.FineMusket,Item.OfficerMusket})
            {
                bool musket=Stack.IsMusket(kind);
                for(int i=0;i<18;i++)
                {
                    actor.Rig.MovePlayer(Vector3.zero,false);
                    gun.Draw(kind,false,0,0,0,Sea,false);
                    worst=Mathf.Max(worst,gun.WristGap);
                    yield return frame;
                }
                var focus=musket ? new Vector3(.174f,1.265f,.354f) : new Vector3(.244f,1.383f,.544f);
                Shot("Hold"+num,new Vector3(1.29f,1.48f,1.18f),new Vector3(.08f,1.29f,.419f));
                Shot("Trigger"+num,focus+new Vector3(.39f,-.116f,.086f),focus);
                if(musket)
                    Shot("Stock"+num,new Vector3(-.204f,1.476f,.914f),new Vector3(.115f,1.291f,.652f));
                else Shot("Stock"+num,focus+new Vector3(-.38f,.104f,.06f),focus);
                if(num==0 || num==3)
                {
                    for(int j=1;j<=10;j++)
                    {
                        actor.Rig.MovePlayer(Vector3.zero,false);
                        gun.Draw(kind,true,ReloadTime(kind)*(1-j*.095f),0,0,Sea,false);
                        worst=Mathf.Max(worst,gun.WristGap);
                        yield return frame;
                        Shot($"Reload{num}-{j}",new Vector3(1.26f,1.53f,1.18f),new Vector3(.08f,1.27f,.32f));
                    }
                }
                gun.Draw(Item.Empty,false,0,0,0,Sea,false);
                Verify(!gun.Visible,"holster player weapon");
                num++;
            }
            actor.Rig.MovePlayer(Vector3.zero,false);
            yield return frame;
            Shot("Holstered",new Vector3(.57f,1.05f,1.24f),new Vector3(0,1.2f,0));
            gun.Dispose();
            Destroy(actor.Root.gameObject);
            Verify(worst<.006f,$"maximum player wrist gap {worst:F4} m");
            Debug.Log($"Crew study passed, maximum wrist gap {worst*1000:F2} mm");
            Application.Quit();
        }

        IEnumerator PowderCheck()
        {
            var me=crew[LocalId];
            WalkToChest();
            Verify(OpenInventory(true) && MoveItem(FirstMusket+2,Inventory.Rifle),"pick up musket for capture");
            CloseInventory();
            me.Pose.Feet=DeckLayout.Spawn(LocalId);
            pitch=6;
            command.Yaw=270;
            if(HasFlag("-powderFrames"))
            {
                Equip(Inventory.Rifle);
                testSight=true;
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=-1;
                yield return new WaitForSeconds(1);
                // A hidden batch player can skip camera rendering. Draw to a
                // fixed target and read a pixel to wait for actual GPU work.
                var prior=eyes.targetTexture;
                var target=RenderTexture.GetTemporary(1280,720,24);
                var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
                var endOfFrame=new WaitForEndOfFrame();
                eyes.targetTexture=target;
                var powder=transform.Find("Powder and impact").GetComponent<MeshRenderer>();
                double Sample(bool visible)
                {
                    powder.enabled=visible;
                    var active=RenderTexture.active;
                    double begin=Time.realtimeSinceStartupAsDouble;
                    eyes.Render();
                    RenderTexture.active=target;
                    pixel.ReadPixels(new Rect(640,360,1,1),0,0,false);
                    RenderTexture.active=active;
                    return (Time.realtimeSinceStartupAsDouble-begin)*1000;
                }
                // Pair identical poses and reverse the order on alternate
                // frames so waves, changing GPU clocks and first-pass work
                // don't systematically favor one sample.
                const int pairs=600;
                var clear=new double[pairs];
                var fired=new double[pairs];
                var cost=new double[pairs];
                float next=Time.time;
                for(int i=-60;i<pairs;i++)
                {
                    if(Time.time>=next)
                    {
                        me.Display.Fire(InHand,eyes.transform.position,eyes.transform.forward,
                            PistolSurface.Air,default,default,Sea,audible:false);
                        next=Time.time+1;
                    }
                    yield return endOfFrame;
                    bool first=(i&1)==0;
                    double a=Sample(first), b=Sample(!first);
                    powder.enabled=true;
                    if(i<0) continue;
                    fired[i]=first ? a : b;
                    clear[i]=first ? b : a;
                    cost[i]=fired[i]-clear[i];
                }
                System.Array.Sort(clear);
                System.Array.Sort(fired);
                System.Array.Sort(cost);
                Debug.Log($"Powder trial {target.width}x{target.height} render + readback {SystemInfo.graphicsDeviceName} " +
                    $"pairs={pairs} median/p95 ms hidden={clear[pairs/2]:F3}/{clear[pairs*95/100]:F3} " +
                    $"visible={fired[pairs/2]:F3}/{fired[pairs*95/100]:F3} paired median change={cost[pairs/2]:F3}ms");
                eyes.targetTexture=prior;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixel);
            }
            else
            {
                const int fps=30;
                Time.captureFramerate=fps;
                bool film=HasFlag("-allFrames");
                bool listen=HasFlag("-soundCheck");
                if(listen) Verify(AudioRenderer.Start(),"start in-game audio capture");
                int rate=AudioSettings.outputSampleRate;
                int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
                using var mix=listen ? new System.IO.BinaryWriter(System.IO.File.Create($"Flintlocks-{rate}-{channels}.f32")) : null;
                int samples=0;
                float peak=0;
                int frame=0;
                foreach(int slot in new[]{Inventory.BaseKeys,Inventory.Rifle})
                {
                    Equip(slot);
                    yield return new WaitForSeconds(.4f);
                    bool musket=Stack.IsMusket(InHand);
                    float duration=ReloadTime(InHand);
                    int grips=0;
                    float gap=0,tilt=0,step=0;
                    float sleeveGap=1;
                    string nearest="";
                    var priorGrip=Quaternion.identity;
                    int length=Mathf.RoundToInt((duration+(listen && musket ? 4.25f : 2.8f))*fps);
                    for(int i=0;i<length;i++)
                    {
                        if(musket && i==6) testSight=true;
                        if(i==21 || i==(duration+2)*fps) RequestFirearm(FirearmAction.Fire);
                        if(i==45) testSight=false;
                        if(i==54) RequestFirearm(FirearmAction.Reload);
                        if(i==54+(int)duration*fps && musket) testSight=true;
                        yield return new WaitForEndOfFrame();
                        if(musket)
                        {
                            float distance=me.Display.SleeveClearance(out string part);
                            if(distance<sleeveGap) { sleeveGap=distance; nearest=part+" at "+i; }
                        }
                        if(me.Display.CheckGrip(out float offset,out float angle,out var orientation))
                        {
                            if(grips++>0) step=Mathf.Max(step,Quaternion.Angle(priorGrip,orientation));
                            priorGrip=orientation;
                            gap=Mathf.Max(gap,offset);
                            tilt=Mathf.Max(tilt,angle);
                        }
                        if(listen)
                        {
                            int count=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                            using var pcm=new Unity.Collections.NativeArray<float>(count,Unity.Collections.Allocator.Temp);
                            Verify(count>0 && AudioRenderer.Render(pcm),"render firearm audio");
                            for(int j=0;j<count;j++)
                            {
                                peak=Mathf.Max(peak,Mathf.Abs(pcm[j]));
                                mix.Write(pcm[j]);
                            }
                            samples+=count;
                        }
                        if(film || i%9==0 || (i>=21 && i<30))
                            view.Capture("Action"+(frame++).ToString("D4"));
                    }
                    Debug.Log($"Rod grip {InHand} frames {grips} drift {gap*1000:F3} mm tilt {tilt:F3} deg step {step:F1} deg");
                    if(musket)
                    {
                        Debug.Log($"Musket sleeve clearance {sleeveGap*1000:F1} mm {nearest}");
                        Verify(sleeveGap>0,"musket reload clears both forearms");
                    }
                    Verify(grips>duration*fps*.38f && gap<.001f && tilt<.1f,"maintain contact through both rod turns");
                    Verify(Bag[slot].Spent && me.Shots==(musket ? 4 : 2),$"fire again after visible reload {InHand} {me.Shots} shots");
                }
                if(listen)
                {
                    AudioRenderer.Stop();
                    Debug.Log($"Audio captured {samples} samples {rate} Hz {channels} channels peak {peak}");
                    Verify(peak>.1f && peak<1,"audible, unclipped solo firearms");
                }
                Debug.Log("Action frames captured "+frame);
            }
            Application.Quit();
        }
    }
}
