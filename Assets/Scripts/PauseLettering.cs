using PirateGame.Journal;
using UnityEngine;

namespace PirateGame
{
    // Pack the pen path once when the client loads. Replaying the drawing
    // and reversing a half-complete pause need no new glyphs or textures.
    static class PauseLettering
    {
        const int Width = 1024, Height = 320;
        internal const int Resume = 0, Adjust = 1, Keys = 2, Abandon = 3, Back = 4;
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

        internal static Texture2D Checkbox(bool selected)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            var pen = MenuPen();
            pen.Ink = new Color32(61, 34, 18, 250);
            var nib = new QuillInk(pixels,size,size,4,pen,null) { Flow = 1 };
            nib.Curve(new(15,91), new(42,95), new(65,92), new(97,94), false,.78f);
            nib.Curve(new(18,97), new(19,68), new(15,39), new(16,16), false,.81f);
            nib.Curve(new(13,18), new(28,15), new(74,17), new(94,19), false,.68f);
            nib.Curve(new(94,15), new(93,39), new(96,78), new(94,95), false,.65f);
            if (selected)
            {
                nib.Curve(new(28,62), new(42,60), new(44,41), new(53,32), false,1.66f);
                nib.Curve(new(51,29), new(72,66), new(93,97), new(121,119), false,1.16f);
            }
            var image = new Texture2D(size,size,TextureFormat.RGBA32,true);
            image.SetPixels32(pixels);
            image.Apply(true,true);
            return image;
        }

        // Share the pause atlas layout. The last slot holds the title in place
        // of the back arrow, and slot four is still the hover flourish.
        static readonly (string word, float baseline, float delay, float duration)[] StartLines =
        {
            // Centre the pair's ink, including the tails, on the 900-point sheet.
            ("Single Player", 419, .09f, .68f),
            ("Multi Player", 514, .16f, .66f),
            ("Settings", 749, .25f, .57f),
            ("Quit", 839, .33f, .41f),
            (null, 0, 0, .72f),
            ("Pirate Game", 103, 0, .65f)
        };

        internal static Texture2D Prepare(Material material, float start, float finish, Rect[] startTargets = null)
        {
            bool front = startTargets != null;
            int count = Lines.Length + 2;
            var atlas = new Texture2D(Width, Height * count, TextureFormat.RGBA32, true, true)
            {
                name = front ? "Title pen paths" : "Pause pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            var rects = new Vector4[count];
            var samples = new Vector4[count];
            var pen = MenuPen();
            if (front) pen.XHeightPixels = 44;
            for (int i = 0; i < count; i++)
            {
                bool back = !front && i == Lines.Length + 1;
                bool ornament = i == Lines.Length || back;
                // Centre the arrow on the lettering above the descending y.
                var (word, ink, delay, duration) = front && !ornament
                    ? (StartLines[i].word, Rect.zero, StartLines[i].delay, StartLines[i].duration)
                    : ornament
                    ? (null, back ? new Rect(10, HeaderY + 4, 49, 36) : new Rect(-1, 0, 62, 55), 0f, .72f)
                    : Lines[i];
                pen.Seed = 1729 + 41 * i;
                pen.Style = !front && i == Keys ? JournalHand.Script.CompactCaption : JournalHand.Script.Caption;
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
                if (front && !ornament)
                {
                    // One scale for the title and every option. Preserve the
                    // pen's aspect ratio and let each word take its own width.
                    const float scale = .49f;
                    float baseline = StartLines[i].baseline;
                    float above = top + 1 - (Height - pen.XHeightPixels * 3.6f);
                    ink = new Rect(74, baseline - above*scale, (right + 1 - left)*scale, (top + 1 - bottom)*scale);
                    if (i < Lines.Length) startTargets[i] = new Rect(0, baseline - 62, ink.xMax + 16, 90);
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
