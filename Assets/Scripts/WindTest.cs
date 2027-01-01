using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Two unobstructed views with horizon heights matching the calm-water study.
        void CalmStudy()
        {
            var camera = Camera.main;
            var pose = new UnityEngine.Pose(camera.transform.position,camera.transform.rotation);
            float field = camera.fieldOfView;
            var sea = Sea;
            void Look(string name, float height, float fov, float horizon, float bearing)
            {
                float angle = Mathf.Atan((1 - 2*horizon) * Mathf.Tan(.5f*fov*Mathf.Deg2Rad)) * Mathf.Rad2Deg;
                var from = sea.Origin + Vector3.right * 6;
                from.y = Ocean.Level + height;
                camera.fieldOfView = fov;
                camera.transform.SetPositionAndRotation(sea.ToDeck(from),
                    Quaternion.Inverse(sea.Rotation) * Quaternion.Euler(angle,bearing,0));
                view.Capture(name, 1920);
            }
            Look("Waterline",1.35f,36,.19f,68);
            Look("Rail",3.65f,61,.32f,104);
            camera.fieldOfView = field;
            camera.transform.SetPositionAndRotation(pose.position,pose.rotation);
        }

        // Look astern as the ship slows. Leave enough time at each setting
        // for the old track to dissipate before recording the next one.
        IEnumerator WakeStudy()
        {
            void Keel(string name)
            {
                // Center the camera on the fore-and-aft axis. A portrait
                // frame includes the stern and the older track at one scale.
                var eye = eyes.transform;
                var savedPose = new UnityEngine.Pose(eye.position,eye.rotation);
                float field = eyes.fieldOfView;
                eyes.fieldOfView = 60;
                eye.SetPositionAndRotation(new Vector3(0,96,-36),Quaternion.Euler(90,0,0));
                view.Capture(name,720,1280);
                eyes.fieldOfView = field;
                eye.SetPositionAndRotation(savedPose.position,savedPose.rotation);
            }
            yield return new WaitForSeconds(21);
            for (int setting=3; setting>0; --setting)
            {
                if (setting < 3)
                {
                    OrderHelm(Sailing.Order.Lower);
                    yield return new WaitForSeconds(20);
                }
                Keel($"Keel{setting}");
                var camera = eyes.transform;
                var pose = new UnityEngine.Pose(camera.position,camera.rotation);
                camera.SetPositionAndRotation(new Vector3(0,5,-6),Quaternion.Euler(21,180,0));
                view.Capture($"Astern{setting}",1920);
                float height = setting == 3 ? 135 : setting == 2 ? 77 : 48;
                camera.SetPositionAndRotation(new Vector3(.2f*height,height,-.67f*height),
                    Quaternion.Euler(79,270,0));
                view.Capture($"Track{setting}",1920);
                camera.SetPositionAndRotation(new Vector3(-12,1.4f,9),
                    Quaternion.LookRotation(new Vector3(0,-1.1f,4)-new Vector3(-12,1.4f,9)));
                view.Capture($"Bow{setting}");
                camera.SetPositionAndRotation(pose.position,pose.rotation);
                Debug.Log($"Stern study {setting} at {sailing.Ship.Speed:F2} m/s");
            }
            OrderHelm(Sailing.Order.Raise);
            OrderHelm(Sailing.Order.Raise);
            yield return new WaitForSeconds(12);
            for (int i=0; i<50; ++i)
            {
                OrderHelm(Sailing.Order.Steer, 1);
                yield return new WaitForSeconds(.1f);
            }
            OrderHelm(Sailing.Order.Steer, 0);
            Keel("KeelTurn");
            var saved = new UnityEngine.Pose(eyes.transform.position,eyes.transform.rotation);
            eyes.transform.SetPositionAndRotation(new Vector3(49,120,-61),Quaternion.Euler(78,246,0));
            view.Capture("Turn",1920);
            eyes.transform.SetPositionAndRotation(saved.position,saved.rotation);
            for (int i=0; i<18; ++i)
            {
                OrderHelm(Sailing.Order.Steer, 2);
                yield return new WaitForSeconds(.1f);
            }
            OrderHelm(Sailing.Order.Steer, 0);
        }

        // The wind trial sails straight north in open water. Sample clear
        // water ahead and abeam, outside the pressure ridge and old track.
        // Only the trial reads the GPU, before the timing window begins.
        IEnumerator CheckSeaNodes()
        {
            if(!SystemInfo.supportsAsyncGPUReadback || !SystemInfo.supportsComputeShaders ||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)) yield break;
            var nodes=Shader.GetGlobalTexture("_SeaNodes") as RenderTexture;
            int radius=(int)Shader.GetGlobalFloat("_SeaRadius");
            Verify(nodes && radius>0 && nodes.width==radius*2+1,"shared sea vertices");
            var frame=Sea;
            var request=UnityEngine.Rendering.AsyncGPUReadback.Request(nodes,0);
            while(!request.done) yield return null;
            Verify(!request.hasError,"surface sample");
            var pixels=request.GetData<ushort>();
            float error=0;
            for(int z=45;z<=65;z+=5)
            for(int side=-1;side<=1;side+=2)
            {
                int x=side*68;
                var offset=new Vector3(WaterView.Axis(x,radius),0,WaterView.Axis(z,radius));
                float expected=Ocean.Level+Ocean.Rise(frame.Origin+offset,frame.Time);
                float drawn=Mathf.HalfToFloat(pixels[4*((radius+z)*nodes.width+radius+x)]);
                error=Mathf.Max(error,Mathf.Abs(expected-drawn));
            }
            Debug.Log($"PG-Test maximum sea height error {error:F4} m");
            Verify(error<.025f,"water grid matches open sea");
        }

        static void CheckSwell()
        {
            // Shifting the old crossing sea by either of these vectors
            // reproduced the two principal waves together.
            float Correlation(float dx,float dz)
            {
                double aa=0,bb=0,ab=0;
                for(int i=0;i<400;i++)
                {
                    float x=(i%20-10)*14.31f,z=(i/20-10)*16.19f;
                    float a=WindWaves.Swell(x,z,17.3f,1);
                    float b=WindWaves.Swell(x+dx,z+dz,17.3f,1);
                    aa+=a*a; bb+=b*b; ab+=a*b;
                }
                return (float)(ab/System.Math.Sqrt(aa*bb));
            }
            float along=Correlation(21.47f,43.64f),across=Correlation(-31.1f,15.29f);
            Verify(Mathf.Abs(along)<.8f && Mathf.Abs(across)<.8f,"repeating swell");
            Debug.Log($"PG-Test swell correlation at old spacings {along:F3}, {across:F3}");
        }

        static void CheckPracticeDamage()
        {
            // Exercise every authored ship size, including the unmodified Jackal.
            for (int tier=1; tier<=9; ++tier)
            {
                var hull = new Shipwright.HullDamage { Ship = tier == 1 ? null : PirateHull.At(tier) };
                for (int i=1; i<=12; ++i)
                {
                    hull.SetPracticeHits(i,0);
                    int revision = hull.Revision;
                    hull.SetPracticeHits(i,0);
                    Verify(hull.Leaks == Mathf.Min(i,6) && hull.Revision == revision, "one hit per detent");
                    Verify(hull.Cuts[(i-1)%6].Hits == (i > 6 ? 2 : 1), "reuse each practice opening");
                }
                Verify(hull.Cuts[0].Section == 4 && hull.Cuts[1].Section == 5, "start starboard midships");
                hull.Step(.5f);
                float water = hull.Water;
                hull.SetPracticeHits(1,0);
                Verify(hull.Leaks == 1 && hull.Cuts[0].Hits == 1 && water > 0 && hull.Water == water,
                    "reduce to one opening without bailing");
                hull.SetPracticeHits(12,0);
                Verify(hull.Leaks == 6 && hull.Cuts.Count == 6, "repeated adjustments reuse cuts");
                var fresh = hull.Restored();
                Verify(fresh.Ship == hull.Ship && fresh.Integrity == 100 && fresh.Cuts.Count == 0 &&
                    fresh.Water == 0 && fresh.PracticeHits == 0, "dry fitted hull");
            }
            var mixed = new Shipwright.HullDamage();
            mixed.SetPracticeHits(12,0);
            mixed.Hit(19,-2,2,55);
            mixed.SetPracticeHits(1,0);
            Verify(mixed.Sections[2].Health == 45 && mixed.Leaks == 2, "retain combat damage until unchecked");
            var patched = new Shipwright.HullDamage();
            patched.SetPracticeHits(1,0);
            Verify(patched.Work(1,1,Shipwright.HullDamage.Floor,.08f,Shipwright.HullDamage.Repair,patched.PatchSeconds),
                "patch the first practice hole");
            patched.SetPracticeHits(6,0);
            Verify(patched.Cuts[0].Patched && patched.Leaks == 5, "leave unrelated repairs intact");
            patched.SetPracticeHits(7,0);
            Verify(patched.Cuts[0].Open && patched.Cuts[0].Hits == 2 && patched.Leaks == 6,
                "a second hit reopens the patch");
            Debug.Log("Practice damage passed on all nine hulls");
        }

        void CheckDeveloperSettings()
        {
            var options = DeveloperOptions.ForVoyage(this);
            var m = Melee;
            bool serverValue = ServerKnockback;
            // A reset must not reach across into player Settings.
            m.Camera = m.Trails = m.Blood = false;
            int divisions = 0;
            foreach (var row in options.Rows)
            {
                if (row.Type == DeveloperOptions.Kind.Separator) ++divisions;
                if (row.Type == DeveloperOptions.Kind.Checkbox)
                {
                    bool before = row.Checked();
                    row.Toggle();
                    Verify(row.Checked() == (row.Editable() ? !before : before), "toggle " + row.Label);
                }
            }
            Verify(divisions == 5 && DebugShotGuide && !m.Hitstop && !m.Reactions && !m.Sparks &&
                !m.Flesh && !m.Blade && !m.Miss && !m.Buffer && ShowFps, "combat, sound and performance controls");
            Verify(solo ? Hull.PracticeHits == 1 : Hull.PracticeHits == 0 && ServerKnockback == serverValue,
                "server settings remain protected");
            options.Reset();
            Verify(!DebugShotGuide && m.Hitstop && m.Reactions && m.Sparks && m.Flesh && m.Blade && m.Miss &&
                m.Buffer && !ShowFps && (!solo || m.Knockback) && Hull.PracticeHits == 0, "developer defaults");
            Verify(!m.Camera && !m.Trails && !m.Blood, "keep personal options");
            m.Camera = m.Trails = m.Blood = true;
        }

        static IEnumerator CaptureDeveloper(string name)
        {
            yield return new WaitForEndOfFrame();
            // The windowless player still checks the live panel and its input,
            // but there is no IMGUI back buffer to read in batch mode.
            if (Application.isBatchMode) yield break;
            var pixels = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            System.IO.Directory.CreateDirectory("Builds");
            System.IO.File.WriteAllBytes($"Builds/{name}.png",pixels.EncodeToPNG());
            Destroy(pixels);
            yield return null;
        }

        IEnumerator CheckSceneMenu()
        {
            var panel = GetComponent<VoyageMenu>().DeveloperControls;
            var sceneRow = DeveloperOptions.ForVoyage(this).Rows[0];
            void CheckShortcut(DeveloperScene? destination)
            {
                foreach (var item in sceneRow.Menu)
                    Verify(sceneRow.Shortcut(item.Scene) == (item.Scene == destination ? "F6" : null),
                        $"Scene shortcut for {item.Name} from {CurrentScene}");
            }
            yield return new WaitForSeconds(1);
            panel.Toggle();
            yield return new WaitForEndOfFrame();
            const float field = 52, x = 212;
            void Click(Vector2 p) => panel.Handle(p,p,true,true);
            // Pixel positions at the supported test sizes, including both dividers.
            float[] centres = {15,46,68,90,121,143,165,187};
            Vector2 ItemPoint(DeveloperScene item)
            {
                float scale = Mathf.Clamp(Screen.height/880f,1,2);
                var p = panel.ScreenPoint(x,field);
                p.y = Mathf.Min(Screen.height-4*scale,p.y+centres[(int)CurrentScene]*scale)
                    - centres[(int)item]*scale;
                return p;
            }
            IEnumerator Visit(DeveloperScene item)
            {
                Click(panel.ScreenPoint(x,field));
                Click(ItemPoint(item));
                yield return new WaitForSeconds(.35f);
                Verify(DeveloperOpen && CurrentScene == item, $"Scene menu selected {item} from {CurrentScene}");
                yield return CaptureDeveloper("Scene"+item);
            }
            Click(panel.ScreenPoint(x,field));
            panel.Handle(ItemPoint(DeveloperScene.IslandView),null,false,true);
            CheckShortcut(DeveloperScene.IslandView);
            yield return CaptureDeveloper("SceneMenu");
            Click(panel.ScreenPoint(panel.Start,264));
            Verify(WindStrength==SeaWind.Default.Strength && CurrentScene == DeveloperScene.Game,
                "outside click dismisses the menu without changing wind or scene");
            SetPracticeHits(2);
            var original = Hull;
            yield return Visit(DeveloperScene.IslandView);
            float time = sailing.Ship.Seconds;
            Click(panel.ScreenPoint(x,field));
            panel.Handle(ItemPoint(DeveloperScene.FleetDock),null,false,true);
            CheckShortcut(DeveloperScene.Game);
            yield return CaptureDeveloper("SceneChecked");
            Verify(panel.DismissMenu(), "cancel scene popup");
            yield return Visit(DeveloperScene.FleetDock);
            CheckShortcut(DeveloperScene.Game);
            yield return Visit(DeveloperScene.OpenOcean);
            CheckShortcut(DeveloperScene.Game);
            Verify(sailing.Ship.Seconds == time && Surveying, "camera visits pause the voyage");
            yield return Visit(DeveloperScene.Game);
            Verify(!Surveying && sailing.Ship.Seconds > time && Hull == original && Hull.PracticeHits==2,
                "return to the original voyage");
            yield return Visit(DeveloperScene.GunneryRange);
            Verify(Range.Moored(1) && Hull != original && Hull.PracticeHits==0, "fresh moored range");
            yield return Visit(DeveloperScene.BoardingDrill);
            Verify(!Range.Moored(1) && PirateTier==2 && Hands.Roster.Count>=4, "board from the Black Kite");
            yield return Visit(DeveloperScene.Duel);
            CheckShortcut(null);
            Verify(DuelMode && duel.State.Round>0, "duel ready");
            yield return Visit(DeveloperScene.Game);
            yield return Visit(DeveloperScene.CombatMoves);
            Verify(RehearsingCombat, "combat moves ready");
            yield return Visit(DeveloperScene.Game);
            Verify(!RehearsingCombat, "combat moves closed");
            Verify(!DuelMode && Hands.Roster.Count==0 && !Range.Moored(1), "fresh game after drill");
            panel.Toggle();
            Debug.Log("Scene menu test passed");
            Application.Quit();
        }

        IEnumerator CheckDeveloperPanel()
        {
            helmTest = false;
            var panel = GetComponent<VoyageMenu>().DeveloperControls;
            Verify(DeveloperPanel.TitleIcon(true) == new Rect(6,6,16,16) &&
                DeveloperPanel.TitleIcon(false) == new Rect(DeveloperPanel.Width-22,6,16,16),
                "six point insets on both title buttons");
            if (Application.isBatchMode)
            {
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Mouse>();
                Debug.Log("Testing panel with virtual input. Native cursor lock and window captures require a window.");
            }
            var keyboard = Keyboard.current;
            IEnumerator WaitForFocus()
            {
                float deadline = Time.realtimeSinceStartup + 15;
                while (!Application.isFocused && Time.realtimeSinceStartup < deadline) yield return null;
                Verify(Application.isFocused, "focus player for developer panel test");
            }
            IEnumerator Press(params Key[] keys)
            {
                yield return WaitForFocus();
                InputSystem.QueueStateEvent(keyboard,
                    new KeyboardState(keys));
                yield return new WaitForSeconds(.07f);
                InputSystem.QueueStateEvent(keyboard,
                    new KeyboardState());
                yield return new WaitForSeconds(.05f);
            }
            IEnumerator Capture(string name) => CaptureDeveloper(name);
            IEnumerator Shortcut() => Press(Key.LeftShift,Key.D);
            var mouse = Mouse.current;
            void CheckPointer(Vector2 expected)
            {
                var actual = mouse.position.ReadValue();
                Verify(Vector2.Distance(actual,expected) <= 2, $"developer cursor at {expected}, got {actual}");
            }
            yield return Shortcut();
            Verify(Piloting && DeveloperOpen && Cursor.visible && Cursor.lockState == CursorLockMode.None,
                "open developer options at helm");
            yield return Press(Key.F6);
            Verify(DeveloperOpen && CurrentScene==DeveloperScene.IslandView, "F6 keeps Developer Options open");
            yield return Shortcut();
            Verify(!DeveloperOpen && Surveying, "close the panel to fly");
            yield return Shortcut();
            Verify(DeveloperOpen && Surveying, "reopen Developer Options in Island View");
            yield return Press(Key.F6);
            Verify(DeveloperOpen && Piloting && !Surveying, "F6 returns to helm with panel open");
            Vector2 Point(float x,float y) => panel.ScreenPoint(x,y);
            void Click(float x,float y) => panel.Handle(Point(x,y),Point(x,y),true,true);
            float start = panel.Start, end = start+DeveloperPanel.Track;
            // Click the expected visual positions independently of the layout code.
            const float power = 98, bearing = 127, check = 173, damage = 202, inset = 14, reset = DeveloperPanel.Width-inset;
            SetPracticeHits(0);
            Click(start,power);
            Verify(WindStrength==0, "minimum wind");
            Click(end,power);
            Click(end,bearing);
            Verify(WindBearing==359, "wind direction at the right end");
            yield return Capture("DeveloperDirection");
            Click(start,bearing);
            Verify(WindStrength==1 && WindBearing==0, "downwind sliders");
            yield return new WaitForSeconds(3);
            Verify(Piloting && sailing.Ship.Speed>10 && sailing.Ship.Wheel==0, "tailwind without steering");
            yield return Capture("DeveloperOff");
            Click(start+38,219);
            Verify(DebugShotGuide, "click cannon guide label with damage off");
            Click(start,damage);
            Verify(Hull.PracticeHits==0, "hidden damage track ignores input");
            Click(start,check);
            Verify(Hull.PracticeHits==1 && Hull.Leaks==1, "first hit");
            Click(start+DeveloperPanel.Track*.47f,damage);
            Verify(Hull.PracticeHits==6 && Hull.Leaks==6, "snap to six");
            yield return Press(Key.H);
            Verify(Hull.PracticeHits==7 && Hull.Cuts[0].Hits==2, "H widens an opening with panel open");
            Click(start,277);
            Click(start+38,410);
            Verify(!Melee.Hitstop && !Melee.Flesh, "combat and sound rows move with damage slider");
            // A short window must be able to reach the last row and still
            // reset a control that has scrolled out of sight.
            float bottom = Mathf.Min(543, Screen.height-12-23);
            var over = Point(start,120);
            if (bottom < 543)
                for (int i=0; i<8; ++i) panel.Handle(over,null,false,true,-120);
            Click(start+48,bottom);
            Click(start,bottom-29);
            Verify(ShowFps && !Melee.Buffer, "performance controls at the bottom of the panel");
            yield return new WaitForSeconds(.6f);
            if (bottom < 543)
            {
                yield return Capture("DeveloperScrolled");
                for (int i=0; i<8; ++i) panel.Handle(over,null,false,true,120);
            }
            panel.Handle(Point(reset,inset), Point(reset,inset), false, true);
            panel.Handle(Point(start,check), null, true, true);
            panel.Handle(Point(reset,inset), Point(reset,inset), false, true);
            panel.Handle(Point(reset,inset), null, false, false);
            panel.Handle(Point(reset,inset), null, true, true);
            Verify(WindStrength==1 && Hull.PracticeHits==7, "dragging off or losing focus cancels reset");
            yield return Capture("DeveloperPanel");
            Hull.Hit(19,-2,2,55);
            Hull.ReadWater(20);
            Click(reset,inset);
            Verify(WindStrength==SeaWind.Default.Strength && WindBearing==SeaWind.Default.Bearing &&
                Hull.PracticeHits==0 && Hull.Cuts.Count==0 && Hull.Water==0 && Hull.Integrity==100 &&
                !DebugShotGuide && Melee.Hitstop && Melee.Flesh && Melee.Buffer && !ShowFps && DeveloperOpen && Piloting,
                "reset all options including mixed practice and combat damage");
            var dry = Hull;
            Hull.ReadWater(5);
            Click(reset,inset);
            Click(end,damage);
            Verify(Hull==dry && Hull.Water==5 && Hull.PracticeHits==0,
                "reset without simulated damage leaves real water alone and hides the slider");
            yield return Capture("DeveloperReset");
            Click(start+45,check); // Check the label as well as the box.
            Verify(Hull.PracticeHits==1, "checkbox label re-enables practice");

            Click(end,damage);
            Verify(Hull.PracticeHits==12 && Hull.Leaks==6, "maximum damage");
            yield return Press(Key.H);
            Verify(Hull.PracticeHits==1 && Hull.Leaks==1 && Hull.Water>0, "H wraps to one and keeps water");
            Click(start,check);
            Verify(Hull.Integrity==100 && Hull.Water==0 && Hull.PracticeHits==0, "uncheck restores and drains");
            if (bottom < 543)
                for (int i=0; i<8; ++i) panel.Handle(over,null,false,true,-120);
            Click(start,Mathf.Min(514,bottom));
            Verify(ShowFps, "show FPS with damage off");
            for (int i=0; i<8; ++i) panel.Handle(over,null,false,true,120);
            Click(inset,inset);
            Verify(!DeveloperOpen && Piloting, "close developer options");
            yield return new WaitForSeconds(.6f);
            yield return Capture("DeveloperFPS");
            yield return WaitForFocus();
            if (!Application.isBatchMode) Verify(Cursor.lockState==CursorLockMode.Locked, "restore helm control");
            yield return Press(Key.H);
            Verify(Hull.PracticeHits==1 && ShowFps && !DeveloperOpen, "H enables damage without opening panel");
            yield return Capture("DeveloperDamageFPS");
            yield return Shortcut();
            Verify(DeveloperOpen && Hull.PracticeHits==1, "reopen with current hit count");
            CheckPointer(Point(inset,inset));
            var sliderPoint = Point(start+36,bearing);
            if (Application.isBatchMode) InputSystem.QueueDeltaStateEvent(mouse.position,sliderPoint);
            else mouse.WarpCursorPosition(sliderPoint);
            yield return new WaitForSeconds(.08f);
            CheckPointer(sliderPoint);
            yield return Shortcut();
            Verify(!DeveloperOpen && Hull.PracticeHits==1 && sailing.Ship.Wheel==0, "shortcut preserves hits and cannot steer");
            yield return Shortcut();
            CheckPointer(sliderPoint);
            Click(end,damage);
            Hull.ReadWater(Shipwright.HullDamage.Capacity-.1f);
            yield return new WaitForSeconds(1);
            Verify(Hull.Lost && !Piloting && sailing.Ship.Foundering>0, "full hold releases the wheel");
            Click(reset,inset);
            yield return new WaitForSeconds(.2f);
            Verify(!Hull.Lost && Hull.Water==0 && Hull.Cuts.Count==0 && sailing.Ship.Foundering==0 &&
                !chase && eyes.fieldOfView==Options.Fov, "reset leaves the wreck camera on a dry deck");
            yield return Press(Key.Escape);
            Verify(!DeveloperOpen && !InMenu, "escape returns to play");
            yield return Shortcut();
            CheckPointer(sliderPoint);
            yield return Shortcut();
            Verify(!DeveloperOpen, "return to play after restoring the cursor");
            helmTest = true;
            Debug.Log("Developer panel test passed");
        }

        // Run with -solo -windTest, or -windTest on a server and two clients.
        // Only the authority stages the weather. Clients must just observe it.
        IEnumerator WindTest()
        {
            float deadline = Time.realtimeSinceStartup + 45;
            if (!solo)
            {
                if (network.IsServer)
                {
                    while (crew.Count < 2 && Time.realtimeSinceStartup < deadline) yield return null;
                    Verify(crew.Count >= 2, "wind crew");
                    Verify(SetWind(1, -90), "server strengthens wind");
                    yield return new WaitForSeconds(4);
                    Verify(SetWind(0, 24), "server calms down");
                    yield return new WaitForSeconds(6);
                    Verify(SetWind(.5f, 90), "server resets wind");
                }
                else
                {
                    CheckDeveloperSettings();
                    var options = DeveloperOptions.ForVoyage(this);
                    Verify(!SetWind(.7f, 13), "client cannot change wind");
                    SetPracticeHits(12);
                    Verify(Hull.PracticeHits == 0, "client cannot stage solo damage");
                    foreach (var expected in new[] {new Vector2(1,270), new Vector2(0,24), new Vector2(.5f,90)})
                    {
                        while (WaterRoughness != expected.x || WindBearing != expected.y || WindStrength != expected.x)
                        {
                            Verify(Time.realtimeSinceStartup < deadline, "wind replication " + expected);
                            yield return null;
                        }
                        options.Reset();
                        Verify(WindStrength==expected.x && WindBearing==expected.y && Hull.PracticeHits==0,
                            "client reset respects server values");
                        Debug.Log($"Received wind {WindStrength} to {WindBearing}");
                    }
                }
                Debug.Log("Shared wind test passed");
                if (!network.IsServer) Application.Quit();
                yield break;
            }

            CheckSwell();
            CheckPracticeDamage();
            CheckDeveloperSettings();
            Verify(!SetWind(float.NaN, 90) && !SetWind(.75f, float.PositiveInfinity), "finite wind");
            Verify(SetWind(1.5f, -90) && WindStrength == 1 && WindBearing == 270, "wind bounds");
            foreach (float bearing in new[] {0f, 90f, 210f, 358f})
            {
                Verify(SetWind(1, bearing), "solo setter");
                foreach (float angle in new[] {0f, 90f, 180f})
                {
                    var ship = new Sailing();
                    ship.Ship.Heading = bearing + angle;
                    ship.Ship.Setting = 3;
                    for (int i = 0; i < 600; ++i) ship.Step(.02f);
                    float target = Sailing.FullSpeed * (angle == 0 ? 1.15f : angle == 90 ? 1 : .8f);
                    Verify(Mathf.Abs(ship.Ship.Speed - target) < .001f, "wind drive");
                    ship.Ship.Anchored = true;
                    for (int i = 0; i < 220; ++i) ship.Step(.02f);
                    Verify(ship.Ship.Speed == 0, "wind at anchor");
                }
            }
            Verify(SetWind(.5f, 90), "restore initial wind");
            Verify(SeaWind.Current.Swell == 1 && SeaWind.Current.Chop == 1 && SeaWind.Current.Texture == 1,
                "midpoint profile");
            Debug.Log("Wind speed rules passed");
            if (view)
            {
                // Start outside the dock displays so every camera sees the stem.
                sailing.Ship.Position = Vector2.down * 690;
                command.Move = Vector2.down;
                while (LocalFeet.y != .45f && Time.realtimeSinceStartup < deadline) yield return null;
                command.Move = Vector2.zero;
                yield return new WaitForSeconds(.35f);
                OrderHelm(Sailing.Order.Take);
                yield return new WaitForSeconds(.6f);
                Verify(Piloting, "take helm for wind test");
                orbit = 119;
                elevation = 14;
                for (int i=0; i<3; ++i) OrderHelm(Sailing.Order.Raise);
            }
            float previous = -1;
            foreach (var state in new[] {0, 50, 100})
            {
                float amount = state / 100f;
                SetWind(amount, 180);
                yield return new WaitForSeconds(3);
                Verify(WaterRoughness == amount, $"sea responds to wind, wanted {amount}, got {WaterRoughness}, menu={MenuVisible}");
                float sum = 0;
                for (int i = 0; i < 400; ++i)
                {
                    float y = Ocean.Rise(new Vector3(i * 2.79f, 0, i * .55f), i * .13f);
                    sum += y * y;
                }
                // Exercise both the four-wide and remaining scalar lanes.
                var sites=new Vector3[35];
                var levels=new float[sites.Length];
                for(int j=0;j<sites.Length;j++) sites[j]=new Vector3(j*4.1f-63,0,j*j*.29f-182);
                Ocean.Measure(sites,levels,sites.Length,42.125f);
                for(int j=0;j<sites.Length;j++)
                    Verify(Mathf.Abs(levels[j]-Ocean.Rise(sites[j],42.125f))<.0001f,"wave query agreement");
                float rms = Mathf.Sqrt(sum / 400);
                Verify(rms > previous && rms > 0, "increasing sea height");
                previous = rms;
                Debug.Log($"Wind {state}% height RMS {rms:F3} m");
                if (view)
                {
                    if (state == 0) yield return new WaitForSeconds(5);
                    view.Capture("Wind" + state);
                    if (HasFlag("-windStudy") && state == 0) CalmStudy();
                    if (HasFlag("-wakeStudy") && state == 0) yield return WakeStudy();
                    if (HasFlag("-windFrames"))
                    {
                        yield return CheckSeaNodes();
                        yield return MeasureView($"wind-{state}");
                    }
                    if (HasFlag("-windFilm"))
                    {
                        System.IO.Directory.CreateDirectory("Builds/Wind");
                        Time.captureFramerate = 24;
                        int first = state == 0 ? 0 : state == 50 ? 48 : 96;
                        int count = state == 100 ? 96 : 48;
                        for (int frame = first; frame < first + count; ++frame)
                        {
                            yield return new WaitForEndOfFrame();
                            view.Capture($"Wind/Frame{frame:000}");
                        }
                        Time.captureFramerate = 0;
                    }
                }
            }
            if (view)
            {
                if (HasFlag("-windHudTest")) yield return CheckDeveloperPanel();
                OrderHelm(Sailing.Order.Release);
                yield return new WaitForSeconds(.4f);
                Verify(!Piloting, "release helm in heavy sea");
                if (HasFlag("-windDeck"))
                {
                    SetWind(1,180);
                    Time.captureFramerate = 24;
                    command.Yaw = 0;
                    command.Move = Vector2.up;
                    yield return new WaitForSeconds(1.65f);
                    command.Move = Vector2.zero;
                    pitch = 14;
                    yield return new WaitForSeconds(1);
                    Debug.Log($"Foredeck view from {LocalFeet}");
                    System.IO.Directory.CreateDirectory("Builds/Deck");
                    for (int i = 0; i < 192; ++i)
                    {
                        yield return new WaitForEndOfFrame();
                        view.Capture($"Deck/Frame{i:000}");
                    }
                    Time.captureFramerate = 0;
                }
            }
            SetWind(.5f,90);
            Debug.Log("Wind test passed");
            Application.Quit();
        }
    }
}
