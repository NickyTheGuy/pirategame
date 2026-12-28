using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Order = PirateGame.Sailing.Order;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckPatrol()
        {
            const float dt = .02f;
            var ship = new Sailing.State();
            ref var brig = ref Range.Brigs[1];
            void Tick(int steps)
            {
                for (int i=0; i<steps; i++)
                {
                    ship.Seconds += dt;
                    Range.Step(ref ship,dt);
                }
            }
            Tick(6000);
            Verify(!Range.Engaged && brig.Position.magnitude > PatrolPilot.Sight, "safe preparation");
            Range.AlertFromShot(Vector3.zero,Vector3.left);
            Tick(1);
            Verify(!Range.Engaged, "practice shot");
            Range.AlertFromShot(Vector3.zero,brig.Centre(ship.Seconds));
            Tick(1);
            Verify(Range.Engaged, "provoked outside sight");
            ship.Position = brig.Position + Vector2.up * 230;
            Tick(400);
            Verify(!Range.Engaged, "escape");

            // Isolate the lead lookout between the first two moorings. Either
            // escort could otherwise relay the Jackal's position around cover.
            for (int i=3;i<Range.Brigs.Length;i+=2)
                CannonPlaytest.Flood(ref Range.Brigs[i],ship.Seconds);
            brig.Position = new Vector2(-68,0);
            ship.Position = Vector2.zero;
            Tick(1);
            Verify(!Range.Engaged, "hidden behind anchor");
            ship.Position = new Vector2(0,30);
            Tick(1);
            Verify(Range.Engaged, "reacquire");
            for (int i=0; i<400; i++)
            {
                ship.Position = 2 * Range.Brigs[0].Position - brig.Position;
                Tick(1);
            }
            Verify(!Range.Engaged, "lost sight");
            Range.Reset();
            ship.Position = brig.Position + Vector2.down * 100;
            int bearingTicks = 0;
            for (int i=0; i<3000; i++)
            {
                Tick(1);
                var delta = ship.Position - brig.Position;
                if (delta.magnitude < 45 && Mathf.Abs(Vector2.Dot(delta.normalized,PatrolBrig.Forward(brig.Heading))) < .45f)
                    bearingTicks++;
            }
            Verify(bearingTicks > 1000, "sustained close broadside");
            float time = ship.Seconds;
            var pose = brig.At(time);
            var centre = pose.position + pose.rotation * new Vector3(0,-.45f,-2.8f);
            Verify(Range.Sweep(centre+pose.rotation*Vector3.right*5,centre,time-dt,time,out var hit)
                && hit.Index==1 && hit.Kind==GunCycle.Impact.Wood, "moving planking");
            var cloth = Range.Canvas(1);
            var point = pose.position + pose.rotation * cloth.Sample(.36f,.43f);
            var normal = pose.rotation * Vector3.Cross(cloth.Sample(.37f,.43f)-cloth.Sample(.35f,.43f),
                cloth.Sample(.36f,.44f)-cloth.Sample(.36f,.42f)).normalized;
            Verify(Range.Sweep(point+normal,point-normal,time-dt,time,out hit)
                && hit.Index==1 && hit.Kind==GunCycle.Impact.Canvas, "moving canvas");
            Range.Apply(hit);
            Verify(brig.Fore.Hits==1, "moving tear");
            CannonPlaytest.Flood(ref brig, time);
            // Sail clear of the whole formation while the lead is replaced.
            ship.Position = brig.Position + Vector2.down*320;
            Tick(660);
            Verify(brig.Generation==1 && brig.Fore.Hits==0 && !Range.Engaged, "fresh patrol");
            Range.Reset();
            var runner = new Sailing();
            // Take the Jackal through the gap between II and III. The old
            // tangent now runs straight into the new Tier III mooring.
            runner.Ship.Heading = 223;
            runner.Ship.Position = brig.Position + PatrolBrig.Forward(brig.Heading) * 100;
            runner.Ship.Setting = 3;
            bool spotted = false, chasing = false;
            for (int i=0; i<9000; i++)
            {
                runner.Step(dt);
                Range.Step(ref runner.Ship,dt);
                spotted |= Range.Engaged;
                // The formation's full chase speed depends on the lead ship's tack.
                float fullChase = PatrolPilot.ChaseSpeed * SeaWind.Current.Drive(brig.Heading);
                chasing |= Range.Engaged && brig.Speed > fullChase - .1f;
                if (spotted && !Range.Engaged) break;
            }
            Verify(spotted, "runner sighted");
            Verify(chasing, "full chase speed");
            Verify(!Range.Engaged, "full sail getaway");
            Range.Reset();
            Debug.Log($"Patrol rules passed, close broadside {bearingTicks*dt:F1}s of 60s");
        }

        IEnumerator PatrolTest(bool broadside)
        {
            if (solo) CheckPatrol();
            if (solo && broadside) CheckBroadside();
            float deadline = Time.time + 30;
            while ((!crew.ContainsKey(LocalId) || (!solo && crew.Count < 2)) && Time.time < deadline)
                yield return null;
            Verify(crew.ContainsKey(LocalId) && (solo || crew.Count >= 2), "patrol crew");
            command.Move = Vector2.down;
            while (LocalFeet.y != .45f && Time.time < deadline) yield return null;
            command.Move = Vector2.zero;
            yield return new WaitForSeconds(.35f);
            OrderHelm(Order.Take);
            yield return new WaitForSeconds(.6f);
            bool first = Piloting;
            if (first)
            {
                OrderHelm(Order.Raise);
                OrderHelm(Order.Raise);
            }
            float start = Time.time;
            bool captured = false, salvo = false, working = false;
            bool clip = broadside && solo && view && HasFlag("-broadsideClip");
            int frame = 0;
            if (clip)
            {
                System.IO.Directory.CreateDirectory("Builds/Broadside");
                Time.captureFramerate = 24;
            }
            bool passed = false, released = false, taken = false;
            var initial = Range.Brigs[1].Position;
            while (Time.time-start < 75)
            {
                var ship = sailing.Ship;
                var brig = Range.Brigs[1];
                var gunner = Range.Watch[1][2];
                working |= gunner.Action==TaskAtSea.Gun && gunner.Gun>=0 && Enemy.Guns[gunner.Gun].Remaining>0;
                var delta = brig.Position - ship.Position;
                float distance = delta.magnitude;
                float bearing = Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                // Look past the sails so the capture shows both hulls.
                if (Piloting) { orbit = bearing + (broadside ? 46 : 55); elevation = 21; }
                if (!solo && !released && distance < 110)
                {
                    if (first) OrderHelm(Order.Release);
                    released = true;
                }
                if (!solo && released && !first && !taken && ship.Pilot == 0)
                {
                    OrderHelm(Order.Take);
                    taken = true;
                }
                if (clip && Time.time-start>=14 && Time.time-start<25)
                    view.Capture($"Broadside/Frame{frame++:000}");
                if (broadside && view && Piloting && !captured)
                {
                    foreach (var gun in Enemy.Guns)
                    {
                        if (gun.Remaining < GunCycle.Reload-.13f || gun.Remaining > GunCycle.Reload-.06f) continue;
                        view.Capture("RollingBroadside");
                        captured = true;
                        break;
                    }
                }
                if (!passed && distance < 48 && Mathf.Abs(Mathf.DeltaAngle(brig.Heading,bearing)) is > 63 and < 117 &&
                    Mathf.Abs(bearing) is > 63 and < 117)
                {
                    Verify(Vector2.Distance(initial,brig.Position)>20 && ship.Setting==2 &&
                        Range.Brigs[0].Position==new Vector2(-38,0), "patrol snapshots");
                    Verify(solo || (released && ship.Pilot!=0 && Piloting!=first), "patrol handoff");
                    Debug.Log($"Patrol pass {distance:F1} m at sea time {ship.Seconds:F1}, bearing {bearing:F1}");
                    if (view && Piloting) view.Capture("PatrolPass");
                    passed = true;
                    if (!broadside) break;
                }
                if (broadside && passed && !salvo)
                {
                    bool pair = false;
                    for (int i=0; i<4; i+=2)
                        if (Enemy.Guns[i].Impact != GunCycle.Impact.None &&
                            Enemy.Guns[i+1].Impact != GunCycle.Impact.None) pair = true;
                    if (pair)
                    {
                        foreach (var gun in Enemy.Guns)
                            Debug.Log($"Incoming {gun.Shot} {gun.Impact} t={gun.ImpactTime:F2} point={gun.Position:F2}");
                        salvo = true;
                        Debug.Log($"Broadside test passed, integrity={Hull.Integrity}");
                    }
                }
                if (salvo && working && (!clip || Time.time-start>=25)) break;
                yield return null;
            }
            if (clip) Time.captureFramerate = 0;
            Verify(passed,"mutual broadside");
            if (broadside) Verify(salvo,"incoming salvo");
            if (broadside) Verify(working,"British gunner at a reloading gun");
            yield return new WaitForSeconds(1);
            if (Piloting) OrderHelm(Order.Release);
            Debug.Log("Patrol test passed");
            Application.Quit();
        }
    }
}
