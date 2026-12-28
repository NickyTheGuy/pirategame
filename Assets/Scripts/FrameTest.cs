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
            if (HasFlag("-dryTrace"))
            {
                FaceHold();
                yield return MeasureView("hold-dry", trace: true);
                view.Capture("DryHold");
                Application.Quit();
                yield break;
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

        // A minimized Windows player can keep updating without drawing anything.
        // Only in that case, render the active cameras to textures at the test resolution.
        sealed class FrameProbe : IDisposable
        {
            readonly Camera eye;
            readonly Camera[] active;
            RenderTexture target;
            internal int Cameras, EyeFrames;
            internal double Begin, End;

            internal FrameProbe(Camera camera)
            {
                eye = camera;
                active = new Camera[Camera.allCamerasCount + 1]; // Reflection can switch on during a swell.
                RenderPipelineManager.beginCameraRendering += Started;
                RenderPipelineManager.endCameraRendering += Finished;
            }

            void Started(ScriptableRenderContext context, Camera camera)
            {
                if (Cameras++ == 0) Begin = Time.realtimeSinceStartupAsDouble;
            }

            void Finished(ScriptableRenderContext context, Camera camera)
            {
                End = Time.realtimeSinceStartupAsDouble;
                if (camera == eye) EyeFrames++;
            }

            internal bool DrawIfHidden()
            {
                if (EyeFrames != 0) return false;
                if (!target) target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
                // The sea samples the earlier reflection pass, when enabled.
                if (Cameras == 0)
                {
                    int n = Camera.GetAllCameras(active);
                    for (int i = 0; i < n; i++)
                        if (active[i] != eye && active[i].targetTexture) active[i].Render();
                }
                var previous = eye.targetTexture;
                eye.targetTexture = target;
                try { eye.Render(); }
                finally { eye.targetTexture = previous; }
                return true;
            }

            public void Dispose()
            {
                RenderPipelineManager.beginCameraRendering -= Started;
                RenderPipelineManager.endCameraRendering -= Finished;
                if (target) RenderTexture.ReleaseTemporary(target);
            }
        }

        struct Sample
        {
            internal double Before, Render;
            internal int Cameras, Collections;
            internal bool Manual, Focused, Paused;
            internal double EndOfFrame;
        }

        // Log only after the last sample so disk writes can't cause measured stalls.
        static void WriteTrace(DateTime start, double[] frames, Sample[] samples, int count)
        {
            System.IO.Directory.CreateDirectory("Builds");
            using var log = new System.IO.StreamWriter("Builds/DryTrace.csv");
            log.WriteLine("endUTC,frameMs,toCameraMs,camerasMs,tailMs,cameras,collections,manual,focused,paused,endOfFrameMs");
            double elapsed = 0;
            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                elapsed += frames[i];
                var stamp = start.AddTicks((long)(elapsed * TimeSpan.TicksPerMillisecond));
                double tail = frames[i] - s.Before - s.Render;
                log.WriteLine(FormattableString.Invariant(
                    $"{stamp:O},{frames[i]:F4},{s.Before:F4},{s.Render:F4},{tail:F4},{s.Cameras},{s.Collections},{s.Manual},{s.Focused},{s.Paused},{s.EndOfFrame:F4}"));
            }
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

        IEnumerator MeasureView(string name, bool bail = false, bool trace = false)
        {
            var frames = new double[trace ? 32768 : 16384];
            var samples = trace ? new Sample[frames.Length] : null;
            var end = new WaitForEndOfFrame();
            using var probe = new FrameProbe(eyes);
            double warm = Time.realtimeSinceStartupAsDouble;
            do
            {
                probe.Cameras = probe.EyeFrames = 0;
                yield return end;
                probe.DrawIfHidden();
                yield return null;
            } while (Time.realtimeSinceStartupAsDouble - warm < 3);

            int count = 0, slow = 0, manual = 0, extra = 0, invalid = 0;
            int pausedFrames = 0;
            bool focused = Application.isFocused;
            damage.Measure = true;
            damage.SampleTicks = 0;
            int collections = GC.CollectionCount(0);
            var utc = DateTime.UtcNow;
            double start = Time.realtimeSinceStartupAsDouble, previous = start;
            do
            {
                if (bail) command.Buttons |= HullDamage.Bail;
                probe.Cameras = probe.EyeFrames = 0;
                yield return end;
                // A hidden window can reach this boundary before any cameras run.
                double endOfFrame = Time.realtimeSinceStartupAsDouble;
                bool offscreen = probe.DrawIfHidden();
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                bool hasFocus = Application.isFocused;
                bool menu = InMenu || (Shipyard && Shipyard.IsOpen);
                focused &= hasFocus;
                if (menu) pausedFrames++;
                if (probe.EyeFrames != 1) invalid++;
                if (offscreen) manual++;
                if (probe.Cameras > 1) extra++;
                if (trace)
                    samples[count] = new Sample
                    {
                        Before = (probe.Begin - previous) * 1000,
                        Render = (probe.End - probe.Begin) * 1000,
                        Cameras = probe.Cameras, Collections = GC.CollectionCount(0) - collections,
                        Manual = offscreen, Focused = hasFocus, Paused = menu,
                        EndOfFrame = (endOfFrame - previous) * 1000
                    };
                frames[count++] = (now - previous) * 1000;
                if (now - previous > 1.0 / 60) slow++;
                previous = now;
            } while (previous - start < (trace ? 24 : 8) && count < frames.Length);
            damage.Measure = false;
            collections = GC.CollectionCount(0) - collections;
            if (invalid > 0 || (trace && (LocalFeet.y != DeckLayout.Hold || Hull.Water != 0)))
            {
                Debug.LogError($"Invalid frame test {name}: {invalid} missing or duplicate views, water={Hull.Water}, feet={LocalFeet.y}");
                Application.Quit(1);
                yield break;
            }
            if (trace) WriteTrace(utc, frames, samples, count);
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
                $"focused={focused} cursor={Cursor.lockState} visible={Cursor.visible} " +
                $"offscreen={manual} multiCamera={extra} collections={collections} pausedFrames={pausedFrames}");
        }
    }
}
