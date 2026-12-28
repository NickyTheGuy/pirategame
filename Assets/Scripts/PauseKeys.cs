using PirateGame.Journal;
using UnityEngine;

namespace PirateGame
{
    // The pause sheet includes the regular Settings bindings plus the controls
    // used in island view. Each column has a left and a right pen margin.
    static class PauseKeys
    {
        static readonly (string action, string key)[] Survey =
        {
            ("Island view", "F6"),
            ("Previous / next island", "F7 / F8"),
            ("Fly up / down", "Space / Ctrl"),
            ("Fly fast / slow", "Shift / Alt"),
            ("Survey help", "F9")
        };

        const int Width = 704, Height = 128;

        // The two left margins and the width of each list, in paper units.
        // The first margin also positions the heading and its back target.
        internal static Vector4 Columns(float width)
        {
            float gap = 1.04f * Mathf.Min(100, width * .07f);
            float inner = (width - gap) * .5f;
            float extent = .90f * Mathf.Min(737, inner - Mathf.Min(70, width * .05f));
            // Keep the arrow inside the sheet even in a narrow window.
            extent = Mathf.Min(extent, inner - 70);
            return new Vector4(inner - extent, width - inner, extent, 0);
        }

        internal static Texture2D Prepare(Material pen, (string action, string key)[] bindings)
        {
            int count = bindings.Length + Survey.Length;
            int rows = (count + 1) / 2;
            // One row of the atlas holds both pairs of entries. Store ink
            // coverage and distance along the nib path in two bytes per texel.
            var sheet = new Texture2D(Width * 4, Height * rows, TextureFormat.RG16, true, true)
            {
                name = "Keys pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var data = sheet.GetPixelData<byte>(0);
            // Unity can initialise newly allocated texels to a solid colour.
            // Leave unmarked fibres, including the gutters, fully transparent.
            for (int i = 0; i < data.Length; i++) data[i] = 0;
            var samples = new Vector4[4 * rows];
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            // The same scribe writes the smaller rows a little more evenly.
            var hand = PauseLettering.MenuPen();
            hand.Style = JournalHand.Script.CompactCaption;
            hand.XHeightPixels = 20;
            hand.SlantDegrees = 23;
            hand.Variation = .34f;
            hand.Tension = .18f;
            for (int i = 0; i < count; i++)
            {
                var entry = i < bindings.Length ? bindings[i] : Survey[i - bindings.Length];
                for (int side = 0; side < 2; side++)
                {
                    int cell = 4 * (i % rows) + 2 * (i / rows) + side;
                    int x0 = cell % 4 * Width, y0 = cell / 4 * Height;
                    string word = side == 0 ? entry.action : entry.key;
                    // Trace the fine, fresh stroke. The shader adds the rest
                    // of the width as the ink seeps into the sheet.
                    hand.Weight = side == 0 ? .66f : .74f;
                    hand.Seed = 1847 + cell * 31;
                    var line = new JournalHand(word, Width, Height, hand);
                    Debug.Assert(line.LineCount == 1 && line.MissingCharacters == 0, word);
                    float length = line.Trace(pixels, arrival);
                    int left = Width, right = 0, bottom = Height, top = 0;
                    for (int j = 0; j < pixels.Length; j++)
                    {
                        byte alpha = pixels[j].a;
                        if (alpha == 0) continue;
                        int x = j % Width, y = j / Width;
                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x);
                        bottom = Mathf.Min(bottom, y);
                        top = Mathf.Max(top, y);
                        int offset = 2 * (x0 + x + (y + y0) * sheet.width);
                        data[offset] = alpha;
                        data[offset + 1] = (byte)Mathf.RoundToInt(alpha * (arrival[j] / length));
                    }
                    // Keep a shared baseline, even for a single key. Fit only
                    // exceptionally tall loops inside the line above or below it.
                    const float baseline = Height - 36 * 2;
                    float scale = Mathf.Min(.66f, 28 / Mathf.Max(1, top + 1 - baseline));
                    scale = Mathf.Min(scale, 13 / Mathf.Max(1, baseline - bottom));
                    samples[cell] = new Vector4(x0 + left, y0 + baseline, right + 1 - left, scale);
                }
            }
            sheet.Apply(true, true);
            pen.SetTexture("_Keys", sheet);
            pen.SetVectorArray("_KeySample", samples);
            pen.SetVector("_Sheet", new Vector4(1f / sheet.width, 1f / sheet.height, rows, count));
            return sheet;
        }
    }
}
