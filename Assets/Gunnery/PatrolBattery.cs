using UnityEngine;

namespace PirateGame.Gunnery
{
    // One authority per voyage. The same gun snapshots drive both clients and solo.
    internal sealed partial class PatrolBattery
    {
        internal const float Interval = .45f;
        internal const int Strength = 25;
        // Each side is indexed aft to fore. Positions are measured at the
        // exported trunnions and checked against the FBX when binding the view.
        static readonly Vector2[][] Ports = {
            new Vector2[]{ new(2.4081f,-1.65f),new(2.2154f,3.15f) },
            new Vector2[]{ new(3.0942f,-4.2f),new(3.1635f,0),new(2.9746f,4.2f) },
            new Vector2[]{ new(3.2621f,-8.35f),new(3.5193f,-4.08f),new(3.564f,-1.33f),
                           new(3.5322f,2.07f),new(3.3552f,4.9f),new(2.5299f,9.14f) }
        };
        internal const int Count=22;
        internal static int Start(int tier) => tier switch { 0=>0, 1=>4, 2=>10, _=>Count };
        internal static int Tier(int i) => i<4 ? 0 : i<10 ? 1 : 2;
        internal static int Slot(int i) => (i-Start(Tier(i)))%Ports[Tier(i)].Length;
        internal static int Side(int i) => i-Start(Tier(i))<Ports[Tier(i)].Length ? -1 : 1;
        internal static int Facing(int i) => Side(i)<0 ? 0 : 2;
        internal static string Label(int i) => (Side(i)<0 ? "Port " : "Starboard ")+(Slot(i)+1);
        internal readonly GunBattery.State[] Guns = new GunBattery.State[Count];
        readonly GunCycle[] cycles = new GunCycle[Count];
        readonly float[] intercept = new float[Count];
        readonly int[] watchGeneration=new int[3], commission=new int[3];
        readonly int[] next = new int[6];
        readonly float[] follow = new float[6];
        // Degrees of crew estimation error, held through a shot. This affects
        // where the barrel points, never the gun's intrinsic dispersion.
        const float BearingError = 17, ElevationError = 9.5f;
        readonly Vector2[] estimate = new Vector2[Count];
        ulong impactId;

        internal PatrolBattery()
        {
            for (int i=0; i<Count; i++)
            {
                estimate[i]=Estimate();
                cycles[i]=new GunCycle();
            }
            System.Array.Fill(next,-1);
        }

        static Vector2 Estimate() => new(Random.Range(-BearingError,BearingError),
            Random.Range(-ElevationError,ElevationError));

        internal static Vector3 Pivot(int gun)
        {
            var point=Ports[Tier(gun)][Slot(gun)];
            return new Vector3(Side(gun)*point.x,.79f,point.y);
        }

        readonly Vector3[] ports=new Vector3[Count];
        readonly float[] bearings=new float[Count];
        readonly float[] reach=new float[Count];
        Vector3 Muzzle(Pose pose, int gun, Vector3 bore) =>
            pose.position + pose.rotation * (ports[gun] + bore * reach[gun]);

        static void StandDown(ref GunBattery.State gun, float dt)
        {
            gun.Traverse = Mathf.MoveTowards(gun.Traverse,0,GunCycle.TraverseRate*dt);
            gun.Elevation = Mathf.MoveTowards(gun.Elevation,0,GunCycle.ElevationRate*dt);
        }

