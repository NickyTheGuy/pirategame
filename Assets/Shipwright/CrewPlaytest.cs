using System.Collections;
using UnityEngine;
using Unity.Netcode;
using PirateGame.Gunnery;

namespace PirateGame.Shipwright
{
    // Use -solo -crewTest or two -crewTest clients on a fresh -server -repairPreview.
    internal static class CrewPlaytest
    {
        static void Check(bool ok,string message)
        {
            if(ok) return;
            Debug.LogError("Crew test failed at "+message);
            Application.Quit(1);
            throw new System.InvalidOperationException(message);
        }

        internal static void Picture(DeckView view,string name,Vector3 from,Vector3 at,int width=1280)
        {
            if(!view) return;
            var camera=Camera.main;
            var eye=camera.transform;
            var save=new Pose(eye.position,eye.rotation);
            float angle=camera.fieldOfView;
            // This is an external shot. A resting first-person musket belongs
            // only in the player's own camera, not across the subject's hands.
            var grip=eye.Find("Firearm grip");
            bool visible=grip && grip.gameObject.activeSelf;
            try
            {
                if(visible) grip.gameObject.SetActive(false);
                eye.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
                camera.fieldOfView=57;
                view.Capture(name,width);
            }
            finally
            {
                camera.fieldOfView=angle;
                eye.SetPositionAndRotation(save.position,save.rotation);
                if(visible) grip.gameObject.SetActive(true);
            }
        }

        // Compare the actual impact points of neighbouring gunners on a
        // fresh mooring. No dispersion, damage or random draws in a forecast.
        static void CheckAimSpread(PatrolRange range)
        {
            range.Reset();
            range.Brigs[1].Position = new Vector2(0,500);
            range.LineUp();
            var battery = new GunBattery(range);
            var sea = new Ocean.Frame(new Sailing().Ship);
            var preview = range.PreviewShot();
            int pairs = 0, apart = 0;
            for (uint round = 0; round < 6; round++)
            {
                float? prior = null;
                for (int gun = 0; gun < 2; gun++)
                {
                    battery.Guns[gun].Shot = round;
                    var shot = new GunCycle();
                    if (!CrewAim.Find(battery,range,sea,gun,0,out var aim,new GunCycle(),preview) ||
                        !battery.Launch(shot,gun,aim.Angles.x,aim.Angles.y,sea,Vector2.zero) ||
                        shot.Step(8,preview)!=GunCycle.Impact.Wood || shot.Contact.Index!=0) continue;
                    float z = shot.Contact.Mark.Point.z;
                    if (prior.HasValue)
                    {
                        pairs++;
                        if (Mathf.Abs(prior.Value-z)>4) apart++;
                    }
                    prior = z;
                }
            }
            Check(pairs>=4 && apart>=4 && range.Timber(0).Cuts.Count==0,"hull coverage and clean forecast");
            Debug.Log($"PG-Test gunner spread passed: {apart}/{pairs} pairs over four metres apart");
        }

