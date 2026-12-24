using UnityEngine;

namespace PirateGame.Gunnery
{
    internal interface IShotTarget
    {
        bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact contact);
    }

    // Shared ballistics for the offline world and the dedicated server. All lengths in metres, angles in degrees.
    public sealed class GunCycle
    {
        public const float Reload = 3.2f, Speed = 29, Gravity = 9.81f, Sea = Ocean.Level;
        public const float MaxElevation = 34; // Topsails at the practice moorings.
        internal const float MaxTraverse = 27, TraverseRate = 22, ElevationRate = 12; // degrees, degrees/s
        public const float SpreadDegrees = 1.1f; // Half-angle of the smoothbore shot cone.
        public float Traverse, Elevation = 5, Remaining;
        public Vector3 Position, Velocity;
        internal float NormalPower => Mathf.Clamp01(-Vector3.Dot(Velocity, Contact.Normal) / Speed);
        public bool Flying;
        public bool Ready => !Flying && Remaining <= 0;
        public void Aim(Vector2 input, float dt)
        {
            Traverse = Mathf.Clamp(Traverse + input.x * dt * TraverseRate, -MaxTraverse, MaxTraverse);
            Elevation = Mathf.Clamp(Elevation + input.y * dt * ElevationRate, 0, MaxElevation);
        }

        public bool Fire(Vector3 muzzle, Quaternion bore, Vector2 dispersion)
        {
            if (!Ready) return false;
            Position = muzzle;
            age = 0;
            waterAt = double.PositiveInfinity;
            LaunchTime = null;
            Contact = default;
            // Sample once per shot in the plane normal to the bore. Keep muzzle speed constant.
            var offset = Vector2.ClampMagnitude(dispersion, 1) * Mathf.Tan(SpreadDegrees * Mathf.Deg2Rad);
            Velocity = bore * new Vector3(offset.x, offset.y, 1).normalized * Speed;
            Flying = true;
            Remaining = Reload;
            return true;
        }

        public enum Impact { None, Water, Wood, Canvas, Spar }
        internal float? LaunchTime;
        internal PatrolRange.Contact Contact;
        internal float FlightSeconds => (float)age;
        internal Vector3 Sample(float t) => At(t);
        const double Drag = .055; // inverse seconds
        Vector3 launch, initial;
        double age;
        internal const float WaterCarry = 4; // metres along the entry direction, for either crew
        const float ExitFraction = .5f;
        double waterAt = double.PositiveInfinity, waterDuration;
        Vector3 entry, entryVelocity;

        // Over this short submerged leg, follow the entry tangent with constant deceleration.
        // Speed falls to half by the end, reducing the normal speed used for penetration.
        void EnterWater(double seconds)
        {
            entry = At(seconds);
            entryVelocity = SpeedAt(seconds);
            waterAt = seconds;
            waterDuration = 2 * WaterCarry / ((1 + ExitFraction) * System.Math.Max(.01, entryVelocity.magnitude));
        }

        // Closed form for linear drag and gravity, evaluated from launch to avoid tick drift.
        internal static float Travel(double seconds) => (float)((1 - System.Math.Exp(-Drag * seconds)) / Drag);
        internal static float Duration(float distance, float speed) =>
            (float)(-System.Math.Log(1 - distance * Drag / speed) / Drag);
        internal static float Drop(double seconds) =>
            (float)(Gravity * (seconds - (1 - System.Math.Exp(-Drag * seconds)) / Drag) / Drag);
        Vector3 At(double seconds)
        {
            if (seconds < waterAt) return launch + initial * Travel(seconds) - Vector3.up * Drop(seconds);
            double t = seconds - waterAt;
            return entry + entryVelocity * (float)(t * (1 - .5 * (1 - ExitFraction) * t / waterDuration));
        }

        Vector3 SpeedAt(double seconds) => seconds < waterAt
            ? initial * (float)System.Math.Exp(-Drag * seconds) - Vector3.up * (Gravity * Travel(seconds))
            : entryVelocity * (float)(1 - (1 - ExitFraction) * (seconds - waterAt) / waterDuration);
        float Rise(Vector3 p, double seconds) => LaunchTime.HasValue
            ? Ocean.Rise(p, LaunchTime.Value + (float)seconds) : 0;

        Impact Finish(double seconds, Impact result)
        {
            Position = At(seconds);
            Velocity = SpeedAt(seconds);
            Flying = result == Impact.None;
            age = seconds;
            return result;
        }

        internal void CopyMotion(ref GunBattery.State state)
        {
            state.Remaining = Remaining;
            state.Flying = Flying;
            state.Position = Position;
            state.Velocity = Velocity;
        }

        public Impact Step(float dt) => Step(dt, null);

        internal Impact Step(float dt, IShotTarget range)
        {
            Remaining = Mathf.Max(0, Remaining - dt);
            if (!Flying) return Impact.None;
            if (age == 0) { launch = Position; initial = Velocity; }
            double end = age + dt;
            float clock = LaunchTime ?? 0;
            for (double lo = age; lo < end;)
            {
                double hi = System.Math.Min(end, lo + .02);
                bool submerged = lo >= waterAt;
                if (submerged) hi = System.Math.Min(hi, waterAt + waterDuration);
                var p = At(hi);
                bool enters = !submerged && p.y <= Sea + Rise(p, hi);
                if (enters)
                {
                    double left = lo;
                    for (int j = 0; j < 14; j++)
                    {
                        double mid = (left + hi) * .5;
                        p = At(mid);
                        if (p.y <= Sea + Rise(p, mid)) hi = mid;
                        else left = mid;
                    }
                }
                // Sweep up to entry first, then continue on the slower leg across ticks.
                if (range != null && range.Sweep(At(lo), At(hi), clock + (float)lo, clock + (float)hi, out Contact))
                {
                    Finish(Contact.Time - clock, Contact.Kind);
                    Position = Contact.Point;
                    return Contact.Kind;
                }
                if (enters) EnterWater(hi);
                // A miss has one splash at first contact, never a second impact below the surface.
                if (submerged && hi >= waterAt + waterDuration) return Finish(waterAt, Impact.Water);
                lo = hi;
            }
            return Finish(end, Impact.None);
        }
    }
}