        // Return the flight time to the Jackal, or zero if the gun cannot bear.
        // The crew leads its course but cannot predict its next turn or the next swell.
        float Track(ref GunBattery.State gun, int index, Pose pose, Pose prior,
            Ocean.Frame jackal, PatrolRange range, float dt)
        {
            var plan=range.Brigs[2*Tier(index)+1].Plan;
            ports[index]=Pivot(index);
            reach[index]=GunBattery.Reach;
            bearings[index]=Side(index)*90;
            if(plan!=null)
            {
                if(!gun.Ready || !range.NavalPort(index,out int port,gun.Shot)) return 0;
                gun.Turn=(uint)port;
                ports[index]=plan.guns[port].at;
                reach[index]*=plan.guns[port].scale;
                if(plan.guns[port].bow) bearings[index]=0;
            }
            var origin = pose.position + pose.rotation * ports[index];
            // Divide the near broadside between the active gun stations.
            // Keep the same point until the shot, including the ally check.
            int slot=Slot(index), count=Ports[Tier(index)].Length;
            float lane=(slot+.5f)/count-.5f;
            float shift=((int)(gun.Shot%3)-1)*.065f;
            float length=range.JackalHull.Outfit?.Hull.length ?? 19f;
            var target=jackal.ToWorld(new Vector3(0,-.25f,(lane*.63f+shift)*length));
            var offset = target - origin;
            var axis = Quaternion.Euler(-gun.Elevation,bearings[index]+gun.Traverse,0)*Vector3.forward;
            var motion = (Muzzle(pose,index,axis)-Muzzle(prior,index,axis))/dt;
            var velocity = jackal.Velocity;
            velocity.y = 0;
            Vector3 Aim(float t,out float travel)
            {
                travel=GunCycle.Travel(t,out float drop);
                return offset + velocity*t - motion*travel + Vector3.up*drop;
            }
            bool InReach(float t)
            {
                var aim=Aim(t,out float travel);
                float distance = reach[index] + GunCycle.Speed*travel;
                return aim.sqrMagnitude <= distance*distance;
            }

            float high = .1f;
            while (high < 6 && !InReach(high)) high += .1f;
            if (high >= 6)
            {
                StandDown(ref gun,dt);
                return 0;
            }
            float low = high-.1f;
            for (int i=0; i<8; i++)
            {
                float mid = (low+high)*.5f;
                if (InReach(mid)) high = mid;
                else low = mid;
            }
            var local = Quaternion.Inverse(pose.rotation)*Aim(high,out _).normalized;
            float yaw = Mathf.DeltaAngle(bearings[index], Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg);
            // A friendly hull can block a bow or stern gun even with a clear view amidships.
            int shooter = Tier(index)*2+1;
            var lead = target + velocity*high;
            if (Mathf.Abs(yaw)>=90 || !range.ClearShot(new Vector2(origin.x,origin.z),
                new Vector2(lead.x,lead.z),shooter,jackal.Time))
            {
                StandDown(ref gun,dt);
                return 0;
            }
            float pitch = Mathf.Asin(Mathf.Clamp(local.y,-1,1))*Mathf.Rad2Deg;
            float turn = Mathf.Clamp(yaw+estimate[index].x,-GunCycle.MaxTraverse,GunCycle.MaxTraverse);
            const float minimum=GunCycle.MinElevation;
            float lift = Mathf.Clamp(pitch+estimate[index].y,minimum,GunCycle.MaxElevation);
            gun.Traverse = Mathf.MoveTowards(gun.Traverse, turn, GunCycle.TraverseRate*dt);
            gun.Elevation = Mathf.MoveTowards(gun.Elevation, lift, GunCycle.ElevationRate*dt);
            return Mathf.Abs(yaw)<=GunCycle.MaxTraverse && pitch>=minimum && pitch<=GunCycle.MaxElevation &&
                Mathf.Abs(turn-gun.Traverse)<3 && Mathf.Abs(lift-gun.Elevation)<3 ? high : 0;
        }

        bool TryFire(int index, Pose pose, Pose prior, float time, float dt, PatrolRange range)
        {
            ref var state = ref Guns[index];
            var cycle = cycles[index];
            if (intercept[index]<=0 || !cycle.Ready || !range.AtGun(index,this)) return false;
            // Start the rolling pair only once both hands are in place.
            if(index<4 && range.Brigs[1].Plan==null)
            {
                if(Slot(index)==1 && range.Manned(index-1) &&
                    (!range.AtGun(index-1,this) || !Guns[index-1].Ready)) return false;
                if(Slot(index)==0 && range.Manned(index+1))
                {
                    float age=GunCycle.Reload-Guns[index+1].Remaining;
                    if(Guns[index+1].Shot==0 || age<Interval-.001f || age>Interval+dt+.001f) return false;
                }
            }
            var bore = Quaternion.Euler(-state.Elevation,bearings[index]+state.Traverse,0);
            var axis = bore*Vector3.forward;
            var muzzle = Muzzle(pose,index,axis);
            if(!FleetSupport.Clear(muzzle,time))return false;
            var motion = (muzzle-Muzzle(prior,index,axis))/dt;
            var velocity = pose.rotation*axis*GunCycle.Speed + motion;
            if (!range.ClearGunLane(Tier(index)*2+1,muzzle,velocity,time,intercept[index])) return false;
            if (!cycle.Fire(muzzle,pose.rotation*bore,Random.insideUnitCircle)) return false;
            cycle.LaunchTime = time;
            cycle.Velocity += motion;
            state.Shot++;
            range.Blast(index);
            estimate[index] = Estimate();
            state.Impact = GunCycle.Impact.None;
            state.ImpactTime = 0;
            cycle.CopyMotion(ref state);
            return true;
        }

