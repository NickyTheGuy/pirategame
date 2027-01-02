using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal static class CrewAim
    {
        // Each pair starts three sections apart. Pick again only
        // after firing, so walking, tracking and the final forecast agree.
        static int Preferred(int gun, uint shot)
        {
            int lane = (gun % 2) * 3 + gun / 2;
            return 1 + (lane + (int)(shot % 6)) % 6;
        }
        static readonly Vector2[] ClothPoints = { new(.35f,.44f), new(.7f,.68f), new(.22f,.84f) };

        internal struct Solution
        {
            internal Vector2 Angles;
            internal float Cost;
            internal bool Canvas;
        }

        // Geometry and muzzle motion are fixed for all candidates at this gun.
        readonly struct Sight
        {
            internal readonly Ocean.Frame Sea;
            internal readonly Vector3 Origin, Pivot, Velocity;
            internal readonly Quaternion Inverse;
            internal readonly float Start, Length, Speed, Traverse, Elevation;
            internal readonly int Side;

            internal Sight(GunBattery battery, int gun, in Ocean.Frame sea, float delay)
            {
                Sea = sea;
                Pivot = battery.Centre(gun);
                Velocity = sea.AtMuzzle(Pivot);
                var rotation = Quaternion.Euler(0, sea.Spin.y * Mathf.Rad2Deg * delay, 0) * sea.Rotation;
                Origin = sea.Origin + sea.Velocity * delay + rotation * Pivot;
                Inverse = Quaternion.Inverse(rotation);
                Start = sea.Time + delay;
                Length = battery.Length(gun);
                Side = battery.Facing(gun);
                Speed = battery.Speed(gun);
                ref var state = ref battery.Guns[gun];
                Traverse = state.Traverse;
                Elevation = state.Elevation;
            }
        }

        // A short look ahead lets a walking gunner choose the broadside that will
        // still bear on arrival. Only a manned gun needs precise mesh queries.
        internal static bool Find(GunBattery battery, PatrolRange range, Ocean.Frame sea, int gun,
            float delay, out Solution best, GunCycle forecast = null, PatrolRange.Preview trial = null)
        {
            best = new Solution { Cost = float.MaxValue };
            var sight = new Sight(battery, gun, sea, delay);
            float start = sight.Start, speed = sight.Speed;
            float reach = battery.CrewRange(gun);
            uint shot = battery.Guns[gun].Shot;
            int preferred = Preferred(gun,shot);
            float height = .82f + .28f * ((gun + (int)(shot % 3)) % 3);
            // All candidates in this search see the same immutable watch and sea.
            if (forecast != null) trial ??= range.PreviewShot();
            for (int i = 0; i < range.Brigs.Length; i++)
            {
                // Don't let an automatic long gun start a chase while sightseeing.
                // An alerted patrol and manual gunnery retain their usual rules.
                if(range.Inspecting && !range.Engaged && !range.Moored(i))continue;
                ref var brig = ref range.Brigs[i];
                var delta = brig.Centre(start) - sight.Origin;
                float distance = delta.magnitude;
                if (distance > reach || !brig.Afloat(start) || brig.Peaceful || brig.MerchantCode!=0 && !range.Defending(i,range.JackalHull.Deck)) continue;
                var local = sight.Inverse * delta;
                if (sight.Side * local.x <= 0 || Mathf.Abs(local.z) > distance * .85f + 10) continue;

                float flight = distance / speed;
                var track = brig.Plan!=null ? trial : null;
                var pose = brig.At(start + flight);
                var observer = Quaternion.Inverse(pose.rotation) * (sight.Origin - pose.position);
                float travel = GunCycle.Travel(flight, out float drop);
                var sections = PatrolRange.Sections(brig);
                float waterline = (brig.Plan?.water ?? -1.4f) + height;
                // Try the assigned timber first, then fan out to both ends
                // when the waves, a hole or the gun stops block that shot.
                for (int step=0; step<2*sections.Length-1; step++)
                {
                    int index = preferred + (step%2==0 ? step/2 : -(step+1)/2);
                    if (index<0 || index>=sections.Length) continue;
                    var section = sections[index];
                    // Turn, elevation and stop penalties can only add to this
                    // cost. A hull hit always outranks a canvas candidate.
                    float offsetCost = Mathf.Abs(index-preferred)*.36f;
                    if (!best.Canvas && distance*.012f + offsetCost > best.Cost+.0001f) continue;
                    // Aim at the facing edge of this waterline section, even end-on.
                    var edge = new Vector2(observer.x, observer.z - section.x).normalized * section.y;
                    var point = new Vector3(edge.x, waterline, section.x + edge.y);
                    float budget=best.Canvas ? float.MaxValue : best.Cost-distance*.012f-offsetCost;
                    if (!Solve(sight, brig, point, pose, travel, drop, track, i, out var angles,budget)) continue;
                    float turn = Mathf.Abs(angles.x - sight.Traverse) / GunCycle.TraverseRate;
                    float lift = Mathf.Abs(angles.y - sight.Elevation) / GunCycle.ElevationRate;
                    // Compare time to line up, range and how close the barrel is to its stop.
                    float cost = Mathf.Max(turn, lift) + distance * .012f +
                        offsetCost + Mathf.Max(0, Mathf.Abs(angles.x) - 20) * .09f;
                    if (!best.Canvas && cost >= best.Cost) continue;
                    if (forecast != null && !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Wood))
                    {
                        // A crest can hide the waterline while leaving the upper planking clear.
                        point.y = .38f;
                        if (!Solve(sight, brig, point, pose, travel, drop, track, i, out angles)
                            || !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Wood)) continue;
                    }
                    best = new Solution { Angles = angles, Cost = cost };
                }
                if (!best.Canvas && best.Cost < float.MaxValue) continue;
                if (distance * .012f >= best.Cost) continue;
                // Check the cut mesh before committing to a shot. A torn panel can
                // still have cloth elsewhere on the same sail.
                for (int panel = 0; panel < brig.SailCount; panel++)
                {
                    var cloth = brig.Plan==null ? range.Canvas(panel,i) : null;
                    if ((cloth==null && brig.Plan==null) || !brig.Supported(panel) || brig.Cloth(panel).Health==0) continue;
                    foreach (var uv in ClothPoints)
                    {
                        var point = cloth!=null ? cloth.Sample(uv.x, uv.y) : range.Ships[i].Probes[2+panel].bounds.center;
                        if (!Solve(sight, brig, point, pose, travel, drop, track, i, out var angles,best.Cost-distance*.012f)) continue;
                        float cost = Mathf.Abs(angles.x - sight.Traverse) / GunCycle.TraverseRate +
                            Mathf.Abs(angles.y - sight.Elevation) / GunCycle.ElevationRate + distance * .012f;
                        if (cost >= best.Cost) continue;
                        if (forecast != null && !Clear(battery, range, sea, gun, angles, forecast, trial, i, GunCycle.Impact.Canvas)) continue;
                        best = new Solution { Angles = angles, Cost = cost, Canvas = true };
                    }
                }
            }
            return best.Cost < float.MaxValue;
        }

        static bool Solve(in Sight sight, in PatrolBrig brig, Vector3 point, Pose first, float travel, float drop,
            PatrolRange.Preview track, int slot, out Vector2 angles, float budget=float.MaxValue)
        {
            // Both passes begin with the very same exact pose and muzzle.
            // Share this first iteration. Only the following five can diverge.
            angles = default;
            var aim = first.position + first.rotation * point - sight.Origin +
                Vector3.up * drop - sight.Velocity * travel;
            float distance = aim.magnitude;
            float time = GunCycle.Duration(Mathf.Max(.1f, distance - sight.Length), sight.Speed);
            if (!(time < 4)) return false;
            var direction = sight.Inverse * (distance > .00001f ? aim / distance : Vector3.zero);
            var velocity = sight.Sea.AtMuzzle(sight.Pivot + direction * sight.Length);
            if (track!=null && !Estimate(sight, brig, point, time, direction, velocity, track, slot, out angles, budget))
                return false;
            return Estimate(sight, brig, point, time, direction, velocity, null, slot, out angles);
        }

        static bool Estimate(in Sight sight, in PatrolBrig brig, Vector3 point, float time, Vector3 direction,
            Vector3 velocity, PatrolRange.Preview track, int slot, out Vector2 angles, float budget=float.MaxValue)
        {
            angles = default;
            float sampled = float.NaN;
            Pose future = default;
            // Invert the normal shot's drag and drop, including both vessels' motion.
            for (int j = 1; j < 6; j++)
            {
                float at = sight.Start + time;
                if (sampled != at)
                {
                    future = track==null ? brig.At(at) : track.Lead(slot, at);
                    sampled = at;
                }
                float travel = GunCycle.Travel(time, out float drop);
                var aim = future.position + future.rotation * point - sight.Origin +
                    Vector3.up * drop - velocity * travel;
                float previousTime = time, distance = aim.magnitude;
                time = GunCycle.Duration(Mathf.Max(.1f, distance - sight.Length), sight.Speed);
                if (!(time < 4)) return track!=null && time<4.05f;
                var previousDirection = direction;
                direction = sight.Inverse * (distance > .00001f ? aim / distance : Vector3.zero);
                // A millisecond is enough for the screening pass. The exact
                // solve can only stop early when its next inputs are identical.
                if (track!=null && j>=2 && Mathf.Abs(time-previousTime)<.001f) break;
                if (time == previousTime && direction.Equals(previousDirection)) break;
                if (j < 5) velocity = sight.Sea.AtMuzzle(sight.Pivot + direction * sight.Length);
            }
            if (track==null && !brig.Afloat(sight.Start + time)) return false;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            yaw = Mathf.DeltaAngle(sight.Side * 90, yaw);
            float pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) * Mathf.Rad2Deg;
            if (track!=null)
            {
                // Allow an extra degree at the stops and on both drives.
                const float tolerance=1;
                if(Mathf.Abs(yaw)>GunCycle.MaxTraverse+2+tolerance || pitch<GunCycle.MinElevation-2-tolerance ||
                    pitch>GunCycle.MaxElevation+2+tolerance) return false;
                if(budget==float.MaxValue) return true;
                // Neither ranking rule can beat the slower of the two drives.
                // Keep close calls for the exact solve, including at the stops.
                float turn=Mathf.Abs(Mathf.Clamp(yaw,-GunCycle.MaxTraverse,GunCycle.MaxTraverse)-sight.Traverse);
                float lift=Mathf.Abs(Mathf.Clamp(pitch,GunCycle.MinElevation,GunCycle.MaxElevation)-sight.Elevation);
                return turn<=budget*GunCycle.TraverseRate+tolerance && lift<=budget*GunCycle.ElevationRate+tolerance;
            }
            // Near a stop the bore can still intersect adjacent timber.
            if (Mathf.Abs(yaw) > GunCycle.MaxTraverse + 2 || pitch < GunCycle.MinElevation-2 || pitch > GunCycle.MaxElevation + 2) return false;
            angles = new Vector2(Mathf.Clamp(yaw, -GunCycle.MaxTraverse, GunCycle.MaxTraverse),
                Mathf.Clamp(pitch, GunCycle.MinElevation, GunCycle.MaxElevation));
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
