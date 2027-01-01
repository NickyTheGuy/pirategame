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
            // Use the live player's camera and all fitted geometry. Only the
            // first-person wrists must stay behind at the player position.
            void Photo(string name,Vector3 eye,Vector3 aim)
            {
                var old=new Pose(camera.transform.position,camera.transform.rotation);
                var grip=camera.transform.Find("Firearm grip");
                bool visible=grip && grip.gameObject.activeSelf;
                try
                {
                    if(visible) grip.gameObject.SetActive(false);
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                    view.Capture("Aboard"+name,1920);
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(old.position,old.rotation);
                    if(visible) grip.gameObject.SetActive(true);
                }
            }
            void Room(Part part,bool photo=true)
            {
                foreach(var option in Refit.Choices(Berth.LowerDeck))
                {
                    var label=option==Part.Workshop ? ShipFittings.Workshop : option.ToString();
                    var fitting=Aboard(label);
                    Check(fitting && fitting.gameObject.activeInHierarchy==(option==part),"hold "+label);
                    var trim=fitting.Find("Trim - "+option);
                    Check(trim && trim.GetComponent<MeshFilter>().sharedMesh==view.Finish.Detail(option.ToString()),
                        "matching inspection mesh "+option);
                    var draw=trim.GetComponent<MeshRenderer>();
                    Check(draw.enabled && draw.sharedMaterial==view.Finish.Fittings &&
                        !fitting.GetComponent<MeshRenderer>().enabled,"single visible fitting "+option);
                }
                if(!photo) return;
                Photo(part.ToString(),new(.88f,-.89f,-3.33f),new(-1.21f,-1.40f,-2.965f));
                if(part==Part.Empty) return;
                float z=part==Part.Galley || part==Part.Workshop ? -3.33f :
                    part==Part.Hold ? -2.55f : -2.965f;
                float y=part==Part.Pumps || part==Part.Magazine ? -1.46f : -1.1f;
                Photo("Detail"+part,new(-.04f,y+.21f,z+.59f),new(-1.23f,y,z));
            }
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
                Room(part);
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
            dock.Toggle();
            yield return new WaitForSeconds(.12f);
            Room(Part.Empty);
            dock.Toggle();
            Click(957,237);
            Apply();
            Check(deck.Battery.EmptyMask==0 && menu.Plan[Berth.LowerDeck]==Part.Workshop,"restore workshop");
            Room(Part.Workshop,false);
            Click(640,45);
            yield return Capture(target,"ShipwrightCrew");
            Click(438,44);
            Click(107,117);
            // Compare every barrel at the very same trunnion and the two
            // panels at full hoist. Select and install through the live UI.
            deck.HoistForRefitTest();
            void Choose(Berth berth,Part choice,int row)
            {
                Click(84+(int)berth*142,621);
                Check(menu.Selected==berth,"slot "+berth);
                if(menu.Plan[berth]!=choice) Click(957,237+73*row);
                Check(menu.Plan[berth]==choice,"draft "+choice);
            }
            for(int i=0;i<3;i++)
            {
                var cloth=Part.Merchant+i;
                var cannon=Part.Light+i;
                Choose(Berth.Main,cloth,i);
                Choose(Berth.Jib,cloth,i);
                Choose(Berth.PortAft,cannon,i);
                Apply();
                dock.Toggle();
                yield return new WaitForSeconds(.18f);
                var bed=deck.transform.Find(GunBattery.Label(0));
                var bore=bed.Find("Recoil/Elevation/Bore");
                var scale=ShipFittings.BarrelScale(cannon);
                Check(bed.gameObject.activeInHierarchy && bore && bore.gameObject.activeInHierarchy &&
                    deck.Battery.Scale[0]==scale && bore.localScale==GunView.BoreScale(scale),
                    "fitted port aft "+cannon);
                var pivot=bed.position;
                Photo(cannon.ToString(),pivot+new Vector3(1.26f,.69f,1.48f),pivot-.14f*Vector3.up);
                Photo("Detail"+cannon,pivot+new Vector3(.43f,.47f,-1.035f),pivot-.033f*Vector3.up);

                Bounds Panel(int slot)
                {
                    string label=ShipFittings.Sails[slot];
                    var fold=view.Ship.Find(label);
                    var panel=fold.Find(label).GetComponent<MeshRenderer>();
                    Check(panel.gameObject.activeInHierarchy && fold.localScale.y>.99f &&
                        view.JackalCloth(slot==0 ? -1 : 1)==ShipFittings.PirateCanvas.linear,"set "+label+" "+cloth);
                    var torn=fold.Find(label+" torn").GetComponent<MeshRenderer>();
                    Check(panel.enabled!=torn.enabled,"visible cloth "+label);
                    return panel.enabled ? panel.bounds : torn.bounds;
                }
                var main=Panel(0);
                var both=main;
                both.Encapsulate(Panel(1));
                float range=Mathf.Max(both.size.y*1.11f,both.size.z*.595f);
                var centre=both.center-Vector3.up*(both.size.y*.084f);
                Photo(cloth.ToString(),centre+new Vector3(1,-.15f,.21f)*range,centre);
                Photo("Detail"+cloth,main.center+new Vector3(.465f,-.126f,-.138f)*main.size.y,main.center);
                Debug.Log($"PG-Test fitted {cloth} main, jib and {cannon} port aft");
                dock.Toggle();
            }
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

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        internal void HoistForRefitTest()
        {
            sailing.Ship.Anchored=true;
            sailing.Ship.Setting=3;
            sailing.Ship.Canvas=1;
        }
    }
}
