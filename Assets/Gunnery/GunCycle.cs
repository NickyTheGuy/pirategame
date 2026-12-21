using UnityEngine;

namespace PirateGame.Gunnery
{
    // Shared ballistics for the offline world and the dedicated server. All lengths in metres, angles in degrees.
    public sealed class GunCycle
    {
        public const float Reload = 3.2f, Speed = 29, Gravity = 9.81f, Sea = -1.4f;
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
            // Sample once per shot in the plane normal to the bore. Keep muzzle speed constant.
            var offset = Vector2.ClampMagnitude(dispersion, 1) * Mathf.Tan(SpreadDegrees * Mathf.Deg2Rad);
            Velocity = bore * new Vector3(offset.x, offset.y, 1).normalized * Speed;
            Flying = true;
            Remaining = Reload;
            return true;
        }

        public enum Impact { None, Water, Wood }
        public Impact Step(float dt)
        {
            Remaining = Mathf.Max(0, Remaining - dt);
            if (!Flying) return Impact.None;
            // Resolve the first crossing along the parabola even on a long frame.
            float vy = Velocity.y;
            float waterTime = (vy + Mathf.Sqrt(vy*vy + 2*Gravity*Mathf.Max(0,Position.y-Sea))) / Gravity;
            float boardTime = Mathf.Abs(Velocity.x) > .001f ? (Target.x-Position.x)/Velocity.x : -1;
            Vector3 At(float t) => Position + Velocity*t + Vector3.down*(.5f*Gravity*t*t);
            if (boardTime > 0 && boardTime <= Mathf.Min(dt,waterTime))
            {
                var cross = At(boardTime);
                if (Mathf.Abs(cross.z-Target.z) <= 1.65f && Mathf.Abs(cross.y) <= 1.35f)
                {
                    Flying = false;
                    Position = cross;
                    Velocity += Vector3.down * Gravity * boardTime;
                    return Impact.Wood;
                }
            }
            float step = Mathf.Min(dt,waterTime);
            Position = At(step);
            Velocity += Vector3.down * Gravity * step;
            if (dt < waterTime) return Impact.None;
            Position.y = Sea;
            Flying = false;
            return Impact.Water;
        }
    }
}
