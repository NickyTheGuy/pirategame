using System;
using UnityEngine;

namespace PirateGame
{
    // One reversible page turn for Keys, Settings and Adjust. The live
    // values stay with the game, only the ink has a lifetime of its own.
    internal sealed class MenuSheet
    {
        const int Rows = 9, Knockback = 7;
        const int None = -1, BackTarget = -2;
        readonly DeckSession deck;
        readonly PauseKeys ink;
        readonly (MenuText label, Func<bool> read, Action toggle)[] rows;
        readonly Vector4[] marks = new Vector4[Rows * 2];
        Vector4 columns;
        int pressed = None;
        float turn, list, backHover, retreat = 1;
        bool settings;
        internal bool Open { get; private set; }
        internal bool Visible => Open || list > 0 || turn > 0 || retreat < 1;
        internal bool Written => Open && list >= 1 && turn >= 1;
        internal float BackgroundTurn => Mathf.Clamp01(Mathf.Max(turn, 2 * Progress));
        bool Multiplayer => deck.Playing && !deck.IsSolo;

        internal bool Ready => ink.Ready;

        internal MenuSheet(DeckSession deck, Action fullscreen, bool background)
        {
            this.deck = deck;
            var m = deck.Melee;
            rows = new (MenuText, Func<bool>, Action)[]
            {
                (new MenuText("Display", MenuRole.Section), null, null),
                (new MenuText("Fullscreen"), () => Screen.fullScreen, fullscreen),
                (new MenuText("Cannon guide (debug)"), () => deck.DebugShotGuide, () => deck.DebugShotGuide = !deck.DebugShotGuide),
                (new MenuText("Camera kick"), () => m.Camera, () => m.Camera = !m.Camera),
                (new MenuText("Melee", MenuRole.Section), null, null),
                (new MenuText("Hitstop"), () => m.Hitstop, () => m.Hitstop = !m.Hitstop),
                (new MenuText("Directional reactions"), () => m.Reactions, () => m.Reactions = !m.Reactions),
                (new MenuText("Knockback"), () => Multiplayer ? deck.ServerKnockback : m.Knockback,
                    () => m.Knockback = !m.Knockback),
                (new MenuText("Input buffer (0.15 s)"), () => m.Buffer, () => m.Buffer = !m.Buffer),

                (new MenuText("Effects", MenuRole.Section), null, null),
                (new MenuText("Block and parry sparks"), () => m.Sparks, () => m.Sparks = !m.Sparks),
                (new MenuText("Blade trails"), () => m.Trails, () => m.Trails = !m.Trails),
                (new MenuText("Blood and cuts"), () => m.Blood, () => m.Blood = !m.Blood),
                (new MenuText("Melee sounds", MenuRole.Section), null, null),
                (new MenuText("Flesh hit"), () => m.Flesh, () => m.Flesh = !m.Flesh),
                (new MenuText("Blade clash"), () => m.Blade, () => m.Blade = !m.Blade),
                (new MenuText("Miss"), () => m.Miss, () => m.Miss = !m.Miss)
            };
            ink = new PauseKeys(Array.ConvertAll(rows, row => row.label), background);
        }

        internal void Bind(Material pen)
        {
            ink.Bind(pen);
            pen.SetVector("_OptionLayout", MenuLayout.Groups.Metrics(Rows));
            pen.SetFloat("_OptionRows", Rows);
            pen.SetFloat("_LabelInset", MenuLayout.LabelInset);
        }

        // Pick against the exact margins of the last rendered sheet. A
        // camera target can have a different aspect ratio from the window.
        internal void Layout(Material pen, float width)
        {
            columns = MenuLayout.Columns(width);
            pen.SetVector("_KeyColumns", columns);
        }

        internal void Show(bool options)
        {
            if (Open) return;
            settings = options;
            Open = true;
            pressed = None;
            if (!settings) return;
            for (int i = 0; i < rows.Length; i++)
            {
                bool disabled = (i == Knockback && Multiplayer) || (i == 1 && Application.isEditor);
                float check = rows[i].read == null ? -1 : rows[i].read() ? 1 : 0;
                marks[i] = new Vector4(i, check, 0, disabled ? -1 : rows[i].label.Scale);
            }
        }

        internal void Back()
        {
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
            int row = MenuLayout.Groups.RowAt(p.y, Rows);
            if (row < 0) return None;
            int index = col * Rows + row;
            if (marks[index].y < 0 || marks[index].w <= 0) return None;
            if (x > MenuLayout.LabelInset + ink.OptionWidth(index) + 14) return None;
            // Do not toggle an invisible line while the pen is still crossing the sheet.
            if (Progress < .17f + .22f * col + .029f * row) return None;
            return index;
        }

        internal void Pointer(MenuPointer pointer, bool active)
        {
            int target = active ? Hit(pointer.Point) : None;
            if (!active) pressed = None;
            else if (pointer.Press is Vector2 down) pressed = Hit(down);
            if (pointer.Released && target == pressed)
            {
                if (target == BackTarget) Back();
                else if (target >= 0) rows[target].toggle();
            }
            if (pointer.Released) pressed = None;
            float dt = InkMotion.Delta;
            backHover = InkMotion.Hover.Advance(backHover, target == BackTarget, dt);
            if (!settings) return;
            for (int i = 0; i < rows.Length; i++)
            {
                if (marks[i].y < 0 || marks[i].w == 0) continue;
                bool on = rows[i].read();
                marks[i].y = InkMotion.Check.Advance(marks[i].y, on, dt);
                marks[i].z = InkMotion.Hover.Advance(marks[i].z, i == target, dt);
            }
        }

        float Progress => InkMotion.Ease(list);
        internal void Step(Material pen)
        {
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
            if (settings && Visible) pen.SetVectorArray("_OptionState", marks);
        }

        internal void Dispose() => ink.Dispose();
    }
}
