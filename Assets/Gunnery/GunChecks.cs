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
            Require(limits.Traverse == 27 && limits.Elevation == 22, "Upper aim limits");
            limits.Aim(-Vector2.one, 10);
            Require(limits.Traverse == -27 && limits.Elevation == 0, "Lower aim limits");

            foreach (float elevation in new[] { 0f, 9.13f, 22f })
            {
                var bore = Quaternion.Euler(-elevation, 90, 0);
                var muzzle = GunCycle.Station + Vector3.up * 1.3332f + bore * Vector3.forward * 1.53f;
                foreach (var sample in new[] { Vector2.zero, Vector2.right, Vector2.down })
                {
                    var expected = new GunCycle();
                    expected.Fire(muzzle, bore, sample);
                    var outcome = expected.Step(4);
                    Require(outcome == (elevation == 9.13f ? GunCycle.Impact.Wood : GunCycle.Impact.Water), "Impact type");
                    foreach (float dt in new[] { 1f/15, 1f/60, 1f/144, .31f })
                    {
                        var shot = new GunCycle();
                        Require(shot.Fire(muzzle, bore, sample), "First shot");
                        Require(!shot.Fire(muzzle, bore, sample), "Double fire");
                        Require(Mathf.Abs(shot.Velocity.magnitude - GunCycle.Speed) < .001f, "Launch speed");
                        Require(Vector3.Angle(bore * Vector3.forward, shot.Velocity) <= GunCycle.SpreadDegrees + .001f, "Spread");
                        GunCycle.Impact result = GunCycle.Impact.None;
                        for (int i = 0; i < 600 && shot.Flying; i++) result = shot.Step(dt);
                        Require(result == outcome && Vector3.Distance(shot.Position, expected.Position) < .001f, "Frame independent impact");
                        Require(!shot.Ready, "Early reload");
                        shot.Step(GunCycle.Reload);
                        Require(shot.Ready && shot.Step(dt) == GunCycle.Impact.None, "Reload and single impact");
                    }
                }
            }
            Debug.Log("Gunnery checks passed");
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new System.InvalidOperationException(message);
        }
    }
}
#endif
