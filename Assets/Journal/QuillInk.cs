using System;
using UnityEngine;

namespace PirateGame.Journal
{
    // Variable-width pen in page coordinates. Positive y is up. Downstrokes
    // spread the nib, while the return and the joins barely touch the sheet.
    sealed class QuillInk
    {
        readonly int width, height;
        readonly Color32[] pixels;
        readonly float[] firstTouch;
        public float Distance { get; private set; }
        readonly float unit, weight, opacity;
        readonly bool calligraphic;
        public float Flow { get; set; }

        internal QuillInk(Color32[] pixels, int width, int height, float unit, JournalHand.Pen pen, float[] firstTouch)
        {
            this.firstTouch = firstTouch;
            this.pixels = pixels;
            this.width = width;
            this.height = height;
            this.unit = unit;
            weight = unit * pen.Weight;
            calligraphic = pen.Style != JournalHand.Script.Journal;
            var tint = pen.Ink;
            opacity = tint.a;
            tint.a = 0;
            // Bleed RGB through transparent texels to avoid dark mipmap fringes.
            Array.Fill(pixels, tint);
        }

        internal void Dot(Vector2 at) => Segment(at, at + unit * new Vector2(.45f, .68f), .92f, .72f);

        internal void Accent(char mark, Vector2 at, float slant)
        {
            var dx = new Vector2(2 * unit, 0);
            var dy = new Vector2(slant * 3 * unit, 3 * unit);
            switch (mark)
            {
                case '\u0308': Dot(at - dx); Dot(at + dx); break;
                case '\u0302':
                    Segment(at - dx, at + dy, .18f, .32f);
                    Segment(at + dy, at + dx, .52f, .28f);
                    break;
                case '\u0303': Curve(at - dx, at + dy, at - dy, at + dx); break;
                case '\u0300': Segment(at - dx + dy, at, .54f, .19f); break;
                case '\u0327':
                    Curve(at, at + dx - dy, at - dx - dy, at - dx - dy * 1.5f);
                    break;
                default: Segment(at, at + dx + dy, .19f, .53f); break;
            }
        }

        internal void Join(Vector2 a, Vector2 d, float bend)
        {
            Vector2 delta = d - a;
            Curve(a, a + new Vector2(delta.x * .32f, unit * (.5f + bend)),
                d - new Vector2(delta.x * .24f, delta.y * .22f + bend * unit), d, true);
        }

        internal void Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool hairline = false, float swell = 0)
        {
            float length = (b - a).magnitude + (c - b).magnitude + (d - c).magnitude;
            int n = Math.Max(3, Math.Min(48, (int)(length / (1.8f * unit))));
            Vector2 prev = a;
            float last = 0;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n, u = 1 - t;
                Vector2 p = u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d;
                Vector2 delta = p - prev;
                float down = Mathf.Clamp01(-delta.y / (.05f + delta.magnitude) * 1.48f);
                float pressure = hairline ? .145f : .176f + down * down * .66f;
                if (calligraphic)
                {
                    // A slightly turned flat nib catches the diagonal, and
                    // leaves a narrow return stroke when the hand lifts.
                    float edge = Mathf.Abs(.40f * delta.x + .92f * delta.y) / (.05f + delta.magnitude);
                    pressure = hairline ? .21f : .14f + .61f * down * down + .24f * edge;
                }
                pressure *= .79f + .74f * t * u;
                // Keep the angle and pressure of the nib through a tapered flourish.
                if (swell > 0) pressure = .12f + swell * (.65f + .35f * pressure) * Mathf.Sin(Mathf.PI * t);
                Segment(prev, p, i == 1 ? pressure * .76f : last, pressure);
                prev = p;
                last = pressure;
            }
        }

        // Distance to a tapered segment, with pixel coverage at either edge.
        // Use a maximum so extra samples on a tight curve don't thicken the ink.
        void Segment(Vector2 a, Vector2 b, float r0, float r1)
        {
            r0 *= weight * Flow;
            r1 *= weight * Flow;
            float edge = Math.Max(r0, r1) + 1;
            int x0 = Math.Max(0, (int)(Math.Min(a.x, b.x) - edge));
            int x1 = Math.Min(width - 1, (int)(Math.Max(a.x, b.x) + edge));
            int y0 = Math.Max(0, (int)(Math.Min(a.y, b.y) - edge));
            int y1 = Math.Min(height - 1, (int)(Math.Max(a.y, b.y) + edge));
            float dx = b.x - a.x, dy = b.y - a.y;
            float inv = 1 / (dx * dx + dy * dy + .0001f);
            float length = firstTouch == null ? 0 : (b - a).magnitude;
            float density = opacity * Math.Min(1, Flow * .75f + .32f);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + .5f - a.x, py = y + .5f - a.y;
                float t = Mathf.Clamp01((px * dx + py * dy) * inv);
                px -= t * dx;
                py -= t * dy;
                float radius = r0 + (r1 - r0) * t;
                float distance = (float)Math.Sqrt(px * px + py * py);
                if (distance >= radius + .62f) continue;
                float alpha = Math.Min(1, Math.Min(radius * 2, radius + .62f - distance));
                int index = x + width * y;
                uint grain = unchecked((uint)(index * 747796405));
                grain ^= grain >> 16;
                alpha *= density * (.84f + (grain & 255) * .00062f);
                // A crossing stroke must not erase an earlier line until the nib returns.
                if (firstTouch != null && pixels[index].a == 0 && alpha >= 1)
                    firstTouch[index] = Distance + length * t;
                if (alpha > pixels[index].a) pixels[index].a = (byte)alpha;
            }
            Distance += length;
        }
    }
}
