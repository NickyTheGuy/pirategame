using System.Collections;
using UnityEngine;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    // Run against a fresh solo voyage or two fresh clients on one server with -cannonTest.
    internal static class CannonPlaytest
    {
        // Choose the test shot by simulating a spread cone. The actual gun still
        // uses ordinary random dispersion, permissions and the authoritative pose.
        static bool LineUp(DeckSession deck, int i, float traverse, out float elevation)
        {
            var frame = deck.AuthorityFrame;
            var probe = new GunCycle(GunBattery.Target(i));
            for (elevation = 4; elevation < 22; elevation += .25f)
            {
                var bore = GunBattery.Bore(i, traverse, elevation);
                var muzzle = GunBattery.Pivot(i) + bore * Vector3.forward * deck.Battery.Length(i);
                bool clear = true;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    probe.Remaining = 0;
                    probe.Fire(frame.ToWorld(muzzle), frame.Rotation * bore, Vector2.up * sign);
                    probe.LaunchTime = frame.Time;
                    probe.Velocity += frame.AtMuzzle(muzzle);
                    if (probe.Step(2) != GunCycle.Impact.Wood ||
                        Mathf.Abs(probe.Position.y - probe.BoardHeight) > 1.02f) { clear = false; break; }
                }
                if (clear) return true;
            }
            return false;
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
            if (view) view.Capture("CannonAim");

            var start = guns[i];
            float deadline = Time.time + 8;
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
            { Fail("single hit"); yield break; }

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
            deck.GunCommand(i, Action.Fire, 22, 0);
            yield return new WaitForSeconds(2f);
            if (view) view.Capture("CannonSplash");
            if (guns[i].Shot != 2 || guns[i].Impact != GunCycle.Impact.Water)
            { Fail("water miss"); yield break; }
            if (!deck.IsSolo && guns[i ^ 2].Shot == 0) { Fail("remote shot"); yield break; }
            deck.GunCommand(i, Action.Leave);
            yield return new WaitForSeconds(.35f);
            if (deck.StationLocked) { Fail("leave"); yield break; }
            Debug.Log("Cannon test passed " + GunBattery.Label(i) + " / hit, reload, exit, re-aim, splash");
            Application.Quit();
        }

        static void Fail(string step)
        {
            Debug.LogError("Cannon test failed at " + step);
            Application.Quit(1);
        }
    }
}
