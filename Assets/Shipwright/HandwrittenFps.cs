using PirateGame.Journal;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Cache the ten numerals and the caption at native screen resolution. A
    // changing frame rate never needs to rasterise or upload new handwriting.
    internal sealed class HandwrittenFps
    {
        const int Width = 128, Height = 64, Caption = 10;
        readonly Rect[] glyphs = new Rect[Caption+1];
        Texture2D atlas;
        int size, sampleFrame, lastFrame = -2;
        double sampleTime;
        string digits;

        internal void Dispose() => Object.Destroy(atlas);

        internal void Draw(int x, int y, float scale)
        {
            int target = Mathf.Clamp(Mathf.RoundToInt(7.5f*scale), 7, 11);
            if (size != target) Prepare(target);
            // Measure real rendered frames, restarting after a menu or a toggle.
            double now = Time.realtimeSinceStartupAsDouble;
            int frame = Time.frameCount;
            if (frame > lastFrame+1 || now-sampleTime >= .5)
            {
                double rate = frame > lastFrame+1 ? 1 / Mathf.Max(.00001f, Time.unscaledDeltaTime)
                    : (frame-sampleFrame)/(now-sampleTime);
                digits = Mathf.RoundToInt((float)rate).ToString();
                sampleTime = now;
                sampleFrame = frame;
            }
            lastFrame = frame;
            // Draw all shadows first so neighbouring letters never darken one another.
            for (int pass=0; pass<2; ++pass)
            {
                GUI.color = pass == 0 ? new Color(0,0,0,.34f) : new Color(1,1,1,.5f);
                int advance = Mathf.RoundToInt(1.55f*size);
                int left = x;
                foreach (char digit in digits)
                {
                    Stamp(digit-'0', left, y, pass);
                    left += advance;
                }
                Stamp(Caption, left+size/2, y, pass);
            }
        }

        void Stamp(int glyph, int x, int y, int pass)
        {
            var uv = glyphs[glyph];
            uv.x += pass*.5f;
            GUI.DrawTextureWithTexCoords(new Rect(x-2, y-size+1-pass, uv.width*atlas.width, Height), atlas, uv);
        }

        void Prepare(int target)
        {
            Dispose();
            size = target;
            var pen = PauseLettering.MenuPen();
            pen.Ink = Color.white;
            pen.Style = JournalHand.Script.CompactCaption;
            pen.XHeightPixels = size;
            pen.SlantDegrees = 18;
            pen.Weight = 1.8f;
            pen.Variation = .08f;
            atlas = new Texture2D(2*Width, Height*glyphs.Length, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var ink = new Color32[Width*Height];
            var spread = new byte[ink.Length];
            var shadow = new Color32[ink.Length];
            for (int g=0; g<glyphs.Length; ++g)
            {
                new JournalHand(g == Caption ? "FPS" : g.ToString(), Width, Height, pen).Draw(ink);
                int left = Width, right = 0;
                System.Array.Clear(spread, 0, spread.Length);
                // Spread the silhouette by one screen pixel, then soften the
                // shadow with a radius-one Gaussian kernel. Keep the ink sharp.
                for (int i=Width+1; i<ink.Length-Width-1; ++i)
                {
                    byte a = ink[i].a;
                    if (a == 0 || i%Width == 0 || i%Width == Width-1) continue;
                    left = Mathf.Min(left, i%Width);
                    right = Mathf.Max(right, i%Width);
                    for (int j=i-Width; j<=i+Width; j+=Width)
                        for (int k=j-1; k<=j+1; ++k)
                            if (a > spread[k]) spread[k] = a;
                }
                int BlurX(int i) => spread[i-1]+2*spread[i]+spread[i+1];
                for (int i=Width+1; i<ink.Length-Width-1; ++i)
                    shadow[i] = new Color32(255,255,255,(byte)((BlurX(i-Width)+2*BlurX(i)+BlurX(i+Width))/16));
                atlas.SetPixels32(0, g*Height, Width, Height, shadow);
                atlas.SetPixels32(Width, g*Height, Width, Height, ink);
                glyphs[g] = new Rect((left-2f)/atlas.width, (float)g/glyphs.Length,
                    (right-left+5f)/atlas.width, 1f/glyphs.Length);
            }
            atlas.Apply(false, true);
        }
    }
}
