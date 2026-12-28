using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // -settingsTest on the title player. Use the ordinary pointer and page
    // transitions, with local test keys separate from the player's preferences.
    public sealed partial class VoyageMenu
    {
        static string TestStorage => "PirateGame.TestSettings." + Environment.GetEnvironmentVariable("PIRATE_TEST_RUN");
        MenuPointer? testPointer;

        // Windowless players have no back buffer. Render the same camera and
        // menu passes into a texture, including frames between screenshots.
        static IEnumerator RenderSettings(Camera camera, RenderTexture target)
        {
            var end = new WaitForEndOfFrame();
            while (target)
            {
                yield return end;
                if (camera && target) camera.Render();
            }
        }

        IEnumerator CheckSettings()
        {
            var camera = Camera.main;
            RenderTexture target = null;
            void Check(bool ok, string why)
            {
                if (!ok) throw new InvalidOperationException("Settings test failed at " + why);
            }
            IEnumerator Capture(string name)
            {
                yield return new WaitForEndOfFrame();
                var previous = RenderTexture.active;
                if (target) RenderTexture.active = target;
                var image = new Texture2D(camera.pixelWidth, camera.pixelHeight, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                RenderTexture.active = previous;
                System.IO.Directory.CreateDirectory("Builds");
                System.IO.File.WriteAllBytes("Builds/" + name + ".png", image.EncodeToPNG());
                Destroy(image);
            }
            Vector2 Pixel(float x, float y) => new Vector2(x, 900-y) * (Screen.height/900f);
            IEnumerator Move(float x, float y, bool down = false, bool up = false)
            {
                var p = Pixel(x, y);
                testPointer = new MenuPointer(p, down ? p : null, up);
                yield return null;
                testPointer = new MenuPointer(p, null, false);
            }
            IEnumerator Click(float x, float y) => Move(x, y, true, true);
            var o = Deck.Options;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-settingsReload") >= 0)
            {
                Check(o.World == 35 && o.Crew == 70 && o.Master == 80 && o.Look == 105 && o.Invert &&
                    o.Fov == 82 && !Deck.Melee.Camera && o.FrameLimit == 120 && o.Scale == 85, "relaunch");
                foreach (var key in new[]{"Look","Aim","Invert","Fov","Scale","Sync","FrameLimit","Master",
                    "World","Crew","Camera","Trails","Blood"}) PlayerPrefs.DeleteKey(TestStorage + key);
                PlayerPrefs.Save();
                Debug.Log("Settings reload passed");
                Application.Quit();
                yield break;
            }
            if (Application.isBatchMode)
            {
                var args = Environment.GetCommandLineArgs();
                int Size(string flag, int fallback)
                {
                    int i = Array.IndexOf(args, flag);
                    return i >= 0 && i+1 < args.Length && int.TryParse(args[i+1], out int n)
                        ? Mathf.Clamp(n, 320, 4096) : fallback;
                }
                target = new RenderTexture(Size("-screen-width",1280),Size("-screen-height",720),24);
                camera.targetTexture = target;
                StartCoroutine(RenderSettings(camera, target));
            }
            yield return new WaitUntil(() => front.Prepared);
            yield return new WaitForSecondsRealtime(1.2f);
            var columns = MenuLayout.Columns(900f * camera.pixelWidth / camera.pixelHeight);
            var track = MenuLayout.Track(columns.z);
            float X(float t, int col = 0) => columns[col] + Mathf.Lerp(track.x,track.y,t);
            float label = columns.x+74, right = columns.y+74;
            yield return Click(122,730);
            yield return new WaitUntil(() => sheet.Written);
            yield return Move(1,1);
            yield return Capture("Settings");
            yield return Move(X(.6f),295);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Capture("Look");
            // Grab the diamond near the centre and drag across a neighbouring
            // row, then beyond both ends. Releasing outside must drop capture.
            yield return Move(X(1),711,true);
            yield return Move(X(.25f),779);
            Check(o.World == 25 && o.Crew == 100,"captured drag");
            yield return Move(1,750);
            Check(o.World == 0,"mute");
            yield return Move(columns.y+55,740,false,true);
            Check(o.World == 100,"upper stop");
            yield return Click(X(.8f),650);
            yield return Click(X(.7f),772);
            yield return Click(X(.35f),711);
            yield return new WaitForSecondsRealtime(.45f);
            yield return Capture("World");
            Check(o.World == 35 && o.Crew == 70 && o.Master == 80,"sound");
            foreach (var pair in new[]{("Master",80),("World",35),("Crew",70)})
                Check(VoyageMix.Mixer.GetFloat(pair.Item1, out float db) &&
                    Mathf.Abs(db - 20*Mathf.Log10(pair.Item2*.01f)) < .05f, pair.Item1);
            yield return Click(X(.25f),295);
            yield return Click(X(.5f),295);
            yield return Click(X(.3f),357);
            yield return Click(label,419);
            Check(o.Mouse(Vector2.up).y < 0 && o.Look == 105 && o.Aim == 67, "mouse preferences");
            yield return Click(X(.6f),480);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Capture("Field");
            yield return Click(X(.35f,1),357);
            if (!o.Sync) yield return Click(right,419);
            yield return Click(X(.5f,1),480);
            Check(o.Sync && o.FrameLimit == 0, "VSync disables limit");
            yield return Click(right,419);
            yield return Click(X(.5f,1),480);
            Check(!o.Sync && Application.targetFrameRate == 120, "limit");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Capture("Limit");
            yield return Click(right,650);
            yield return Move(1,1);
            yield return new WaitForSecondsRealtime(.6f);
            yield return Capture("Selected");
            Check(!Deck.Melee.Camera && o.Fov == 82 && o.Scale == 85, "graphics and effects");
            yield return Click(columns.x,72);
            yield return new WaitUntil(() => !sheet.Visible);
            yield return Click(127,400);
            yield return new WaitUntil(() => Deck.Playing && departure < 0);
            yield return new WaitForSecondsRealtime(.4f);
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Check(Mathf.Abs(pipeline.renderScale-.85f)<.001f && Camera.main.fieldOfView==82,"game view");
            yield return Capture("Game");
            if (!Application.isBatchMode)
            {
                developer.Toggle();
                yield return Capture("DeveloperFrame");
                developer.Toggle();
            }
            Shortcut(KeyCode.Escape);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Capture("Pause");
            yield return Click(292,658);
            yield return new WaitUntil(() => sheet.Written);
            yield return Capture("PauseSettings");
            yield return Move(X(.35f),711,true);
            for (int i=1; i<=30; ++i)
            {
                yield return Move(X(.35f+i*.018f),711);
                if (i==20) yield return Capture("Drag");
            }
            Shortcut(KeyCode.Escape);
            yield return Move(X(0),711,false,true);
            yield return new WaitUntil(() => !sheet.Visible);
            Check(o.World == 89, "interrupted drag");
            yield return Click(124,658);
            yield return new WaitUntil(() => sheet.Written);
            yield return Click(X(.35f),711);
            Shortcut(KeyCode.Escape);
            yield return new WaitUntil(() => !sheet.Visible);
            yield return Click(118,441);
            yield return new WaitUntil(() => !Deck.MenuVisible);
            if (target)
            {
                camera.targetTexture = null;
                Destroy(target);
            }
            Debug.Log("Settings test passed");
            Application.Quit();
        }
    }
}
