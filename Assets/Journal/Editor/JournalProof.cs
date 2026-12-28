using System;
using UnityEngine;

namespace PirateGame.Journal
{
    // Shared by the editor window and the local art proof. No scene or input bindings.
    public sealed class JournalProof : IDisposable
    {
        const int PageWidth = 1080, PageHeight = 1536;
        const float BookWidth = 1024, BookHeight = 683;
        const string Sample =
            "Thursday the 13th of July, 1769.\n" +
            "At first light the watch sighted a sail to windward. By eight bells she lay so near that we could see the red of her ensign, though no glass aboard would give us her name. We kept our course till noon, the water a fine deep blue and full of flying fish. One came in at the cabin window and fell amongst my papers.\n" +
            "The master took the height of the sun and made our latitude 18° 24′ North. At four in the afternoon we sounded in seventeen fathoms, white sand and broken shells. The little brig still stood after us. I sent two men aloft and had the boats made ready, for the sky was very heavy over the hills.\n" +
            "Friday the 14th. A hard rain in the night. We found the small boat half full of water and a cask of biscuit spoilt. Gave the carpenter a new auger and set him to work upon the pump. The wind came fair at last and we ran down to the point with the tide under us.\n" +
            "Here we saw a strange thing. A whole tree came floating out of the bay, its roots high above the water, and on the very top of it a small white bird as quiet as if it had been in a garden.\n" +
            "Saturday the 15th. We anchored a mile short of the town. The ship rode very easy, with a light air from the east and scarce a ripple upon the sea. At six I went ashore with Mr Bell to buy fresh provisions and to enquire for letters. There were none for me.\n" +
            "For two barrels of flour I paid £3, and for the fruit and six fine fowls another twelve shillings. Took a receipt for the whole and put it in the chest with the chart of the harbour. The pilot says we shall have water enough over the bar at dawn if the wind holds.\n" +
            "Sunday the 16th. The morning clear and the hills all in view. We weighed at five and stood out between the two heads. Just as we cleared the reef the strange brig appeared again, this time with a boat in tow and her fore topmast gone. We put about at once and made a signal for her to heave to.\n" +
            "By sunset we had all her people aboard. They brought with them a little black dog, a silver watch and a parcel of letters tied up in blue silk. The dog has taken a great liking to the cook.\n" +
            "Monday the 17th. In the first watch we saw the light on the western headland. It flashed twice and was gone. At dawn the master of the brig came to my cabin and asked for a sheet of paper. His hands shook so that I wrote the letter for him. We sealed it with the last of the red wax.";

        readonly Texture2D[] ink = new Texture2D[2];
        readonly Color32[] buffer = new Color32[PageWidth * PageHeight];
        Texture2D paper, original;
        JournalHand.Pen pen = JournalHand.Pen.Logbook;
        JournalHand layout;
        string text = Sample;
        Vector2 scroll;
        int page;
        bool dirty = true, compare, focus, followTail;
        int zoom = -1;
        GUIStyle title, label, small, field, button, active;
        static readonly Color Cream = new Color32(244, 231, 205, 255);
        static readonly Color Brass = new Color32(218, 179, 117, 255);
        static readonly Color Panel = new Color32(32, 34, 34, 255);
        static readonly Color Well = new Color32(21, 23, 23, 255);

        public void SetImages(Texture2D blank, Texture2D reference)
        {
            paper = blank;
            original = reference;
            compare = false;
        }

        public string Text
        {
            get => text;
            set
            {
                if (text == value) return;
                text = value;
                dirty = true;
                compare = false;
            }
        }

        static GUIStyle Type(int size, Color color, bool bold = false) =>
            new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft, fontSize = size, normal = { textColor = color },
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                padding = new RectOffset()
            };

        void Style()
        {
            title = Type(24, Cream, true);
            label = Type(14, Cream);
            small = Type(12, Brass, true);
            field = new GUIStyle(GUI.skin.textArea)
            {
                wordWrap = true, fontSize = 15, padding = new RectOffset(8, 8, 6, 6)
            };
            foreach (var state in new[] { field.normal, field.hover, field.active, field.focused })
            {
                state.background = null;
                state.textColor = Cream;
            }
            button = Type(13, Cream, true);
            button.alignment = TextAnchor.MiddleCenter;
            active = Type(13, Well, true);
            active.alignment = TextAnchor.MiddleCenter;
        }

