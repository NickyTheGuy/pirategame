using System;
using System.Collections;
using PirateGame.Gunnery;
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

        static IEnumerator MeasureView(string name)
        {
            var frames = new double[16384];
            yield return new WaitForSecondsRealtime(3);
            int count = 0;
            double start = Time.realtimeSinceStartupAsDouble, previous = start;
            do
            {
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                frames[count++] = (now - previous) * 1000;
                previous = now;
            } while (previous - start < 8 && count < frames.Length);
            Array.Sort(frames, 0, count);
            var camera = Camera.main;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Debug.Log($"Frame test {name} {Screen.width}x{Screen.height} {Screen.fullScreenMode} " +
                $"display={Screen.currentResolution} vsync={QualitySettings.vSyncCount} " +
                $"frames={count} fps={count / (previous - start):F1} median={frames[count / 2]:F2}ms " +
                $"p95={frames[(count - 1) * 95 / 100]:F2}ms p99={frames[(count - 1) * 99 / 100]:F2}ms " +
                $"camera={camera.scaledPixelWidth}x{camera.scaledPixelHeight} renderScale={pipeline.renderScale:F2} " +
                $"focused={Application.isFocused} cursor={Cursor.lockState} visible={Cursor.visible}");
        }
    }
}
