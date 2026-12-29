using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    // All positions are in metres in the hull's own frame. The Jackal's
    // origin is the mast, a metre forward of midships. Its ends rake inward.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Only the fixed Jackal waterline is static.
    internal readonly struct HullWaterline
    {
        internal readonly float Length, Beam, Middle, Level;
        internal readonly PirateHull Fitted;
        internal readonly bool PlayerDeck;
        internal float Foredeck => Fitted?.tier >= 8 ? Fitted.QuarterHeight : 0;
        internal float Rail(float z) => Fitted?.HalfWidth(z, Foredeck) ?? DeckLayout.WidthAt(z);
        internal float Entrance => Middle + .416f * Length;
        internal float Shoulder => .185f * Beam;

        // Preserve the first three seconds of flooding and the existing
        // collision window. Once the deck is lost the tall rigs need room
        // to clear the troughs before the wreck goes out of view.
        internal float Plunge(float sink, float depth)
        {
            float drop = depth * sink * sink;
            if (sink <= 1f/3) return drop;
            // The highest yards and flags extend just over one hull length.
            // Allow for freeboard, waves and the lag in the crew ship's heave.
            float extra = Mathf.Max(0, 1.16f * Length + 6 - depth);
            return drop + extra * Mathf.SmoothStep(0, 1, (3 * sink - 1) * .5f);
        }

        HullWaterline(float length, float beam, float level, float middle = 0,
            bool player = false, PirateHull fitted = null)
        {
            Fitted = fitted;
            PlayerDeck = player;
            Length = length;
            Beam = beam;
            Middle = middle;
            Level = level;
        }

        static readonly HullWaterline Jackal = JackalLine();
        static HullWaterline JackalLine()
        {
            float stern = HoldWater.StationAt(DeckLayout.Stern, Ocean.Level, out _);
            float bow = HoldWater.StationAt(DeckLayout.Bow, Ocean.Level, out _);
            return new HullWaterline(bow - stern, 5.7f, Ocean.Level, (stern + bow) * .5f, true);
        }

        internal static HullWaterline Player(PirateHull hull, float offset = 0) =>
            hull == null ? Jackal : new HullWaterline(hull.length, hull.beam, Ocean.Level - offset, 0, true, hull);

        internal static HullWaterline Patrol(in PatrolBrig ship)
        {
            var plan = ship.Plan;
            if (plan != null) return new HullWaterline(plan.length, plan.beam, plan.water);
            return ship.HullIndex switch
            {
                0 => new HullWaterline(21, 6.16f, Ocean.Level + .12f),
                1 => new HullWaterline(26, 7.76f, Ocean.Level - .04f),
                _ => new HullWaterline(30, 8.573f, Ocean.Level - .28f)
            };
        }

        internal Vector3 Bow(Pose pose, int side) =>
            pose.position + pose.rotation * new Vector3(Shoulder * side, Level, Entrance);

        // Two-point Gauss quadrature across each transverse section. Integrate
        // elevation and moments over the waterplane, not the two extremities.
        internal Vector3 Support(Vector3 origin, Quaternion yaw, float seconds)
        {
            const int count = 9;
            float area = 0, first = 0, second = 0, transverse = 0;
            float force = 0, pitch = 0, roll = 0;
            var along = yaw * Vector3.forward;
            var across = yaw * Vector3.right;
            for (int i = 0; i < count; ++i)
            {
                float z = Middle + Length * ((i + .5f) / count - .5f);
                float width = Fitted?.HalfWidth(z) ?? (HoldWater.Inside(z, Level) + .105f);
                float x = width * .57735027f;
                var p = origin + along * z;
                float port = Ocean.Rise(p - across * x, seconds);
                float starboard = Ocean.Rise(p + across * x, seconds);
                float lift = .5f * width * (port + starboard);
                area += width;
                first += width * z;
                second += width * z * z;
                transverse += width * x * x;
                force += lift;
                pitch += lift * z;
                roll += .5f * width * x * (starboard - port);
            }
            // Resolve the pitch around the centre of flotation, then transfer
            // its vertical offset back to the deck origin used by the crew.
            float centre = first / area;
            float slope = (pitch - centre * force) / (second - centre * first);
            return new Vector3(force / area - centre * slope,
                -Mathf.Atan(slope) * Mathf.Rad2Deg, Mathf.Atan(roll / transverse) * Mathf.Rad2Deg);
        }
    }
}