        static void Fill(Rect rect, Color tint)
        {
            Color saved = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        bool Button(Rect rect, string name, bool selected = false)
        {
            bool hot = rect.Contains(Event.current.mousePosition);
            Fill(rect, selected ? Brass : (hot ? new Color(.34f, .34f, .32f) : new Color(.24f, .25f, .25f)));
            return GUI.Button(rect, name, selected ? active : button);
        }

        void Slider(float x, float y, float w, string name, ref float value, float min, float max, string suffix)
        {
            GUI.Label(new Rect(x, y, w - 56, 20), name, label);
            GUI.Label(new Rect(x + w - 45, y, 50, 20), Mathf.RoundToInt(value) + suffix, small);
            float next = GUI.HorizontalSlider(new Rect(x, y + 22, w, 18), value, min, max);
            if (next == value) return;
            value = next;
            dirty = true;
            compare = false;
        }

        void Edit(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), Panel);
            float x = 21, inner = w - 2 * x;
            GUI.Label(new Rect(x, 15, inner, 35), "Journal hand", title);
            GUI.Label(new Rect(x, 56, inner, 20), "MANUSCRIPT", small);
            var box = new Rect(x, 82, inner, h - 397);
            Fill(box, Well);
            float content = Mathf.Max(box.height, field.CalcHeight(new GUIContent(text), box.width - 20) + 8);
            scroll = GUI.BeginScrollView(box, scroll, new Rect(0, 0, box.width - 20, content));
            GUI.SetNextControlName("Manuscript");
            var input = new Rect(0, 0, box.width - 20, content);
            string edited = GUI.TextArea(input, text, field);
            if (edited != text)
            {
                bool singleKey = Math.Abs(edited.Length - text.Length) == 1;
                Text = edited;
                var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                int caret = Mathf.Clamp(editor.cursorIndex, 0, text.Length);
                float cursorY = field.GetCursorPixelPosition(input, new GUIContent(text), caret).y;
                scroll.y = Mathf.Max(0, Mathf.Clamp(scroll.y, cursorY - box.height + 28, cursorY));
                followTail = caret == text.Length && singleKey;
                if (!singleKey) page = 0;
            }
            GUI.EndScrollView();

