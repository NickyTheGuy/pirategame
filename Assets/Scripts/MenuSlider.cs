using System;
using UnityEngine;

namespace PirateGame
{
    // A range is expressed in the units the player reads. Discrete controls
    // can supply an ordered list of stops, including an unlimited last stop.
    internal sealed class MenuSlider
    {
        internal enum Unit { Percent, Degrees, Frames }
        readonly Func<int> read;
        readonly Action<int> write;
        readonly int min, max;
        readonly int[] stops;
        readonly Unit unit;
        internal int Value => read();
        internal float Position => stops == null ? Mathf.InverseLerp(min, max, Value)
            : Array.IndexOf(stops, Value) / (stops.Length - 1f);
        internal Vector4 State => new(Position, Position, Value, (int)unit);

        internal MenuSlider(Func<int> read, Action<int> write, int min = 0, int max = 100,
            Unit unit = Unit.Percent, int[] stops = null)
        {
            this.read = read;
            this.write = write;
            this.min = min;
            this.max = max;
            this.unit = unit;
            this.stops = stops;
        }

        internal bool Move(float fraction)
        {
            int value = stops == null ? Mathf.RoundToInt(Mathf.Lerp(min, max, fraction))
                : stops[Mathf.RoundToInt(Mathf.Clamp01(fraction) * (stops.Length - 1))];
            if (value == Value) return false;
            write(value);
            return true;
        }
    }
}
