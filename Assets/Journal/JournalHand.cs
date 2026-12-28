using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace PirateGame.Journal
{
    // Layout once per text or pen change. Each page can be drawn independently.
    public sealed class JournalHand
    {
        public enum Script { Journal, Caption, CompactCaption }

        [Serializable]
        public struct Pen
        {
            public int Seed;
            public Script Style;
            public float XHeightPixels, LineHeightPixels, LowercaseScale;
            public float SlantDegrees, Variation, Weight;
            [Range(0, 1)] public float Tension;
            public Color32 Ink;

            public static Pen Logbook => new Pen
            {
                Seed = 1729, XHeightPixels = 16, LineHeightPixels = 59, LowercaseScale = 1,
                SlantDegrees = 47, Variation = 1, Weight = .94f, Ink = new Color32(58, 28, 13, 240)
            };
        }

        readonly struct Mark
        {
            internal readonly char Character, Accent;
            internal readonly float Advance;
            internal Mark(char c, char accent, float width)
            {
                Character = c;
                Accent = accent;
                Advance = width;
            }
        }

        readonly List<Mark> marks = new List<Mark>();
        readonly List<(int start, int end)> lines = new List<(int, int)>();
        readonly Pen pen;
        readonly int width, height, capacity;
        readonly float unit, shear;
        public int PageCount => Math.Max(1, (lines.Count + capacity - 1) / capacity);
        public int MissingCharacters { get; private set; }
        public int LineCount => lines.Count;

        public JournalHand(string text, int width, int height, Pen pen)
        {
            if (pen.XHeightPixels <= 0 || pen.LineHeightPixels <= 0 || pen.Weight <= 0)
                throw new ArgumentOutOfRangeException(nameof(pen));
            this.width = width;
            this.height = height;
            pen.Variation = Mathf.Clamp(pen.Variation, 0, 1.5f);
            if (pen.LowercaseScale <= 0) pen.LowercaseScale = 1;
            this.pen = pen;
            unit = pen.XHeightPixels / 10;
            shear = (float)Math.Tan(Mathf.Clamp(pen.SlantDegrees, 0, 58) * Math.PI / 180);
            float span = width / unit - 32 - shear * 37;
            if (span < 36 || height < unit * 56)
                throw new ArgumentException("Page too small for this pen size.");
            capacity = 1 + (int)((height - 56 * unit) / pen.LineHeightPixels);
            Shape((text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ")
                .Replace("…", "...").Replace("œ", "oe").Replace("æ", "ae").Normalize(NormalizationForm.FormD));
            Wrap(span);
        }

        static char Canonical(char c)
        {
            switch (c)
            {
                case '‘': case '’': case '′': return '\'';
                case '“': case '”': case '″': return '"';
                case '–': case '−': case '‑': return '-';
                default: return char.IsWhiteSpace(c) && c != '\n' ? ' ' : c;
            }
        }

        void Shape(string text)
        {
            var random = new System.Random(pen.Seed);
            for (int i = 0; i < text.Length; i++)
            {
                char c = Canonical(text[i]);
                if (c == '\n')
                {
                    marks.Add(new Mark(c, '\0', 0));
                    continue;
                }
                if (!QuillAlphabet.Has(c))
                {
                    if (char.IsSurrogatePair(text, i)) i++;
                    MissingCharacters++;
                    c = '?';
                }
                char accent = '\0';
                if (i + 1 < text.Length && CharUnicodeInfo.GetUnicodeCategory(text[i + 1]) == UnicodeCategory.NonSpacingMark)
                    accent = text[++i];
                float advance = QuillAlphabet.Get(c, false, pen.Style).Width;
                float delta = (float)(2 * random.NextDouble() - 1) * pen.Variation;
                if (pen.Style == Script.Journal)
                    advance *= c == ' ' ? 1.45f + .35f * delta : 1.08f + .16f * delta;
                else
                {
                    advance *= c == ' ' ? 1.17f + .23f * delta : 1 + .11f * delta;
                    // Give the ink room to spread between small letters.
                    if (pen.Style == Script.CompactCaption && Small(c)) advance += .9f;
                }
                marks.Add(new Mark(c, accent, advance));
            }
        }

        void Wrap(float span)
        {
            int start = 0;
            while (start < marks.Count)
            {
                int end = start, space = -1;
                float used = 0;
                while (end < marks.Count && marks[end].Character != '\n')
                {
                    if (marks[end].Character == ' ') space = end;
                    used += marks[end].Advance;
                    if (used > span && end > start) break;
                    end++;
                }
                bool wrapped = end < marks.Count && marks[end].Character != '\n';
                if (wrapped && space > start) end = space;
                lines.Add((start, end));
                start = end;
                if (!wrapped) start++;
                else while (start < marks.Count && marks[start].Character == ' ') start++;
            }
        }

        // Render into a reusable, readable RGBA32 texture. The caller owns it.
        public void Draw(Texture2D target, int page = 0)
        {
            if (target.width != width || target.height != height || target.format != TextureFormat.RGBA32)
                throw new ArgumentException("Expected an RGBA32 texture matching the page dimensions.");
            var pixels = new Color32[width * height];
            Draw(pixels, page);
            target.SetPixels32(pixels);
            target.Apply();
        }

        public void Draw(Color32[] pixels, int page = 0) => Trace(pixels, null, page);

        // Optional distance along the pen path for each inked pixel. Divide by
        // the total length to replay the handwriting independently of frame rate.
        internal float Trace(Color32[] pixels, float[] firstTouch, int page = 0)
        {
            if (pixels.Length != width * height || (firstTouch != null && firstTouch.Length != pixels.Length)
                || page < 0 || page >= PageCount)
                throw new ArgumentOutOfRangeException();
            var quill = new QuillInk(pixels, width, height, unit, pen, firstTouch);
            int first = page * capacity;
            for (int i = first; i < Math.Min(first + capacity, lines.Count); i++)
                WriteLine(quill, i, height - unit * 36 - (i - first) * pen.LineHeightPixels);
            return quill.Distance;
        }

        static bool Small(char c) => c >= 'a' && c <= 'z';

        void WriteLine(QuillInk nib, int line, float y)
        {
            var random = new System.Random(unchecked(pen.Seed + line * 73543));
            float Vary(float amount) => (float)(2 * random.NextDouble() - 1) * pen.Variation * amount;
            float x = (13 + shear * 14 + Vary(3)) * unit;
            float angle = shear + Vary(.09f);
            float rise = Vary(4.5f) * unit;
            float drift = Vary(1), wordSlant = 0, wordHeight = 1, flow = 1;
            var exit = Vector2.zero;
            bool joined = false;
            var (start, end) = lines[line];
            for (int i = start; i < end; i++)
            {
                Mark mark = marks[i];
                char c = mark.Character;
                if (c == ' ')
                {
                    x += unit * mark.Advance;
                    continue;
                }
                if (i == start || marks[i - 1].Character == ' ')
                {
                    wordSlant = Vary(.15f);
                    wordHeight = 1 + Vary(.13f);
                    flow = .98f + Vary(.20f);
                }

                bool small = Small(c);
                bool next = i + 1 < end && Small(marks[i + 1].Character);
                bool alternate = small && (Vary(1) > .24f || (c == 's' && !next));
                var letter = QuillAlphabet.Get(c, alternate, pen.Style);
                drift = .81f * drift + Vary(.92f);
                float baseline = y + (x / width - .5f) * rise + (drift + Vary(.58f)) * unit;
                float slant = angle + wordSlant + Vary(.10f);
                float sx = unit * (.96f + .55f * (mark.Advance / letter.Width - 1) + Vary(.075f));
                float sy = unit * (wordHeight + Vary(.105f));
                float reach = 1 + Vary(.19f);
                // The journal's low, quick bowls leave room for much taller loops.
                // Keep the long strokes independent of the height of a small letter.
                float bowl = small ? .82f * pen.LowercaseScale + Vary(.07f) : .97f;
                // A particularly long, steep flourish can overhang its advance.
                // Ease the whole letter back at the edge instead of clipping its tip.
                float ascent = 10 * bowl + 18 * reach;
                float descent = 16 * reach;
                sy = Mathf.Min(sy, (height - baseline - 2 * unit) / ascent);
                sy = Mathf.Min(sy, (baseline - 2 * unit) / descent);
                slant = Mathf.Min(slant, (width - x - (letter.Width + 5) * sx - 2 * unit) / (sy * ascent));
                if ("gjpqyzGJYQ".IndexOf(c) >= 0)
                    slant = Mathf.Min(slant, (x - 8 * sx) / (sy * descent));
                Vector2 Point(Vector2 p)
                {
                    float body = Mathf.Clamp(p.y, 0, 10);
                    float h = body * bowl + (p.y - body) * reach + Vary(.5f);
                    float dy = sy * h;
                    return new Vector2(x + sx * (p.x + Vary(.63f)) + dy * slant, baseline + dy);
                }

                nib.Flow = flow + Vary(.105f);
                for (int s = 0; s < letter.Strokes.Length; s++)
                {
                    if (c == 'i' && s == 1 && mark.Accent != '\0') continue;
                    var path = letter.Strokes[s];
                    Vector2 p = Point(path[0]);
                    if (s == 0 && small)
                    {
                        if (joined && pen.Style == Script.CompactCaption && path[0].y > 12)
                            nib.Join(exit, Point(new Vector2(2, 6)), Vary(1.4f));
                        else if (joined) nib.Join(exit, p, Vary(1.4f));
                        else if (pen.Style == Script.Journal && path[0].y >= 4 && c != 't')
                            nib.Join(Point(new Vector2(-2 + Vary(2), 1 + Vary(1))), p, Vary(1.6f));
                    }
                    if (path.Length == 1) nib.Dot(p);
                    for (int j = 1; j < path.Length; j += 3)
                    {
                        var b = Point(path[j]);
                        var d = Point(path[j + 2]);
                        var control = Point(path[j + 1]);
                        // Pull the handles toward the straight stroke, preserving
                        // the endpoints where adjacent strokes meet.
                        if (pen.Tension > 0)
                        {
                            var third = (d - p) / 3;
                            b = Vector2.Lerp(b, p + third, pen.Tension);
                            control = Vector2.Lerp(control, d - third, pen.Tension);
                        }
                        nib.Curve(p, b, control, d);
                        p = d;
                    }
                    if (s == 0) exit = p;
                }

                if (mark.Accent != '\0')
                {
                    float high = mark.Accent == '\u0327' ? 0 : char.IsUpper(c) ? 26 : 14;
                    nib.Accent(mark.Accent, Point(new Vector2(letter.Width * .45f, high)), slant);
                }
                joined = small && next && Vary(1) < .88f;
                // A connecting stroke here closes the c against the tall l,
                // making the two letters look like a d at small sizes.
                if (joined && pen.Style == Script.CompactCaption && c == 'c' && marks[i + 1].Character == 'l')
                    joined = false;
                if (small && !joined && !next)
                {
                    float length = pen.Style == Script.Journal ? 6 + Vary(3.5f) : 3 + Vary(1.5f);
                    nib.Join(exit, exit + unit * new Vector2(length, 3 + Vary(2)), Vary(2));
                }
                x += mark.Advance * unit;
            }
        }
    }
}
