using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using PirateGame.Gunnery;

namespace PirateGame.Shipwright
{
    // -solo -refitTest drives the same selection, commit and close paths as the runtime panel.
    internal static class RefitPlaytest
    {
        static void Check(bool ok,string step)
        {
            if (ok) return;
            Debug.LogError("Refit test failed at " + step);
            Application.Quit(1);
            throw new System.InvalidOperationException(step);
        }

        internal static IEnumerator Capture(RenderTexture target,string name)
        {
            yield return new WaitForSeconds(.24f);
            yield return new WaitForEndOfFrame();
            var previous=RenderTexture.active;
            RenderTexture.active=target;
            var shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            RenderTexture.active=previous;
            shot.Apply();
            System.IO.Directory.CreateDirectory("Builds");
            System.IO.File.WriteAllBytes("Builds/"+name+".png",shot.EncodeToPNG());
            Object.Destroy(shot);
        }

        public static IEnumerator Run(DeckSession deck, DeckView view)
        {
            yield return new WaitForSeconds(.8f);
            var dock=deck.Shipyard;
            var target=new RenderTexture(1360,820,24,RenderTextureFormat.ARGB32);
            target.Create();
            dock.Toggle();
            dock.Settings.targetTexture=target;
            Check(dock.IsOpen && deck.StationLocked,"open");
            var menu=dock.Menu;
            void Click(int x,int y) { menu.Click(x,y); dock.Panel.Refresh(); }
            void Apply() { Click(1210,46); Check(menu.Plan.Changes==0,"apply"); }
            yield return Capture(target,"Shipwright");
            // Send the first click through UI Toolkit's actual pick and pointer handling.
            var board=dock.Panel[0];
            var point=board.LocalToWorld(new Vector2(1250,170));
            var picked=board.panel.Pick(point);
            Check(picked!=null && board.Contains(picked) || picked==board,"pick panel");
            using (var click=PointerDownEvent.GetPooled(new Event { type=EventType.MouseDown,
                mousePosition=point,button=0 }))
            {
                click.target=picked;
                picked.SendEvent(click);
            }
            yield return null;
            Check(menu.Plan[Berth.PortAft]==Part.Empty && deck.Battery.Installed(0),"remove button and draft separate");
            Click(1050,44);
            Check(menu.Plan[Berth.PortAft]==Part.Long,"undo");
            for(int i=0;i<4;i++)
            {
                Click(375+i*142,631);
                Click(1250,170);
                Apply();
                Check(!deck.Battery.Installed(i),"remove gun "+i);
            }
            yield return Capture(target,"BareShip");
            dock.Toggle();
            yield return new WaitForSeconds(.25f);
            Check(deck.NearbyGun<0 && !deck.StationLocked,"no prompt");
            deck.GunCommand(0,GunBattery.Action.Take);
            Check(deck.LocalGun<0,"reject removed gun");
            // The patrol brigs retain their own guns with the same station names.
            for(int i=0;i<4;i++)
            {
                string label=GunBattery.Label(i);
                Check(!view.Ship.Find(label+" - barrel pitch").gameObject.activeInHierarchy &&
                    !deck.transform.Find(label).gameObject.activeInHierarchy,"hide player barrel "+label);
            }
            view.Capture("EmptyDeck");
            dock.Toggle();
            for(int i=0;i<4;i++)
            {
                Click(375+i*142,631);
                Click(960,234+(i%3)*73);
            }
            Apply();
            Click(252,126);
            Check(menu.Selected==Berth.LowerDeck && menu.Last-menu.First==1,"one bay");
            var camera=Camera.main;
            // The cannon query scene also has a Jackal. Inspect the visible vessel,
            // including fittings nested under the refit kit and the sail pivots.
            Transform Aboard(string name) => System.Array.Find(view.Ship.GetComponentsInChildren<Transform>(true),
                part=>part.name==name);
            int index=0;
            foreach (var part in Refit.Choices(Berth.LowerDeck))
            {
                if(menu.Plan[Berth.LowerDeck]!=part) Click(957,237+73*index);
                Apply();
                Check(menu.Plan[Berth.LowerDeck]==part,"choose "+part);
                Check(menu.Plan.Totals().ReloadTenths==Mathf.RoundToInt(deck.Battery.ReloadTime*10),
                    "displayed reload matches the battery");
                Check(deck.Chest.Loot==Inventory.BaseLoot+(part==Part.Hold ? Inventory.HoldBonus : 0),"live loot capacity "+part);
                Check(deck.Hull.PatchSeconds == (part == Part.Workshop ? 3f : 4f) &&
                    deck.Hull.StrokeVolume == (part == Part.Pumps ? 14 : 10),"live hull effects " + part);
                yield return Capture(target,"Fit"+part);
                if(part==Part.Galley)
                {
                    Click(454,119);
                    yield return Capture(target,"IsolatedGalley");
                    Click(454,119);
                }
                dock.Toggle();
                yield return new WaitForSeconds(.12f);
                foreach(var option in Refit.Choices(Berth.LowerDeck))
                {
                    var name=option==Part.Workshop ? ShipFittings.Workshop : option.ToString();
                    var fitting=Aboard(name);
                    Check(fitting && fitting.gameObject.activeInHierarchy==(option==part),"hold "+name);
                }
                var old=new Pose(camera.transform.position,camera.transform.rotation);
                camera.transform.SetPositionAndRotation(new Vector3(1.17f,-.81f,-2.86f),Quaternion.Euler(13,-92,0));
                view.Capture("Aboard"+part);
                camera.transform.SetPositionAndRotation(old.position,old.rotation);
                if (part==Part.Magazine)
                {
                    Check(Mathf.Abs(deck.Battery.ReloadTime-6.4f)<.001f,"powder bonus");
                    deck.GunCommand(0,GunBattery.Action.Take);
                    Check(deck.LocalGun==0,"refitted gun");
                    var state=deck.Battery.Guns[0];
                    deck.GunCommand(0,GunBattery.Action.Fire,state.Traverse,state.Elevation);
                    deck.GunCommand(0,GunBattery.Action.Leave);
                    yield return new WaitForSeconds(deck.Battery.ReloadTime-.4f);
                    Check(!deck.Battery.Guns[0].Ready,"powder room still reloading");
                    yield return new WaitForSeconds(.6f);
                    Check(deck.Battery.Guns[0].Ready && deck.Battery.Guns[0].Shot==1,"actual reload");
                }
                Debug.Log("Installed "+part);
                dock.Toggle();
                index++;
            }
            Click(1250,170);
            Apply();
            Check(deck.Battery.EmptyMask==16 && deck.Battery.ReloadTime==GunCycle.Reload,"empty bay");
            Click(640,45);
            yield return Capture(target,"ShipwrightCrew");
            Click(438,44);
            Click(107,117);
            Click(84,621);
            Click(1250,170);
            Apply();
            Check(!Aboard("Gaff mainsail").gameObject.activeInHierarchy,"remove sail");
            dock.Toggle();
            dock.Settings.targetTexture=null;
            deck.Leave();
            target.Release();
            Object.Destroy(target);

            yield return new WaitForSeconds(.15f);
            Check(deck.Battery.EmptyMask==0 && view.Ship.Find(ShipFittings.Workshop).gameObject.activeSelf,"new voyage reset");
            Debug.Log("Refit test passed");
            Application.Quit();
        }
    }
}
