using System.Collections;
using UnityEngine;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    // -sailTest exercises all the cloth meshes in solo, then uses normal crew
    // commands and dispersed shots in both solo and the two-client test.
    internal static class SailPlaytest
    {
        static bool Across(PatrolRange range, int panel, Vector2 uv, float t, out PatrolRange.Contact hit,int index=0)
        {
            var cloth = range.Canvas(panel,index);
            var pose = range.Brigs[index].At(t);
            var p = pose.position + pose.rotation * cloth.Sample(uv.x,uv.y);
            Vector3 du = cloth.Sample(uv.x+.01f,uv.y)-cloth.Sample(uv.x-.01f,uv.y);
            Vector3 dv = cloth.Sample(uv.x,uv.y+.01f)-cloth.Sample(uv.x,uv.y-.01f);
            var d = pose.rotation * Vector3.Cross(du,dv).normalized * .82f;
            return range.Sweep(p+d,p-d,t,t,out hit) && hit.Kind == GunCycle.Impact.Canvas && hit.Panel == panel && hit.Index==index;
        }

        internal static bool Cut(PatrolRange range, int panel, int stage, float t,int index=0)
        {
            var start = stage switch
            {
                1 => new Vector2(.36f,.43f),
                2 => new Vector2(.73f,.61f),
                3 => new Vector2(.54f,.23f),
                _ => new Vector2(.8f,.78f)
            };
            for (int n=0; n<91; n++)
            {
                var uv = n==0 ? start : new Vector2(.1f+n%10*.085f,.1f+n/10*.09f);
                if (!Across(range,panel,uv,t,out var hit,index)) continue;
                range.Apply(hit);
                if (stage == 1 && Across(range,panel,uv,t,out _,index)) return false;
                return true;
            }
            return false;
        }

        static void Picture(DeckSession deck, DeckView view, string name, Vector3 from, Vector3 look, float fov,
            GunEffects effects = null)
        {
            if (!view) return;
            var camera = Camera.main;
            var eye = camera.transform;
            var save = new Pose(eye.position,eye.rotation);
            var angle = camera.fieldOfView;
            var sea = deck.Sea;
            var pose = deck.Range.Brigs[0].At(sea.Time);
            var rotation = Quaternion.Inverse(sea.Rotation)*pose.rotation;
            eye.SetPositionAndRotation(sea.ToDeck(pose.position)+rotation*from,rotation*Quaternion.LookRotation(look-from));
            camera.fieldOfView = fov;
            if (effects) effects.Draw(eye,sea);
            view.Capture(name);
            camera.fieldOfView = angle;
            eye.SetPositionAndRotation(save.position,save.rotation);
        }

        // A five-second, ship-relative close-up isolates the flutter from wave motion.
        internal static IEnumerator Flag(DeckSession deck, DeckView view)
        {
            Time.captureFramerate = 25;
            yield return new WaitForSeconds(1);
            yield return CheckFlags(deck,view,true);
            Application.Quit();
        }

        internal static IEnumerator CheckFlags(DeckSession deck,DeckView view,bool film=false)
        {
            var flags=new System.Collections.Generic.List<MeshFilter>();
            foreach (var m in deck.GetComponentsInChildren<MeshFilter>())
                if ((m.name.StartsWith("Ensign") && m.name.EndsWith("1707")) || m.name.StartsWith("Pennant"))
                    flags.Add(m);
            flags.Add(view.Ship.Find("Swallowtail").GetComponent<MeshFilter>());
            var unique=new System.Collections.Generic.HashSet<Mesh>();
            var start=flags.ConvertAll(f=>f.sharedMesh.vertices);
            foreach(var flag in flags)
                if (!unique.Add(flag.sharedMesh)) { Fail("shared flag mesh"); yield break; }
            if (flags.Count!=2*Shipwright.PatrolBrig.Count+1) { Fail("flag inventory "+flags.Count); yield break; }
            if (film)
            {
                for(int frame=0;frame<125;frame++)
                {
                    yield return new WaitForEndOfFrame();
                    Picture(deck,view,$"Ensign{frame:000}",new(9,5,-15.8f),new(0,4.35f,-12.4f),26);
                    if (frame==20) Check();
                }
            }
            else
            {
                yield return new WaitForSeconds(.8f);
                Check();
            }
            void Check()
            {
                for(int i=0;i<flags.Count;i++)
                {
                    var mesh=flags[i].sharedMesh;
                    var uv=mesh.uv;
                    var points=mesh.vertices;
                    float movement=0;
                    bool pinned=false;
                    for (int j=0;j<points.Length;j++)
                    {
                        float distance=flags[i].transform.TransformVector(points[j]-start[i][j]).magnitude;
                        if (uv[j].x<.001f)
                        {
                            pinned=true;
                            if (distance>.001f) { Fail("loose hoist "+flags[i].name); return; }
                        }
                        if (uv[j].x>.99f) movement=Mathf.Max(movement,distance);
                    }
                    if (!pinned || movement<.01f || movement>14)
                    { Fail($"flag motion {flags[i].name} {movement}"); return; }
                }
                Debug.Log($"Flag test passed on {flags.Count} pinned moving flags");
            }
        }

        static bool Aim(DeckSession deck, int mount, out float yaw, out float pitch)
        {
            var shot = new GunCycle();
            var launch = deck.AuthorityFrame;
            for (int j=0; j<12; j++)
            {
                float z = -3.9f + (j%2==0 ? 1 : -1)*j*.41f;
                yaw = Mathf.Atan2(-GunBattery.Side(mount)*(z-GunBattery.Pivot(mount).z),36)*Mathf.Rad2Deg;
                for (pitch=GunCycle.MaxElevation; pitch>12; pitch-=.7f)
                {
                    bool ready = true;
                    bool last = deck.Range.Brigs[mount/2].Aft.Hits==3;
                    foreach (var offset in Offsets)
                    {
                        shot.Remaining = 0;
                        deck.Battery.Launch(shot,mount,yaw,pitch,launch,offset);
                        if (shot.Step(3,deck.Range) != GunCycle.Impact.Canvas || shot.Contact.Panel != 3)
                        { ready=false; break; }
                        if (last) break; // Narrow strips can be smaller than the spread.
                    }
                    if (ready) return true;
                }
            }
            yaw=pitch=0;
            return false;
        }
        static readonly Vector2[] Offsets = { Vector2.zero, Vector2.left, Vector2.right, Vector2.up, Vector2.down };

        internal static IEnumerator Run(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(1);
            var range = deck.Range;
            if (deck.IsSolo)
            {
                if (view)
                {
                    // Equal camera distance, three bores and a pair of offset long-gun strikes.
                    float t = deck.AuthorityFrame.Time;
                    var pose = range.Brigs[0].At(t);
                    var side = pose.rotation*Vector3.right;
                    foreach (var (z,gun) in new[] { (-2.45f,Shipwright.Part.Light),(-1.83f,Shipwright.Part.Long),
                        (-1.04f,Shipwright.Part.Heavy),(-.54f,Shipwright.Part.Long),(-.35f,Shipwright.Part.Long) })
                    {
                        float radius = GunBattery.RadiusFor(gun);
                        var p = pose.position+pose.rotation*new Vector3(0,-.45f,z);
                        if (!range.Sweep(p+side*5,p,t,t,out var hit,radius) || hit.Kind!=GunCycle.Impact.Wood)
                        { Fail($"calibre comparison at {z} ({hit.Kind})"); yield break; }
                        range.Apply(hit,1,radius);
                    }
                    yield return new WaitForEndOfFrame();
                    Picture(deck,view,"ShotSizes",new(6.1f,-.45f,-1.38f),new(3,-.45f,-1.38f),34);
                    range.Reset();
                }
                for (int stage=0; stage<=4; stage++)
                {
                    float t=deck.AuthorityFrame.Time;
                    for (int p=1;p<=4;p++)
                    {
                        if (stage>0 && !Cut(range,p,stage,t)) { Fail($"cut {p}/{stage}"); yield break; }
                        if (range.Brigs[0].Cloth(p).Hits!=stage || range.Brigs[1].Cloth(p).Hits!=0)
                        { Fail("cloth independence"); yield break; }
                    }
                    yield return null;
                    Picture(deck,view,"Sail"+(100-stage*25),new(34,10,17),new(0,7.4f,0),33);
                }
                for (int p=1; p<=4; p++)
                    if (Across(range,p,new(.3f,.45f),deck.AuthorityFrame.Time,out _))
                    { Fail("destroyed cloth"); yield break; }
                float sinkAt = deck.AuthorityFrame.Time;
                CannonPlaytest.Flood(ref range.Brigs[0], sinkAt);
                var station = new Sailing.State { Seconds = sinkAt+Shipwright.PatrolBrig.ResetSeconds+.1f };
                range.Step(ref station,.02f);
                for (int p=1; p<=4; p++)
                    if (range.Brigs[0].Generation != 1 || range.Brigs[0].Cloth(p).Health != 100 ||
                        !Across(range,p,new(.36f,.43f),station.Seconds,out _))
                    { Fail("restored canvas " + p); yield break; }
                // Strike three different sections so the centre plank is still fresh.
                for (int k=0; k<3; k++)
                {
                    float t = deck.AuthorityFrame.Time;
                    var pose = range.Brigs[0].At(t);
                    var centre = pose.position+pose.rotation*new Vector3(0,k==1 ? .29f : -.45f,k==0 ? -3.35f : -.63f+(k-1)*2.17f);
                    if (!range.Sweep(centre+pose.rotation*Vector3.right*5,centre,t,t,out var hit) ||
                        hit.Kind != GunCycle.Impact.Wood) { Fail($"planking {k} {hit.Kind} {hit.Mark.Point}"); yield break; }
                    range.Apply(hit);
                }
                yield return null;
                Picture(deck,view,"HullScars",new(9.7f,1.1f,-.2f),new(3,-.12f,-.65f),32);
                Picture(deck,view,"SplitPlank",new(4.7f,.57f,-1.45f),new(3,.29f,-.63f),35);
                bool Probe(int index, float z, out PatrolRange.Contact contact, float end=2.46f)
                {
                    float t = deck.AuthorityFrame.Time;
                    var pose = range.Brigs[index].At(t);
                    var centre = pose.position + pose.rotation * new Vector3(0,.29f,z);
                    var side = pose.rotation * Vector3.right;
                    return range.Sweep(centre+side*4,centre+side*end,t,t,out contact);
                }
                if (!Probe(0,-.63f,out var again) || again.Kind != GunCycle.Impact.Wood)
                { Fail("first hit must still stop a ball"); yield break; }
                range.Apply(again);
                yield return null;
                if (Probe(0,-.63f,out _) || !Probe(0,-.1f,out _) || !Probe(1,-.63f,out _) ||
                    range.Brigs[0].Health>=100 || range.Brigs[1].Health!=100)
                { Fail("open bore, rim or other brig"); yield break; }
                if (!Probe(0,-.63f,out var through,-4) || through.Mark.Point.x>=2.46f)
                { Fail("solid object behind breach"); yield break; }
                Picture(deck,view,"OpenPlank",new(4.7f,.57f,-1.45f),new(3,.29f,-.63f),35);
                range.Reset();
                if (!Probe(0,-.63f,out _)) { Fail("restored planks"); yield break; }
                Debug.Log("Plank test passed: first hit stops, second opens, rim and other brig solid, reset");
                if (view)
                {
                    // Reproduce a low strike just clear of the actual wave crest.
                    float t=deck.AuthorityFrame.Time;
                    var pose=range.Brigs[0].At(t);
                    var p=pose.position+pose.rotation*new Vector3(3,0,1.4f);
                    p.y=Ocean.Level+Ocean.Rise(p,t)+.13f;
                    if (!range.Sweep(p+Vector3.right,p-Vector3.right*1.6f,t,t,out var low) ||
                        low.Kind!=GunCycle.Impact.Wood) { Fail("waterline contact"); yield break; }
                    range.Apply(low);
                    var effect=new GameObject("Waterline test").AddComponent<GunEffects>();
                    effect.Impact(low.Point,Vector3.left*GunCycle.Speed,low.Kind,low.Normal);
                    yield return new WaitForSeconds(.14f);
                    Picture(deck,view,"PlankImpact",new(7.4f,.4f,2.4f),low.Mark.Point,38,effect);
                    Object.Destroy(effect.gameObject);
                    range.Reset();
                }
                Debug.Log("Sail models passed: 16 cuts, projectile passage, wood and reset");
                if (view)
                {
                    // Fire twice at the same dry planks on the player's own hull.
                    var aim = new Vector3(0,-.55f,-.1f);
                    for (int shot=0; shot<2; shot++)
                    {
                        var frame = deck.AuthorityFrame;
                        if (!range.JackalHull.Sweep(frame.ToWorld(aim+Vector3.right*5),frame.ToWorld(aim),frame.Time,frame.Time,out var own) ||
                            own.Kind != GunCycle.Impact.Wood) { Fail($"Jackal planking {shot}"); yield break; }
                        var p = own.Mark.Point;
                        deck.HitHull((ulong)(700+shot),p,25,1,2,own.Mark.Normal);
                        yield return new WaitForEndOfFrame();
                        yield return new WaitForEndOfFrame();
                        if (deck.Hull.Cuts[0].Open != (shot==1)) { Fail("Jackal dent or hole"); yield break; }
                        string name = shot==0 ? "JackalDent" : "JackalOpen";
                        Shipwright.CrewPlaytest.Picture(view,name,p+new Vector3(.85f,.16f,-.42f),p);
                        Shipwright.CrewPlaytest.Picture(view,name+"Hold",p+new Vector3(-1.1f,.12f,.35f),p);
                    }
                }
            }

            int mount = deck.NearbyGun;
            if (mount<0) { Fail("spawn"); yield break; }
            int target = mount/2;
            deck.GunCommand(mount,Action.Take);
            yield return new WaitForSeconds(.5f);
            float deadline = Time.time+54;
            var guns = deck.Battery.Guns;
            while (Time.time<deadline && range.Brigs[target].Aft.Hits<4)
            {
                if (!guns[mount].Ready || !Aim(deck,mount,out float yaw,out float pitch))
                { yield return new WaitForSeconds(.12f); continue; }
                deck.GunCommand(mount,Action.Fire,yaw,pitch);
                yield return new WaitForSeconds(1.75f);
                if (view && range.Brigs[target].Aft.Hits == 3) view.Capture("SailVolley");
                Debug.Log($"Sail volley {target} {guns[mount].Impact} aft={range.Brigs[target].Aft.Health}");
            }
            while (!deck.IsSolo && range.Brigs[target^1].Aft.Hits<4 && Time.time<deadline+5) yield return null;
            for (int i=0; i<range.Brigs.Length; i++)
            {
                var brig = range.Brigs[i];
                if (brig.Aft.Hits != (i>=2 || deck.IsSolo && i!=target ? 0 : 4) || brig.Fore.Hits+brig.Jib.Hits != 0 ||
                    brig.Health != 100 || brig.Flow != 0 || range.HullAt(i).Cuts.Count != 0)
                { Fail("volley or snapshot"); yield break; }
            }
            Debug.Log("Sail test passed: live shots, independent rigs and undamaged hulls");
            Application.Quit();
        }

        static void Fail(string detail)
        {
            Debug.LogError("Sail test failed at " + detail);
            Application.Quit(1);
        }
    }
}
