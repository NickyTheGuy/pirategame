using UnityEngine;

namespace PirateGame.Gunnery
{
    // Shared ballistics for the offline world and the dedicated server. All lengths in metres, angles in degrees.
    public sealed class GunCycle
    {
        public const float Reload = 3.2f, Speed = 29, Gravity = 9.81f, Sea = Ocean.Level;
        public const float SpreadDegrees = 1.1f; // Half-angle of the smoothbore shot cone.
        public readonly Vector3 Target;
        public GunCycle(Vector3 target) => Target = target;
        public float Traverse, Elevation = 5, Remaining;
        public Vector3 Position, Velocity;
        public bool Flying;
        public bool Ready => !Flying && Remaining <= 0;
        public void Aim(Vector2 input, float dt)
        {
            Traverse = Mathf.Clamp(Traverse + input.x * dt * 22, -27, 27);
            Elevation = Mathf.Clamp(Elevation + input.y * dt * 12, 0, 22);
        }

        public bool Fire(Vector3 muzzle, Quaternion bore, Vector2 dispersion)
        {
            if (!Ready) return false;
            Position = muzzle;
            age = 0;
            LaunchTime = null;
            BoardHeight = 0;
            // Sample once per shot in the plane normal to the bore. Keep muzzle speed constant.
            var offset = Vector2.ClampMagnitude(dispersion, 1) * Mathf.Tan(SpreadDegrees * Mathf.Deg2Rad);
            Velocity = bore * new Vector3(offset.x, offset.y, 1).normalized * Speed;
            Flying = true;
            Remaining = Reload;
            return true;
        }

        public enum Impact { None, Water, Wood }
        internal float? LaunchTime;
        internal float BoardHeight;
        const double Drag = .055; // inverse seconds
        Vector3 launch, initial;
        double age;

        // Closed form for linear drag and gravity, evaluated from launch to avoid tick drift.
        internal static float Travel(double seconds) => (float)((1 - System.Math.Exp(-Drag * seconds)) / Drag);
        internal static float Duration(float distance, float speed) =>
            (float)(-System.Math.Log(1 - distance * Drag / speed) / Drag);
        internal static float Drop(double seconds) =>
            (float)(Gravity * (seconds - (1 - System.Math.Exp(-Drag * seconds)) / Drag) / Drag);
        Vector3 At(double seconds) => launch + initial * Travel(seconds) - Vector3.up * Drop(seconds);
        float Rise(Vector3 p, double seconds) => LaunchTime.HasValue
            ? Ocean.Rise(p, LaunchTime.Value + (float)seconds) : 0;

        Impact Finish(double seconds, Impact result)
        {
            Position = At(seconds);
            Velocity = initial * (float)System.Math.Exp(-Drag * seconds) - Vector3.up * (Gravity * Travel(seconds));
            Flying = result == Impact.None;
            age = seconds;
            return result;
        }

        public Impact Step(float dt)
        {
            Remaining = Mathf.Max(0, Remaining - dt);
            if (!Flying) return Impact.None;
            if (age == 0) { launch = Position; initial = Velocity; }
            double end = age + dt;
            // Resolve either moored practice board, even after changing broadsides.
            double hit = double.PositiveInfinity;
            if (Mathf.Abs(initial.x) > .001f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var board = Target;
                    board.x = side * Mathf.Abs(board.x);
                    float distance = board.x - launch.x;
                    if (distance / initial.x <= 0 || distance / initial.x > Travel(end)) continue;
                    double time = System.Math.Min(end, Duration(distance, initial.x));
                    if (time <= age || time > hit) continue;
                    var p = At(time);
                    float lift = Rise(board, time);
                    if (Mathf.Abs(p.z-board.z) > 1.65f || Mathf.Abs(p.y-lift) > 1.35f) continue;
                    hit = time;
                    BoardHeight = lift;
                }
            }
            // Short brackets also catch a crest on long simulation steps.
            end = System.Math.Min(end, hit);
            for (double lo = age; lo < end;)
            {
                double hi = System.Math.Min(end, lo + .02);
                var p = At(hi);
                if (p.y <= Sea + Rise(p, hi))
                {
                    for (int j = 0; j < 14; j++)
                    {
                        double mid = (lo + hi) * .5;
                        p = At(mid);
                        if (p.y <= Sea + Rise(p, mid)) hi = mid;
                        else lo = mid;
                    }
                    return Finish(hi, Impact.Water);
                }
                lo = hi;
            }
            return Finish(end, hit <= end ? Impact.Wood : Impact.None);
        }
    }
}
