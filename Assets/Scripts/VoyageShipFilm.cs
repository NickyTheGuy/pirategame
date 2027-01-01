using System;
using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator VoyageShipFilm(string shot,FilmFrames shoot)
        {
            var me=crew[LocalId];
            if(shot!="Rescue") Equip(0); // Stow the resting musket.
            switch(shot)
            {
                case "Step":
                {
                    me.Pose.Feet=new Vector3(.49f,0,-.89f);
                    var mate=FilmPartner(new Vector3(.12f,0,-3.27f));
                    SelectFirearm(mate,-1);
                    FilmLook(mate.Pose.Feet+Vector3.up);
                    if(HasFlag("-voyageJumpCheck"))
                    {
                        // Real controller inputs. Leave room to settle before
                        // the next takeoff, with either foot leading.
                        Vector2[] paths={Vector2.zero,Vector2.left,Vector2.down,Vector2.right};
                        var start=mate.Pose.Feet;
                        float height=0;
                        int landed=0;
                        yield return shoot(112*paths.Length,f=>
                        {
                            int i=f/112,n=f%112;
                            if(n==0) { start=mate.Pose.Feet; height=0; }
                            mate.LastInput=Time.time;
                            mate.Input=new Command {
                                Move=paths[i]*(.341f*(Fade(12,19,n)-Fade(76,83,n))),
                                Buttons=(byte)(n>=29 && n<32 ? DeckLayout.Jump : 0)
                            };
                            var feet=mate.Pose.Feet;
                            FilmLook(feet+Vector3.up);
                            height=Mathf.Max(height,feet.y-start.y);
                            if(n!=111) return;
                            var delta=new Vector2(feet.x-start.x,feet.z-start.z);
                            float along=Vector2.Dot(paths[i],delta);
                            Debug.Log($"PG-Test jump {i} height {height:F3} m, travel {delta:F3}, land {feet.y:F3}");
                            if(height>.47f && Mathf.Abs(feet.y)<.002f &&
                                (i==0 ? delta.magnitude<.045f : along>.38f)) landed++;
                        });
                        Verify(landed==paths.Length,"stand, left, backwards and right jump with grounded landings");
                        break;
                    }
                    float widest=0,furthest=0,low=0;
                    yield return shoot(669,f=>
                    {
                        mate.LastInput=Time.time;
                        float x=-(Fade(81,91,f)-Fade(125,135,f))+
                            Fade(152,162,f)-Fade(214,224,f);
                        float z=-(Fade(265,275,f)-Fade(338,348,f))+
                            Fade(358,368,f)-Fade(430,440,f);
                        mate.Input=new Command{Move=new Vector2(x,z)*.37f};
                        if(f>=464 && f<573)
                        {
                            mate.Input.Buttons=DeckLayout.Crouch;
                            if(f>=485 && f<550) mate.Input.Move=Vector2.left*.49f;
                        }
                        var feet=mate.Pose.Feet;
                        FilmLook(feet+Vector3.up*(1-.47f*mate.Pose.Lowered));
                        widest=Mathf.Max(widest,Mathf.Abs(feet.x));
                        furthest=Mathf.Min(furthest,feet.z);
                        low=Mathf.Max(low,mate.Pose.Lowered);
                    });
                    Debug.Log($"PG-Test steps {widest:F3}, {furthest:F3}, crouch {low:F2}, end {mate.Pose.Feet}");
                    Verify(widest>.76f && furthest<-4.5f && low>=DeckLayout.CrouchDrop-.001f &&
                        mate.Pose.Lowered<.01f,"side, back, crouch and stand");
                    break;
                }
                case "StrideBow":
                case "Stride":
                {
                    me.Pose.Feet=shot=="Stride" ? new Vector3(1.95f,0,-2.19f) : new Vector3(-1.84f,0,3.97f);
                    var mate=FilmPartner(new Vector3(-.82f,0,-6.73f));
                    void Track() => FilmLook(mate.Pose.Feet+Vector3.up*(.98f-.52f*mate.Pose.Lowered));
                    Track();
                    float far=-10,high=0;
                    yield return shoot(562,f=>
                    {
                        // A deck-length acceleration, a stepping turn, then a
                        // sprint and a jump along the mast's port side.
                        ref var input=ref mate.Input;
                        mate.LastInput=Time.time;
                        input.Yaw=180*Fade(303,350,f)-90*Fade(438,490,f);
                        float speed=1.55f*Fade(64,76,f)+1.25f*Fade(180,192,f)+1.7f*Fade(242,254,f);
                        speed*=1-Fade(278,296,f);
                        if(f>=350) speed=DeckLayout.Speed*(Fade(350,359,f)-Fade(418,432,f));
                        input.Move=Vector2.up*(speed/DeckLayout.Speed);
                        input.Buttons=(byte)(f>=350 && f<433 ? DeckLayout.Sprint : 0);
                        if(f==383 || f==384) input.Buttons|=DeckLayout.Jump;
                        if(f>=475 && f<538)
                        {
                            input.Buttons=DeckLayout.Crouch;
                            input.Move=Vector2.left*.52f;
                        }
                        far=Mathf.Max(far,mate.Pose.Feet.z);
                        high=Mathf.Max(high,mate.Pose.Feet.y);
                        Track();
                    });
                    Debug.Log($"PG-Test furthest {far:F3} m, jump {high:F3} m, end {mate.Pose.Feet}");
                    Verify(far>1 && high>.47f && mate.Pose.Feet.y==0,"full stride and grounded landing");
                    break;
                }
                case "StairHold":
                case "Stairs":
                case "StairEye":
                {
                    bool aboard=shot=="StairEye";
                    me.Pose.Feet=shot=="StairHold" ? new Vector3(.91f,DeckLayout.Hold,-.66f) : new Vector3(1.82f,0,1.45f);
                    var start=new Vector3(.01f,0,4.39f);
                    var mate=aboard ? me : FilmPartner(start,180);
                    mate.Pose.Feet=start;
                    if(aboard){ command.Yaw=180; pitch=28; }
                    else FilmLook(start+Vector3.up);
                    bool below=false;
                    int delay=0,clock=0;
                    // Turn on the flat floor, never in mid-climb. Preserve
                    // the old input schedule if the stairs take no longer.
                    yield return shoot(1200,frame=>
                    {
                        var feet=mate.Pose.Feet;
                        below|=feet.y<=DeckLayout.Hold+.01f;
                        int f=frame-delay;
                        if((f==194 && feet.z>1.14f) || (f==364 && feet.y<-.38f) ||
                            (f==428 && feet.z<4.2f))
                        {
                            delay++;
                            f--;
                        }
                        clock=f;
                        float yaw=180*(1-Fade(207,262,f));
                        float gait=f>=25 && f<205 && feet.z>1.14f || f>=265 && f<488 && feet.z<4.2f ? .36f : 0;
                        var input=new Command{Yaw=yaw,Move=Vector2.up*gait};
                        if(aboard)
                        {
                            command=input;
                            pitch=28-34*Fade(207,262,f)+13*Fade(364,440,f);
                        }
                        else
                        {
                            mate.LastInput=Time.time;
                            mate.Input=input;
                            FilmLook(feet+Vector3.up*Mathf.Lerp(1.05f,1.38f,feet.y/DeckLayout.Hold));
                        }
                    },60,()=>clock>=532);
                    Debug.Log($"PG-Test stair transit added {delay} frames");
                    Verify(clock>=532 && below && mate.Pose.Feet.y==0 && mate.Pose.Feet.z>3.16f,"stairs down and up");
                    break;
                }
                case "Wheel":
                case "Helm":
                {
                    bool close=shot=="Wheel";
                    var eye=new Vector3(-.78f,.45f,-7.82f);
                    me.Pose.Feet=eye;
                    var mate=close ? FilmPartner(new Vector3(.71f,.45f,-7.83f)) : me;
                    if(close) SelectFirearm(mate,-1);
                    ulong id=close ? 2UL : LocalId;
                    FilmLook(PilotStance+Vector3.up*1.14f);
                    void Order(Sailing.Order order,int side=0) => ApplyHelm(id,new Sailing.Request
                        {Order=order,Direction=side,Turn=sailing.Ship.Turn});
                    yield return shoot(478,f=>
                    {
                        if(f==38) Order(Sailing.Order.Take);
                        if(f==63)
                        {
                            Verify(sailing.Ship.Pilot==id,"took helm");
                            Order(Sailing.Order.Raise);
                        }
                        if(f==102) Order(Sailing.Order.Raise);
                        if(f>=76 && f<403 && f%5==0) Order(Sailing.Order.Steer,f<202 ? -1 : f<223 || f>=364 ? 0 : 1);
                        if(f==411) Order(Sailing.Order.Release);
                        if(close)
                        {
                            mate.LastInput=Time.time;
                            me.Pose.Feet=Vector3.Lerp(eye,new Vector3(.77f,.45f,-7.82f),Fade(167,328,f));
                            FilmLook(PilotStance+Vector3.up*1.14f);
                        }
                        else if(Piloting)
                        {
                            orbit=44*Fade(65,393,f);
                            elevation=19-10*Fade(65,393,f);
                        }
                    });
                    Verify(sailing.Ship.Speed>1 && sailing.Ship.Pilot==0,"wheel released under way");
                    break;
                }
                case "Cannon":
                {
                    int gun=NearbyGun;
                    Verify(gun>=0,"gun within reach");
                    FilmLook(GunBattery.Pivot(gun));
                    var sight=GetComponent<GunView>();
                    const int fireAt=94;
                    int leaveAt=fireAt+Mathf.CeilToInt(Battery.ReloadTime*60)+59;
                    yield return shoot(leaveAt+85,f=>
                    {
                        if(f==30) GunCommand(gun,GunBattery.Action.Take);
                        if(f==fireAt)
                        {
                            Verify(LocalGun==gun && sight.LightingSight,"gun taken with a lit linstock");
                            var state=Battery.Guns[gun];
                            GunCommand(gun,GunBattery.Action.Fire,state.Traverse,state.Elevation);
                        }
                        if(f==fireAt+1)
                            Verify(sight.LightingSight && sight.VentGap(gun)<.003f,"match on the touch hole");
                        if(f==fireAt+60 || f==leaveAt+2)
                            Verify(!sight.LightingSight,"clear match on reload and release");
                        if(f==leaveAt)
                        {
                            Verify(Battery.Guns[gun].Shot==1 && Battery.Guns[gun].Remaining<=0,"shot, reload and return");
                            GunCommand(gun,GunBattery.Action.Leave);
                        }
                    });
                    Verify(LocalGun<0,"left gun");
                    break;
                }
                case "Patch":
                case "Repair":
                case "Bucket":
                {
                    FaceHold();
                    bool patch=shot!="Bucket";
                    if(patch)
                    {
                        if(shot=="Patch") me.Pose.Feet=new Vector3(1.53f,DeckLayout.Hold,.08f);
                        Drill(LocalFeet);
                        FilmLook(BreachView.Location(Hull.Cuts[0]).position);
                    }
                    else
                    {
                        Hull.ReadWater(71);
                        pitch=35;
                    }
                    int supply=ShipPlanks;
                    yield return shoot(424,f=>
                    {
                        if(shot=="Patch")
                        {
                            command.Buttons|=DeckLayout.Crouch;
                            FilmLook(BreachView.Location(Hull.Cuts[0]).position);
                            if(f==27) Verify(me.Pose.Lowered>.47f,"crouched before reaching");
                        }
                        if(f>=28 && f<81 || f>=117 && f<376)
                            command.Buttons|=patch ? HullDamage.Repair : HullDamage.Bail;
                        if(f==106) Verify(patch ? Hull.Leaks==1 && Hull.Sections[4].Worker==0 : LocalStroke==0,
                            "release before completion");
                        if(!patch) pitch=35-13*Fade(171,243,f);
                    });
                    Verify(patch ? Hull.Leaks==0 && ShipPlanks==supply-1 : Hull.Water<70,"restarted task complete");
                    break;
                }
                case "Chest":
                case "Cargo":
                {
                    me.Pose.Feet=new Vector3(.06f,DeckLayout.Hold,-5.9f);
                    bool chest=shot=="Chest";
                    var kind=chest ? Freight.TreasureChest : Freight.NavalStores;
                    var box=new Parcel(TradeGoods.Load(kind,0,1,1)) {Data=new Parcel.State
                        {Id=1,Origin=-1,Source=1,Slot=-1,Kind=kind,
                         Feet=new Vector3(.09f,DeckLayout.Hold,-4.83f),Place=Stowage.Loose}};
                    cargo.Items.Add(box);
                    FilmLook(box.Data.Feet+Vector3.up*.25f);
                    yield return shoot(chest ? 466 : 306,f=>
                    {
                        if(f==37) Verify(AimCargo()==box && UseCargo() && Carrying,"take deck stores");
                        if(chest && f>=86 && f<246)
                        {
                            // Set the chest down short of the rack, take a
                            // step back, pick it up by its rings and resume.
                            command.Move=f<104 ? Vector2.up*.56f : f>=129 && f<151 ? Vector2.down*.45f : Vector2.zero;
                            pitch=19+44*Fade(90,149,f)-44*Fade(204,244,f);
                            if(f==117) Verify(UseCargo() && !Carrying && box.Data.Place==Stowage.Loose,"set down short of shelf");
                            if(f==194) Verify(AimCargo()==box && UseCargo() && Carrying,"lift chest again");
                            return;
                        }
                        if(chest && f>=246) f-=160;
                        pitch=52-33*Fade(46,85,f)+16*Fade(153,218,f);
                        command.Yaw=82*Fade(156,217,f);
                        command.Move=f>=86 && f<156 ? Vector2.up*.57f : Vector2.zero;
                        if(f==228) Verify(UseCargo() && !Carrying && box.Data.Place==Stowage.Rack,"deliver to rack");
                    });
                    break;
                }
                case "Rescue":
                case "Bunk":
                case "Rouse":
                case "Roll":
                case "Tend":
                {
                    Hands=new Crew(1710);
                    StageRevive();
                    bool prone=shot is "Roll" or "Tend";
                    if(prone)
                    {
                        // An impact from behind sends the same sailor forward.
                        // The live landing check chooses a free patch of deck.
                        Watch.Poses[0].Facing=324;
                        Watch.Poses[0].Health=default;
                        Watch.Poses[0].Health.Damage(100,Quaternion.Euler(0,324,0)*Vector3.forward);
                    }
                    FilmLook(new Vector3(.23f,.25f,-3.92f));
                    bool observe=shot!="Rescue" && shot!="Tend";
                    var pose=new Command{Yaw=command.Yaw,Pitch=pitch};
                    var helper=observe ? FilmPartner(me.Pose.Feet,pose.Yaw) : me;
                    if(observe)
                    {
                        me.Pose.Feet=new Vector3(.84f,0,-6.33f);
                        Verify(Inventory.Move(me.Bag,FreePack,helper.Bag,1),"supply the observed rescuer");
                    }
                    else
                    {
                        Verify(OpenInventory(false) && MoveItem(FreePack,1),"rum on hotbar");
                        CloseInventory();
                    }
                    yield return shoot(607,f=>
                    {
                        if(f==24 || f==519)
                        {
                            if(observe)
                                Verify(ApplyFirearm(2,new FirearmInput { Action=FirearmAction.Select,
                                    Revision=helper.Bag.Revision, Slot=f==24 ? 1 : -1 }),"select rum");
                            else Equip(1);
                        }
                        bool tend=!prone && f>=94 && f<139 || f>=181 && f<488;
                        if(observe)
                        {
                            helper.Input=pose;
                            helper.LastInput=Time.time;
                            helper.Look=helper.Bag.Look(helper.Key);
                            helper.Strap=helper.Bag.Stowed(helper.Key);
                            if(tend) helper.Input.Buttons|=ReviveButton;
                        }
                        else if(tend) command.Buttons|=ReviveButton;
                        if(f==164) Verify(helper.Aid.Seconds==0 && helper.Bag[1].Count==2,"rum reserved");
                        if(f==219) Verify(helper.Aid.Seconds>0,"revival resumed");
                    });
                    Verify(Watch.Poses[0].Health.HP==50 && helper.Bag[1].Count==1,"one rescue, one bottle");
                    break;
                }
                case "Gunner":
                case "Larboard":
                case "Starboard":
                case "Carpenter":
                case "Porter":
                case "Shelf":
                case "Coffer":
                case "Berth":
                case "Locker":
                case "Bay":
                case "Rings":
                case "Cradle":
                case "Prize":
                case "Ashore":
                case "Delivery":
                case "Doctor":
                case "Splinters":
                case "Shock":
                    yield return VoyageCrewFilm(shot,shoot);
                    break;
                default: yield return VoyageBoardingFilm(shot,shoot); break;
            }
        }
    }
}
