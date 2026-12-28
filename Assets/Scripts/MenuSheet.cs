using System;
using UnityEngine;

namespace PirateGame
{
    // One reversible page turn for Keys and both entrances to Settings. The live
    // values stay with the game, only the ink has a lifetime of its own.
    internal sealed class MenuSheet
    {
        const int None = -1, BackTarget = -2;
        readonly PauseKeys ink;
        readonly DeckSession deck;
        bool duelKeys;
        sealed class Row
        {
            internal readonly MenuText Label;
            internal readonly Func<bool> Read, Enabled;
            internal readonly Action Toggle;
            internal readonly MenuSlider Slider;
            internal Row(string title) => Label = new MenuText(title, MenuRole.Section);
            internal Row(string title, Func<bool> read, Action toggle, Func<bool> enabled = null)
            {
                Label = new MenuText(title);
                Read = read;
                Toggle = toggle;
                Enabled = enabled;
            }
            internal Row(string title, MenuSlider slider, Func<bool> enabled = null)
            {
                Label = new MenuText(title);
                Slider = slider;
                Enabled = enabled;
            }
        }
        readonly Row[] rows;
        readonly Vector4[] sliders;
        Vector2 track;
        float grab;
        readonly Vector4[] marks;
        readonly MenuLayout layout;
        int Rows => marks.Length / 2;
        Vector4 columns;
        int pressed = None;
        float turn, list, backHover, retreat = 1;
        bool settings;
        internal bool Open { get; private set; }
        internal bool Visible => Open || list > 0 || turn > 0 || retreat < 1;
        internal bool Written => Open && list >= 1 && turn >= 1;
        internal float BackgroundTurn => Mathf.Clamp01(Mathf.Max(turn, 2 * Progress));

        internal bool Ready => ink.Ready;

        internal MenuSheet(DeckSession deck, Action fullscreen, bool background)
        {
            this.deck = deck;
            var m = deck.Melee;
            var o = deck.Options;
            rows = new Row[]
            {
                new("General"),
                new("Look sensitivity", new MenuSlider(() => o.Look, v => o.Look = v, 10, 200)),
                new("Aim sensitivity", new MenuSlider(() => o.Aim, v => o.Aim = v, 10, 200)),
                new("Invert Y", () => o.Invert, () => o.Invert = !o.Invert),
                new("Field of view", new MenuSlider(() => o.Fov, deck.SetWalkFov, 55, 100, MenuSlider.Unit.Degrees)),

                new("Sound"),
                new("Master", new MenuSlider(() => o.Master, v => VoyageMix.Level("Master", o.Master = v))),
                new("World", new MenuSlider(() => o.World, v => VoyageMix.Level("World", o.World = v))),
                new("Crew", new MenuSlider(() => o.Crew, v => VoyageMix.Level("Crew", o.Crew = v))),

                new("Graphics"),
                new("Fullscreen", () => Screen.fullScreen, fullscreen, () => !Application.isEditor),
                new("Render scale", new MenuSlider(() => o.Scale, v => o.Scale = v, 50, 150)),
                new("VSync", () => o.Sync, () => { o.Sync = !o.Sync; o.ApplyPacing(); }),
                new("Frame limit", new MenuSlider(() => o.FrameLimit, v => { o.FrameLimit = v; o.ApplyPacing(); },
                    unit: MenuSlider.Unit.Frames, stops: PlayerOptions.Limits), () => !o.Sync),

                new("Effects"),
                new("Camera kick", () => m.Camera, () => m.Camera = !m.Camera),
                new("Blade trails", () => m.Trails, () => m.Trails = !m.Trails),
                new("Blood and cuts", () => m.Blood, () => m.Blood = !m.Blood),
            };
            marks = new Vector4[rows.Length];
            sliders = new Vector4[rows.Length];
            layout = MenuLayout.Groups(Rows, 5);
            ink = new PauseKeys(Array.ConvertAll(rows, row => row.Label),
                Array.FindAll(rows, row => row.Slider != null).Length, background);
        }

        internal void Bind(Material pen)
        {
            duelKeys = deck.DuelMode;
            ink.Bind(pen, duelKeys);
            pen.SetVector("_OptionLayout", layout.Metrics(Rows));
            pen.SetFloat("_OptionRows", Rows);
            pen.SetFloat("_LabelInset", MenuLayout.LabelInset);
        }

        // Pick against the exact margins of the last rendered sheet. A
        // camera target can have a different aspect ratio from the window.
        internal void Layout(Material pen, float width)
        {
            columns = MenuLayout.Columns(width);
            track = MenuLayout.Track(columns.z);
            pen.SetVector("_Track", new Vector4(track.x, track.y, 0, 0));
            pen.SetVector("_KeyColumns", columns);
        }

        internal void Show(bool options)
        {
            if (Open) return;
            settings = options;
            Open = true;
            pressed = None;
            if (!settings) return;
            int thumb = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                float check = row.Read == null ? -1 : row.Read() ? 1 : 0;
                marks[i] = new Vector4(row.Slider == null ? -1 : thumb++, check, 0, SignedSize(row));
                sliders[i] = row.Slider?.State ?? new Vector4(-1, 0, 0, 0);
            }
        }

