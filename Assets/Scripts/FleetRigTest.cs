using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Freeze the camera and neighbouring mounts while advancing one reload.
        void PhotographGun(int slot)
        {
            var model=Range.Ships[slot];
            var plan=Range.Brigs[slot].Plan;
            int index=System.Array.FindIndex(plan.guns,g=>g.side<0 && g.at.y>0 && g.at.y<1.3f && g.at.z>0);
            Verify(index>=0,"weather deck gun");
            Vector3 p=plan.guns[index].at;
            int lane=slot/2;
            var battery=new PatrolBattery();
            Vector3 World(Vector3 local)=>Sea.ToWorld(model.Root.TransformPoint(local));
            GetComponent<GunView>().HideSightForCapture();
            void Snap(string label,float poseTime)
            {
                battery.Guns[PatrolBattery.Start(lane)]=new GunBattery.State{
                    Shot=1,Turn=(uint)index,Remaining=GunCycle.Reload-GunLoading.Elapsed(poseTime,GunCycle.Reload),Elevation=4};
                model.Rig.Battery(plan,battery,lane);
                FleetPhoto("PG-Test-"+label,World(p+new Vector3(3.55f,1.13f,-3.05f)),
                    World(p+new Vector3(.5f,-.12f,.04f)),57);
            }
            Snap("Port",0);
            Snap("Recoil",.24f);
            Snap("Loading",3f);
            Snap("Runout",GunLoading.End);
            model.Rig.Battery(plan,Enemy,lane);
        }

        void CheckGunMotion(int slot)
        {
            var vessel=Range.Brigs[slot];
            var plan=vessel.Plan;
            if(plan==null)return;
            var rig=Range.Ships[slot].Rig;
            Verify(rig.TruckVertices==616*plan.guns.Length,"four independent trucks per gun "+plan.key);
            var battery=new PatrolBattery();
            int lane=slot/2;
            int start=PatrolBattery.Start(lane);
            int other=(PatrolBattery.Start(lane+1)+start)/2;
            for(int i=0;i<plan.guns.Length;i++)
            {
                ref var gun=ref battery.Guns[plan.guns[i].side<0 ? start : other];
                gun=new GunBattery.State{Shot=1,Turn=(uint)i,Remaining=GunCycle.Reload-.24f};
                rig.Battery(plan,battery,lane);
                for(int p=0;p<plan.guns.Length;p++)
                    Verify(Mathf.Abs(rig.Travel(p)-(p==i ? .71f : 0))<.01f,"separate carriage "+plan.key);
                var motion=rig.Rolling(i);
                float roll=-.71f/(GunLoading.Radius*plan.guns[i].scale);
                Verify(Mathf.Abs(motion.x-Mathf.Cos(roll))<.001f && Mathf.Abs(motion.y-Mathf.Sin(roll))<.001f &&
                    Mathf.Abs(motion.z-motion.w)>.001f,"trucks roll as the line tightens "+plan.key);
                gun.Remaining=0;
                rig.Battery(plan,battery,lane);
                Verify(rig.Travel(i)==0 && rig.Rolling(i)==new Vector4(1,0,0,0),"run out "+plan.key);
            }
            float min=100;
            for(int k=0;k<96;k++)
            {
                float t=k*.31f;
                vessel.Heading=k*17;
                var pose=vessel.At(t);
                foreach(var g in plan.guns)
                {
                    var p=pose.position+pose.rotation*(g.at+(g.bow ? Vector3.forward : g.side*Vector3.right)*(GunBattery.Reach*g.scale));
                    min=Mathf.Min(min,p.y-Ocean.Level-Ocean.Rise(p,t));
                }
            }
            Verify(min>.67f,"dry ports "+plan.key+" "+min);
            Debug.Log($"PG-Test {plan.key} isolated recoil and runout {plan.guns.Length} guns, minimum bore {min:F2} m");
        }

        // Check the cooked surfaces as well as the helm order. Probe the
        // actual triangles in the spar frame, including the gathered roll.
        void CheckSailTargets(float hoist)
        {
            var target=Range.JackalHull;
            for(int i=0;i<target.Panels;i++)
            {
                var (surface,reef)=target.Panel(i);
                var vertices=surface.sharedMesh.vertices;
                var triangles=surface.sharedMesh.triangles;
                float amount=reef.Scale(hoist);
                bool struck=false;
                Vector3 Point(int k)
                {
                    var v=vertices[triangles[k]];
                    var p=reef.Gather(reef.Rest(v),amount);
                    Verify((p-surface.transform.TransformPoint(v)).sqrMagnitude<.000004f,"reef alignment T"+PirateTier+" panel "+i);
                    return p;
                }
                for(int j=0;j<triangles.Length;j+=303)
                {
                    var a=Point(j); var b=Point(j+1); var c=Point(j+2);
                    var normal=Vector3.Cross(b-a,c-a).normalized;
                    if(normal==Vector3.zero)continue;
                    var mid=(a+b+c)/3;
                    if(!surface.Raycast(new Ray(mid+normal*.08f,-normal),out _,.16f))continue;
                    struck=true;
                    break;
                }
                Verify(struck,"sail impact T"+PirateTier+" panel "+i+" spread "+amount);
            }
            Debug.Log($"PG-Test T{PirateTier} verified {target.Panels} sail targets at {hoist:P0}");
        }

        // Use the same camera and water-relative framing for stills and film.
        // Keep the horizon level so the ship's pitch and roll remain visible.
        IEnumerator CheckSailPositions(int tier,GunnerFrames film)
        {
            float mast=new[]{17.5f,22,22.4f,26,28.5f,31.4f,32.9f,35.5f,46.2f}[tier-1];
            float height=mast-Ocean.Level+view.WaterlineOffset;
            var end=new WaitForEndOfFrame();
            void Broadside(string label=null)
            {
                var eye=eyes.transform;
                var saved=new UnityEngine.Pose(eye.position,eye.rotation);
                float fov=eyes.fieldOfView;
                try
                {
                    var level=Quaternion.Inverse(Sea.Rotation)*Quaternion.Euler(0,display.Heading,0);
                    var offset=new Vector3(tier<4 ? 1.74f : -1.78f,.54f,-.89f);
                    eye.SetPositionAndRotation(level*(offset*height+Vector3.up*(Ocean.Level-Sea.Origin.y)),
                        level*Quaternion.LookRotation(new Vector3(0,.47f,.035f)-offset));
                    eyes.fieldOfView=43;
                    if(label==null) film.Write();
                    else view.Capture(label,1920);
                }
                finally
                {
                    eye.SetPositionAndRotation(saved.position,saved.rotation);
                    eyes.fieldOfView=fov;
                }
            }
            IEnumerator Hold(float seconds)
            {
                if(film==null)
                {
                    yield return new WaitForSeconds(seconds);
                    yield return end;
                    yield break;
                }
                for(int i=0;i<Mathf.RoundToInt(seconds*60);i++)
                {
                    yield return end;
                    Broadside();
                }
            }

            // Sail well clear of the inspection rows, as in the wind trial.
            sailing.Ship.Position=Vector2.down*690;
            sailing.Ship.Heading=0;
            aligned=false;
            int rate=Time.captureFramerate;
            if(film!=null) Time.captureFramerate=60;
            crew[LocalId].Pose.Feet=PilotStance;
            OrderHelm(Sailing.Order.Take);
            try
            {
                Verify(Piloting,"sail trial helm T"+tier);
                yield return new WaitForSeconds(.45f);
                if(tier==1)
                    FleetPhoto("PG-Test-DistantFleet",new Vector3(-340,7,-348),new Vector3(-306,17,130),37,1920);
                float previous=0;
                foreach(float canvas in new[]{0,.25f,.5f,1})
                {
                    if(canvas>0) OrderHelm(Sailing.Order.Raise);
                    yield return Hold((canvas-previous)*Sailing.SetSailSeconds+(film==null ? .25f : .75f));
                    float scale=ShipFittings.Hoist(canvas);
                    Verify(sailing.Ship.Canvas==canvas && Range.JackalHull.PanelScale==scale &&
                        (OnJackal || view.FittedModel.Rig.Hoist==scale),"canvas T"+tier+" at "+canvas);
                    CheckSailTargets(scale);
                    Broadside($"PG-Test-Sails-T{tier}-{canvas*100:000}");
                    previous=canvas;
                }
                var eye=PilotStance+Vector3.up*1.57f;
                if(tier>=8)
                {
                    OrderHelm(Sailing.Order.Release);
                    yield return end;
                    FleetPhoto("PG-Test-Helm"+tier,Sea.ToWorld(eye),Sea.ToWorld(eye+Vector3.forward*9-Vector3.up),78);
                    FleetPhoto("PG-Test-Hold"+tier,Sea.ToWorld(new Vector3(1,-.97f,-8)),Sea.ToWorld(new Vector3(1,-1.46f,3)),76);
                    FleetPhoto("PG-Test-Flags"+tier,Sea.ToWorld(new Vector3(-19,12,-36)),Sea.ToWorld(new Vector3(0,12,-20)),67);
                    crew[LocalId].Pose.Feet=PilotStance;
                    OrderHelm(Sailing.Order.Take);
                }
                if(film!=null)
                {
                    OrderHelm(Sailing.Order.Lower);
                    yield return Hold(.65f);
                    Verify(sailing.Ship.Canvas is >.5f and <1,"partial furl T"+tier);
                    OrderHelm(Sailing.Order.Raise);
                    yield return Hold(1.15f);
                    Verify(sailing.Ship.Canvas==1,"reversed furl T"+tier);
                }
                for(int i=0;i<3;i++) OrderHelm(Sailing.Order.Lower);
                yield return Hold(Sailing.SetSailSeconds+.7f);
                Verify(!Range.Engaged && sailing.Ship.Canvas==0 && (OnJackal || view.FittedModel.Rig.Hoist==ShipFittings.Hoist(0)),
                    "furled T"+tier);
                Debug.Log($"PG-Test T{tier} raised through all four settings and furled, film={film!=null}");
                if(tier>=8)
                {
                    OrderHelm(Sailing.Order.Release);
                    yield return end;
                    FleetPhoto("PG-Test-Furled"+tier,Sea.ToWorld(eye),Sea.ToWorld(eye+Vector3.forward*9-Vector3.up),78);
                    FleetPhoto("PG-Test-Reefed"+tier,Sea.ToWorld(new Vector3(-19,12,-36)),Sea.ToWorld(new Vector3(0,12,-20)),67);
                }
            }
            finally
            {
                if(Piloting) OrderHelm(Sailing.Order.Release);
                Time.captureFramerate=rate;
            }
        }

        // Film a neighbour from outside the crew ship. Change the eye
        // before LateUpdate so both cameras see the same side of the hull.
        IEnumerator MooringFilm(Vector3 at)
        {
            int rate=Time.captureFramerate;
            var eye=eyes.transform;
            var end=new WaitForEndOfFrame();
            using var film=new GunnerFrames();
            try
            {
                Time.captureFramerate=60;
                at.y=Ocean.Level;
                for(int frame=0;frame<360;frame++)
                {
                    yield return null;
                    var saved=new UnityEngine.Pose(eye.position,eye.rotation);
                    float fov=eyes.fieldOfView;
                    try
                    {
                        float u=Mathf.SmoothStep(0,1,frame/359f);
                        var from=Sea.ToDeck(at+new Vector3(-25,2.75f+5*u,-11));
                        var target=Sea.ToDeck(at+Vector3.up*2.5f);
                        eye.SetPositionAndRotation(from,Quaternion.LookRotation(target-from,
                            Quaternion.Inverse(Sea.Rotation)*Vector3.up));
                        eyes.fieldOfView=54;
                        yield return end;
                        view.PrepareWaterFilm();
                        film.Write();
                        if(frame is 30 or 120 or 220 or 330)
                        {
                            string name=$"PG-Test-Mirror-{frame:000}";
                            view.Capture(name,1920);
                            view.CaptureWithoutReflection(name);
                            Debug.Log($"{name} sea {Sea.Time:F3}s");
                        }
                    }
                    finally
                    {
                        eye.SetPositionAndRotation(saved.position,saved.rotation);
                        eyes.fieldOfView=fov;
                    }
                }
            }
            finally { Time.captureFramerate=rate; }
        }

        IEnumerator FleetRigTest()
        {
            GetComponent<GunView>().HideSightForCapture();
            yield return new WaitForSeconds(2);
            float limit=Time.realtimeSinceStartup+120;
            while(view.DisplayCount<18 && Time.realtimeSinceStartup<limit)yield return null;
            int total=0;
            for(int i=0;i<18;i++)
            {
                int code=i/2+1+i%2*10;
                total+=WarshipPlan.Get(code)?.posts.Length ?? Range.Watch[i/2*2].Length;
            }
            Verify(view.DisplayCount==18 && view.DisplayCrew==total,"display crew");
            Debug.Log("PG-Test peaceful watch "+total);
            for(int i=0;i<18;i++)
            {
                var berth=PatrolRange.Displays[i];
                float side=Mathf.Sign(berth.at.x);
                sailing.Ship.Position=berth.at-new Vector2(side*30,0);
                sailing.Ship.Heading=side*90;
                aligned=false;
                yield return new WaitForSeconds(.36f);
                Verify(!Range.Engaged,"peaceful berth "+i);
                yield return new WaitForEndOfFrame();
                Verify(view.CheckWaterline(i),"dry naval hull "+i);
                if(i==7 || i==17)
                {
                    var at=new Vector3(berth.at.x,0,berth.at.y);
                    if(i==7 && HasFlag("-waterlineFilm")) yield return MooringFilm(at);
                    FleetPhoto("PG-Test-Mooring"+i,at+new Vector3(-16,i==17 ? 10 : 5,-9),at+new Vector3(-2,i==17 ? 6 : 2,0),59);
                }
            }
            helmTest=true;
            using var film=HasFlag("-sailFilm") ? new GunnerFrames() : null;
            var mooring=sailing.Ship.Position;
            for(int tier=1;tier<=9;tier++)
            {
                sailing.Ship.Position=mooring;
                sailing.Ship.Speed=0;
                aligned=false;
                if(tier>1)
                {
                    Shipyard.Toggle();
                    if(!Shipyard.Menu.ManagingShips) Shipyard.Menu.Click(305,42);
                    Shipyard.Menu.Click(UpgradeMenu.CardLeft(tier-1)+130,UpgradeMenu.CardTop(tier-1)+94);
                    Verify(PirateTier==tier,"fit trial "+tier);
                }
                yield return new WaitForFixedUpdate();
                yield return null;
                Verify(Hands.Roster.Count==Hands.Limit,"full complement "+tier);
                for(int i=0;i<4;i++)
                {
                    int have=0;
                    foreach(var hand in Hands.Roster) if(hand.Specialty==Specialties[i])have++;
                    Verify(have==Complement[tier-1,i],"crew guide "+tier+" "+Specialties[i]);
                }
                yield return new WaitForEndOfFrame();
                Verify(view.CheckWaterline(),"dry pirate hull "+tier);
                Verify(!Range.Engaged && Range.Inspecting,"no automatic pursuit T"+tier);
                yield return CheckSailPositions(tier,tier is 1 or 4 or 9 ? film : null);
                if(tier==1)continue;
                var rig=view.FittedModel.Rig;
                Verify(rig.Sails.Count==Range.JackalHull.Panels && rig.Flags>0,"rig "+tier);
                yield return new WaitForSeconds(.22f);
                Verify(rig.Fly>0,"wind T"+tier);
                float min=100;
                var sample=new Sailing{Hull=Vessel};
                for(int k=0;k<800;k++)
                {
                    sample.Ship.Heading+=.28f;
                    sample.Step(.02f);
                    if(k%5!=0)continue;
                    var s=sample.Ship;
                    FloatHull(ref s);
                    var sea=new Ocean.Frame(s);
                    for(int j=0;j<Battery.Guns.Length;j++)
                    {
                        var p=sea.ToWorld(Battery.Centre(j)+Battery.Axis(j,0,0)*Vector3.forward*Battery.Length(j));
                        min=Mathf.Min(min,p.y-Ocean.Level-Ocean.Rise(p,sea.Time));
                    }
                }
                Debug.Log($"PG-Test P{tier} hires {Hands.Limit} flags {rig.Flags} sails {rig.Sails.Count} minimum bore {min:F2} m");
                Verify(min>.4f,"pirate bore "+tier);
            }
            Shipyard.Toggle();
            Shipyard.Menu.Click(UpgradeMenu.CardLeft(0)+130,UpgradeMenu.CardTop(0)+94);
            Verify(PirateTier==1 && Hands.Roster.Count==2 && Hands.Reserve==36,"reserve");
            Debug.Log("PG-Test fleet rigging passed");
            Application.Quit();
        }
    }
}
