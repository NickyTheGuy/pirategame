using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal static class CrewAim
    {
        const float MaxRange = 80;
        // Start amidships, then search the near face of the hull out to both ends.
        static readonly int[] Sections = { 3, 2, 4, 1, 5, 6, 0, 7 };
        static readonly Vector2[] ClothPoints = { new(.35f,.44f), new(.7f,.68f), new(.22f,.84f) };

        internal struct Solution
        {
            internal Vector2 Angles;
            internal float Cost;
            internal bool Canvas;
        }

        // A short look ahead lets a walking gunner choose the broadside that will
        // still bear on arrival. Only a manned gun needs precise mesh queries.
        internal static bool Find(GunBattery battery, PatrolRange range, Ocean.Frame sea, int gun,
            float delay, out Solution best, GunCycle forecast = null, PatrolRange.Preview trial = null)
        {
            best = new Solution { Cost = float.MaxValue };
            var pivot = battery.Centre(gun);
            var rotation = Quaternion.Euler(0, sea.Spin.y * Mathf.Rad2Deg * delay, 0) * sea.Rotation;
            var origin = sea.Origin + sea.Velocity * delay + rotation * pivot;
            var inverse = Quaternion.Inverse(rotation);
            float start = sea.Time + delay;
            int side = battery.Facing(gun);
            float speed = battery.Speed(gun);
            float reach = battery.Guns.Length==4 ? MaxRange : Mathf.Min(160,speed*speed/12);
            // All candidates in this search see the same immutable watch and sea.
            if (forecast != null) trial ??= range.PreviewShot();
            ref var state = ref battery.Guns[gun];
            for (int i = 0; i < range.Brigs.Length; i++)
            {
                // Don't let an automatic long gun start a chase while sightseeing.
                // An alerted patrol and manual gunnery retain their usual rules.
                if(range.Inspecting && !range.Engaged && !range.Moored(i))continue;
                ref var brig = ref range.Brigs[i];
                var delta = brig.Centre(start) - origin;
                float distance = delta.magnitude;
                if (distance > reach || !brig.Afloat(start)) continue;
                var local = inverse * delta;
                if (side * local.x <= 0 || Mathf.Abs(local.z) > distance * .85f + 10) continue;

                float flight = distance / speed;
                var track = brig.Plan!=null ? trial : null;
                var pose = brig.At(start + flight);
                var observer = Quaternion.Inverse(pose.rotation) * (origin - pose.position);
                var sections = PatrolRange.Sections(brig);
                float waterline = (brig.Plan?.water ?? -1.4f)+1.14f;
                foreach (int index in Sections)
                {
                    var section = sections[index];
                    // Turn, elevation and stop penalties can only add to this
                    // cost. A hull hit always outranks a canvas candidate.
                    float offsetCost = Mathf.Abs(section.x)*.055f;
                    if (!best.Canvas && distance*.012f + offsetCost > best.Cost+.0001f) continue;
                    // Aim at the facing edge of this waterline section, even end-on.
                    var edge = new Vector2(observer.x, observer.z - section.x).normalized * section.y;
                    var point = new Vector3(edge.x, waterline, section.x + edge.y);
                    float budget=best.Canvas ? float.MaxValue : best.Cost-distance*.012f-offsetCost;
                    if (!Solve(battery, gun, sea, brig, start, inverse, origin, point, flight, pose, track, i, out var angles,budget)) continue;
                    float turn = Mathf.Abs(angles.x - state.Traverse) / GunCycle.TraverseRate;
                    float lift = Mathf.Abs(angles.y - state.Elevation) / GunCycle.ElevationRate;
                    // Compare time to line up, range and how close the barrel is to its stop.
                    float cost = Mathf.Max(turn, lift) + distance * .012f +
                        Mathf.Abs(section.x) * .055f + Mathf.Max(0, Mathf.Abs(angles.x) - 20) * .09f;
                    if (!best.Canvas && cost >= best.Cost) continue;
                    if (forecast != null && !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Wood))
                    {
                        // A crest can hide the waterline while leaving the upper planking clear.
                        point.y = .38f;
                        if (!Solve(battery, gun, sea, brig, start, inverse, origin, point, flight, pose, track, i, out angles)
                            || !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Wood)) continue;
                    }
                    best = new Solution { Angles = angles, Cost = cost };
                }
                if (best.Cost < float.MaxValue && !best.Canvas) continue;
                // Check the cut mesh before committing to a shot. A torn panel can
                // still have cloth elsewhere on the same sail.
                for (int panel = 0; panel < 6; panel++)
                {
                    if (range.Canvas(panel,i) == null || brig.Cloth(panel).Health == 0) continue;
                    foreach (var uv in ClothPoints)
                    {
                        var point = range.Canvas(panel,i).Sample(uv.x, uv.y);
                        if (!Solve(battery, gun, sea, brig, start, inverse, origin, point, flight, pose, track, i, out var angles,best.Cost-distance*.012f)) continue;
                        float cost = Mathf.Abs(angles.x - state.Traverse) / GunCycle.TraverseRate +
                            Mathf.Abs(angles.y - state.Elevation) / GunCycle.ElevationRate + distance * .012f;
                        if (cost >= best.Cost) continue;
                        if (forecast != null && !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Canvas)) continue;
                        best = new Solution { Angles = angles, Cost = cost, Canvas = true };
                    }
                }
            }
            return best.Cost < float.MaxValue;
        }

        static bool Solve(GunBattery battery, int gun, Ocean.Frame sea, in PatrolBrig brig, float start,
            Quaternion inverse, Vector3 origin, Vector3 point, float time, Pose first,
            PatrolRange.Preview track, int slot, out Vector2 angles,float budget=float.MaxValue)
        {
            // Cheap screening pass for off-axis sections. Recompute the full
            // solution from the exact initial pose before ranking or firing.
            if (track!=null && !Estimate(battery,gun,sea,brig,start,inverse,origin,point,time,first,track,slot,out angles,budget))
                return false;
            return Estimate(battery,gun,sea,brig,start,inverse,origin,point,time,first,null,slot,out angles);
        }

        static bool Estimate(GunBattery battery, int gun, Ocean.Frame sea, in PatrolBrig brig, float start,
            Quaternion inverse, Vector3 origin, Vector3 point, float time, Pose first,
            PatrolRange.Preview track, int slot, out Vector2 angles,float budget=float.MaxValue)
        {
            angles = default;
            var pivot = battery.Centre(gun);
            float length = battery.Length(gun);
            var velocity = sea.AtMuzzle(pivot);
            Vector3 direction = default;
            // Invert the normal shot's drag and drop, including both vessels' motion.
            for (int j = 0; j < 6; j++)
            {
                var future = j == 0 ? first : track==null ? brig.At(start + time) : track.Lead(slot,start + time);
                float travel=GunCycle.Travel(time,out float drop);
                var aim = future.position + future.rotation * point - origin +
                    Vector3.up * drop - velocity * travel;
                float previousTime = time;
                time = GunCycle.Duration(Mathf.Max(.1f, aim.magnitude - length), battery.Speed(gun));
                if (!(time < 4)) return track!=null && time<4.05f;
                var previousDirection = direction;
                direction = inverse * aim.normalized;
                // A millisecond is enough for the screening pass. The exact
                // solve can only stop early when its next inputs are identical.
                if (track!=null && j>=2 && Mathf.Abs(time-previousTime)<.001f) break;
                if (j > 0 && time == previousTime && direction.Equals(previousDirection)) break;
                velocity = sea.AtMuzzle(pivot + direction * length);
            }
            if (track==null && !brig.Afloat(start + time)) return false;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            yaw = Mathf.DeltaAngle(battery.Facing(gun) * 90, yaw);
            float pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) * Mathf.Rad2Deg;
            if (track!=null)
            {
                // Allow an extra degree at the stops and on both drives.
                const float tolerance=1;
                if(Mathf.Abs(yaw)>GunCycle.MaxTraverse+2+tolerance || pitch< -2-tolerance ||
                    pitch>GunCycle.MaxElevation+2+tolerance) return false;
                if(budget==float.MaxValue) return true;
                // Neither ranking rule can beat the slower of the two drives.
                // Keep close calls for the exact solve, including at the stops.
                ref var gunner=ref battery.Guns[gun];
                float turn=Mathf.Abs(Mathf.Clamp(yaw,-GunCycle.MaxTraverse,GunCycle.MaxTraverse)-gunner.Traverse);
                float lift=Mathf.Abs(Mathf.Clamp(pitch,0,GunCycle.MaxElevation)-gunner.Elevation);
                return turn<=budget*GunCycle.TraverseRate+tolerance && lift<=budget*GunCycle.ElevationRate+tolerance;
            }
            // Near a stop the bore can still intersect adjacent timber.
            if (Mathf.Abs(yaw) > GunCycle.MaxTraverse + 2 || pitch < -2 || pitch > GunCycle.MaxElevation + 2) return false;
            angles = new Vector2(Mathf.Clamp(yaw, -GunCycle.MaxTraverse, GunCycle.MaxTraverse),
                Mathf.Clamp(pitch, 0, GunCycle.MaxElevation));
            return true;
        }

        // A trial never advances the real shot, samples spread, alerts a patrol or applies damage.
        static bool Clear(GunBattery battery, PatrolRange range, Ocean.Frame sea, int gun,
            Vector2 angles, GunCycle forecast, IShotTarget trial, int target, GunCycle.Impact material)
        {
            forecast.Remaining = 0;
            forecast.Flying = false;
            if (!battery.Launch(forecast, gun, angles.x, angles.y, sea, Vector2.zero)) return false;
            return forecast.Step(8, trial) == material && forecast.Contact.Index == target
                && range.Brigs[target].Afloat(forecast.Contact.Time);
        }
    }
}
