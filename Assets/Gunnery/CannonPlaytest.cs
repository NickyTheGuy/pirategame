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
            // A grazing shot may still be on its second arc at two seconds.
            float fired = Time.time;
            while (Time.time - fired < 5 && (guns[i].Shot < 2 || guns[i].Flying)) yield return null;
            var miss = guns[i];
            if (miss.Shot != 2 || miss.Flying || miss.Impact != GunCycle.Impact.Water)
            {
                Fail($"water miss ({miss.Shot} shots, flying={miss.Flying}, impact={miss.Impact}, skip={miss.SkipTime})");
                yield break;
            }
            Debug.Log($"Water miss after {Time.time-fired:F3}s, skip={miss.SkipTime:F3}");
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
                probe.Remaining = 0;
                if (!deck.Battery.Launch(probe, gun, turn, lift, deck.AuthorityFrame, offset)) return false;
                // Screen the water arc first. Only cast against the ship when
                // the wave itself is shallow enough to produce a rebound.
                probe.Step(3);
                if (!probe.Skipped) return false;
                probe.Remaining = 0;
                deck.Battery.Launch(probe, gun, turn, lift, deck.AuthorityFrame, offset);
                probe.Step(3, deck.Range);
                return probe.Skipped;
            }
            // Sample across the cone. A clean vertical pair alone can still
            // miss the narrow ridge at almost every sideways offset.
            float deadline = Time.time + 50, retry = 0;
            bool captured = false;
            while (Time.time < deadline)
            {
                var state = deck.Battery.Guns[gun];
                if (state.SkipTime > 0)
                {
                    if (view && firing && !captured && (deck.Sea.Time > state.SkipTime + .15f || !state.Flying))
                    {
                        view.Capture("SkipFan");
                        captured = true;
                    }
                    if (state.Impact != GunCycle.Impact.None)
                    {
                        if (state.Flying || state.ImpactTime <= state.SkipTime) { Fail("skip order"); yield break; }
                        Debug.Log($"Skip test passed, shot={state.Shot} at {state.SkipTime:F3} {state.SkipPoint:F2}, " +
                            $"{state.Impact} at {state.ImpactTime:F3} {state.Position:F2}");
                        yield return new WaitForSeconds(.48f);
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
                    for (float lift = 0; lift <= 9 && best < 7; lift++)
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
            var low = Shipwright.PatrolBrig.Fresh();
            var high = low;
            low.Hit(new() { Point = Vector3.down * 1.2f }, 0);
            high.Hit(new() { Point = Vector3.up * .6f }, 0);
            if (low.Water(12) <= high.Water(12) || low.At(12).position.y >= high.At(12).position.y)
            { Fail("waterline leak rate"); yield break; }
            var loaded = new Sailing();
            var dry = new Sailing();
            for (int j=0; j<180; j++) { loaded.Step(.02f,.8f); dry.Step(.02f); }
            if (dry.Ship.Motion.x - loaded.Ship.Motion.x < 1) { Fail("player draft"); yield break; }
            for (int j=0; j<180; j++) { loaded.Step(.02f); dry.Step(.02f); }
            if (Mathf.Abs(dry.Ship.Motion.x - loaded.Ship.Motion.x) > .01f) { Fail("bail recovery"); yield break; }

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
            float deadline = Time.time + 65;
            var guns = deck.Battery.Guns;
            int shots = 0;
            // The other brig may already have been replaced by the time our own sinks.
            bool sawRemoteDamage = false;
            while (range.Brigs[target].Afloat(deck.AuthorityFrame.Time) && Time.time < deadline)
            {
                sawRemoteDamage |= range.Brigs[target ^ 1].Scars.Length > 0;
                var gun = guns[i];
                if (!gun.Ready || !LineUp(deck, i, gun.Traverse, out float angle))
                { yield return null; continue; }
                deck.GunCommand(i, Action.Fire, gun.Traverse, angle);
                deck.GunCommand(i, Action.Fire, gun.Traverse, angle);
                shots++;
                yield return new WaitForSeconds(1.3f);
                if (view && shots == 1) view.Capture("BrigStrike");
                yield return new WaitForSeconds(.35f);
                if (guns[i].Shot != shots) { Fail("duplicate or dropped shot"); yield break; }
                var brig = range.Brigs[target];
                Debug.Log($"Practice {target} shot {shots} {guns[i].Impact} health={brig.Health} scars={brig.Scars.Length} water={brig.Water(deck.AuthorityFrame.Time)}");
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
