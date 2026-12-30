using UnityEngine;

namespace PirateGame
{
    // Direction is the direction air travels in sea coordinates (+Z = 0°).
    // A single active voyage owns the field sampled by guns, hulls and water.
    // Apply the requested drive at once. Waves take time to build or settle.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Reset on voyage start and exit.
    internal readonly struct SeaWind
    {
        internal readonly float Strength, Bearing, Roughness;
        internal readonly float Swell, Chop;
        internal readonly Vector2 Direction;

        internal SeaWind(float strength, float bearing, float roughness)
        {
            Strength = Mathf.Clamp01(strength);
            Bearing = Mathf.Repeat(bearing, 360);
            Direction = Shipwright.PatrolBrig.Forward(Bearing);
            Roughness = Mathf.Clamp01(roughness);
            // All sea queries in this weather share the same two gains.
            float low=Mathf.Min(1,2*Roughness), high=Mathf.Max(0,2*Roughness-1);
            Swell=.095f+.905f*low+.48f*high;
            Chop=.042f+.958f*low*low+.65f*high;
        }

        internal static readonly SeaWind Default = new(.5f, 90, .5f);
        internal static SeaWind Current { get; private set; } = Default;
        internal Vector3 Snapshot => new(Strength, Bearing, Roughness);
        internal static void Apply(Vector3 sample) => Current = new SeaWind(sample.x, sample.y, sample.z);
        internal static void Step(float seconds)
        {
            var wind = Current;
            if (wind.Roughness != wind.Strength)
                Current = new SeaWind(wind.Strength, wind.Bearing,
                    Mathf.MoveTowards(wind.Roughness, wind.Strength, seconds * .2f));
        }

        internal float Drive(float heading)
        {
            float alignment = Along(heading);
            return 1 + Strength * alignment * (alignment > 0 ? .15f : .20f);
        }
        internal Vector3 Velocity => new Vector3(Direction.x, 0, Direction.y) * (21 * Strength);

        internal float Along(float heading) => Vector2.Dot(Direction, Shipwright.PatrolBrig.Forward(heading));

        // The original spectrum is the midpoint. Residual swell survives a
        // lull. Shorter chop and whitecaps have a steeper onset than swell.
        float Low => Mathf.Min(1, 2 * Roughness);
        float High => Mathf.Max(0, 2 * Roughness - 1);
        internal float Texture => .15f + .85f * Low + .34f * High;
        internal Vector4 Surface => new(Swell, Chop, Texture, Roughness);
        internal Vector4 Air => new(Direction.x, Direction.y, High, Low * Low);

    }

    public sealed partial class DeckSession
    {
        public float WindStrength => SeaWind.Current.Strength;
        public float WindBearing => SeaWind.Current.Bearing;
        public float WaterRoughness => SeaWind.Current.Roughness;

        /// <summary>Set strength (0–1) and direction of travel (degrees clockwise
        /// from +Z) for this voyage. Only solo or server code can change wind.</summary>
        public bool SetWind(float strength, float bearingDegrees)
        {
            if (!(solo && Playing) && !(network && network.IsServer)) return false;
            if (DuelMode || !float.IsFinite(strength) || !float.IsFinite(bearingDegrees)) return false;
            SeaWind.Apply(new Vector3(strength, bearingDegrees, WaterRoughness));
            return true;
        }
    }
}
