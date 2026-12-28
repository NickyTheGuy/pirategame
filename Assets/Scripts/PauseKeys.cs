using PirateGame.Journal;
using System.Threading.Tasks;
using UnityEngine;

namespace PirateGame
{
    // Both pages sample the same fine nib and stroke-distance atlas.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Only the fixed shortcut list is static.
    internal sealed class PauseKeys
    {
        static readonly (string action, string key)[] Bindings =
        {
            ("Move / sprint", "W A S D / Hold Shift"), ("Crouch", "Hold Left Ctrl"), ("Look", "Mouse"),
            ("Jump", "Space"),
            ("Interact", "E / Left click"),
            ("Leave station", "E"), ("Aim", "Mouse / arrows"),
            ("Fire / swing cutlass", "Left click"),
            ("Cutlass parry / guard", "Tap / hold right click"),
            ("Patch hull", "Hold E / R / LMB"), ("Mend sail at mast", "Hold E / R / LMB"), ("Bail / pump", "Hold Q"), ("Hull / sails", "Tab"), ("Chart (solo)", "Hold M"),
            ("Practice hit", "H"), ("Shipwright / crew", "B"), ("Grapple / cast off (T2+)", "G"), ("Orbit / pan", "Drag / right drag"),
            ("Inventory / equipment", "I / 1 – 8, 0"), ("Crew inventory", "9"), ("Sea chest", "E / Left click"),
            ("Revive with rum", "Hold E / LMB"),
            ("Quick move / move one", "Right click / Shift"),
            ("Pistol aim / reload", "Right click / R"), ("Spyglass", "Hold right click"),
            ("Musket thrust / reload", "Left click / R"), ("Musket aim / empty guard", "Hold right click"),
            ("Shipwright zoom", "Scroll"), ("Steer / orbit", "A D / mouse"),
            ("Set sails", "W / S"), ("Drop / raise anchor", "0"), ("Center wheel", "Hold Space"),
            ("Pause / resume", "Esc"), ("Fullscreen", "F11"),
            ("Island view", DeckSession.SurveyKey.ToString()),
            ("Previous / next island", "F7 / F8"),
            ("Fly up / down", "Space / Ctrl"),
            ("Fly fast / slow", "Shift / Alt"),
            ("Survey help", "F9"), ("Developer options", "Shift + D")
        };
        static readonly (int row, string action, string key)[] DuelKeys = {
            (3, "Evade", "Left Alt + direction"),
            (4, "Start / retry duel", "F / R"),
            (7, "Cut / charge", "Tap / hold left click")
        };

        const int Width = 704, Height = 128, SheetWidth = 4 * Width;
        const int ValueCells = 14; // 0–9, %, degrees, fps, Off
        const int ThumbsPerCell = 4;
        readonly int sheetHeight;
        readonly Vector4[] thumbs;

        Texture2D sheet;
        Task<byte[]> strokes;
        internal bool Ready => strokes == null || strokes.IsCompleted;
        readonly Vector4[] samples;
        Vector4[] duelSamples;
        readonly int rows = (Bindings.Length + 1) / 2;

        internal float OptionWidth(int index)
        {
            var sample = samples[4 * rows + index];
            return sample.z * sample.w;
        }

        internal PauseKeys(MenuText[] settings, int sliderCount, bool background)
        {
            // Follow the shortcut pairs with captions, the checkbox, readings
            // and a distinct pen path per slider. Four diamonds share a cell.
            thumbs = new Vector4[sliderCount];
            int firstOption = 4 * rows;
            int symbols = firstOption + 2*((settings.Length + 1)/2);
            int cells = symbols + 1 + ValueCells + DuelKeys.Length*2;
            cells += (sliderCount + ThumbsPerCell - 1) / ThumbsPerCell;
            sheetHeight = Height * ((cells+3)/4);
            samples = new Vector4[cells];
            Debug.Assert(samples.Length <= 128);
            if (background) strokes = Task.Run(() => Trace(settings, firstOption, symbols));
            else Upload(Trace(settings, firstOption, symbols));
        }

