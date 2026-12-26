using System;
using System.Collections;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // -damageTest feeds normal deck controls in solo or on a connected client. No teleporting.
    internal sealed class DamagePlaytest
    {
        readonly DeckSession deck;
        readonly DeckView view;
        bool navigate, atHole;
        byte held;
        int stage;
        internal int RepairTarget;
        public DamagePlaytest(DeckSession session, DeckView cameraView)
        {
            deck = session;
            view = cameraView;
        }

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
                    if (feet.z < 1.08f) move.y = feet.z < .65f ? 1 : .35f;
                    else stage++;
                    break;
                case 1:
                    if (feet.y == 0) move.x = feet.x > 0 ? -.6f : .6f;
                    else if (feet.y == DeckLayout.Hold) stage++;
                    break;
                case 2:
                    if (feet.x < .84f) move.x = .75f;
                    else stage++;
                    break;
                case 3:
                    // Approach from the other side of an occupied opening.
                    float stop=!deck.IsSolo && deck.Hull.Sections[4].Worker!=0 ? .48f : -.68f;
                    if (feet.z > stop) move.y = -.65f;
                    else atHole = true;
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

        // Follow a ball's path straight through the cut at the ship's current pose.
        bool StopsShot(HullDamage.Hole cut, float along = 0)
        {
            var frame = deck.AuthorityFrame;
            var hole = BreachView.Location(cut);
            var centre = hole.position + Vector3.forward*along;
            var inward = hole.rotation * Vector3.forward;
            return deck.Range.JackalHull.Sweep(frame.ToWorld(centre-inward*2),frame.ToWorld(centre+inward*.3f),
                frame.Time,frame.Time,out var hit) && hit.Kind == Gunnery.GunCycle.Impact.Wood;
        }

        IEnumerator Capture(string name)
        {
            if (!view) yield break;
            yield return new WaitForEndOfFrame();
            view.Capture(name);
        }

        public IEnumerator Run()
        {
            var hull = deck.Hull;
            if (deck.IsSolo) CheckAccess();
            yield return new WaitForSeconds(.55f);
            if (deck.IsSolo && hull.Leaks == 0)
            {
                held = HullDamage.Drill;
                float until = Time.time + 2;
                while (hull.Leaks == 0 && Time.time < until) yield return null;
                held = 0;
            }
            if (!deck.IsSolo) Check(!deck.HitHull(900,Vector3.zero,100),"client attempted damage");
            yield return new WaitForSeconds(.1f);
            held = HullDamage.Repair;
            yield return new WaitForSeconds(.4f);
            Check(hull.Leaks == 1 && hull.Sections[4].Worker == 0,"repair from deck");
            if (deck.IsSolo)
            {
                Check(!StopsShot(hull.Cuts[0]) && StopsShot(hull.Cuts[0],.6f),"shot clears the breach but not the planks beside it");
                yield return Capture("HullHit");
                deck.InMenu = true;
                float before = hull.Water;
                yield return new WaitForSeconds(.2f);
                Check(hull.Water == before,"solo pause");
                deck.InMenu = false;
                hull.Step(8);
            }
            else Debug.Log("Received breach and bilge level " + hull.Water);
            held = 0;
            navigate = true;
            float deadline = Time.time + 15;
            while (!atHole && Time.time < deadline) yield return null;
            Check(atHole,"reachable repair " + deck.LocalFeet);
            Debug.Log("At leak " + deck.LocalFeet);
            bool pair = !deck.IsSolo && Array.IndexOf(Environment.GetCommandLineArgs(),"-mergedDrill") >= 0;
            Check(hull.Cuts.Count == (pair ? 2 : 1) && hull.Cuts[0].Open, "initial breach position received");
            if (pair) Check(hull.Cuts[1].Root == hull.Cuts[0] && hull.Leaks == 1,"shared connected breach");
            RepairTarget = pair && deck.LocalFeet.z > 0 ? 2 : 1;
            held = HullDamage.Repair;
            if (deck.IsSolo)
            {
                yield return new WaitForSeconds(1.25f);
                Check(hull.Sections[4].Progress > .25f,"progress");
                yield return Capture("HullRepair");
                held = 0;
                yield return new WaitForSeconds(.15f);
                Check(hull.Sections[4].Progress == 0 && deck.ShipPlanks==20,"release without charge");
                held = HullDamage.Drill;
                deadline = Time.time + 2;
                while (hull.Cuts[0].Hits < 2 && Time.time < deadline) yield return null;
                held = 0;
                Check(hull.Sections[4].Health==0 && hull.Leaks==1 && hull.Cuts.Count == 1 && hull.Cuts[0].Hits == 2,"same impact stays one opening");
                deck.HitHull(99,new Vector3(2,-1.59f,HullDamage.Station(4)+.19f),25);
                Check(hull.Cuts.Count==2 && hull.Leaks==1 && hull.Cuts[1].Root==hull.Cuts[0],"overlapping opening");
                RepairTarget = 2;
                yield return Capture("HullBreak");
                held = HullDamage.Repair;
            }

            bool drop = Array.IndexOf(Environment.GetCommandLineArgs(),"-dropPatch") >= 0;
            bool contested = false, acquired = false;
            deadline = Time.time + 10;
            while (hull.Leaks > 0 && Time.time < deadline)
            {
                var section = hull.Sections[4];
                if (section.Worker != 0 && !deck.Working(4)) contested = true;
                if (deck.Working(4)) acquired = true;
                if (drop && acquired && section.Progress > .67f)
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
            Check(hull.Cuts[0].Patched && deck.ShipPlanks==19 && deck.ShipLinen==20, "board on repaired opening");
            if (deck.IsSolo || pair)
            {
                Check(hull.Cuts[1].Patched && !hull.Cuts[1].Open && hull.Inflow==0,$"one plank seals both cuts, patched={hull.Cuts[1].Patched} flow={hull.Inflow}");
                Debug.Log("Merged patch confirmed on both footprints, 19 planks left");
            }
            if (deck.IsSolo)
            {
                yield return new WaitForSeconds(.1f);
                Check(StopsShot(hull.Cuts[0]) && StopsShot(hull.Cuts[1]),"patch stops a shot");
                Debug.Log("Jackal passage passed: open breach clear, rim and patch solid");
            }
            Debug.Log("Patch confirmed. Contested=" + contested + " Acquired=" + acquired);
            if (deck.IsSolo) yield return Capture("HullPatched");
            held = HullDamage.Bail;
            if (deck.IsSolo)
            {
                yield return new WaitForSeconds(.62f);
                yield return Capture("HullBail");
            }
            deadline = Time.time + 12;
            while (hull.Water > 0 && Time.time < deadline) yield return null;
            Check(hull.Water == 0,"bail dry");
            held = 0;
            if (deck.IsSolo)
            {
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
                var high = hull.Cuts[2];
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
                Check(Inventory.Move(deck.Chest,Inventory.PlankSlot,deck.Bag,7),"move planks to pack");
                held = HullDamage.Repair;
                yield return new WaitForSeconds(.4f);
                Check(hull.Sections[4].Worker==0 && hull.Sections[4].Progress==0 && hull.Sections[4].Holes==3,
                    "no station repair with private planks");
                Check(deck.ShipPlanks==0 && deck.ShipLinen==20 && !deck.FocusedRepair,"out of planks");
                yield return Capture("OutOfPlanks");
                Check(Inventory.Move(deck.Bag,7,deck.Chest,Inventory.PlankSlot),"restock planks");
                deadline = Time.time + hull.PatchSeconds + 1;
                while (!hull.Cuts[4].Patched && Time.time < deadline) yield return null;
                held = 0;
                // A crest can still wash over the two high holes. Check a full dry interval.
                float remaining = hull.Water, drySince = Time.time;
                deadline = Time.time + 8;
                while (Time.time-drySince < .3f && Time.time < deadline)
                {
                    yield return null;
                    if (hull.Inflow==0 && remaining==hull.Water) continue;
                    remaining=hull.Water;
                    drySince=Time.time;
                }
                Check(hull.Sections[4].Holes == 2 && hull.Sections[4].Height == -.64f &&
                    high.Open && BreachView.Location(high).position == fixedPoint && hull.Cuts[4].Patched &&
                    Time.time-drySince >= .3f && hull.Water == remaining, $"patching low opening leaves dry high holes, holes={hull.Leaks} height={hull.Sections[4].Height} patched={hull.Cuts[4].Patched} dry={Time.time-drySince} water={hull.Water}");
                yield return Capture("HullFixed");
                RepairTarget = high.Index + 1;
                held = HullDamage.Repair;
                yield return new WaitForSeconds(hull.PatchSeconds + .15f);
                held = 0;
                RepairTarget = 0;
                Check(high.Patched && hull.Cuts[3].Open && hull.Cuts[4].Patched && deck.ShipPlanks==17, "aimed individual patch");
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
