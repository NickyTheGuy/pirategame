using UnityEngine;

namespace PirateGame.Gunnery
{
    internal interface IShotTarget
    {
        bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact contact);
    }

    internal interface ILiveShotTarget : IShotTarget
    {
        void BreakStores(Vector3 a, Vector3 b, float start, float end);
    }

    // Shared ballistics for the offline world and the dedicated server. All lengths in metres, angles in degrees.
    public sealed class GunCycle
    {
        public const float Reload = 12f, Speed = 70, Gravity = 9.81f, Sea = Ocean.Level;
        internal const float SwivelSpeed = 60, LongSpeed = 90, CarronadeSpeed = 50;
        public const float MinElevation = -12, MaxElevation = 34; // Topsails at the practice moorings.
        internal const float MaxTraverse = 27, TraverseRate = 22, ElevationRate = 12; // degrees, degrees/s
        public const float SpreadDegrees = 1.1f; // Half-angle of the smoothbore shot cone.
        public float Traverse, Elevation = 5, Remaining;
        public Vector3 Position, Velocity;
        // Keep the fired gun's reference speed through refits, skips and underwater travel.
        float muzzleSpeed;
        internal float NormalPower => Mathf.Clamp01(-Vector3.Dot(Velocity, Contact.Normal) / muzzleSpeed);
        public bool Flying;
        public bool Ready => !Flying && Remaining <= 0;
        public void Aim(Vector2 input, float dt)
        {
            Traverse = Mathf.Clamp(Traverse + input.x * dt * TraverseRate, -MaxTraverse, MaxTraverse);
            Elevation = Mathf.Clamp(Elevation + input.y * dt * ElevationRate, MinElevation, MaxElevation);
        }

        public bool Fire(Vector3 muzzle, Quaternion bore, Vector2 dispersion, float speed = Speed)
        {
            if (!Ready) return false;
            Position = muzzle;
            age = 0;
            waterAt = double.PositiveInfinity;
            skip = double.PositiveInfinity;
            touch = default;
            LaunchTime = null;
            Contact = default;
            // Sample once per shot in the plane normal to the bore. Keep muzzle speed constant.
            var offset = Vector2.ClampMagnitude(dispersion, 1) * Mathf.Tan(SpreadDegrees * Mathf.Deg2Rad);
            muzzleSpeed = speed;
            Velocity = bore * new Vector3(offset.x, offset.y, 1).normalized * speed;
            Flying = true;
            Remaining = Reload;
            return true;
        }

        public enum Impact { None, Water, Wood, Canvas, Spar, Character }
        internal float? LaunchTime;
        internal PatrolRange.Contact Contact;
        internal float FlightSeconds => (float)age;
        internal Vector3 Sample(float t) => At(t);
        const double Drag = .055; // inverse seconds
        Vector3 launch, initial;
        internal const float WaterCarry = 4; // metres along the entry direction, for either crew
        const float ExitFraction = .5f;
        double waterAt = double.PositiveInfinity, waterDuration;
        Vector3 entry, entryVelocity;

        // Over this short submerged leg, follow the entry tangent with constant deceleration.
        // Speed falls to half by the end, reducing the normal speed used for penetration.
        internal static double WaterTransit(float speed) =>
            2 * WaterCarry / ((1 + ExitFraction) * System.Math.Max(.01, speed));

        void EnterWater(double seconds)
        {
            entry = At(seconds);
            entryVelocity = SpeedAt(seconds);
            waterAt = seconds;
            waterDuration = WaterTransit(entryVelocity.magnitude);
        }
        double age, skip = double.PositiveInfinity;
        Vector3 touch, outgoing;
        internal bool Skipped => !double.IsPositiveInfinity(skip);
        // First-pass tuning for round shot. Speeds in m/s, incidence above the wave tangent.
        const float MinSkimSpeed = 20, MaxSkimAngle = 8, TangentRetention = .76f, Restitution = .68f;

        // Closed form for linear drag and gravity, evaluated from launch to avoid tick drift.
        static double Motion(double seconds) => (1 - System.Math.Exp(-Drag * seconds)) / Drag;
        internal static float Travel(double seconds) => (float)Motion(seconds);
        internal static float Travel(double seconds,out float drop)
        {
            // Both components depend on the same drag integral. Keep it at
            // double precision until after the small difference for gravity.
            double motion=Motion(seconds);
            drop=(float)(Gravity*(seconds-motion)/Drag);
            return (float)motion;
        }
        internal static float Duration(float distance, float speed) =>
            (float)(-System.Math.Log(1 - distance * Drag / speed) / Drag);
        internal static float Drop(double seconds) =>
            (float)(Gravity * (seconds - Motion(seconds)) / Drag);

        // Keep both arcs so the debug guide can sample either side of the contact.
        Vector3 At(double seconds)
        {
            if (seconds >= waterAt)
            {
                double elapsed = seconds - waterAt;
                return entry + entryVelocity * (float)(elapsed * (1 - .5 * (1 - ExitFraction) * elapsed / waterDuration));
            }
            bool second = seconds >= skip;
            double t = second ? seconds - skip : seconds;
            float travel=Travel(t,out float drop);
            return (second ? touch : launch) + (second ? outgoing : initial) * travel - Vector3.up * drop;
        }

        Vector3 SpeedAt(double seconds)
        {
            if (seconds >= waterAt)
                return entryVelocity * (float)(1 - (1 - ExitFraction) * (seconds - waterAt) / waterDuration);
            bool second = seconds >= skip;
            double t = second ? seconds - skip : seconds;
            return (second ? outgoing : initial) * (float)System.Math.Exp(-Drag * t) - Vector3.up * (Gravity * Travel(t));
        }

        bool TrySkip(double seconds)
        {
            if (Skipped || seconds <= 0) return false;
            var point = At(seconds);
            float vertical = 0;
            var normal = LaunchTime.HasValue
                ? Ocean.Normal(point, LaunchTime.Value + (float)seconds, out vertical) : Vector3.up;
            var water = Vector3.up * vertical;
            var incoming = SpeedAt(seconds) - water;
            float inward = -Vector3.Dot(incoming, normal);
            float speed = incoming.magnitude;
            if (speed < MinSkimSpeed || inward <= 0 ||
                inward > speed * Mathf.Sin(MaxSkimAngle * Mathf.Deg2Rad)) return false;
            // The ball loses forward speed and leaves along the local wave face.
            // A small fraction of tangential motion lifts even a near-tangent shot.
            var tangent = incoming + normal * inward;
            outgoing = water + tangent * TangentRetention + normal * Mathf.Max(inward * Restitution, speed * .075f);
            skip = seconds;
            touch = point;
            return true;
        }

        float Rise(Vector3 p, double seconds) => LaunchTime.HasValue
            ? Ocean.RiseAbove(p, LaunchTime.Value + (float)seconds, p.y-Sea) : 0;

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
            state.SkipPoint = touch;
            state.SkipTime = Skipped ? (LaunchTime ?? 0) + (float)skip : 0;
        }

        public Impact Step(float dt) => Step(dt, null);

        internal Impact Step(float dt, IShotTarget range) => Advance(dt, range, null);
        internal Impact StepLive(float dt, ILiveShotTarget target, bool holdLoad=false) => Advance(dt, target, target, holdLoad);

        Impact Advance(float dt, IShotTarget range, ILiveShotTarget live, bool holdLoad=false)
        {
            // Repeated 20 ms float subtractions can leave a few microseconds
            // at tick 400 and delay the next shot by an entire physics step.
            if(!holdLoad) Remaining -= dt;
            if (Remaining < .00001f) Remaining = 0;
            if (!Flying) return Impact.None;
            if (age == 0) { launch = Position; initial = Velocity; }
            double end = age + dt;
            float clock = LaunchTime ?? 0;
            var a = At(age);
            double nearWaterStep = .12 / System.Math.Max(30, initial.magnitude);
            float ceiling = LaunchTime.HasValue ? Ocean.Ceiling : Sea;
            for (double lo = age; lo < end;)
            {
                // At muzzle speed sample about every 12 cm near the water,
                // so a narrow crest cannot slip between ordinary physics ticks.
                double hi = System.Math.Min(end, lo + (a.y < Sea + 4 ? nearWaterStep : .02));
                bool submerged = lo >= waterAt;
                if (submerged) hi = System.Math.Min(hi, waterAt + waterDuration);
                var p = At(hi);
                bool enters = !submerged && p.y <= ceiling && p.y <= Sea + Rise(p, hi);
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
                // Only the bisection can change the end of this segment.
                var b = enters ? At(hi) : p;
                float startTime = clock + (float)lo, endTime = clock + (float)hi;
                bool stopped = range != null && range.Sweep(a, b, startTime, endTime, out Contact);
                // Only a fired ball clears cover. Clip the centre of the ball to its
                // first solid hit, leaving its trajectory and terminal damage intact.
                if (live != null)
                {
                    if (stopped)
                    {
                        b = Vector3.Lerp(a,b,Mathf.InverseLerp(startTime,endTime,Contact.Time));
                        endTime = Contact.Time;
                    }
                    live.BreakStores(a,b,startTime,endTime);
                }
                if (stopped)
                {
                    Finish(Contact.Time - clock, Contact.Kind);
                    Position = Contact.Point;
                    return Contact.Kind;
                }
                // Spend the rest of this tick on the rebound, including a possible
                // hull strike. Only the terminal contact may apply damage.
                if (enters)
                {
                    if (a.y <= Sea + Rise(a, lo) || !TrySkip(hi))
                        EnterWater(hi);
                }
                // A miss has one splash at first contact, never a second impact below the surface.
                if (submerged && hi >= waterAt + waterDuration) return Finish(waterAt, Impact.Water);
                a = enters ? At(hi) : b;
                lo = hi;
            }
            return Finish(end, Impact.None);
        }
    }
}
