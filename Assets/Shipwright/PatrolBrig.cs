using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Only the authority advances the hull. Clients use its latest sample for the ship pose.
    internal struct PatrolBrig : INetworkSerializeByMemcpy
    {
        // Keep canvas first so we can skip its unused storage in the
        // repeated crew packets. The remaining fields travel together.
        FixedList512Bytes<Sail> sheets;
        internal const int Count = 6;
        internal const float SinkSeconds = 9, ResetSeconds = SinkSeconds + 4;
        internal struct Mark
        {
            public Vector3 Point, Normal;
        }
        // Each sail keeps its own four wound locations. Packed
        // panel/UV or fitted XYZ travel in snapshots, including late joins.
        internal struct Sail : INetworkSerializeByMemcpy
        {
            uint first, second, third, fourth;
            internal int Hits => fourth != 0 ? 4 : third != 0 ? 3 : second != 0 ? 2 : first != 0 ? 1 : 0;
            internal int Health => 100 - 25 * Hits;
            internal uint Wound(int i) => i switch { 0 => first, 1 => second, 2 => third, _ => fourth };
            internal bool Matches(Sail other) => first == other.first && second == other.second &&
                third == other.third && fourth == other.fourth;

            internal void Tear(int panel, Vector2 uv)=>Tear((uint)((panel + 1) << 16 | Mathf.RoundToInt(uv.x * 255) << 8 | Mathf.RoundToInt(uv.y * 255)));

            internal void Tear(uint wound)
            {
                switch (Hits)
                {
                    case 0: first = wound; break;
                    case 1: second = wound; break;
                    case 2: third = wound; break;
                    case 3: fourth = wound; break;
                }
            }
        }

        internal MastState Masts;
        internal const int MaxSails=17;
        static int CanvasBytes => Unity.Collections.LowLevel.Unsafe.UnsafeUtility.SizeOf<FixedList512Bytes<Sail>>();
        static int HullBytes => FastBufferWriter.GetWriteSize<PatrolBrig>()-CanvasBytes;
        internal int SnapshotBytes => HullBytes+sizeof(byte)+sheets.Length*FastBufferWriter.GetWriteSize<Sail>();

        internal void WriteSnapshot(FastBufferWriter packet)
        {
            if(!packet.TryBeginWrite(HullBytes)) throw new System.OverflowException();
            packet.WritePartialValue(this,HullBytes,CanvasBytes);
            packet.WriteValueSafe((byte)sheets.Length);
            for(int i=0;i<sheets.Length;i++) packet.WriteValueSafe(sheets[i]);
        }

        internal static bool ReadSnapshot(FastBufferReader packet,out PatrolBrig ship)
        {
            ship=default;
            if(!packet.TryBeginRead(HullBytes+sizeof(byte))) return false;
            packet.ReadPartialValue(out ship,HullBytes,CanvasBytes);
            packet.ReadValueSafe(out byte count);
            if(count>MaxSails || !packet.TryBeginRead(count*FastBufferWriter.GetWriteSize<Sail>())) return false;
            for(int i=0;i<count;i++)
            {
                packet.ReadValueSafe(out Sail sail);
                ship.sheets.Add(sail);
            }
            return true;
        }

        internal int SailCount => Plan==null ? 6 : SailPlan.On(FleetWater.Navy(this)).Count;
        internal bool Dismasted
        {
            get
            {
                if(!Masts.Broken) return false;
                int count=FleetSpars.On(FleetWater.Navy(this)).Length;
                for(int i=0;i<count;i++) if(Masts.Hits(i)<4) return false;
                return true;
            }
        }
        internal bool Supported(int panel) => !Masts.Broken || (Plan==null && panel==5) ||
            Masts.Hits(SailPlan.On(FleetWater.Navy(this)).Mast(panel))<4;

        internal Sail Jib=>Cloth(0);
        internal Sail Fore=>Cloth(1);
        internal Sail ForeTop=>Cloth(2);
        internal Sail Aft=>Cloth(3);
        internal Sail MainTop=>Cloth(4);
        internal Sail Bundle=>Cloth(5);
        internal Sail Cloth(int panel) => panel<sheets.Length ? sheets[panel] : default;
        internal void SetCloth(int panel,Sail cloth)
        {
            while(sheets.Length<=panel) sheets.Add(default);
            sheets[panel]=cloth;
            while(sheets.Length>0 && sheets[sheets.Length-1].Hits==0) sheets.Length--;
        }
        // Count actual working sails. The bundled spritsail contributes no drive.
        internal float SpeedScale
        {
            get
            {
                if(Plan!=null)
                {
                    var plan=SailPlan.On(FleetWater.Navy(this));
                    int sum=0;
                    for(int i=0;i<plan.Count;i++)
                        if(Masts.Hits(plan.Mast(i))<4) sum+=Cloth(i).Health;
                    return sum/(100f*plan.Count);
                }
                if(!Masts.Broken) return 1-.046875f*(Jib.Hits+Fore.Hits+ForeTop.Hits+Aft.Hits+MainTop.Hits);
                int bow=ShipTier==3 ? Jib.Health+Fore.Health+ForeTop.Health : Fore.Health+ForeTop.Health;
                int stern=ShipTier==3 ? Aft.Health : Aft.Health+MainTop.Health;
                return .0025f*((Masts.Hits(1)==4 ? 0 : bow)+(Masts.Hits(0)==4 ? 0 : stern));
            }
        }
        // The collision hull is zero-based. ShipTier is the 1–9 commission
        // that chooses the uniform and weapons, including on replacements.
        internal int HullIndex;
        internal uint BrokenStores;
        internal string Fleet => Spanish ? "Spanish" : "British";
        internal int Grade => (ShipTier-1)/3+1;
        internal byte MerchantCode;
        internal bool Fleeing;
        internal readonly bool Peaceful => MerchantCode!=0 && !Fleeing && !Boarded;
        internal ulong Unloaded;
        internal readonly int Code=>MerchantCode!=0 ? MerchantCode : ShipTier+(Spanish ? 10 : 0);
        internal readonly WarshipPlan Plan=>WarshipPlan.Get(Code);
        internal void Commission(int slot,int code)
        {
            HullIndex=slot/2;
            Masts=default;
            sheets.Clear();
            BrokenStores=0;
            Unloaded=0;
            Fleeing=false;
            MerchantCode=(byte)(code>=WarshipPlan.FirstMerchant ? code : 0);
            ShipTier=(byte)(MerchantCode!=0 ? WarshipPlan.Get(code).Outfit : code%10);
            Spanish=MerchantCode!=0 ? MerchantCrew.Nation(code)==Registry.Spanish : code is >10 and <WarshipPlan.FirstMerchant;
        }
        internal FixedList128Bytes<Mark> Scars;
        internal int Health, Generation;
        // Set from the grapple order through cast-off. Fresh ships start secure.
        internal bool Boarded;
        internal byte ShipTier;
        internal bool Spanish;
        internal float LastHit;
        float flow;
        internal float Flow => Boarded ? 0 : flow;
        internal float WaterLevel, Heel, Trim, FounderedAt;
        internal static PatrolBrig Fresh(int generation = 0) => new()
            { Health = 100, Generation = generation, ShipTier = 1, FounderedAt = float.PositiveInfinity };
        internal static Vector3 Anchor(int index) => new((index%2 == 0 ? -1 : 1) * (38 + 52 * (index/2)), 0, 0);
        internal bool Afloat(float time) => time < FounderedAt;
        internal bool Visible(float time) => time < FounderedAt + SinkSeconds;

        internal void SampleHull(HullDamage hull, float time)
        {
            Health = hull.Integrity;
            Heel = hull.Heel;
            WaterLevel = hull.Water / HullDamage.Capacity;
            flow = hull.Inflow / HullDamage.Capacity;
            if (hull.Lost && float.IsPositiveInfinity(FounderedAt)) FounderedAt = time;
        }

        internal void Scar(Mark hit, float time)
        {
            LastHit = time;
            Trim = Mathf.Clamp(Trim + hit.Point.z * .23f, -5, 5);
            if (Scars.Length == Scars.Capacity) Scars.RemoveAt(0);
            Scars.Add(hit);
        }

        // Replicate the latest sea-space motion. Look back over the last shot tick
        // or extrapolate a short lead for the sight and hired guns.
        internal Vector2 Position;
        internal float Heading, Speed, TurnRate, SampleTime;
        // The pilot supplies a signed turn rate, already replicated with speed.
        // Normalize by the same speed-dependent limit used to steer this ship.
        internal float Helm
        {
            get
            {
                float handling = Ocean.Handling(WaterLevel);
                return Speed > .01f ? Mathf.Clamp(TurnRate / (PatrolPilot.TurnLimit(Speed / handling) * handling), -1, 1) : 0;
            }
        }
        internal static Vector2 Forward(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        internal readonly Vector3 Centre(float time)
        {
            if(Speed==0) return new Vector3(Position.x,0,Position.y);
            float dt = Mathf.Min(time, FounderedAt) - SampleTime;
            var p = Position + Forward(Heading + .5f * TurnRate * dt) * (Speed * dt);
            return new Vector3(p.x, 0, p.y);
        }

        internal readonly Pose At(float time)
        {
            var pose=Attitude(time,out var reserve);
            pose.position.y=reserve.Height(pose,time);
            return pose;
        }

        // Reserve port clearance lifts the whole hull along world up. Keep
        // the original order of the waterline additions, even in previews.
        internal struct Reserve
        {
            internal FleetSupport Support;
            internal float Wave,Drop,Freeboard,Water;
            internal readonly float Height(Pose pose,float time)
            {
                if(Support==null) return pose.position.y;
                var keel=pose.position;
                keel.y=Wave+Freeboard;
                float freeboard=Freeboard+Support.Lift(keel,pose.rotation,time)*Mathf.Clamp01(1-Water);
                return Wave-Drop+freeboard;
            }
        }

        internal readonly Pose Attitude(float time,out Reserve reserve)
        {
            Vector3 centre = Centre(time);
            float heading = Heading + TurnRate * (Mathf.Min(time, FounderedAt) - SampleTime);
            var hull = HullWaterline.Patrol(this);
            var wave = PatrolSwell.Surface(Code, centre, heading, time, Speed, TurnRate, hull);
            float water = WaterLevel;
            float sink = Mathf.Clamp01((time - FounderedAt) / SinkSeconds);
            float drop = 1.48f * water + hull.Plunge(sink, 33);
            float kick = Mathf.Max(0, time - LastHit);
            float roll = Heel * (water + Mathf.Sin(kick * 10) * Mathf.Exp(-kick * 3) * .58f);
            float list = Mathf.SmoothStep(0, 1, sink);
            var rotation = Quaternion.Euler(wave.y + Trim * water + 23 * list, heading,
                wave.z + roll + (Heel < 0 ? -38 : 38) * list);
            float freeboard = Ocean.Level - hull.Level;
            reserve=new Reserve {
                Support=sink==0 ? Plan?.Support : null,
                Wave=wave.x,Drop=drop,Freeboard=freeboard,Water=water
            };
            return new Pose(centre + Vector3.up * (wave.x - drop + freeboard), rotation);
        }
    }
}
