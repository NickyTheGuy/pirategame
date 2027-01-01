using System.Collections;
using UnityEngine;
using PirateGame.Gunnery;
using Order = PirateGame.Sailing.Order;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool helmTest;

        static void Verify(bool ok, string what)
        {
            if (ok) return;
            Debug.LogError("Helm test failed: " + what);
            Application.Quit(1);
            throw new System.InvalidOperationException(what);
        }

        static void CheckSteering()
        {
            var rules = new Sailing();
            var take = new Sailing.Request { Order = Order.Take };
            Verify(!rules.Apply(1, Vector3.zero, take), "remote grab");
            Verify(rules.Apply(1, HelmStance, take) && !rules.Apply(2, HelmStance, take), "one pilot");
            var turn = new Sailing.Request { Order = Order.Steer, Turn = rules.Ship.Turn, Direction = 1 };
            Verify(!rules.Apply(2, HelmStance, turn), "other crew input");
            rules.Release(1);
            take.Turn = rules.Ship.Turn;
            Verify(rules.Apply(1, HelmStance, take) && !rules.Apply(1, HelmStance, turn), "old pilot input");
            turn.Turn = rules.Ship.Turn;
            rules.Apply(1, HelmStance, turn);
            for (int i = 0; i < 50; i++) rules.Step(.02f);
            Verify(rules.Ship.Heading == 0 && rules.Ship.Wheel > 0 && rules.Ship.Wheel < .3f, "idle steering timeout");

            float Radius(int setting)
            {
                var ship = new Sailing();
                ship.Ship.Setting = setting;
                ship.Ship.Wheel = 1;
                for (int i = 0; i < 1000; i++) ship.Step(.02f);
                return ship.Ship.Speed / (Mathf.Deg2Rad * ship.Ship.TurnRate);
            }
            Verify(Radius(2) < Radius(1) && Radius(2) < Radius(3), "half sail circle");
        }

        static void CheckAnchorRules()
        {
            var boat = new Sailing();
            bool OrderAtWheel(Order order) => boat.Apply(1, HelmStance,
                new Sailing.Request { Order = order, Turn = boat.Ship.Turn });
            Verify(OrderAtWheel(Order.Take), "take helm for anchor");
            var old = new Sailing.Request { Order = Order.Anchor, Turn = boat.Ship.Turn };
            Verify(!boat.Apply(2, HelmStance, old), "only the pilot may drop anchor");
            boat.Release(1);
            Verify(OrderAtWheel(Order.Take) && !boat.Apply(1, HelmStance, old), "stale anchor order");
            OrderAtWheel(Order.Raise);
            OrderAtWheel(Order.Raise);
            OrderAtWheel(Order.Raise);
            Verify(!OrderAtWheel(Order.Anchor), "full sail ordered, even before the canvas rises");
            for (int i = 0; i < 400; i++) boat.Step(.02f);
            OrderAtWheel(Order.Lower);
            Verify(!OrderAtWheel(Order.Anchor), "still above half while lowering");
            for (int i = 0; i < 300; i++) boat.Step(.02f);
            Verify(!boat.Ship.Anchored && boat.Ship.Canvas == .5f, "rejected drop does not queue");

            var coast = new Sailing { Ship = boat.Ship };
            coast.Ship.Setting = 0;
            var start = boat.Ship.Position;
            Verify(OrderAtWheel(Order.Anchor), "half sail drop");
            float Stop(Sailing ship)
            {
                int steps = 0;
                while (ship.Ship.Speed > 0 && steps < 500) { ship.Step(.02f); steps++; }
                Verify(ship.Ship.Speed == 0, "ship stopped");
                return steps * .02f;
            }
            float brakeTime = Stop(boat), coastTime = Stop(coast);
            float brake = Vector2.Distance(start, boat.Ship.Position), drift = Vector2.Distance(start, coast.Ship.Position);
            Verify(brake > 0 && brake < drift && brakeTime < coastTime, "brake faster than furling");
            Debug.Log($"Half sail stop: anchor {brakeTime:F2}s / {brake:F2}m, furl {coastTime:F2}s / {drift:F2}m");
            Verify(OrderAtWheel(Order.Anchor) && boat.Ship.Setting == 2, "weigh without changing sail");
            boat.Ship.Wheel = 1;
            OrderAtWheel(Order.Lower);
            for (int i = 0; i < 150; i++) boat.Step(.02f);
            Verify(boat.Ship.Canvas == .25f && OrderAtWheel(Order.Anchor), "quarter sail drop");
            boat.Step(.02f);
            Verify(boat.Ship.Speed > 0 && OrderAtWheel(Order.Anchor), "interrupt braking");
            OrderAtWheel(Order.Lower);
            for (int i = 0; i < 50; i++) boat.Step(.02f);
            Verify(boat.Ship.Canvas == 0 && boat.Ship.Speed > 0 && OrderAtWheel(Order.Anchor), "drop while coasting");
            Stop(boat);
            var held = boat.Ship;
            for (int i = 0; i < 100; i++) boat.Step(.02f);
            Verify(boat.Ship.Position == held.Position && boat.Ship.Heading == held.Heading &&
                boat.Ship.TurnRate == 0 && boat.Ship.Motion != held.Motion, "hold position and heading with live swell");
        }

        // Both clients approach the same wheel. The first pilot leaves the anchor down.
        IEnumerator AnchorTest()
        {
            CheckAnchorRules();
            if (view)
            {
                Verify(view.Anchors.Travel == 0, "anchors stowed on departure");
                int moorings = 0;
                foreach (var part in GetComponentsInChildren<MeshFilter>(true))
                    if (part.sharedMesh && part.sharedMesh.name == "Bower cable" &&
                        part.transform.parent.localPosition.y < -5) moorings++;
                Verify(moorings == (Range.Moored(1) ? 12 : 6), "two cables on each moored brig");
            }
            if (Piloting)
            {
                for (int i = 0; i < 3; i++) OrderHelm(Order.Raise);
                yield return new WaitForSeconds(8);
                OrderHelm(Order.Anchor);
                yield return new WaitForSeconds(.5f);
                Verify(!sailing.Ship.Anchored && sailing.Ship.Speed > 8, "reject full sail underway");
                if (view) Verify(view.Anchors.Travel == 0, "rejected drop leaves irons stowed");
                orbit = 132;
                elevation = 9;
                OrderHelm(Order.Lower);
                yield return new WaitForSeconds(6);
                Verify(sailing.Ship.Canvas == .5f && sailing.Ship.Speed > 4, "settled at half sail");
                if (view) view.Capture("AnchorsStowed", Screen.width);
                OrderHelm(Order.Anchor);
                yield return new WaitForSeconds(.4f);
                Verify(sailing.Ship.Anchored && sailing.Ship.Speed > 0 && sailing.Ship.Speed < 4.5f, "braking");
                if (view) Verify(view.Anchors.Travel > 0 && view.Anchors.Travel < 5, "anchors falling");
                yield return new WaitForSeconds(2);
                Verify(sailing.Ship.Speed == 0 && sailing.Ship.Anchored, "anchor set");
                if (view) view.Capture("AtAnchor", Screen.width);
                if (!solo)
                {
                    Debug.Log("Pilot disconnect at anchor");
                    Application.Quit();
                    yield break;
                }
                OrderHelm(Order.Release);
            }
            else
            {
                float deadline = Time.time + 30;
                while (!sailing.Ship.Anchored && Time.time < deadline) yield return null;
                Verify(sailing.Ship.Anchored && sailing.Ship.Pilot != 0, "crew sees anchor drop");
                OrderHelm(Order.Anchor); // The server must ignore a bystander's request.
                while (sailing.Ship.Pilot != 0 && Time.time < deadline) yield return null;
            }
            var held = sailing.Ship;
            if (view) Verify(view.Anchors.Travel > 5, "anchors below the surface");
            yield return new WaitForSeconds(.6f);
            Verify(held.Pilot == 0 && held.Anchored && held.Speed == 0 &&
                sailing.Ship.Position == held.Position && sailing.Ship.Heading == held.Heading, "unattended anchor");
            OrderHelm(Order.Take);
            yield return new WaitForSeconds(.4f);
            Verify(Piloting && sailing.Ship.Anchored, "new pilot inherits anchor");
            OrderHelm(Order.Anchor);
            yield return new WaitForSeconds(1);
            Verify(!sailing.Ship.Anchored && sailing.Ship.Setting == 2 && sailing.Ship.Speed > 0 &&
                sailing.Ship.Position != held.Position, "resume half sail");
            if (view)
            {
                Verify(view.Anchors.Travel > 0 && view.Anchors.Travel < 5, "weighing anchor");
                yield return new WaitForSeconds(1);
                Verify(view.Anchors.Travel == 0, "anchors back at the rail");
                OrderHelm(Order.Anchor);
                yield return new WaitForSeconds(.5f);
                Verify(view.Anchors.Travel > 0 && view.Anchors.Travel < 5, "second drop");
                OrderHelm(Order.Anchor);
                yield return new WaitForSeconds(1.2f);
                Verify(view.Anchors.Travel == 0 && !sailing.Ship.Anchored, "reverse a partial drop");
            }
            Debug.Log("Anchor test passed");
            Application.Quit();
        }

        static void CheckHullEntry()
        {
            var stopped = SurfaceWaves.Decay(18,5.7f,0);
            var half = SurfaceWaves.Decay(18,5.7f,4.5f);
            var full = SurfaceWaves.Decay(18,5.7f,9);
            var large = SurfaceWaves.Decay(45,10.7f,9);
            Verify(stopped.x < half.x && half.x < full.x && full.x < large.x && large.x <= 4.8f,
                "foam lifetime scales with speed and hull");
            Verify(full.y > full.x && full.y*3*9 > 150, "residual track extends past local wake field");
            var hull = HullWaterline.Player(null);
            var ship = new Sailing.State { Speed = Sailing.FullSpeed };
            var fine = ship;
            float wet = 0, dry = 0, difference = 0;
            for (int i = 0; i < 600; ++i)
            {
                ship.Position.y += ship.Speed*.02f;
                Ocean.Step(ref ship,.02f);
                for (int j=0; j<2; ++j)
                {
                    fine.Position.y += fine.Speed*.01f;
                    Ocean.Step(ref fine,.01f);
                }
                var sea = new Ocean.Frame(ship);
                var bow = sea.ToWorld(new Vector3(hull.Shoulder,hull.Level,hull.Entrance));
                float gap = Ocean.Level + Ocean.Rise(bow,sea.Time) - bow.y;
                wet = Mathf.Max(wet,gap);
                dry = Mathf.Min(dry,gap);
                difference = Mathf.Max(difference,Mathf.Abs(ship.Motion.x-fine.Motion.x));
                Verify(Mathf.Abs(ship.Motion.y)<25 && Mathf.Abs(ship.Motion.z)<25, "bounded deck motion");
            }
            Verify(wet > .65f && dry < -.65f, "moving bow enters and clears the swell");
            Verify(difference < .1f, "heave converges at half the time step");
            Debug.Log($"Hull entry passed, waterline range {dry:F2} to {wet:F2} m, heave difference {difference:F3} m");
        }

        static void CheckSea()
        {
            CheckHullEntry();
            var rules = new Sailing();
            rules.Ship.Setting = 3;
            rules.Ship.Wheel = .8f;
            for (int j = 0; j < 600; ++j) rules.Step(.02f);
            var launch = new Ocean.Frame(rules.Ship);
            Vector3 board = GunBattery.Target(0);
            var muzzle = GunBattery.Pivot(0);
            var gun = new GunCycle();
            gun.Fire(launch.ToWorld(muzzle), launch.Rotation * GunBattery.Bore(0, 0, 18), Vector2.zero);
            gun.LaunchTime = launch.Time;
            gun.Velocity += launch.AtMuzzle(muzzle);
            var origin = gun.Position;
            var velocity = gun.Velocity;
            for (int j = 0; j < 25; ++j)
            {
                rules.Step(.02f);
                gun.Step(.02f);
            }
            var later = new Ocean.Frame(rules.Ship);
            Verify((later.ToDeck(board)-launch.ToDeck(board)).magnitude > 1, "anchored practice brig");
            Verify((later.ToWorld(later.ToDeck(board))-board).magnitude < .001f, "sea transform");
            Verify(gun.Flying && Vector3.Distance(gun.Position, origin + velocity * GunCycle.Travel(.5)
                - Vector3.up * GunCycle.Drop(.5)) < .002f, "independent trajectory");
            Verify(gun.Step(10) == GunCycle.Impact.Water && gun.Step(.02f) == GunCycle.Impact.None, "one wave impact");
            Debug.Log("Moving sea checks passed");
        }

        void CheckRudderHits()
        {
            for (int i = 1; i < Range.Brigs.Length; i += 2) CheckRudderHits(i);
            Debug.Log("Port and starboard rudder contacts passed on all three patrol hulls");
        }

        void CheckRudderHits(int index)
        {
            ref var brig = ref Range.Brigs[index];
            var saved = brig;
            try
            {
                Verify(Range.Brigs[index - 1].Helm == 0, "moored rudder");
                brig.Speed = PatrolPilot.ChaseSpeed;
                brig.TurnRate = 0;
                float time = brig.SampleTime;
                var pose = brig.At(time);
                // Probe the wood aft of each model's stock, clear of the fixed pintles.
                var probe = Range.RudderBearing(index) + new Vector3(0, -1.8f, -.62f);
                Vector3 Stern(float x) => pose.position + pose.rotation * (probe + Vector3.right * x);
                Verify(Range.Sweep(Stern(1.1f), Stern(0), time, time, out var centre)
                    && centre.Index == index && centre.Blade, $"centred blade contact on ship {index}");
                foreach (int side in new[] { -1, 1 })
                {
                    brig.TurnRate = side * PatrolPilot.TurnLimit(brig.Speed);
                    Verify(brig.Helm == side, "patrol steering direction");
                    Verify(Range.Sweep(Stern(side * 1.1f), Stern(side * .22f), time, time, out var hit)
                        && hit.Index == index && hit.Blade && hit.Mark.Point.x * side > .2f,
                        $"turned blade contact on ship {index}, side {side}");
                    Verify(!Range.Sweep(Stern(-.12f), Stern(.12f), time, time, out _),
                        $"clear of old blade on ship {index}, side {side}");
                }
            }
            finally { brig = saved; }
        }

        // Film one uninterrupted haul through the game camera. Hold the
        // same close angle as the boat starts to move, then follow the bow.
        IEnumerator WaterlineFilm()
        {
            using var film=new GunnerFrames();
            var end=new WaitForEndOfFrame();
            var eye=eyes.transform;
            for(int frame=0;frame<1200;frame++)
            {
                if(frame==210)
                    for(int i=0;i<3;i++) OrderHelm(Order.Raise);
                // Update has positioned the helm camera. Set the shot before
                // LateUpdate so the reflection camera looks at this side too.
                yield return null;
                var saved=new UnityEngine.Pose(eye.position,eye.rotation);
                float fov=eyes.fieldOfView;
                try
                {
                    float u=Mathf.SmoothStep(0,1,(frame-245)/490f);
                    var from=Vector3.Lerp(new Vector3(6.2f,1.38f,-4.9f),new Vector3(7.6f,2.26f,11.9f),u);
                    var target=Vector3.Lerp(new Vector3(2.62f,-1.22f,-.55f),new Vector3(1.45f,-1.02f,5.4f),u);
                    // Finish abeam at full sail, with a level horizon.
                    if(frame>=840)
                    {
                        var yaw=Quaternion.Euler(0,sailing.Ship.Heading,0);
                        var level=Sea.Origin;
                        level.y=Ocean.Level;
                        float slide=Mathf.SmoothStep(0,1,(frame-840)/359f);
                        from=Sea.ToDeck(level+yaw*new Vector3(24,4+2*slide,8-17*slide));
                        target=Sea.ToDeck(level+Vector3.up*2.4f);
                    }
                    var up=frame<840 ? Vector3.up : Quaternion.Inverse(Sea.Rotation)*Vector3.up;
                    eye.SetPositionAndRotation(from,Quaternion.LookRotation(target-from,up));
                    eyes.fieldOfView=52;
                    yield return end;
                    view.PrepareWaterFilm();
                    film.Write();
                    if(frame is 85 or 175 or 350 or 515 or 700 or 810 or 885 or 1015 or 1160)
                    {
                        string label=$"PG-Test-Waterline-{frame:000}";
                        view.Capture(label,1920);
                        if(frame is 85 or 175 or 350 or 515 or 810) view.CaptureWaterReferences(label);
                        if(frame is 85 or 350 or 810 || frame>=840) view.CaptureWithoutReflection(label);
                        Debug.Log($"{label} sea {Sea.Time:F3}s speed {sailing.Ship.Speed:F2} m/s");
                    }
                }
                finally
                {
                    eye.SetPositionAndRotation(saved.position,saved.rotation);
                    eyes.fieldOfView=fov;
                }
            }
            Verify(Piloting && sailing.Ship.Speed>8,"waterline film at speed");
        }

        void CaptureRudder(string name)
        {
            var camera = eyes.transform;
            var save = new UnityEngine.Pose(camera.position, camera.rotation);
            var from = new Vector3(0, .35f, -14.7f);
            camera.SetPositionAndRotation(from, Quaternion.LookRotation(new Vector3(0, -.69f, -10.5f) - from));
            view.Capture(name);
            camera.SetPositionAndRotation(save.position, save.rotation);
        }

        // Record outside the timing window. The patrol stays active during
        // the two camera samples and can interrupt the original turn.
        void LogHelmTurn(string stage)
        {
            var ship=sailing.Ship;
            Debug.Log($"PG-Test {stage} t={ship.Seconds:F2} pilot={ship.Pilot} wheel={ship.Wheel:F3} " +
                $"heading={ship.Heading:F1} speed={ship.Speed:F3} sail={ship.Canvas:F2} drive={sailing.Fitted:F2} " +
                $"wind={SeaWind.Current.Drive(ship.Heading):F3} boarding={BoardingActive} disabled={LocalHealth.Disabled}");
        }

        // Run on a fresh ship with one solo player or two clients. First pilot disconnects mid-turn.
        IEnumerator HelmTest()
        {
            bool waterline=solo && view && HasFlag("-waterlineFilm");
            int previousRate=Time.captureFramerate;
            if(waterline) Time.captureFramerate=60;
            CheckSteering();
            CheckSea();
            if (solo) CheckRudderHits();
            var start = Time.time;
            while (Playing && Time.time - start < 30)
            {
                if (crew.ContainsKey(LocalId) && (solo || crew.Count >= 2)) break;
                yield return null;
            }
            Verify(Playing && crew.ContainsKey(LocalId), "spawn");
            command.Yaw = 0;
            command.Move = Vector2.down;
            while (LocalFeet.y != .45f && Time.time - start < 32) yield return null;
            command.Move = Vector2.zero;
            yield return new WaitForSeconds(.35f);
            Verify(Sailing.Near(LocalFeet), "walk to wheel");
            if (view)
            {
                var delta = view.Ship.Find("Wheel - spin Y").GetComponent<Renderer>().bounds.center - eyes.transform.position;
                var rotation = Quaternion.LookRotation(delta);
                command.Yaw = rotation.eulerAngles.y;
                pitch = rotation.eulerAngles.x;
                yield return null;
                yield return null;
                Verify(FocusedHelm || sailing.Ship.Pilot != 0, "wheel focus");
                Verify(!view.DialVisible, "dial hidden on foot");
                view.Capture("WheelApproach");
            }
            OrderHelm(Order.Take);
            yield return new WaitForSeconds(.6f);
            if (HasFlag("-anchorTest"))
            {
                yield return AnchorTest();
                yield break;
            }
            if (Piloting)
            {
                Debug.Log("First pilot acquired");
                if (view) Verify(view.DialVisible, "pilot dial");
                if (view) view.Capture("HelmRest");
                if (solo && view)
                {
                    var blade = view.Ship.Find("Rudder bearing/" + Shipwright.Rudder.Part);
                    var tip = blade.InverseTransformPoint(new Vector3(0, -2.5f, -10.45f));
                    for (int i = 0; i < 16; i++)
                    {
                        OrderHelm(Order.Steer, -1);
                        yield return new WaitForSeconds(.1f);
                    }
                    OrderHelm(Order.Steer, 0);
                    yield return null;
                    Verify(blade.TransformPoint(tip).x < -.5f, "port blade");
                    view.Capture("HelmPort");
                    CaptureRudder("BladePort");
                    for (int i = 0; i < 17; i++)
                    {
                        OrderHelm(Order.Steer, 2);
                        yield return new WaitForSeconds(.1f);
                    }
                    Verify(Mathf.Abs(blade.TransformPoint(tip).x) < .001f, "blade returned to centre");
                }
                if(waterline)
                {
                    try { yield return WaterlineFilm(); }
                    finally { Time.captureFramerate=previousRate; }
                }
                else for (int i = 0; i < 3; i++)
                {
                    OrderHelm(Order.Raise);
                    if (solo && view && i < 2 && HasFlag("-wakeSpeeds"))
                    {
                        orbit = 132;
                        elevation = 28;
                        yield return new WaitForSeconds(6);
                        view.Capture(i == 0 ? "QuarterSail" : "HalfSail");
                    }
                }
                for (int i = 0; i < 10; i++)
                {
                    OrderHelm(Order.Steer, 1);
                    yield return new WaitForSeconds(.1f);
                }
                OrderHelm(Order.Steer, 0);
                yield return new WaitForSeconds(7);
                Verify(sailing.Ship.Speed > 8 && sailing.Ship.Wheel > .5f && sailing.Ship.Heading > 5, "full sail");
                if (view)
                {
                    view.Capture("HelmSpeed");
                    CaptureRudder("BladeStarboard");
                    orbit = 67;
                    elevation = 10;
                    yield return new WaitForSeconds(.75f);
                    view.Capture("Swell");
                    yield return new WaitForSeconds(1.1f);
                    view.Capture("SwellNext");
                    if (solo && HasFlag("-waterFrames"))
                    {
                        // The low angle sees the horizon. The high angle fills
                        // the screen with the wake and nearby, detailed water.
                        yield return MeasureView("broadside");
                        orbit = 132;
                        elevation = 46;
                        yield return MeasureView("wake");
                        LogHelmTurn("loaded");
                        Verify(Piloting && sailing.Ship.Speed > 8 && sailing.Ship.Wheel > .5f, "turn under load");
                        // A batch player has no window back buffer. Render the
                        // same camera at native size outside the timing window.
                        yield return new WaitForEndOfFrame();
                        if (Application.isBatchMode) view.Capture("WakeNative",Screen.width,Screen.height);
                        else
                        {
                            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                            frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                            System.IO.File.WriteAllBytes("Builds/WakeNative.png", frame.EncodeToPNG());
                            Destroy(frame);
                        }
                    }
                    if (solo && HasFlag("-wakeClip"))
                    {
                        System.IO.Directory.CreateDirectory("Builds/Wake");
                        Time.captureFramerate = 24;
                        for (int frame = 0; frame < 192; frame++)
                        {
                            float u = Mathf.SmoothStep(0, 1, frame / 191f);
                            orbit = Mathf.Lerp(67, 138, u);
                            elevation = Mathf.Lerp(10, 38, u);
                            yield return new WaitForEndOfFrame();
                            view.Capture($"Wake/Frame{frame:000}");
                        }
                        Time.captureFramerate = 0;
                    }
                }
                if (!solo)
                {
                    Debug.Log("Helm disconnect underway");
                    Application.Quit();
                    yield break;
                }
                OrderHelm(Order.Release);
            }
            else
            {
                Verify(!solo && sailing.Ship.Pilot != 0, "contested helm");
                Debug.Log("Second pilot waiting");
                while (sailing.Ship.Pilot != 0 && Time.time - start < 25) yield return null;
            }
            var old = sailing.Ship;
            yield return new WaitForSeconds(.6f);
            if (view) Verify(!view.DialVisible, "unattended helm dial");
            LogHelmTurn("unattended");
            Verify(old.Pilot == 0 && old.Wheel > .5f && old.Wheel == sailing.Ship.Wheel &&
                sailing.Ship.Speed > 8 && sailing.Ship.Heading != old.Heading, "unattended turn");
            OrderHelm(Order.Take);
            yield return new WaitForSeconds(.4f);
            Verify(Piloting, "handoff");
            OrderHelm(Order.Steer, 2);
            yield return new WaitForSeconds(.21f);
            OrderHelm(Order.Steer, 0);
            yield return new WaitForSeconds(.35f);
            var partialWheel = sailing.Ship.Wheel;
            yield return new WaitForSeconds(.3f);
            Verify(partialWheel > 0 && partialWheel < old.Wheel && sailing.Ship.Wheel == partialWheel, "interrupt centering");
            for (int i = 0; i < 17; i++)
            {
                OrderHelm(Order.Steer, 2);
                yield return new WaitForSeconds(.1f);
            }
            Verify(sailing.Ship.Wheel == 0, "centre stop");
            for (int i = 0; i < 3; i++) OrderHelm(Order.Lower);
            yield return new WaitForSeconds(3.5f);
            Verify(sailing.Ship.Canvas == 0 && sailing.Ship.Speed > 3, "coast");
            OrderHelm(Order.Release);
            yield return new WaitForSeconds(8);
            Verify(!Piloting && sailing.Ship.Speed == 0, "stop");
            Debug.Log("Helm test passed");
            Application.Quit();
        }
    }
}