        void Upload(byte[] data)
        {
            sheet = new Texture2D(SheetWidth, sheetHeight, TextureFormat.RG16, true, true)
            {
                name = "Menu pen paths", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            sheet.SetPixelData(data, 0);
            sheet.Apply(true, true);
        }

        // Only pen math and managed arrays belong to the worker. Unity owns
        // the texture and its mip levels on the render side of the handoff.
        byte[] Trace(MenuText[] settings, int firstOption, int symbols)
        {
            var data = new byte[2 * SheetWidth * sheetHeight];
            var pixels = new Color32[Width * Height];
            var arrival = new float[pixels.Length];
            var hand = PauseLettering.MenuPen();
            hand.Style = JournalHand.Script.CompactCaption;
            hand.XHeightPixels = 20;
            hand.SlantDegrees = 23;
            hand.Variation = .34f;
            hand.Tension = .18f;
            void Store(int cell, float length)
            {
                int x0 = cell % 4 * Width, y0 = cell / 4 * Height;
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
                    int offset = 2 * (x0 + x + (y + y0) * SheetWidth);
                    data[offset] = alpha;
                    data[offset + 1] = (byte)Mathf.RoundToInt(alpha * (arrival[j] / length));
                }
                // Keep a shared baseline. Fit tall loops inside adjacent rows.
                float baseline = Height - 3.6f * hand.XHeightPixels;
                float scale = Mathf.Min(.66f * 20 / hand.XHeightPixels, 28 / Mathf.Max(1, top + 1 - baseline));
                scale = Mathf.Min(scale, 13 / Mathf.Max(1, baseline - bottom));
                samples[cell] = new Vector4(x0 + left, y0 + baseline, right + 1 - left, scale);
            }

            void Write(int cell, MenuText label)
            {
                hand.XHeightPixels = 20;
                hand.Weight = label.Role == MenuRole.Value ? .74f : .66f;
                string word = label.Text;
                hand.Seed = 1847 + cell * 31;
                var line = new JournalHand(word, Width, Height, hand);
                // Each cell stores one line. Trace longer captions with a
                // smaller nib and restore the scale above, before fitting the column.
                while (line.LineCount > 1 && hand.XHeightPixels > 10)
                {
                    hand.XHeightPixels--;
                    line = new JournalHand(word, Width, Height, hand);
                }
                Debug.Assert(line.LineCount == 1 && line.MissingCharacters == 0, word);
                Store(cell, line.Trace(pixels, arrival));
            }

            for (int i = 0; i < Bindings.Length; i++)
            {
                int cell = 4 * (i % rows) + 2 * (i / rows);
                Write(cell, new MenuText(Bindings[i].action));
                Write(cell + 1, new MenuText(Bindings[i].key, MenuRole.Value));
            }
            for (int i = 0; i < settings.Length; i++)
                Write(firstOption + i, settings[i]);

            // The outline stays on the paper when the check is withdrawn.
            // Each path starts its own clock, measured along the nib.
            var nib = new QuillInk(pixels, Width, Height, 4, hand, arrival) { Flow = 1 };
            nib.Curve(new(15,91), new(42,95), new(65,92), new(97,94), false,.78f);
            nib.Curve(new(18,97), new(19,68), new(15,39), new(16,16), false,.81f);
            nib.Curve(new(13,18), new(28,15), new(74,17), new(94,19), false,.68f);
            nib.Curve(new(94,15), new(93,39), new(96,78), new(94,95), false,.65f);
            Store(symbols, nib.Distance);
            hand.Weight = 1.06f;
            nib = new QuillInk(pixels, Width, Height, 4, hand, arrival) { Flow = 1 };
            nib.Curve(new(156,62), new(170,60), new(172,41), new(181,32), false,1.66f);
            nib.Curve(new(179,29), new(200,66), new(221,97), new(249,119), false,1.16f);
            Store(symbols, nib.Distance);
            samples[symbols] = new Vector4(symbols % 4 * Width, symbols / 4 * Height, 0, 0);
            // Compose changing readings from pre-written glyphs. No font
            // rasterization, string formatting or texture upload while dragging.
            int extra = symbols + 1;
            foreach (char digit in "0123456789%°")
                Write(extra++, new MenuText(digit.ToString(), MenuRole.Value));
            Write(extra++, new MenuText("fps", MenuRole.Value));
            Write(extra++, new MenuText("Off", MenuRole.Value));
            // Stroke times start over for each diamond. Leave the left
            // shoulder fixed so even the most oblique nib joins the track.
            for (int i = 0; i < thumbs.Length; i++)
            {
                int cell = extra + i / ThumbsPerCell;
                var centre = new Vector2((i % ThumbsPerCell + .5f)*Width/ThumbsPerCell, Height*.5f);
                thumbs[i] = new Vector4(cell%4*Width+centre.x,cell/4*Height+centre.y,0,0);
                nib = new QuillInk(pixels, Width, Height, 4, hand, arrival) { Flow = 1 };
                DrawThumb(nib, centre, i);
                Store(cell, nib.Distance);
            }
            extra += (thumbs.Length + ThumbsPerCell - 1) / ThumbsPerCell;
            // Keep both sets of shortcuts in one texture for instant solo drill switches.
            duelSamples = (Vector4[])samples.Clone();
            foreach (var entry in DuelKeys)
            {
                int cell = 4 * (entry.row % rows) + 2 * (entry.row / rows);
                Write(extra, new MenuText(entry.action));
                Write(extra+1, new MenuText(entry.key, MenuRole.Value));
                duelSamples[cell] = samples[extra];
                duelSamples[cell+1] = samples[extra+1];
                extra += 2;
            }
            return data;
        }

