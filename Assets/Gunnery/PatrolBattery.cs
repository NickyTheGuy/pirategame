using UnityEngine;

namespace PirateGame.Gunnery
{
    // One authority per voyage. The same four gun snapshots drive both clients and solo.
    internal sealed class PatrolBattery
    {
        internal const float Interval = .45f;
        internal const int Strength = 25;
        internal readonly GunBattery.State[] Guns = new GunBattery.State[GunBattery.Count];
        readonly GunCycle[] cycles = { new(), new(), new(), new() };
        readonly bool[] bearing = new bool[GunBattery.Count];
        readonly float[] follow = { -1, -1 };
        // Degrees of crew estimation error, held through a shot. This affects
        // where the barrel points, never the gun's intrinsic dispersion.
        const float BearingError = 17, ElevationError = 9.5f;
        readonly Vector2[] estimate = new Vector2[GunBattery.Count];
        ulong impactId;

        internal PatrolBattery()
        {
            for (int i=0; i<estimate.Length; i++) estimate[i] = Estimate();
        }

        static Vector2 Estimate() => new(Random.Range(-BearingError,BearingError),
            Random.Range(-ElevationError,ElevationError));

        // Trunnions in BritishPatrol.fbx, in the same aft/fore order as the Jackal.
        internal static Vector3 Pivot(int gun) => gun % 2 == 0
            ? new Vector3(GunBattery.Side(gun)*2.408f,.79f,-1.65f)
            : new Vector3(GunBattery.Side(gun)*2.215f,.79f,3.15f);

        static Vector3 Muzzle(Pose pose, int gun, Vector3 bore) =>
            pose.position + pose.rotation * (Pivot(gun) + bore * GunBattery.Reach);

        // Solve for the first reachable intercept. No fixed firing radius. The crew
        // leads the ship's course but cannot predict its next turn or the next swell.
        bool Track(ref GunBattery.State gun, int index, Pose pose, Pose prior,
            Ocean.Frame target, float dt)
        {
            var origin = pose.position + pose.rotation * Pivot(index);
            var offset = target.Origin - origin;
            var axis = GunBattery.Bore(index,gun.Traverse,gun.Elevation)*Vector3.forward;
            var motion = (Muzzle(pose,index,axis)-Muzzle(prior,index,axis))/dt;
            var velocity = target.Velocity;
            velocity.y = 0;
            Vector3 Aim(float t) => offset + velocity*t - motion*GunCycle.Travel(t) + Vector3.up*GunCycle.Drop(t);
            bool InReach(float t)
            {
                float reach = GunBattery.Reach + GunCycle.Speed*GunCycle.Travel(t);
                return Aim(t).sqrMagnitude <= reach*reach;
            }

            float high = .1f;
            while (high < 6 && !InReach(high)) high += .1f;
            if (high >= 6) return false;
            float low = high-.1f;
            for (int i=0; i<8; i++)
            {
                float mid = (low+high)*.5f;
                if (InReach(mid)) high = mid;
                else low = mid;
            }
            var local = Quaternion.Inverse(pose.rotation)*Aim(high).normalized;
            float yaw = Mathf.DeltaAngle(GunBattery.Side(index)*90, Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg);
            float pitch = Mathf.Asin(Mathf.Clamp(local.y,-1,1))*Mathf.Rad2Deg;
            float turn = Mathf.Clamp(yaw+estimate[index].x,-GunCycle.MaxTraverse,GunCycle.MaxTraverse);
            float lift = Mathf.Clamp(pitch+estimate[index].y,0,GunCycle.MaxElevation);
            gun.Traverse = Mathf.MoveTowards(gun.Traverse, turn, GunCycle.TraverseRate*dt);
            gun.Elevation = Mathf.MoveTowards(gun.Elevation, lift, GunCycle.ElevationRate*dt);
            return Mathf.Abs(yaw)<=GunCycle.MaxTraverse && pitch>=0 && pitch<=GunCycle.MaxElevation &&
                Mathf.Abs(turn-gun.Traverse)<3 && Mathf.Abs(lift-gun.Elevation)<3;
        }

        void Fire(int index, Pose pose, Pose prior, float time, float dt)
        {
            ref var state = ref Guns[index];
            var cycle = cycles[index];
            var bore = GunBattery.Bore(index,state.Traverse,state.Elevation);
            var axis = bore*Vector3.forward;
            var muzzle = Muzzle(pose,index,axis);
            if (!cycle.Fire(muzzle,pose.rotation*bore,Random.insideUnitCircle)) return;
            cycle.LaunchTime = time;
            cycle.Velocity += (muzzle-Muzzle(prior,index,axis))/dt;
            state.Shot++;
            estimate[index] = Estimate();
            state.Impact = GunCycle.Impact.None;
            state.ImpactTime = 0;
            cycle.CopyMotion(ref state);
        }

        internal void Step(DeckSession deck, Ocean.Frame before, Ocean.Frame now, float canvas, float dt)
        {
            var range = deck.Range;
            var hull = range.JackalHull;
            hull.Move(before,now,canvas);
            // Flight continues even if the attacker sinks or loses contact.
            for (int i=0; i<cycles.Length; i++)
            {
                var cycle = cycles[i];
                if (cycle.Ready) continue;
                ref var state = ref Guns[i];
                var impact = cycle.Step(dt,hull);
                cycle.CopyMotion(ref state);
                if (impact == GunCycle.Impact.None) continue;
                state.Impact = impact;
                state.ImpactTime = cycle.LaunchTime.Value + cycle.FlightSeconds;
                state.Normal = cycle.Contact.Normal;
                if (impact == GunCycle.Impact.Wood)
                {
                    var p = cycle.Contact.Mark.Point;
                    // Map overhanging planks onto the nearest repair section.
                    p.x = Mathf.Clamp(p.x,-3,3);
                    p.z = Mathf.Clamp(p.z,-10.5f,8.5f);
                    deck.HitHull((1UL<<63) + ++impactId,p,Strength,cycle.NormalPower,
                        cycle.Contact.AboveSea,cycle.Contact.Mark.Normal);
                }
            }

            ref var brig = ref range.Brigs[1];
            var position = new Vector2(now.Origin.x,now.Origin.z);
            if (deck.Hull.Lost || !range.Engaged || !brig.Afloat(now.Time) ||
                Vector2.Distance(brig.Position,position)>PatrolPilot.Pursuit ||
                !PatrolRange.ClearBearing(brig.Position,position,range.Brigs[0],now.Time))
            {
                follow[0] = follow[1] = -1;
                return;
            }

            var pose = brig.At(now.Time);
            var prior = brig.At(before.Time);
            for (int i=0; i<Guns.Length; i++)
                bearing[i] = Track(ref Guns[i],i,pose,prior,now,dt);
            for (int side=0; side<2; side++)
            {
                int aft = side*2, fore = aft+1;
                if (follow[side]>=0)
                {
                    if (now.Time < follow[side]) continue;
                    follow[side] = -1;
                    if (bearing[aft] && cycles[aft].Ready) Fire(aft,pose,prior,now.Time,dt);
                }
                else if (bearing[fore] && cycles[fore].Ready)
                {
                    Fire(fore,pose,prior,now.Time,dt);
                    follow[side] = now.Time + Interval;
                }
            }
        }
    }
}
