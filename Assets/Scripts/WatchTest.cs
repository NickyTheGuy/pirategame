using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Exercise the short and tall rigs, both grips, all barrel sizes and
        // a shortened reload independently of who is available in the tavern.
        void CheckGrips()
        {
            var shaft=new GameObject("Grip check").transform;
            var state=new GunBattery.State { Elevation=GunCycle.MaxElevation,Traverse=GunCycle.MaxTraverse };
            float worst=0;
            for(int role=0;role<=4;role++)
            {
                var model=role==4 ? new PirateModel(role,transform,duty:PatrolRange.WatchRole.Gunner)
                    : new PirateModel(role,transform);
                var bones=model.Wardrobe.Clothes.Surface.bones;
                var left=System.Array.Find(bones,b=>b.name=="LeftLowerArm");
                var right=System.Array.Find(bones,b=>b.name=="RightLowerArm");
                Transform Joint(string name) => System.Array.Find(bones,b=>b.name==name);
                var wrists=new[]{Joint("LeftHand"),Joint("RightHand")};
                var knuckles=new[]{Joint("LeftMiddleProximal"),Joint("RightMiddleProximal")};
                var index=Joint("RightIndexProximal");
                var little=Joint("RightLittleProximal");
                var ankles=new[]{Joint("LeftFoot"),Joint("RightFoot")};
                var spine=Joint("Spine");
                var neck=Joint("Neck");
                float back=0,bend=0,bootError=0;
                float clearance=float.PositiveInfinity;
                float palmError=0,underhand=1;
                float highElbow=float.NegativeInfinity,inward=float.NegativeInfinity;
                float peak=0;
                float when=0;
                foreach(var part in new[]{ Part.Light,Part.Long,Part.Heavy })
                for(int station=0;station<4;station++)
                for(int tick=60;tick<=398;tick+=2)
                {
                    float duration=station%2==0 ? GunCycle.Reload : GunCycle.Reload*.8f;
                    state.Remaining=duration-GunLoading.Elapsed(tick*.02f,duration);
                    var load=new GunLoading(GunBattery.Pivot(station),state,duration,
                        GunBattery.Reach*ShipFittings.BarrelScale(part).x,pirate:role!=4);
                    var post=GunBattery.Pivot(station);
                    post.y=0;
                    post.x-=GunBattery.Side(station)*1.48f;
                    var pose=new WatchPose { Action=TaskAtSea.Gun,Feet=post };
                    // Cover a burst while driving the rod and again on withdrawal.
                    if(tick>=208)
                    {
                        var plank=post+Vector3.right*GunBattery.Side(station)*(tick<283 ? 1 : 4);
                        pose.Reaction.Hear(post,plank,plank,CrewReaction.Sound.Splinters);
                        pose.Reaction.Step((tick<283 ? tick-208 : tick-283)*.02f);
                    }
                    model.Follow(pose,0,.02f,load);
                    model.Wardrobe.Resolve();
                    // A seated palm alone can hide an elbow through the vest
                    // or above the shoulder. Check both sides of the moving rig.
                    if(load.Time<=2.85f || load.Push>.999f)
                    {
                        var across=Vector3.ProjectOnPlane(right.parent.position-left.parent.position,transform.up).normalized;
                        for(int i=0;i<2;i++)
                        {
                            var elbow=i==0 ? left : right;
                            var upper=elbow.position-elbow.parent.position;
                            highElbow=Mathf.Max(highElbow,Vector3.Dot(upper,transform.up));
                            if(load.Push>.999f)
                                inward=Mathf.Max(inward,Vector3.Dot(upper,i==0 ? across : -across));
                        }
                    }
                    if(load.Time>=GunLoading.Lift && load.Time<=GunLoading.SetDown || load.Push>.999f)
                    {
                        back=Mathf.Max(back,Vector3.Angle(neck.position-spine.position,model.Root.up));
                        for(int i=0;i<2;i++)
                        {
                            var hand=wrists[i].position;
                            var forearm=hand-(i==0 ? left : right).position;
                            bend=Mathf.Max(bend,Vector3.Angle(forearm,knuckles[i].position-hand));
                        }
                    }
                    if(load.Push>.999f)
                        for(int sign=-1;sign<=1;sign+=2)
                            palmError=Mathf.Max(palmError,Vector3.Distance(model.Wardrobe.PalmContact(sign>0),
                                transform.TransformPoint(load.Cheek(sign))));
                    if(tick==150 || tick==344) Verify(model.HandsAt(GunLoading.OpenHand),"hands open beside shaft");
                    if(load.Time<GunLoading.Lift || load.Time>GunLoading.SetDown) continue;
                    Verify(model.HandsAt(100),"all digits wrapped through both tamps");
                    // Measure the skinned palm on both rails, including when
                    // the right hand is nearest the muzzle.
                    var normal=Vector3.Cross(knuckles[1].position-wrists[1].position,index.position-little.position);
                    underhand=Mathf.Min(underhand,Vector3.Dot(normal.normalized,transform.up));
                    shaft.SetPositionAndRotation(transform.TransformPoint(load.Rod),transform.rotation*load.Axis);
                    float gap=model.GripError(shaft,load.Side);
                    if(load.Drive>.4f)
                    {
                        // A grip can stay perfect while a change in hip
                        // position pulls both planted boots off the deck.
                        foreach(var ankle in ankles)
                        {
                            float height=model.Root.InverseTransformPoint(ankle.position).y;
                            bootError=Mathf.Max(bootError,Mathf.Abs(height-.124f));
                        }
                        // The leading elbow must remain outside the muzzle plane
                        // even at the second, deeper tamp. Include the rolled cuff.
                        var elbow=load.Side==1 ? left : right;
                        var axis=load.Axis*Vector3.forward;
                        var ahead=Vector3.Dot(transform.InverseTransformPoint(elbow.position)-load.Muzzle,axis);
                        clearance=Mathf.Min(clearance,ahead-.09f);
                    }
                    if(gap>peak) { peak=gap; when=load.Time; }
                }
                Debug.Log($"Grip check {model.Root.name}, worst {peak*1000:F1} mm at {when:F2} s");
                Debug.Log($"Gunner elbow clearance {clearance*1000:F1} mm, worst palm gap {palmError*1000:F2} mm");
                Debug.Log($"PG-Test minimum elbow drop {-highElbow*1000:F0} mm, peak inward reach on push {inward*1000:F0} mm");
                Debug.Log($"PG-Test peak working lean {back:F1} degrees, wrist bend {bend:F1} degrees");
                Debug.Log($"PG-Test worst ankle height error during tamps {bootError*1000:F1} mm");
                Debug.Log($"PG-Test minimum right palm lift {Mathf.Asin(underhand)*Mathf.Rad2Deg:F1} degrees");
                Verify(underhand>0,"right palm under the rammer throughout the lift, both tamps and withdrawal");
                Verify(highElbow<0,"elbows below the shoulders through pickup, release and push");
                Verify(inward<.09f,"elbows within one cuff width of the outside of the vest on the push");
                Verify(bootError<.04f,"gunner keeps both boots planted during both tamps");
                Verify(back<48 && bend<48,"gunner braces with back and wrists in line");
                Verify(palmError<.015f,"both palms on the carriage during runout");
                Verify(clearance>0,"leading cuff clear of the muzzle");
                worst=Mathf.Max(worst,peak);
                Destroy(model.Root.gameObject);
            }
            Destroy(shaft.gameObject);
            Verify(worst<.015f,"all rig and gun combinations held the rammer");
            var sentry=new PirateModel(PirateModel.British(PatrolRange.WatchRole.Rifleman),transform);
            var alert=new CrewReaction();
            alert.Hear(Vector3.zero,Vector3.right,Vector3.right,CrewReaction.Sound.Splinters);
            float gapStock=0;
            while(alert.Active)
            {
                sentry.Pose(TaskAtSea.Ready,0,.02f,alert,weapon:Item.Musket);
                gapStock=Mathf.Max(gapStock,sentry.MusketGap);
                alert.Step(.02f);
            }
            Debug.Log($"Splinter guard musket grip error {gapStock*1000:F1} mm");
            Verify(gapStock<.015f,"rifleman keeps hold while ducking");
            Destroy(sentry.Root.gameObject);
        }

        // Opt-in solo run. Use live orders, shots and reloads, bringing the
        // patrol alongside for the last leg just as in the broadside drill.
        IEnumerator WatchTest()
        {
            helmTest=true;
            yield return new WaitForSeconds(.6f);
            bool recoil=view && HasFlag("-recoilClip");
            bool study=recoil && HasFlag("-gunnerStudy");
            bool liveSound=view && HasFlag("-watchClip") && HasFlag("-soundCheck");
            bool recording=!liveSound;
            bool clip=view && (recoil || HasFlag("-watchClip"));
            bool patrol=view && !clip && HasFlag("-patrolStudy");
            var gunView=GetComponent<GunView>();
            if(view) gunView.HideSightForCapture();
            if(view)
                for(int i=0;i<Battery.Guns.Length;i++)
                    Verify(gunView.RammerVisible(i)==Battery.Installed(i) && gunView.RammerParked(i),
                        "staff beside each fitted gun before firing");
            float jackalGap=0,britishGap=0;
            int jackalSamples=0,britishSamples=0;
            var nextFrame=view ? new WaitForEndOfFrame() : null;
            int frame=0;
            if(clip)
            {
                System.IO.Directory.CreateDirectory("Builds/Watch");
                Time.captureFramerate=24;
            }
            void Capture(string name,Vector3 from,Vector3 at)
            {
                if(!view) return;
                if(name!=null) CrewPlaytest.Picture(view,name,from,at);
                if(clip && !recoil && recording) CrewPlaytest.Picture(view,$"Watch/Frame{frame++:0000}",from,at);
            }
            void ReloadView(string name,GunLoading load,UnityEngine.Pose deck,Vector3 from,Vector3 at,bool british)
            {
                if(!view) return;
                var centre=deck.position+deck.rotation*((load.Handle(1)+load.Handle(-1))*.5f);
                var eye=centre+deck.rotation*load.Facing*new Vector3(.06f,.09f,.55f);
                if(name=="WatchLoad")
                {
                    var ball=deck.position+deck.rotation*load.Ball;
                    CrewPlaytest.Picture(view,name+"Hands",ball+deck.rotation*load.Facing*
                        new Vector3(.49f*load.Side,-.20f,.24f),ball);
                }
                if(name!=null && load.Time>2.9f && load.Time<7)
                    CrewPlaytest.Picture(view,name+"Hands",eye,centre);
                // Show pickup on the Jackal and release aboard the patrol.
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,load.Time));
                float close=british ? Ease(5.5f,6.35f)-Ease(7.06f,7.86f) : Ease(1.94f,2.9f)-Ease(3.61f,4.42f);
                if(liveSound) close*=.69f;
                var camera=Vector3.Lerp(from,eye,close);
                var focus=Vector3.Lerp(at,centre,close);
                Capture(name,camera,focus);
                if(british && patrol) CrewPlaytest.Picture(view,$"Watch/Frame{frame++:0000}",camera,focus);
            }
            var gunner=Hands.Offers[1];
            GiveOrder(CrewAction.Hire,gunner.Id);
            GiveOrder(CrewAction.Hire,Hands.Offers[0].Id);
            var hands=Watch.Poses;
            var start=hands[0].Feet;
            var british=Range.Watch[0];
            var moored=british[2].Feet;
            float clock=Time.time;
            bool shot=false,duck=false;
            while(Time.time-clock<2.6f)
            {
                float t=Time.time-clock;
                string name=null;
                if(!shot && t>.7f)
                {
                    shot=true;
                    Equip(2);
                    var ray=hands[0].Feet-LocalFeet;
                    Verify(ApplyFirearm(LocalId,new FirearmInput { Slot=2, Revision=Bag.Revision,
                        Action=FirearmAction.Fire, Direction=ray.normalized }),"flintlock fired");
                    Verify(hands[0].Reaction.Active && hands[0].Health.HP==100,"close shot heard");
                    Equip(2);
                }
                if(!duck && t>.91f) { name="WatchDuck"; duck=true; }
                Capture(name,new Vector3(0,1.56f,-5.5f),new Vector3(0,1,-1.9f));
                yield return nextFrame;
            }
            Verify(!hands[0].Reaction.Active && Vector3.Distance(hands[0].Feet,start)>1,
                "moved clear and recovered");
            Verify(Vector3.Distance(british[2].Feet,moored)>.15f,"moored patrol");
            var brig=Range.Brigs[0].At(AuthorityFrame.Time);
            var near=brig.position+brig.rotation*(british[2].Feet+Vector3.up*1.4f);
            Range.PassShot(near+brig.rotation*Vector3.right*5,near,AuthorityFrame.Time,CrewReaction.Sound.SmallArm);
            Verify(british[2].Reaction.Active && !Range.Watch[4][2].Reaction.Active,
                "near miss only alerts the close watch");
            Verify(Battery.ReloadTime==12 && Mathf.Abs(GunLoading.Elapsed(GunLoading.End,9.6f)-9.6f)<.001f,
                "standard and powder room reload duration");
            foreach(float duration in new[]{GunCycle.Reload,9.6f})
            {
                float Depth(float at)
                {
                    var gun=new GunBattery.State { Remaining=duration-GunLoading.Elapsed(at,duration) };
                    var load=new GunLoading(GunBattery.Pivot(0),gun,duration,GunBattery.Reach);
                    return load.Rod.x;
                }
                float rebound=Depth(5.16f);
                Verify(Depth(4.8f)-rebound>.20f && Depth(5.46f)-rebound>.24f &&
                    Depth(5.46f)-Depth(GunLoading.Clear)>.5f,"two tamps and full withdrawal");
            }
            GiveOrder(CrewAction.Fire,gunner.Id);
            int station=-1;
            float arrival=0;
            float limit=Time.time+15+Battery.ReloadTime;
            int phase=0;
            string[] names={"WatchAim","WatchBrace","WatchLoad","WatchReach","WatchGrab","WatchAlign","WatchRam",
                "WatchBack","WatchTamp","WatchPull","WatchRelease","WatchRunOut"};
            float[] times={-1,.11f,2.15f,3,3.44f,4.12f,4.75f,5.14f,5.4f,5.97f,6.88f,7.5f};
            float firstShot=-1;
            bool response=false;
            recording=true;
            using var mix=(liveSound || recoil && HasFlag("-soundCheck")) ? new CannonPlaytest.Mix() : null;
            bool heardWork=false;
            while(Time.time<limit)
            {
                int held=Battery.Held(CrewWatch.Id(0));
                if(held>=0 && station<0) { station=held; arrival=Time.time; }
                if(station>=0)
                {
                    Verify(station==held && hands[0].Action==TaskAtSea.Gun,"kept gun");
                    var state=Battery.Guns[station];
                    if(state.Shot==1 && firstShot<0) firstShot=Time.time;
                    if(state.Shot>=2)
                    {
                        mix?.Render(false);
                        Verify(Time.time-firstShot>=Battery.ReloadTime-.1f,"no early second shot");
                        Debug.Log($"Gunner fired again after {Time.time-firstShot:F2} s");
                        break;
                    }
                    float age=state.Shot==0 ? -1 : GunLoading.Clock(state.Remaining,Battery.ReloadTime);
                    if(mix!=null && age>GunLoading.Align && age<4.7f) heardWork|=gunView.HandlingSound(station);
                    // Gameplay verifies the shot clock above. The hands
                    // and rammer are both evaluated between authority ticks.
                    float drawn=state.Shot==0 ? -1 :
                        GunLoading.Clock(DisplayGun(station,false).Remaining,Battery.ReloadTime);
                    Verify(Mathf.Abs(drawn-age)<=1f/60,"Jackal rammer display within one frame");
                    if(view && drawn>=GunLoading.Lift && drawn<=GunLoading.SetDown)
                    {
                        jackalSamples++;
                        jackalGap=Mathf.Max(jackalGap,gunView.GripError(station,displayHands.Body(0)));
                    }
                    response|=hands[1].Reaction.Active && hands[1].Reaction.Cause==CrewReaction.Sound.Cannon;
                    string name=phase<times.Length && age>=times[phase] && Time.time-arrival>.31f ? names[phase++] : null;
                    var pivot=GunBattery.Pivot(station);
                    float x=GunBattery.Side(station),z=Mathf.Sign(pivot.z);
                    if(study)
                    {
                        // The same live shot from deck height and from the rail.
                        // Use the real station clock so both takes share the game mix.
                        var loading=GunLoading.Jackal(Battery,station);
                        var focus=(loading.Handle(1)+loading.Handle(-1))*.5f;
                        var front=loading.Facing;
                        var mid=Vector3.Lerp(loading.Stance+Vector3.up*.93f,focus,.62f);
                        if(age>=1.9f && age<7.1f)
                        {
                            CrewPlaytest.Picture(view,$"Watch/Grip{frame:0000}",
                                focus+front*new Vector3(.05f,.07f,.54f),focus);
                            CrewPlaytest.Picture(view,$"Watch/Portrait{frame:0000}",
                                mid+front*new Vector3(.17f*loading.Side,.42f,1.07f),
                                mid+Vector3.up*.225f);
                        }
                        if(name!=null) Debug.Log($"Gunner study {name} frame {frame} at {age:F2}s");
                        CrewPlaytest.Picture(view,$"Watch/Frame{frame++:0000}",
                            pivot+new Vector3(-1.9f*x,1.04f,z*2.52f),pivot+new Vector3(-.42f*x,.19f,-.09f*z));
                    }
                    else if(recoil)
                        CrewPlaytest.Picture(view,$"Watch/Frame{frame++:0000}",
                            pivot+new Vector3(-1.89f*x,1.02f,z*2.62f),pivot+new Vector3(-.31f*x,.14f,-.12f*z));
                    float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,2.12f,age))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(7.92f,6.96f,age));
                    ReloadView(name,GunLoading.Jackal(Battery,station),UnityEngine.Pose.identity,
                        pivot+Vector3.Lerp(new Vector3(-1.95f*x,.95f,z*2.5f),
                        new Vector3(.65f*x,.81f,1.58f*z),close),
                        pivot+new Vector3(x*Mathf.Lerp(-.69f,0,close),.16f,-z*.27f),false);
                }
                mix?.Render(station>=0);
                yield return nextFrame;
            }
            Verify(mix==null || heardWork,"audible rammer on first stroke");
            Verify(station>=0 && Battery.Guns[station].Shot>=2 && phase==times.Length,"repeated reload");
            Verify(response,"nearby hire braced for cannon");
            // Interrupt while both hands are actually on the second reload.
            if(mix==null) yield return new WaitForSeconds(Battery.ReloadTime*.51f);
            else
            {
                // Keep the audio clock advancing through the omitted second shot.
                while(Time.time-firstShot<Battery.ReloadTime*1.55f)
                {
                    yield return nextFrame;
                    mix.Render(false);
                }
                Verify(gunView.HandlingSound(station),"second rammer stroke started");
            }
            Verify(Battery.Held(CrewWatch.Id(0))==station && Battery.Guns[station].Remaining>0 &&
                (!view || gunView.RammerVisible(station) && !gunView.RammerParked(station)),"second reload reached the rammer");
            GiveOrder(CrewAction.StandBy,gunner.Id);
            yield return nextFrame;
            mix?.Render(false);
            Verify(mix==null || !gunView.HandlingSound(station),"stand by stops tool audio");
            Verify(Battery.Held(CrewWatch.Id(0))<0 && (!view || gunView.RammerVisible(station)),
                "stand by interrupts second reload");
            if(view)
            {
                float until=Time.time+.6f;
                while(!gunView.RammerParked(station) && Time.time<until)
                {
                    Verify(gunView.RammerVisible(station),"interrupted staff stayed on deck");
                    yield return nextFrame;
                    mix?.Render(false);
                }
                Verify(gunView.RammerParked(station) && gunView.RammerVisible(station),
                    "interrupted rammer returned to its own stand");
            }
            Range.Brigs[1].Position=sailing.Ship.Position+Vector2.right*35;
            Range.Brigs[1].Heading=Range.Brigs[1].Speed=Range.Brigs[1].TurnRate=0;
            Range.LineUp();
            // Start on the engaged side to see the entire first reload.
            Range.Watch[1][1].Feet=new Vector3(-.96f,0,PatrolBattery.Pivot(1).z);
            Range.Watch[1][2].Feet=new Vector3(-.96f,0,PatrolBattery.Pivot(0).z);
            bool working=false,loaded=false,tamped=false,released=false;
            if(patrol)
            {
                System.IO.Directory.CreateDirectory("Builds/Watch");
                Time.captureFramerate=24;
            }
            using var patrolMix=patrol && HasFlag("-soundCheck") ? new CannonPlaytest.Mix() : null;
            limit=Time.time+16+GunCycle.Reload;
            float finish=float.PositiveInfinity;
            while(Time.time<Mathf.Min(limit,finish))
            {
                var hand=Range.Watch[1][1];
                var pose=Range.Brigs[1].At(Sea.Time);
                Vector3 Here(Vector3 point) => Sea.ToDeck(pose.position+pose.rotation*point);
                string name=null;
                if(hand.Action==TaskAtSea.Gun && hand.Gun>=0)
                {
                    float left=Enemy.Guns[hand.Gun].Remaining;
                    float age=GunLoading.Clock(left,GunCycle.Reload);
                    float drawn=GunLoading.Clock(DisplayGun(hand.Gun,true).Remaining,GunCycle.Reload);
                    Verify(Mathf.Abs(drawn-age)<=1f/60,"British rammer display within one frame");
                    if(view && drawn>=GunLoading.Lift && drawn<=GunLoading.SetDown)
                    {
                        britishSamples++;
                        britishGap=Mathf.Max(britishGap,gunView.GripError(hand.Gun));
                    }
                    if(!working && left>0)
                    {
                        working=true;
                        finish=Time.time+left+.25f;
                        Debug.Log($"British station {hand.Gun} at {hand.Feet}, {left:F2} s remaining");
                    }
                    if(!loaded && left>0 && age>=4.12f) { loaded=true; name="WatchBritish"; }
                    if(!tamped && left>0 && age>=5.4f) { tamped=true; name="WatchBritishTamp"; }
                    if(!released && left>0 && age>=6.88f) { released=true; name="WatchBritishRelease"; }
                }
                var p=PatrolBattery.Pivot(1);
                patrolMix?.Render();
                mix?.Render();
                if(recoil)
                    CrewPlaytest.Picture(view,$"Watch/Frame{frame++:0000}",
                        Here(p+new Vector3(-4.4f,1.33f,4.25f)),Here(p+new Vector3(-.5f,.22f,-1.18f)));
                ReloadView(name,GunLoading.British(Enemy,1),
                    new UnityEngine.Pose(Here(Vector3.zero),Quaternion.Inverse(Sea.Rotation)*pose.rotation),
                    Here(p+new Vector3(-.5f,.9f,1.72f)),Here(p+new Vector3(.08f,.15f,-.23f)),true);
                yield return nextFrame;
            }
            if(!released)
            {
                foreach(var h in Range.Watch[1]) Debug.Log($"PG-Test {h.Role} {h.Action} at {h.Feet} gun {h.Gun}");
                Debug.Log($"PG-Test engaged {Range.Engaged} side {Range.Lines[1].BatterySide} shots {Enemy.Guns[1].Shot}/{Enemy.Guns[3].Shot}");
            }
            Verify(working && loaded && tamped && released,"patrol gunner reloaded");
            if(view)
            {
                Debug.Log($"Grip error Jackal {jackalGap*1000:F1} mm ({jackalSamples}), British {britishGap*1000:F1} mm ({britishSamples})");
                Verify(jackalSamples>0 && britishSamples>0 && jackalGap<.01f && britishGap<.01f,
                    "both palms followed the rammer");
                CheckGrips();
            }
            if(clip || patrol) Time.captureFramerate=0;
            Debug.Log($"Watch test passed, idle movement, firearm, cannon, two shots, stand by and British reload. Frames {frame}");
            Application.Quit();
        }
    }
}
