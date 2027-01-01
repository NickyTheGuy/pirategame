using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckConcentratedFire()
        {
            Hull = new HullDamage();
            var low = new Vector3(2,-2.1f,0);
            Verify(HitHull(1,low,10,impactTime:0) && Hull.Leaks==0,"single glancing hit");
            Verify(!HitHull(1,low,10,impactTime:2),"duplicate cannot refresh volley");
            Verify(HitHull(2,low,10,impactTime:2.6f) && Hull.Leaks==0,"volley expired");
            Verify(HitHull(3,low+Vector3.forward*2,10,impactTime:3) &&
                HitHull(4,low+Vector3.left*4,10,impactTime:3) && Hull.Leaks==0,"side and section isolated");
            var second = low-Vector3.forward;
            Verify(HitHull(5,second,10,impactTime:2.6f+HullDamage.VolleySeconds) &&
                Hull.Leaks==1 && Hull.Cuts[3].Critical && !Hull.Cuts[0].Critical &&
                Hull.Inflow==3.75f,"follow-up opens only the struck planks");
            Verify(HitHull(6,second,10,impactTime:5.55f) && Hull.Leaks==1 &&
                Hull.Inflow==3.75f,"overlap capped at one critical opening");
            Verify(HitHull(7,Vector3.right*2,10,impactTime:6) && Hull.Leaks==2 &&
                Hull.Inflow==3.75f,"high critical opening stays dry");

            var hit = new PatrolRange.Contact { Index=0, Kind=GunCycle.Impact.Wood,
                Mark=new PatrolBrig.Mark { Point=low, Normal=Vector3.right } };
            Range.Apply(hit,0,10,hit.Time);
            hit.Time=PatrolBattery.Interval;
            hit.Mark.Point=second;
            Range.Apply(hit,0,10,hit.Time);
            var enemy = Range.Timber(0);
            Verify(enemy.Leaks==1 && enemy.Cuts[1].Critical && !enemy.Cuts[0].Critical &&
                Range.Timber(2).Leaks==0,"enemy broadside follows the same rule");
            Debug.Log("Concentrated broadside checks passed");
        }

        void CheckBroadside()
        {
            const float dt = .02f;
            var random = Random.state;
            Random.InitState(728);
            var ship = new Sailing();
            void Reset(float time)
            {
                Range.Reset();
                Respawn(LocalId,crew[LocalId]);
                Enemy = new PatrolBattery();
                Hull = new HullDamage();
                ship = new Sailing();
                ship.Ship.Seconds = time;
                ship.Ship.Position = new Vector2(0,200);
                ref var brig = ref Range.Brigs[1];
                brig.Position = ship.Ship.Position + Vector2.right * 35;
                brig.Heading = 0;
                brig.SampleTime = time;
                Range.LineUp();
            }
            void Tick()
            {
                var before = new Ocean.Frame(ship.Ship);
                ship.Heel = Hull.Heel;
                ship.Step(dt, Hull.Water / HullDamage.Capacity);
                Range.Step(ref ship.Ship,dt,Enemy);
                var now = new Ocean.Frame(ship.Ship);
                Enemy.Step(this,before,now,ship.Ship.Canvas,dt);
                Ocean.Flood(Hull, new UnityEngine.Pose(now.Origin, now.Rotation), now.Time, dt);
            }

            Reset(0);
            for (int i=0; i<200 && Enemy.Guns[1].Shot==0; i++) Tick();
            Verify(Enemy.Guns[1].Flying && Enemy.Guns[0].Shot==0,"fore opens");
            CannonPlaytest.Flood(ref Range.Brigs[1], ship.Ship.Seconds);
            for (int i=0; i<200; i++) Tick();
            Verify(Enemy.Guns[0].Shot==0 && Enemy.Guns[1].Impact!=GunCycle.Impact.None,"sinking during roll");

            Reset(0);
            for (int i=0; i<200 && Enemy.Guns[1].Shot==0; i++) Tick();
            Verify(Enemy.Guns[1].Flying,"second fore shot");
            Range.Brigs[1].Heading = 90;
            for (int i=0; i<30; i++) Tick();
            Verify(Enemy.Guns[0].Shot==0,"lost aft angle");

            int breached=0, flooded=0, critical=0;
            int hits=0, shots=0, wood=0, pairs=0, movingShots=0, movingHits=0;
            for (int run=0; run<20; run++)
            {
                Reset(run*11);
                if (run%2==1)
                {
                    ship.Ship.Canvas = .5f;
                    ship.Ship.Setting = 2;
                    ship.Ship.Speed = Sailing.FullSpeed*.5f;
                }
                float[] last = new float[4];
                uint[] fired = new uint[4];
                uint[] landed = new uint[4];
                for (int step=0; step<1000; step++)
                {
                    Tick();
                    for (int i=0; i<4; i++)
                    {
                        var gun = Enemy.Guns[i];
                        if (gun.Shot!=fired[i])
                        {
                            float time=ship.Ship.Seconds;
                            if (fired[i]!=0) Verify(time-last[i]>=GunCycle.Reload-.002f,"reload");
                            if (i%2==0)
                            {
                                Verify(Mathf.Abs(time-last[i+1]-PatrolBattery.Interval)<=dt+.001f,"rolling order");
                                pairs++;
                            }
                            fired[i]=gun.Shot;
                            last[i]=time;
                        }
                        if (gun.Impact==GunCycle.Impact.None || landed[i]==gun.Shot) continue;
                        landed[i]=gun.Shot;
                        shots++;
                        if (run%2==1)
                        {
                            movingShots++;
                            if (gun.Impact!=GunCycle.Impact.Water) movingHits++;
                        }
                        if (gun.Impact!=GunCycle.Impact.Water) hits++;
                        if (gun.Impact==GunCycle.Impact.Wood) wood++;
                    }
                }
                if (Hull.Leaks > 0) breached++;
                foreach(var cut in Hull.Cuts) if(cut.Critical) critical++;
                if (Hull.Water > 0) flooded++;
            }
            Debug.Log($"Patrol damage in 20 passes: {breached} breached, {flooded} took water, {critical} critical openings");
            Debug.Log($"Broadside sample: {hits}/{shots} connected, {wood} hull, {pairs} pairs");
            Debug.Log($"At rest: {hits-movingHits}/{shots-movingShots}, half sail: {movingHits}/{movingShots}");
            Verify(pairs>10 && wood>0 && hits<shots,"physical hits and misses");
            Reset(0);
            Range.Brigs[1].Position = ship.Ship.Position + Vector2.right*60;
            Range.LineUp();
            for (int i=0; i<200 && Enemy.Guns[1].Shot==0; i++) Tick();
            Verify(Enemy.Guns[1].Shot>0 && Vector2.Distance(ship.Ship.Position,Range.Brigs[1].Position)>55,
                "long opening shot");
            Verify(HitHull(7,Vector3.right,PatrolBattery.Strength) && !HitHull(7,Vector3.right,PatrolBattery.Strength)
                && Hull.Leaks==0 && HitHull(8,Vector3.right,PatrolBattery.Strength) && Hull.Leaks==1,"two hits to leak");

            // Keep the formation still for these gunnery checks. In a normal tick
            // the pilot would immediately move the blocking ship back to its slot.
            void GunsOnly(int ticks)
            {
                for (int i=0;i<ticks;i++)
                {
                    var before = new Ocean.Frame(ship.Ship);
                    ship.Ship.Seconds += dt;
                    for(int j=1;j<PatrolBrig.Count;j+=2) Range.StepWatch(j,ship.Ship,dt,Enemy);
                    Enemy.Step(this,before,new Ocean.Frame(ship.Ship),0,dt);
                }
            }
            for (int tier=0;tier<3;tier++)
            for (int side=-1;side<=1;side+=2)
            {
                Reset(0);
                Range.Step(ref ship.Ship,dt);
                Verify(Range.Engaged,"Jackal spotted");
                int id = tier*2+1;
                for (int i=1;i<PatrolBrig.Count;i+=2)
                {
                    ref var b = ref Range.Brigs[i];
                    b.Position = ship.Ship.Position + Vector2.right*(i==id ? -side*35 : 300+i*50);
                    b.Heading = b.Speed = b.TurnRate = 0;
                }
                ref var ally = ref Range.Brigs[(id+2)%PatrolBrig.Count];
                ally.Position = ship.Ship.Position + new Vector2(-side*20,5);
                ally.Heading = 90;
                int end = PatrolBattery.Start(tier+1);
                int fore = (side<0 ? (PatrolBattery.Start(tier)+end)/2 : end)-1;
                ref var gun = ref Enemy.Guns[fore];
                string label = $"tier {tier+1} {PatrolBattery.Label(fore)}";
                Verify(Range.ClearShot(ship.Ship.Position,id,0),"clear amidships");
                GunsOnly(210);
                for(int j=2;j<Range.Watch[id].Length;j++)
                {
                    var hand=Range.Watch[id][j];
                    if(hand.Role==PatrolRange.WatchRole.Rifleman)
                    {
                        Verify(hand.Gun<0 && hand.Action!=TaskAtSea.Gun && hand.InHand(false)==Item.Musket,
                            $"{label} rifleman {j} stayed on watch");
                        continue;
                    }
                    Verify(hand.Action==TaskAtSea.Gun && hand.Gun>=0 &&
                        PatrolBattery.Side(hand.Gun)==side && PatrolBattery.Tier(hand.Gun)==tier &&
                        (hand.Feet-PatrolBattery.Pivot(hand.Gun)).sqrMagnitude<2.2f*2.2f,
                        $"{label} hand {j} reached the battery at {hand.Feet}");
                }
                Verify(gun.Shot==0 && gun.Ready && gun.Traverse==0 && gun.Elevation==0,
                    "friendly across bow gun "+label);
                ally.Position = ship.Ship.Position + Vector2.up*100;
                for (int i=0;i<200 && gun.Shot==0;i++) GunsOnly(1);
                Verify(gun.Shot==1 && gun.Velocity.x*side>0,"resume against Jackal "+label);

                // A friendly moves in during the rolling broadside.
                ally.Position = ship.Ship.Position + Vector2.right*(-side*17);
                uint Shots()
                {
                    uint total = 0;
                    for (int i=PatrolBattery.Start(tier);i<end;i++) total+=Enemy.Guns[i].Shot;
                    return total;
                }
                uint fired = Shots();
                float lower = Mathf.Abs(gun.Elevation)/GunCycle.ElevationRate;
                float centre = Mathf.Abs(gun.Traverse)/GunCycle.TraverseRate;
                GunsOnly(Mathf.CeilToInt(PatrolBattery.Interval/dt)+1);
                Verify(Shots()==fired,"cancel covered volley "+label);
                GunsOnly(Mathf.CeilToInt(Mathf.Max(lower,centre)/dt)+1);
                Verify(gun.Traverse==0 && gun.Elevation==0,"stand down "+label);
                Verify(Shots()==fired,"hold fire behind ally "+label);
                // Leave the line of fire clear but remove the fore gunner.
                // Only the other pairs on II and III can resume the volley.
                ally.Position=ship.Ship.Position+Vector2.up*100;
                ref var casualty=ref Range.Watch[id][tier==0 ? 2 : PatrolRange.Gunner(fore)];
                casualty.Health.CannonHit(Vector3.right);
                casualty.Health.CannonHit(Vector3.right);
                // The remaining hands may have fired just before the casualty.
                // Allow the full reload and rolling interval before checking them.
                GunsOnly(Mathf.CeilToInt((GunCycle.Reload+PatrolBattery.Interval+1)/dt));
                Verify(gun.Shot==1 && (tier==0 ? Shots()==fired : Shots()>fired),"gunner loss "+label);
                Debug.Log($"Friendly cover {label}, no follow-up shots, return to rest {Mathf.Max(lower,centre):F2}s");
            }
            Reset(0);
            var muzzle = new Vector3(55,1,200);
            var shot = Vector3.left*GunCycle.Speed;
            ref var crossing = ref Range.Brigs[3];
            // Start clear with the bow just outside the lane. At 70 m/s
            // the shot reaches x=23 after only 0.46 s of escort motion.
            crossing.Position = new Vector2(23,185);
            crossing.Heading = 0;
            crossing.Speed = 8;
            float flight=GunCycle.Duration(muzzle.x,GunCycle.Speed);
            Verify(Range.ClearShot(ship.Ship.Position,1,0),"escort initially clear");
            Verify(!Range.ClearGunLane(1,muzzle,shot,0,flight),
                "escort crossing during flight");
            crossing.Heading = 180;
            Verify(Range.ClearGunLane(1,muzzle,shot,0,flight),"escort moving clear");
            Range.Brigs[0].Position = new Vector2(23,200);
            Verify(!Range.ClearGunLane(1,muzzle,shot,0,flight),"moored ally");
            Debug.Log("Patrol ally checks passed on both sides of all three tiers");
            CheckConcentratedFire();
            Respawn(LocalId,crew[LocalId]);
            Hull = new HullDamage();
            Range.Reset();
            Enemy = new PatrolBattery();
            Random.state = random;
        }
    }
}