        static void Routes()
        {
            var hull=new HullDamage();
            var stores=Inventory.Ship(0);
            var crew=new Crew(4);
            var watch=new CrewWatch();
            var battery=new GunBattery(null);
            var h=crew.Offers[3];
            crew.Hire(h);
            crew.Assign(h,Duty.Shipwright);
            watch.Sync(crew,battery,hull);
            var home=watch.Poses[0].Feet;
            for(int j=0;j<6;j++)
            {
                bool reached=false;
                hull.Hit((ulong)j+1,HullDamage.Side(j)*2,HullDamage.Station(j),55);
                for(int t=0;t<1300;t++)
                {
                    watch.Step(crew,hull,stores,battery,null,default,.02f);
                    hull.Step(.02f);
                    if(j==0 && t==0)
                        Check(Mathf.Abs(Vector3.Distance(home,watch.Poses[0].Feet)/.02f-CrewWatch.SprintSpeed)<.01f,
                            "sprint to the leak");
                    if(hull.Sections[j].Worker!=0) reached=true;
                    if(hull.Sections[j].Patched && hull.Water==0 && watch.Poses[0].Feet.y==0 &&
                        watch.Poses[0].Action==TaskAtSea.Ready) break;
                }
                Check(reached && hull.Sections[j].Patched && hull.Water==0 && watch.Poses[0].Feet.y==0,
                    "route "+j+" at "+watch.Poses[0].Feet);
            }
            // A reassignment cancels active work and releases the repair lock immediately.
            hull.Hit(99,2,0,55);
            for(int t=0;t<500 && hull.Sections[4].Worker==0;t++)
                watch.Step(crew,hull,stores,battery,null,default,.02f);
            Check(hull.Sections[4].Worker!=0,"claimed leak");
            crew.Apply(CrewAction.StandBy,h.Id);
            watch.Sync(crew,battery,hull);
            Check(hull.Sections[4].Worker==0 && hull.Sections[4].Progress==0,"abandoned patch");
            Check(stores.SupplyCount(Item.Planks)==14 && stores.SupplyCount(Item.Linen)==20,"six completed patches");
            var bag=Inventory.Sailor();
            Check(Inventory.Move(stores,Inventory.PlankSlot,bag,DeckSession.FreePack),"take remaining planks");
            crew.Assign(h,Duty.Shipwright);
            watch.Sync(crew,battery,hull);
            bool bailed=false;
            for(int t=0;t<700;t++)
            {
                watch.Step(crew,hull,stores,battery,null,default,.02f);
                hull.Step(.02f);
                bailed|=watch.Poses[0].Action==TaskAtSea.Bail;
                Check(hull.Sections[4].Worker==0 && hull.Leaks==1,"hire cannot patch without planks");
            }
            Check(bailed && Inventory.Move(bag,DeckSession.FreePack,stores,Inventory.PlankSlot,true),"bail until restocked");
            for(int t=0;t<700 && hull.Leaks>0;t++)
                watch.Step(crew,hull,stores,battery,null,default,.02f);
            Check(hull.Leaks==0 && stores.SupplyCount(Item.Planks)==0,"resume on final plank");
            Debug.Log("All six crew repair routes and resupply passed");
            Check(Inventory.Move(bag,DeckSession.FreePack,stores,Inventory.PlankSlot),"restock for critical");
            int supply=stores.SupplyCount(Item.Planks);
            hull.Hit(100,2,0,25,HullDamage.Waterline,.98f,.03f);
            var opening=hull.Openings[4][0];
            Check(opening.Critical,"critical route");
            for(int t=0;t<1400 && hull.Leaks>0;t++)
            {
                watch.Step(crew,hull,stores,battery,null,default,.02f);
                hull.Step(.02f);
            }
            Check(opening.Patched && opening.Boards==3 && hull.Inflow==0 && !hull.Lost &&
                stores.SupplyCount(Item.Planks)==supply-3,"hired hand completes a critical repair");
            Debug.Log("PG-Test hired critical repair passed");
        }

