using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckBroadside()
        {
            const float dt = .02f;
            var random = Random.state;
            Random.InitState(728);
            var ship = new Sailing();
            void Reset(float time)
            {
                Range.Reset();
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
                Range.Step(ref ship.Ship,dt);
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

            int breached=0, flooded=0;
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
                float[] last = { -10,-10,-10,-10 };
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
                            Verify(time-last[i]>=GunCycle.Reload-.002f,"reload");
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
                if (Hull.Water > 0) flooded++;
            }
            Debug.Log($"Patrol damage in 20 passes: {breached} breached, {flooded} took water");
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
            Hull = new HullDamage();
            Range.Reset();
            Enemy = new PatrolBattery();
            Random.state = random;
        }
    }
}
