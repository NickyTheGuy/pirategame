using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool gunCrewStudy;
        static readonly bool gunNet=HasFlag("-gunCrewNet");

        // A normal live encounter after placement. The helm, station
        // orders, steering and both batteries are under regular control.
        void StartGunneryPass()
        {
            sailing.Ship.Position=new Vector2(0,210);
            Range.Deploy(14);
            Range.Brigs[1].Position=sailing.Ship.Position+new Vector2(36,58);
            Range.Brigs[1].Heading=Range.Brigs[1].TurnRate=Range.Brigs[1].Speed=0;
            Range.LineUp();
            foreach(var hand in Hands.Roster)
                if(hand.Specialty==Duty.Gunner || hand.Specialty==Duty.Shipwright)
                    Hands.Assign(hand,hand.Specialty);
            command.Yaw=60;
        }

        void StageGuns()
        {
            if((trialClock+=Time.fixedDeltaTime)<4) return;
            trialStep++;
            Hands.Hire(Hands.Offers[1]);
            StartGunneryPass();
            Watch.Sync(Hands,Battery,Hull);
            SendRoster();
            Debug.Log("PG-Test Spanish T4 live fire against staffed Jackal");
        }

        IEnumerator GunClient()
        {
            helmTest=true;
            float stop=Time.realtimeSinceStartup+105;
            var guns=GetComponent<GunView>();
            int seen=0;
            while(Time.realtimeSinceStartup<stop && seen!=15)
            {
                yield return new WaitForEndOfFrame();
                if(!WatchReady(3) || Range.Brigs[3].Code!=14) continue;
                for(int i=PatrolBattery.Start(1);i<PatrolBattery.Start(2);i++)
                {
                    if(!Range.AtGun(i,Enemy)) continue;
                    var load=Range.Loading(Enemy,i);
                    if(load.Time>3.6f && load.Time<5.5f && guns.GripError(i)<.02f) seen|=1;
                    if(load.Push>.99f && Enemy.Guns[i].Shot>0) seen|=2;
                }
                int own=Battery.Held(CrewWatch.Id(0));
                if(own>=0 && displayHands.Body(0)!=null)
                {
                    var load=GunLoading.Jackal(Battery,own);
                    if(load.Time>3.6f && load.Time<5.5f && guns.GripError(own,displayHands.Body(0))<.02f) seen|=4;
                    if(load.Push>.99f && Battery.Guns[own].Shot>0) seen|=8;
                }
            }
            Debug.Log($"PG-Test client {LocalId} staff and heave observations {seen}/15");
            Verify(seen==15,"replicated hands and carriage");
            Debug.Log($"PG-Test network gunners passed on {LocalId}");
            Application.Quit();
        }

        // Walk the actual watch across the real gun decks, both ways. An
        // unoccupied port must never be reported ready to the fire control.
        void CheckCrossings(int code)
        {
            int slot=PatrolRange.Berth(code),lane=slot/2;
            var ship=new Sailing();
            ship.Ship.Position=new Vector2(0,210);
            Range.Reset();
            Range.Deploy(code);
            Enemy=new PatrolBattery();
            Range.Brigs[1].Position=ship.Ship.Position+new Vector2(35,0);
            Range.Brigs[1].Heading=0;
            Range.LineUp();
            Range.Step(ref ship.Ship,.02f,Enemy);
            Verify(Range.Engaged,"sight crossing target");
            var p=Range.Brigs[slot].Plan;
            // Sample the rendered trip to the muzzle and back. Testing the
            // firing post alone missed a rifleman on the B6 return stroke.
            float nearest=float.MaxValue;
            for(int port=0;port<p.guns.Length;port++)
            {
                for(int k=0;k<=80;k++)
                {
                    float elapsed=GunLoading.Elapsed(GunLoading.End*k/80f,GunCycle.Reload);
                    var shot=new GunBattery.State { Remaining=GunCycle.Reload-elapsed,Elevation=4 };
                    var feet=GunLoading.Naval(p.guns[port],shot).Feet(p.working[port]);
                    foreach(var man in p.posts)
                    {
                        if(man.role!=PatrolRange.WatchRole.Rifleman) continue;
                        nearest=Mathf.Min(nearest,Vector3.Distance(feet,man.at));
                    }
                }
            }
            Debug.Log($"PG-Test {p.key} nearest rifle post {nearest:F3} m");
            Verify(nearest>=CharacterBody.Spacing,"reload clear of rifle line "+p.key);
            Range.Brigs[slot].Heading=Range.Brigs[slot].TurnRate=Range.Brigs[slot].Speed=0;
            int count=0;
            for(int side=-1;side<=1;side+=2)
            {
                ship.Ship.Position=Range.Brigs[slot].Position+new Vector2(38*side,0);
                for(int k=0;k<290;k++)
                {
                    ship.Ship.Seconds+=.02f;
                    Range.StepWatch(slot,ship.Ship,.02f,Enemy);
                }
                for(int i=PatrolBattery.Start(lane);i<PatrolBattery.Start(lane+1);i++)
                {
                    if(PatrolBattery.Side(i)!=side) continue;
                    int first=-1;
                    for(uint round=0;round<p.guns.Length;round++)
                    {
                        if(!Range.NavalPort(i,out int port,round) || first==port) break;
                        if(first<0) first=port;
                        Enemy.Guns[i].Shot=round;
                        Range.StepWatch(slot,ship.Ship,.02f,Enemy);
                        var hand=Range.Watch[slot][Range.Serving(Enemy,i)];
                        if(!Range.AtGun(i,Enemy))
                            Debug.Log($"PG-Test obstructed {p.key} {port} {hand.Feet:F2} aiming at {p.working[port]:F2}");
                        else count++;
                    }
                }
            }
            Debug.Log($"PG-Test {p.key} reached {count}/{p.guns.Length} ports");
            Verify(count==p.guns.Length,"access to both batteries "+p.key);
            if(code!=14)return;
            // Hold the gun at a specific phase while orders evolve. The
            // crew must not leave the push even once the far side wins.
            int active=PatrolBattery.Start(lane)+(PatrolBattery.Start(lane+1)-PatrolBattery.Start(lane))/2;
            Enemy.Guns[active].Remaining=GunCycle.Reload-GunLoading.Elapsed(7,GunCycle.Reload);
            ship.Ship.Position=Range.Brigs[slot].Position-Vector2.right*38;
            void Survey(int ticks)
            {
                for(int i=0;i<ticks;i++)
                {
                    ship.Ship.Seconds+=.02f;
                    Range.StepWatch(slot,ship.Ship,.02f,Enemy);
                }
            }
            Survey(64);
            Verify(Range.AtGun(active,Enemy),"finish the push after a turn");
            ship.Ship.Position+=Vector2.right*76;
            Survey(60);
            Enemy.Guns[active].Remaining=GunCycle.Reload-GunLoading.Elapsed(2,GunCycle.Reload);
            ship.Ship.Position-=Vector2.right*76;
            Survey(21);
            Verify(Range.AtGun(active,Enemy),"brief reverse bearing");
            Survey(55);
            Verify(!Range.AtGun(active,Enemy),"sustained reverse bearing");
            Debug.Log("PG-Test Spanish crew held a brief turn, crossed early and protected the final push");
        }

        // Isolate the station by driving one replicated shot clock at known
        // times. The game still draws the mount, props, uniform and both hands.
        IEnumerator GunCrewTest()
        {
            helmTest=true;
            yield return new WaitForSeconds(.8f);
            gunCrewStudy=true;
            bool ropes=HasFlag("-ropeStudy");
            bool footwork=HasFlag("-crewClearance");
            bool film=HasFlag("-gunCrewFrames") || ropes || footwork;
            Time.captureFramerate=24;
            var end=new WaitForEndOfFrame();
            var guns=GetComponent<GunView>();
            guns.HideSightForCapture();
            Verify(guns.CheckRopes(true),"Jackal and original patrol tackle");
            Verify(Hands.Roster.Count>0,"start with -fullWatch");
            int frame=0;
            if(film) System.IO.Directory.CreateDirectory("Builds/Drill");
            foreach(int code in new[]{0,19,11,6})
            {
                if(HasFlag("-gunPaths"))break;
                bool pirate=code==0;
                int slot=pirate ? 1 : PatrolRange.Berth(code);
                Range.Deploy(pirate ? 14 : code,true);
                Enemy=new PatrolBattery();
                var plan=Range.Brigs[slot].Plan;
                int port=pirate ? 0 : System.Array.FindIndex(plan.guns,g=>g.side<0 && (g.bow ||
                    (g.at.y>0 && g.at.y<1.4f && g.at.z>2)));
                Verify(port>=0,"study port "+code);
                int index=pirate ? 0 : PatrolBattery.Start(slot/2);
                var g=pirate ? default : plan.guns[port];
                int worker=pirate ? 0 : g.hand;
                var pivot=pirate ? Battery.Centre(0) : g.at;
                var home=pirate ? new Vector3(-.47f,0,-4.65f) : plan.working[port];
                var ship=Range.Brigs[slot].At(Sea.Time);
                Vector3 Here(Vector3 p)=>pirate ? p : Sea.ToDeck(ship.position+ship.rotation*p);
                var state=new GunBattery.State {Elevation=4,Turn=(uint)port};
                if(pirate)
                {
                    state.Owner=CrewWatch.Id(0);
                    Watch.Poses[0].Action=TaskAtSea.Gun;
                    Watch.Poses[0].Feet=home;
                    Watch.Poses[0].Facing=-90;
                }
                else
                {
                    var team=Range.Watch[slot];
                    team[worker].Feet=home;
                    team[worker].Facing=(short)(g.bow ? 0 : -90);
                    team[worker].Action=TaskAtSea.Gun;
                    team[worker].Gun=(sbyte)index;
                }
                float gap=0,press=0,vent=0;
                bool pushed=false;
                Transform originalStaff=null;
                int samples=0;
                float duration=pirate ? Battery.ReloadTime : GunCycle.Reload;
                // Keep the original pose numbers on the stills while recording at 24 fps.
                var stills=new System.Collections.Generic.Dictionary<int,int>();
                foreach(int pose in new[]{0,1,6,53,105,150,168,178,191})
                    stills.Add(Mathf.RoundToInt(GunLoading.Elapsed(pose/24f,duration)*24),pose);
                if(ropes || footwork) stills.Add(-1,-1);
                int last=Mathf.CeilToInt(duration*24)+6;
                for(int k=-16;k<=last;k++)
                {
                    float t=k/24f;
                    bool save=stills.TryGetValue(k,out int poseFrame);
                    bool record=film && (code==19 || code==(ropes ? 11 : 0));
                    if(!footwork && !record && k>=0 && !save && k%5!=0) continue;
                    state.Remaining=k<0 ? 0 : Mathf.Max(0,duration-t);
                    state.Shot=k<0 ? 0u : 1u;
                    if(pirate) Battery.Guns[index]=state;
                    else Enemy.Guns[index]=state;
                    yield return end;
                    var model=pirate ? displayHands.Body(0) : guns.WatchModel(slot,worker);
                    Verify(model!=null,"visible loader "+code);
                    var load=pirate ? GunLoading.Jackal(Battery,index) : Range.Loading(Enemy,index);
                    var rig=model.Wardrobe;
                    if(k==-1 || k==0 || k==1)
                    {
                        Verify(rig.MatchVisible,"lit linstock at the working gun "+code);
                        if(k>=0) vent=Mathf.Max(vent,guns.VentGap(index,rig,pirate));
                    }
                    if(load.Time>.6f && load.Time<7.9f)
                        Verify(!rig.MatchVisible,"linstock put away for reloading "+code);
                    var staff=guns.RammerAt(index,pirate);
                    Verify(staff!=null && staff.Staff.gameObject.activeInHierarchy,"visible staff throughout reload "+code);
                    if(k==-16) originalStaff=staff.Staff;
                    Verify(originalStaff==staff.Staff,"same staff lifts and returns "+code);
                    if(load.Time<GunLoading.Lift || load.Time>GunLoading.SetDown)
                        Verify(staff.Parked,"staff in chocks while hands are free "+code);
                    else
                    {
                        samples++;
                        gap=Mathf.Max(gap,guns.GripError(index,pirate ? model : null));
                    }
                    if(load.Push>.999f)
                    {
                        pushed=true;
                        foreach(int sign in new[]{1,-1})
                            press=Mathf.Max(press,Vector3.Distance(model.Wardrobe.PalmContact(sign>0),
                                model.Root.parent.TransformPoint(load.Cheek(sign))));
                    }
                    if(save || record)
                    {
                        int side=load.Side;
                        var bed=Quaternion.Euler(0,!pirate && g.bow ? 0 : -90,0);
                        var eye=pivot+bed*new Vector3(side*3.04f,1.35f,-2.74f);
                        if(!pirate) eye=pivot+bed*new Vector3(-side*2.52f,1.56f,-3.05f);
                        if(!pirate && g.bow) eye=pivot+bed*new Vector3(.22f,1.94f,-3.05f);
                        var aim=pivot+bed*new Vector3(.30f*side,.10f,-.91f);
                        if(ropes && !pirate)
                        {
                            eye=pivot+bed*(g.bow ? new Vector3(.62f,1.56f,-2.23f)
                                : new Vector3(-side*2.23f,.84f,-1.47f));
                            aim=pivot+bed*new Vector3(g.bow ? .24f : -side*.25f,-.24f,-.57f);
                        }
                        if(footwork)
                        {
                            if(!pirate) eye=pivot+bed*new Vector3(-side*1.43f,2.44f,-2.89f);
                            aim=pivot+bed*new Vector3(side*.56f,-.16f,-1.09f);
                            if(k>=0 && load.Time>=GunLoading.SetDown)
                            {
                                eye=pivot+bed*new Vector3(side*1.32f,1.09f,.17f-load.Recoil);
                                aim=pivot+bed*new Vector3(side*.37f,-.20f,-.72f-load.Recoil);
                            }
                            if(g.bow) eye+=bed*Vector3.up;
                        }
                        if(save) CrewPlaytest.Picture(view,$"PG-Test-Gun{code}-{poseFrame}",Here(eye),Here(aim),1600);
                        if(record) CrewPlaytest.Picture(view,$"Drill/Deck{frame++:0000}",Here(eye),Here(aim));
                    }
                }
                Debug.Log($"PG-Test gun {code} match to vent {vent*1000:F2} mm");
                Verify(vent<.003f,"burning end contacts the touch hole "+code);
                Debug.Log($"PG-Test gun study {code} staff {gap*1000:F2} mm across {samples} samples, push {press*1000:F2} mm");
                Verify(gap<.015f && press<.015f && samples>0 && pushed,"hands at both tools "+code);
                if(footwork && (pirate || code==19))
                {
                    // Reproduce a sustained turn at the safe early handoff.
                    // The old gun stays fully run in. The pose on the wire
                    // starts from the firing post, away from the visual feet.
                    int side=pirate ? GunLoading.Jackal(Battery,0).Side : Range.Loading(Enemy,index).Side;
                    float min=float.MaxValue;
                    for(int k=-12;k<48;k++)
                    {
                        state.Remaining=duration-GunLoading.Elapsed(2.65f,duration);
                        var step=Vector3.right*Mathf.Min(pirate ? .94f : 4.2f,Mathf.Max(k,0)*CrewWatch.SprintSpeed/24);
                        if(pirate)
                        {
                            state.Owner=k<0 ? CrewWatch.Id(0) : 0;
                            Battery.Guns[index]=state;
                            if(k>=0)
                            {
                                Watch.Poses[0].Action=k<8 ? TaskAtSea.Walk : TaskAtSea.Ready;
                                Watch.Poses[0].Feet=home+step;
                                Watch.Poses[0].Facing=90;
                            }
                        }
                        else
                        {
                            Enemy.Guns[index]=state;
                            if(k>=0)
                            {
                                Range.Watch[slot][worker].Action=TaskAtSea.Walk;
                                Range.Watch[slot][worker].Gun=-1;
                                Range.Watch[slot][worker].Facing=90;
                                Range.Watch[slot][worker].Feet=home+step;
                            }
                        }
                        yield return end;
                        var m=pirate ? displayHands.Body(0) : guns.WatchModel(slot,worker);
                        var p=m.Root.localPosition-pivot;
                        float travel=pirate ? GunLoading.Jackal(Battery,0).Recoil : Range.Loading(Enemy,index).Recoil;
                        float rear=travel+(pirate ? 1.04f : .76f*g.scale);
                        // The working lane opens into the aisle past the rear wheel.
                        if(k>=0)
                        {
                            float behind=p.x-rear;
                            if(pirate) behind=Mathf.Min(behind,Battery.Centre(2).x-m.Root.localPosition.x-1.04f);
                            min=Mathf.Min(min,Mathf.Max(Mathf.Abs(p.z)-.86f,behind-.25f));
                        }
                        var eye=pivot+(pirate ? new Vector3(1.48f,1.44f,side*3.26f) : new Vector3(2.12f,3.78f,side*1.55f));
                        var at=pivot+new Vector3(1.75f,-.33f,side*.24f);
                        if(k==0 || k==8 || k==14 || k==25 || k==36)
                            CrewPlaytest.Picture(view,$"PG-Test-Turn{code}-{k}",Here(eye),Here(at),1600);
                        CrewPlaytest.Picture(view,$"Drill/Deck{frame++:0000}",Here(eye),Here(at));
                    }
                    Debug.Log($"PG-Test {code} clear of working side or aft of gun by {min:F3} m");
                    Verify(min>0,"detour round the paused carriage "+code);
                }
                if(pirate)
                {
                    Battery.Guns[0]=default;
                    Watch.Poses[0].Action=TaskAtSea.Ready;
                }
                else Range.Watch[slot][worker].Action=TaskAtSea.Ready;
            }
            if(!film)
                for(int code=4;code<=19;code++) if(code!=10) CheckCrossings(code);
            Debug.Log($"PG-Test cannon drill complete, {frame} frames");
            Application.Quit();
        }
    }
}
