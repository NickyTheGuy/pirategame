using System;
using PirateGame.Shipwright;

namespace PirateGame.Shipwright
{
    public static class ShipTests
    {
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Pirate Game/Shipwright/Check upgrade rules")]
#endif
        public static void Run()
        {
            void Check(bool ok, string name)
            {
                if (!ok) throw new InvalidOperationException("Upgrade check failed: " + name);
            }

            CheckCrew(Check);
            var p = new Refit();
            Check(!p.Fit(Berth.Jib,Part.Heavy) && !p.Fit(Berth.AftGuns,Part.Pumps)
                && !p.Fit(Berth.ForeRoom,Part.Storm), "slot types");
            Check(!p.Fit(Berth.MidRoom,Part.Workshop), "room uniqueness");
            Check(!p.Fit((Berth)77,Part.Light) && !p.Fit(Berth.Main,(Part)255), "invalid inputs");
            Check(p.Changes == 0 && p.Totals().PatchTenths == 30, "invalid fits are atomic");
            p.Fit(Berth.Main,Part.Empty);
            Check(p.Totals().Speed == 0 && p.Totals(true).Speed == 60, "draft independence");
            p.Fit(Berth.Main,Part.Storm);
            p.Fit(Berth.Jib,Part.Racing);
            p.Fit(Berth.AftGuns,Part.Long);
            p.Fit(Berth.ForeGuns,Part.Heavy);
            var s=p.Totals();
            Check(s.Speed == 65 && s.Damage == 58 && s.Crew == 5 && s.Handling == 70 &&
                s.Range == 65 && s.Batteries == 2 && s.Sails == 2, "mixed battery and sail stats");
            p.Apply();
            p.Fit(Berth.MidRoom,Part.Magazine);
            p.Fit(Berth.ForeRoom,Part.Pumps);
            Check(p.Totals().ReloadTenths == 64 && p.Totals().WaterPerStroke == 14, "magazine and pumps");
            p.Fit(Berth.AftRoom,Part.Infirmary);
            p.Fit(Berth.MidRoom,Part.Galley);
            p.Fit(Berth.ForeRoom,Part.Hold);
            s=p.Totals();
            Check(s.PatchTenths == 40 && s.ReviveTenths == 35 && s.Stamina == 125 &&
                s.Crates == 20 && s.ReloadTenths == 80 && s.Rooms == 3, "room replacement");
            p.Revert();
            Check(p.Changes == 0 && p.Totals().Damage == 58 && p.Totals().Rooms == 1, "restore applied");
            var m = new UpgradeMenu();
            Check(m.Pin(1,out int px,out int py),"visible jib mount");
            m.Click(px,py);
            Check(m.Selected==Berth.Jib,"click through projected pin");
            m.Vessel.Sync(m);
            int bare=m.Vessel.Faces.Count;
            m.Click(960,235);
            m.Vessel.Sync(m);
            Check(m.Vessel.Faces.Count>bare && m.Plan[Berth.Jib]==Part.Merchant,"sail geometry added");
            m.View.Orbit(271,25);
            Check(m.Pin(1,out int rx,out int ry) && (px!=rx || py!=ry),"mount follows orbit");
            m.View.Magnify(16);
            Check(m.View.Zoom>1 && m.View.Zoom<4,"zoom clamp");
            m.Click(761,120);
            Check(m.View.Zoom==1 && m.Pin(1,out int bx,out int by) && bx==px && by==py,"reset camera");
            m.Click(1035,55);
            m.Vessel.Sync(m);
            Check(m.Vessel.Faces.Count==bare,"revert mesh");
            m.Click(250,125);
            Check(m.View.Interior && m.Selected==Berth.MidRoom,"cutaway");
            int last=0;
            foreach(var room in Refit.Choices(Berth.MidRoom))
            {
                if (room==Part.Workshop) continue;
                m.Plan.Fit(Berth.MidRoom,room);
                m.Vessel.Sync(m);
                Check(m.Vessel.Faces.Count>0 && m.Vessel.Version>last,"refresh furnished bay");
                last=m.Vessel.Version;
            }
            m.Plan.Revert();
            m.Click(250,125);
            m.Click(950,230);
            Check(m.Plan.Changes==0,"disabled duplicate");
            m.Click(950,305);
            m.Click(1190,46);
            Check(m.Plan.Totals(true).WaterPerStroke==14 && m.Plan.Changes==0,"apply by click");
            m.Click(950,305);
            Check(m.Plan[Berth.MidRoom]==Part.Empty,"remove by click");
            m.Click(1040,47);
            Check(m.Plan[Berth.MidRoom]==Part.Pumps,"revert by click");
            foreach (Berth slot in Enum.GetValues(typeof(Berth)))
            {
                var plan=new Refit();
                plan.Fit(Berth.AftRoom,Part.Empty);
                foreach (var option in Refit.Choices(slot))
                    Check(plan.Fit(slot,option) && plan[slot]==option,"all choices fit");
            }
#if UNITY_EDITOR
            UnityEngine.Debug.Log("Shipwright upgrade checks passed.");
#endif
        }

