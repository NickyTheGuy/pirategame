using UnityEngine;
using Unity.Netcode;

namespace PirateGame.Gunnery
{
    // Pivot positions, barrel length and rest pitch measured from RedJackal.fbx.
    public sealed partial class GunBattery
    {
        public const int Count = 4;
        public const float Reach = 1.081f;
        public int EmptyMask { get; private set; }
        public float ReloadTime { get; private set; } = GunCycle.Reload;
        public readonly Vector3[] Scale = { Vector3.one,Vector3.one,Vector3.one,Vector3.one };
        // Round-shot radii in metres. A refit only affects the next launch.
        internal static float RadiusFor(Shipwright.Part gun) => gun switch
        {
            Shipwright.Part.Light => .084f,
            Shipwright.Part.Heavy => .128f,
            _ => PatrolRange.Radius
        };
        readonly float[] radii = { PatrolRange.Radius, PatrolRange.Radius, PatrolRange.Radius, PatrolRange.Radius };
        internal float FlyingRadius(int index) => cycles[index].ShotRadius;
        public float Length(int index) => Reach*Scale[index].x;
        public bool Installed(int index) => (EmptyMask & (1<<index))==0;

        public void Fit(Shipwright.Refit plan)
        {
            EmptyMask=plan.EmptyMask;
            ReloadTime=GunCycle.Reload*(1-0.01f*(plan[Shipwright.Berth.LowerDeck]==Shipwright.Part.Magazine
                ? Shipwright.Refit.Info(Shipwright.Part.Magazine).Reload : 0));
            for (int i=0;i<Count;i++)
            {
                var gun = plan[Shipwright.Refit.Gun(i)];
                Scale[i] = Shipwright.ShipFittings.BarrelScale(gun);
                radii[i] = RadiusFor(gun);
                cycles[i].Remaining=Mathf.Min(cycles[i].Remaining,ReloadTime);
                CopyMotion(i);
            }
        }
        public static int Side(int index) => index < 2 ? -1 : 1;
        public static string Label(int index) => (Side(index) < 0 ? "Port" : "Starboard") +
            (index % 2 == 0 ? " aft" : " fore");
        public static Vector3 Target(int index) => Shipwright.PatrolBrig.Anchor(index / 2);
        public static Vector3 Pivot(int index)
        {
            float z = index % 2 == 0 ? -4.65f : 4.1f;
            return new Vector3(Side(index) * (DeckLayout.WidthAt(z) - .66f), .79f, z);
        }
        public static Quaternion Bore(int index, float traverse, float elevation)
            => Quaternion.Euler(-elevation, Side(index) * 90 + traverse, 0);

        public enum Action : byte { Take, Leave, Aim, Fire }

        public struct Request : INetworkSerializeByMemcpy
        {
            public uint Turn;
            public int Index;
            public Action Kind;
            public float Traverse, Elevation;
        }

        // A complete snapshot lets a joining sailor see an occupied station or a shot in flight.
        public struct State : INetworkSerializeByMemcpy
        {
            public ulong Owner;
            public uint Turn, Shot;
            public float Traverse, Elevation, Remaining;
            public Vector3 Position, Velocity;
            public GunCycle.Impact Impact;
            public bool Flying;
            public Vector3 Normal;
            public float ImpactTime;
            // Retain the intermediate touch through the final hit, even when
            // the two contacts arrive in a single network snapshot.
            public Vector3 SkipPoint;
            public float SkipTime;
            public bool Ready => !Flying && Remaining <= 0;
        }

        readonly GunCycle[] cycles = new GunCycle[Count];
        public readonly State[] Guns = new State[Count];

        readonly PatrolRange range;
        internal GunBattery(PatrolRange targets)
        {
            range = targets;
            for (int i = 0; i < Count; i++)
            {
                var delta = Target(i) - Pivot(i);
                cycles[i] = new GunCycle()
                {
                    Elevation = 11.15f, // initial bearing towards the moored brig
                    Traverse = Mathf.Atan2(-Side(i) * delta.z, Mathf.Abs(delta.x)) * Mathf.Rad2Deg
                };
                CopyMotion(i);
            }
        }

        public int Held(ulong player)
        {
            for (int i = 0; i < Count; i++)
                if (player != 0 && Guns[i].Owner == player) return i;
            return -1;
        }

