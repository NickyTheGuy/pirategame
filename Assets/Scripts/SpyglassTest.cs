using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Two clients on a dedicated server. A small turn by the observer
        // acknowledges each rendered pose, so a slow capture cannot miss a step.
        IEnumerator SpyglassCrewTest()
        {
            helmTest=freeTestCursor=true;
            float limit=Time.realtimeSinceStartup+90;
            bool Joined() => Bag!=null && crew.ContainsKey(1) && crew.ContainsKey(2);
            while(!Joined() && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Joined(),"both spyglass players on deck");
            const float facing=273, pan=2;
            var mate=crew[LocalId==1 ? 2UL : 1UL];
            if(LocalId==1)
            {
                command.Yaw=27;
                pitch=-4;
                IEnumerator Seen(int step)
                {
                    float heading=facing+step*pan;
                    while(mate.Pose.Yaw!=heading && Time.realtimeSinceStartup<limit) yield return null;
                    Verify(mate.Pose.Yaw==heading,"crew saw spyglass step "+step);
                }
                Equip(0);
                yield return Seen(1);
                testSight=testGuard=true;
                yield return Seen(2);
                testSight=testGuard=false;
                yield return Seen(3);
                Equip(0);
                yield return Seen(4);
            }
            else
            {
                // Keep the observer's resting musket outside the shot.
                yield return MoveTestGear(Inventory.Rifle,FreePack,Item.Musket,limit);
                SetWalkFov(55);
                command.Yaw=facing;
                pitch=11;
                var rig=mate.Figure.Rig.Wardrobe;
                Verify(rig,"spyglass crew model loaded");
                var end=new WaitForEndOfFrame();
                IEnumerator Observe(string pose,bool carrying,bool raised)
                {
                    bool Arrived() => mate.Weapon.Kind==Item.Empty && !mate.Weapon.Guarding &&
                        mate.Weapon.Tool==(carrying ? Item.Spyglass : Item.Empty) && mate.Weapon.GlassRaised==raised &&
                        rig.GlassVisible==carrying && (!carrying || (raised ? rig.GlassLift>=.999f : rig.GlassLift<=.001f));
                    do { yield return end; } while(!Arrived() && Time.realtimeSinceStartup<limit);
                    Verify(Arrived(),"remote spyglass "+pose);
                    if(carrying)
                    {
                        yield return new WaitForSeconds(.4f);
                        yield return end;
                        Verify(Arrived() && !GripVisible,"clear view of crew spyglass "+pose);
                        view.Capture("SpyglassCrew"+pose,1920);
                    }
                    command.Yaw+=pan;
                }
                yield return Observe("Ready",true,false);
                yield return Observe("Look",true,true);
                yield return Observe("Lowered",true,false);
                yield return Observe("Stowed",false,false);
                yield return new WaitForSecondsRealtime(1);
            }
            Debug.Log("Network spyglass test passed");
            Application.Quit();
        }

        // -solo -spyglassTest. Drive the same right-button state as the
        // firearm checks. Physical mouse motion must not end a recorded hold.
        IEnumerator SpyglassTest()
        {
            helmTest=freeTestCursor=true;
            command.Yaw=276;
            pitch=-5;
            yield return new WaitForSecondsRealtime(.6f);
            Verify(Application.isFocused,"spyglass test needs a focused player");
            const int fps=60;
            Time.captureFramerate=fps;
            int raise=Mathf.CeilToInt(fps*SpyglassView.RaiseSeconds)+1;
            int lower=Mathf.CeilToInt(fps*SpyglassView.LowerSeconds)+1;
            var end=new WaitForEndOfFrame();
            bool Clear() => !UsingSpyglass && Mathf.Abs(eyes.fieldOfView-Options.Fov)<.01f;
            void CheckGrip()
            {
                var tube=eyes.transform.Find("Spyglass");
                var fist=tube.GetChild(0);
                var thumb=fist.Find("Forward").position-fist.position;
                Verify(Vector3.Dot(thumb,tube.forward)<0,"thumb toward eyepiece");
                // Check apparent radii at rest and mid-lift. Perspective can make a
                // smaller eyepiece look like the wide end of the instrument.
                var bounds=tube.GetComponent<MeshFilter>().sharedMesh.bounds;
                float Depth(float z)=>eyes.WorldToViewportPoint(tube.TransformPoint(0,0,z)).z;
                float near=Depth(-SpyglassModel.EyeOffset),far=Depth(bounds.max.z);
                Verify(near>0 && near<far && SpyglassModel.LipRadius/near<bounds.extents.x/far,
                    "wide end visibly larger and pointing away");
            }
            void CheckCarry()
            {
                Verify(Clear() && InHand==Item.Spyglass && Spyglass?.InFrame==true && Spyglass.Fade==0 && !GripVisible,
                    "glass in hand with an unobstructed deck view");
                CheckGrip();
                var tube=eyes.transform.Find("Spyglass");
                var bounds=tube.GetComponent<MeshFilter>().sharedMesh.bounds;
                foreach(float z in new[] {-SpyglassModel.EyeOffset,bounds.max.z})
                {
                    var at=eyes.WorldToViewportPoint(tube.TransformPoint(0,0,z));
                    Verify(at.x>.03f && at.x<.97f && at.y>.04f && at.y<.44f,"both ends below the reticle and on screen");
                }
            }
            var cameraData=eyes.GetUniversalAdditionalCameraData();
            // Even offscreen, compare the same rendered sea before and after use.
            view.Capture("SpyglassBefore");
            var colour=cameraData.requiresColorOption;
            yield return end;
            Equip(0);
            yield return end;
            CheckCarry();
            int walkFov=Options.Fov;
            foreach(int fov in new[] {55,100,walkFov})
            {
                SetWalkFov(fov);
                yield return end;
                CheckCarry();
            }
            view.Capture("SpyglassReady",1920);
            testSight=true;
            for(int i=1;i<=raise;i++)
            {
                yield return end;
                if(i==4) Verify(UsingSpyglass && Spyglass.Fade==0,"clear for the first four frames");
                if(i==5) Verify(Spyglass.Fade>0 && Spyglass.InFrame,"fade starts with the glass already in hand");
                if(i==18) CheckGrip();
                if(i==20) Verify(Spyglass.InFrame,"hand and barrel in motion");
                if(i==33) Verify(Spyglass.InFrame && Spyglass.Fade<1,"still fading on the last frame before contact");
                if(i==34) Verify(!Spyglass.InFrame && Spyglass.Fade==1,"black surround at eye contact");
                if(i==4 || i==16 || i==18 || i==21 || i==24 || i==28 || i==31 || i==34 || i==38)
                    view.Capture($"SpyglassRaise{i:D2}");
            }
            Verify(UsingSpyglass && Spyglass.AtFullZoom && eyes.fieldOfView<35,"raise to eye");
            view.Capture("SpyglassLook",1920);
            // Batch players have a camera render but no window back buffer.
            var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            if(Application.isBatchMode)
                Verify(frame.LoadImage(System.IO.File.ReadAllBytes("Builds/SpyglassLook.png")),"read captured lens");
            else
            {
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
                System.IO.File.WriteAllBytes("Builds/SpyglassWindow.png",frame.EncodeToPNG());
            }
            int cx=frame.width/2, cy=frame.height/2;
            int rim=Mathf.RoundToInt(.485f*Mathf.Min(frame.width,frame.height));
            foreach(var axis in new[] {Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
            {
                var gold=frame.GetPixel(cx+axis.x*rim,cy+axis.y*rim);
                Verify(gold.r>gold.b && gold.r>.22f,"gold rim at the same radius on both axes");
            }
            Verify(frame.GetPixel(1,1).maxColorComponent<.01f,"black surround");
            Destroy(frame);
            testSight=false;
            for(int i=0;i<7;i++) yield return end;
            Verify(UsingSpyglass,"release eases away from eye");
            testSight=true;
            for(int i=0;i<12;i++) yield return end;
            Verify(Spyglass.AtFullZoom && eyes.fieldOfView<35,"reverse while lowering");
            Verify(OpenInventory(false),"open bag while looking");
            yield return end;
            Verify(Clear() && !Spyglass.InFrame,"inventory interrupts spyglass");
            CloseInventory();
            for(int i=0;i<10;i++) yield return end;
            Verify(UsingSpyglass,"raise again");
            Equip(1);
            yield return end;
            Verify(Clear() && !Spyglass.InFrame && LanternLit,"change tools mid-lift");
            Equip(0);
            for(int i=0;i<raise;i++) yield return end;
            int gun=NearbyGun;
            Verify(gun>=0 && Spyglass.AtFullZoom,"sighted beside cannon");
            GunCommand(gun,GunBattery.Action.Take);
            yield return end;
            Verify(LocalGun==gun && !UsingSpyglass && !Spyglass.InFrame,"cannon interrupts spyglass");
            testSight=false;
            GunCommand(gun,GunBattery.Action.Leave);
            yield return end;
            CheckCarry();
            GunCommand(gun,GunBattery.Action.Take);
            yield return end;
            Verify(LocalGun==gun && !Spyglass.InFrame,"cannon hides carried glass");
            testSight=true;
            GunCommand(gun,GunBattery.Action.Leave);
            for(int i=0;i<raise;i++) yield return end;
            Verify(Spyglass.AtFullZoom,"raise on leaving cannon");
            testSight=false;
            for(int i=1;i<=lower;i++)
            {
                yield return end;
                if(i==lower-18) CheckGrip();
                if(i==lower-6) Verify(UsingSpyglass && Spyglass.Fade>0 && Spyglass.InFrame,"finish lowering into the hand");
                if(i==lower-5) Verify(Spyglass.Fade==0,"fade clears before release finishes");
            }
            CheckCarry();
            view.Capture("SpyglassLowered");
            if(HasFlag("-spyglassClip"))
            {
                System.IO.Directory.CreateDirectory("Builds/Spyglass");
                for(int i=0;i<270;i++)
                {
                    testSight=i>=25 && i<207;
                    command.Yaw=Mathf.SmoothStep(270,284,(i-69)/134f);
                    pitch=Mathf.SmoothStep(-8,-3,(i-69)/134f);
                    yield return end;
                    if(i>=72 && i<207) Verify(UsingSpyglass && Spyglass.AtFullZoom,"stay raised while scanning");
                    view.Capture($"Spyglass/{i:D3}");
                }
                Verify(Clear(),"lower at end of pan");
            }
            testSight=true;
            for(int i=0;i<15;i++) yield return end;
            testSight=false;
            for(int i=0;i<16;i++)
            {
                yield return end;
                Verify(Spyglass.InFrame,"keep the glass visible through a partial lift and release");
            }
            CheckCarry();
            Verify(OpenInventory(false),"open bag with glass in hand");
            yield return end;
            Verify(Clear() && !Spyglass.InFrame,"put away glass while in inventory");
            CloseInventory();
            yield return end;
            CheckCarry();
            Equip(0);
            yield return end;
            view.Capture("SpyglassStowed");
            Verify(Clear() && !Spyglass.InFrame,"stow and restore camera");
            Verify(cameraData.requiresColorOption==colour,"restore sea colour request after stowing");
            Time.captureFramerate=0;
            Debug.Log("Spyglass test passed");
            Application.Quit();
        }
    }
}
