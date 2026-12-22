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

        static void CheckSea()
        {
            var rules = new Sailing();
            rules.Ship.Setting = 3;
            rules.Ship.Wheel = .8f;
            for (int j = 0; j < 600; ++j) rules.Step(.02f);
            var launch = new Ocean.Frame(rules.Ship);
            Vector3 board = GunBattery.Target(0);
            var muzzle = GunBattery.Pivot(0);
            var gun = new GunCycle(board);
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
            Verify((later.ToDeck(board)-launch.ToDeck(board)).magnitude > 1, "fixed practice board");
            Verify((later.ToWorld(later.ToDeck(board))-board).magnitude < .001f, "sea transform");
            Verify(gun.Flying && Vector3.Distance(gun.Position, origin + velocity * GunCycle.Travel(.5)
                - Vector3.up * GunCycle.Drop(.5)) < .002f, "independent trajectory");
            Verify(gun.Step(4) == GunCycle.Impact.Water && gun.Step(.02f) == GunCycle.Impact.None, "one wave impact");
            Debug.Log("Moving sea checks passed");
        }

        // Run on a fresh ship with one solo player or two clients. First pilot disconnects mid-turn.
        IEnumerator HelmTest()
        {
            CheckSteering();
            CheckSea();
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
                view.Capture("WheelApproach");
            }
            OrderHelm(Order.Take);
            yield return new WaitForSeconds(.6f);
            if (Piloting)
            {
                Debug.Log("First pilot acquired");
                if (view) view.Capture("HelmRest");
                for (int i = 0; i < 3; i++) OrderHelm(Order.Raise);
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
                    orbit = 67;
                    elevation = 10;
                    yield return new WaitForSeconds(.75f);
                    view.Capture("Swell");
                    yield return new WaitForSeconds(1.1f);
                    view.Capture("SwellNext");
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
