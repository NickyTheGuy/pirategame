using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // -damageTest feeds normal deck controls in solo or on a connected client. No teleporting.
    internal sealed class DamagePlaytest
    {
        readonly DeckSession deck;
        readonly DeckView view;
        bool navigate, atHole, relief;
        byte held;
        int stage;
        internal int RepairTarget;
        public DamagePlaytest(DeckSession session, DeckView cameraView)
        {
            deck = session;
            view = cameraView;
        }

        // Ease off before a stop to allow for a delayed position update at
        // the lower landing and the end of the repair station.
        static float Approach(float metres, float limit) =>
            Mathf.Clamp(metres / (DeckLayout.Speed * .42f), .16f, limit);

        public void Input(ref Vector2 move, ref byte buttons, ref float yaw, ref float pitch)
        {
            buttons = held;
            var feet = deck.LocalFeet;
            yaw = stage == 4 ? 190 : atHole ? 63 : 0;
            pitch = stage == 4 ? 16 : stage == 5 ? 13 : atHole ? 29 : 9;
            if (!navigate || atHole) return;
            switch (stage)
            {
                case 0:
                    if (feet.z < 1.08f)
                        move.y = deck.IsSolo ? (feet.z < .65f ? 1 : .35f) : Approach(1.08f - feet.z, 1);
                    // Wait on deck until the first sailor has crossed the narrow
                    // landing and started the patch. Then commit to the drop even
                    // if the worker disconnects before we reach the opening.
                    else if (!relief || deck.Hull.Sections[4].Worker != 0) stage++;
                    break;
                case 1:
                    if (feet.y == 0) move.x = feet.x > 0 ? -.6f : .6f;
                    else if (feet.y == DeckLayout.Hold) stage++;
                    break;
                case 2:
                case 3:
                    if (stage == 2)
                    {
                        if (feet.x < .84f) move.x = .75f;
                        else stage++;
                        // The port sailor walks around the mast. The relief
                        // can move diagonally towards the nearer end.
                        if (!relief) break;
                    }
                    float stop = relief ? .48f : -.68f;
                    if (feet.z > stop) move.y = deck.IsSolo ? -.65f : -Approach(feet.z - stop, .65f);
                    else atHole = stage == 3;
                    break;
            }
        }

        static void Check(bool ok, string step)
        {
            if (ok) return;
            Debug.LogError("Hull playtest failed at " + step);
            Application.Quit(1);
            throw new InvalidOperationException(step);
        }

        // Exercise the actual floor, hatch, mast and lower-deck collision rules with a fitted bay.
        static void CheckAccess()
        {
            for (int i = 0; i < HullDamage.Count; i++)
            {
                var motion = new DeckLayout.Motion();
                var feet = new Vector3(-1.2f,0,1.23f);
                for (int tick=0; tick<46; tick++)
                    motion.Step(ref feet,tick<13 ? Vector3.right : Vector3.zero,0,.02f);
                Check(feet.y == DeckLayout.Hold,"hatch drop");
                void Walk(float x, float z)
                {
                    var goal = new Vector3(x,DeckLayout.Hold,z);
                    for (int tick=0; tick<120 && Vector3.Distance(feet,goal) > .035f; tick++)
                        motion.Step(ref feet,Vector3.ClampMagnitude((goal-feet)/(.02f*DeckLayout.Speed),1),0,.02f);
                }
                float lane = HullDamage.Side(i)*.97f;
                Walk(lane,1.23f);
                // Both aft routes now use the aisle between the fitted bay and prize rack.
                if (i == 0 || i == 3)
                {
                    Walk(lane,-1);
                    Walk(-.25f,-1);
                    Walk(-.25f,-4.77f);
                    Walk(lane,-4.77f);
                }
                else Walk(lane,HullDamage.Station(i));
                Check(HullDamage.WithinReach(feet.x,feet.y,feet.z) == i,"reach " + HullDamage.Label(i));
            }
            Debug.Log("All six hull sections reachable");
        }

        IEnumerator Capture(string name)
        {
            if (!view) yield break;
            yield return new WaitForEndOfFrame();
            view.Capture(name);
        }

        static void CheckCritical()
        {
            const float floor=HullDamage.Floor, y=HullDamage.Waterline;
            HullDamage Strike(float power,float above)
            {
                var hull=new HullDamage();
                Check(hull.Hit(1,2,0,25,y,power,above,1),"registered hit");
                return hull;
            }
            var test=Strike(.82f,.35f);
            var normal=Strike(.81f,.35f);
            var hole=test.Cuts[0];
            Check(hole.Critical && !normal.Cuts[0].Critical && Strike(.82f,-.35f).Cuts[0].Critical &&
                !Strike(.96f,.36f).Cuts[0].Critical && !Strike(.96f,-.36f).Cuts[0].Critical &&
                Strike(.73f,0).Leaks==0,"power and wave limits");
            Check(test.Leaks==1 && test.Integrity==normal.Integrity &&
                !test.Hit(1,2,0,25,y,1,0) && hole.Hits==1,"one critical, no extra structural damage");
            float scale=hole.Radius/normal.Cuts[0].Radius;
            Check(Math.Abs(scale*scale-3)<.0001f && test.Inflow==1.875f && normal.Inflow==.625f,
                "triple area and half-submerged inflow");
            var bore=new BrokenTimber(hole,null,null);
            Check(bore.Clear(bore.Point,.07f) && !bore.Clear(bore.Point+Vector3.up*.31f,.07f),
                "projectiles clear the centre but strike the rim");
            hole.Depth=-1;
            test.Measure(4);
            Check(test.Inflow==0,"critical above wave stays dry");
            hole.Depth=1;
            test.Measure(4);
            test.Step(2);
            Check(test.Inflow==3.75f && test.Water==7.5f,"full critical flow");

            var stores=Inventory.Ship(0);
            var bag=Inventory.Sailor();
            int wood=Inventory.PlankSlot;
            Check(Inventory.Move(stores,wood,bag,DeckSession.FreePack) &&
                Inventory.Move(bag,DeckSession.FreePack,stores,wood,true),"one plank aboard");
            void Work(ulong id,float dt)=>test.Work(stores,id,1,floor,0,HullDamage.Repair,dt,1);
            float cycle=test.PatchSeconds;
            Work(1,cycle);
            Work(1,cycle);
            Check(hole.Open && hole.Boards==1 && test.Sections[4].Worker==0 && test.Inflow==3.75f,
                "one paid board retained when out of stock");
            Check(Inventory.Move(bag,DeckSession.FreePack,stores,stores.LootStart+3),"restock from loot");
            Work(2,cycle*.5f);
            Work(1,cycle);
            test.Release(2);
            Check(hole.Boards==1 && stores.SupplyCount(Item.Planks)==19,"no theft or charge on release");
            Work(1,cycle);
            Work(1,cycle-.02f);
            Check(hole.Open && hole.Boards==2 && test.Inflow==3.75f,"two planks still leaking");
            Work(1,.02f);
            Check(hole.Patched && !hole.Open && test.Inflow==0 && test.Water==7.5f &&
                stores.SupplyCount(Item.Planks)==17 && !new BrokenTimber(hole,null,null).Through,
                "third board closes shot path and stops water without bailing");
            test.Hit(2,2,0,25,y,.99f,0);
            Check(hole.Boards==0 && hole.Open && test.Leaks==1 && test.Inflow==3.75f,"reopen without stacking");
            Work(1,cycle);
            test.Hit(3,2,.69f,25,y+1);
            Check(hole.Boards==1,"adjacent strike leaves seated boards");
            test.Hit(4,2,0,25,y);
            Check(hole.Boards==0,"direct strike dislodges boards");
            Debug.Log($"PG-Test critical rules passed, area {scale*scale:F2}x, full 3.75 L/s, three boards in {3*cycle:F1} s");
        }

        public IEnumerator Run()
        {
            var hull = deck.Hull;
            bool critical=Array.IndexOf(Environment.GetCommandLineArgs(),"-criticalTest")>=0;
            if (deck.IsSolo)
            {
                CheckAccess();
                CheckCritical();
            }
            yield return new WaitForSeconds(.55f);
            if (deck.IsSolo && hull.Leaks == 0) held = HullDamage.Drill;
            if (!deck.IsSolo) Check(!deck.HitHull(900,Vector3.zero,100),"client attempted damage");
            yield return new WaitForSeconds(.1f);
            held = HullDamage.Repair;
            yield return new WaitForSeconds(.4f);
            Check(hull.Leaks == 1 && hull.Sections[4].Worker == 0,"repair from deck");
            if (deck.IsSolo)
            {
                yield return Capture("HullHit");
                deck.InMenu = true;
                float before = hull.Water;
                yield return new WaitForSeconds(.2f);
                Check(hull.Water == before,"solo pause");
                deck.InMenu = false;
                if (!critical) hull.Step(8);
            }
            else Debug.Log("Received breach and bilge level " + hull.Water);
            held = 0;
            // The two clients spawn port and starboard. The port sailor goes
            // first and works from aft. Keep the forward side for the relief.
            relief = !deck.IsSolo && deck.LocalFeet.x > 0 && NetworkManager.Singleton.ConnectedClientsIds.Count > 1;
            navigate = true;
            float deadline = Time.time + 15;
            while (!atHole && Time.time < deadline) yield return null;
            Check(atHole,$"reachable repair {deck.LocalFeet} stage={stage} relief={relief} worker={hull.Sections[4].Worker}");
            Debug.Log("At leak " + deck.LocalFeet);
            Check(hull.Cuts.Count == 1 && hull.Cuts[0].Open, "initial breach position received");
            if (!deck.IsSolo)
            {
                var at = deck.LocalFeet;
                Check(HullDamage.WithinReach(at.x,at.y,at.z) == 4 &&
                    hull.Reach(hull.Cuts[0],at.x,at.y,at.z), "within reach of starboard breach");
            }
            Check(hull.Cuts[0].Critical==critical,"breach severity");
            RepairTarget = 1;
            if (critical && deck.IsSolo)
            {
                yield return new WaitForSeconds(.5f);
                yield return Capture("CriticalBreach");
            }
            if(deck.IsSolo && !critical && view)
            {
                Check(deck.OpenInventory(false) && deck.MoveItem(Inventory.HammerSlot,1),"assign hammer");
                deck.CloseInventory();
                deck.Equip(1);
                yield return new WaitForSeconds(.3f);
                Check(deck.HeldTool==Item.Hammer,"hold hammer before repair");
            }
            held = HullDamage.Repair;
            if (deck.IsSolo && !critical)
            {
                yield return new WaitForSeconds(1.25f);
                Check(hull.Sections[4].Progress > .25f,"progress");
                Check(deck.HeldTool==Item.Empty,"only one hammer during repair");
                yield return Capture("HullRepair");
                held = 0;
                yield return new WaitForSeconds(.15f);
                Check(hull.Sections[4].Progress == 0 && deck.ShipPlanks==20,"release without charge");
                held = HullDamage.Drill;
                yield return new WaitForSeconds(.12f);
                held = 0;
                Check(hull.Sections[4].Health==0 && hull.Leaks==1 && hull.Cuts.Count == 1 && hull.Cuts[0].Hits == 2,"one wider opening");
                if(view)
                {
                    // Wait for the last swing to withdraw and the next camera update.
                    float readyBy=Time.time+.6f;
                    while(deck.HeldTool==Item.Empty && Time.time<readyBy) yield return null;
                    Check(deck.HeldTool==Item.Hammer,"hammer returns after interrupted patch");
                }
                yield return Capture("HullBreak");
                held = HullDamage.Repair;
            }

            bool drop = Array.IndexOf(Environment.GetCommandLineArgs(),"-dropPatch") >= 0;
            bool contested = false, acquired = false;
            int finished=0;
            deadline = Time.time + (critical ? 23 : 10);
            while (hull.Leaks > 0 && Time.time < deadline)
            {
                var section = hull.Sections[4];
                if (section.Worker != 0 && !deck.Working(4)) contested = true;
                if (deck.Working(4)) acquired = true;
                if (critical && hull.Cuts[0].Boards>finished && hull.Cuts[0].Boards<3)
                {
                    finished=hull.Cuts[0].Boards;
                    Check(hull.Cuts[0].Open && !hull.Cuts[0].Patched,"partial repairs stay open");
                    Debug.Log($"PG-Test critical board {finished}, worker {section.Worker}");
                    if(deck.IsSolo)
                    {
                        held=0;
                        yield return new WaitForSeconds(.37f);
                        Check(deck.ShipPlanks==20-finished && hull.Sections[4].Progress==0,
                            "release leaves only completed work");
                        yield return Capture("CriticalBoard"+finished);
                        held=HullDamage.Repair;
                    }
                }
                if (drop && acquired && section.Progress > .67f && (!critical || finished==1))
                {
                    Debug.Log("Disconnecting during patch");
                    Application.Quit();
                    yield break;
                }
                yield return null;
            }
            held = 0;
            Check(hull.Water > 0 && hull.Integrity < 100 && hull.Leaks == 0 && hull.Sections[4].Patched,"patch");
            RepairTarget = 0;
            int count=critical ? 3 : 1;
            deadline=Time.time+2;
            while ((!hull.Cuts[0].Patched || deck.ShipPlanks!=20-count) && Time.time<deadline) yield return null;
            Check(hull.Cuts[0].Patched && hull.Cuts[0].Boards==count && deck.ShipPlanks==20-count &&
                deck.ShipLinen==20, "boards on repaired opening");
            if (relief) Check(contested, "relief reached the occupied opening");
            Debug.Log("Patch confirmed. Contested=" + contested + " Acquired=" + acquired);
            if (critical)
            {
                Check(finished==2 && hull.Inflow==0,"three-stage patch");
                yield return new WaitForSeconds(.36f);
                yield return Capture("CriticalSealed");
                Debug.Log($"PG-Test critical repair passed, planks left {deck.ShipPlanks}");
                Application.Quit();
                yield break;
            }
            if (deck.IsSolo) yield return Capture("HullPatched");
            held = HullDamage.Bail;
            if (deck.IsSolo)
            {
                float before = hull.Water;
                yield return new WaitForSeconds(.4f);
                Check(deck.LocalStroke > 0 && hull.Water == before,"partial scoop");
                held = 0;
                yield return new WaitForSeconds(.15f);
                Check(deck.LocalStroke == 0 && hull.Water == before,"release without draining");
                held = HullDamage.Bail;
                yield return new WaitForSeconds(.62f);
                Check(hull.Water == before,"restart scoop");
                Check(deck.HeldTool==Item.Empty,"hammer clear of bucket");
                yield return Capture("HullBail");
            }
            deadline = Time.time + 12;
            while (hull.Water > 0 && Time.time < deadline) yield return null;
            Check(hull.Water == 0,"bail dry");
            held = 0;
            if (deck.IsSolo)
            {
                // Let the last visible bucketful settle before checking the floor.
                yield return new WaitForSeconds(.35f);
                if (view)
                {
                    var water = deck.GetComponentInChildren<HoldWater>();
                    Check(water && !water.GetComponent<MeshRenderer>().enabled,"dry floor after bailing");
                }
                if(view)
                {
                    Check(deck.HeldTool==Item.Hammer,"hammer returns after bailing");
                    deck.Equip(1);
                    yield return null;
                }
                yield return Capture("HullDry");
                // Reproduce high hits into an already exhausted section, then a submerged hit.
                // Leave time to the normal voyage and wave simulation throughout this check.
                stage = 5;
                deck.HitHull(100, new Vector3(2,-.64f,-.49f),25);
                deck.HitHull(101, new Vector3(2,-.64f,.51f),25);
                yield return new WaitForSeconds(1);
                Check(hull.Sections[4].Health == 0 && hull.Sections[4].Holes == 2 &&
                    hull.Water == 0 && hull.Sections[4].Height > Ocean.Level, "dry high holes");
                yield return Capture("HullHigh");
                var high = hull.Cuts[1];
                var fixedPoint = BreachView.Location(high).position;
                deck.HitHull(102, new Vector3(2,-1.85f,-.55f),25);
                yield return new WaitForSeconds(1);
                Check(hull.Water > 0 && hull.Sections[4].Wet > 0 &&
                    hull.Sections[4].Height == -1.85f, "submerged opening takes water");
                Check(high.Open && BreachView.Location(high).position == fixedPoint && hull.Cuts[0].Patched,
                    "separate impact keeps the high hole and old boards");
                if (view)
                {
                    var eye = deck.LocalFeet + Vector3.up*1.65f;
                    Check(deck.GetComponent<DamageControl>().Target(new Ray(eye,fixedPoint-eye)) == high.Index+1,
                        "aim high with low hole present");
                }
                yield return Capture("HullLow");
                Check(Inventory.Move(deck.Chest,Inventory.PlankSlot,deck.Bag,DeckSession.FreePack),"move planks to pack");
                held = HullDamage.Repair;
                yield return new WaitForSeconds(.4f);
                Check(hull.Sections[4].Worker==0 && hull.Sections[4].Progress==0 && hull.Sections[4].Holes==3,
                    "no station repair with private planks");
                Check(deck.ShipPlanks==0 && deck.ShipLinen==20 && !deck.FocusedRepair,"out of planks");
                yield return Capture("OutOfPlanks");
                Check(Inventory.Move(deck.Bag,DeckSession.FreePack,deck.Chest,Inventory.PlankSlot),"restock planks");
                yield return new WaitForSeconds(hull.PatchSeconds + .1f);
                held = 0;
                // A crest can still wash over the two high holes. Check a full dry interval.
                float remaining = hull.Water, drySince = Time.time;
                deadline = Time.time + 8;
                while (Time.time-drySince < .3f && Time.time < deadline)
                {
                    yield return null;
                    if (hull.Inflow==0) continue;
                    remaining=hull.Water;
                    drySince=Time.time;
                }
                Check(hull.Sections[4].Holes == 2 && hull.Sections[4].Height == -.64f &&
                    high.Open && BreachView.Location(high).position == fixedPoint && hull.Cuts[3].Patched &&
                    Time.time-drySince >= .3f && hull.Water == remaining, "patching low opening leaves dry high holes");
                yield return Capture("HullFixed");
                RepairTarget = high.Index + 1;
                held = HullDamage.Repair;
                yield return new WaitForSeconds(hull.PatchSeconds + .15f);
                held = 0;
                RepairTarget = 0;
                Check(high.Patched && hull.Cuts[2].Open && hull.Cuts[3].Patched && deck.ShipPlanks==17, "aimed individual patch");
                deck.HitHull(103, new Vector3(2,HullDamage.Waterline,.72f),25);
                deadline = Time.time + 12;
                while (Time.time < deadline && (hull.Sections[4].Fill < .23f || hull.Sections[4].Fill > .6f))
                    yield return null;
                Check(hull.Inflow > 0 && hull.Inflow < 1.25f, "partly submerged flow");
                Debug.Log($"Partial breach height={hull.Sections[4].Fill:F2} flow={hull.Inflow:F3}");
                yield return Capture("HullPartial");
                for (int i=0; i<HullDamage.Count; i++)
                    deck.HitHull((ulong)i,new Vector3(HullDamage.Side(i)*2,-1.59f,HullDamage.Station(i)),55);
                hull.Step(6);
                stage = 4;
                yield return new WaitForSeconds(.25f);
                yield return Capture("HullFlood");
                hull.Step(25);
                yield return new WaitForSeconds(.2f);
                Check(hull.Lost && deck.StationLocked,"sinking");
                yield return new WaitForSeconds(4.2f);
                yield return Capture("JackalSinking");
                Check(deck.AuthorityFrame.Origin.y < -2.5f, "sloop lost buoyancy");
                deck.Leave();
                Check(deck.Hull != hull && deck.Hull.Water == 0,"reset");
            }
            Debug.Log("Hull playtest passed");
            Application.Quit();
        }
    }
}