        static void CheckCrew(Action<bool,string> check)
        {
            var crew=new Crew(193);
            for(int i=0;i<4;i++)
            {
                var h=crew.Offers[i];
                check(h.Specialty==(Duty)i,"specialty");
                for(int j=0;j<4;j++)
                    check(j==i || h.Level((Duty)i)>h.Level((Duty)j),"specialty leads");
                check(crew.Hire(h) && !crew.Hire(h),"hire once");
            }
            var a=crew.Roster[0];
            var b=crew.Roster[1];
            check(!crew.SetMate(a) && !crew.Assign(a,(Duty)88),"validate orders");
            check(!crew.RecordService(crew.Offers[0],50) && !crew.RecordService(a,double.NaN)
                && !crew.RecordWork(a,Duty.Auto,4) && !crew.RecordWork(a,Duty.Surgeon,-1),"bad reports");
            int initial=a.Level(Duty.Sailor);
            crew.RecordWork(a,Duty.Sailor,1);
            crew.RecordWork(a,Duty.Gunner,1);
            check(Math.Abs(a.Experience(Duty.Sailor)-1.6*a.Experience(Duty.Gunner))<.0001,"specialty XP");
            crew.RecordWork(a,Duty.Sailor,25);
            check(a.Level(Duty.Sailor)>initial && a.Trust==0,"work and trust are separate");
            for(int i=0;i<4;i++) check(crew.Assign(a,(Duty)i),"every job allowed");
            crew.RecordService(a,60); crew.RecordService(b,60);
            check(crew.SetMate(a) && crew.Mate==a,"promotion");
            for(int i=0;i<4;i++) check(a.Effective((Duty)i)==a.Level((Duty)i)+1,"mate bonus");
            check(crew.SetMate(b) && !a.IsMate && b.IsMate,"unique officer");
            check(crew.Dismiss(b) && crew.Mate==null && !b.IsMate,"dismissal clears officer");
            while(crew.Roster.Count<Crew.Capacity) check(crew.Hire(crew.Offers[0]),"fill berths");
            check(!crew.Hire(crew.Offers[0]),"capacity");
            for(int roll=0;roll<50;roll++)
            {
                crew.Refresh();
                var traits=new System.Collections.Generic.HashSet<string>();
                var names=new System.Collections.Generic.HashSet<string>();
                foreach(var h in crew.Roster) check(traits.Add(h.Trait.Name) && names.Add(h.Name),"unique hands");
                foreach(var h in crew.Offers) check(traits.Add(h.Trait.Name) && names.Add(h.Name),"unique candidates");
            }
            var menu=new UpgradeMenu();
            menu.Plan.Fit(Berth.Jib,Part.Racing);
            menu.Vessel.Sync(menu);
            int empty=menu.Vessel.Faces.Count;
            menu.Click(630,43);
            check(menu.ManagingCrew && menu.OverModel(440,342),"inspect hand");
            menu.Vessel.Sync(menu);
            var oldPose = menu.Camera.Eye;
            menu.Camera.Magnify(2);
            menu.Click(782,769);
            check(menu.Camera.Zoom==1 && menu.Camera.Eye==oldPose,"reset character framing");
            int v=menu.Vessel.Version;
            var pose=menu.View.Eye;
            menu.Camera.Orbit(185,21);
            check(menu.View.Eye==pose && menu.Vessel.Faces.Count>1000,"independent 3D inspection");
            menu.Click(110,390);
            menu.Vessel.Sync(menu);
            check(menu.Vessel.Version>v,"selection changes model");
            menu.Click(1102,724);
            menu.Click(1052,405);
            var hired=menu.Hands.Roster[0];
            check(hired.Order==Duty.Sailor && hired.Specialty==Duty.Gunner,"hire and reassign");
            menu.Click(454,50);
            menu.Vessel.Sync(menu);
            check(menu.Vessel.Faces.Count>empty && !menu.ManagingCrew && menu.Plan.Changes==1 &&
                hired.Trust==0 && hired.Experience(Duty.Sailor)==0,"refit preserved without progress");
            menu.Click(630,43);
            menu.Click(1102,721);
            check(menu.Hands.Mate==null, "no promotion before voyage trust");
            menu.Hands.RecordService(hired,Hand.MateTrust);
            menu.Click(1102,721);
            check(menu.Hands.Mate==hired && hired.IsMate,"promote a trusted hand");
            menu.Click(1102,721);
            check(menu.Hands.Mate==null && !hired.IsMate,"demote selected officer");
            menu.Click(140,750);
            check(menu.Hands.Roster.Count==1,"first dismissal click");
            menu.Click(140,750);
            check(menu.Hands.Roster.Count==0,"confirmed dismissal");
        }
    }
}
