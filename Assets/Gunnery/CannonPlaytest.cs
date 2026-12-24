using System.Collections;
using UnityEngine;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    // Run against a fresh solo voyage or two fresh clients on one server with -cannonTest.
    internal static class CannonPlaytest
    {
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
            for (elevation = 1; elevation <= 22; elevation += .25f)
            {
                if (Clear(now, elevation) && (deck.IsSolo || Clear(later, elevation))) return true;
            }
            return false;

            bool Clear(Ocean.Frame frame, float pitch)
            {
                foreach (var offset in SpreadSamples)
                {
                    probe.Remaining = 0;
                    deck.Battery.Launch(probe, i, traverse, pitch, frame, offset);
                    if (probe.Step(2, deck.Range) != GunCycle.Impact.Wood ||
                        probe.Contact.Mark.Point.y > 1.3f) return false;
                }
                return true;
            }
        }

        public static IEnumerator Run(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(1);
            int i = deck.NearbyGun;
            if (i < 0) { Fail("no gun at spawn"); yield break; }
            Debug.Log("Cannon test at " + GunBattery.Label(i));
            var guns = deck.Battery.Guns;
            deck.GunCommand(i, Action.Take);
            yield return new WaitForSeconds(.4f);
            if (deck.LocalGun != i) { Fail("take"); yield break; }
            var sight = deck.GetComponent<GunView>();
            if (view)
            {
                if (!sight.RingVisible || sight.GuideVisible || Camera.main.fieldOfView != 43)
                { Fail("default cannon sight"); yield break; }
                view.Capture("CannonAim");
            }

            var start = guns[i];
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
            deck.GunCommand(i, Action.Fire, start.Traverse, start.Elevation);
            deck.GunCommand(i, Action.Fire, start.Traverse, start.Elevation);
            yield return new WaitForSeconds(.08f);
            if (view) view.Capture("CannonFire");
            yield return new WaitForSeconds(1.55f);
            if (view) view.Capture("CannonHit");
            if (guns[i].Shot != 1 || guns[i].Impact != GunCycle.Impact.Wood)
            { Fail($"single hit ({guns[i].Shot} shots, {guns[i].Impact})"); yield break; }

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
            yield return new WaitForSeconds(1.7f);
            if (!guns[i].Ready) { Fail("reload"); yield break; }
            deck.GunCommand(i, Action.Take);
            yield return new WaitForSeconds(.35f);
            deck.GunCommand(i, Action.Aim, 0, 5);
            yield return new WaitForSeconds(.2f);
            if (guns[i].Elevation != 5 || guns[i].Traverse != 0) { Fail("aim"); yield break; }
            // Aim outboard of the stern even when the waves lift the barrel.
            deck.GunCommand(i, Action.Fire, GunBattery.Side(i)*27, 0);
            yield return new WaitForSeconds(2f);
            if (view) view.Capture("CannonSplash");
            if (guns[i].Shot != 2 || guns[i].Impact != GunCycle.Impact.Water)
            { Fail("water miss"); yield break; }
            if (!deck.IsSolo)
            {
                deadline = Time.time + shotWindow;
                while (guns[i ^ 2].Shot == 0)
                {
                    if (Time.time > deadline) { Fail("remote shot"); yield break; }
                    yield return null;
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
        static bool Waterline(DeckSession deck, int mount, float traverse, out float elevation)
        {
            var frame = deck.AuthorityFrame;
            var probe = new GunCycle();
            for (elevation = 0; elevation <= 22; elevation += .125f)
            {
                probe.Remaining = 0;
                deck.Battery.Launch(probe, mount, traverse, elevation, frame, Vector2.zero);
                if (probe.Step(2, deck.Range) != GunCycle.Impact.Wood) continue;
                var hit = probe.Contact;
                float draft = deck.Range.Brigs[hit.Index].WaterLevel * 1.48f;
                if (hit.AboveSea <= .18f && hit.Mark.Point.y <= draft - 1.25f) return true;
            }
            return false;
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
                for (int j=0; j<900; j++) { loaded.Step(.02f,fill); dry.Step(.02f); }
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
                for (int pitch=0; pitch<=GunCycle.MaxElevation; pitch++)
                {
                    var frame = deck.AuthorityFrame;
                    var yaw = deck.Battery.Guns[mount].Traverse;
                    test.Remaining = step.Remaining = 0;
                    deck.Battery.Launch(test,mount,yaw,pitch,frame,Vector2.zero);
                    deck.Battery.Launch(step,mount,yaw,pitch,frame,Vector2.zero);
                    var expected = test.Step(8,range);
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
            bool sawRemoteDamage = false;
            while (range.Brigs[target].Afloat(deck.AuthorityFrame.Time) && Time.time < deadline)
            {
                sawRemoteDamage |= range.Brigs[target ^ 1].Scars.Length > 0;
                var gun = guns[i];
                if (!gun.Ready || !Waterline(deck, i, gun.Traverse, out float angle))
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
                if (view && shots == 2) view.Capture("BrigDamage");
            }
            var wreck = range.Brigs[target];
            if (wreck.Afloat(deck.AuthorityFrame.Time) || wreck.Scars.Length < 3 || shots < 3)
            { Fail("foundering"); yield break; }
            yield return new WaitForSeconds(2.3f);
            if (view) view.Capture("BrigSink");
            if (!deck.IsSolo && !sawRemoteDamage && range.Brigs[target ^ 1].Scars.Length == 0)
            { Fail("remote damage"); yield break; }
            while (range.Brigs[target].Generation == 0 && Time.time < deadline+15) yield return null;
            var fresh = range.Brigs[target];
            if (fresh.Generation != 1 || fresh.Health != 100 || fresh.Scars.Length != 0 || fresh.Flow != 0)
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
