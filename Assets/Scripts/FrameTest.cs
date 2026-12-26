using System;
using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Opt-in standalone player test. Keep screenshot encoding out of the timed frames.
        IEnumerator FrameTest()
        {
            if (HasFlag("-uncapped"))
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            if (HasFlag("-flood"))
            {
                yield return FloodFrames();
                yield break;
            }
            yield return MeasureView("deck");
            int gun = NearbyGun;
            GunCommand(gun, GunBattery.Action.Take);
            if (gun < 0 || LocalGun != gun)
            {
                Debug.LogError("Frame test could not take the spawn cannon");
                Application.Quit(1);
                yield break;
            }
            yield return MeasureView("cannon");
            GunCommand(gun, GunBattery.Action.Leave);
            Application.Quit();
        }

        void FaceHold()
        {
            crew[LocalId].Pose.Feet = new Vector3(.88f, DeckLayout.Hold, -.7f);
            command.Yaw = 190;
            pitch = 23;
        }

        // Use the same first-person sightline throughout. Seed litres only between views.
        // Held input goes through the normal fixed-step sailor, stroke and flood rules.
        IEnumerator FloodFrames()
        {
            FaceHold();
            if (HasFlag("-floodFilm"))
            {
                Time.captureFramerate = 30;
                Hull.ReadWater(87);
                yield return new WaitForSeconds(1);
                var end = new WaitForEndOfFrame();
                for (int i = 0; i < 240; i++)
                {
                    yield return end;
                    view.Capture($"Bilge{i:D3}");
                    command.Buttons = HullDamage.Bail;
                }
                command.Buttons = 0;
                command.Yaw = 65;
                pitch = 36;
                HitHull(99, new Vector3(2, -1.59f, .08f), 55);
                for (int i = 0; i < 151; i++)
                {
                    yield return end;
                    if (i > 0) view.Capture($"Jet{i:D3}");
                    if (i > 13) command.Buttons = HullDamage.Bail;
                }
                Application.Quit();
                yield break;
            }
            yield return MeasureView("hold-dry");
            Hull.ReadWater(55);
            yield return MeasureView("hold-wet");
            Hull.ReadWater(85);
            yield return MeasureView("hold-bail", true);
            bool drained = Hull.Water > 0 && Hull.Water <= 45;
            Hull.ReadWater(24);
            for (int i = 0; i < HullDamage.Count; i++)
                HitHull((ulong)(100 + i), new Vector3(HullDamage.Side(i)*2, -1.85f, HullDamage.Station(i)), 55);
            yield return MeasureView("hold-bail-leaks", true);
            bool keptUp = Hull.Water < 65;
            // Repeat with the same six openings above the bilge so the visible jets
            // and their landing splashes also contribute to the frame cost.
            Hull.ReadWater(1);
            yield return MeasureView("hold-bail-spray", true);
            if (!drained || !keptUp || Hull.Water >= 45 || Hull.Lost ||
                Hull.Leaks != HullDamage.Count || LocalFeet.y != DeckLayout.Hold)
            {
                Debug.LogError("Flood frame test failed to stage bailing");
                Application.Quit(1);
                yield break;
            }
            Application.Quit();
        }

        IEnumerator MeasureView(string name, bool bail = false)
        {
            var frames = new double[16384];
            yield return new WaitForSecondsRealtime(3);
            int count = 0;
            int slow = 0;
            bool focused = Application.isFocused;
            damage.Measure = true;
            damage.SampleTicks = 0;
            double start = Time.realtimeSinceStartupAsDouble, previous = start;
            do
            {
                if (bail) command.Buttons |= HullDamage.Bail;
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                focused &= Application.isFocused;
                frames[count++] = (now - previous) * 1000;
                if (now - previous > 1.0 / 60) slow++;
                previous = now;
            } while (previous - start < 8 && count < frames.Length);
            damage.Measure = false;
            Array.Sort(frames, 0, count);
            var camera = Camera.main;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Debug.Log($"Frame test {name} {Screen.width}x{Screen.height} {Screen.fullScreenMode} " +
                $"display={Screen.currentResolution} vsync={QualitySettings.vSyncCount} " +
                $"frames={count} fps={count / (previous - start):F1} median={frames[count / 2]:F2}ms " +
                $"p95={frames[(count - 1) * 95 / 100]:F2}ms p99={frames[(count - 1) * 99 / 100]:F2}ms " +
                $"max={frames[count - 1]:F2}ms over60Hz={slow} litres={Hull.Water:F1} " +
                $"damageUs={damage.SampleTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency / count:F1} " +
                $"camera={camera.scaledPixelWidth}x{camera.scaledPixelHeight} renderScale={pipeline.renderScale:F2} " +
                $"focused={focused} cursor={Cursor.lockState} visible={Cursor.visible}");
        }
    }
}
