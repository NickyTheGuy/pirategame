using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator DockTest()
        {
            Debug.Log("PG-Test fleet dock / "+Application.version);
            float deadline=Time.realtimeSinceStartup+80;
            while(view.DisplayCount<18 && Time.realtimeSinceStartup<deadline) yield return null;
            Verify(view.DisplayCount==18,"two complete national lines");
            if (HasFlag("-storesTest"))
            {
                yield return StoresTest();
                yield break;
            }
            yield return null;
            view.Capture("PG-Test-Start",1920);
            FleetPhoto("PG-Test-Roadstead",new(0,245,-140),new(0,0,246),51);
            FleetPhoto("PG-Test-Spain",new(108,32,377),new(217,20,431),48);
            FleetPhoto("PG-Test-Britain",new(-108,32,377),new(-217,20,431),48);
            FleetPhoto("PG-Test-Channel",new(0,31,5),new(0,9,211),60);
            sailing.Ship.Position=new Vector2(14.5f,-37.75f);
            sailing.Ship.Heading=37;
            sailing.Ship.Anchored=true;
            Shipyard.Toggle();
            yield return null;
            var menu=Shipyard.Menu;
            void ClickCard(float x,float y)
            {
                var board=Shipyard.Panel[0];
                var point=board.LocalToWorld(new Vector2(x,y));
                var picked=board.panel.Pick(point);
                Verify(picked!=null && (picked==board || board.Contains(picked)),"pick B menu");
                using var click=PointerDownEvent.GetPooled(new Event { type=EventType.MouseDown,
                    mousePosition=point,button=0 });
                click.target=picked;
                picked.SendEvent(click);
            }
            ClickCard(305,42);
            yield return null;
            yield return null;
            Verify(menu.ManagingShips,"B / Ships");
            var target=new RenderTexture(1360,820,24,RenderTextureFormat.ARGB32);
            target.Create();
            Shipyard.Settings.targetTexture=target;
            yield return RefitPlaytest.Capture(target,"PG-Test-Ships");
            var small=new RenderTexture(960,600,24,RenderTextureFormat.ARGB32);
            small.Create();
            Shipyard.Settings.targetTexture=small;
            yield return RefitPlaytest.Capture(small,"PG-Test-Compact");
            Shipyard.Settings.targetTexture=null;
            small.Release();
            Destroy(small);
            target.Release();
            Destroy(target);
            yield return null;
            ClickCard(155,248);
            Verify(Shipyard.IsOpen && PirateTier==1,"current hull leaves selection open");
            Shipyard.Toggle();
            Verify(!Shipyard.IsOpen && OnJackal,"cancel");
            foreach(int tier in new[]{2,3,4,5,6,7,8,9,1,9,2,1})
            {
                Shipyard.Toggle();
                yield return null;
                yield return null;
                Verify(menu.ManagingShips,"B remembers Ships after the last choice");
                var pos=sailing.Ship.Position;
                float heading=sailing.Ship.Heading;
                ClickCard(UpgradeMenu.CardLeft(tier-1)+130,UpgradeMenu.CardTop(tier-1)+94);
                Verify(!Shipyard.IsOpen && !StationLocked && PirateTier==tier,"board T"+tier);
                Verify(sailing.Ship.Position==pos && sailing.Ship.Heading==heading,"preserve sea position T"+tier);
                var ship=PirateHull.At(tier);
                Verify(LocalFeet==ship.spawn && view.Ship.gameObject.activeSelf==OnJackal,"spawn T"+tier);
                yield return null;
                yield return null;
                Verify(Vector3.Distance(ship.spawn,LocalFeet)<.01f,"stable footing T"+tier);
                view.Capture("PG-Test-T"+tier,1440);
                for (int i=0;i<4;i++)
                    Verify(transform.Find(Gunnery.GunBattery.Label(i)).gameObject.activeInHierarchy==OnJackal,"only current hull mounts T"+tier);
                Debug.Log($"PG-Test T{tier} {ship.title} feet {LocalFeet:F3} at {pos} bearing {heading}");
                if(tier==1) continue;
                // Traverse both directions from the upper landing to the hold.
                var passage=new PirateWalk(ship,0);
                float head=tier==2 ? -4.788f : tier<6 ? -1.435f : .029f*ship.length;
                var p=new Vector3(0,0,head-.05f);
                for(int step=0;step<39;step++) passage.Step(ref p,Vector3.forward,0,.02f,default);
                Verify(Mathf.Abs(p.y+2.49f)<.01f,"down to hold T"+tier);
                for(int step=0;step<39;step++) passage.Step(ref p,Vector3.back,0,.02f,default);
                Verify(Mathf.Abs(p.y)<.01f,"back up T"+tier);
                var run=new Sailing { Hull=ship };
                run.Ship.Setting=3;
                for(int frame=0;frame<1200;frame++) run.Step(.02f);
                Verify(Mathf.Abs(run.Ship.Speed-ship.speed)<.02f && run.Ship.Position.y>30,"full sail T"+tier);
                var me=crew[LocalId];
                // Walk from the standing berth to the wheel before taking it.
                for(int step=0;step<90 && !sailing.AtWheel(LocalFeet);step++)
                {
                    var toward=ship.Wheel-LocalFeet;
                    toward.y=0;
                    deckWalk.Step(ref me.Pose.Feet,toward.normalized,0,.02f,Vector3.zero);
                }
                Verify(sailing.AtWheel(LocalFeet),"walk to helm T"+tier);
                eyes.transform.position=LocalFeet+Vector3.up*EyeHeight;
                eyes.transform.LookAt(ship.Wheel+Vector3.up);
                Verify(FocusedHelm,"wheel focus T"+tier);
                OrderHelm(Sailing.Order.Take);
                Verify(Piloting && LocalFeet==ship.helm,"take wheel T"+tier);
                Shipyard.Toggle();
                Verify(!Shipyard.IsOpen,"block during steering");
                if(tier==9)
                {
                    yield return null;
                    orbit=-48;
                    elevation=16;
                    yield return new WaitForSecondsRealtime(.9f);
                    view.Capture("PG-Test-Flagship",1920);
                    if(sailing.Ship.Anchored) OrderHelm(Sailing.Order.Anchor);
                    OrderHelm(Sailing.Order.Raise);
                    OrderHelm(Sailing.Order.Steer,1);
                    yield return new WaitForSecondsRealtime(.8f);
                    Verify(sailing.Ship.Speed>0 && sailing.Ship.Position!=pos,"under way");
                    OrderHelm(Sailing.Order.Steer,0);
                }
                OrderHelm(Sailing.Order.Release);
                Verify(!Piloting,"release wheel T"+tier);
                yield return null;
            }
            Shipyard.Toggle();
            menu.Click(470,40);
            Verify(!menu.ManagingShips && !menu.ManagingCrew,"refit returned");
            menu.Click(630,40);
            Verify(menu.ManagingCrew,"crew returned");
            Shipyard.Toggle();
            Debug.Log("PG-Test passed: 18 displays, 12 changes, 9 berths, all new wheels, cancel and restore");
            Application.Quit();
        }
    }
}