        // Run synchronously before hiring the live crew. Reuse the test range
        // and restore the voyage and spread sequence before handing it back.
        static void GunnerDrill(PatrolRange range)
        {
            var saved = Random.state;
            try
            {
                CheckAimSpread(range);
                foreach (string trial in new[] { "bow", "stern", "roll", "canvas", "turn" })
                {
                    range.Reset();
                    range.Brigs[1].Position = new Vector2(0, 500);
                    Random.InitState(111);
                    var crew = new Crew(5);
                    var hand = crew.Offers[1];
                    crew.Hire(hand);
                    crew.Assign(hand, Duty.Gunner);
                    var watch = new CrewWatch();
                    var hull = new HullDamage();
                    var stores = Inventory.Ship(0);
                    var battery = new GunBattery(range);
                    watch.Sync(crew, battery, hull);
                    var sail = new Sailing();
                    // Put the centre beyond the traverse limit of both port guns.
                    if (trial == "bow") sail.Ship.Position.y = 26;
                    if (trial == "stern") sail.Ship.Position.y = -26;
                    if (trial == "roll") sail.Ship.Position.x = -14;
                    const float dt = .02f;
                    float first = -1;
                    int station = -1;
                    uint turn = 0;
                    bool switched = false, aimed = false, crossedEarly=false;
                    float interrupted=0;
                    var previous = new GunBattery.State[GunBattery.Count];
                    // Allow a target to roll out of sight at reload completion.
                    // Stop as soon as three rounds and a hull strike are seen.
                    bool struck=false;
                    for (int t = 0; t*dt < 8+3*battery.ReloadTime; t++)
                    {
                        sail.Step(dt);
                        ref var ship = ref sail.Ship;
                        range.Step(ref ship, dt);
                        battery.Step(dt);
                        var frame = ship;
                        float elapsed = ship.Seconds - first;
                        // Briefly lose the bearing across reload completion, then
                        // present the other broadside for the rest of the drill.
                        if (trial == "turn" && first >= 0)
                        {
                            if (elapsed > battery.ReloadTime-.2f && elapsed < battery.ReloadTime+.72f) frame.Heading = 90;
                            if (elapsed > battery.ReloadTime+1.8f) frame.Heading = 180;
                        }
                        if (trial == "canvas") frame.Motion.z = -23;
                        watch.Step(crew, hull, stores, battery, range, new Ocean.Frame(frame), dt);
                        for (int i = 0; i < GunBattery.Count; i++)
                        {
                            var gun = battery.Guns[i];
                            float yaw = Mathf.Abs(gun.Traverse - previous[i].Traverse);
                            float pitch = Mathf.Abs(gun.Elevation - previous[i].Elevation);
                            if (t > 0)
                            {
                                float step = dt * (float)hand.Rate(Duty.Gunner);
                                Check(yaw <= step * GunCycle.TraverseRate + .001f &&
                                    pitch <= step * GunCycle.ElevationRate + .001f, "barrel jumped");
                                aimed |= yaw + pitch > .01f;
                            }
                            if(previous[i].Owner!=0 && gun.Remaining>0 && gun.Turn!=previous[i].Turn)
                            {
                                Check(trial=="turn" && i==station && elapsed>battery.ReloadTime+1.8f &&
                                    GunLoading.CanCross(gun.Remaining,battery.ReloadTime),"left a viable reload or push");
                                crossedEarly=true;
                                interrupted=gun.Remaining;
                            }
                            if(crossedEarly && i==station)
                                Check(gun.Remaining==interrupted,"unattended gun loaded itself");
                            if (gun.Shot > 0 && station < 0)
                            {
                                station = i;
                                turn = gun.Turn;
                                first = ship.Seconds;
                            }
                            if(gun.Shot!=previous[i].Shot)
                                Debug.Log($"Gunner {trial} at {ship.Seconds:F2}s, station {i}, shot {gun.Shot}");
                            if (i >= 2 && gun.Shot > 0) switched = true;
                            previous[i] = gun;
                        }
                        if (trial == "turn" && station >= 0 && elapsed < battery.ReloadTime+1.8f)
                            Check(battery.Guns[station].Turn == turn, "abandoned brief gap");
                        struck|=range.Brigs[0].Health<100;
                        if (trial=="turn" && switched) break;
                        if (trial!="turn" && trial!="canvas" && station>=0 && struck && battery.Guns[station].Shot>=3) break;
                    }
                    Check(aimed && station >= 0, trial + " aimed shot");
                    ref var brig = ref range.Brigs[0];
                    if (trial == "turn") Check(switched && crossedEarly, "changed broadside before an unproductive reload");
                    else if (trial == "canvas")
                        Check(brig.Fore.Hits + brig.ForeTop.Hits + brig.Aft.Hits + brig.MainTop.Hits > 0, "sail fallback");
                    else
                        Check(station == (trial == "stern" ? 1 : 0) && battery.Guns[station].Shot >= 3 &&
                            struck, $"{trial} repeated hull shots, gun {station}, {battery.Guns[station].Shot} rounds, " +
                            $"hit {struck}, generation {brig.Generation}, foundered at {brig.FounderedAt}");
                }
                Debug.Log("Gunner drill passed: off-centre hits, tracking, reloads, canvas and switching sides");
            }
            finally { range.Reset(); Random.state = saved; }
        }