        static float SignedSize(Row row) => row.Enabled?.Invoke() == false ? -1 : row.Label.Scale;

        internal void Back()
        {
            if (settings && Open) deck.Options.Save(deck.Melee);
            Open = false;
            pressed = None;
        }

        internal void Reset()
        {
            Back();
            list = turn = backHover = 0;
            retreat = 1;
        }

        int Hit(Vector2 p)
        {
            if (!Open || turn < .5f) return None;
            if (p.y >= MenuLayout.HeaderY - 8 && p.y < MenuLayout.HeaderY + MenuLayout.HeaderHeight + 8 &&
                p.x >= columns.x - 70 && p.x < columns.x + (settings ? PauseLettering.SettingsWidth : 153) + 14)
                return BackTarget;
            if (!settings) return None;
            int col = p.x >= columns.y ? 1 : 0;
            float x = p.x - columns[col];
            if (x < -8 || x > columns.z) return None;
            int row = layout.RowAt(p.y, Rows);
            if (row < 0) return None;
            int index = col * Rows + row;
            if (marks[index].w <= 0) return None;
            if (rows[index].Slider == null)
            {
                if (marks[index].y < 0 || x > MenuLayout.LabelInset + ink.OptionWidth(index) + 14) return None;
            }
            else if (x < MenuLayout.LabelInset - 8 || x > track.y + 19) return None;
            // Do not toggle an invisible line while the pen is still crossing the sheet.
            if (Progress < .17f + .22f * col + .029f * row) return None;
            return index;
        }

        float TrackX(int index, Vector2 point) => point.x - columns[index / Rows];

        internal void Pointer(MenuPointer pointer, bool active)
        {
            int target = active ? Hit(pointer.Point) : None;
            if (!active) pressed = None;
            else if (pointer.Press is Vector2 down)
            {
                pressed = Hit(down);
                if (pressed >= 0 && rows[pressed].Slider != null)
                {
                    float x = TrackX(pressed, down);
                    // The caption can reveal the reading without jumping the thumb.
                    if (x < track.x - 18) pressed = None;
                    else
                    {
                        float offset = x - Mathf.Lerp(track.x, track.y, sliders[pressed].x);
                        grab = Mathf.Abs(offset) < 14 ? offset : 0;
                    }
                }
            }
            if (pressed >= 0 && rows[pressed].Slider is MenuSlider slider)
            {
                target = pressed;
                float x = TrackX(pressed, pointer.Point) - grab;
                if (slider.Move(Mathf.InverseLerp(track.x, track.y, x))) deck.Options.Changed();
            }
            else if (pointer.Released && target == pressed)
            {
                if (target == BackTarget) Back();
                else if (target >= 0)
                {
                    rows[target].Toggle();
                    deck.Options.Changed();
                }
            }
            if (pointer.Released) pressed = None;
            float dt = InkMotion.Delta;
            backHover = InkMotion.Hover.Advance(backHover, target == BackTarget, dt);
            if (!settings) return;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                marks[i].w = SignedSize(row);
                if (row.Slider != null)
                {
                    // Only the wet edge lags. The diamond stays at the value
                    // applied to the game, even when the drag changes direction.
                    sliders[i].x = row.Slider.Position;
                    sliders[i].y = Mathf.Lerp(sliders[i].y, sliders[i].x, 1 - Mathf.Exp(-9 * dt));
                    sliders[i].z = row.Slider.Value;
                }
                else if (row.Read != null)
                    marks[i].y = InkMotion.Check.Advance(marks[i].y, row.Read(), dt);
                else continue;
                marks[i].z = InkMotion.Hover.Advance(marks[i].z, i == target, dt);
            }
        }

        float Progress => InkMotion.Ease(list);
        internal void Step(Material pen)
        {
            if (duelKeys != deck.DuelMode) Bind(pen);
            float dt = InkMotion.Delta;
            var heading = settings ? MenuLayout.Settings : MenuLayout.Keys;
            // The two pages share the left margin. Finish lifting one set
            // of words before the other pen touches down, even on reversal.
            if (Open) retreat = InkMotion.Action.Advance(retreat, false, dt);
            if (retreat == 0 || !Open)
            {
                turn = heading.Motion.Advance(turn, Open, dt);
                list = InkMotion.List.Advance(list, Open, dt);
            }
            if (!Open && turn == 0 && list == 0)
                retreat = InkMotion.Action.Advance(retreat, true, dt);
            pen.SetFloat("_Retreat", retreat);
            pen.SetFloat("_Turn", turn);
            pen.SetFloat("_BackgroundTurn", BackgroundTurn);
            pen.SetFloat("_ListProgress", Progress);
            pen.SetFloat("_BackHover", backHover);
            pen.SetFloat("_Settings", settings ? 1 : 0);
            if (settings && Visible)
            {
                pen.SetVectorArray("_OptionState", marks);
                pen.SetVectorArray("_SliderState", sliders);
            }
        }

        internal void Dispose() => ink.Dispose();
    }
}
