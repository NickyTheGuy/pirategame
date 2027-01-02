using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool inspectingWatch;

        // Solo rehearsal only. Keep a hired sailor and the opposing watch
        // in the same light, using the actual grips, kit and firing clocks.
        IEnumerator ReloadDrill()
        {
            inspectingWatch=freeTestCursor=true;
            RefreshCursor();
            GetComponent<GunView>().HideSightForCapture();
            bool audit=HasFlag("-reloadFit"), film=audit && HasFlag("-allFrames");
            if(audit) Time.captureFramerate=30;
            yield return new WaitForSeconds(.45f);
            var stage=new Vector3(.1f,0,-2.48f);
            var face=Quaternion.Euler(0,90,0);
            var frame=new WaitForEndOfFrame();
            var mount=new GameObject("PG-Test hired shipwright").transform;
            mount.SetPositionAndRotation(stage-face*Vector3.right*.64f,face);
            var mate=new PirateModel(2,mount,3);
            var friend=new FirearmView(eyes,new DeckView.Shipmate { Rig=mate,Root=mount },transform);
            var kit=Inventory.Recruit(6);
            Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.FineMusket)),0,kit,Inventory.Rifle),"drill musket");
            var roles=new[]{PatrolRange.WatchRole.Rifleman,PatrolRange.WatchRole.Captain};
            var patrol=new PirateModel[2];
            var sounds=new GunView.RifleReport[2];
            for(int i=0;i<2;i++)
            {
                var role=roles[i];
                var actor=patrol[i]=new PirateModel(PirateModel.British(role),transform,i,duty:role);
                actor.Root.SetPositionAndRotation(stage+face*Vector3.right*.64f,face);
                if(i==1) actor.Issue("Spanish",4);
                sounds[i]=new GunView.RifleReport(transform,actor.DeckGun);
            }
            int frames=0;
            float worst=0;
            float bend=0,twist=0;
            using var mix=film && HasFlag("-soundCheck") ? new CannonPlaytest.Mix("Deck") : null;
            for(int take=0;!audit || take<2;take++)
            {
                bool rifle=take%2==1;
                int key=rifle ? Inventory.Rifle : Inventory.Pistol;
                var held=kit[key].Kind;
                var enemy=patrol[take%2];
                var opponent=FirearmView.Issued(enemy.Kit.Weapon(false),!rifle);
                patrol[1-take%2].Root.gameObject.SetActive(false);
                enemy.Root.gameObject.SetActive(true);
                mate.Dress(kit.Outfit,kit.Stowed(key),kit.Look(key),WardrobeItems.HireFace(2,1));
                int tick=0;
                float t=0;
                bool fired=false;
                while(audit ? tick<540 : t<18)
                {
                    if(!audit && Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                    {
                        Application.Quit();
                        yield break;
                    }
                    var sea=new Ocean.Frame(new Sailing.State{Seconds=100+t});
                    float dt=audit ? 1f/30 : Time.deltaTime;
                    float start=1.9f;
                    float phase=t-start;
                    float remaining=phase>0 ? Mathf.Max(0,ReloadTime(held)-phase) : 0;
                    mate.MovePlayer(Vector3.zero,false);
                    friend.Draw(held,t>=1.16f && phase<ReloadTime(held),remaining,0,2,sea,false);
                    if(!fired && t>=1.16f)
                    {
                        friend.Fire(held,mount.position,face*Vector3.forward,PistolSurface.Air,default,default,sea);
                        fired=true;
                    }
                    const float report=1.64f;
                    float shot=t>=report ? 100+report : 0;
                    bool loading=t>=report && t<report+ReloadTime(opponent);
                    enemy.Pose(loading ? TaskAtSea.LoadMusket : TaskAtSea.Aim,100+t,dt,weapon:opponent,
                        firedAt:shot,actionStart:100+report);
                    sounds[take%2].Draw(eyes.transform,sea,enemy.DeckGun,shot,false,enemy.ReloadPhase,opponent);
                    float Pan(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                    float zoom=Pan(2,3.5f)-Pan(14.8f,17.4f);
                    float angle=8-21*Pan(0,6)+29*Pan(6,14)-9*Pan(14,18);
                    var aim=stage+face*new Vector3(0,1.18f+.072f*zoom,.208f);
                    var eye=aim+face*Quaternion.Euler(0,angle,0)*new Vector3(0,.26f,2.28f-.38f*zoom);
                    eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                    eyes.fieldOfView=44;
                    yield return frame;
                    if(audit)
                    {
                        Verify(mate.Wardrobe.Joined(true) && enemy.Wardrobe.Joined(true),"both weapon hands");
                        Verify(remaining<=0 || mate.Wardrobe.Joined(false),"hire has both wrists");
                        if(t>.2f)
                        {
                            mate.Wardrobe.MeasureWrist(true,ref bend,ref twist);
                            mate.Wardrobe.MeasureWrist(false,ref bend,ref twist);
                            enemy.Wardrobe.MeasureWrist(true,ref bend,ref twist);
                            enemy.Wardrobe.MeasureWrist(false,ref bend,ref twist);
                        }
                        if(friend.CheckGrip(out float distance,out _,out _)) worst=Mathf.Max(worst,distance);
                        if(enemy.ReloadPhase>=ReloadBeat.Draw && enemy.ReloadPhase<=ReloadBeat.Stowed)
                            worst=Mathf.Max(worst,enemy.RodGap);
                        mix?.Render();
                        if(film || tick%45==0) view.Capture($"Take{frames:0000}",1600);
                    }
                    frames++;
                    tick++;
                    t=audit ? tick/30f : t+dt;
                }
                friend.Draw(Item.Empty,false,0,0,0,Sea,false);
            }
            Verify(worst<.003f,"crew rod contact");
            Debug.Log($"PG-Test reload wrist bend {bend:F1} degrees, twist {twist:F1} degrees");
            Verify(bend<50 && twist<40,"crew wrist alignment during reload");
            Debug.Log($"PG-Test crew reload passed {frames} frames, rod {worst*1000:F2} mm");
            Application.Quit();
        }

        // Solo rehearsal. The same render path as the patrol, sampled from
        // known action timestamps. No damage, inventory or network inputs.
        IEnumerator WatchDrill()
        {
            bool audit=HasFlag("-watchFit");
            inspectingWatch=freeTestCursor=true;
            RefreshCursor();
            GetComponent<GunView>().HideSightForCapture();
            yield return new WaitForSeconds(.4f);
            var roles=new[]{PatrolRange.WatchRole.Captain,PatrolRange.WatchRole.Gunner,
                PatrolRange.WatchRole.Shipwright,PatrolRange.WatchRole.Rifleman};
            var models=new PirateModel[4];
            var reports=new GunView.RifleReport[4];
            var readyLocks=new Quaternion[4];
            var touched=new bool[4];
            var frame=new WaitForEndOfFrame();
            var stage=new Vector3(.10f,0,-2.48f);
            var facing=Quaternion.Euler(0,90,0);
            int fleet=0,tier=0,focus=-1;
            float t=0,orbit=0,zoom=1,peak=0,worstRod=0,worstAim=0;
            bool paused=false;
            int samples=0,rods=0;
            float bend=0,twist=0;
            float bladeBend=0,bladeTwist=0;
            for(int i=0;i<4;i++)
            {
                var m=models[i]=new PirateModel(PirateModel.British(roles[i]),transform,i,duty:roles[i]);
                m.Root.SetPositionAndRotation(stage+facing*new Vector3((1.5f-i)*1.105f,0,0),facing);
                reports[i]=new GunView.RifleReport(transform,m.DeckGun);
            }
            void Dress()
            {
                foreach(var m in models) m.Issue(fleet==0 ? "British" : "Spanish",1+3*tier);
                Debug.Log("PG-Test 02U "+models[0].Kit.Current.fleet+" tier "+(tier+1));
            }
            int lastFocus=-1;
            void CameraAt(int selected,float spin,float distance)
            {
                if(lastFocus!=selected)
                {
                    for(int i=0;i<4;i++)
                        foreach(var r in models[i].Root.GetComponentsInChildren<Renderer>(true))
                            r.forceRenderingOff=selected>=0 && selected!=i;
                    lastFocus=selected;
                }
                var point=selected<0 ? stage+Vector3.up*.942f :
                    models[selected].Root.position+facing*new Vector3(.06f,1.212f,.23f);
                var ray=Quaternion.Euler(0,spin,0)*(selected<0 ? new Vector3(.08f,.95f,4.08f) :
                    new Vector3(.95f,.136f,1.51f));
                eyes.transform.position=point+facing*ray*distance;
                eyes.transform.rotation=Quaternion.LookRotation(point-eyes.transform.position);
                eyes.fieldOfView=selected<0 ? 38 : 47;
                // Keep the near shrouds out of the group view from outside the rail.
                eyes.nearClipPlane=selected<0 ? Mathf.Max(.045f,ray.magnitude*distance-2.08f) : .035f;
            }
            void Shoot(string label,int slot,float yaw,float dist)
            {
                CameraAt(slot,yaw,dist);
                view.Capture("PG-Test-"+label,1600);
            }
            var marks=new[]{.55f,1.58f,2.09f,2.4f,3.1f,4.72f,5.76f,7.52f,8.8f,10.41f,11.8f,13.41f,15.2f,16.87f,17.79f,18.13f,18.5f,19.29f,19.75f,20.45f,21.45f,22.18f};
            int sample=0,round=0;
            while(true)
            {
                var k=Keyboard.current;
                float dt=audit ? .05f : Mathf.Min(Time.unscaledDeltaTime,.06f);
                if(!audit && k!=null && Application.isFocused)
                {
                    if(k.escapeKey.wasPressedThisFrame){Application.Quit();yield break;}
                    if(k.spaceKey.wasPressedThisFrame) paused=!paused;
                    if(k.rKey.wasPressedThisFrame) t=0;
                    if(k.fKey.wasPressedThisFrame) {fleet=1-fleet;Dress();lastFocus=-2;}
                    if(k.tKey.wasPressedThisFrame) {tier=(tier+1)%3;Dress();lastFocus=-2;}
                    if(k.tabKey.wasPressedThisFrame){focus=-1;orbit=0;zoom=1;}
                    for(int i=0;i<4;i++)
                        if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){focus=i;orbit=0;zoom=1;}
                    if(k.aKey.isPressed) orbit-=dt*52;
                    if(k.dKey.isPressed) orbit+=dt*52;
                    float wheel=Mouse.current?.scroll.ReadValue().y ?? 0;
                    zoom=Mathf.Clamp(zoom+dt*((k.sKey.isPressed ? 1 : 0)-(k.wKey.isPressed ? 1 : 0))*.7f-
                        Mathf.Sign(wheel)*Mathf.Min(.09f,Mathf.Abs(wheel)*.003f),.35f,1.65f);
                }
                if(paused) dt=0;
                t+=dt;
                if(t>=22.6f)
                {
                    t=0;
                    if(++round==6 && audit) break;
                    tier=(tier+1)%3;
                    if(tier==0) fleet=1-fleet;
                    Dress();
                    lastFocus=-2;
                    sample=0;
                }
                // The drill suspends the helm update. Drive reports from
                // the same clock as recoil even while Sea.Time is frozen.
                var stageFrame=new Ocean.Frame(new Sailing.State{Seconds=100+t});
                for(int i=0;i<4;i++)
                {
                    var m=models[i];
                    bool rifle=i==3;
                    float fire=2+i*.18f;
                    float age=t-fire;
                    var task=t<.71f ? TaskAtSea.Kneel : t<.71f+Boarding.RiseSeconds ? TaskAtSea.Rise : TaskAtSea.Aim;
                    float started=task==TaskAtSea.Rise ? .71f : 0;
                    if(age>=.36f && age<(rifle ? MusketReload : ReloadSeconds))
                    {
                        task=TaskAtSea.LoadMusket;started=fire;
                    }
                    if(t>=17.74f && t<21.78f)
                    {
                        started=t<19.31f ? 17.74f : t<20.72f ? 19.31f : 20.72f;
                        task=t<18.52f ? TaskAtSea.Fence : t<19.31f ? TaskAtSea.Block :
                            t<20.72f ? rifle ? TaskAtSea.Thrust : i==2 ? TaskAtSea.Chop :
                            i==1 ? TaskAtSea.Backcut : TaskAtSea.Slash : TaskAtSea.Fence;
                    }
                    var kind=FirearmView.Issued(m.Kit.Weapon(false),rifle);
                    var watch=new PatrolRange.Watchman{Role=roles[i],Weapon=kind,Action=task};
                    m.Pose(task,100+t,dt,weapon:watch.InHand(true),firedAt:age>=0 ? 100+fire : 0,
                        actionStart:100+started,bladeSpace:1.92f);

                    bool visible=focus<0 || focus==i;
                    if(!audit) reports[i].Draw(eyes.transform,stageFrame,visible && m.GunDrawn ? m.DeckGun : null,
                        age>=0 ? 100+fire : 0,false,visible ? m.ReloadPhase : 0,watch.Weapon);
                }
                if(focus>=0 && (t>=17.74f && t<18.2f || t>=21.78f && t<22.2f)) lastFocus=-2;
                CameraAt(focus,orbit,zoom);
                yield return frame;
                if(!audit) continue;
                for(int i=0;i<4;i++)
                {
                    var m=models[i];
                    Verify(m.Kit.Current.tier==tier+1 && m.Kit.clothing.enabled,"tier or renderer");
                    Verify(m.Kit.clothing.sharedMesh.name.StartsWith(m.Kit.Current.id),"outfit FBX binding");
                    Verify(m.GunDrawn!=m.BladeDrawn && m.Kit.Held,"one visible weapon");
                    if(m.GunDrawn)
                    {
                        var cock=m.Kit.Held.transform.Find("Cock").localRotation;
                        if(t>1.35f && t<1.96f)
                        {
                            Verify(m.TriggerGap<.002f,"hand on authored trigger wrist");
                            if(i==3)
                            {
                                worstAim=Mathf.Max(worstAim,ReadyMusketGap(m));
                                Verify(worstAim<.015f,"watch support hand on the fore-end");
                            }
                        }
                        // The rifleman keeps the stock for the block, thrust
                        // and recovery while the others switch to a blade.
                        if(t>1.35f && (t<17.74f || i==3))
                        {
                            m.Wardrobe.MeasureWrist(true,ref bend,ref twist);
                            m.Wardrobe.MeasureWrist(false,ref bend,ref twist);
                        }
                        if(t<.2f){readyLocks[i]=cock;touched[i]=false;}
                        if(Quaternion.Angle(readyLocks[i],cock)>15) touched[i]=true;
                        if(t>22.2f) Verify(touched[i] && Quaternion.Angle(readyLocks[i],cock)<1,"fired and reset the lock");
                    }
                    if(m.BladeDrawn) m.Wardrobe.MeasureWrist(true,ref bladeBend,ref bladeTwist);
                    Verify(i!=3 || m.MusketDrawn && m.Kit.Held.transform.Find("Bayonet"),"fixed bayonet");
                    Verify(m.Wardrobe.Joined(true) && (i!=3 && m.ReloadPhase==0 || m.Wardrobe.Joined(false)),"hand seated");
                    if(t>=18.1f && t<21.7f) Verify(i==3 || m.BladeDrawn,"switched at belt");
                    if(t>22.1f) Verify(m.GunDrawn,"redrew firearm");
                    if(m.ReloadPhase>=ReloadBeat.Draw && m.ReloadPhase<=ReloadBeat.Stowed)
                    {
                        worstRod=Mathf.Max(worstRod,m.RodGap);
                        Verify(m.RodGap<.003f,"loading grip on ramrod");
                        rods++;
                    }
                    peak=Mathf.Max(peak,m.WatchGap);
                    samples++;
                }
                if(sample<marks.Length && t>=marks[sample])
                {
                    var label=(fleet==0 ? "B" : "S")+(tier+1);
                    if(sample==1 || sample==0 || sample==16 || sample==18) Shoot(label+"-"+sample,-1,0,1);
                    if(round==0 || round==5)
                    {
                        Shoot(label+"-R"+sample,3,-94,.86f);
                        Shoot(label+"-C"+sample,0,40,.84f);
                    }
                    sample++;
                }
            }
            Debug.Log($"PG-Test watch worst aimed grip {worstAim*1000:F3} mm");
            Debug.Log($"PG-Test watch firearm wrist bend {bend:F1} degrees, twist {twist:F1} degrees");
            Verify(bend<50 && twist<40,"watch firearm wrist alignment");
            Debug.Log($"PG-Test watch blade wrist bend {bladeBend:F1} degrees, twist {bladeTwist:F1} degrees");
            Verify(bladeBend>0 && bladeBend<45 && bladeTwist<30,"watch blade wrist alignment");
            Debug.Log($"PG-Test watch passed {samples} actor poses, {rods} tool contacts, wrist {peak*1000:F3} mm, rod {worstRod*1000:F3} mm");
            Application.Quit();
        }
    }
}
