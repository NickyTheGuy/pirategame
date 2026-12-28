using System;
using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Bind to the voyage, so keyboard shortcuts and server snapshots never
    // compete with a second copy of a value stored in the panel.
    internal sealed class DeveloperOptions
    {
        internal static DeveloperOptions ForVoyage(DeckSession deck)
        {
            var options = new DeveloperOptions();
            bool Solo() => deck.IsSolo && !deck.DuelMode;
            var wind = SeaWind.Default;
            var power = options.Bind(Solo, () => deck.WindStrength,
                value => deck.SetWind(value, deck.WindBearing), wind.Strength);
            var bearing = options.Bind(Solo, () => deck.WindBearing,
                value => deck.SetWind(deck.WindStrength, value), wind.Bearing);
            var hits = options.Bind(Solo, () => deck.Hull.PracticeHits, deck.SetPracticeHits, 0);

            string surveyKey = DeckSession.SurveyKey.ToString();
            options.rows.Add(new Row(Kind.Menu, "Scene:") {
                Editable = () => deck.IsSolo,
                Menu = new[] {
                    new Item("Game", DeveloperScene.Game),
                    new Item("Island View", DeveloperScene.IslandView, true),
                    new Item("Fleet Dock", DeveloperScene.FleetDock),
                    new Item("Open Ocean", DeveloperScene.OpenOcean),
                    new Item("Gunnery Range", DeveloperScene.GunneryRange, true),
                    new Item("Boarding Drill", DeveloperScene.BoardingDrill),
                    new Item("Duel", DeveloperScene.Duel),
                    new Item("Combat Moves", DeveloperScene.CombatMoves)
                },
                Current = () => deck.CurrentScene,
                Shortcut = scene => deck.SurveyShortcutTarget == scene ? surveyKey : null,
                Available = deck.CanVisit,
                Select = deck.VisitScene
            });
            options.Separator();
            options.Slider("Wind Power:", power, value => value,
                t => Mathf.Round(t*100)/100, value => $"{value*100:F0}%");
            options.Slider("Wind Direction:", bearing, value => value/359,
                t => Mathf.Round(t*359), value => $"{Mathf.RoundToInt(value)%360:000}°",
                angle: () => bearing.Read() - deck.SailingSnapshot.Heading);

            options.Separator();
            // Both controls edit the same setting. Zero uses the normal
            // uncheck path, including the dry hull and wreck-camera recovery.
            options.Checkbox("Damage:", "Simulate Ship Damage", hits, value => value > 0, on => on ? 1 : 0);
            const int max = HullDamage.MaxPracticeHits;
            options.Slider("", hits, value => (value-1f)/(max-1),
                t => 1 + Mathf.RoundToInt(t*(max-1)), value => $"{value}/{max}",
                visible: () => Solo() && hits.Read() > 0);

            var m = deck.Melee;
            var defaults = new MeleeEffects();
            options.Separator();
            options.Check("Cannon Guide", () => deck.DebugShotGuide, on => deck.DebugShotGuide = on,
                false, group: "Combat:");
            options.Check("Hitstop", () => m.Hitstop, on => m.Hitstop = on, defaults.Hitstop);
            options.Check("Knockback", () => Solo() ? m.Knockback : deck.ServerKnockback,
                on => m.Knockback = on, defaults.Knockback, editable: Solo);
            options.Check("Directional Reactions", () => m.Reactions, on => m.Reactions = on, defaults.Reactions);
            options.Check("Block and Parry Sparks", () => m.Sparks, on => m.Sparks = on, defaults.Sparks);

            options.Separator();
            options.Check("Flesh Hit", () => m.Flesh, on => m.Flesh = on, defaults.Flesh, group: "Sound:");
            options.Check("Blade Clash", () => m.Blade, on => m.Blade = on, defaults.Blade);
            options.Check("Miss", () => m.Miss, on => m.Miss = on, defaults.Miss);

            options.Separator();
            options.Check(FormattableString.Invariant($"Input Buffer ({MeleeEffects.BufferSeconds:0.##} s)"),
                () => m.Buffer, on => m.Buffer = on, defaults.Buffer, group: "Performance:");
            options.Check("Show FPS", () => deck.ShowFps, on => deck.ShowFps = on, false);
            return options;
        }

        internal enum Kind { Separator, Checkbox, Slider, Menu }

        internal readonly struct Item
        {
            internal readonly string Name;
            internal readonly DeveloperScene Scene;
            internal readonly bool Divider;

            internal Item(string name, DeveloperScene scene, bool divider = false)
            {
                Name = name;
                Scene = scene;
                Divider = divider;
            }
        }

        internal sealed class Row
        {
            internal readonly Kind Type;
            internal readonly string Label;
            internal readonly Func<bool> Visible;
            internal string Group;
            internal Func<bool> Editable, Checked;
            internal Action Toggle;
            internal Func<float> Position, Angle;
            internal Action<float> Slide;
            internal Func<string> Display;
            internal Item[] Menu;
            internal Func<DeveloperScene> Current;
            internal Func<DeveloperScene,string> Shortcut;
            internal Func<DeveloperScene,bool> Available;
            internal Action<DeveloperScene> Select;

            internal Row(Kind type, string label, Func<bool> visible = null)
            {
                Type = type;
                Label = label;
                Visible = visible;
            }
        }

        internal sealed class Setting<T>
        {
            internal readonly Func<bool> Editable;
            internal readonly Func<T> Read;
            readonly Action<T> write;
            readonly T initial;

            internal Setting(Func<bool> editable, Func<T> read, Action<T> write, T initial)
            {
                Editable = editable;
                Read = read;
                this.write = write;
                this.initial = initial;
            }

            internal void Set(T value)
            {
                if (Editable() && !EqualityComparer<T>.Default.Equals(Read(), value)) write(value);
            }

            internal void Reset() => Set(initial);
        }

        readonly List<Row> rows = new();
        internal IReadOnlyList<Row> Rows => rows;
        Action reset;

        // Register once per setting, independent of the number of controls,
        // their visibility, or the current scroll position.
        internal Setting<T> Bind<T>(Func<bool> editable, Func<T> read, Action<T> write, T initial)
        {
            var setting = new Setting<T>(editable, read, write, initial);
            reset += setting.Reset;
            return setting;
        }

        internal void Reset() => reset?.Invoke();

        internal void Separator() => rows.Add(new Row(Kind.Separator, ""));

        void Check(string label, Func<bool> read, Action<bool> write, bool initial,
            string group = null, Func<bool> editable = null)
        {
            var setting = Bind(editable ?? (() => true), read, write, initial);
            Checkbox(group, label, setting, on => on, on => on);
        }

        void Checkbox<T>(string group, string label, Setting<T> setting, Func<T,bool> check, Func<bool,T> value)
        {
            rows.Add(new Row(Kind.Checkbox, label) {
                Group = group,
                Editable = setting.Editable,
                Checked = () => check(setting.Read()),
                Toggle = () => setting.Set(value(!check(setting.Read())))
            });
        }

        internal void Slider<T>(string label, Setting<T> setting, Func<T,float> position,
            Func<float,T> value, Func<T,string> display, Func<bool> visible = null, Func<float> angle = null)
        {
            rows.Add(new Row(Kind.Slider, label, visible) {
                Editable = setting.Editable,
                Position = () => Mathf.Clamp01(position(setting.Read())),
                Slide = t => setting.Set(value(Mathf.Clamp01(t))),
                Display = () => display(setting.Read()),
                Angle = angle
            });
        }
    }
}
