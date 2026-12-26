using System;

namespace PirateGame.Shipwright
{
    public static class HullChecks
    {
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Pirate Game/Shipwright/Check hull damage")]
#endif
        public static void Run()
        {
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException("Hull check failed: " + message);
            }
            PlankChecks.Run();
            var partial = new HullDamage();
            partial.Hit(1, 1, 0, 55, HullDamage.Waterline);
            Check(partial.Inflow == .625f, "half of the opening");
            float previous = -1;
            for (int i = 0; i <= 20; ++i)
            {
                float depth = HullDamage.Section.SingleRadius * (i / 10f - 1);
                partial = new HullDamage();
                partial.Hit(1, 1, 0, 55, HullDamage.Waterline - depth);
                Check(partial.Inflow > previous, "continuous rising flow");
                if (i == 0) Check(partial.Inflow == 0, "dry bottom edge");
                if (i == 5) Check(Math.Abs(partial.Inflow - .24438f) < .001f, "quarter height");
                if (i == 20) Check(partial.Inflow == 1.25f, "full flow");
                previous = partial.Inflow;
            }
            var shot = new HullDamage();
            shot.Hit(1, 1, 2, 25, -1.3f, .95f, .1f);
            Check(shot.Heel < 0, "list to starboard");
            shot.Hit(2, 1, 0, 25, -1.3f, .45f, .1f);
            shot.Hit(3, -1, 0, 25, 0, .95f, 1.4f);
            Check(shot.Leaks == 1 && shot.Sections[5].CanPatch, "only square waterline hit penetrates");
            shot.Hit(4, -1, 0, 25, 0, .95f, 1.4f);
            Check(shot.Leaks == 2 && !shot.Sections[1].Leaking, "high follow-up opens dry hole");
            const float floor = HullDamage.Floor;
            shot.Work(1, 1, floor, 2, HullDamage.Repair, 3);
            shot.Hit(5, -1, -.6f, 50, -.2f);
            shot.Step(10);
            Check(shot.Sections[1].Health == 0 && shot.Sections[1].Height == -.2f && shot.Water == 0,
                "high holes stay dry at zero strength");
            shot.Hit(6, -1, 0, 25, -1.8f);
            shot.Step(4);
            Check(shot.Sections[1].Height == -1.8f && shot.Water == 5, "lowest hole floods");
            shot.Work(1, -1, floor, 0, HullDamage.Repair, 3);
            shot.Step(4);
            Check(shot.Sections[1].Height == -.2f && shot.Water == 5, "next hole stays high");
            var aim = new HullDamage();
            aim.Hit(1,2,0,55,-.6f);
            aim.Hit(2,2,0,55,-1.8f);
            aim.Hit(3,2,.03f,25,-1.82f);
            Check(aim.Leaks == 2 && aim.Sections[4].Height == -1.82f, "overlap shares one repair and tracks its lower hit");
            aim.Work(1,1,floor,0,HullDamage.Repair,2,2);
            aim.Work(1,1,floor,0,HullDamage.Repair,1,1);
            Check(aim.Leaks == 2 && aim.Sections[4].Progress < .4f, "switching starts fresh");
            aim.Work(1,1,floor,0,HullDamage.Repair,2,1);
            Check(aim.Leaks == 1 && aim.Sections[4].Height == -1.82f, "aimed high patch leaves low cut");
            aim.Work(1,1,floor,0,HullDamage.Repair,4,1);
            aim.Work(1,-1,floor,0,HullDamage.Repair,4,2);
            aim.Work(1,1,floor,0,HullDamage.Repair,4,999);
            Check(aim.Leaks == 1, "sealed, distant and stale targets rejected");
            aim.Work(1,1,floor,0,HullDamage.Repair,3);
            Check(aim.Leaks == 0 && aim.Sections[4].Patched, "one patch for overlapping strikes");
            var hull = new HullDamage();
            Check(hull.Integrity == 100 && hull.Water == 0 && !hull.Lost, "new voyage");
            for (int i = 0; i < HullDamage.Count; i++)
            {
                float x = HullDamage.Side(i), z = HullDamage.Station(i);
                Check(HullDamage.WithinReach(x, floor, z) == i, "address " + i);
                Check(hull.Hit((ulong)i, x, z, 12) && !hull.Hit((ulong)i, x, z, 90), "impact once");
                hull.Step(1);
                Check(hull.Sections[i].Health == 88 && hull.Water == 0, "minor strike");
                hull.Work(1, x, floor, z, HullDamage.Repair, 3);
                Check(!hull.Sections[i].Patched && hull.Sections[i].Health == 88, "repair " + i);
            }

