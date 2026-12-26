#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame.Gunnery
{
    public static class GunChecks
    {
        [MenuItem("Pirate Game/Checks/Gunnery")]
        public static void Run()
        {
            var limits = new GunCycle();
            limits.Aim(Vector2.one, 10);
            Require(limits.Traverse == 27 && limits.Elevation == GunCycle.MaxElevation, "Upper aim limits");
            limits.Aim(-Vector2.one, 10);
            Require(limits.Traverse == -27 && limits.Elevation == 0, "Lower aim limits");

            foreach (var ticks in new[] { 400, 320 })
            {
                var timer = new GunCycle { Remaining = ticks == 400 ? GunCycle.Reload : GunCycle.Reload*.8f };
                for (int step=1; step<ticks; step++) timer.Step(.02f);
                Require(!timer.Ready,"Locked until final reload tick");
                timer.Step(.02f);
                Require(timer.Ready,"Reload ends exactly on the final tick");
            }

            foreach (float elevation in new[] { 0f, 10.25f, 22f, GunCycle.MaxElevation })
            {
                var bore = Quaternion.Euler(-elevation, 90, 0);
                var muzzle = new Vector3(2,0,2) + Vector3.up * 1.3332f + bore * Vector3.forward * 1.53f;
                foreach (var sample in new[] { Vector2.zero, Vector2.right, Vector2.down })
                {
                    var expected = new GunCycle();
                    expected.Fire(muzzle, bore, sample);
                    var outcome = expected.Step(4);
                    Require(outcome == GunCycle.Impact.Water, "Open water");
                    foreach (float dt in new[] { 1f/15, 1f/60, 1f/144, .31f })
                    {
                        var shot = new GunCycle();
                        Require(shot.Fire(muzzle, bore, sample), "First shot");
                        Require(!shot.Fire(muzzle, bore, sample), "Double fire");
                        Require(Mathf.Abs(shot.Velocity.magnitude - GunCycle.Speed) < .001f, "Launch speed");
                        Require(Vector3.Angle(bore * Vector3.forward, shot.Velocity) <= GunCycle.SpreadDegrees + .001f, "Spread");
                        GunCycle.Impact result = GunCycle.Impact.None;
                        int ticks = 0;
                        while (ticks < 600 && shot.Flying)
                        {
                            Require(!shot.Ready, "No re-fire during a long flight");
                            result = shot.Step(dt);
                            ticks++;
                        }
                        Require(result == outcome && Vector3.Distance(shot.Position, expected.Position) < .001f, "Frame independent impact");
                        // High-angle misses can stay airborne longer than the reload.
                        if (ticks*dt < GunCycle.Reload-.001f) Require(!shot.Ready, "Early reload");
                        if (ticks*dt > GunCycle.Reload+.001f) Require(shot.Ready, "Reload during long flight");
                        shot.Step(GunCycle.Reload);
                        Require(shot.Ready && shot.Step(dt) == GunCycle.Impact.None, "Reload and single impact");
                    }
                }
            }
            CheckBores();
            CheckSharedBreaches();
            CheckSkips();
            CheckSplinters();
            CheckRecoil();
            CheckTrucks();
            for (int i = 0; i < GunBattery.Count; i++) CheckMount(i);
            Debug.Log("Gunnery checks passed");
        }

        static void CheckBores()
        {
            var battery = new GunBattery(null);
            var plan = new Refit();
            foreach (var (gun,diameter) in new[] { (Part.Light,.168f), (Part.Long,.215f), (Part.Heavy,.256f) })
            {
                plan.Fit(Refit.Gun(0),gun);
                battery.Fit(plan);
                var shot = new GunCycle();
                Require(battery.Launch(shot,0,0,0,null,Vector2.zero),"launch after refit");
                battery.Fit(new Refit());
                Require(shot.ShotRadius*2 == diameter,"calibre fixed at launch");
            }

            var hull = new HullDamage();
            ulong id = 0;
            const float r = HullDamage.SmallRadius;
            void Hit(float z, float radius = r, int section = 4) =>
                hull.Strike(++id,section,2,z,25,-2,1,-1,1,0,0,radius * PatrolRange.Radius / r);
            Hit(0);
            Hit(0);
            Hit(0,r*.8f);
            Require(hull.Cuts.Count==1 && hull.Leaks==1 && hull.Inflow==1.25f,"repeat and contained shots");
            Hit(r);
            var union = hull.Cuts[0].Breach;
            float expected = r*r*(4*Mathf.PI/3+Mathf.Sqrt(3)/2);
            Require(Mathf.Abs(union.Area-expected)<.00005f && hull.Leaks==1,"two intersecting circles");
            Require(Mathf.Abs(union.Submerged(0)-.5f)<.001f,"half-covered union");
            Hit(4*r,r,5);
            Require(hull.Leaks==2,"separate openings");
            Hit(2.5f*r);
            Require(hull.Leaks==1 && hull.Inflow==1.25f,"bridge across sections");
            Hit(0,1.2f*r);
            Require(hull.Leaks==1 && hull.Cuts[0].Breach.Area>expected,"larger shot over earlier cut");
        }

        static void CheckSharedBreaches()
        {
            var jackal = new HullDamage();
            var brig = new HullDamage();
            ulong id = 0;
            void Pair(float z, Part gun)
            {
                var radius = GunBattery.RadiusFor(gun);
                int section = HullDamage.Zone(2,z);
                jackal.Hit(++id,2,z,25,-1.48f,1,-.08f,1,0,0,radius);
                brig.Strike(id,section,2,z,25,-1.48f,1,-.08f,1,0,0,radius);
                Require(jackal.Cuts.Count == brig.Cuts.Count && jackal.Leaks == brig.Leaks &&
                    jackal.Inflow == brig.Inflow && jackal.Integrity == brig.Integrity, "same damage on both hulls");
            }
            Pair(.68f,Part.Light);
            Pair(1.1f,Part.Heavy);
            Require(jackal.Leaks==2,"distinct openings across sections");
            var chest = Inventory.Ship(0);
            void Repair(ulong sailor,int cut,float dt) =>
                jackal.Work(chest,sailor,1,HullDamage.Floor,.8f,HullDamage.Repair,dt,cut);
            Repair(1,1,1);
            Repair(2,2,1);
            Pair(.89f,Part.Long);
            Require(jackal.Leaks==1 && jackal.Sections[4].Worker==0 && jackal.Sections[5].Worker==0,
                "bridging hit interrupts both repairs");
            Repair(1,2,1);
            Repair(2,3,4);
            Require(jackal.Leaks==1 && chest.SupplyCount(Item.Planks)==20,"one worker across the connected hole");
            Repair(1,3,2);
            Require(jackal.Leaks==0 && jackal.Inflow==0 && chest.SupplyCount(Item.Planks)==19 &&
                jackal.Cuts.TrueForAll(c=>c.Patched && !c.Open),"aim across the union, one patch, one plank");
            Repair(2,1,4);
            Require(chest.SupplyCount(Item.Planks)==19,"stale target costs nothing");
            jackal.Hit(++id,2,1.1f,25,-1.48f,1,-.08f,1,0,0,GunBattery.RadiusFor(Part.Heavy));
            Require(jackal.Leaks==1 && jackal.Cuts.Count==3 && jackal.Cuts.TrueForAll(c=>c.Open && !c.Patched),
                "strike on a patched lobe reopens one breach");
            jackal.Work(chest,2,1,HullDamage.Floor,.08f,HullDamage.Repair,3);
            Require(jackal.Leaks==0 && chest.SupplyCount(Item.Planks)==18,"station seals entire breach");
        }

        static void CheckSplinters()
        {
            var reaction=new CrewReaction();
            var near=new Vector3(1.7f,.2f,0);
            var far=new Vector3(4.2f,0,0);
            void Burst(Vector3 p) => reaction.Hear(Vector3.zero,p,p,CrewReaction.Sound.Splinters);
            Burst(Vector3.right*6);
            Require(!reaction.Active,"Distant timber does not interrupt a watch");
            reaction.Hear(Vector3.zero,far,near,CrewReaction.Sound.Incoming);
            Require(reaction.Cause==CrewReaction.Sound.Incoming && reaction.Active,"Ball approaching the rail");
            Burst(-far);
            Require(reaction.Cause==CrewReaction.Sound.SplinterFlinch && reaction.Bearing==-90,"Outer flinch replaces a near miss");
            Burst(near);
            reaction.Step(.1f);
            float remaining=reaction.Remaining;
            Burst(-far);
            reaction.Hear(Vector3.zero,near,near,CrewReaction.Sound.Cannon);
            Require(reaction.Cause==CrewReaction.Sound.Splinters && reaction.Bearing==90 &&
                reaction.Remaining==remaining,"Nearby shards take priority over a second distant burst or report");
            reaction.Step(remaining);
            Require(!reaction.Timber && !reaction.Active,"Cover ends");
            reaction.Hear(Vector3.up*DeckLayout.Hold,near,near,CrewReaction.Sound.Splinters);
            Require(!reaction.Active,"High rail does not throw chips through the deck");
            reaction=new CrewReaction { Cause=CrewReaction.Sound.Wounded, Remaining=CrewReaction.Recovery };
            Burst(near);
            Require(reaction.Cause==CrewReaction.Sound.Wounded,"Wound recoil takes priority");
        }

        static void CheckRecoil()
        {
            float peak=0;
            for(int i=0;i<=24;i++)
                peak=Mathf.Max(peak,Mathf.Abs(GunLoading.SightKick(i*.01f)));
            Require(peak>.7f && peak<1.1f && GunLoading.SightKick(.24f)==0,"Brief sight impulse");
            foreach(float reach in new[]{GunBattery.Reach*.79f,GunBattery.Reach*.84f,GunBattery.Reach})
            foreach(bool crew in new[]{false,true})
            {
                float Travel(float t) => GunLoading.Travel(t,reach,crew);
                Require(Travel(0)==0 && Travel(.1f)>.3f && Travel(.24f)>Travel(.39f),"Breeching checks recoil");
                Require(Mathf.Abs(Travel(2)-Travel(GunLoading.SetDown))<.001f,"Carriage still during loading");
                if(crew) Require(Mathf.Abs(Travel(GunLoading.Lift)-reach-.24f)<.001f,"Working muzzle");
                Require(Travel(7)>Travel(7.5f) && Travel(7.5f)>Travel(7.78f),"Haul out");
                Require(Travel(GunCycle.Reload)==0 && Mathf.Abs(GunLoading.PitchKick(GunCycle.Reload))<.001f,
                    "Back on aim at readiness");
            }
        }

        // Exercise the actual combined truck meshes on port and starboard.
        // A change in a hull export must not pull the iron eyes off the rail.
        static void CheckTrucks()
        {
            var timer=new System.Diagnostics.Stopwatch();
            const int samples=60;
            for(int tier=0;tier<3;tier++)
            {
                var model=PatrolRange.Model(2*tier+1);
                try
                {
                    for(int gun=PatrolBattery.Start(tier);gun<PatrolBattery.Start(tier+1);gun++)
                    {
                        var source=model.Find(PatrolBattery.Label(gun)+" | trucks & breeching").GetComponent<MeshFilter>();
                        var bed=new GameObject("Test axle").transform;
                        bed.SetPositionAndRotation(PatrolBattery.Pivot(gun),GunBattery.Bore(PatrolBattery.Facing(gun),0,0));
                        source.transform.SetParent(bed,true);
                        var original=source.sharedMesh;
                        try
                        {
                            var trucks=new PatrolTrucks(source,bed);
                            var matrix=bed.worldToLocalMatrix*source.transform.localToWorldMatrix;
                            var rest=original.vertices;
                            trucks.Move(.71f,0);
                            var rolled=source.sharedMesh.vertices;
                            int fixedEyes=0,turned=0;
                            for(int i=0;i<rest.Length;i++)
                            {
                                var p=matrix.MultiplyPoint3x4(rest[i]);
                                var delta=matrix.MultiplyVector(rolled[i]-rest[i]);
                                if(Mathf.Abs(p.x)>.7f && p.z>.58f && Mathf.Abs(delta.z-.71f)<.002f) fixedEyes++;
                                if(p.y<-.63f && Mathf.Abs(p.x)<.59f && delta.y>.12f) turned++;
                            }
                            Require(fixedEyes>20 && turned>20,"Breeching anchored and trucks turning on gun "+gun);
                            timer.Start();
                            for(int i=0;i<samples;i++) trucks.Move(1.32f*(1-i/(samples-1f)),0);
                            timer.Stop();
                            var home=source.sharedMesh.vertices;
                            for(int i=0;i<rest.Length;i++)
                                Require(matrix.MultiplyVector(home[i]-rest[i]).sqrMagnitude<.000001f,"Truck returned to rest");
                        }
                        finally
                        {
                            if(source.sharedMesh!=original) Object.DestroyImmediate(source.sharedMesh);
                            Object.DestroyImmediate(bed.gameObject);
                        }
                    }
                }
                finally { Object.DestroyImmediate(model.gameObject); }
            }
            Debug.Log($"Moving patrol truck meshes, {PatrolBattery.Count*samples} updates in {timer.Elapsed.TotalMilliseconds:F1} ms (editor CPU)");
        }

        sealed class Plank : IShotTarget
        {
            public bool Sweep(Vector3 a, Vector3 b, float start, float end, out PatrolRange.Contact contact, float radius = PatrolRange.Radius)
            {
                contact = default;
                if (a.z >= 9 || b.z < 9) return false;
                float t = (9-a.z)/(b.z-a.z);
                contact = new PatrolRange.Contact { Kind = GunCycle.Impact.Wood,
                    Point = Vector3.Lerp(a,b,t), Time = Mathf.Lerp(start,end,t) };
                return true;
            }
        }

        static void CheckSkips()
        {
            GunCycle Fire(float height, float speed = GunCycle.Speed)
            {
                var shot = new GunCycle();
                shot.Fire(Vector3.up * (GunCycle.Sea + height), Quaternion.identity, Vector2.zero);
                shot.Velocity = Vector3.forward * speed;
                return shot;
            }
            var miss = Fire(.27f);
            Require(miss.Step(4) == GunCycle.Impact.Water && miss.Skipped && !miss.Flying, "One skip then sink");
            var snapshot = new GunBattery.State();
            miss.CopyMotion(ref snapshot);
            // Preserve the entry position for a splash even though confirmation
            // arrives after the ball has travelled the full underwater leg.
            var timed=Fire(.27f);
            float resolved=miss.FlightSeconds+(float)GunCycle.WaterTransit(snapshot.Velocity.magnitude);
            Require(timed.Step(resolved-.001f)==GunCycle.Impact.None &&
                timed.Step(.002f)==GunCycle.Impact.Water &&
                Vector3.Distance(timed.Position,snapshot.Position)<.002f,"Water entry and confirmation time");
            Require(snapshot.SkipTime > 0 && snapshot.SkipTime < miss.FlightSeconds &&
                Mathf.Abs(snapshot.SkipPoint.y - GunCycle.Sea) < .001f, "Intermediate splash retained");
            Require(miss.Sample(snapshot.SkipTime+.1f).y > GunCycle.Sea &&
                miss.Sample(snapshot.SkipTime-.1f).y > GunCycle.Sea, "Both arcs above water");
            foreach (float dt in new[] { 1f/144, .02f, .31f, 2 })
            {
                var shot = Fire(.27f);
                while (shot.Flying) shot.Step(dt);
                Require(shot.Skipped && Vector3.Distance(miss.Position,shot.Position) < .002f,
                    "Rebound independent of tick size");
                shot = Fire(.27f);
                var plank = new Plank();
                var result = GunCycle.Impact.None;
                while (shot.Flying) result = shot.Step(dt,plank);
                Require(result == GunCycle.Impact.Wood && shot.Skipped && !shot.Ready &&
                    shot.Velocity.magnitude < .85f * GunCycle.Speed && shot.Step(shot.Remaining,plank) == GunCycle.Impact.None,
                    "Single post-skip hit with energy loss");
                Require(shot.Fire(Vector3.zero,Quaternion.identity,Vector2.zero) && !shot.Skipped, "New shot clears skip");
            }
            foreach (var shot in new[] { Fire(2), Fire(.07f,12), Fire(-.01f) })
                Require(shot.Step(2) == GunCycle.Impact.Water && !shot.Skipped, "Steep, slow or submerged shot sinks");
            var p = new Vector3(-11,0,19);
            const float time = 2.5f, dtSample = .001f;
            var normal = Ocean.Normal(p,time,out float speed);
            var dx = Vector3.right * dtSample;
            float slope = (Ocean.Rise(p+dx,time)-Ocean.Rise(p-dx,time))/(2*dtSample);
            float rise = (Ocean.Rise(p,time+dtSample)-Ocean.Rise(p,time-dtSample))/(2*dtSample);
            Require(Mathf.Abs(slope + normal.x/normal.y) < .001f && Mathf.Abs(rise-speed) < .001f,
                "Local wave tangent and vertical motion");
        }

        static void CheckMount(int i)
        {
            var battery = new GunBattery(null);
            var feet = new Vector3(GunBattery.Side(i) * .51f, 0, GunBattery.Pivot(i).z);
            var take = new GunBattery.Request { Index = i, Kind = GunBattery.Action.Take };
            Require(!battery.Apply(1, Vector3.zero, take), "Too far");
            Require(!battery.Apply(1, feet + Vector3.up * DeckLayout.Hold, take), "Below deck");
            if (i % 2 == 1)
            {
                // Both bow guns are reachable here. Looking across the centreline selects the far one.
                var aisle = new Vector3(-.1f * GunBattery.Side(i),0,feet.z);
                Require(battery.Nearest(aisle) != i && battery.InRange(i,aisle),"Across the aisle");
            }
            Require(battery.Apply(1, feet, take), "Take " + GunBattery.Label(i));
            take.Turn++;
            Require(!battery.Apply(2, feet, take), "Second player denied");
            ref var gun = ref battery.Guns[i];
            var fire = new GunBattery.Request { Index = i, Turn = gun.Turn, Kind = GunBattery.Action.Fire,
                Traverse = gun.Traverse, Elevation = gun.Elevation };
            Require(!battery.Apply(2, feet, fire), "Wrong gunner");
            Require(battery.Apply(1, feet, fire), "First shot");
            Require(!battery.Apply(1, feet, fire), "No double fire");
            var aim = fire;
            aim.Kind = GunBattery.Action.Aim;
            aim.Traverse = 20;
            aim.Elevation = 4;
            var velocity = gun.Velocity;
            float reload = gun.Remaining;
            Require(!battery.Apply(2, feet, aim), "Only the gunner can re-aim");
            var tooHigh = aim;
            tooHigh.Elevation = GunCycle.MaxElevation + .1f;
            Require(!battery.Apply(1, feet, tooHigh), "Elevation limit on server");
            Require(battery.Apply(1, feet, aim), "Aim while shot is flying");
            Require(!battery.Apply(1, feet, fire) && gun.Traverse == 20 && gun.Elevation == 4,
                "Early shot cannot overwrite aim");
            Require(gun.Velocity == velocity && gun.Remaining == reload, "Shot and reload unaffected");
            battery.Release(1);
            take.Turn = gun.Turn;
            Require(battery.Apply(2, feet, take), "Handoff");
            battery.Step(2);
            Require(gun.Impact == GunCycle.Impact.Water && !gun.Ready, "Splash during reload");
            Require(battery.Guns[i ^ 1].Ready, "Other gun reload independent");
            aim.Turn = gun.Turn;
            aim.Traverse = 0;
            Require(battery.Apply(2, feet, aim), "New gunner can aim before reload ends");
            Require(reload==8f,"Eight second base reload");
            battery.Step(reload-2.125f);
            Require(!gun.Ready,"Reload still in progress");
            battery.Step(.125f);
            Require(gun.Traverse == 0 && gun.Elevation == 4, "Aim persists after reload");
            Require(gun.Ready && gun.Shot == 1, "Ready after reload");
            fire.Turn = gun.Turn;
            fire.Elevation = 0;
            Require(battery.Apply(2, feet, fire), "Low shot");
            battery.Step(4);
            Require(gun.Impact == GunCycle.Impact.Water && gun.Shot == 2, "Splash");
            battery.Release(2);
            take.Turn = gun.Turn;
            Require(battery.Apply(2, feet, take) && !battery.Apply(2, feet, fire), "Stale shot denied");
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new System.InvalidOperationException(message);
        }
    }
}
#endif
