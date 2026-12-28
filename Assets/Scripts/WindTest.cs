using System.Collections;
using UnityEngine;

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

        IEnumerator CheckWindPanel()
        {
            // Exercise normal input at the helm while the panel owns the pointer.
            helmTest = false;
            var panel = GetComponent<VoyageMenu>().WindControls;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            float focusDeadline = Time.realtimeSinceStartup + 15;
            while (!Application.isFocused && Time.realtimeSinceStartup < focusDeadline) yield return null;
            Verify(Application.isFocused, "focus player for HUD test");
            yield return null;
            void Key(bool down) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, down
                ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftShift,
                    UnityEngine.InputSystem.Key.D) : new UnityEngine.InputSystem.LowLevel.KeyboardState());
            Key(true);
            yield return new WaitForSeconds(.1f);
            Key(false);
            yield return null;
            Verify(Application.isFocused, "HUD test needs the active window");
            Verify(Piloting, "retain the helm while adjusting wind");
            Verify(WindOpen, $"open wind at helm, menu={MenuVisible}, shipyard={Shipyard.IsOpen}");
            Verify(Cursor.visible && Cursor.lockState == CursorLockMode.None, "unlock the wind pointer");
            float scale = Mathf.Clamp(Screen.height / 880f, 1, 2);
            Vector2 Point(float x,float y) => new(Screen.width-(326-x)*scale, Screen.height-(16+y)*scale);
            void Click(float x,float y) => panel.Handle(Point(x,y),Point(x,y),true,true);
            Click(94,48);
            Verify(WindStrength==0, "minimum wind");
            Click(243,48);
            Click(94,78);
            Verify(WindStrength==1 && WindBearing==0, "downwind sliders");
            yield return new WaitForSeconds(3);
            Verify(Piloting && sailing.Ship.Speed>10 && sailing.Ship.Wheel==0, "tailwind without steering");
            yield return new WaitForEndOfFrame();
            var pixels = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            System.IO.File.WriteAllBytes("Builds/WindPanel.png", pixels.EncodeToPNG());
            Destroy(pixels);
            yield return null;
            // Backgrounding cancels the drag. Wait for a real return to the
            // player before sending another pointer event or checking capture.
            focusDeadline = Time.realtimeSinceStartup + 15;
            while (!Application.isFocused && Time.realtimeSinceStartup < focusDeadline) yield return null;
            Verify(Application.isFocused && WindOpen, "return to the open panel before resetting");
            Click(256,124);
            Verify(WindStrength==.5f && WindBearing==90, "reset wind");
            Click(13,12);
            Verify(!WindOpen && Piloting, "close wind");
            yield return new WaitForSeconds(.12f);
            Verify(Application.isFocused && Cursor.lockState == CursorLockMode.Locked,
                $"restore helm control, focus={Application.isFocused}, menu={MenuVisible}, cursor={Cursor.lockState}");
            Key(true);
            yield return new WaitForSeconds(.1f);
            Key(false);
            yield return null;
            Verify(WindOpen, "reopen wind");
            Key(true);
            yield return new WaitForSeconds(.22f);
            Key(false);
            yield return null;
            Verify(!WindOpen && sailing.Ship.Wheel==0, "shortcut cannot steer");
            helmTest = true;
            Debug.Log("Wind HUD test passed");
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
                    Verify(!SetWind(.7f, 13), "client cannot change wind");
                    foreach (var expected in new[] {new Vector2(1,270), new Vector2(0,24), new Vector2(.5f,90)})
                    {
                        while (WaterRoughness != expected.x || WindBearing != expected.y || WindStrength != expected.x)
                        {
                            Verify(Time.realtimeSinceStartup < deadline, "wind replication " + expected);
                            yield return null;
                        }
                        Debug.Log($"Received wind {WindStrength} to {WindBearing}");
                    }
                }
                Debug.Log("Shared wind test passed");
                if (!network.IsServer) Application.Quit();
                yield break;
            }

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
                    if (HasFlag("-windFrames")) yield return MeasureView($"wind-{state}");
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
                if (HasFlag("-windHudTest")) yield return CheckWindPanel();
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
