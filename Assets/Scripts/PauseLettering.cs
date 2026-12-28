using PirateGame.Journal;
using UnityEngine;

namespace PirateGame
{
    // Pack the pen path once when the client loads. Replaying the drawing
    // and reversing a half-complete pause need no new glyphs or textures.
    static class PauseLettering
    {
        const int Width = 1024, Height = 320;
        internal const int Resume = 0, Keys = 2, Abandon = 3, Back = 4;
        internal const float HeaderY = 38;
        // Optical centres from the top of each word, in Lines order. Balance
        // the capitals and lowercase strokes without counting the y and j tails.
        static readonly Vector4 LeafCenters = new Vector4(24, 25, 23, 31);
        // Ink bounds on the 1440 x 900 sheet. Allow the loops under y and j
        // to extend below the 60 point line boxes in the composition.
        static readonly (string word, Rect ink, float delay, float duration)[] Lines =
        {
            ("Carry On", new Rect(70, 402, 268, 68), 0, .60f),
            ("Adjust",   new Rect(70, 622, 185, 68), .135f, .52f),
            ("Keys",     new Rect(70, 702, 153, 68), .215f, .46f),
            ("Abandon",  new Rect(70, 782, 244, 55), .305f, .57f)
        };

        // Include the margin so the pointer can follow the flourish without
        // repeatedly crossing a growing and shrinking edge.
        internal static int Hit(Vector2 p, bool reading, float firstColumn, float clock)
        {
            if (reading) p.x -= firstColumn - Lines[Keys].ink.x;
            if (p.x < 0) return -1;
            if (reading)
                return p.x < Lines[Keys].ink.xMax + 14 && p.y >= HeaderY - 8 && p.y < HeaderY + 76 ? Back : -1;
            for (int i = 0; i < Lines.Length; i++)
            {
                var row = Lines[i];
                if (clock > row.delay && p.x < row.ink.xMax + 14 &&
                    p.y >= row.ink.y - 6 && p.y < row.ink.y + 74) return i;
            }
            return -1;
        }

        internal static bool OverlapsInk(float x, float y)
        {
            var splatter = new Rect(x - 32, y - 32, 64, 64);
            foreach (var line in Lines)
                if (splatter.xMin < line.ink.xMax && splatter.yMax > line.ink.y && splatter.yMin < line.ink.yMax) return true;
            return false;
        }

        // Trace the margin ornaments in the same order as the pen. The
        // reference is a split leaf with a hairline on one side of each lobe.
        static float Ornament(bool back, Color32[] pixels, float[] arrival, JournalHand.Pen pen)
        {
            var quill = new QuillInk(pixels, Width, Height, 5, pen, arrival) { Flow = 1 };
            Vector2 P(float x, float y) => new Vector2(30 + 5*x, Height - 18 - 5*y);
            void Stroke(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float width = 0) =>
                quill.Curve(a, b, c, d, width == 0, width);
            if (back)
            {
                Stroke(P(51, 27), P(37, 26), P(16, 29), P(2, 28), 1.8f);
                Stroke(P(23, 10), P(18, 18), P(9, 23), P(2, 28), 2.4f);
                Stroke(P(2, 28), P(9, 30), P(16, 36), P(23, 45), 1.95f);
            }
            else
            {
                Stroke(P(0,28), P(9,28), P(14,27), P(25,28));
                Stroke(P(9,25), P(12,28), P(12,28), P(9,31), 1.05f);
                Stroke(P(18,28), P(41,25), P(11,10), P(34,1), 2.85f);
                Stroke(P(34,1), P(53,10), P(41,25), P(21,28));
                Stroke(P(21,28), P(39,28), P(46,21), P(46,14));
                Stroke(P(46,14), P(55,19), P(53,25), P(41,28), 1.82f);
                Stroke(P(18,28), P(36,28), P(44,42), P(41,54), 2.36f);
                Stroke(P(41,54), P(19,46), P(32,36), P(18,28));
                Stroke(P(22,28), P(41,27), P(47,35), P(47,42));
                Stroke(P(47,42), P(56,36), P(53,30), P(40,28), 1.9f);
                Stroke(P(50,28), P(53,28), P(56,28), P(61,28), 1.82f);
            }
            return quill.Distance;
        }

        internal static JournalHand.Pen MenuPen()
        {
            var pen = JournalHand.Pen.Logbook;
            pen.Style = JournalHand.Script.Caption;
            pen.XHeightPixels = 52;
            pen.LowercaseScale = 1.50f;
            pen.SlantDegrees = 32;
            pen.Weight = 1.10f;
            pen.Variation = .79f;
            pen.Ink = Color.black;
            return pen;
        }

        internal static Texture2D Prepare(Material material, float start, float finish)
        {
            int count = Lines.Length + 2;
            var atlas = new Texture2D(Width, Height * count, TextureFormat.RGBA32, true, true)
            {
                name = "Pause pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            var rects = new Vector4[count];
            var samples = new Vector4[count];
            var pen = MenuPen();
            for (int i = 0; i < count; i++)
            {
                bool ornament = i >= Lines.Length;
                bool back = i == Lines.Length + 1;
                // Centre the arrow on the lettering above the descending y.
                var (word, ink, delay, duration) = ornament
                    ? (null, back ? new Rect(10, HeaderY + 4, 49, 36) : new Rect(-1, 0, 62, 55), 0f, .72f)
                    : Lines[i];
                pen.Seed = 1729 + 41 * i;
                pen.Style = i == Keys ? JournalHand.Script.CompactCaption : JournalHand.Script.Caption;
                float length = ornament ? Ornament(back, pixels, arrival, pen)
                    : new JournalHand(word, Width, Height, pen).Trace(pixels, arrival);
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
                }
                // The nib leads. Give the upper left of each word a small
                // head start without cutting straight across the loops.
                for (int y = bottom; y <= top; y++)
                for (int x = left; x <= right; x++)
                {
                    int j = y * Width + x;
                    byte coverage = pixels[j].a;
                    if (coverage == 0) continue;
                    float order = arrival[j] / length;
                    if (!ornament)
                        order = .74f * order + .14f * (x - left) / (right + 1 - left)
                            + .12f * (top - y) / (top + 1 - bottom);
                    // Premultiply the writing time for filtering across hairlines.
                    float time = delay + duration * order;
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
            material.SetVector("_LeafCenters", LeafCenters);
            material.SetVector("_Quill", new Vector4(1f / Width, 1f / atlas.height, start, finish - start));
            material.SetFloat("_HeaderY", HeaderY);
            return atlas;
        }
    }
}
