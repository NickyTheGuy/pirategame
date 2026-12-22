using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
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

        static void Picture(DeckView view,string name,Vector3 from,Vector3 at)
        {
            if(!view) return;
            var camera=Camera.main;
            var eye=camera.transform;
            var save=new Pose(eye.position,eye.rotation);
            float angle=camera.fieldOfView;
            eye.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            camera.fieldOfView=57;
            view.Capture(name);
            camera.fieldOfView=angle;
            eye.SetPositionAndRotation(save.position,save.rotation);
        }

        static void Routes()
        {
            var hull=new HullDamage();
            var crew=new Crew(4);
            var watch=new CrewWatch();
            var battery=new GunBattery(null);
            var h=crew.Offers[3];
            crew.Hire(h);
            crew.Assign(h,Duty.Shipwright);
            watch.Sync(crew,battery,hull);
            for(int j=0;j<6;j++)
            {
                bool reached=false;
                hull.Hit((ulong)j+1,HullDamage.Side(j)*2,HullDamage.Station(j),55);
                for(int t=0;t<1300;t++)
                {
                    watch.Step(crew,hull,battery,null,default,.02f);
                    hull.Step(.02f);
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
                watch.Step(crew,hull,battery,null,default,.02f);
            Check(hull.Sections[4].Worker!=0,"claimed leak");
            crew.Apply(CrewAction.StandBy,h.Id);
            watch.Sync(crew,battery,hull);
            Check(hull.Sections[4].Worker==0 && hull.Sections[4].Progress==0,"abandoned patch");
            Debug.Log("All six crew repair routes passed");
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
            if(deck.IsSolo) Routes();
            if(deck.IsSolo && view)
            {
                dock.Toggle();
                // Use the player's dimensions even when the test runs in a hidden window.
                var settings=dock.GetComponentInChildren<UIDocument>().panelSettings;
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
            if(deck.IsSolo) deck.HitHull(159,new Vector3(2,-1,.08f),55);
            Check(deck.Hull.Leaks>0,"test breach");
            var until=Time.time+38;
            bool fired=false,hit=false,worked=false,bailed=false,gunPhoto=false;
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
                foreach(var state in deck.Battery.Guns) if(state.Shot>0) fired=true;
                foreach(var brig in deck.Range.Brigs) if(brig.Health<100) hit=true;
                if(hit && worked && bailed && deck.Hull.Water==0 && deck.Hull.Leaks==0) break;
                yield return null;
            }
            Check(fired && hit,"live shot");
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
                var brig=deck.Range.Brigs[0].At(0,sea.Time);
                Vector3 OnBrig(Vector3 p) => sea.ToDeck(brig.position+brig.rotation*p);
                Picture(view,"BritishWatch",OnBrig(new Vector3(10.06f,3.46f,-1.63f)),OnBrig(new Vector3(1,1,-2.12f)));
            }
            Debug.Log("Crew test passed: two hires, cannon hit, repair, bail and stand by");
            Application.Quit();
        }
    }
}
