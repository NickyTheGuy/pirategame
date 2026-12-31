using System.Collections;
using UnityEngine;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    // Run against a fresh solo voyage or two fresh clients on one server with -cannonTest.
    internal static class CannonPlaytest
    {
        // Opt-in capture of Unity's real listener mix alongside the gameplay frames.
        internal sealed class Mix : System.IDisposable
        {
            readonly System.IO.BinaryWriter output;
            readonly int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
            float peak;
            int frames;
            internal Mix(string name="Cannons")
            {
                if(!AudioRenderer.Start()) throw new System.InvalidOperationException("Audio capture unavailable");
                output=new System.IO.BinaryWriter(System.IO.File.Create($"{name}-{AudioSettings.outputSampleRate}-{channels}.f32"));
            }
            internal void Render(bool keep=true)
            {
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                using var pcm=new Unity.Collections.NativeArray<float>(count,Unity.Collections.Allocator.Temp);
                if(count==0 || !AudioRenderer.Render(pcm)) throw new System.InvalidOperationException("Empty audio mix");
                if(!keep) return;
                frames++;
                for(int i=0;i<count;i++)
                {
                    peak=Mathf.Max(peak,Mathf.Abs(pcm[i]));
                    output.Write(pcm[i]);
                }
            }
            public void Dispose()
            {
                AudioRenderer.Stop();
                output.Dispose();
                Debug.Log($"Captured audio frames {frames}, peak {peak:F4}");
                if(peak<=.05f || peak>=1) Fail("silent or clipped mix");
            }
        }

        // Sideways dispersion can catch a gun or a rail beside a clean centre shot.
        static readonly Vector2[] SpreadSamples =
        {
            Vector2.down, Vector2.up, Vector2.zero, Vector2.left, Vector2.right,
            new(-.707f, .707f), new(.707f, .707f), new(-.707f, -.707f), new(.707f, -.707f)
        };

        // Search the actual sweep for a shot whose spread stays on the hull.
        static bool LineUp(DeckSession deck, int i, float traverse, out float elevation)
        {
            var probe = new GunCycle();
            // At rest, allow for the deck rolling between the last snapshot and server fire.
            // Forecast on a copy only. Never move the actual ship or remove shot spread.
            var ship = deck.SailingSnapshot;
            var now = deck.AuthorityFrame;
            for (int tick = 0; tick < 10; tick++) Ocean.Step(ref ship, .02f);
            var later = new Ocean.Frame(ship);
            for (elevation = GunCycle.MinElevation; elevation <= 12; elevation += .25f)
            {
                if (Clear(now, elevation) && (deck.IsSolo || Clear(later, elevation))) return true;
            }
            return false;

            bool Clear(Ocean.Frame frame, float pitch)
            {
                foreach (var offset in SpreadSamples)
                {
                    probe.Flying = false;
                    probe.Remaining = 0;
                    deck.Battery.Launch(probe, i, traverse, pitch, frame, offset);
                    if (probe.Step(2, deck.Range) != GunCycle.Impact.Wood ||
                        probe.Contact.Index != i/2 || probe.Contact.Mark.Point.y > 1.3f) return false;
                }
                return true;
            }
        }

        public static IEnumerator Run(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(1);
            int i = deck.NearbyGun;
            if (i < 0) { Fail("no gun at spawn"); yield break; }
            if (deck.Battery.Speed(i)!=70) { Fail("standard gun speed"); yield break; }
            Debug.Log("Cannon test at " + GunBattery.Label(i));
            var guns = deck.Battery.Guns;
            deck.GunCommand(i, Action.Take);
            yield return new WaitForSeconds(.4f);
            if (deck.LocalGun != i) { Fail("take"); yield break; }
            var sight = deck.GetComponent<GunView>();
            bool soundCheck=view && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-soundCheck")>=0;
            bool remoteBlast=false,remoteWork=false,remoteHit=false;
            if(soundCheck && !deck.IsSolo) deck.StartCoroutine(ListenAcrossDeck());
            IEnumerator ListenAcrossDeck()
            {
                while(!remoteBlast || !remoteWork || !remoteHit)
                {
                    remoteBlast|=sight.FiringSound(i ^ 2);
                    remoteWork|=sight.HandlingSound(i ^ 2);
                    remoteHit|=sight.ImpactSound(i ^ 2);
                    yield return null;
                }
            }
            if (view)
            {
                if (!sight.RingVisible || sight.GuideVisible || Camera.main.fieldOfView != 43)
                { Fail("default cannon sight"); yield break; }
                view.Capture("CannonAim");
                // The server keeps rolling the deck during synchronous PNG encoding.
                // Line up from a fresh snapshot once the readback has finished.
                if(!deck.IsSolo)
                {
                    float captured=deck.AuthorityFrame.Time,limit=Time.time+3;
                    while(deck.AuthorityFrame.Time<=captured && Time.time<limit) yield return null;
                }
            }

            var start = guns[i];
            bool impacts=view && deck.IsSolo && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-impactClip")>=0;
            IEnumerator RecordStrike(string name)
            {
                System.IO.Directory.CreateDirectory($"Builds/{name}");
                Time.captureFramerate=24;
                using var recording=soundCheck ? new Mix(name) : null;
                var frame=new WaitForEndOfFrame();
                int hit=-1;
                bool heard=false;
                for(int j=0;j<192;j++)
                {
                    yield return frame;
                    recording?.Render();
                    view.Capture($"{name}/Frame{j:0000}");
                    if(guns[i].Impact==GunCycle.Impact.None) continue;
                    if(hit<0)
                    {
                        hit=j;
                        Debug.Log($"{name} contact {j} at {guns[i].Position}, normal {guns[i].Normal}, skip {guns[i].SkipTime}");
                    }
                    heard|=sight.ImpactSound(i);
                    if(j-hit>=60) break;
                }
                Time.captureFramerate=0;
                if(hit<0 || (soundCheck && !heard)) Fail($"{name} impact or sound missing");
            }
            bool recoil=view && deck.IsSolo && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recoilClip")>=0;
            if(recoil)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Sight");
            }
            // Opposite broadsides get clear shots at different points in the swell.
            const float shotWindow = 25;
            float deadline = Time.time + shotWindow;
            float angle;
            while (!LineUp(deck, i, start.Traverse, out angle))
            {
                if (Time.time > deadline) { Fail("wave timing"); yield break; }
                yield return null;
            }
            start.Elevation = angle;
            if(impacts) sight.AimForCapture(start.Traverse,start.Elevation);
            var mix=recoil && !impacts && soundCheck ? new Mix() : null;
            deck.GunCommand(i, Action.Fire, start.Traverse, start.Elevation);
            deck.GunCommand(i, Action.Fire, start.Traverse, start.Elevation);
            if(impacts) yield return RecordStrike("Timber");
            else if(recoil)
            {
                var frame=new WaitForEndOfFrame();
                for(int j=0;j<40;j++)
                {
                    yield return frame;
                    mix?.Render();
                    view.Capture($"Sight/Frame{j:0000}");
                }
                mix?.Dispose();
                Time.captureFramerate=0;
            }
            else
            {
                yield return new WaitForSeconds(.08f);
                if (view) view.Capture("CannonFire");
                yield return new WaitForSeconds(1.55f);
                if(!deck.IsSolo)
                {
                    deadline=Time.time+1;
                    while(guns[i].Impact==GunCycle.Impact.None && Time.time<deadline) yield return null;
                }
            }
            if (view) view.Capture("CannonHit");
            if (guns[i].Shot != 1 || guns[i].Impact != GunCycle.Impact.Wood)
            { Fail($"single hit ({guns[i].Shot} shots, {guns[i].Impact})"); yield break; }

            if (view && deck.IsSolo)
            {
                var hull=deck.Range.Timber(i/2);
                if(hull.Cuts.Count!=1 || hull.Cuts[0].Hits!=1)
                { Fail("one timber strike"); yield break; }
                var cut=hull.Cuts[0];
                var point=new Vector3(cut.X,cut.Y,cut.Z);
                Debug.Log($"PG-Test cannon strike on ship {i/2} at {point:F3}");
                // Clear the sights from the inspection frame. CannonHit above
                // remains the firing sailor's unmodified gameplay view.
                sight.HideSightForCapture();
                SailPlaytest.Picture(deck,view,"CannonTimber",point+new Vector3(Mathf.Sign(point.x)*3.5f,.82f,.47f),point,36,null,i/2);
                sight.RestoreSight();
            }
            deck.GunCommand(i, Action.Aim, 12, 7);
            yield return new WaitForSeconds(.30f);
            if (guns[i].Ready || guns[i].Traverse != 12 || guns[i].Elevation != 7 || guns[i].Shot != 1)
            { Fail("aim during reload"); yield break; }
            Debug.Log("Aim during reload confirmed");
            deck.GunCommand(i, Action.Leave);
            yield return new WaitForSeconds(.45f);
            if (deck.StationLocked || guns[i].Ready || deck.NearbyGun != i)
            { Fail("leave during reload"); yield break; }
            if (view) view.Capture("CannonWalk");
            yield return new WaitForSeconds(guns[i].Remaining+.35f);
            if (!guns[i].Ready) { Fail("reload"); yield break; }
            deck.GunCommand(i, Action.Take);
            yield return new WaitForSeconds(.35f);
            deck.GunCommand(i, Action.Aim, 0, 5);
            yield return new WaitForSeconds(.2f);
            if (guns[i].Elevation != 5 || guns[i].Traverse != 0) { Fail("aim"); yield break; }
            // Aim outboard of the stern even when the waves lift the barrel.
            float outboard=GunBattery.Side(i)*27;
            float pitch=impacts ? -6 : GunCycle.MinElevation;
            // The first shot still tests leaving the station mid-reload.
            // Follow the second shot all the way to ready in the live sight.
            bool reload=view && deck.IsSolo && !impacts &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-reloadClip")>=0;
            if(reload)
            {
                System.IO.Directory.CreateDirectory("Builds/Reload");
                Time.captureFramerate=24;
            }
            if(impacts || reload) sight.AimForCapture(outboard,pitch);
            var stationMix=reload && soundCheck ? new Mix("Sight") : null;
            deck.GunCommand(i, Action.Fire, outboard, pitch);
            // A grazing shot may still be on its second arc at two seconds.
            float fired = Time.time;
            if(impacts) yield return RecordStrike("Water");
            if(reload)
            {
                var frame=new WaitForEndOfFrame();
                int lifted=0;
                for(int j=0;j<Mathf.CeilToInt((deck.Battery.ReloadTime+.5f)*24);j++)
                {
                    yield return frame;
                    if(!sight.RammerVisible(i)) { Fail("rammer disappeared"); yield break; }
                    if(!sight.RammerParked(i)) lifted++;
                    stationMix?.Render();
                    view.Capture($"Reload/Frame{j:0000}");
                }
                Time.captureFramerate=0;
                stationMix?.Dispose();
                if(lifted<48 || !sight.RammerParked(i) || !guns[i].Ready)
                { Fail("rammer lifted and put away before ready"); yield break; }
            }
            while (Time.time - fired < 5 && (guns[i].Shot < 2 || guns[i].Flying)) yield return null;
            var miss = guns[i];
            if (miss.Shot != 2 || miss.Flying || miss.Impact != GunCycle.Impact.Water)
            {
                Fail($"water miss ({miss.Shot} shots, flying={miss.Flying}, impact={miss.Impact}, skip={miss.SkipTime})");
                yield break;
            }
            Debug.Log($"Water miss at {miss.ImpactTime:F3}s, skip={miss.SkipTime:F3}");
            yield return new WaitForSeconds(.38f);
            if (view) view.Capture("CannonSplash");
            if (!deck.IsSolo)
            {
                deadline = Time.time + shotWindow;
                while (guns[i ^ 2].Shot == 0)
                {
                    if (Time.time > deadline) { Fail("remote shot"); yield break; }
                    yield return null;
                }
                if(soundCheck)
                {
                    deadline=Time.time+4;
                    while((!remoteBlast || !remoteWork || !remoteHit) && Time.time<deadline) yield return null;
                    if(!remoteBlast || !remoteWork || !remoteHit)
                    { Fail($"remote cannon sound (blast={remoteBlast}, reload={remoteWork}, impact={remoteHit})"); yield break; }
                    Debug.Log("Remote cannon blast, reload and impact heard");
                }
            }
            if (view && deck.IsSolo)
            {
                deck.DebugShotGuide = true;
                yield return new WaitForEndOfFrame();
                if (!sight.GuideVisible || sight.RingVisible) { Fail("debug guide"); yield break; }
                view.Capture("CannonDebug");
                deck.InMenu = true;
                yield return new WaitForEndOfFrame();
                if (sight.GuideVisible || sight.RingVisible) { Fail("sight during pause"); yield break; }
                deck.DebugShotGuide = false;
                deck.InMenu = false;
                yield return new WaitForEndOfFrame();
                if (!sight.RingVisible || sight.GuideVisible || guns[i].Shot != 2)
                { Fail("restore normal sight"); yield break; }
            }
            deck.GunCommand(i, Action.Leave);
            yield return new WaitForSeconds(.35f);
            if (deck.StationLocked || (view && (sight.GuideVisible || sight.RingVisible)))
            { Fail("leave"); yield break; }
            Debug.Log("Cannon test passed " + GunBattery.Label(i) + " / hit, reload, exit, re-aim, splash");
            Application.Quit();
        }

        // A vertical plank at a known distance along the underwater leg.
        sealed class Plank : IShotTarget
        {
            internal float Z;
            public bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact hit)
            {
                hit = default;
                if (a.z >= Z || b.z < Z) return false;
                float f = (Z - a.z) / (b.z - a.z);
                hit.Time = Mathf.Lerp(start, end, f);
                hit.Kind = GunCycle.Impact.Wood;
                hit.Point = Vector3.Lerp(a, b, f);
                hit.Normal = Vector3.back;
                return true;
            }
        }

        static bool WaterCarryCheck()
        {
            // At a fixed 35 m broadside a long gun should arrive first. Penetration
            // depends on incidence relative to each gun's own muzzle velocity.
            foreach (float speed in new[] { 50f, 60f, 70f, 90f })
            {
                var ball = new GunCycle();
                if (!ball.Fire(Vector3.up * 5,Quaternion.identity,Vector2.zero,speed)) return false;
                if (ball.Step(1,new Plank { Z = 35 }) != GunCycle.Impact.Wood ||
                    Mathf.Abs(ball.FlightSeconds-GunCycle.Duration(35,speed))>.0001f ||
                    Mathf.Abs(ball.NormalPower-(1-.055f*35/speed))>.0001f) return false;
            }
            var muzzle = Vector3.up * (Ocean.Level + .45f);
            var bore = Quaternion.Euler(15, 0, 0);
            var shot = new GunCycle();
            shot.Fire(muzzle, bore, Vector2.zero);
            if (shot.Step(2) != GunCycle.Impact.Water) return false;
            var entry = shot.Position;
            var tangent = shot.Velocity.normalized;
            var plank = new Plank();
            foreach (float distance in new[] { .25f, 3.95f, 4.05f })
            foreach (float dt in new[] { 2f, .02f, .007f })
            {
                var target = entry + tangent * distance;
                plank.Z = target.z;
                shot.Remaining = 0;
                if (!shot.Fire(muzzle, bore, Vector2.zero)) return false;
                GunCycle.Impact result = GunCycle.Impact.None;
                while (shot.Flying) result = shot.Step(dt, plank);
                if (distance > GunCycle.WaterCarry)
                {
                    if (result != GunCycle.Impact.Water || Vector3.Distance(shot.Position, entry) > .001f) return false;
                }
                else if (result != GunCycle.Impact.Wood || Vector3.Distance(shot.Position, target) > .001f ||
                    (shot.NormalPower >= .75f) != (distance < 1)) return false;
                if (shot.Step(dt, plank) != GunCycle.Impact.None) return false;
            }
            return true;
        }

        // Start the interruption and replacement checks at the instant the hold fills.
        internal static void Flood(ref Shipwright.PatrolBrig brig, float time)
        {
            var damage = new Shipwright.HullDamage();
            damage.ReadWater(Shipwright.HullDamage.Capacity);
            brig.SampleHull(damage, time);
        }

        // LineUp deliberately keeps the whole spread out of the water. To sink a ship,
        // skim the wave with the centre instead and allow dispersed balls to splash.
        static bool Waterline(DeckSession deck, int mount, float traverse, out float elevation,bool square)
        {
            var frame = deck.AuthorityFrame;
            var probe = new GunCycle();
            for (elevation = GunCycle.MinElevation; elevation <= 12; elevation += .125f)
            {
                probe.Flying = false;
                probe.Remaining = 0;
                deck.Battery.Launch(probe, mount, traverse, elevation, frame, Vector2.zero);
                if (probe.Step(2, deck.Range) != GunCycle.Impact.Wood || probe.Contact.Index!=mount/2) continue;
                var hit = probe.Contact;
                float draft = deck.Range.Brigs[hit.Index].WaterLevel * 1.48f;
                // During the critical drill aim just above the crest on the
                // first few shots. Normal dispersion and server timing apply.
                if (square && (hit.AboveSea<.03f || probe.NormalPower<Shipwright.HullDamage.CriticalPower)) continue;
                if (hit.AboveSea <= .18f && hit.Mark.Point.y <= draft - 1.25f) return true;
            }
            return false;
        }

        // First client fires from spawn. A second watches the same snapshot.
        public static IEnumerator Skip(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(2);
            const int gun = 0;
            bool firing = deck.NearbyGun == gun;
            if (firing) deck.GunCommand(gun, Action.Take);
            yield return new WaitForSeconds(.4f);
            if (firing && deck.LocalGun != gun) { Fail("skip station"); yield break; }
            var probe = new GunCycle();
            bool Grazes(float turn, float lift, Vector2 offset)
            {
                probe.Flying = false;
                probe.Remaining = 0;
                if (!deck.Battery.Launch(probe, gun, turn, lift, deck.AuthorityFrame, offset)) return false;
                // Screen the water arc first. Only cast against the ship when
                // the wave itself is shallow enough to produce a rebound.
                probe.Step(3);
                if (!probe.Skipped) return false;
                probe.Flying = false;
                probe.Remaining = 0;
                deck.Battery.Launch(probe, gun, turn, lift, deck.AuthorityFrame, offset);
                probe.Step(3, deck.Range);
                return probe.Skipped;
            }
            // Sample across the cone. A clean vertical pair alone can still
            // miss the narrow ridge at almost every sideways offset.
            float deadline = Time.time + 50, retry = 0;
            bool captured = false;
            var sight=deck.GetComponent<GunView>();
            bool listen=view && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-soundCheck")>=0;
            bool heardSkip=false;
            while (Time.time < deadline)
            {
                var state = deck.Battery.Guns[gun];
                if (state.SkipTime > 0)
                {
                    if(listen) heardSkip|=sight.SkipSound(gun);
                    if (view && firing && !captured && (deck.Sea.Time > state.SkipTime + .15f || !state.Flying))
                    {
                        view.Capture("SkipFan");
                        captured = true;
                    }
                    if (state.Impact != GunCycle.Impact.None)
                    {
                        if (state.Flying || state.ImpactTime <= state.SkipTime) { Fail("skip order"); yield break; }
                        float age=deck.Sea.Time-state.ImpactTime;
                        bool heardLanding=false;
                        // The two contacts can arrive in one snapshot. Observe
                        // both sources after the view has processed that frame.
                        float until=Time.time+.48f;
                        do
                        {
                            yield return null;
                            if(!listen) continue;
                            heardSkip|=sight.SkipSound(gun);
                            heardLanding|=sight.ImpactSound(gun);
                        } while(Time.time<until);
                        if(listen)
                        {
                            Debug.Log($"Skip playback {heardSkip}, landing {heardLanding}, age {age:F3}s");
                            bool audible=state.Impact==GunCycle.Impact.Water || state.Impact==GunCycle.Impact.Wood;
                            if(!heardSkip || (audible && !heardLanding)) { Fail("skip and landing audio"); yield break; }
                        }
                        Debug.Log($"Skip test passed, shot={state.Shot} at {state.SkipTime:F3} {state.SkipPoint:F2}, " +
                            $"{state.Impact} at {state.ImpactTime:F3} {state.Position:F2}");
                        if (view && firing) view.Capture("SkipLanding");
                        if (firing) deck.GunCommand(gun,Action.Leave);
                        yield return new WaitForSeconds(.4f);
                        Application.Quit();
                        yield break;
                    }
                }
                else if (firing && state.Ready && Time.time >= retry)
                {
                    retry = Time.time + .08f;
                    int best = 0;
                    Vector2 aim = default;
                    for (float turn = -26; turn <= 26 && best < 7; turn += 4)
                    for (float lift = -6; lift <= 4 && best < 7; lift++)
                    {
                        if (!Grazes(turn,lift,Vector2.zero)) continue;
                        int hits = 0;
                        foreach (var sample in SpreadSamples)
                            if (sample != Vector2.zero && Grazes(turn,lift,sample*.67f)) hits++;
                        if (hits <= best) continue;
                        best = hits;
                        aim = new Vector2(turn,lift);
                    }
                    if (best >= 4)
                    {
                        if(view) sight.AimForCapture(aim.x,aim.y);
                        deck.GunCommand(gun,Action.Fire,aim.x,aim.y);
                        retry = Time.time + 1;
                    }
                }
                yield return null;
            }
            Fail($"no skip in the firing window after {deck.Battery.Guns[gun].Shot} shots");
        }

        // Real cannon requests and normal simulation, with no forced outcomes.
        public static IEnumerator Brig(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(1);
            var range = deck.Range;
            if (!WaterCarryCheck()) { Fail("underwater carry, power and single splash"); yield break; }
            Debug.Log("Water carry passed: shallow, deep and beyond reach");
            var low = Shipwright.PatrolBrig.Fresh();
            var high = low;
            var damage = new Shipwright.HullDamage();
            damage.Hit(1, 2, 0, 100);
            damage.Step(12);
            low.SampleHull(damage, 12);
            if (low.WaterLevel <= high.WaterLevel || low.At(12).position.y >= high.At(12).position.y)
            { Fail("brig draft"); yield break; }
            var waveHull = new Shipwright.HullDamage();
            waveHull.Hit(1, 2, 0, 50, -1.1f);
            bool crest = false, trough = false;
            for (int j=0; j<500; j++)
            {
                Ocean.Flood(waveHull, Pose.identity, j*.02f, .02f);
                crest |= waveHull.Inflow > 0;
                trough |= waveHull.Inflow == 0;
            }
            if (!crest || !trough || waveHull.Water <= 0) { Fail("intermittent breach"); yield break; }
            var loaded = new Sailing();
            var dry = new Sailing();
            for (int j=0; j<180; j++) { loaded.Step(.02f,.8f); dry.Step(.02f); }
            if (dry.Ship.Motion.x - loaded.Ship.Motion.x < 1) { Fail("player draft"); yield break; }
            for (int j=0; j<180; j++) { loaded.Step(.02f); dry.Step(.02f); }
            if (Mathf.Abs(dry.Ship.Motion.x - loaded.Ship.Motion.x) > .01f) { Fail("bail recovery"); yield break; }

            loaded.Ship.Setting = dry.Ship.Setting = 3;
            loaded.Ship.Wheel = dry.Ship.Wheel = 1;
            foreach (float fill in new[] { .5f, .9f, 0f })
            {
                // Compare at equal wind angles. Left to turn independently, the
                // flooded ship changes course more slowly and sees different wind.
                for (int j=0; j<900; j++)
                {
                    loaded.Ship.Heading = dry.Ship.Heading;
                    loaded.Step(.02f,fill);
                    dry.Step(.02f);
                }
                float ratio = fill > .5f ? .8f : 1;
                if (Mathf.Abs(loaded.Ship.Speed / dry.Ship.Speed - ratio) > .01f ||
                    Mathf.Abs(loaded.Ship.TurnRate / dry.Ship.TurnRate - ratio) > .01f)
                { Fail("flood handling and recovery"); yield break; }
            }

            var approach = new Sailing.State { Heading=90, Position=new Vector2(26.2f,0) };
            for (int j=0; j<80; j++)
            {
                approach.Position.x += .16f;
                range.Step(ref approach, .02f);
            }
            if (approach.Position.x > 27 || approach.Slide.x > -7) { Fail("sailing through brig"); yield break; }

            // Compare a guide-style forecast against the same shot stepped at 50 Hz.
            var test = new GunCycle();
            var step = new GunCycle();
            for (int mount=0; mount<GunBattery.Count; mount++)
            {
                int contacts = 0;
                for (int pitch=(int)GunCycle.MinElevation; pitch<=GunCycle.MaxElevation; pitch++)
                {
                    var frame = deck.AuthorityFrame;
                    var yaw = deck.Battery.Guns[mount].Traverse;
                    test.Remaining = step.Remaining = 0;
                    deck.Battery.Launch(test,mount,yaw,pitch,frame,Vector2.zero);
                    deck.Battery.Launch(step,mount,yaw,pitch,frame,Vector2.zero);
                    var expected = test.Step(15,range);
                    GunCycle.Impact actual = GunCycle.Impact.None;
                    while (step.Flying) actual = step.Step(.02f,range);
                    if (actual != expected || Vector3.Distance(step.Position,test.Position) > .015f)
                    { Fail($"forecast {mount} at {pitch}"); yield break; }
                    if (actual == GunCycle.Impact.Wood) contacts++;
                }
                Debug.Log($"Forecast check mount {mount}, {contacts} contacts");
            }

            int i = deck.NearbyGun;
            if (i < 0) { Fail("spawn"); yield break; }
            int target = i / 2;
            deck.GunCommand(i,Action.Take);
            yield return new WaitForSeconds(.5f);
            if (i != deck.LocalGun) { Fail("mount"); yield break; }
            float deadline = Time.time + 145;
            var guns = deck.Battery.Guns;
            int shots = 0;
            // The other brig may already have been replaced by the time our own sinks.
            bool sawRemoteDamage = false, sawCritical=false;
            bool aimSquare=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-criticalTest")>=0;
            var sight=deck.GetComponent<GunView>();
            while (range.Brigs[target].Afloat(deck.AuthorityFrame.Time) && Time.time < deadline)
            {
                sawRemoteDamage |= range.Brigs[target ^ 1].Scars.Length > 0;
                var gun = guns[i];
                if (!gun.Ready || !Waterline(deck, i, gun.Traverse, out float angle,aimSquare && !sawCritical && Time.time<deadline-109))
                { yield return null; continue; }
                deck.GunCommand(i, Action.Fire, gun.Traverse, angle);
                deck.GunCommand(i, Action.Fire, gun.Traverse, angle);
                shots++;
                yield return new WaitForSeconds(1.3f);
                if (view && shots == 1) view.Capture("BrigStrike");
                yield return new WaitForSeconds(.35f);
                if (guns[i].Shot != shots) { Fail("duplicate or dropped shot"); yield break; }
                var brig = range.Brigs[target];
                Debug.Log($"Practice {target} shot {shots} {guns[i].Impact} health={brig.Health} scars={brig.Scars.Length} water={brig.WaterLevel} flow={brig.Flow}");
                var cuts=range.Timber(target).Cuts;
                int critical=0;
                foreach(var opening in cuts) if(opening.Critical) critical++;
                Debug.Log($"PG-Test ship {target} cuts {cuts.Count} critical {critical}");
                if (view && critical>0 && !sawCritical)
                {
                    sawCritical=true;
                    view.Capture("CriticalFromGun",1920);
                    var cut=cuts.Find(c=>c.Critical);
                    var at=new Vector3(cut.X,cut.Y,cut.Z);
                    sight.HideSightForCapture();
                    SailPlaytest.Picture(deck,view,"BrigCritical",at+new Vector3(Mathf.Sign(at.x)*4,1.01f,-.7f),at,34,null,target);
                    sight.RestoreSight();
                }
                if (view && shots == 2) view.Capture("BrigDamage");
            }
            var wreck = range.Brigs[target];
            // A critical can flood the hold before three balls connect.
            // Check what actually let water in and insist on a full hold.
            int breaches=0, severe=0;
            foreach(var cut in range.Timber(target).Cuts)
            {
                if (!cut.Open) continue;
                breaches++;
                if (cut.Critical) severe++;
            }
            Debug.Log($"PG-Test foundering shots={shots} scars={wreck.Scars.Length} openings={breaches} critical={severe} fill={wreck.WaterLevel:F3}");
            if (wreck.Afloat(deck.AuthorityFrame.Time) || wreck.WaterLevel<.9999f || breaches==0 ||
                wreck.Scars.Length==0 || shots==0 || severe==0 && (wreck.Scars.Length<3 || shots<3))
            { Fail("foundering"); yield break; }
            yield return new WaitForSeconds(2.3f);
            if (view) view.Capture("BrigSink");
            if (!deck.IsSolo && !sawRemoteDamage && range.Brigs[target ^ 1].Scars.Length == 0)
            { Fail("remote damage"); yield break; }
            while (range.Brigs[target].Generation == 0 && Time.time < deadline+15) yield return null;
            var fresh = range.Brigs[target];
            if (fresh.Generation != 1 || fresh.Health != 100 || fresh.Scars.Length != 0 ||
                fresh.Flow != 0 || fresh.WaterLevel!=0 || range.Timber(target).Cuts.Count!=0)
            { Fail("replacement"); yield break; }
            if (view) view.Capture("BrigReset");
            Debug.Log("Brig test passed: flood, draft, sink and replacement");
            Application.Quit();
        }

        static void Fail(string step)
        {
            Debug.LogError("Cannon test failed at " + step);
            Application.Quit(1);
        }
    }
}