            float y = box.yMax + 11;
            GUI.Label(new Rect(x, y, inner, 20), "PEN   /   " + pen.Seed, small);
            if (Button(new Rect(x + inner - 96, y - 2, 96, 26), "New seed"))
            {
                pen.Seed++;
                dirty = true;
                compare = false;
            }
            float size = pen.XHeightPixels, pressure = pen.Weight * 100, variation = pen.Variation * 100;
            Slider(x, y + 34, inner, "Letter size", ref size, 12, 36, " px");
            Slider(x, y + 78, inner, "Slant", ref pen.SlantDegrees, 15, 57, "°");
            Slider(x, y + 122, inner, "Pressure", ref pressure, 45, 175, "%");
            Slider(x, y + 166, inner, "Variation", ref variation, 0, 150, "%");
            pen.Weight = pressure / 100;
            pen.Variation = variation / 100;
            pen.LineHeightPixels = size * 59 / 16;
            pen.XHeightPixels = size;
            if (Button(new Rect(x, h - 88, inner, 30), "Reset pen"))
            {
                pen = JournalHand.Pen.Logbook;
                dirty = true;
                compare = false;
            }
            if (Button(new Rect(x, h - 48, inner, 31), "View spread", true))
            {
                focus = true;
                zoom = -1;
                GUI.FocusControl(null);
            }
        }

        void Rebuild()
        {
            layout = new JournalHand(text, PageWidth, PageHeight, pen);
            int lastSpread = (layout.PageCount - 1) / 2 * 2;
            page = followTail ? lastSpread : Math.Min(page, lastSpread);
            followTail = false;
            for (int i = 0; i < 2; i++)
            {
                if (page + i >= layout.PageCount) break;
                if (!ink[i])
                    ink[i] = new Texture2D(PageWidth, PageHeight, TextureFormat.RGBA32, true)
                    {
                        wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                layout.Draw(buffer, page + i);
                ink[i].SetPixels32(buffer);
                ink[i].Apply();
            }
            dirty = false;
        }

        void DrawBook(Rect area)
        {
            float scale = zoom < 0 ? Mathf.Min(area.width / BookWidth, area.height / BookHeight)
                : Mathf.Min(area.width / 445, area.height / 560);
            Matrix4x4 saved = GUI.matrix;
            float cx = zoom < 0 ? BookWidth * .5f : (zoom == 0 ? 322 : 733);
            float cy = zoom < 0 ? BookHeight * .5f : 323;
            var origin = new Vector3(area.center.x - cx * scale, area.center.y - cy * scale, 0);
            GUI.matrix = saved * Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1));
            Rect frame = zoom < 0 ? new Rect(0, 0, BookWidth, BookHeight) : new Rect(cx - 214, cy - 280, 428, 560);
            Texture2D sheet = compare ? original : paper;
            if (sheet)
                GUI.DrawTextureWithTexCoords(frame, sheet, new Rect(frame.x / BookWidth, 1 - frame.yMax / BookHeight,
                    frame.width / BookWidth, frame.height / BookHeight));
            if (!compare)
            {
                if (!paper)
                {
                    if (zoom != 1) Fill(new Rect(126, 67, 395, 523), new Color32(233, 211, 181, 255));
                    if (zoom != 0) Fill(new Rect(523, 55, 412, 535), new Color32(238, 218, 188, 255));
                }
                for (int i = 0; i < 2 && page + i < layout.PageCount; i++)
                {
                    if (zoom >= 0 && zoom != i) continue;
                    // Align the columns with the tilted ruling of the open book.
                    var placement = Matrix4x4.identity;
                    placement.m01 = .013f;
                    placement.m10 = i == 0 ? -.035f : -.009f;
                    placement.m03 = i == 0 ? 171 : 565;
                    placement.m13 = i == 0 ? 94 : 70;
                    var book = GUI.matrix;
                    GUI.matrix = book * placement;
                    GUI.DrawTexture(new Rect(0, 0, i == 0 ? 342 : 365, i == 0 ? 491 : 507), ink[i]);
                    GUI.matrix = book;
                }
            }
            GUI.matrix = saved;
        }

        public void Draw(float w, float h)
        {
            if (title == null) Style();
            var ev = Event.current;
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
            {
                focus = false;
                zoom = -1;
                compare = false;
                ev.Use();
            }
            float side = focus ? 0 : Mathf.Clamp(w * .235f, 264, 354);
            Fill(new Rect(0, 0, w, h), Well);
            if (!focus) Edit(side, h);
            if (dirty) Rebuild();
            var area = new Rect(side, 0, w - side, focus ? h : h - 52);
            DrawBook(area);
            if (ev.type == EventType.MouseDown && area.Contains(ev.mousePosition))
            {
                if (focus) focus = false;
                else zoom = zoom == -1 ? (ev.mousePosition.x < area.center.x ? 0 : 1) : -1;
                GUI.FocusControl(null);
                ev.Use();
            }
            if (focus) return;
            float y = h - 43, x = side + 12;
            if (original && Button(new Rect(x, y, 101, 31), compare ? "Show ink" : "Reference", compare))
                compare = !compare;
            if (original) x += 110;
            if (Button(new Rect(x, y, 86, 31), zoom == -1 ? "Zoom in" : "Zoom out")) zoom = zoom == -1 ? 0 : -1;
            if (zoom >= 0 && Button(new Rect(x + 94, y, 86, 31), zoom == 0 ? "Right leaf" : "Left leaf"))
                zoom = 1 - zoom;
            if (compare) return;
            if (layout.MissingCharacters > 0)
                GUI.Label(new Rect(side + 12, y - 28, w - side - 20, 25), $"{layout.MissingCharacters} unsupported characters shown as ?", small);
            if (Button(new Rect(w - 168, y, 34, 31), "‹") && page >= 2) { page -= 2; dirty = true; }
            GUI.Label(new Rect(w - 134, y, 84, 31), $"{page / 2 + 1}  /  {(layout.PageCount + 1) / 2}", button);
            if (Button(new Rect(w - 50, y, 34, 31), "›") && page + 2 < layout.PageCount) { page += 2; dirty = true; }
        }

        public void Dispose()
        {
            foreach (var t in ink)
                if (t) UnityEngine.Object.DestroyImmediate(t);
        }
    }
}
