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
        public readonly Vector3[] Scale;
        readonly PirateHull hull;
        readonly Shipwright.Part[] parts;
        readonly int[] fired;
        internal int Facing(int i) => hull==null ? Side(i) : hull.cannons[i].x<0 ? -1 : 1;
        internal Vector3 Centre(int i) => hull==null ? Pivot(i) :
            hull.cannons[i]+new Vector3(.24f*Facing(i),.79f,0);
        internal Quaternion Axis(int i,float yaw,float elevation) =>
            Quaternion.Euler(-elevation,90*Facing(i)+yaw,0);
        internal float Speed(int i) => hull==null ? GunCycle.Speed :
            parts[i]==Shipwright.Part.Heavy ? GunCycle.CarronadeSpeed :
            parts[i]==Shipwright.Part.Light ? GunCycle.SwivelSpeed : GunCycle.LongSpeed;

        internal float CrewRange(int i) => hull==null ? 80 : parts[i]==Shipwright.Part.Empty ? 0 :
            Mathf.Min(160, Shipwright.Refit.Info(parts[i]).Range);

        internal void Equip(Shipwright.FleetFit fit)
        {
            ReloadTime=GunCycle.Reload*(fit.Has(Shipwright.Part.Magazine) ? .8f : 1);
            for(int i=0;i<Guns.Length;i++)
            {
                parts[i]=fit.Gun(i);
                Scale[i]=Shipwright.ShipFittings.BarrelScale(parts[i]);
                cycles[i].Remaining=Mathf.Min(cycles[i].Remaining,ReloadTime);
                CopyMotion(i);
            }
        }
        public float Length(int index) => Reach*Scale[index].x;
        public bool Installed(int index) => hull!=null ? parts[index]!=Shipwright.Part.Empty : (EmptyMask & (1<<index))==0;

        public void Fit(Shipwright.Refit plan)
        {
            EmptyMask=plan.EmptyMask;
            ReloadTime=GunCycle.Reload*(1-0.01f*(plan[Shipwright.Berth.LowerDeck]==Shipwright.Part.Magazine
                ? Shipwright.Refit.Info(Shipwright.Part.Magazine).Reload : 0));
            for (int i=0;i<Count;i++)
            {
                Scale[i]=Shipwright.ShipFittings.BarrelScale(plan[Shipwright.Refit.Gun(i)]);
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

        readonly GunCycle[] cycles;
        readonly bool[] leftToCross;
        // Suspend only a tactical handoff. Flight and human reloads remain independent.
        internal void CrossDeck(int gun)
        {
            leftToCross[gun]=Guns[gun].Remaining>0;
        }
        public readonly State[] Guns;

        readonly PatrolRange range;
        internal GunBattery(PatrolRange targets,PirateHull ship=null)
        {
            range=targets;
            hull=ship;
            int n=ship?.guns ?? Count;
            cycles=new GunCycle[n];
            leftToCross=new bool[n];
            Guns=new State[n];
            Scale=new Vector3[n];
            parts=new Shipwright.Part[n];
            fired=new int[n];
            for (int i = 0; i < Guns.Length; i++)
            {
                Scale[i]=Vector3.one;
                parts[i]=Shipwright.Part.Long;
                var delta = Target(i) - Pivot(i);
                cycles[i] = new GunCycle()
                {
                    Elevation = 1f, // initial bearing towards the moored brig
                    Traverse = hull!=null ? 0 : Mathf.Atan2(-Side(i) * delta.z, Mathf.Abs(delta.x)) * Mathf.Rad2Deg
                };
                CopyMotion(i);
            }
        }

        public int Held(ulong player)
        {
            for (int i = 0; i < Guns.Length; i++)
                if (player != 0 && Guns[i].Owner == player) return i;
            return -1;
        }

        const float ReachSquared = 1.92f * 1.92f;
        public bool InRange(int index, Vector3 feet)
        {
            if (!Installed(index) || Mathf.Abs(feet.y-(hull?.cannons[index].y ?? 0)) > .01f) return false;
            Vector3 offset = feet - Centre(index);
            return offset.x * offset.x + offset.z * offset.z < ReachSquared;
        }

        public int Nearest(Vector3 feet)
        {
            int result = -1;
            float best = ReachSquared;
            for (int i = 0; i < Guns.Length; i++)
            {
                if (!InRange(i,feet)) continue;
                Vector3 offset = feet - Centre(i);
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
            if (player == 0 || i < 0 || i >= Guns.Length || !Installed(i)) return false;
            ref State state = ref Guns[i];
            if (state.Turn != request.Turn) return false;
            if (request.Kind == Action.Take)
            {
                if (state.Owner != 0 || Held(player) >= 0 || !InRange(i,feet)) return false;
                state.Owner = player;
                leftToCross[i]=false;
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
                !(Mathf.Abs(request.Traverse) <= GunCycle.MaxTraverse && request.Elevation >= GunCycle.MinElevation && request.Elevation <= GunCycle.MaxElevation) ||
                (request.Kind != Action.Aim && request.Kind != Action.Fire)) return false;
            var cycle = cycles[i];
            cycle.Traverse = request.Traverse;
            cycle.Elevation = request.Elevation;
            if (request.Kind == Action.Fire)
            {
                if (!Launch(cycle, i, request.Traverse, request.Elevation, sea, Random.insideUnitCircle)) return false;
                if (sea.HasValue) range.AlertFromShot(cycle.Position, cycle.Velocity);
                cycle.Remaining = ReloadTime;
                fired[i]=hull==null ? PatrolBattery.Strength : Shipwright.Refit.Info(parts[i]).Shot;
                state.Shot++;
                state.Impact = GunCycle.Impact.None;
            }
            CopyMotion(i);
            return true;
        }

        internal bool Launch(GunCycle cycle, int i, float traverse, float elevation, Ocean.Frame? sea, Vector2 dispersion)
        {
            var bore = Axis(i, traverse, elevation);
            var muzzle = Centre(i) + bore * Vector3.forward * Length(i);
            if (!sea.HasValue)
                return cycle.Fire(muzzle,bore,dispersion,Speed(i));
            var frame = sea.Value;
            if(!FleetSupport.Clear(frame.ToWorld(muzzle),frame.Time))return false;
            if (!cycle.Fire(frame.ToWorld(muzzle), frame.Rotation * bore, dispersion, Speed(i))) return false;
            cycle.LaunchTime = frame.Time;
            cycle.Velocity += frame.AtMuzzle(muzzle);
            return true;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Guns.Length; i++)
            {
                var cycle = cycles[i];
                if (cycle.Ready) continue;
                var from = cycle.Position;
                bool flying = cycle.Flying;
                var impact = cycle.StepLive(dt, range, leftToCross[i]);
                if (flying && cycle.LaunchTime.HasValue)
                    range.PassShot(from,cycle.Position,cycle.LaunchTime.Value+cycle.FlightSeconds,
                        Shipwright.CrewReaction.Sound.Incoming);
                if (impact != GunCycle.Impact.None)
                {
                    Guns[i].Impact = impact;
                    Guns[i].Normal = cycle.Contact.Normal;
                    Guns[i].ImpactTime = (cycle.LaunchTime ?? 0) + cycle.FlightSeconds;
                    if (impact != GunCycle.Impact.Water)
                        range.Apply(cycle.Contact, cycle.NormalPower, fired[i], cycle.Contact.Time);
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