        const float ReachSquared = 1.92f * 1.92f;
        public bool InRange(int index, Vector3 feet)
        {
            if (!Installed(index) || Mathf.Abs(feet.y) > .001f) return false;
            Vector3 offset = feet - Pivot(index);
            return offset.x * offset.x + offset.z * offset.z < ReachSquared;
        }

        public int Nearest(Vector3 feet)
        {
            if (Mathf.Abs(feet.y) > .001f) return -1;
            int result = -1;
            float best = ReachSquared;
            for (int i = 0; i < Count; i++)
            {
                if (!Installed(i)) continue;
                Vector3 offset = feet - Pivot(i);
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance >= best) continue;
                best = distance;
                result = i;
            }
            return result;
        }

        public void Release(ulong player)
        {
            int i = Held(player);
            if (i < 0) return;
            Guns[i].Owner = 0;
            Guns[i].Turn++;
        }

        public bool Apply(ulong player, Vector3 feet, Request request) => Apply(player, feet, request, null);

        internal bool Apply(ulong player, Vector3 feet, Request request, Ocean.Frame? sea)
        {
            int i = request.Index;
            if (player == 0 || i < 0 || i >= Count || !Installed(i)) return false;
            ref State state = ref Guns[i];
            if (state.Turn != request.Turn) return false;
            if (request.Kind == Action.Take)
            {
                if (state.Owner != 0 || Held(player) >= 0 || !InRange(i,feet)) return false;
                state.Owner = player;
                state.Turn++;
                return true;
            }
            if (state.Owner != player) return false;
            if (request.Kind == Action.Leave)
            {
                Release(player);
                return true;
            }
            if (!InRange(i,feet) || (request.Kind == Action.Fire && !state.Ready) ||
                !(Mathf.Abs(request.Traverse) <= GunCycle.MaxTraverse && request.Elevation >= 0 && request.Elevation <= GunCycle.MaxElevation) ||
                (request.Kind != Action.Aim && request.Kind != Action.Fire)) return false;
            var cycle = cycles[i];
            cycle.Traverse = request.Traverse;
            cycle.Elevation = request.Elevation;
            if (request.Kind == Action.Fire)
            {
                if (!Launch(cycle, i, request.Traverse, request.Elevation, sea, Random.insideUnitCircle)) return false;
                if (sea.HasValue) range.AlertFromShot(cycle.Position, cycle.Velocity);
                cycle.Remaining = ReloadTime;
                state.Shot++;
                state.Impact = GunCycle.Impact.None;
            }
            CopyMotion(i);
            return true;
        }

        internal bool Launch(GunCycle cycle, int i, float traverse, float elevation, Ocean.Frame? sea, Vector2 dispersion)
        {
            var bore = Bore(i, traverse, elevation);
            var muzzle = Pivot(i) + bore * Vector3.forward * Length(i);
            if (!sea.HasValue) return cycle.Fire(muzzle, bore, dispersion, radii[i]);
            var frame = sea.Value;
            if (!cycle.Fire(frame.ToWorld(muzzle), frame.Rotation * bore, dispersion, radii[i])) return false;
            cycle.LaunchTime = frame.Time;
            cycle.Velocity += frame.AtMuzzle(muzzle);
            return true;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                var cycle = cycles[i];
                if (cycle.Ready) continue;
                var from = cycle.Position;
                bool flying = cycle.Flying;
                var impact = cycle.Step(dt, range);
                if (flying && cycle.LaunchTime.HasValue)
                    range.PassShot(from,cycle.Position,cycle.LaunchTime.Value+cycle.FlightSeconds,
                        Shipwright.CrewReaction.Sound.Incoming);
                if (impact != GunCycle.Impact.None)
                {
                    Guns[i].Impact = impact;
                    Guns[i].Normal = cycle.Contact.Normal;
                    Guns[i].ImpactTime = (cycle.LaunchTime ?? 0) + cycle.FlightSeconds;
                    if (impact != GunCycle.Impact.Water)
                        range.Apply(cycle.Contact, cycle.NormalPower, cycle.ShotRadius);
                }
                CopyMotion(i);
            }
        }

        void CopyMotion(int i)
        {
            var cycle = cycles[i];
            ref var state = ref Guns[i];
            state.Traverse = cycle.Traverse;
            state.Elevation = cycle.Elevation;
            cycle.CopyMotion(ref state);
        }
    }
}
