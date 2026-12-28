using UnityEngine;

namespace PirateGame
{
    internal enum MenuSize { Body, Section, Display }
    internal enum MenuRole { Row, Value, Section, Action, Detail, Heading }

    // Read once in Update. The pause drawing handles the same input in LateUpdate.
    internal readonly struct MenuPointer
    {
        internal readonly Vector2 Point;
        internal readonly Vector2? Press;
        internal readonly bool Released;

        internal MenuPointer(Vector2 position, Vector2? press, bool released)
        {
            Point = MenuLayout.Point(position);
            Press = press.HasValue ? MenuLayout.Point(press.Value) : null;
            Released = released;
        }
    }

    // Seconds for a complete stroke in either direction. Reversals keep
    // the current position, including the part where the ink is settling.
    internal readonly struct InkMotion
    {
        internal readonly float BuildIn, BuildOut;

        internal InkMotion(float buildIn, float buildOut)
        {
            BuildIn = buildIn;
            BuildOut = buildOut;
        }

        internal float Advance(float position, bool drawing, float seconds) =>
            Mathf.MoveTowards(position, drawing ? 1 : 0, seconds / (drawing ? BuildIn : BuildOut));

        internal static readonly InkMotion List = new(1.48f, 1.02f);
        internal static readonly InkMotion Heading = new(.74f, .51f);
        internal static readonly InkMotion Action = new(.60f, .245f);
        internal static readonly InkMotion Hover = new(.29f, .38f);
        internal static readonly InkMotion Check = new(.88f, .48f / 1.4f);
        internal static readonly InkMotion Paper = new(.52f, .46f);
        internal static float Delta => Mathf.Min(Time.unscaledDeltaTime, .05f);
        internal static float Ease(float t) => Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .84f);
    }

    // A label has no per-instance animation overrides. Texts on different
    // screens with the same role always draw, absorb ink and retract together.
    internal readonly struct MenuText
    {
        internal readonly string Text;
        internal readonly MenuRole Role;
        internal MenuText(string text, MenuRole role = MenuRole.Row)
        {
            Text = text;
            Role = role;
        }

        internal MenuSize Size => Role switch
        {
            MenuRole.Heading or MenuRole.Action => MenuSize.Display,
            MenuRole.Section or MenuRole.Detail => MenuSize.Section,
            _ => MenuSize.Body
        };

        internal InkMotion Motion => Role switch
        {
            MenuRole.Heading => InkMotion.Heading,
            MenuRole.Action or MenuRole.Detail => InkMotion.Action,
            _ => InkMotion.List
        };

        internal float Scale => Size switch
        {
            MenuSize.Display => 2,
            MenuSize.Section => 1.32f,
            _ => 1
        };
    }

    // Templates use a sheet 900 points high at any window size. Both the
    // pointer and renderer use the same margins, row pitch and section break.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Templates hold immutable text only.
    internal readonly struct MenuLayout
    {
        internal const float Height = 900, HeaderY = 38, HeaderHeight = 68;
        // Title and connection screens share the same header, middle pair
        // and lower margin. Each line supplies only content and pen order.
        internal static (MenuText label, float baseline, float delay)[] Title(string address) => new[]
        {
            (new MenuText("Single Player", MenuRole.Action), 419f, .09f),
            (new MenuText("Multi Player", MenuRole.Action), 514f, .16f),
            (new MenuText("Settings", MenuRole.Action), 749f, .25f),
            (new MenuText("Quit", MenuRole.Action), 839f, .33f),
            (new MenuText("Pirate Game", MenuRole.Action), 103f, 0f),
            (new MenuText("Waiting for Server", MenuRole.Action), 429f, .09f),
            (new MenuText(address, MenuRole.Detail), 505f, .16f),
            (new MenuText("Cancel", MenuRole.Action), 839f, .25f)
        };

        internal const float LabelInset = 41;
        // The value takes the caption's place, keeping both stops stationary.
        internal static Vector2 Track(float extent)
        {
            float start = Mathf.Min(260, extent*.44f);
            return new Vector2(start, Mathf.Lerp(start, extent - 19, .8f));
        }
        const float OptionPitch = 77 * .8f;
        internal static readonly MenuLayout Pairs = new(127, 731);
        // Centre both columns together between the title and the foot of the sheet.
        internal static MenuLayout Groups(int rows, int breakAfter)
        {
            const float gap = 46;
            float span = rows * OptionPitch + gap;
            return new MenuLayout((HeaderY + HeaderHeight + Height - span) / 2, span, breakAfter, gap);
        }
        internal static readonly MenuText Settings = new("Settings", MenuRole.Heading);
        internal static readonly MenuText Keys = new("Keys", MenuRole.Heading);

        internal readonly float Top, Span, Gap;
        internal readonly int BreakAfter;
        MenuLayout(float top, float span, int breakAfter = 0, float gap = 0)
        {
            Top = top;
            Span = span;
            Gap = gap;
            BreakAfter = breakAfter;
        }

        internal Vector4 Metrics(int rows) => new(Top, (Span - Gap) / rows, Gap, BreakAfter);

        internal int RowAt(float y, int rows)
        {
            float pitch = (Span - Gap) / rows;
            y -= Top;
            if (y >= BreakAfter * pitch)
            {
                if (y < BreakAfter * pitch + Gap) return -1;
                y -= Gap;
            }
            return y < 0 || y >= rows * pitch ? -1 : Mathf.FloorToInt(y / pitch);
        }

        internal static Vector2 Point(Vector2 pixel) =>
            new Vector2(pixel.x, Screen.height - pixel.y) * (Height / Screen.height);

        internal static Vector4 Columns(float width)
        {
            float gap = 1.04f * Mathf.Min(100, width * .07f);
            float inner = (width - gap) * .5f;
            float extent = .90f * Mathf.Min(737, inner - Mathf.Min(70, width * .05f));
            extent = Mathf.Min(extent, inner - 70);
            return new Vector4(inner - extent, width - inner, extent, width);
        }
    }
}
