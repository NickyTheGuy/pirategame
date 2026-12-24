using PirateGame.Journal;
using UnityEngine;

namespace PirateGame
{
    // Pack the pen path once when the client loads. Replaying the drawing
    // and reversing a half-complete pause need no new glyphs or textures.
    static class PauseLettering
    {
        const int Width = 1024, Height = 320;
        // Ink bounds on the 1440 x 900 sheet. Allow the loops under y and j
        // to extend below the 60 point line boxes in the composition.
        static readonly (string word, Rect ink, float delay, float duration)[] Lines =
        {
            ("Carry On", new Rect(30, 424, 268, 68), 0, .52f),
            ("Adjust",   new Rect(30, 644, 185, 68), .065f, .42f),
            ("Keys",     new Rect(30, 724, 153, 68), .130f, .33f),
            ("Abandon",  new Rect(30, 804, 244, 55), .195f, .46f)
        };

        internal static bool OverlapsInk(float x, float y)
        {
            var splatter = new Rect(x - 32, y - 32, 64, 64);
            foreach (var line in Lines)
                if (line.ink.Overlaps(splatter)) return true;
            return false;
        }

        internal static Texture2D Prepare(Material material, float start, float finish)
        {
            var atlas = new Texture2D(Width, Height * Lines.Length, TextureFormat.RGBA32, true, true)
            {
                name = "Pause pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            var rects = new Vector4[Lines.Length];
            var samples = new Vector4[Lines.Length];
            var pen = JournalHand.Pen.Logbook;
            pen.XHeightPixels = 52;
            // Open the small counters so that fresh ink can spread without
            // closing the double r or the bowl of the e at window size.
            pen.LowercaseScale = 1.27f;
            pen.SlantDegrees = 35;
            pen.Weight = .88f;
            pen.Variation = 1.04f;
            pen.Ink = Color.black;
            for (int i = 0; i < Lines.Length; i++)
            {
                var (word, ink, delay, duration) = Lines[i];
                pen.Seed = 1729 + 41 * i;
                var hand = new JournalHand(word, Width, Height, pen);
                float length = hand.Trace(pixels, arrival);
                int left = Width, right = 0, bottom = Height, top = 0;
                for (int j = 0; j < pixels.Length; j++)
                {
                    byte coverage = pixels[j].a;
                    if (coverage == 0) continue;
                    int x = j % Width, y = j / Width;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                    // Premultiply the writing time for filtering across hairlines.
                    float time = delay + duration * (arrival[j] / length);
                    pixels[j] = new Color32(coverage, (byte)Mathf.RoundToInt(time * coverage), 0, 0);
                }
                atlas.SetPixels32(0, i * Height, Width, Height, pixels);
                rects[i] = new Vector4(ink.x, ink.y, ink.width, ink.height);
                samples[i] = new Vector4(left, top + 1 + i * Height,
                    (right + 1 - left) / ink.width, -(top + 1 - bottom) / ink.height);
            }
            atlas.Apply(true, true);
            material.SetTexture("_Letters", atlas);
            material.SetVectorArray("_InkRect", rects);
            material.SetVectorArray("_InkSample", samples);
            material.SetVector("_Quill", new Vector4(1f / Width, 1f / atlas.height, start, finish - start));
            return atlas;
        }
    }
}
