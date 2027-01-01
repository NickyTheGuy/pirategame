using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // -sprintTest -storesTest uses ordinary input and the received feet.
        // The first two berths face the canvas to port and cask to starboard.
        IEnumerator StoreWalk()
        {
            float side=Mathf.Sign(LocalFeet.x);
            movementInput.Move=Vector2.up;
            movementInput.Buttons=DeckLayout.Crouch;
            float limit=Time.realtimeSinceStartup+8;
            while(LocalFeet.z< -2.06f && Time.realtimeSinceStartup<limit) yield return null;
            movementInput=default;
            yield return new WaitForSeconds(.32f);
            Verify(Mathf.Abs(LocalFeet.z+1.95f)<.34f,"approach the stores "+LocalFeet);
            if(HasFlag("-coverTest"))
                Verify(Range.JackalHull.BrokenStores==0,"intact on approach");
            movementInput.Yaw=side*90;
            movementInput.Move=Vector2.up;
            pitch=55;
            yield return new WaitForSeconds(.8f);
            var contact=LocalFeet;
            if(HasFlag("-coverTest"))
            {
                yield return WalkThroughBreach(side,contact);
                yield break;
            }
            yield return new WaitForSeconds(.3f);
            Verify(LocalFeet==contact && contact.x*side>1.52f && contact.x*side<1.85f,
                "held at the stores "+contact);
            if(view) view.Capture(side<0 ? "PG-Test-CanvasStop" : "PG-Test-CaskStop",1600);
            // Writing a gameplay capture can occupy several network ticks.
            // Measure the retreat on authoritative feet after sending input.
            yield return null;
            movementInput.Move=Vector2.down;
            limit=Time.realtimeSinceStartup+5;
            while((contact.x-LocalFeet.x)*side<.52f && Time.realtimeSinceStartup<limit) yield return null;
            movementInput=default;
            Verify((contact.x-LocalFeet.x)*side>=.52f,$"reverse out of contact {contact} to {LocalFeet}");
            Debug.Log($"PG-Test stores contact passed for {LocalId} at {contact:F2}, backed away to {LocalFeet:F2}");
            Application.Quit();
        }

        static void CheckStoreFootprints()
        {
            int large=0,small=0;
            foreach(char fleet in "PBS")
            for(int tier=1;tier<=9;tier++)
            {
                string key=fleet.ToString()+tier;
                var layout=StorePlan.Get(key);
                foreach(var item in layout.Items)
                {
                    var p=item.at;
                    bool solid=item.kind is StorePlan.Kind.Barrel or StorePlan.Kind.Canvas or StorePlan.Kind.PinRail;
                    Verify(layout.Blocks(p,p)==solid,$"{key} {item.kind} at {p}");
                    if(!solid) { small++; continue; }
                    large++;
                    var across=item.rotation*(item.kind==StorePlan.Kind.PinRail ? Vector3.forward : Vector3.right);
                    Verify(layout.Blocks(p-across,p+across) && layout.Blocks(p+across,p-across),
                        $"swept contact {key} {item.kind} at {p}");
                    if(fleet=='P')
                    {
                        if(tier==1) Verify(!DeckLayout.Clear(p.x,p.z,false,0),"Jackal footprint");
                        else Verify(!new PirateWalk(PirateHull.At(tier),p.y).Clear(p.x,p.z,p.y),"pirate footprint "+key);
                    }
                    else
                    {
                        var fight=new Boarding { Commission=(byte)(tier+(fleet=='S' ? 10 : 0)),Ship=2*(tier-1) };
                        Verify(!fight.OpenDeck(p),"patrol footprint "+key);
                    }
                }
            }
            Debug.Log($"PG-Test all 27 layouts, {large} solid stores, {small} walkable");

            // Drive real feet past the pail, stop at the barrel, then back out.
            var motion=new DeckLayout.Motion();
            var feet=new Vector3(1,0,-2.35f);
            for(int n=0;n<5;n++) motion.Step(ref feet,Vector3.right,DeckLayout.Sprint,.02f);
            Verify(feet.x>1.6f,"step through bucket");
            feet=new Vector3(1,0,-1.95f);
            for(int n=0;n<16;n++) motion.Step(ref feet,Vector3.right,DeckLayout.Sprint,.02f);
            Verify(feet.x>1.52f && feet.x<1.67f,"stop at barrel "+feet);
            motion.Step(ref feet,Vector3.left,0,.02f);
            Verify(feet.x<1.55f,"back away from barrel");
            feet=new Vector3(-1,0,-1.55f);
            for(int n=0;n<14;n++) motion.Step(ref feet,Vector3.left,DeckLayout.Crouch,.02f);
            Verify(feet.x< -1.6f,"step over tools");
            for(int n=0;n<10;n++) motion.Step(ref feet,Vector3.left,0,.02f);
            Verify(feet.x> -1.75f && feet.x< -1.65f,"stop at canvas "+feet);
            var flagship=PirateHull.At(9);
            var walk=new PirateWalk(flagship,flagship.helm.y);
            feet=new Vector3(1.5f,flagship.helm.y,-19.2f);
            for(int n=0;n<15;n++) walk.Step(ref feet,Vector3.right,DeckLayout.Sprint,.02f,default);
            Verify(feet.x>2.24f && feet.x<2.39f,"flagship barrel "+feet);
            Verify(!StorePlan.Pirate(9).Blocks(new Vector3(2,0,-19.2f),new Vector3(3.05f,0,-19.2f)),
                "barrel does not project through lower decks");
            Debug.Log("PG-Test walkable gear, sprint contact, backing away and overlapping decks passed");
        }

        // The sun and the open water beside a commissioned ship are both to
        // starboard. Use the same lens and deck coordinates for each refit.
        void BroadsidePhotos(string key,Transform root,System.Action<string,Vector3,Vector3> photo)
        {
            int tier=key[1]-'0';
            bool pirate=key[0]=='P';
            var hull=pirate ? PirateHull.At(tier) : null;
            var plan=pirate ? null : WarshipPlan.Get((key[0]=='S' ? 10 : 0)+tier);
            float length=hull?.length ?? plan?.length ?? new[]{0,21,26,30}[tier];
            float rail=pirate ? hull.beam*.5f : plan?.beam*.5f ?? new[]{0,3.06f,3.84f,4.29f}[tier];
            Vector3 Here(float x,float y,float z)=>pirate ? new Vector3(x,y,z) : root.TransformPoint(x,y,z);

            // Look along the waist toward the gate, centred on a real gun
            // just aft of it. S1 carries only bow chasers, so show its oars.
            float station=-.1f*length, port=station, nearest=float.MaxValue;
            void Consider(Vector3 at)
            {
                float d=Mathf.Abs(at.z-station);
                if(at.x<=0 || Mathf.Abs(at.y)>1.2f || d>=nearest) return;
                nearest=d;
                port=at.z;
            }
            if(pirate)
            {
                foreach(var gun in hull.cannons) Consider(gun);
            }
            else if(plan!=null)
            {
                foreach(var gun in plan.guns) if(!gun.bow) Consider(gun.at);
            }
            else
            {
                for(int i=PatrolBattery.Start(tier-1);i<PatrolBattery.Start(tier);i++)
                    Consider(PatrolBattery.Pivot(i));
            }

            float field=eyes.fieldOfView;
            try
            {
                eyes.fieldOfView=48;
                photo(key+"-Hull",Here(rail+.58f*length,1.64f,-.45f*length),
                    Here(.45f*rail,.85f,-.115f*length));
                photo(key+"-Ports",Here(rail+3.58f,1.15f,port-2.93f),
                    Here(rail,plan!=null && tier>=5 ? -.38f : .11f,port+.28f));

                // Work from the raised deck and actual ends of the ship. The
                // Jackal's origin is a metre forward of the centre of its hull.
                float bow=key=="P1" ? DeckLayout.Bow : length*.5f;
                float stern=key=="P1" ? DeckLayout.Stern : -length*.5f;
                float quarter=pirate ? hull.QuarterHeight : plan?.quarter?.y ??
                    (plan!=null ? 0 : tier==1 ? .45f : tier==2 ? .9f : 1.1f);
                // From the starboard cheek, short of the spritsail. The
                // carved seats follow Devices.py, Badges.py and Proa.py.
                float head=pirate ? (tier>=8 ? quarter : 0)+.87f :
                    plan==null ? 1.64f : tier>=4 ? quarter+1.48f : tier==1 ? .21f : 1.16f;
                float seat=pirate ? bow+.041f*length : plan==null ? bow+.73f :
                    length*(tier>=4 ? .565f : .505f);
                float cheek=2.74f+rail*.55f;
                photo(key+"-Bow",Here(cheek,head+.85f,seat+cheek*.32f),
                    Here(0,head,seat));

                // Cross the stem to check what the headrails hide in profile.
                float forward=pirate ? (tier==1 ? 9.3f : bow+length*.066f) :
                    plan==null ? bow+(tier==3 ? 2.04f : 1.49f) :
                    length*(tier>=4 ? .589f : .529f);
                float eye=pirate && tier==1 ? 1.22f : plan==null && !pirate ? 2.18f : head+.22f;
                float range=(key=="P8" || key=="P9" || (!pirate && tier>=8)) ? 5.69f :
                    tier>=5 ? 3.946f : 2.578f;
                if(key=="B4") forward+=.861f;
                if(key=="P8") { range+=.76f; eye-=.46f; }
                // The British spritsail hangs just ahead of the lion.
                // Stay on its inboard side. Hispania needs the wider view.
                if(key=="S9") range+=1.32f;
                if(key=="P9" || key=="B9" || key=="S5") eye+=.311f;
                bool brig=!pirate && plan==null;
                photo(key+"-Figure",Here(-range*(brig ? .87f : .54f),eye+.081f*range,forward+range*(brig ? .55f : .87f)),
                    Here(0,eye,forward));

                // Look slightly down on the transom lights. Keep the top of
                // the double helm and the lower gun deck windows in frame.
                float height=key=="P9" ? 3.47f : quarter>2 ? 1.48f : quarter*.63f+.18f;
                float aft=key=="P9" ? 12.8f : 1.34f*rail+2.12f;
                photo(key+"-Stern",Here(.47f*aft,height+.23f*aft,stern-.9f*aft),
                    Here(.075f*rail,height,stern-.25f));
                photo(key+"-Gallery",Here(-rail*.978f-2.521f,height+.717f,stern-3.778f),
                    Here(-rail*.52f,height,stern+.031f*length));
            }
            finally { eyes.fieldOfView=field; }
        }

        // Inspect the same light in both directions. These are measurements
        // on the source hulls so changes to the cabin do not move the shot.
        void WindowPhotos(string key,Transform root,System.Action<string,Vector3,Vector3> photo)
        {
            int tier=key[1]-'0';
            Vector3 Here(Vector3 p)=>key[0]=='P' ? p : root.TransformPoint(p);
            Vector3 inside,outside,pane;
            if(key=="P1")
            {
                pane=new Vector3(1.74f,.914f,-9.23f);
                inside=new Vector3(.46f,1.14f,-8.76f);
                outside=new Vector3(3.46f,1.21f,-9.45f);
            }
            else if(tier<3)
            {
                pane=key switch {
                    "P2"=>new(.64f,.764f,-10.62f),
                    "B1"=>new(.84f,.73f,-10.56f),
                    "B2"=>new(.71f,.26f,-13.13f),
                    "S1"=>new(.75f,.33f,-10.98f),
                    _=>new(.78f,.35f,-12.51f)
                };
                inside=pane+new Vector3(-.33f,.31f,1.91f);
                outside=pane+new Vector3(.48f,.25f,-2.04f);
            }
            else if(key is "P3" or "P4" or "S3")
            {
                // The three low cabins have side lights. Keep the camera
                // above the wave crests and aim between the two glazing bars.
                var (x,z)=key switch { "P3"=>(3.005f,-7.105f), "P4"=>(3.575f,-8.212f), _=>(3.557f,-10.253f) };
                pane=new Vector3(x,-.623f,z+.155f);
                inside=new Vector3(.67f,-.805f,z+.45f);
                outside=new Vector3(x+1.92f,-.33f,z+.54f);
            }
            else if(key=="P9")
            {
                inside=new Vector3(.28f,1.55f,-23.92f);
                outside=new Vector3(1.85f,1.61f,-29.35f);
                pane=new Vector3(.81f,1.32f,-26.25f);
            }
            else
            {
                // Choose a starboard bay off the rudder axis. B3's
                // stepped cabin has its own raised floor beneath the lights.
                var (x,y)=key switch {
                    "P5"=>(.81f,1.462f), "P6"=>(.936f,1.322f),
                    "P7"=>(1.154f,1.322f), "P8"=>(1.18f,1.322f),
                    "B3"=>(.89f,.297f), "B4"=>(.17f,1.132f),
                    "B5"=>(.63f,1.132f), "B6"=>(.75f,1.132f),
                    "B7"=>(.61f,1.132f), "B8"=>(.77f,1.132f), "B9"=>(.64f,1.132f),
                    "S4"=>(.51f,1.035f), "S5"=>(1.06f,1.106f), "S6"=>(.87f,1.158f),
                    "S7"=>(.60f,1.035f), "S8"=>(1.13f,1.098f), _=>(1.04f,1.106f)
                };
                float length=key=="B3" ? 30 : key[0]=='P' ? PirateHull.At(tier).length :
                    WarshipPlan.Get(tier+(key[0]=='S' ? 10 : 0)).length;
                float stern=-length*.5f;
                pane=new Vector3(x,y+.14f,stern);
                float depth=key=="B3" ? 2.64f : Mathf.Min(2.44f,DeckJoinery.Get(key).Room.Front-stern-.28f);
                inside=new Vector3(.13f,key=="B3" ? .39f : 1.56f,stern+depth);
                outside=new Vector3(x+.58f,y+.38f,stern-2.81f);
            }
            float original=eyes.fieldOfView;
            try
            {
                eyes.fieldOfView=62;
                photo(key+"-LookingOut",Here(inside),Here(pane));
                eyes.fieldOfView=52;
                photo(key+"-LookingIn",Here(outside),Here(key=="P9" ? new Vector3(.81f,1.35f,-25.28f) : pane));
            }
            finally { eyes.fieldOfView=original; }
        }

        void MoreWindowPhotos(string key,Transform root,System.Action<string,Vector3,Vector3> photo)
        {
            int tier=key[1]-'0';
            if(key[0]=='P' && tier>=2)
            {
                float length=PirateHull.At(tier).length;
                float fore=.355f*length;
                float back=-(tier==6 ? .334f : .357f)*length;
                photo(key+"-ForwardHold",new Vector3(key=="P9" ? -1.45f : .54f,-.86f,fore-2.73f),new Vector3(0,-1.25f,fore));
                photo(key+"-AftHold",new Vector3(-.22f,-.86f,back+2.73f),new Vector3(0,-1.25f,back));
            }
            if(key=="P9")
            {
                float y=PirateHull.At(9).QuarterHeight;
                photo(key+"-Upper",new Vector3(-.21f,y+1.62f,-21.5f),new Vector3(.1f,y+1.39f,-26.2f));
            }
            if(key[0]=='P' || tier<6) return;
            var plan=DeckJoinery.Get(key).Naval;
            float stern=-.5f*plan.length;
            void Deck(string caption,float level)
            {
                var eye=new Vector3(-.24f,level+1.62f,stern+4.35f);
                var at=new Vector3(.82f,level+1.17f,stern);
                photo(key+caption,root.TransformPoint(eye),root.TransformPoint(at));
            }
            Deck("-BatteryLights",-2.44f);
            if(tier>=8) Deck("-LowerLights",-4.88f);
        }

        IEnumerator StoresTest()
        {
            helmTest = true;
            CheckStoreFootprints();
            Verify(view.DisplaysStocked(), "all display ships have stores");
            if(HasFlag("-cabinBench"))
            {
                yield return CabinBenchmark();
                Application.Quit();
                yield break;
            }
            void Photo(string label, Vector3 p, Vector3 focus)
            {
                var original = new UnityEngine.Pose(eyes.transform.position, eyes.transform.rotation);
                // The wrists are posed for the player's real eye location.
                // Leave the weapon there when inspecting a remote deck.
                var grip=eyes.transform.Find("Firearm grip");
                bool visible=grip && grip.gameObject.activeSelf;
                try
                {
                    if(visible) grip.gameObject.SetActive(false);
                    eyes.transform.SetPositionAndRotation(p,Quaternion.LookRotation(focus-p));
                    view.Capture("PG-Test-"+label,1920);
                }
                finally
                {
                    eyes.transform.SetPositionAndRotation(original.position,original.rotation);
                    if(visible) grip.gameObject.SetActive(true);
                }
            }
            var photographed=new System.Collections.Generic.HashSet<string>();
            void Check(Transform root, string key)
            {
                var gear = root.Find(key + " deck stores");
                Verify(gear && gear.gameObject.activeInHierarchy && !gear.GetComponent<MeshRenderer>().forceRenderingOff,
                    "visible stores " + key);
                Verify(!gear.GetComponent<Collider>() && gear.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0,
                    "visual mesh " + key);
                Debug.Log("PG-Test deck stores " + key + " on " + root.name);
                if(key=="P1" || key[0]=='B' && key[1]<='3')
                {
                    int sides=0,rails=0,ports=0;
                    foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
                    {
                        var shape=filter.sharedMesh;
                        if(!shape || !shape.name.EndsWith(" moulded")) continue;
                        if(filter.name.EndsWith("shell") || filter.name.EndsWith("strakes")) sides++;
                        if(filter.name.EndsWith("rubbing wales") || filter.name.EndsWith("wales and gilding")) rails++;
                        if(filter.name.EndsWith("open gunports") || filter.name.EndsWith("bulwarks")) ports++;
                    }
                    Debug.Log($"PG-Test {key} shaped {sides} hullsides, {rails} wales and {ports} port panels");
                    Verify(sides>0 && rails>0 && ports>0,"moulded hull parts "+key);
                }
                var glazing=root.Find("Leaded lights") ?? gear.Find("Leaded lights");
                Verify(glazing && glazing.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported &&
                    glazing.GetComponent<MeshFilter>().sharedMesh.vertexCount>0,key+" glass mesh");
                CheckTimbers(key);
                CheckCabin(key,root,Photo);
                if(photographed.Add(key))
                {
                    BelowPhotos(key,root,Photo);
                    BroadsidePhotos(key,root,Photo);
                    WindowPhotos(key,root,Photo);
                    MoreWindowPhotos(key,root,Photo);
                }
            }
            int last=Chest.LootStart+Inventory.BaseLoot-1;
            Verify(Inventory.Move(Inventory.Parcel(new Stack(Item.Ruby)),0,Chest,last),"fill last base slot before sailing");
            // Return to the Jackal and refit the flagship to exercise reuse.
            foreach (int tier in new[] { 1,2,3,4,5,6,7,8,9,1,9 })
            {
                if (tier != PirateTier)
                {
                    Shipyard.Toggle();
                    if (!Shipyard.Menu.ManagingShips) Shipyard.Menu.Click(305, 42);
                    yield return null;
                    Verify(BoardPirate(tier), "change to pirate T" + tier);
                }
                yield return null;
                yield return new WaitForEndOfFrame();
                Check(view.PlayerDeck, "P" + tier);
                Verify(Chest.Loot>=Inventory.BaseLoot && Chest.Armory==Inventory.JackalArms &&
                    Chest[last].Kind==Item.Ruby,"sea chest transfer T"+tier);
                string label = "P" + tier;
                if(tier>=2)
                {
                    var h=PirateHull.At(tier);
                    Photo(label+"-Framing",new(tier>=5 ? 2.64f : 1.13f,1.63f,h.quarter+(tier>=5 ? 4.25f : 3.45f)),
                        new(0,tier>=5 ? 1.92f : 1.02f,h.quarter));
                }
                switch (tier)
                {
                    case 2: Photo(label, new(-.6f,1.63f,1.45f), new(-.1f,.48f,4.18f)); break;
                    case 3: Photo(label, new(-.54f,1.62f,1.58f), new(-1.32f,.38f,4.2f)); break;
                    case 4: Photo(label, new(-.7f,2.57f,-10.1f), new(-.54f,1.1f,-12.9f)); break;
                    case 5: Photo(label, new(-.5f,4.16f,-10.1f), new(.21f,3,-6.8f)); break;
                    case 8:
                        Photo("P8-Grating",new(1.58f,4.52f,-9.39f),new(-.12f,2.84f,-11.51f));
                        view.Capture("PG-Test-" + label,1600);
                        break;
                    case 9: Photo(label, new(-1.15f,7.52f,-22.3f), new(-1.89f,6.47f,-18.8f)); break;
                    default: view.Capture("PG-Test-" + label, 1600); break;
                }
                if (tier == 1)
                    Photo("Jackal",new(0,1.6f,-4.1f),new(0,.43f,-1.15f));
            }
            Photo("Casks",new(3.53f,7.46f,-21.55f),new(2.77f,6.28f,-19.52f));
            Photo("Tools",new(-1.34f,7.46f,-20.47f),new(-2.96f,6.1f,-19.58f));
            Photo("Battery",new(1.68f,4.53f,-13.72f),new(2.25f,3.44f,-8.3f));
            Photo("Forecastle",new(.68f,4.53f,12.22f),new(.15f,3.4f,16.52f));
            // From the waist, below the quarterdeck and beside the upper flight.
            Photo("Quarterdeck",new(2.6f,1.62f,.4f),new(.3f,2.04f,-5.2f));
            Photo("GunDeck",new(.56f,1.59f,-5.60f),new(-.6f,1.65f,-13f));
            Photo("Command",new(2.33f,4.56f,-12.1f),new(0,5f,-18f));
            Photo("Rail",new(-2.71f,4.56f,-7.52f),new(.75f,3.42f,-4.54f));
            Photo("Knee",new(2.25f,1.59f,-3.74f),new(1.18f,2.35f,-5.19f));
            Photo("Spindles",new(2.45f,4.19f,-6.12f),new(1.46f,3.48f,-4.97f));
            Photo("Writing",new(-2.31f,1.47f,-23.01f),new(-3.69f,1.03f,-23.94f));
            Photo("Gallery",new(0,1.47f,-21.69f),new(0,1.15f,-25.98f));
            Photo("BowSteps",new(-2.04f,1.62f,.14f),new(.23f,2.05f,6.18f));
            Shipyard.Toggle();
            Verify(BoardPirate(1), "back to Jackal");
            for (int fleet = 0; fleet < 2; fleet++)
            for (int tier = 1; tier <= 9; tier++)
            {
                int code = fleet * 10 + tier, slot = PatrolRange.Berth(code);
                Range.Deploy(code, true);
                // Keep the inspection subject within the detailed interior range.
                if(code<=3) Range.Brigs[slot].Position=sailing.Ship.Position+new Vector2(46,0);
                yield return null;
                yield return new WaitForEndOfFrame();
                string key = (fleet == 0 ? "B" : "S") + tier;
                var root = GetComponent<GunView>().PatrolDeck(slot);
                Check(root, key);
                if(key is "B1" or "B2" or "B3") CheckPatrolCabin(slot,root,Photo);
                if(tier>=4)
                {
                    if(tier==9)
                        Photo(key+"-Hatch",root.TransformPoint(1.88f,-.81f,-1.66f),
                            root.TransformPoint(.67f,-1.11f,-7.04f));
                    var rim=Range.Brigs[slot].Plan.quarter.end;
                    Photo(key+"-Framing",root.TransformPoint(1.4f,1.62f,rim+4.6f),
                        root.TransformPoint(0,1.95f,rim));
                }
                Verify(Range.Stores[slot].Loot>=Inventory.BaseLoot &&
                    Range.Stores[slot].Armory==Inventory.JackalArms,"patrol stores "+key);
                float height = tier < 4 ? (fleet == 0 ? new[] { 0,.45f,.9f,1.1f }[tier] : 0) : 2.44f;
                float length = Range.Brigs[slot].Plan?.length ?? new[] { 0,21,26,30 }[tier];
                if (tier >= 4)
                    Photo(key,root.TransformPoint(-1.65f,height+2.21f,-length*.365f),
                        root.TransformPoint(-.35f,height+.13f,-length*.46f));
                else
                    Photo(key,root.TransformPoint(0,height+2.8f,-length*.49f),
                        root.TransformPoint(0,height+.15f,-length*.355f));
            }
            Debug.Log("PG-Test deck stores passed");
            Application.Quit();
        }
    }

    public sealed partial class DeckView
    {
        internal Transform PlayerDeck => fitted?.Root ?? Ship;
        internal bool DisplaysStocked()
        {
            for (int i = 0; i < exhibits.Count; i++)
            {
                var ship = exhibits[i].ship;
                var key = (i % 2 == 0 ? "B" : "S") + (1 + i / 2);
                if (!ship.Stores || ship.Stores.transform.parent != ship.Root ||
                    ship.Stores.name != key + " deck stores") return false;
            }
            return exhibits.Count == 18;
        }
    }
}