        static void DrawThumb(QuillInk nib, Vector2 origin, int index)
        {
            var random = new System.Random(8491 + 437*index);
            float Vary(float range) => (2*(float)random.NextDouble()-1)*range;
            float tilt = Vary(.15f), tall = 1+Vary(.09f), wide = 1+Vary(.09f);
            Vector2 P(float x, float y) => origin + new Vector2((x > 0 ? x*wide : x)+y*tilt, y*tall);
            var shoulder = P(-64,0);
            var top = P(2+Vary(3),44);
            var tip = P(53,Vary(3));
            var bottom = P(-2+Vary(3),-44);
            nib.Curve(shoulder, P(-39,0), P(-21,8+Vary(5)), top, false,2.15f+Vary(.32f));
            nib.Curve(top, P(12,24), P(25+Vary(5),8), tip, false,1.28f+Vary(.26f));
            nib.Curve(tip, P(30,-5), P(13+Vary(5),-17), bottom, false,2.14f+Vary(.35f));
            nib.Curve(bottom, P(-16,-19+Vary(4)), P(-38,1), shoulder, false,1.48f+Vary(.31f));
            nib.Curve(P(-39,1), P(-14,1+Vary(3)), P(-10,15), P(1,31), false,2.04f+Vary(.35f));
            nib.Curve(P(0,-31), P(12,-9), P(23,-3+Vary(4)), P(39,0), false,1.78f+Vary(.3f));
        }

        internal void Bind(Material pen, bool duel)
        {
            if (strokes != null)
            {
                Upload(strokes.GetAwaiter().GetResult());
                strokes = null;
            }
            pen.SetVector("_PairLayout", MenuLayout.Pairs.Metrics(rows));
            pen.SetTexture("_Keys", sheet);
            pen.SetVectorArray("_Thumb", thumbs);
            pen.SetVectorArray("_KeySample", duel ? duelSamples : samples);
            pen.SetVector("_Sheet", new Vector4(1f / sheet.width, 1f / sheet.height, rows, Bindings.Length));
        }

        internal void Dispose() => Object.Destroy(sheet);
    }
}