            hull.Hit(7, 2, 2, 50, -1.8f);
            hull.Step(8);
            Check(hull.Leaks == 1 && hull.Water == 10 && hull.Integrity == 80, "isolated breach");
            hull.Work(1, 1, 0, 2, HullDamage.Repair, 5);
            hull.Work(1, 1, floor, -4, HullDamage.Repair, 5);
            hull.Work(1, -1, floor, 2, HullDamage.Repair, 5);
            Check(hull.Leaks == 1 && hull.Sections[5].Worker == 0, "deck and distance checks");
            hull.Work(1, 1, floor, 2, HullDamage.Repair, 2);
            hull.Work(2, 1, floor, 2, HullDamage.Repair, 2);
            Check(hull.Sections[5].Worker == 1 && hull.Leaks == 1, "exclusive work");
            hull.Work(1, 1, floor, -2, HullDamage.Repair, 1);
            Check(hull.Sections[5].Progress == 0, "moved away");
            hull.Work(2, 1, floor, 2, HullDamage.Repair, 2);
            hull.Release(2);
            Check(hull.Sections[5].Worker == 0 && hull.Sections[5].Progress == 0, "disconnect");
            hull.Work(1, 1, floor, 2, HullDamage.Repair, 2);
            hull.Hit(8, 2, 2.65f, 70, -1.8f);
            Check(hull.Sections[5].Progress == 0 && hull.Sections[5].Health == 0, "repeat damage");
            hull.Step(4);
            Check(hull.Water == 20 && !hull.Lost, "two holes");
            hull.Work(1, 1, floor, 2, HullDamage.Repair, 3);
            Check(hull.Leaks == 1 && hull.Sections[5].CanPatch, "one hole per patch");
            hull.Work(1, 1, floor, 2, HullDamage.Repair, 3);
            hull.Step(3);
            Check(hull.Water == 20 && hull.Leaks == 0, "sealing leaves water");
            hull.Work(1, 0, 0, 0, HullDamage.Bail, HullDamage.StrokeSeconds);
            Check(hull.Water == 20, "bailing requires hold");
            hull.Work(1, 0, floor, 0, HullDamage.Bail, HullDamage.StrokeSeconds);
            Check(hull.Water == 10, "one stroke");
            var plan = new Refit();
            plan.Fit(Berth.LowerDeck, Part.Pumps);
            hull.Fit(plan);
            Check(hull.PatchSeconds == 4 && hull.StrokeVolume == 14 && hull.Water == 10, "pump refit");
            hull.Work(1, 0, floor, 0, HullDamage.Bail, HullDamage.StrokeSeconds);
            Check(hull.Water == 0, "no overdrain");
            hull.Hit(9, 2, 2, 70);
            hull.Hit(10, -2, 2, 70);
            hull.Step(10);
            Check(hull.Water == 25 && hull.Leaks == 2, "combined flows");
            hull.Step(35);
            hull.Work(1, 0, floor, 0, HullDamage.Bail, HullDamage.StrokeSeconds);
            Check(hull.Lost && hull.Water == HullDamage.Capacity, "flood loss is final");
            hull = new HullDamage();
            for (int i = 0; i < HullDamage.Count; i++)
                hull.Hit((ulong)i, HullDamage.Side(i), HullDamage.Station(i), 100);
            Check(!hull.Lost && hull.Integrity == 0, "only water sinks a ship");
            for (int i = 0; i < HullDamage.Count; i++)
            {
                float x = HullDamage.Side(i), z = HullDamage.Station(i);
                hull.Work(1, x, floor, z, HullDamage.Repair, 4);
                hull.Work(1, x, floor, z, HullDamage.Repair, 1);
                Check(hull.Sections[i].Patched && hull.Sections[i].Worker == 0, "sealed section");
            }
            hull.Step(300);
            Check(!hull.Lost && hull.Integrity == 0 && hull.Water == 0, "dry battered hull");
            hull.Hit(7, 1, 2, 25);
            Check(hull.Sections[5].Leaking, "weak planking reopens");
        }
    }
}
