#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PirateGame.Gunnery
{
    public static class GunChecks
    {
        [MenuItem("Pirate Game/Checks/Gunnery")]
        public static void Run()
        {
            var limits = new GunCycle();
            limits.Aim(Vector2.one, 10);
            Require(limits.Traverse == 27 && limits.Elevation == GunCycle.MaxElevation, "Upper aim limits");
            limits.Aim(-Vector2.one, 10);
            Require(limits.Traverse == -27 && limits.Elevation == 0, "Lower aim limits");

            foreach (float elevation in new[] { 0f, 10.25f, 22f, GunCycle.MaxElevation })
            {
                var bore = Quaternion.Euler(-elevation, 90, 0);
                var muzzle = new Vector3(2,0,2) + Vector3.up * 1.3332f + bore * Vector3.forward * 1.53f;
                foreach (var sample in new[] { Vector2.zero, Vector2.right, Vector2.down })
                {
                    var expected = new GunCycle();
                    expected.Fire(muzzle, bore, sample);
                    var outcome = expected.Step(4);
                    Require(outcome == GunCycle.Impact.Water, "Open water");
                    foreach (float dt in new[] { 1f/15, 1f/60, 1f/144, .31f })
                    {
                        var shot = new GunCycle();
                        Require(shot.Fire(muzzle, bore, sample), "First shot");
                        Require(!shot.Fire(muzzle, bore, sample), "Double fire");
                        Require(Mathf.Abs(shot.Velocity.magnitude - GunCycle.Speed) < .001f, "Launch speed");
                        Require(Vector3.Angle(bore * Vector3.forward, shot.Velocity) <= GunCycle.SpreadDegrees + .001f, "Spread");
                        GunCycle.Impact result = GunCycle.Impact.None;
                        int ticks = 0;
                        while (ticks < 600 && shot.Flying)
                        {
                            Require(!shot.Ready, "No re-fire during a long flight");
                            result = shot.Step(dt);
                            ticks++;
                        }
                        Require(result == outcome && Vector3.Distance(shot.Position, expected.Position) < .001f, "Frame independent impact");
                        // High-angle misses can stay airborne longer than the reload.
                        if (ticks*dt < GunCycle.Reload-.001f) Require(!shot.Ready, "Early reload");
                        if (ticks*dt > GunCycle.Reload+.001f) Require(shot.Ready, "Reload during long flight");
                        shot.Step(GunCycle.Reload);
                        Require(shot.Ready && shot.Step(dt) == GunCycle.Impact.None, "Reload and single impact");
                    }
                }
            }
            for (int i = 0; i < GunBattery.Count; i++) CheckMount(i);
            Debug.Log("Gunnery checks passed");
        }

        static void CheckMount(int i)
        {
            var battery = new GunBattery(null);
            var feet = new Vector3(GunBattery.Side(i) * .51f, 0, GunBattery.Pivot(i).z);
            var take = new GunBattery.Request { Index = i, Kind = GunBattery.Action.Take };
            Require(!battery.Apply(1, Vector3.zero, take), "Too far");
            Require(!battery.Apply(1, feet + Vector3.up * DeckLayout.Hold, take), "Below deck");
            if (i % 2 == 1)
            {
                // Both bow guns are reachable here. Looking across the centreline selects the far one.
                var aisle = new Vector3(-.1f * GunBattery.Side(i),0,feet.z);
                Require(battery.Nearest(aisle) != i && battery.InRange(i,aisle),"Across the aisle");
            }
            Require(battery.Apply(1, feet, take), "Take " + GunBattery.Label(i));
            take.Turn++;
            Require(!battery.Apply(2, feet, take), "Second player denied");
            ref var gun = ref battery.Guns[i];
            var fire = new GunBattery.Request { Index = i, Turn = gun.Turn, Kind = GunBattery.Action.Fire,
                Traverse = gun.Traverse, Elevation = gun.Elevation };
            Require(!battery.Apply(2, feet, fire), "Wrong gunner");
            Require(battery.Apply(1, feet, fire), "First shot");
            Require(!battery.Apply(1, feet, fire), "No double fire");
            var aim = fire;
            aim.Kind = GunBattery.Action.Aim;
            aim.Traverse = 20;
            aim.Elevation = 4;
            var velocity = gun.Velocity;
            float reload = gun.Remaining;
            Require(!battery.Apply(2, feet, aim), "Only the gunner can re-aim");
            var tooHigh = aim;
            tooHigh.Elevation = GunCycle.MaxElevation + .1f;
            Require(!battery.Apply(1, feet, tooHigh), "Elevation limit on server");
            Require(battery.Apply(1, feet, aim), "Aim while shot is flying");
            Require(!battery.Apply(1, feet, fire) && gun.Traverse == 20 && gun.Elevation == 4,
                "Early shot cannot overwrite aim");
            Require(gun.Velocity == velocity && gun.Remaining == reload, "Shot and reload unaffected");
            battery.Release(1);
            take.Turn = gun.Turn;
            Require(battery.Apply(2, feet, take), "Handoff");
            battery.Step(2);
            Require(gun.Impact == GunCycle.Impact.Water && !gun.Ready, "Splash during reload");
            Require(battery.Guns[i ^ 1].Ready, "Other gun reload independent");
            aim.Turn = gun.Turn;
            aim.Traverse = 0;
            Require(battery.Apply(2, feet, aim), "New gunner can aim before reload ends");
            battery.Step(1.3f);
            Require(gun.Traverse == 0 && gun.Elevation == 4, "Aim persists after reload");
            Require(gun.Ready && gun.Shot == 1, "Ready after reload");
            fire.Turn = gun.Turn;
            fire.Elevation = 0;
            Require(battery.Apply(2, feet, fire), "Low shot");
            battery.Step(4);
            Require(gun.Impact == GunCycle.Impact.Water && gun.Shot == 2, "Splash");
            battery.Release(2);
            take.Turn = gun.Turn;
            Require(battery.Apply(2, feet, take) && !battery.Apply(2, feet, fire), "Stale shot denied");
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new System.InvalidOperationException(message);
        }
    }
}
#endif
