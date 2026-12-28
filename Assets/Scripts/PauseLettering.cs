using PirateGame.Journal;
using UnityEngine;

namespace PirateGame
{
    // Pack the pen path once when the client loads. Replaying the drawing
    // and reversing a half-complete pause need no new glyphs or textures.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Only the fixed pause layout is static.
    static class PauseLettering
    {
        const int Width = 1024, Height = 320;
        internal const int Resume = 0, Settings = 1, Keys = 2, Abandon = 3;
        internal const float SettingsWidth = 210;
        // Templates specify placement and pen order, never individual speeds.
        static readonly (MenuText label, Rect ink, float delay)[] Lines =
        {
            (new("Resume", MenuRole.Action),   new Rect(70, 408, 226, 55), 0),
            (new("Settings", MenuRole.Action), new Rect(70, 622, 244, 68), .135f),
            (new("Keys", MenuRole.Action),     new Rect(70, 702, 153, 68), .215f),
            (new("Abandon", MenuRole.Action),  new Rect(70, 782, 244, 55), .305f)
        };

        // Include the margin so the pointer can follow the flourish without
        // repeatedly crossing a growing and shrinking edge.
        internal static int Hit(Vector2 p, float clock)
        {
            if (p.x < 0) return -1;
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

        // Slots four and five hold the leaf and back arrow. The title
        // template also holds the heading and three multiplayer lines.
        internal static Texture2D Prepare(Material material, float start, float finish, Rect[] startTargets = null, string address = null)
        {
            bool front = startTargets != null;
            var title = front ? MenuLayout.Title(address) : null;
            int count = front ? title.Length + 3 : 7;
            var atlas = new Texture2D(Width, Height * count, TextureFormat.RGBA32, true, true)
            {
                name = front ? "Title pen paths" : "Pause pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            var rects = new Vector4[count];
            var samples = new Vector4[count];
            var pen = MenuPen();
            Vector4 centres = default;
            float leafOffset = 0;
            for (int i = 0; i < count; i++)
            {
                bool back = i == 5, ornament = i == 4 || back, settings = i == 6;
                int line = i >= 7 ? i-3 : i;
                var (label, ink, delay) = settings
                    ? (MenuLayout.Settings, new Rect(70, MenuLayout.HeaderY, SettingsWidth, MenuLayout.HeaderHeight), 0f)
                    : ornament
                    ? (default(MenuText), back ? new Rect(10, MenuLayout.HeaderY + 4, 49, 36) : new Rect(-1, 0, 62, 55), 0f)
                    : front
                    ? (title[line].label, Rect.zero, title[line].delay)
                    : Lines[i];
                float duration = ornament ? .72f : label.Motion.BuildIn;
                pen.XHeightPixels = i >= 8 ? 30 : front && !settings ? 44 : 52;
                pen.Seed = 1729 + 41 * (i == 7 ? 5 : i);
                pen.Style = settings || (!front && i == Keys) ? JournalHand.Script.CompactCaption : JournalHand.Script.Caption;
                var hand = ornament ? null : new JournalHand(label.Text, Width, Height, pen);
                Debug.Assert(ornament || hand.LineCount == 1 && hand.MissingCharacters == 0, label.Text);
                float length = ornament ? Ornament(back, pixels, arrival, pen) : hand.Trace(pixels, arrival);
                double mass = 0, moment = 0;
                int left = Width, right = 0, bottom = Height, top = 0;
                for (int j = 0; j < pixels.Length; j++)
                {
                    byte coverage = pixels[j].a;
                    if (coverage == 0) continue;
                    int x = j % Width, y = j / Width;
                    mass += coverage;
                    moment += (y + .5) * coverage;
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
                if (front && !ornament && !settings)
                {
                    // One scale for the title and every option. Preserve the
                    // pen's aspect ratio and let each word take its own width.
                    float scale = .49f * 44 / pen.XHeightPixels * label.Scale / 2;
                    float baseline = title[line].baseline;
                    float above = top + 1 - (Height - pen.XHeightPixels * 3.6f);
                    ink = new Rect(74, baseline - above*scale, (right + 1 - left)*scale, (top + 1 - bottom)*scale);
                    if (i < Lines.Length || i == 10)
                        startTargets[i == 10 ? TitleDrawing.Cancel : i] = new Rect(0, baseline - 62, ink.xMax + 16, 90);
                }
                // Balance the actual ink, not the bounding box. Tall capitals
                // and trailing loops only contribute their share of the weight.
                if (i <= 4 || i == 10)
                {
                    float centre = ink.height * (top + 1 - (float)(moment / mass)) / (top + 1 - bottom);
                    if (i < 4) centres[i] = centre;
                    else if (i == 4)
                    {
                        leafOffset = ink.height * .5f - centre;
                        centres += Vector4.one * leafOffset;
                    }
                    else material.SetFloat("_CancelCenter", centre + leafOffset);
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
            material.SetVector("_LeafCenters", centres);
            material.SetVector("_Quill", new Vector4(1f / Width, 1f / atlas.height, start, finish - start));
            material.SetFloat("_HeaderY", MenuLayout.HeaderY);
            return atlas;
        }
    }
}