        internal static IEnumerator Run(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(1.2f);
            bool first=deck.IsSolo || NetworkManager.Singleton.LocalClientId==1;
            float WaitLimit() => Time.realtimeSinceStartup+12;
            float limit=WaitLimit();
            while(!deck.CrewReady && Time.realtimeSinceStartup<limit) yield return null;
            Check(deck.CrewReady,"manifest");
            var crew=deck.Hands;
            var roster=crew.Roster;
            var dock=deck.Shipyard;
            if(deck.IsSolo) { Routes(); GunnerDrill(deck.Range); }
            if(deck.IsSolo && view)
            {
                dock.Toggle();
                // Use the player's dimensions even when the test runs in a hidden window.
                var settings=dock.Settings;
                var target=new RenderTexture(Screen.width,Screen.height,24);
                target.Create();
                settings.targetTexture=target;
                IEnumerator CaptureMenu(string name) => RefitPlaytest.Capture(settings.targetTexture,name);
                yield return CaptureMenu("CrewFirstOpen");
                var menu=dock.Menu;
                void Click(int x,int y) { menu.Click(x,y); dock.Panel.Refresh(); }
                Click(620,46);
                for(int i=0;i<4;i++)
                {
                    Click(125,285+i*111);
                    yield return CaptureMenu("Recruit"+i);
                }
                Click(125,397);
                Click(1100,722);
                Click(1100,490);
                Click(224,201);
                Click(125,516);
                Click(1100,722);
                Click(1100,412);
                yield return CaptureMenu("Orders");
                dock.Toggle();
                yield return null;
                dock.Toggle();
                Check(dock.IsOpen && dock.Menu.ManagingCrew,"reopen crew menu");
                yield return CaptureMenu("OrdersReopened");
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-menuResize")>=0)
                {
                    var small=new RenderTexture(960,540,24);
                    small.Create();
                    settings.targetTexture=small;
                    yield return CaptureMenu("OrdersSmall");
                    settings.targetTexture=target;
                    yield return CaptureMenu("OrdersRestored");
                    small.Release();
                    Object.Destroy(small);
                }
                dock.Toggle();
                settings.targetTexture=null;
                target.Release();
                Object.Destroy(target);
            }
            else
            {
                // Race for the same hire, then give different players control of each worker.
                if(roster.Count==0) deck.GiveOrder(CrewAction.Hire,crew.Offers[1].Id);
                limit=WaitLimit();
                while(roster.Count<1 && Time.realtimeSinceStartup<limit) yield return null;
                Check(roster.Count>=1 && roster[0].Specialty==Duty.Gunner,"first hire");
                if(roster.Count==1) deck.GiveOrder(CrewAction.Hire,crew.Offers[2].Id);
                limit=WaitLimit();
                while(roster.Count<2 && Time.realtimeSinceStartup<limit) yield return null;
                Check(roster.Count==2,"last berth");
                if(!deck.IsSolo && view)
                {
                    dock.Toggle();
                    Check(dock.IsOpen && dock.Menu.ManagingCrew,"online crew panel");
                    dock.Menu.Click(76,210);
                    dock.Menu.Click(95,first ? 270 : 343);
                    dock.Menu.Click(1104,first ? 490 : 409);
                    dock.Panel.Refresh();
                    yield return new WaitForSeconds(.35f);
                    dock.Toggle();
                }
                else
                {
                    if(first) deck.GiveOrder(CrewAction.Fire,roster[0].Id);
                    if(!first || deck.IsSolo) deck.GiveOrder(CrewAction.Repair,roster[1].Id);
                }
                // A graphical client can finish loading seconds after a headless peer.
                limit=WaitLimit();
                while((roster[0].Order!=Duty.Gunner || roster[1].Order!=Duty.Shipwright) &&
                      Time.realtimeSinceStartup<limit) yield return null;
            }
            deck.GiveOrder(CrewAction.Hire,crew.Offers[3].Id);
            yield return new WaitForSeconds(.35f);
            Check(roster.Count==2 && roster[0].Order==Duty.Gunner && roster[1].Order==Duty.Shipwright,"shared orders and limit");
            int human=deck.IsSolo ? deck.NearbyGun : -1;
            if(deck.IsSolo)
            {
                Check(human>=0,"human berth");
                deck.GunCommand(human,GunBattery.Action.Take);
                Check(deck.LocalGun==human,"human gun");
            }
            if(deck.IsSolo) deck.HitHull(159,new Vector3(2,-1.59f,.08f),55);
            Check(deck.Hull.Leaks>0,"test breach");
            var until=Time.time+38;
            bool fired=false,hit=false,worked=false,bailed=false,gunPhoto=false;
            int post=-1;
            uint firstTurn=0;
            bool repeated=false;
            float last=0;
            while(Time.time<until)
            {
                var poses=deck.Watch.Poses;
                if(deck.IsSolo) Check(deck.LocalGun==human,"human keeps gun");
                if(Time.time>last+3)
                {
                    last=Time.time;
                    Debug.Log($"Watch {poses[0].Action} {poses[0].Feet} / {poses[1].Action} {poses[1].Feet} water={deck.Hull.Water:F2}");
                }
                foreach(var p in poses)
                {
                    if(p.Action==TaskAtSea.Repair && !worked)
                    {
                        worked=true;
                        if(view) yield return new WaitForSeconds(.32f);
                        Picture(view,"CrewRepair",new Vector3(.62f,-1,1.61f),p.Feet+Vector3.up*.91f+Vector3.right*.28f);
                    }
                    if(p.Action==TaskAtSea.Bail && !bailed)
                    {
                        bailed=true;
                        if(view) yield return new WaitForSeconds(.31f);
                        Picture(view,"CrewBail",new Vector3(.93f,-1,2.91f),p.Feet+Vector3.up*.77f+Vector3.right*.24f);
                    }
                    if(p.Action==TaskAtSea.Gun && !gunPhoto)
                    {
                        gunPhoto=true;
                        if(view) yield return new WaitForSeconds(.38f);
                        Picture(view,"CrewGunner",new Vector3(-Mathf.Sign(p.Feet.x)*1.1f,1.64f,p.Feet.z-1.94f),
                            p.Feet+new Vector3(Mathf.Sign(p.Feet.x)*.44f,.91f,0));
                    }
                }
                for(int i=0;i<GunBattery.Count;i++)
                {
                    var g=deck.Battery.Guns[i];
                    if(g.Shot==0) continue;
                    if(!fired) { post=i; firstTurn=g.Turn; fired=true; }
                    if(!repeated && i==post)
                    {
                        Check(g.Owner!=0 && g.Turn==firstTurn,"same gun through first reload");
                        repeated=g.Shot>=2;
                    }
                }
                foreach(var brig in deck.Range.Brigs) if(brig.Health<100) hit=true;
                if(repeated && hit && worked && bailed && deck.Hull.Water==0 && deck.Hull.Leaks==0) break;
                yield return null;
            }
            Check(repeated && hit,"two live shots from the same station");
            Check(worked && bailed && deck.Hull.Water==0 && deck.Hull.Leaks==0,"patch and bail");
            if(deck.IsSolo) deck.GunCommand(human,GunBattery.Action.Leave);
            if(first) deck.GiveOrder(CrewAction.StandBy,roster[0].Id);
            limit=WaitLimit();
            while(roster[0].Order!=Duty.Auto && Time.realtimeSinceStartup<limit) yield return null;
            yield return new WaitForSeconds(.25f);
            Check(roster[0].Order==Duty.Auto,"stand by");
            foreach(var gun in deck.Battery.Guns) Check(gun.Owner==0,"release");
            if(deck.IsSolo)
            {
                deck.GiveOrder(CrewAction.Fire,roster[0].Id);
                deck.GiveOrder(CrewAction.Fire,roster[1].Id);
                float deadline=Time.time+18;
                int held=0;
                while(Time.time<deadline && held<2)
                {
                    yield return null;
                    held=0;
                    foreach(var gun in deck.Battery.Guns) if(gun.Owner!=0) held++;
                }
                Check(held==2,"independent gunners");
                deck.GiveOrder(CrewAction.Release,roster[0].Id);
                deck.GiveOrder(CrewAction.Release,roster[0].Id);
                Check(roster.Count==0,"dismiss");
                foreach(var gun in deck.Battery.Guns) Check(gun.Owner==0,"dismiss releases cannon");
                deck.GiveOrder(CrewAction.Hire,crew.Offers[3].Id);
                deck.GiveOrder(CrewAction.Hire,crew.Offers[0].Id);
                yield return new WaitForSeconds(.8f);
                Picture(view,"CrewAboard",new Vector3(0,1.57f,-5.32f),new Vector3(0,1,-2.1f));
                var sea=deck.Sea;
                var brig=deck.Range.Brigs[0].At(sea.Time);
                Vector3 OnBrig(Vector3 p) => sea.ToDeck(brig.position+brig.rotation*p);
                Picture(view,"BritishWatch",OnBrig(new Vector3(10.06f,3.46f,-1.63f)),OnBrig(new Vector3(1,1,-2.12f)));
            }
            Debug.Log("Crew test passed: two hires, cannon hit, repair, bail and stand by");
            Application.Quit();
        }
    }
}
