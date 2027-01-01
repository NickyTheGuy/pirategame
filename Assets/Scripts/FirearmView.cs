using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace PirateGame
{
    // Each weapon family shares a grip across its three finishes.
    internal sealed partial class FirearmView
    {
        // Share the near-plane offset with the pen that reads the camera depth.
        internal const float HandDepthBias=.59f;
        readonly Camera eyes;
        readonly bool firstPerson;
        readonly Transform root;
        readonly Shipwright.PirateModel sailor;
        Transform grip,edgeTip,edgeBase;
        readonly Material finish;
        bool pistolSleeve;
        readonly GunEffects effects;
        readonly FirearmSound sound;
        Transform model, cock, steel, trigger, rammer, butt;
        float seatWeight,port;
        bool fromRest;
        Vector3 muzzle, pan, rodTip;
        Item shown;
        float lastShot=-10, raised, draw;
        float lastJab,jabClock,jabTime;
        bool spentLock;
        bool recoverStock;
        Vector3 lastHold;
        Quaternion lastAngle;
        internal bool Visible=>root.gameObject.activeSelf;
        internal PG.Enemy1710.EnemyWeapon Carried=>!firstPerson && Visible && model
            ? model.GetComponent<PG.Enemy1710.EnemyWeapon>() : null;
        internal bool Resting { get; private set; }
        float restWeight;
        internal bool HandlingSound=>sound.Handling;
        internal Item Shown=>shown;
        internal MeleeImpact Impact;
        internal BladeContact Contact;
        internal int Take;
        bool sweeping;
        Item struckWith;
        Vector3 settledAt;
        Pose strikeOffset;

        internal void StopHandlingSound() => sound.Cancel();
        void MeetContact(bool stock)
        {
            float weight=Contact.Weight;
            if(weight==0) { struckWith=Item.Empty; return; }
            // Pin the actual steel throughout hitstop. As it peels away
            // the target may be out of reach. Unwind the last fitted pose
            // over the release instead of trying to catch the target again.
            if(!Contact.Fresh && struckWith==shown && settledAt==Contact.First)
            {
                root.localPosition+=strikeOffset.position*weight;
                root.localRotation=Quaternion.Slerp(Quaternion.identity,strikeOffset.rotation,weight)*root.localRotation;
                return;
            }
            var before=new Pose(root.localPosition,root.localRotation);
            var tip=edgeTip ? edgeTip.localPosition : GunEffects.Tip(shown);
            if(stock)
            {
                var heel=root.InverseTransformPoint(butt.position);
                if(firstPerson) Contact.Fit(root,heel,heel);
                else
                {
                    // Both palms are ahead of the lock during a heel strike.
                    // Turn around the span between them. A hard correction
                    // around the trigger sweeps the entire barrel sideways.
                    var pivot=root.TransformPoint(0,0,.287f);
                    var toHeel=butt.position-pivot;
                    var offset=Contact.Point-pivot;
                    if((offset-toHeel).sqrMagnitude>.85f*.85f) return;
                    var angle=Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(toHeel,offset),21*weight);
                    var shift=Vector3.ClampMagnitude(offset-angle*toHeel,.34f);
                    root.SetPositionAndRotation(pivot+angle*(root.position-pivot)+shift*weight,angle*root.rotation);
                }
            }
            else if(Contact.Defending && Stack.IsMusket(shown)) Contact.Fit(root,tip,Vector3.zero);
            else Contact.Fit(root,tip,edgeBase ? edgeBase.localPosition : tip*.14f);
            if(Contact.Fresh)
            {
                struckWith=shown;
                settledAt=Contact.First;
                strikeOffset=new Pose(root.localPosition-before.position,root.localRotation*Quaternion.Inverse(before.rotation));
            }
        }

        internal void TraceEdge(GunEffects steel)
        {
            if(sweeping && Visible) steel.Trace(root,shown,edgeTip);
        }

        internal Vector3 GuardBasket => root.TransformPoint(0,0,.064f);

        internal VoyageMotion Cutter=>sailor?.Wardrobe?.Motion;

        // Only a confirmed follow-up backcut may move the visible bind.
        // Find the nearest two points on the previous frame's displayed
        // steel. Leave the lock, hilt and very tip out of the catch.
        internal Vector3 SecondBind(PirateModel guard,Vector3 mark)
        {
            if(firstPerson || !Stack.IsCutlass(shown) || !edgeBase || !edgeTip) return default;
            var start=edgeBase.position;
            var blade=edgeTip.position-start;
            float length=blade.sqrMagnitude;
            if(length<.1f) return default;
            var wood=guard.StrongOfGuard(mark,1);
            float gap=(wood-mark).magnitude;
            if(gap<.18f || gap>.52f) return default;
            var edge=start;
            for(int i=0;i<5;i++)
            {
                float station=Mathf.Clamp(Vector3.Dot(wood-start,blade)/length,.22f,.86f);
                edge=start+station*blade;
                wood=guard.StrongOfGuard(edge,1);
            }
            if((wood-edge).sqrMagnitude>.15f*.15f) return default;
            var touch=(wood+edge)*.5f;
            var shift=mark-touch;
            float rise=Vector3.Dot(shift,guard.Root.up);
            if(rise<.16f || rise>.48f || (shift-guard.Root.up*rise).sqrMagnitude>.19f*.19f)
                return default;
            // When the blades run almost parallel near the basket, a low
            // catch puts the support palm on the edge. Meet higher there.
            float room=Mathf.InverseLerp(.15f,.19f,(touch-start).magnitude);
            return Vector3.ClampMagnitude(shift,Mathf.Lerp(.248f,.295f,room));
        }

        internal Vector3 GuardPoint(bool parry) =>
            root.TransformPoint(0,0,Stack.IsMusket(shown) ? .73f : parry ? .26f : .46f);

        // Apply the recoil of a hit before computing world-space wrist and
        // finger shader pivots, or the cuff stays behind for one frame.
        void Flinch(Vector3 local)
        {
            if(local==Vector3.zero) return;
            local*=1-Contact.Weight;
            root.localPosition+=new Vector3(.047f*local.x,-.037f*local.magnitude,.057f*local.z);
            root.localRotation=Quaternion.Euler(-7*local.z,5*local.x,-8*local.x)*root.localRotation;
        }

        public FirearmView(Camera camera,DeckView.Shipmate player,Transform parent,int face=-1)
        {
            eyes=camera;
            firstPerson=player==null;
            sailor=player?.Rig;
            root=new GameObject("Firearm grip").transform;
            root.SetParent(firstPerson ? camera.transform : player.Root,false);
            if(face<0) face=sailor?.Wardrobe.Face ?? -1;
            finish=HandMaterial(face,firstPerson);
            var emitter=new GameObject("Powder and impact");
            emitter.transform.SetParent(parent,false);
            effects=emitter.AddComponent<GunEffects>();
            sound=new FirearmSound(root,emitter.transform,firstPerson);
            root.gameObject.SetActive(false);
        }

        internal static Material HandMaterial(int face,bool firstPerson)
        {
            var material=new Material(Resources.Load<Shader>("Pistols/Flintlock"));
            material.SetFloat("_InHand",firstPerson?1:0);
            material.SetFloat("_HandDepthBias",firstPerson ? HandDepthBias : 0);
            material.SetTexture("_HandSkin",JackalRig.HandSkin(face<0 ? WardrobeItems.PlayerFace(0) : face));
            material.SetTexture("_Hands",PirateModel.Clothing(PirateModel.Player,1));
            material.SetTexture("_Weave",PirateModel.Clothing(PirateModel.Player,2));
            return material;
        }

        Transform Mount(string name) => Mount(name,root,finish);

        // The watch uses the same grip axes and metre scale as a remote player.
        internal static Transform Mount(string name,Transform root,Material finish)
        {
            var piece=Object.Instantiate(Resources.Load<GameObject>(name),root,false).transform;
            var forward=piece.Find("Forward").position-piece.position;
            var up=piece.Find("Up").position-piece.position;
            piece.rotation=root.rotation*Quaternion.Inverse(Quaternion.LookRotation(forward,up))*piece.rotation;
            piece.localScale/=forward.magnitude;
            foreach(var mesh in piece.GetComponentsInChildren<MeshRenderer>())
            {
                mesh.sharedMaterial=finish;
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                mesh.receiveShadows=false;
            }
            return piece;
        }

        void Swap(Item kind)
        {
            sound.Cancel();
            lastJab=0;
            reloadPose=0;
            if(model)
            {
                model.gameObject.SetActive(false);
                Object.Destroy(model.gameObject);
            }
            bool longArm=Stack.IsMusket(kind), cutlass=Stack.IsCutlass(kind);
            var folder=cutlass ? "Cutlasses/" : longArm ? "Muskets/" : "Pistols/";
            if(!grip || longArm!=Stack.IsMusket(shown) || cutlass!=Stack.IsCutlass(shown))
            {
                if(grip)
                {
                    grip.gameObject.SetActive(false);
                    Object.Destroy(grip.gameObject);
                }
                handPivot=support=null;
                RestoreArms();
                if(firstPerson) grip=Mount(folder+"Grip");
                else
                {
                    grip=new GameObject("Hand targets").transform;
                    grip.SetParent(root,false);
                }
            }
            var weapon=WeaponKit.Mount(kind,root,!firstPerson);
            model=weapon.transform;
            edgeTip=model.Find("EdgeTip");
            edgeBase=model.Find("EdgeBase");
            finish.SetFloat("_Blade",cutlass ? 1 : 0);
            finish.SetTexture("_Grain",weapon.parts[0].GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_Grain"));
            foreach(var part in weapon.parts)
            {
                var mesh=part.GetComponent<MeshRenderer>();
                mesh.sharedMaterial=finish;
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                mesh.receiveShadows=false;
            }
            shown=kind;
            lastShot=-10;
            draw=0;
            if(cutlass)
            {
                if(paper) paper.gameObject.SetActive(false);
                finish.SetVector("_PanLight",Vector4.zero);
                finish.SetVector("_MuzzleLight",Vector4.zero);
                if(firstPerson) triggerHand=grip.Find("Body").GetComponent<MeshRenderer>();
                return;
            }
            if(!longArm)
            {
                // Scale around the pad of the index finger, keeping the hand life-sized.
                model.localScale=Vector3.one*WeaponKit.PistolScale;
                model.localPosition=WeaponKit.PistolOffset;
            }
            Vector3 Marker(string id)=>model.localPosition+model.localScale.x*model.Find(id).localPosition;
            muzzle=Marker("Muzzle");
            butt=longArm ? model.Find("Shoulder") : null;
            pan=Marker("Pan");
            rodTip=Marker("Rammer");
            cock=Pivot("Cock",Marker("Cock"));
            steel=Pivot("Steel",Marker("Steel"));
            trigger=Pivot("Trigger",Marker("Trigger"));
            rammer=Pivot("Rammer",rodTip);
            FitHands(longArm);
        }

        void RestoreArms()
        {
            sailor?.FreeArm(true);
            sailor?.FreeArm(false);
        }

        internal static float Length(Item kind)=>kind switch {
            Item.Musket=>1.155f, Item.FineMusket=>1.106f, Item.OfficerMusket=>1.140f,
            Item.Flintlock=>.374f, Item.FineFlintlock=>.405f, _=>.432f
        };

        internal void BulletImpact(PistolSurface surface,Vector3 hit,Vector3 normal)
            => effects.BulletImpact(surface,hit,normal);

        internal void Strike(PistolSurface surface,Vector3 hit,Vector3 normal)
        {
            if(surface!=PistolSurface.Air) effects.BayonetImpact(surface,hit,normal);
        }

        // Full and lightweight art share hinge positions in grip space.
        Transform Pivot(string label,Vector3 point)=>Pivot(model,root,label,point);

        internal static Transform Pivot(Transform model,Transform root,string label,Vector3 point)
        {
            var part=model.Find(label);
            var pivot=new GameObject(label+" pivot").transform;
            pivot.SetParent(model,false);
            pivot.SetPositionAndRotation(root.TransformPoint(point),root.rotation);
            part.SetParent(pivot,true);
            return pivot;
        }

        internal void Fire(Item kind,Vector3 eye,Vector3 aim,PistolSurface surface,Vector3 hit,Vector3 normal,Ocean.Frame sea,
            bool audible=true)
        {
            bool held=Visible && kind==shown;
            if(held) lastShot=Time.time;
            if(held && !firstPerson && sailor.Wardrobe.FinishPistolDraw())
            {
                sailor.AimPlayer(false,0,0,0);
                Sleeves(false,0,0);
            }
            var origin=held ? root.TransformPoint(muzzle) : eye+aim*.68f;
            if(audible) sound.Fire(kind,origin);
            effects.FirearmShot(origin,
                held ? root.TransformPoint(pan) : eye+aim*.38f,held ? root.forward : aim,
                held ? root.right : Vector3.Cross(Vector3.up,aim).normalized,
                surface,hit,normal,Stack.IsMusket(kind),sea);
        }

        static float Ease(float t,float begin,float end)
            => Mathf.SmoothStep(0,1,Mathf.InverseLerp(begin,end,t));

        float guardWeight;
        internal void Draw(Item kind,bool spent,float remaining,float thrust,float pitch,Ocean.Frame sea,bool sight,
            bool backhand=false,bool secondPair=false,bool guarding=false,bool stock=false,
            bool resting=false)
        {
            sweeping=false;
            Stowing=Lowering(kind,resting);
            if(Stowing)
            {
                kind=shown;
                spent=spentLock;
                resting=sight=guarding=stock=false;
                thrust=0;
                remaining=reloadPose>0 ? DeckSession.ReloadTime(shown)-reloadPose : 0;
            }
            else spentLock=spent;
            if(firstPerson && (kind!=shown || thrust<=0)) recoverStock=false;
            Resting=resting;
            if(!firstPerson) sailor.Wardrobe.PistolPose(kind,root,remaining>0,Visible && kind!=shown);
            if(kind==Item.Empty)
            {
                effects.DrawPistol(eyes.transform,sea);
                if(Visible)
                {
                    // A bayonet can still be out, or a guard partway down,
                    // when the player stows. Lower from the displayed hold.
                    // During a reload the right hand is away from the lock.
                    if(!firstPerson && Stack.IsMusket(shown) && (reloadPose==0 ||
                        sailor.Wardrobe.Motion && sailor.Wardrobe.Motion.StudyActive))
                        sailor.Wardrobe.LowerMusket(shown,root,port,reloadPose>0);
                    sound.Cancel();
                    reloadPose=0;
                    root.gameObject.SetActive(false);
                    RestoreArms();
                    draw=raised=guardWeight=lastJab=0;
                    lastShot=-10;
                }
                if(!firstPerson && sailor.Wardrobe.LoweringPistol)
                {
                    sailor.AimPlayer(false,pitch,0,0);
                    sailor.WeaponArm(true,new HandHold(HandShape.Pistol,root));
                }
                else if(!firstPerson && sailor.Wardrobe.ReachingBelt) RestoreArms();
                return;
            }
            if(!Visible || kind!=shown)
            {
                restWeight=resting ? 1 : 0;
                fromRest=!firstPerson && Stack.IsMusket(kind) && sailor.Wardrobe.Gear.AtRest;
            }
            if(kind!=shown) { guardWeight=0; Swap(kind); }
            if(!Visible) root.gameObject.SetActive(true);
            bool longArm=Stack.IsMusket(kind);
            if(firstPerson)
            {
                // The compact pistol has a bare forearm behind the cuff.
                // Cover it only for the three cuts that reach the wrist.
                bool cover=!longArm && Stack.IsFirearm(kind) && (coatStyle is 1 or 3 or 10);
                if(cover!=pistolSleeve)
                {
                    pistolSleeve=cover;
                    finish.SetFloat("_PistolSleeve",cover ? 1 : 0);
                }
            }
            if(firstPerson && longArm) thrust=AdvanceJab(thrust);
            if(firstPerson && longArm && thrust>0 && reloadPose>0)
            {
                lastHold=root.localPosition;
                lastAngle=root.localRotation;
                RememberReload();
                // The early part of a reload can still use the regular
                // underhand transfer if the grip has not left the stock.
                recoverStock=lastLoader.position.sqrMagnitude>.068f*.068f;
            }
            float age=Time.time-lastShot;
            float recoil=age-GunEffects.FlashAt;
            var kick=thrust>0 || guarding ? default : new PowderKick(age,longArm);
            float settle=.003f*Mathf.Sin(sea.Time*2.1f);
            if(!Stowing) draw=Mathf.MoveTowards(draw,1,Time.deltaTime*5);
            if(!firstPerson && sailor.Wardrobe.MovingPistol) draw=1;
            float lift=Mathf.SmoothStep(1,0,draw);
            if(firstPerson && thrust>0)
                lift*=1-Ease((longArm ? DeckSession.ThrustSeconds : DeckSession.CutSeconds)-thrust,0,.087f);
            raised=Mathf.MoveTowards(raised,sight && !(longArm && spent) && remaining==0 && thrust==0 ? 1 : 0,Time.deltaTime*6);
            guardWeight=Mathf.MoveTowards(guardWeight,guarding ? 1 : 0,Time.deltaTime*(thrust>0 ? 12 : 7));
            if(Stack.IsCutlass(kind))
            {
                CutlassPose(pitch,settle,lift,thrust,backhand,secondPair,remaining);
                if(!firstPerson && sailor.Wardrobe.Motion)
                    sailor.Wardrobe.Motion.Drawn(kind,draw,guardWeight,remaining,thrust,age,0,
                        cutAge,backhand,secondPair,false,Impact,Contact);
                effects.DrawPistol(eyes.transform,sea);
                return;
            }
            // The gun, both hands and the return from contact use one clock.
            float strikeAge=DeckSession.ThrustSeconds-thrust;
            float catchTime=Mathf.InverseLerp(0,DeckSession.ContactDelay,strikeAge);
            if(catchTime>=1) recoverStock=false;
            if(longArm)
            {
                if(thrust>0 && !Impact.Parried) strikeAge=Impact.PoseAge(strikeAge,DeckSession.ContactDelay);
                // On interruption, take a single route to the contact pose.
                // Chasing a moving wind-up can flip the arm at half a turn.
                if(recoverStock) strikeAge=DeckSession.ContactDelay;
                LongArm(pitch,settle,lift,kick,strikeAge,thrust>0,stock);
                if(firstPerson)
                {
                    // A low resting gun leaves the sights and controls free. A
                    // shot, block or thrust always owns its entire contact arc.
                    if(sight || guarding || thrust>0 || remaining>0 || kick.rise>0 && !resting) restWeight=0;
                    restWeight=Mathf.MoveTowards(restWeight,resting ? 1 : 0,Time.deltaTime*4);
                    float mix=Mathf.SmoothStep(0,1,restWeight);
                    var hold=new Vector3(.19f,-.36f+settle-.12f*lift,.346f-.08f*lift);
                    root.localPosition=Vector3.Lerp(root.localPosition,hold,mix);
                    root.localRotation=Quaternion.Slerp(root.localRotation,
                        Quaternion.Euler(-5+22*lift,-56,16),mix);
                }
            }
            else if(firstPerson)
            {
                float offset=Mathf.Min(1,eyes.aspect/1.45f);
                root.localPosition=Vector3.Lerp(new Vector3(.249f*offset,-.241f,.397f),
                    new Vector3(.021f,-.118f,.442f),raised)+
                    new Vector3(.015f*kick.roll,settle-.17f*lift+.030f*kick.rise,-.060f*kick.slide);
                root.localRotation=Quaternion.Euler(Mathf.Lerp(-7,-2,raised)+lift*42-kick.rise*18,
                    Mathf.Lerp(-19*offset,-2,raised)+2.4f*kick.roll,Mathf.Lerp(-11,0,raised)+kick.roll*7);
                Sidearm(lift);
            }
            else
            {
                root.localRotation=Quaternion.Euler(pitch-10+lift*54-kick.rise*18,-7+3*kick.roll,7*kick.roll);
                root.localPosition=new Vector3(.31f,1.29f,0)+root.localRotation*Vector3.forward*(.531f-.065f*kick.slide-.038f*kick.rise);
            }

            if(firstPerson)
            {
                float strike=thrust>0 ? Ease(DeckSession.ThrustSeconds-thrust,0,.072f)*Ease(thrust,0,.19f) : 0;
                Carry((1-raised)*(1-strike)*(1-.63f*guardWeight)*(1-lift));
                // The wrist catches the pistol after the muzzle rolls up.
                // A shouldered stock has less sideways give and a longer pull.
                root.localPosition+=kick.brace*(longArm ? new Vector3(.002f,-.005f,-.012f)
                    : new Vector3(.009f,-.008f,-.006f));
                Flinch(reaction);
                if(longArm && recoveringRest) RaiseFromStow();
            }
            else root.localPosition-=Vector3.up*sailor.Lowered;
            port=fromRest && !guarding && thrust==0 && remaining==0 && age>.3f ? lift : 0;
            if(port>0)
            {
                var start=sailor.Wardrobe.Gear.LastRest;
                root.position=Vector3.Lerp(root.position,start.position,port);
                root.rotation=Quaternion.Slerp(root.rotation,start.rotation,port);
            }
            Pose targetPose=default;
            if(recoverStock)
            {
                targetPose=new Pose(root.localPosition,root.localRotation);
                float t=Ease(catchTime,0,.86f);
                root.localPosition=Arc(lastHold,root.localPosition,t,stock ? new Vector3(-.09f,-.087f,.06f) : Vector3.zero);
                var from=lastAngle*Vector3.forward;
                var to=targetPose.rotation*Vector3.forward;
                var heading=Vector3.Slerp(from,to,t);
                // Carry the tip round the left side of the eye as the
                // vertical barrel swings down for a heel strike.
                if(stock)
                {
                    float arc=4*t*(1-t)*Ease(from.y,.45f,.94f);
                    heading=Vector3.RotateTowards(heading,Vector3.left,arc*24*Mathf.Deg2Rad,0);
                }
                var rotation=Quaternion.Slerp(lastAngle,targetPose.rotation,t);
                root.localRotation=Quaternion.FromToRotation(rotation*Vector3.forward,heading)*rotation;
            }
            if(longArm && (thrust>0 || Contact.Defending)) MeetContact(stock);
            float cycle=Stowing && reloadPose>0 ? Mathf.Clamp01(reloadPose/DeckSession.ReloadTime(shown)) :
                ReloadProgress(remaining);
            Reload(cycle,longArm,settle);
            if(!firstPerson && sailor.Wardrobe.Motion) sailor.Wardrobe.Motion.WeaponGrip(root,this,pitch);
            if(!firstPerson && sailor.Wardrobe.Motion)
                sailor.Wardrobe.Motion.Drawn(kind,draw,guardWeight,remaining,thrust,age,cycle,
                    0,false,false,stock,Impact,Contact);
            if(Stowing) sound.Cancel();
            else sound.Draw(kind,cycle);
            float pull=Ease(age,0,.023f)*(1-Ease(age,.11f,.245f));
            float fall=age<.22f ? Ease(age,.014f,.046f) : spent ? 1 : 0;
            float open=age<.22f ? Ease(age,.028f,.054f) : spent ? 1 : 0;
            if(remaining>0)
            {
                fall=Mathf.Lerp(fall,.48f,Ease(cycle,.056f,.093f))*(1-Ease(cycle,firstPerson ? .924f : .941f,.966f));
                open*=1-Ease(cycle,.277f,.305f);
            }
            var basis=Quaternion.Inverse(model.localRotation);
            trigger.localRotation=basis*Quaternion.Euler(17*pull,0,0);
            cock.localRotation=basis*Quaternion.Euler(Mathf.Lerp(-12,23,fall),0,0);
            steel.localRotation=basis*Quaternion.Euler(72*open,0,0);
            // Only the grip has authored finger weights. A mesh without UV2
            // can receive its grain UV in that channel in a player build.
            if(firstPerson && (!longArm || cycle==0))
            {
                finger.Clear();
                if(pull>0)
                {
                    finger.SetVector("_Pivot",trigger.position);
                    finger.SetVector("_Pull",Rotation(Quaternion.AngleAxis(17*pull,root.right)));
                }
                if(!longArm) PistolArm(finger);
                else
                {
                    float transfer=0;
                    if(stock && thrust>0) transfer=BraceStock(strikeAge);
                    else Cradle(CradleRoll,0);
                    brace.Clear();
                    brace.SetVector("_Pose",new Vector4(0,0,0,CradleEase));
                    if(recoverStock) CatchStock(catchTime,targetPose,stock);
                    elbow=Sleeve(finger,handPivot,true,1,transfer:transfer);
                    supportElbow=Sleeve(brace,support,false,1,transfer:transfer);
                    supportingHand.SetPropertyBlock(brace);
                }
                triggerHand.SetPropertyBlock(finger);
            }
            // Put effects and wrist targets on the stock. The rig corrects
            // for this frame's shoulder movement after the gait has run.
            float seat=!firstPerson && longArm ? seatWeight*(1-LoadingWeight(cycle)) : 0;
            if(seat>0) root.position+=(sailor.Wardrobe.ShoulderPocket-root.forward*(.028f*kick.slide)-butt.position)*seat;
            if(!firstPerson && longArm && stock && thrust>0)
            {
                // Pass the heel beneath the right sleeve on the wind-up
                // and return. Leave the stock on the original contact line.
                float t=strikeAge;
                float liftOff=Ease(t,.013f,.044f)-Ease(t,.071f,.119f)+
                    Ease(t,.38f,.439f)-Ease(t,.48f,.532f);
                root.localPosition+=new Vector3(.015f,-.068f,.022f)*liftOff;
                root.localRotation=Quaternion.Euler(-11*liftOff,2*liftOff,-9*liftOff)*root.localRotation;
            }
            LightAt("_PanLight",pan,age-GunEffects.SparkAt,.075f);
            LightAt("_MuzzleLight",muzzle,recoil,.094f);
            effects.DrawPistol(eyes.transform,sea,age<.18f || cycle>0 ? root : null,muzzle,pan);
            if(!firstPerson)
            {
                if(sailor.Wardrobe.ReachingBelt)
                {
                    RestoreArms();
                    return;
                }
                sailor.AimPlayer(longArm,pitch,cycle,seat,kick);
                if(longArm && stockWork>0) sailor.Swing(strikeTurn);
                Sleeves(longArm,cycle,pull);
                if(longArm) sailor.Wardrobe.SeatMusket(root,seat,butt,raised,kick.slide);
                if(!sailor.Wardrobe.Motion)
                {
                    sailor.Wardrobe.Sight(root,longArm,(longArm ? seat : (1-lift)*(1-LoadingWeight(cycle)))*
                        (1-.34f*kick.rise));
                    if(longArm && stockWork>0)
                        sailor.Wardrobe.GuardStock(root,stockWork,Contact,stock,edgeBase,edgeTip);
                }
            }
        }

        void LightAt(string property,Vector3 local,float t,float life)
        {
            Vector4 p=root.TransformPoint(local);
            p.w=t<0 ? 0 : Mathf.Clamp01(1-t/life);
            finish.SetVector(property,p);
        }

        float stockWork;
        Vector3 strikeTurn;
        // The same pulse as the authoritative contact tick, followed by a slower recovery.
        // Smooth the 50 Hz thrust samples at render rate. Stop at the contact
        // until the authority crosses it, then let the existing impact hold
        // drive the first recovery frames. Never prolong a cancelled action.
        float AdvanceJab(float remaining)
        {
            if(remaining<=0) { lastJab=0; return 0; }
            float sample=DeckSession.ThrustSeconds-remaining;
            if(lastJab<=0 || remaining>lastJab)
                jabClock=sample;
            else
                jabClock=Mathf.Clamp(jabClock+Time.time-jabTime,sample,sample+.035f);
            if(sample<DeckSession.ContactDelay) jabClock=Mathf.Min(jabClock,DeckSession.ContactDelay);
            jabTime=Time.time;
            lastJab=remaining;
            return Mathf.Max(0,DeckSession.ThrustSeconds-jabClock);
        }

        // Carry the fore-end through a close strike. Retract the index
        // before the trigger guard moves away from the palm.
        float BraceStock(float age)
        {
            // Retrace the grip change more slowly on the way back.
            float take=Mathf.InverseLerp(0,DeckSession.ContactDelay,age)*
                (1-Mathf.InverseLerp(.208f,.507f,age));
            // Open the trigger finger first and circle below the guard.
            // Turn against the barrel yaw so the wrist leads the regrip.
            float release=Ease(take,0,.052f)-.854f*Ease(take,.91f,.987f);
            float face=Ease(take,.06f,.905f);
            float seat=Ease(take,.786f,.989f);
            var swivel=Quaternion.AngleAxis(-35*face,Vector3.forward)*Quaternion.Euler(12.75f*face,178*face,0);
            var palm=new Vector3(.063f*Ease(take,.049f,.196f)-.1605f*Ease(take,.174f,.674f)+.104f*seat,
                -.114f*Ease(take,.121f,.37f)+.1824f*Ease(take,.622f,.846f)-.0415f*seat,
                .2717f*Ease(take,.307f,.979f));
            handPivot.SetPositionAndRotation(root.TransformPoint(palm),root.rotation*swivel);

            float cradle=Ease(take,0,1);
            Cradle(Mathf.Lerp(CradleRoll,40,cradle),.216f*Ease(take,.49f,.98f));
            finger.Clear();
            finger.SetVector("_Pose",new Vector4(0,0,0,release));
            return cradle;
        }

        void LongArm(float pitch,float settle,float lift,in PowderKick kick,float age,bool striking,bool stock)
        {
            sweeping=!stock && striking && age<=DeckSession.ContactDelay;
            float thrust=DeckSession.ThrustSeconds-age;
            float jab=Ease(age,firstPerson ? .029f : 0,DeckSession.ContactDelay)*Ease(thrust,0,.41f);
            // Turn the barrel out before punching the heel of the stock
            // forward. Both wrists travel with the same rigid musket.
            float turn=stock ? Ease(age,0,.13f)*Ease(thrust,.03f,.32f) : 0;
            float drive=stock ? Ease(age,firstPerson ? .029f : .03f,DeckSession.ContactDelay)*Ease(thrust,.22f,.43f) : 0;
            if(stock) jab=0;
            if(firstPerson)
            {
                float offset=Mathf.Min(1,eyes.aspect/1.45f);
                var rest=new Vector3(.244f*offset,-.215f,.279f);
                var sight=new Vector3(.003f,-.131f,.242f);
                var gripPoint=Vector3.Lerp(rest,sight,raised);
                var angles=Vector3.Lerp(new Vector3(-4,-26*offset,22),new Vector3(-2.12f,0,0),raised);
                // Middle guard. Keep both grips on the stock as the butt
                // lowers beside the ribs and the point comes up to the chin.
                gripPoint=Vector3.Lerp(gripPoint,new Vector3(.156f*offset,-.276f,.203f),guardWeight);
                angles=Vector3.Lerp(angles,new Vector3(-13,-8*offset,27),guardWeight);
                // Leave elbow travel for a miss. The tip can settle on
                // closer steel without first driving past it on screen.
                float reach=.385f+.048f*Ease(age,.19f,.33f);
                gripPoint=Vector3.Lerp(gripPoint,new Vector3(.138f,-.133f,reach),jab);
                angles=Vector3.Lerp(angles,new Vector3(-3.7f,-6.75f,-6),jab);
                gripPoint=Vector3.Lerp(gripPoint,new Vector3(.132f-.178f*drive,-.205f+.108f*drive,.295f+.18f*drive),turn);
                angles=Vector3.Lerp(angles,new Vector3(8+9*drive,-87-31*drive,13-24*drive),turn);
                if(striking)
                {
                    // Start turning the heel into the line of attack while
                    // the barrel is coming past the left shoulder.
                    if(stock)
                    {
                        float lead=Ease(age,.01f,DeckSession.ContactDelay)*Ease(thrust,.19f,.41f);
                        gripPoint+=lead*new Vector3(-.036f,.032f,.139f);
                        angles+=lead*new Vector3(8,-47,20);
                    }
                    float wind=Ease(age,0,.047f)-Ease(age,.047f,.148f);
                    float settleBack=Ease(age,.33f,.49f)-Ease(age,.49f,DeckSession.ThrustSeconds);
                    float low=Ease(pitch,7,29);
                    // A low jab clears the rail with the elbow tucked. The
                    // heel crosses the body before it leads a stock strike.
                    gripPoint+=wind*(stock ? new Vector3(.017f,.018f,-.029f)
                        : new Vector3(.017f,-.012f-.034f*low,-.035f));
                    gripPoint+=settleBack*new Vector3(.009f,-.013f,-.018f);
                    angles+=new Vector3(2+5*low,2.4f,stock ? 7 : -4)*wind;
                    angles+=new Vector3(1.6f,-1.2f,stock ? 3 : -2.5f)*settleBack;
                }
                root.localPosition=gripPoint+new Vector3(.009f*kick.roll,settle-.19f*lift+.027f*kick.rise,-.066f*kick.slide);
                root.localRotation=Quaternion.Euler(angles+new Vector3(lift*30-kick.rise*11,1.04f*kick.roll,kick.roll*4));
            }
            else
            {
                var rotation=Quaternion.Euler(pitch,0,0);
                stockWork=Mathf.Max(Contact.Weight,1-(1-guardWeight)*(1-turn)*(1-jab));
                strikeTurn=default;
                seatWeight=(1-lift)*(1-stockWork);
                float dip=fromRest ? 0 : lift*37;
                root.localRotation=rotation*Quaternion.Euler(dip-kick.rise*11,-8+4*jab+7*seatWeight+1.4f*kick.roll,10-9*seatWeight+kick.roll*4);
                root.localPosition=new Vector3(.178f,1.27f,0)+rotation*
                    new Vector3(-.06f*jab,.07f*jab,.31f-.054f*kick.slide+.247f*jab);
                root.localRotation=Quaternion.Slerp(root.localRotation,rotation*Quaternion.Euler(-15,-7,26),guardWeight);
                root.localPosition=Vector3.Lerp(root.localPosition,new Vector3(.16f,1.07f,0)+rotation*Vector3.forward*.19f,guardWeight);
                if(turn>0)
                {
                    // Commit the heel to the line of sight during wind-up,
                    // even on a miss. MeetContact trims the final distance
                    // only after the game confirms an actual obstruction.
                    var strike=rotation*Quaternion.Euler(25,-145,6);
                    var heel=root.InverseTransformPoint(butt.position);
                    var point=new Vector3(.006f,1.496f,0)+rotation*Vector3.forward*.935f;
                    var prepared=new Vector3(.19f,1.173f,0)+rotation*Vector3.forward*.284f;
                    var hold=Vector3.Lerp(prepared,point-strike*heel,drive);
                    var roll=Quaternion.Slerp(rotation*Quaternion.Euler(7,-80,6),strike,drive);
                    root.localRotation=Quaternion.Slerp(root.localRotation,roll,turn);
                    root.localPosition=Vector3.Lerp(root.localPosition,hold,turn);
                }
            }
            if(striking)
            {
                // Keep the sight and stock calibrations for these models.
                // Carry the drill's two-handed chamber and shoulder through them.
                var pose=CombatMotion.BoardingGun(age,DeckSession.ContactDelay,
                    DeckSession.ThrustSeconds-DeckSession.ContactDelay,stock,false,Take);
                float weight=(firstPerson && stock ? .25f : .56f)*Ease(age,0,.06f)*Ease(thrust,0,.23f)*(1-drive)*(1-jab);
                var grip=pose.Steel.Grip;
                if(firstPerson) grip+=new Vector3(-.12f,-1.39f,.12f);
                root.localPosition=Vector3.Lerp(root.localPosition,grip,weight);
                root.localRotation=Quaternion.Slerp(root.localRotation,pose.Steel.Turn,weight);
                if(!firstPerson)
                {
                    strikeTurn=(pose.Turn-new Vector3(6,22,0))*stockWork;
                    strikeTurn+=stock ? new Vector3(11,-50,-5)*drive : new Vector3(19,-9,-3)*jab;
                }
            }
        }

        // Read actual wrist joints in the camera drills, even between render callbacks.
        internal float WristGap
        {
            get
            {
                float gap=Vector3.Distance(rightHold.wrist,sailor.WeaponWrist(true));
                return !handPivot.gameObject.activeSelf ? gap :
                    Mathf.Max(gap,Vector3.Distance(leftHold.wrist,sailor.WeaponWrist(false)));
            }
        }

        HandHold rightHold,leftHold;
        float reachTool,releaseTool;
        Vector3 toolCentre;

        // The narrow rammer and folded paper need a smaller cylinder
        // than the cock. Keep each fit on the live tool, through release.
        void HoldLoadingTool(ref HandHold work,bool right,float phase)
        {
            float packet=Ease(phase,.118f,.14f)-Ease(phase,.472f,.492f);
            float rod=Ease(phase,.486f,ReloadBeat.Grip)-Ease(phase,ReloadBeat.Stowed,.941f);
            var upright=handPivot.rotation*Quaternion.Inverse(Upright(right));
            work.LoadAt(handPivot.TransformPoint(toolCentre),upright,right,reachTool,releaseTool,packet,rod);
            work.pinch=pinchTool;
            if(!sailor.Wardrobe.Motion) return;
            SeatLock(ref work,right,phase);
            // Clear the spent paper before the fingers close on the rod.
            if(right && !firstPerson && phase>.48f && phase<.5065f)
            {
                float h=Ease(phase,.48f,.493f)*(1-Ease(phase,.497f,.5065f));
                var frame=root.parent.rotation;
                work.wrist+=frame*new Vector3(.112f,-.004f,.005f)*h;
                work.turn=frame*Quaternion.Euler(-22*h,-39*h,0)*Quaternion.Inverse(frame)*work.turn;
            }
        }

        // Follow the live tumbler instead of reaching past the jaws.
        // The rammer is home before the hand crosses to the second catch.
        void SeatLock(ref HandHold work,bool right,float t)
        {
            if(firstPerson || !cock || (t>=.12f && t<=.916f)) return;
            float Pulse(float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));
            float pressure=Pulse(.038f,.056f,.093f,.113f)+Pulse(.918f,.941f,.966f,.983f);
            var stock=root.rotation;
            var face=right ? Quaternion.Euler(17,8,13) : Quaternion.Euler(-12,9,-91);
            var seat=right ? new Vector3(.039f,.034f,.015f) : new Vector3(-.022f,.082f,.013f);
            var clamp=cock.rotation*face;
            float s=right ? 1 : -1;
            var frame=HandShape.Load.turn;
            if(!right) { frame.y=-frame.y; frame.z=-frame.z; }
            var target=cock.position+cock.rotation*seat+clamp*new Vector3(s*.061f,-.008f,-.078f);
            if(t>.916f && t<=.941f)
            {
                // Keep the original .916 stow. Lift off the finial before
                // crossing to the cock for the .941 sound.
                var roll=stock*Quaternion.AngleAxis(-68*s,Vector3.forward);
                var grasp=roll*Quaternion.AngleAxis(35,Vector3.right)*Quaternion.AngleAxis(-2*s,Vector3.up);
                var last=root.TransformPoint(rodTip)-stock*Vector3.forward*.0105f
                    +grasp*new Vector3(.044f*s,-.008f,-.077f);
                float v=Ease(t,.916f,.941f);
                var bow=right ? Vector3.Lerp(new(.166f,-.116f,.100f),new(.124f,.029f,.066f),v)
                    : Vector3.Lerp(new(-.123f,-.105f,.066f),new(-.096f,.186f,.020f),v);
                var lift=right ? new Vector3(.006f,-.017f,0) : new Vector3(-.005f,-.019f,0);
                work.wrist=Arc(last,target,v,stock*bow)+stock*lift*Pulse(.916f,.9187f,.921f,.927f);
                work.turn=Quaternion.Slerp(grasp,clamp,v)*frame;
            }
            else
            {
                bool opening=t<.093f || t>.966f;
                var take=right ? new Vector3(.051f,.014f,.008f) : new Vector3(-.036f,.034f,-.009f);
                var away=right ? new Vector3(.049f,.013f,0) : new Vector3(-.028f,.041f,.009f);
                work.wrist=Arc(work.wrist,target,pressure,stock*(opening ? take : away));
                work.turn=Quaternion.Slerp(work.turn,clamp*frame,pressure);
            }
            work.load=Mathf.Lerp(work.load,1,pressure);
            work.packet*=1-pressure;
            work.rod*=1-pressure;
            work.open=Mathf.Lerp(work.open,.0576f,pressure);
            work.pinch=Mathf.Lerp(work.pinch,.48f,pressure);

            if(right)
            {
                // Unhook the index before lifting the palm. Use only the existing
                // trigger-release shape from the start of the butt strike.
                float age=Mathf.Min(t,(1-t)*.059f/.037f);
                if(age<.036f)
                {
                    float r=Ease(age,0,.015f);
                    float exit=Ease(age,.015f,.036f);
                    var first=HandShape.Musket;
                    var start=root.position+stock*(first.wrist+new Vector3(.066f,.004f,-.004f)*r);
                    var turn=stock*Quaternion.Slerp(first.turn,Quaternion.Euler(0,-4,-4)*first.turn,r);
                    work.wrist=Arc(start,work.wrist,exit,stock*new Vector3(.046f,0,-.005f));
                    work.turn=Quaternion.Slerp(turn,work.turn,exit);
                    work.load*=exit;
                    work.blow=.246f*r*(1-exit);
                    work.pull=0;
                }
            }
            else if(t>.97f)
            {
                var drop=root.parent.TransformDirection(new Vector3(-.04f,-1,.29f));
                var loose=Quaternion.FromToRotation(work.turn*Vector3.up,drop)*work.turn;
                work.turn=Quaternion.Slerp(work.turn,loose,.81f*Ease(t,.97f,.994f));
            }
        }

        void Sleeves(bool longArm,float cycle,float pull)
        {
            rightHold=new HandHold(longArm ? HandShape.Musket : HandShape.Pistol,longArm ? handPivot : root,pull);
            if(port>0) rightHold.Cradle(root,port);
            leftHold=new HandHold(HandShape.Support,longArm ? support : handPivot);
            if(cycle>0)
            {
                ref var work=ref (longArm ? ref rightHold : ref leftHold);
                HoldLoadingTool(ref work,longArm,cycle);
            }
            sailor.WeaponArm(true,rightHold);
            if(longArm || cycle>0) sailor.WeaponArm(false,leftHold);
            else sailor.FreeArm(false);
            if(cycle>0 && !sailor.Wardrobe.Motion) FitTool(longArm,cycle);
        }

        void FitTool(bool longArm,float phase)
        {
            sailor.Wardrobe.LoadingTool(longArm,phase,handPivot.TransformPoint(toolCentre),
                handPivot.TransformDirection(Quaternion.Inverse(Upright(longArm))*Vector3.up));
        }

        internal void Dispose()
        {
            if(root) Object.Destroy(root.gameObject);
            if(effects) Object.Destroy(effects.gameObject);
            if(paperMesh) Object.Destroy(paperMesh);
            Object.Destroy(finish);
        }
    }
}
