using System;
using System.Collections;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        delegate IEnumerator FilmFrames(int count,Action<int> input,int settle=60,Func<bool> finished=null);

        // Cheap numeric runs retain the camera aspect and update order.
        // The smaller viewport affects distant LOD and patrol cadence.
        // For those checks retain the native gameplay target instead.
        sealed class FilmMeasurementView : IDisposable
        {
            readonly Camera camera;
            readonly RenderTexture previous;
            readonly RenderTexture target=new(160,90,16);
            internal FilmMeasurementView(Camera eyes)
            {
                camera=eyes;
                previous=eyes.targetTexture;
                target.Create();
                eyes.targetTexture=target;
            }
            public void Dispose()
            {
                if(camera) camera.targetTexture=previous;
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }

        void FilmLook(Vector3 target)
        {
            var line=target-crew[LocalId].Pose.Eye;
            command.Yaw=Mathf.Repeat(Bearing(line),360);
            pitch=-Mathf.Atan2(line.y,new Vector2(line.x,line.z).magnitude)*Mathf.Rad2Deg;
        }

        // A second set of commands in the ordinary solo simulation. The same
        // LateUpdate path poses the shipmate that a client would see over LAN.
        Sailor FilmPartner(Vector3 feet,float facing=0)
        {
            // A solo fleet respawn assigns the local walk. Keep its stored
            // floor and jump state separate from this additional player.
            var localWalk=deckWalk;
            var sailor=JoinDeck(2);
            deckWalk=localWalk;
            sailor.Pose.Feet=feet;
            // A fleet respawn can be on a raised deck. Start the guest's
            // floor on the selected deck, then let normal movement take over.
            if(!OnJackal) sailor.Walk=new PirateWalk(Vessel,feet.y,Outfit);
            sailor.Pose.Yaw=sailor.Input.Yaw=facing;
            sailor.Outfit=sailor.Bag.Outfit;
            sailor.Strap=sailor.Bag.Stowed();
            sailor.Look=sailor.Bag.Look();
            sailor.Figure=view.MakeSailor(2,feet);
            crew.Add(2,sailor);
            return sailor;
        }

        // Standalone automated coverage. Record the same game camera, after LateUpdate,
        // as the cutlass trial.
        IEnumerator VoyageFilm()
        {
            string[] args=Environment.GetCommandLineArgs();
            string shot=args[Array.IndexOf(args,"-voyageFilm")+1];
            FilmFocusArgs(args);
            bool measure=HasFlag("-voyageMeasure");
            bool small=measure && !HasFlag("-voyageFullMeasure");
            bool sentry=shot.EndsWith("Watch",StringComparison.Ordinal);
            string scene=sentry ? shot.Substring(0,shot.Length-5) : shot;
            string revision=Environment.GetEnvironmentVariable("PG_TEST_REVISION") ?? Application.buildGUID;
            Debug.Log($"PG-Test {revision} voyage {shot} build {Application.buildGUID}");
            helmTest=freeTestCursor=true;
            Time.captureFramerate=60;
            UnityEngine.Random.InitState(1710);
            var end=new WaitForEndOfFrame();
            var me=crew[LocalId];
            if(PatrolBoard) Hands=new Crew(1710);
            yield return end;
            yield return end;
            if(measure) Debug.Log("PG-Test measurements only, 60 Hz, no recording, "+(small ? "reduced" : "native"));
            using(var reduced=small ? new FilmMeasurementView(eyes) : null)
            using(var film=measure ? null : new GunnerFrames())
            using(var csv=new StreamWriter("PG-Test-film.csv"))
            using(var cast=new StreamWriter("PG-Test-players.csv"))
            using(var work=PatrolBoard ? null : new StreamWriter("PG-Test-work.csv"))
            using(var patch=scene is "Caulk" or "Damage" or "Carpenter" ? new StreamWriter("PG-Test-brace.csv") : null)
            using(var goods=scene is "Chest" or "Cargo" or "Porter" or "Shelf" or "Coffer" or "Berth" or "Prize" or "Ashore" or "Delivery"
                or "Locker" or "Bay" or "Rings" or "Cradle" ?
                new StreamWriter("PG-Test-goods.csv") : null)
            using(var palms=scene is "Gunner" or "Larboard" or "Starboard" or "Battery" or "Heave" or "Breech" or "Cheeks" ?
                new StreamWriter("PG-Test-palms.csv") : null)
            using(var space=new FilmSpace(this))
            {
                csv.WriteLine("revision,frame,sea,x,y,z,yaw,pitch,hand,shots,swings,thrust,remaining,guard,stock,hp,opponent,stage,boardingClock,x2,y2,z2,yaw2,crouch2,gun,helm,leaks,bucket,water,cargo,aid,hand2,shots2,swings2,thrust2,remaining2,guard2,stock2,aid2,authority");
                cast.WriteLine("frame,side,index,role,action,take,age,hp,reaction,reactionLeft,x,y,z,yaw,u,v,depth,authorityAge");
                palms?.WriteLine("frame,gun,clock,hand,push,padMM,shaftMM,grip,wristBend,elbowBend,palmTilt,px,py,pz,tx,ty,tz,wx,wy,wz,ex,ey,ez,fingersPct,workingSide");
                work?.WriteLine("frame,actor,id,motionId,progress,x,y,z,hipsX,hipsY,hipsZ,rx,ry,rz,lx,ly,lz");
                patch?.WriteLine("frame,open,held,placed,progress,bail,x,y,z,centreMM,tilt,lowerMM,upperMM,nail,headMM");
                goods?.WriteLine("frame,id,kind,location,carrier,slot,shown,x,y,z,rx,ry,rz,rw,minX,minY,minZ,maxX,maxY,maxZ,upperMM,prizeUpperMM");
                int n=0;
                IEnumerator Shoot(int count,Action<int> input,int settle=60,Func<bool> finished=null)
                {
                    for(int f=-settle;f<count;f++)
                    {
                        if(f>=0) input(f);
                        yield return end;
                        if(f<0) continue;
                        if(n==0) Debug.Log($"PG-Test film origin {Time.frameCount}");
                        var p=me.Pose.Feet;
                        var w=me.Weapon;
                        crew.TryGetValue(2,out var mate);
                        csv.Write(FormattableString.Invariant($"{revision},{n++},{Sea.Time:F4},{p.x:F4},{p.y:F4},{p.z:F4},{command.Yaw:F3},{pitch:F3},{InHand},{me.Shots},{me.Thrusts},{w.Thrust:F4},{w.Remaining:F4},{w.Guarding},{w.Stock},{me.Health.HP},{Range.Practice?[0].Health.HP},{fight.Stage},{fight.Clock:F4}"));
                        csv.Write(FormattableString.Invariant($",{mate?.Pose.Feet.x:F4},{mate?.Pose.Feet.y:F4},{mate?.Pose.Feet.z:F4},{mate?.Pose.Yaw:F3},{mate?.Pose.Lowered:F4},{LocalGun},{Piloting},{Hull.Leaks},{LocalStroke:F4},{Hull.Water:F3},{Carrying},{me.Aid.Seconds:F4}"));
                        csv.WriteLine(FormattableString.Invariant($",{mate?.Weapon.Kind},{mate?.Shots},{mate?.Thrusts},{mate?.Weapon.Thrust:F4},{mate?.Weapon.Remaining:F4},{mate?.Weapon.Guarding},{mate?.Weapon.Stock},{mate?.Aid.Seconds:F4},{sailing.Ship.Seconds:F5}"));
                        space.Sample(n-1);
                        if(work!=null) FilmWork(work,goods,n-1);
                        if(patch!=null) FilmBrace(patch,n-1);
                        if(palms!=null)
                        {
                            int post=Battery.Held(CrewWatch.Id(0));
                            var model=displayHands?.Body(0);
                            if(post>=0 && model!=null && model.Wardrobe)
                                model.Wardrobe.FilmPalms(palms,n-1,post,model.Root.parent);
                        }
                        WriteFilmFrame(scene,n-1,film,cast,space);
                        if(finished?.Invoke()==true) break;
                    }
                }
                switch(scene)
                {
                    case "Cutlass":
                    case "Bayonet":
                    {
                        bool sword=scene=="Cutlass";
                        PracticeOnDeck(sentry);
                        me.Pose.Feet=Range.Practice[0].Feet-Vector3.forward*(sword ? 1.19f : 1.22f);
                        pitch=11;
                        yield return Shoot(365,f=>
                        {
                            int key=sword ? Inventory.Melee : Inventory.Rifle;
                            if(f==12 || f==316) Equip(key);
                            if(sword && f==59) {testGuard=true; RequestFirearm(FirearmAction.Parry);}
                            if(f==112) testGuard=false;
                            if(f==127 || f==184 || f==235 || f==281)
                                RequestFirearm(FirearmAction.Fire);
                            // Back out of range to check the missed last swing.
                            command.Move=f>=251 && f<266 ? Vector2.down : Vector2.zero;
                        });
                        Verify(me.Thrusts==4 && me.Shots==0,"four swings without a shot");
                        break;
                    }
                    case "Pistol":
                    case "Musket":
                    {
                        bool rifle=shot=="Musket";
                        int key=rifle ? Inventory.Rifle : Inventory.Pistol;
                        int endLoad=146+(int)(ReloadTime(Bag[key].Kind)*60);
                        command.Yaw=273;
                        pitch=3;
                        yield return Shoot(endLoad+222,f=>
                        {
                            if(f==12 || f==endLoad+111) Equip(key);
                            if(f==58 || f==endLoad+10) testSight=true;
                            if(f==89 || f==endLoad+39) RequestFirearm(FirearmAction.Fire);
                            if(f==118 || f==endLoad+70) testSight=false;
                            if(f==146 || f==endLoad+76) RequestFirearm(FirearmAction.Reload);
                            if(!rifle && (f==endLoad+139 || f==endLoad+190)) Equip(Inventory.BaseKeys);
                        });
                        Verify(me.Shots==2 && Bag[key].Spent && me.Weapon.Remaining==0,"second shot and cancelled reload");
                        break;
                    }
                    case "Compass":
                        yield return MoveTestGear(Inventory.PackStart,0,Item.Compass,Time.realtimeSinceStartup+10);
                        command.Yaw=270;
                        pitch=2;
                        SetWalkFov(65);
                        Equip(0);
                        yield return Shoot(360,f=>
                        {
                            // Look west, turn through north and finish looking east.
                            command.Yaw=Mathf.Repeat(270+90*Fade(32,163,f)+90*Fade(197,328,f),360);
                            Verify(HeldTool==Item.Compass && !GripVisible,"compass held while turning");
                        });
                        break;
                    case "Spyglass":
                        command.Yaw=267;
                        pitch=-4;
                        yield return Shoot(312,f=>
                        {
                            if(f==0) Equip(0);
                            testSight=f>=32 && f<231;
                            command.Yaw=267+9*Fade(87,215,f);
                            pitch=-4+6*Fade(87,215,f);
                            if(f==25 || f==300) Verify(Spyglass.InFrame && !UsingSpyglass,"glass in hand");
                            if(f==90) Verify(Spyglass.AtFullZoom,"spyglass focused");
                        });
                        Verify(!UsingSpyglass && Spyglass.InFrame,"glass lowered to the ready position");
                        break;
                    case "Edge":
                    case "Cross":
                    case "Point":
                    case "Scope":
                    case "Strap":
                    case "Sidearm":
                    case "Longarm":
                    case "Wound":
                        Equip(0);
                        yield return VoyagePartnerFilm(scene,Shoot,sentry);
                        break;
                    case "Splinter":
                    case "SplinterPort":
                        Equip(0);
                        yield return VoyageInjuryFilm(Shoot,scene=="SplinterPort");
                        break;
                    case "GuardGun":
                    case "GuardWatchman":
                        yield return VoyageGuardFilm(scene=="GuardWatchman",Shoot);
                        break;
                    case "PortGlass":
                    case "PortPistol":
                    case "PortRifle":
                        Equip(0);
                        yield return VoyagePartnerFilm(scene switch {
                            "PortPistol"=>"Sidearm","PortRifle"=>"Longarm",_=>"Scope"
                        },Shoot,sentry);
                        break;
                    case "PortWheel":
                    case "Spokes":
                        yield return VoyageShipFilm("Wheel",Shoot);
                        break;
                    case "Profile":
                    case "Heel":
                        yield return VoyageShipFilm(shot=="Profile" ? "Stride" : "Step",Shoot);
                        break;
                    case "Surgeon":
                    case "Damage":
                    case "Caulk":
                    case "Battery":
                    case "Breech":
                    case "Heave":
                    case "Cheeks":
                    case "Brace":
                        yield return VoyageShipFilm(shot switch {
                            "Surgeon"=>"Doctor","Damage" or "Caulk"=>"Carpenter","Brace"=>"Splinters",_=>"Gunner"
                        },Shoot);
                        break;
                    default: yield return VoyageShipFilm(shot,Shoot); break;
                }
                Debug.Log($"PG-Test {revision} {shot} {(measure ? "measured" : "captured")} {n} frames");
            }
            Debug.Log($"PG-Test {revision} {shot} voyage film passed");
            Application.Quit();
        }

        void WriteFilmFrame(string shot,int frame,GunnerFrames film,StreamWriter cast,FilmSpace space)
        {
            bool partner=shot is "Edge" or "Cross" or "Point" or "Sidearm" or "Longarm" or "Wound" or "Profile" or "Heel"
                or "Scope" or "PortGlass" or "PortPistol" or "PortRifle" or "Spokes" or "PortWheel" or "Strap" or "GuardWatchman";
            bool work=shot is "Splinter" or "SplinterPort" or "Surgeon" or "Damage" or "Battery" or "Breech" or "Heave" or "Cheeks" or "Starboard"
                or "Brace" or "Shelf" or "Coffer" or "Berth" or "Prize" or "Ashore" or "Bunk" or "Rouse"
                or "Locker" or "Bay" or "Rings" or "Cradle" or "Caulk" or "Roll";
            bool board=shot is "Hooks" or "Skirmish" or "Volley" or "Finish" or "Lead" or "Rally" or "Quarterdeck" or "Passage" or "Axe" or "Hatch"
                or "Return" or "Footing" || shot=="Delivery" && filmFocus>=0;
            // For the reverse longarm film leave the captain's live camera
            // and own first-person rig exactly as the gameplay renderer set them.
            if(shot=="Longarm" && filmReverse && MusketTake.Get("Idle")!=null) partner=false;
            if(!partner && !work && !board)
            {
                space.Screen(frame,eyes,false);
                FilmCast(cast,frame);
                film?.Write();
                return;
            }
            // External replay, using the same camera and the same render
            // path as CrewPlaytest.Picture. Restore it before simulation.
            var t=eyes.transform;
            var position=t.position;
            var rotation=t.rotation;
            float fov=eyes.fieldOfView;
            var grip=t.Find("Firearm grip");
            bool visible=grip && grip.gameObject.activeSelf;
            var glass=t.Find("Spyglass");
            bool carried=glass && glass.gameObject.activeSelf;
            try
            {
                if(visible) grip.gameObject.SetActive(false);
                if(carried) glass.gameObject.SetActive(false);
                if(shot is "Splinter" or "SplinterPort") InjuryCamera(frame,shot=="SplinterPort");
                else if(partner) FilmPartnerCamera(shot,frame);
                else if(work) FilmWorkCamera(shot,frame);
                else FilmBoardCamera(shot,frame);
                space.Screen(frame,eyes,true);
                FilmCast(cast,frame);
                film?.Write();
            }
            finally
            {
                t.SetPositionAndRotation(position,rotation);
                eyes.fieldOfView=fov;
                if(visible) grip.gameObject.SetActive(true);
                if(carried) glass.gameObject.SetActive(true);
            }
        }

        // u,v are the projected chest position. Geometry may obscure a sailor.
        // Keep the whole cast, including off-camera actors and casualties.
        void FilmCast(StreamWriter cast,int frame)
        {
            void Row(string side,int i,string role,TaskAtSea action,int take,float start,int hp,
                CrewReaction reaction,Vector3 p,float yaw)
            {
                var uv=eyes.WorldToViewportPoint(p+Vector3.up*1.1f);
                string cause=reaction.Active ? reaction.Cause.ToString() : "";
                cast.WriteLine(FormattableString.Invariant($"{frame},{side},{i},{role},{action},{take},{Sea.Time-start:F4},{hp},{cause},{reaction.Remaining:F3},{p.x:F3},{p.y:F3},{p.z:F3},{yaw:F1},{uv.x:F4},{uv.y:F4},{uv.z:F3},{sailing.Ship.Seconds-start:F5}"));
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var p=Watch.Poses[i];
                if(p.Recruit!=0) Row("crew",i,Hands.Find(p.Recruit).Order.ToString(),p.Action,p.Take,
                    p.ActionStart,p.Health.HP,p.Reaction,p.Feet,p.Facing);
            }
            if(!fight.Active) return;
            var guards=Range.Watch[fight.Ship];
            for(int i=0;i<guards.Length;i++)
            {
                var g=guards[i];
                Row("watch",i,g.Role.ToString(),g.Action,g.Take,g.ActionStart,g.Health.HP,g.Reaction,
                    crossing.Here(g.Feet),g.Facing);
            }
        }
    }
}