        readonly DeckSession[] flightDeck=new DeckSession[Count];
        internal void Step(DeckSession deck, Ocean.Frame before, Ocean.Frame now, float canvas, float dt)
        {
            var range = deck.Range;
            var hull = range.JackalHull;
            hull.Move(before,now,canvas);
            // A replacement watch never inherits an unfinished load from
            // a differently commissioned ship. Preserve any ball still in flight.
            if(deck.LeadPatrol) for(int lane=0;lane<3;lane++)
            {
                ref var ship=ref range.Brigs[2*lane+1];
                if(commission[lane]==ship.Code && watchGeneration[lane]==ship.Generation) continue;
                commission[lane]=ship.Code;
                watchGeneration[lane]=ship.Generation;
                next[2*lane]=next[2*lane+1]=-1;
                for(int i=Start(lane);i<Start(lane+1);i++)
                {
                    cycles[i].Remaining=Guns[i].Remaining=0;
                    Guns[i].Turn=0;
                    Guns[i].Traverse=Guns[i].Elevation=0;
                }
            }

            // Flight continues even if the attacker sinks or loses contact.
            for (int i=0; i<cycles.Length; i++)
            {
                var cycle = cycles[i];
                if (cycle.Ready) continue;
                // Each in-flight round gets one physics tick, against the
                // company it was launched at, even when another boat passes.
                if (cycle.Flying && flightDeck[i] && flightDeck[i].TradeTarget ?
                    flightDeck[i]!=deck : !deck.LeadPatrol) continue;
                ref var state = ref Guns[i];
                var from = cycle.Position;
                bool flying = cycle.Flying;
                // A gun left behind while crossing waits for its crew. The shot
                // itself must still fly, hit and deal damage on the usual clock.
                var brig=range.Brigs[2*Tier(i)+1];
                bool unattended=brig.Afloat(now.Time) && !brig.Boarded && !range.AtGun(i,this);
                var impact = cycle.StepLive(dt,hull,unattended);
                if (flying)
                    deck.Watch.Hear(before.ToDeck(from),now.ToDeck(cycle.Position),
                        Shipwright.CrewReaction.Sound.Incoming);
                cycle.CopyMotion(ref state);
                if (impact == GunCycle.Impact.None) continue;
                state.Impact = impact;
                state.ImpactTime = cycle.LaunchTime.Value + cycle.FlightSeconds;
                state.Normal = cycle.Contact.Normal;
                if (impact == GunCycle.Impact.Character) deck.HitSailor(cycle.Contact);
                if (impact == GunCycle.Impact.Canvas) hull.Tear(cycle.Contact);
                if (impact == GunCycle.Impact.Spar) hull.HitMast(cycle.Contact);
                if (impact == GunCycle.Impact.Wood)
                {
                    var p = cycle.Contact.Mark.Point;
                    deck.Watch.Hear(p,p,Shipwright.CrewReaction.Sound.Splinters);
                    // Map overhanging planks onto the nearest repair section.
                    if(deck.OnJackal)
                    {
                        p.x=Mathf.Clamp(p.x,-3,3);
                        p.z=Mathf.Clamp(p.z,-10.5f,8.5f);
                    }
                    deck.HitHull((1UL<<63) + ++impactId,p,Strength,cycle.NormalPower,
                        cycle.Contact.AboveSea,cycle.Contact.Mark.Normal,cycle.Contact.Time);
                }
            }

            for (int tier=0;tier<3;tier++)
            {
                int slot=2*tier+1;
                var attacker=range.Threat(slot);
                if(attacker ? attacker==deck : deck.LeadPatrol) Broadside(deck,before,now,dt,tier);
            }
        }

        void Broadside(DeckSession deck, Ocean.Frame before, Ocean.Frame now, float dt, int tier)
        {
            var range=deck.Range;
            int id=tier*2+1;
            ref var brig=ref range.Brigs[id];
            var player=new Vector2(now.Origin.x,now.Origin.z);
            if (deck.Hull.Lost || brig.Boarded || !range.EngagedAt(id) || !brig.Afloat(now.Time) ||
                Vector2.Distance(brig.Position,player)>PatrolPilot.Pursuit || !range.ClearShot(player,id,now.Time))
            {
                next[id-1]=next[id]=-1;
                for (int i=Start(tier);i<Start(tier+1);i++) StandDown(ref Guns[i],dt);
                return;
            }
            var pose=brig.At(now.Time);
            var prior=brig.At(before.Time);
            for (int i=Start(tier);i<Start(tier+1);i++)
            {
                if (range.Manned(i)) intercept[i]=Track(ref Guns[i],i,pose,prior,now,range,dt);
                else
                {
                    intercept[i]=0;
                    StandDown(ref Guns[i],dt);
                }
            }
            for (int side=0;side<2;side++)
            {
                int queue=2*tier+side;
                int n=Ports[tier].Length;
                int aft=Start(tier)+side*n;
                if (now.Time<follow[queue]) continue;
                int start=next[queue]<aft ? aft+n-1 : next[queue];
                next[queue]=-1;
                for (int gun=start;gun>=aft;gun--)
                {
                    if (!TryFire(gun,pose,prior,now.Time,dt,range))
                    {
                        if (tier==0 && brig.Plan==null && range.Manned(gun)) break;
                        continue;
                    }
                    flightDeck[gun]=deck;
                    next[queue]=gun-1;
                    follow[queue]=now.Time+Interval;
                    break;
                }
            }
        }
    }
}
