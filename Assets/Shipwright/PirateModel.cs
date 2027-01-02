using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // One animation rig per sailor. Purely visual.
    internal sealed partial class PirateModel
    {
        static readonly string[] Names={"Sailor","Gunner","Shipwright","Physician","BritishGunner","Captain","BritishShipwright","BritishRifleman","Player"};
        internal const int Player=8;
        const int JackalSailor=0, JackalGunner=1, JackalShipwright=2, Physician=3, PatrolGunner=4, Captain=5, Carpenter=6, Marine=7;
        static bool Jackal(int index) => index<=3 || index==Player;
        internal static int RigCount => Names.Length;
        internal static int British(PatrolRange.WatchRole role) => role switch {
            PatrolRange.WatchRole.Gunner=>PatrolGunner, PatrolRange.WatchRole.Captain=>Captain,
            PatrolRange.WatchRole.Shipwright=>Carpenter, PatrolRange.WatchRole.Rifleman=>Marine,
            _=>throw new System.ArgumentOutOfRangeException(nameof(role))
        };
        static readonly GameObject[] Prefabs=new GameObject[Names.Length];
        static Material paint;
        static Shader wear;
        static readonly string[] Fabrics={"GunnerHide","GunnerHands","JackalWeave","JackalFaces","MarineCloth","PatrolFaces","CrewSkin"};
        static readonly Material[] wardrobe=new Material[Fabrics.Length];
        static readonly Texture[] fabrics=new Texture[Fabrics.Length];
        static Texture palette;
        internal static Texture Palette => palette ? palette : palette=Resources.Load<Texture>("Hands/Quarterdeck");
        static int FabricSlot(int type,int part)
        {
            // The face and throat share the final material. The original
            // gunner has just two fabric maps, the other crew have four.
            if(part==(type==JackalGunner ? 2 : 4)) return 6;
            return part!=3 || Jackal(type) ? part : type==Marine ? 4 : 5;
        }
        internal static Texture Clothing(int type,int part)
        {
            part=FabricSlot(type,part);
            return fabrics[part] ? fabrics[part] : fabrics[part]=Resources.Load<Texture>("Hands/"+Fabrics[part]);
        }
        internal static GameObject Template(int role) => Prefabs[role] ? Prefabs[role] :
            Prefabs[role]=Resources.Load<GameObject>("Hands/"+Names[role]);

        internal readonly Transform Root;
        internal readonly int Recruit;
        readonly int role;
        readonly Transform hips,cartridgeBox;
        readonly SkinnedMeshRenderer body;
        // Hands, guard and tool logic also read pose weights. A retargeted rig
        // needs these values but never needs the previous skinned mesh.
        readonly float[] grips;
        float GripWeight(int index) => grips!=null ? grips[index] : body.GetBlendShapeWeight(index);
        void SetGrip(int index,float value)
        {
            if(grips!=null) grips[index]=value;
            else body.SetBlendShapeWeight(index,value);
        }
        readonly int freeHands, fingersL, fingersR;
        readonly int handleL,handleR,shotL,shotR,bottleGrip,slapGrip;
        readonly Joint rollL,rollR;
        readonly int smallGrip, triggerGrip, supportGrip, cockGrip, paperGrip, rodGrip, portGrip, cradleGrip;
        float port, cradle;
        readonly Vector3 hipRest,restHandL,restHandR;
        readonly Joint pelvis,shoeL,shoeR;
        Vector3 velocity,post,stepDirection=Vector3.forward;
        float heading,turnSpeed,cycle,stairs,walk,pace,run,gun,repair,bail,stun,glance,hitSide,shoulder;
        bool placed;
        Transform mallet, pail, musket;
        static Material gunstock;
        readonly Joint neck,chest,armL,armR,foreL,foreR,handL,handR,legL,legR,kneeL,kneeR;
        readonly struct Joint
        {
            internal readonly Transform bone;
            readonly Quaternion basis, inverse, rest;
            internal Quaternion RestInModel => inverse*rest;
            public Joint(Transform bone,Transform root)
            {
                this.bone=bone;
                rest=bone.localRotation;
                basis=Quaternion.Inverse(bone.parent.rotation)*root.rotation;
                inverse=Quaternion.Inverse(basis);
            }
            public void Turn(float x,float y=0,float z=0) => Turn(Quaternion.Euler(x,y,z));
            public void Turn(Quaternion turn)
                => bone.localRotation=basis*turn*inverse*rest;
        }

        internal const float BodyScale=.93f;
        internal PirateModel(int type,Transform parent,int recruit=0,bool armsOnly=false,
            PatrolRange.WatchRole? duty=null,int shipTier=1,string fleet="British",int trade=0)
        {
            role=type;
            Recruit=recruit;
            Root=Object.Instantiate(Template(type),parent,false).transform;
            Root.name=Names[type]+" on watch";
            Root.localScale=Vector3.one*BodyScale;
            body=Root.GetComponentInChildren<SkinnedMeshRenderer>();
            freeHands=body.sharedMesh.GetBlendShapeIndex("FreeHands");
            fingersL=body.sharedMesh.GetBlendShapeIndex("RammerL");
            fingersR=body.sharedMesh.GetBlendShapeIndex("RammerR");
            handleL=body.sharedMesh.GetBlendShapeIndex("HandleL");
            handleR=body.sharedMesh.GetBlendShapeIndex("HandleR");
            bottleGrip=body.sharedMesh.GetBlendShapeIndex("BottleR");
            slapGrip=body.sharedMesh.GetBlendShapeIndex("SlapL");
            shotL=body.sharedMesh.GetBlendShapeIndex("ShotL");
            shotR=body.sharedMesh.GetBlendShapeIndex("ShotR");
            smallGrip=body.sharedMesh.GetBlendShapeIndex("Small");
            portGrip=body.sharedMesh.GetBlendShapeIndex("Port");
            cradleGrip=body.sharedMesh.GetBlendShapeIndex("Cradle");
            supportGrip=body.sharedMesh.GetBlendShapeIndex("Support");
            cockGrip=body.sharedMesh.GetBlendShapeIndex("Cock");
            paperGrip=body.sharedMesh.GetBlendShapeIndex("Paper");
            triggerGrip=body.sharedMesh.GetBlendShapeIndex("Trigger");
            rodGrip=body.sharedMesh.GetBlendShapeIndex("Rod");
            sleeveL=body.sharedMesh.GetBlendShapeIndex("SleeveL");
            sleeveR=body.sharedMesh.GetBlendShapeIndex("SleeveR");
            if(!paint)
            {
                paint=new Material(Resources.Load<Material>("DeckPaint")) {
                    name="Quarterdeck",mainTexture=Palette,color=Color.white,hideFlags=HideFlags.HideAndDontSave };
                paint.SetFloat("_Smoothness",.22f);
            }
            if(armsOnly || !Jackal(type) && !duty.HasValue)
            {
                if(!wear) wear=Resources.Load<Shader>("CrewWear");
                var parts=new Material[body.sharedMesh.subMeshCount];
                for(int i=0;i<parts.Length;i++)
                {
                    int slot=FabricSlot(type,i);
                    if(!wardrobe[slot])
                    {
                        var fabric=wear && wear.isSupported ? new Material(wear) : new Material(paint);
                        fabric.name=Fabrics[slot];
                        fabric.mainTexture=Clothing(type,i);
                        fabric.color=new Color(1.08f,1.075f,1.065f);
                        fabric.hideFlags=HideFlags.HideAndDontSave;
                        wardrobe[slot]=fabric;
                    }
                    parts[i]=wardrobe[slot];
                }
                body.sharedMaterials=parts;
                body.localBounds=new Bounds(new Vector3(0,.14f,0),Vector3.one*2.5f);
            }
            // Reading a Unity object name allocates. Index the rig once and
            // preserve the first match used by the original joint searches.
            var bones=body.bones;
            var byName=new System.Collections.Generic.Dictionary<string,Transform>(bones.Length);
            foreach(var bone in bones) byName.TryAdd(bone.name,bone);
            Joint Get(string name) => new(byName[name],Root);
            Joint Cloth(string name) => byName.TryGetValue(name,out var joint) ? new Joint(joint,Root) : default;
            hemL=Cloth("HemL"); hemR=Cloth("HemR");
            ventL=Cloth("VentL"); ventR=Cloth("VentR");
            rollL=Get("RollL"); rollR=Get("RollR");
            hips=byName["Hips"];
            hipRest=Root.InverseTransformPoint(hips.position);
            pelvis=new Joint(hips,Root);
            shoeL=Get("ShoeL"); shoeR=Get("ShoeR");
            neck=Get("Neck"); chest=Get("Chest");
            if(!armsOnly)
            {
                var left=Cloth("LockL").bone;
                var right=Cloth("LockR").bone;
                var chin=Cloth("Beard").bone;
                var gear=Cloth("Gear").bone;
                if(type==Marine) cartridgeBox=gear;
                if(!Jackal(type) && !duty.HasValue && (left || right || chin))
                {
                    float length=type switch {
                        Marine or JackalShipwright=>.42f, JackalSailor or PatrolGunner=>.65f,
                        Captain=>.78f, _=>1 };
                    float give=type switch { Physician=>12, JackalSailor=>10, Marine=>2, _=>5 };
                    Root.gameObject.AddComponent<CrewMotion>().Bind(body,Root,neck.bone,left,right,chin,length,
                        Cloth("Brim").bone,Cloth("Drape").bone,gear,give);
                }
            }
            armL=Get("ArmL"); armR=Get("ArmR");
            foreL=Get("ForeL"); foreR=Get("ForeR"); handL=Get("HandL"); handR=Get("HandR");
            restHandL=handL.bone.localPosition;
            restHandR=handR.bone.localPosition;
            legL=Get("LegL"); legR=Get("LegR"); kneeL=Get("ShinL"); kneeR=Get("ShinR");
            if(!armsOnly && (Jackal(type) || duty.HasValue))
            {
                body.enabled=false;
                pirate=JackalRig.Create(body,Root,duty.HasValue,type!=Player);
                if(duty.HasValue) FitWatch(duty.Value,shipTier,fleet);
                if(trade!=0)
                {
                    Civilian=MerchantCrew.Dress(pirate,trade,recruit%16);
                    Root.name=(recruit%16<5 ? Civilian.Name : "Merchant hand "+(recruit%16))+" · "+MerchantCrew.Nation(trade);
                }
                if(VoyageMotion.Available)
                {
                    pirate.Motion=pirate.gameObject.AddComponent<VoyageMotion>();
                    pirate.Motion.Bind(this,role);
                }
                grips=new float[body.sharedMesh.blendShapeCount];
                for(int i=0;i<grips.Length;i++) grips[i]=body.GetBlendShapeWeight(i);
                Object.Destroy(body);
                body=null;
            }
        }

        // Blender mirrors X on export. HandL is on the player's right.
        // Keep the clothed arm and meet the gun's articulated hand at the wrist.
        internal void AimPlayer(bool musket,float pitch,float reload,float seated,PowderKick kick=default)
        {
            float work=Ease(reload,0,.08f)*(1-Ease(reload,.92f,1));
            float turn=musket ? Mathf.Lerp(29,7,work) : -9*(1-work);
            // The eyes lead the hand to the pouch and back to the lock.
            float Beat(float from,float to)=>Ease(reload,from,to);
            float fetch=Beat(.055f,.119f)-Beat(.134f,.19f);
            float bite=Beat(.135f,.18f)-Beat(.193f,.235f);
            float cast=Beat(.297f,.388f)-Beat(.895f,.96f);
            float side=musket ? 1 : -1;
            float push=ReloadBeat.Press(reload);
            float reach=Beat(.51f,.59f)-Beat(.65f,.721f)+Beat(.75f,.816f)-Beat(.861f,.911f);
            turn+=side*(15*fetch-11*cast+6*reach);
            float brace=kick.brace*(1-work);
            turn+=brace*(musket ? 4.6f : 8);
            chest.Turn(4+work*4+4*fetch-4*reach+7*push-(musket ? 7.5f : 5)*brace,
                turn,side*(4*bite-3*reach+4*push)+2.8f*kick.roll);
            float focus=15+12*fetch+9*bite-12*cast-14*reach+8*push;
            neck.Turn(Mathf.Lerp(Mathf.Clamp(pitch,-48,54),focus,work)+6*seated+4*brace-3*kick.slide,
                -turn+side*12*fetch-(musket ? 9 : 24)*cast,-side*5*bite-14*seated);
        }

        internal Vector3 WeaponWrist(bool right) => (right ? handL : handR).bone.position;

        internal void WeaponArm(bool right,HandHold hold)
        {
            FreeArm(right);
            if(pirate) pirate.JoinWeapon(right,hold);
            var target=hold.wrist;
            var upper=(right ? armL : armR).bone;
            var lower=(right ? foreL : foreR).bone;
            var digit=right ? handL : handR;
            var reach=target-upper.position;
            float length=Vector3.Distance(lower.position,upper.position);
            float span=length+Vector3.Distance(lower.position,digit.bone.position);
            // The shared cartridge arc can exceed the standing reach. Extend
            // the sleeves only along the bones when fully straightened.
            float extra=Mathf.Max(1,reach.magnitude/span);
            var pole=Root.right*(right ? .88f : -.88f)-Root.up-Root.forward*.55f;
            if(extra>1)
            {
                upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,reach)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(digit.bone.position-lower.position,reach)*lower.rotation;
                upper.localScale=new Vector3(1,extra,1);
            }
            else Bend(upper,lower,digit,target,pole,Root.rotation);
            digit.bone.localScale=Vector3.one*.0001f;
            Sleeves();
        }

        internal void FreeArm(bool right)
        {
            if(pirate) pirate.FreeArm(right);
            (right ? armL : armR).bone.localScale=Vector3.one;
            (right ? foreL : foreR).bone.localScale=Vector3.one;
            (right ? handL : handR).bone.localScale=Vector3.one;
        }

        internal float Lowered { get; private set; }

        internal void MovePlayer(Vector3 stride,bool disabled,Vector3 flinch=default,float lowered=0,
            bool airborne=false,CharacterHealth impact=default)
        {
            Stand();
            float metres=Vector3.ProjectOnPlane(stride,Vector3.up).magnitude;
            AdvanceStride(metres,Time.deltaTime,!disabled);
            var action=disabled ? TaskAtSea.Stunned : metres>.24f*Time.deltaTime ? TaskAtSea.Walk : TaskAtSea.Ready;
            AtEase(action==TaskAtSea.Ready && !airborne && lowered==0 && flinch==Vector3.zero && gettingUp<=0,
                Time.time,Time.deltaTime,Item.Empty,null,-1,action==TaskAtSea.Walk);
            Pose(action,Time.time,Time.deltaTime,meleeFlinch:flinch,lowered:lowered,impact:impact);
            if(pirate && pirate.Motion) pirate.Motion.Jump(airborne);
            else if(pirate && !disabled && flinch==Vector3.zero && gettingUp<=0)
                pirate.Gait.Sample(Root.InverseTransformDirection(stride),Time.deltaTime,pace,walk,lowered,WornStrap,idlePose,airborne);
        }

        void Tool(ref Transform tool,string name,bool active,float angle,float stroke)
        {
            if(!active)
            {
                if(tool && tool.gameObject.activeSelf) tool.gameObject.SetActive(false);
                return;
            }
            if(!tool)
            {
                tool=new GameObject(name+" grip").transform;
                tool.SetParent(Root,false);
                var part=Object.Instantiate(Resources.Load<GameObject>("Hands/"+name),tool,false);
                part.GetComponentInChildren<MeshRenderer>().sharedMaterial=paint;
            }
            if(!tool.gameObject.activeSelf) tool.gameObject.SetActive(true);
            // The mallet runs thumb to pinky along local Y. The bucket
            // swings freely about its crosswise iron bail, 4 mm below zero.
            bool bucket=tool==pail;
            if(pirate)
            {
                Shape(-1,100,bucket ? 1 : .61f);
                pirate.TakeTool(tool,bucket,stroke,angle);
                return;
            }
            // Pour over the left side. Turning the bail with the pail
            // takes the bottom past the arm instead of through it.
            float tip=bucket ? angle/94 : 0;
            var heading=Root.rotation*Quaternion.Euler(0,-56*tip,0);
            var rotation=heading*Quaternion.Euler(angle,0,0);
            if(bucket)
            {
                var bar=heading*Vector3.right;
                var low=Quaternion.LookRotation(Root.right,foreR.bone.position-handR.bone.position);
                var pour=Root.position+Root.rotation*new Vector3(-.30f,1.21f,.53f);
                var high=LiftGrip(armR,foreR,handR,-1,pour,bar,out var pole);
                handR.bone.rotation=low*handR.RestInModel;
                Bend(armR.bone,foreR.bone,handR,pour-high*Palm(-1)*Root.localScale.x,pole,high,tip);
                // The bail stays across the fingers throughout the pour.
                var frame=Quaternion.LookRotation(bar,HandFrame(-1)*Vector3.up);
                handR.bone.rotation=frame*handR.RestInModel;
            }
            else
            {
                // The head trails the elbow on the upswing. Let the wrist
                // take the last part of the strike across the body.
                handR.bone.rotation=rotation*Quaternion.Euler(-90,0,0)*handR.RestInModel;
                Relax(-1,39);
                rotation=HandFrame(-1)*Quaternion.Euler(90,0,0);
            }
            Shape(-1,100,bucket ? 1 : .61f);
            var grip=GripPoint(handR,-1);
            tool.SetPositionAndRotation(bucket ? grip+rotation*Vector3.up*.004f : grip,rotation);
            if(bucket)
            {
                // The free hand comes under the far rim to tip the water.
                float steady=bail*Ease(tip,.02f,.56f);
                var rim=tool.TransformPoint(.16f,-.231f,0);
                var brace=Root.rotation*Quaternion.Euler(-75,-32*tip,0);
                Bend(armL.bone,foreL.bone,handL,rim-brace*(Palm(1)*Root.localScale.x),
                    Root.right-Root.up,brace,steady);
                Relax(1);
                Shape(1,26*bail-10*steady);
            }
        }

        struct GunTransfer
        {
            Vector3 corner,aisle;
            int tightSide;
            bool rounding;
            internal bool Active { get; private set; }
            internal void Start(in GunLoading gun,bool leaving)
            {
                corner=gun.AftCorner;
                aisle=leaving ? gun.PushForward : default;
                // Where the run-in reaches across the centreline, the gap
                // between the two heels cannot accommodate a standing sailor.
                float room=Vector3.Dot(corner,aisle);
                tightSide=leaving && gun.Pirate && room<0 ? gun.Side : 0;
                if(tightSide!=0) corner-=aisle*room;
                rounding=Active=true;
            }
            internal void LeaveAisle()=>aisle=default;
            internal void MeetPost()
            {
                rounding=false;
                aisle=default;
                Active=true;
            }
            internal Vector3 Step(Vector3 from,Vector3 goal,float dt)
            {
                // On the little hulls the opposite firing post may actually
                // be inside the parked gun. Stay beside its heel until clear.
                if(aisle!=default)
                {
                    float along=Vector3.Dot(goal-corner,aisle);
                    var away=Vector3.Cross(Vector3.up,aisle);
                    float offset=Vector3.Dot(goal-corner,away);
                    if((tightSide==0 ? along<-.12f : Mathf.Abs(along)>1.42f) ||
                        Mathf.Abs(offset)>2.45f || Mathf.Abs(goal.y-corner.y)>.6f)
                        aisle=default;
                    else if(tightSide!=0)
                        goal-=away*(tightSide*Mathf.Min(0,tightSide*offset));
                    else if(along>0)
                        goal-=aisle*along;
                }
                if(!Active) return goal;
                float budget=dt*CrewWatch.SprintSpeed*1.35f;
                if(rounding)
                {
                    float distance=Vector3.Distance(from,corner);
                    if(distance>budget) return Vector3.MoveTowards(from,corner,budget);
                    budget-=distance;
                    from=corner;
                    rounding=false;
                }
                var p=Vector3.MoveTowards(from,goal,budget);
                Active=p!=goal;
                return p;
            }
        }
        GunTransfer transfer;
        bool onStation;
        GunLoading previousLoad;
        float heldSeconds;
        TaskAtSea lastPose;
        Item lastWeapon;

        // Stride advances by deck distance, independent of swell and render rate.
        // Return false when we can reuse the last joint pose this frame.
        internal bool Follow(WatchPose target,float time,float dt,in GunLoading load,bool reset=false,
            PatrolRange range=null,int ship=-1,Item weapon=Item.Empty,float firedAt=0,float elevation=0,float bladeSpace=0,bool react=true,
            int poseHz=0,bool offscreen=false)
        {
            if(target.Health.Dead)
            {
                heldSeconds=0;
                Fall(target.Health,target.Feet,target.Facing,range,ship);
                return true;
            }
            Stand();
            bool working=target.Action==TaskAtSea.Gun;
            var from=Root.localPosition;
            if(!placed || reset || (post-target.Feet).sqrMagnitude>9)
            {
                if(pirate && pirate.Motion) pirate.Motion.ResetTravel();
                quiet=span=0;
                heldSeconds=0;
                poseHz=0;
                transfer=default;
                onStation=working;
                from=post=target.Feet;
                heading=target.Facing;
                velocity=default;
                turnSpeed=stairs=walk=pace=run=gun=repair=bail=stun=glance=shoulder=0;
                cycle=Mathf.Repeat(Recruit*.37f,1);
                placed=true;
                draped=false;
            }
            else if(dt>0)
            {
                // An order or a hit may interrupt the stroke beside the muzzle.
                if(!working && !onStation && !transfer.Active) post=from;
                post=Vector3.SmoothDamp(post,target.Feet,ref velocity,.068f,Mathf.Infinity,dt);
                stairs=Mathf.Clamp(velocity.y/2.1f,-1,1);
                bool receiving=target.Action is TaskAtSea.Guard or TaskAtSea.Block;
                heading=Mathf.SmoothDampAngle(heading,target.Facing,ref turnSpeed,
                    receiving ? .069f : .105f,receiving ? 635 : Mathf.Infinity,dt);
            }
            // The replicated post is behind the gun even when a worker is
            // standing by the muzzle. Never smooth straight through the barrel.
            var goal=working ? load.Feet(post) : post;
            if(working!=onStation)
            {
                if(working && load.Step>.2f && walk>.01f)
                    transfer.Start(load,false);
                else if(!working && previousLoad.Step>.02f)
                    transfer.Start(previousLoad,true);
                else if((goal-from).sqrMagnitude>.055f*.055f)
                    transfer.MeetPost();
            }
            if(working && load.Step>.01f) transfer.LeaveAisle();
            onStation=working;
            previousLoad=load;
            if(target.Action is not (TaskAtSea.Gun or TaskAtSea.Ready or TaskAtSea.Walk))
                transfer=default;
            Root.localPosition=transfer.Step(from,goal,dt);
            if(transfer.Active)
            {
                working=false;
                target.Action=TaskAtSea.Walk;
                var dir=Root.localPosition-from;
                if(dir.sqrMagnitude>.00001f)
                    heading=Mathf.MoveTowardsAngle(heading,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,dt*540);
            }
            if(target.Action==TaskAtSea.Plank && time-target.ActionStart>.16f)
            {
                // Both carriers move with the same rigid timber. Smoothing
                // their feet independently would drag their hands behind it.
                post=Root.localPosition=target.Feet;
                heading=target.Facing;
                velocity=default;
            }
            var delta=Root.localPosition-from;
            delta.y=0;
            var forward=Quaternion.Euler(0,heading,0);
            AdvanceStride(delta.magnitude,dt,Walking(target.Action));
            if(Walking(target.Action) && delta.sqrMagnitude>.000001f)
                stepDirection=Quaternion.Inverse(forward)*delta.normalized;
            Root.localRotation=working ? Quaternion.Slerp(forward,load.Facing,load.Step) : forward;
            // Stagger ordinary motion across the watch. Feet and heading
            // still follow the deck every frame. Changes, hits, guns and
            // attacks take the full pose path immediately at any distance.
            // Let a distant guard settle the draw before holding the stance.
            if(poseHz>0 && dt>0 && uniform && !transfer.Active && gettingUp<=0 && (firedAt<=0 || time-firedAt>.5f) &&
               !target.Reaction.Active && target.Health.Travel==Vector3.zero && lastPose==target.Action && lastWeapon==weapon &&
               (target.Action is TaskAtSea.Ready or TaskAtSea.Walk or TaskAtSea.Guard or TaskAtSea.Circle or TaskAtSea.Surrender ||
                (time-target.ActionStart>.6f && ReloadPhase==0 &&
                 (offscreen && target.Action==TaskAtSea.Aim ||
                  (offscreen || drawAmount>=1) && target.Action is (TaskAtSea.Block or TaskAtSea.Fence)))))
            {
                float phase=Mathf.Repeat(Recruit*.618034f,1);
                if(Mathf.Floor(time*poseHz+phase)==Mathf.Floor((time-dt)*poseHz+phase) &&
                   heldSeconds+dt<1f/poseHz)
                {
                    heldSeconds+=dt;
                    pirate.HoldPose();
                    return false;
                }
            }
            lastPose=target.Action;
            // A brief stock check knocks the weapon off line. It stays in
            // the same hands and does not start a fresh draw or reload.
            if(target.Health.Staggered && uniform && uniform.Held) weapon=lastWeapon;
            lastWeapon=weapon;
            dt+=heldSeconds;
            heldSeconds=0;
            boardingTake=target.Take;
            var flinch=react ? Quaternion.Inverse(Root.localRotation)*CombatMotion.BoardingFlinch(target.Health) : default;
            bool standby=working && load.Time>=GunLoading.End;
            AtEase((standby || target.Action==TaskAtSea.Ready) && !target.Reaction.Active && !target.Health.Disabled &&
                flinch==Vector3.zero && target.Aid.Target==0 && target.Lowered==0 && gettingUp<=0 &&
                (firedAt<=0 || time-firedAt>DeckSession.ReloadTime(weapon)),time,dt,weapon,range,ship,
                target.Action is TaskAtSea.Walk or TaskAtSea.Aim or TaskAtSea.Kneel or TaskAtSea.Fence or TaskAtSea.Block ||
                role!=Player && target.Reaction.Active && target.Reaction.Cause==CrewReaction.Sound.Cannon,
                standby);
            float start=target.ActionStart;
            if(HomeDeck && pirate && pirate.Motion && HomeDeck.ActionAboard.Bridged &&
                (DeckSession.Cutting(target.Action) || DeckSession.Stabbing(target.Action)))
                start=StrikeStart(start,time,dt);
            Pose(target.Action,time,dt,target.Reaction,working ? load : default,weapon,firedAt,elevation,start,bladeSpace,flinch,target.Lowered,
                react ? target.Health : default);
            if(pirate && !pirate.Motion && !uniform && target.Action is TaskAtSea.Walk or TaskAtSea.Ready &&
                (!target.Reaction.Active || pirate.AbsorbingBlast) &&
                weapon==Item.Empty && flinch==Vector3.zero && gettingUp<=0 && Mathf.Abs(stairs)<.08f)
                pirate.Gait.Sample(Quaternion.Inverse(forward)*delta,dt,pace,walk,target.Lowered,WornStrap,idlePose);
            return true;
        }

        // Rig-space point inside the curled fingers authored in JackalGunner.py.
        const float HandSize=.88f;
        static Vector3 Palm(int side) => new Vector3(-side*.056f,-.092f,.013f)*HandSize;

        // 0 relaxed, 30 spread, 65 cupped, 100 wrapped. A thin handle
        // only tightens the closing fingers. A shot needs its own span.
        void Shape(int side,float curl,float tight=0,float shot=0)
        {
            void Set(int index,float value)
            {
                if(GripWeight(index)!=value) SetGrip(index,value);
            }
            curl=Mathf.Clamp(curl,0,100);
            Set(side>0 ? fingersL : fingersR,curl);
            Set(side>0 ? handleL : handleR,tight*Mathf.Max(0,curl-65)*(100f/35));
            Set(side>0 ? shotL : shotR,100*shot);
        }

        // Roll the wrist cross section around the forearm direction. The
        // hand and its contact points stay fixed. This avoids collapsing
        // the skin between two bones with opposite rotations at the cuff.
        static void Roll(Joint roll,Joint hand,Vector3 elbow)
        {
            var frame=hand.bone.rotation*Quaternion.Inverse(hand.RestInModel);
            var along=hand.bone.position-elbow;
            roll.bone.rotation=Quaternion.FromToRotation(frame*Vector3.down,along)*frame*roll.RestInModel;
        }

        Quaternion HandFrame(int side)
        {
            var hand=side>0 ? handL : handR;
            return hand.bone.rotation*Quaternion.Inverse(hand.RestInModel);
        }

        // For a free hand or a tool that can turn with it, keep the palm
        // inside a working arc about the lower arm. Fixed stocks have their
        // own fitted heel and knuckles and must stay in weapon space.
        void Relax(int side,float limit=42)
        {
            var hand=side>0 ? handL : handR;
            var fore=side>0 ? foreL : foreR;
            var frame=HandFrame(side);
            var neutral=hand.bone.position-fore.bone.position;
            var turn=Quaternion.FromToRotation(frame*Vector3.down,neutral);
            hand.bone.rotation=Quaternion.RotateTowards(turn,Quaternion.identity,limit)*hand.bone.rotation;
        }

        // Pick a rotation around a fixed handle. Estimate the elbow at the
        // grip, then bring the knuckles toward the projected forearm. A small
        // preference for the authored pose keeps the roll continuous when
        // looking straight along a shaft (no well-defined projection).
        Quaternion FitGrip(Joint arm,Joint fore,Joint hand,int side,Vector3 grip,Quaternion palm,ref Vector3 pole)
        {
            var line=grip-arm.bone.position-palm*Palm(side)*Root.localScale.x;
            float a=(fore.bone.position-arm.bone.position).magnitude;
            float b=(hand.bone.position-fore.bone.position).magnitude;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float mid=(a*a-b*b+d*d)/(2*d);
            var across=Vector3.ProjectOnPlane(pole,line).normalized;
            var lower=line.normalized*(d-mid)-across*Mathf.Sqrt(Mathf.Max(0,a*a-mid*mid));
            var local=Quaternion.Inverse(palm)*lower;
            float roll=Mathf.Atan2(local.x,Mathf.Max(.07f,.054f-local.y));
            palm*=Quaternion.AngleAxis(roll*Mathf.Rad2Deg,Vector3.forward);
            // A raised bar needs the elbow underneath it. Keep some of the
            // outboard bias to clear the coat on the pull back to the body.
            pole=across+.86f*Vector3.ProjectOnPlane(palm*Vector3.up,line);
            return palm;
        }

        // Used by the camera drill to measure the actual skinned rig against
        // the drawn shaft after both the ship and the cannon have moved.
        internal bool HandsAt(float weight) => fingersL>=0 && fingersR>=0 &&
            Mathf.Abs(GripWeight(fingersL)-weight)<.01f &&
            Mathf.Abs(GripWeight(fingersR)-weight)<.01f;

        Vector3 GripPoint(Joint hand,int side) => hand.bone.position+
            hand.bone.rotation*Quaternion.Inverse(hand.RestInModel)*(Palm(side)*Root.localScale.x);

        internal bool MusketDrawn => musket && musket.gameObject.activeInHierarchy;
        internal Transform Musket => musket;
        internal bool CarryingProp => freeHands>=0 && GripWeight(freeHands)==0;
        // Blender's HandL is the anatomical right. All four British rigs
        // shoulder on that side, with a separate pose for the trigger finger.
        bool ServiceGrip => !Jackal(role);
        int TriggerSide => ServiceGrip ? 1 : -1;
        Joint TriggerWrist => ServiceGrip ? handL : handR;
        Joint SupportWrist => ServiceGrip ? handR : handL;
        internal float TriggerWeight => ServiceGrip ? GripWeight(triggerGrip) : 0;
        bool HoldingStock => ServiceGrip ? HandsAt(0) &&
            GripWeight(supportGrip)+GripWeight(cradleGrip)>99 &&
            TriggerWeight+GripWeight(smallGrip)+GripWeight(portGrip)>99 : HandsAt(100);
        internal float MusketGap => uniform && MusketDrawn ? WatchGap : MusketDrawn && HoldingStock ? Mathf.Max(
            Vector3.Distance(GripPoint(TriggerWrist,TriggerSide),musket.position),
            Vector3.Distance(GripPoint(SupportWrist,-TriggerSide),musket.TransformPoint(SupportGrip))) : float.PositiveInfinity;

        internal float GripError(Transform shaft,int side)
        {
            float Gap(Joint hand,int sign)
            {
                var p=pirate ? pirate.ShaftContact(sign>0) : GripPoint(hand,sign);
                return Vector3.Distance(p,shaft.TransformPoint(0,0,GunLoading.GripPoint(side,sign)));
            }
            return HandsAt(100) ? Mathf.Max(Gap(handL,1),Gap(handR,-1)) : float.PositiveInfinity;
        }

        // Two rigid segments, with an elbow pole away from the rib cage.
        // Rotate the palm independently so the thumb stays along the shaft.
        void Reach(Transform shoulder,Transform elbow,Joint hand,int side,in GunLoading load)
        {
            float offer=side==-load.Side ? load.Seat : 0;
            float weight=Mathf.Max(load.Grip,offer);
            // The off hand clears the pole while the other seats the shot.
            // Lift away on release before bringing the arm back to the carriage.
            float lift=0;
            if(side==load.Side)
            {
                float time=load.Time;
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
                float over=Ease(1.82f,2.25f)-Ease(GunLoading.SetDown,6.77f);
                lift=over*(1-load.Grip);
                weight=Mathf.Max(weight,over);
            }
            if(weight<=0) return;
            var deck=Root.parent;
            var tilt=Quaternion.FromToRotation(load.Facing*Vector3.right*load.Side,load.Axis*Vector3.forward);
            // Cup the shot from underneath. Turn the thumb over as the
            // fingers leave the muzzle and open above the staff.
            float cup=side==-load.Side ? 1-Ease(load.Time,2.34f,2.85f) : 0;
            float present=cup*Ease(load.Time,1.48f,2.13f);
            var palm=deck.rotation*tilt*load.Facing*Quaternion.Euler(0,-52*side*present,0)*
                Quaternion.Euler(-78-18*cup,0,0)*Quaternion.Euler(0,(-90+145*cup+18*present)*side,0);
            // Seat the larger loose shot between the pads. Its centre is
            // farther out of the palm than the middle of the rammer.
            var seat=Palm(side)+new Vector3(-side*.055f,.027f,0);
            var grip=Vector3.Lerp(load.Handle(side),load.Ball,offer)+Vector3.up*(.13f*lift);
            var anchor=deck.TransformPoint(grip);
            var offset=Vector3.Lerp(Palm(side),seat,offer)*Root.localScale.x;
            var goal=anchor-palm*offset;
            // Tuck the leading elbow as the hand approaches the iron lip.
            float tuck=side==-load.Side ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.91f,load.Drive)) : 0;
            var pole=Root.right*side*Mathf.Lerp(.84f,-.53f,tuck)
                +Root.up*Mathf.Lerp(.18f,-1,tuck)-Root.forward*(1-.5f*tuck);
            pole-=Root.up*(1.25f*cup);
            var rest=HandFrame(side);
            float rollIn=Ease(load.Time,3.04f,GunLoading.Lift)-Ease(load.Time,GunLoading.SetDown,6.84f);
            if(rollIn>0)
            {
                // At full traverse let the palms roll around the rammer
                // toward the elbows. Keep the same centre on the shaft.
                var upper=side>0 ? armL : armR;
                var lower=side>0 ? foreL : foreR;
                var fit=LiftGrip(upper,lower,hand,side,anchor,palm*Vector3.forward,out var hinge);
                pole=Vector3.Lerp(pole,hinge,rollIn);
                palm=Quaternion.Slerp(palm,fit,rollIn);
                goal=anchor-palm*offset;
            }
            Bend(shoulder,elbow,hand,goal,pole,palm,weight);
            if(weight<1)
            {
                // The turning torso can put the wrist on either side of
                // a half turn. Pass through a known thumb-up pose so the
                // shortest rotation cannot change direction mid-release.
                var middle=Root.rotation*Quaternion.Euler(-72,0,0);
                hand.bone.rotation=Quaternion.Slerp(Quaternion.Slerp(rest,middle,weight),
                    Quaternion.Slerp(middle,palm,weight),weight)*hand.RestInModel;
            }
            // The other hand hovers above the staff before making contact.
            // It can straighten freely even when the elbow is fully posed.
            float contact=Mathf.Max(offer,load.Grip);
            if(contact<1) Relax(side,Mathf.Lerp(46,120,Ease(contact,.72f,1)));
        }

        void Reach(Transform shoulder,Transform elbow,Joint hand,int side,Vector3 grip,Quaternion palm,float weight,
            float carry=0,Vector3 elbowBias=default)
        {
            var goal=grip-palm*Palm(side)*Root.localScale.x;
            var pole=Root.right*side*.72f-Root.up*.6f-Root.forward;
            if(carry>0)
            {
                // Let the rear elbow out and tuck the other below the wood.
                var down=side>0 ? new Vector3(1.1f,-1,-.3f) : new Vector3(-.25f,-1,.35f);
                pole=Vector3.Lerp(pole,Root.rotation*down,carry);
            }
            Bend(shoulder,elbow,hand,goal,pole+elbowBias,palm,weight);
        }

        // Shared two-bone solve. Limit unreachable targets without stretching the rig.
        static void Bend(Transform shoulder,Transform elbow,Joint hand,Vector3 goal,Vector3 pole,
            Quaternion palm,float weight=1)
        {
            if(weight<=0) return;
            var start=shoulder.position;
            var jointAt=elbow.position;
            var upper=jointAt-start;
            var lower=hand.bone.position-jointAt;
            var ray=goal-start;
            float a=upper.magnitude,b=lower.magnitude;
            float d=Mathf.Clamp(ray.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(upper.sqrMagnitude-lower.sqrMagnitude+d*d)/(2*d);
            float bend=Mathf.Sqrt(Mathf.Max(0,upper.sqrMagnitude-along*along));
            var aim=ray.normalized;
            var joint=aim*along+Vector3.ProjectOnPlane(pole,ray).normalized*bend;
            // Most grips are fully seated. Only a transition needs to
            // capture the incoming pose and blend back towards it.
            bool blend=weight<1;
            var armRest=blend ? shoulder.localRotation : default;
            var foreRest=blend ? elbow.localRotation : default;
            var wristRest=blend ? hand.bone.rotation : default;
            shoulder.rotation=Quaternion.FromToRotation(upper,joint)*shoulder.rotation;
            elbow.rotation=Quaternion.FromToRotation(hand.bone.position-elbow.position,aim*d-joint)*elbow.rotation;
            var wrist=palm*hand.RestInModel;
            if(blend)
            {
                shoulder.localRotation=Quaternion.Slerp(armRest,shoulder.localRotation,weight);
                elbow.localRotation=Quaternion.Slerp(foreRest,elbow.localRotation,weight);
                wrist=Quaternion.Slerp(wristRest,wrist,weight);
            }
            hand.bone.rotation=wrist;
        }

        // Bring the elbow up level with the brow and guard the other temple.
        // Anchor to the neck but follow the shoulders as the chin tucks in.
        void CoverFace(float weight)
        {
            var torso=chest.bone.rotation*Quaternion.Inverse(chest.RestInModel);
            var brow=neck.bone.position+torso*new Vector3(.066f,.166f,.242f);
            Bend(armR.bone,foreR.bone,handR,brow,torso*new Vector3(-1,1.17f,1.28f),
                torso*Quaternion.Euler(0,0,80),weight);
            var temple=neck.bone.position+torso*new Vector3(.166f,.064f,.104f);
            Bend(armL.bone,foreL.bone,handL,temple,torso*new Vector3(.92f,-1,.84f),
                torso*Quaternion.Euler(-159,0,-22),weight);
            Relax(1);
            Relax(-1);
        }

        // Carry the stock across the chest. Both grips travel with the rib cage
        // through the stride, a duck and a wounded stagger.
        Vector3 SupportGrip => new(0,.016f,ServiceGrip ? Mathf.Lerp(.292f,.35f,shoulder)+shortGrip*.095f : Mathf.Lerp(.393f,.326f,shoulder));

        // Inverse of stock_pose in JackalGunner.py. The wrists sit aft of the
        // knuckles. Keep the thumb opposed as the left palm slides forward.
        Quaternion SmallRotation => ServiceGrip ? Quaternion.Euler(0,42,-66) :
            Quaternion.Euler(0,0,Mathf.Lerp(-21,124,shoulder));
        Quaternion SupportRotation => ServiceGrip ? Quaternion.Euler(32,0,124) : Quaternion.Euler(0,0,236);

        void StockFingers(bool armed)
        {
            float seat=armed ? 1-OffStock : 0;
            float aim=seat*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.97f,shoulder))*
                (1-AtDrill(.012f,.03f)+AtDrill(.978f,1));
            float paper=AtDrill(.125f,.156f)-AtDrill(.46f,.485f);
            float grip=AtDrill(.485f,ReloadBeat.Grip)-AtDrill(ReloadBeat.Stowed,.95f);
            SetGrip(supportGrip,armed ? 100*(1-cradle) : 0);
            SetGrip(cradleGrip,armed ? 100*cradle : 0);
            SetGrip(portGrip,100*(seat-aim)*port);
            SetGrip(smallGrip,100*(seat-aim)*(1-port));
            SetGrip(triggerGrip,100*aim);
            SetGrip(cockGrip,armed ? 100*AtLock : 0);
            SetGrip(paperGrip,armed ? 100*paper : 0);
            SetGrip(rodGrip,armed ? 100*grip : 0);
        }

        void CarryMusket(float elevation,in PowderKick recoil,float since,float guard,float kneel,float lift)
        {
            if(!musket)
            {
                var asset="Muskets/"+ItemArt.FirearmAsset(Item.Musket);
                if(!gunstock)
                {
                    gunstock=new Material(Resources.Load<Shader>("Pistols/Flintlock")) {
                        name="British service musket",hideFlags=HideFlags.HideAndDontSave };
                    gunstock.SetTexture("_Grain",Resources.Load<Texture>(asset));
                }
                musket=new GameObject("Service musket").transform;
                musket.SetParent(Root,false);
                musket.localScale=Vector3.one/Root.localScale.x;
                var model=FirearmView.Mount(asset+"Far",musket,gunstock);
                FitMusket(model);
            }
            if(!musket.gameObject.activeSelf) musket.gameObject.SetActive(true);
            var torso=chest.bone.rotation*Quaternion.Inverse(chest.RestInModel);
            // A sentry keeps both hands on the stock and raises it to the tucked cheek.
            var grip=chest.bone.position+torso*new Vector3(TriggerSide*.134f,.252f+.128f*guard,.278f-.023f*guard);
            var barrel=torso*Quaternion.Euler(-51+11*guard,-90*TriggerSide,0);
            if(port>0)
            {
                // Bring the lock in towards the centre of the chest and cant
                // it slightly out so the hand can approach from the elbow.
                var portGrip=uniform ? new Vector3(-.053f,.175f,-.062f) : new Vector3(-.077f,.063f,.041f);
                var cant=uniform ? new Vector3(11,26,33) : new Vector3(2,23,13);
                grip+=torso*(portGrip*port+new Vector3(.015f,.062f,.016f)*idlePose.Inspect);
                barrel=torso*Quaternion.Euler(new Vector3(-51+11*guard,-90,0)+cant*port)*
                    Quaternion.Euler(9*idlePose.Inspect,0,14*idlePose.Roll);
            }
            if(shoulder>0)
            {
                var bore=Root.rotation*Quaternion.Euler(-elevation-recoil.rise*10,TriggerSide*recoil.roll*1.36f,TriggerSide*recoil.roll*4);
                var butt=Root.position+Root.rotation*new Vector3(TriggerSide*.114f,(ServiceGrip ? 1.422f : 1.389f)-kneel*Boarding.KneeDrop,-.128f-recoil.slide*.051f-recoil.brace*.029f);
                if(uniform) butt+=Root.rotation*new Vector3(.012f,-.058f,.052f);
                grip=Vector3.Lerp(grip,butt+bore*Vector3.forward*.338f,shoulder);
                barrel=Quaternion.Slerp(barrel,bore,shoulder);
                // Swing the butt past the rolled sleeve before drawing it
                // back to the shoulder. Both hands still follow the stock.
                if(lift>0) grip+=Root.rotation*new Vector3(-.041f,.014f,.112f)*lift;
            }
            if(!uniform && WorkMusket(grip,barrel,since)) return;
            musket.SetPositionAndRotation(grip,barrel);
            var wristTurn=port>0 ? Quaternion.Euler(0,42,-66+29*port) : SmallRotation;
            Reach((ServiceGrip ? armL : armR).bone,(ServiceGrip ? foreL : foreR).bone,
                TriggerWrist,TriggerSide,grip,barrel*wristTurn,1,port,barrel*Vector3.right*(1.8f*lift));
            var cradleTurn=cradle>0 ? Quaternion.Euler(32,15*cradle,124-10*cradle) : SupportRotation;
            BraceStock(musket.TransformPoint(SupportGrip),barrel*cradleTurn);
        }

        void BraceStock(Vector3 target,Quaternion palm)
        {
            Reach((ServiceGrip ? armR : armL).bone,(ServiceGrip ? foreR : foreL).bone,
                SupportWrist,-TriggerSide,target,palm,1,port);
        }

        // Estimate pace over several snapshots, so rendering between packets
        // doesn't alternate between a walk and a sprint. Only the rig uses it.
        const float Stride=1.52f;
        float StrapCrouch => WornStrap==0 ? 0 : Lowered/DeckLayout.CrouchDrop;
        float StrideLength => Mathf.Lerp(Stride*(1+.4f*run),.94f,StrapCrouch);
        void AdvanceStride(float metres,float dt,bool moving)
        {
            if(dt<=0) return;
            pace=Mathf.Lerp(pace,moving ? Mathf.Min(metres/dt,9) : 0,1-Mathf.Exp(-9*dt));
            run=role==Player ? Mathf.InverseLerp(DeckLayout.Speed+.25f,DeckLayout.Speed*DeckLayout.SprintFactor,pace)
                             : Mathf.InverseLerp(3.45f,CrewWatch.SprintSpeed,pace);
            cycle=Mathf.Repeat(cycle+metres*(1+.74f*Mathf.Abs(stairs))/(StrideLength*Root.localScale.x),1);
        }

        // A faster stride spends less time planted. The boot travels aft at
        // deck speed in contact, then returns with a higher heel.
        void Step(Joint thigh,Joint shin,Joint shoe,float phase,float drop,float back,float moving,float lateral,float direction=1,float cross=0,float brace=0,
            Vector3 plant=default)
        {
            float contact=.4f-.1f*run;
            float u=Mathf.Clamp01((phase-contact)/(1-contact));
            float reach=StrideLength*(contact*.5f-phase+u*u*(3-2*u))*moving;
            float arc=16*u*u*(1-u)*(1-u)*moving;
            lateral+=reach*cross+plant.x;
            reach*=direction;
            float forward=reach*(1-.6f*Mathf.Abs(stairs))+back+plant.z;
            float lift=Mathf.Lerp(.17f+.09f*run,.065f,Lowered/DeckLayout.CrouchDrop);
            float down=.715f-drop-lift*arc-.62f*reach*stairs-plant.y;
            // Counter the hip shift to keep the boots planted during the drive.
            float roll=Mathf.Atan2(lateral,down)*Mathf.Rad2Deg;
            if(lateral!=0) down=Mathf.Sqrt(down*down+lateral*lateral);
            // Solve in the sagittal plane using the rig's bent rest leg in CrewModels.py.
            const float upper=.39168f,lower=.32482f;
            float bend=Mathf.Acos(Mathf.Clamp((down*down+forward*forward-upper*upper-lower*lower)/
                                             (2*upper*lower),-1,1));
            float swing=Mathf.Atan2(forward,down)+Mathf.Atan2(lower*Mathf.Sin(bend),upper+lower*Mathf.Cos(bend));
            float hip=3.37f-swing*Mathf.Rad2Deg;
            float knee=bend*Mathf.Rad2Deg-7.43f;
            thigh.Turn(Quaternion.Euler(0,0,roll)*Quaternion.Euler(hip,0,0));
            shin.Turn(knee);
            shoe.Turn(-hip-knee+(56-80*u)*arc-73*plant.y,0,-roll);

            // A high knee would pass through the barrels. Open the knee
            // around the actual hip-to-ankle line, preserving the boot target.
            // The four-pistol cut has two cases hanging below the others.
            if(StrapCrouch>0 || brace>0)
            {
                float side=thigh.bone==legL.bone ? 1 : -1;
                float spread=(WornStrap&7)==4 ? 54 : 22;
                float swivel=spread+.85f*Mathf.Atan2(forward,down)*Mathf.Rad2Deg;
                var foot=shoe.bone.rotation;
                var axis=thigh.bone.position-shoe.bone.position;
                // Open the knees along the gun while leaning over the lines.
                float angle=Mathf.Max(StrapCrouch*Mathf.Clamp(swivel,0,97),brace*44);
                thigh.bone.rotation=Quaternion.AngleAxis(side*angle,axis)*thigh.bone.rotation;
                shoe.bone.rotation=Quaternion.AngleAxis(side*Mathf.Max(StrapCrouch*spread*.4f,brace*22),Root.up)*foot;
            }
        }

        internal void Pose(TaskAtSea action,float time,float dt=0,CrewReaction alert=default,GunLoading load=default,
            Item weapon=Item.Empty,float firedAt=0,float elevation=0,float actionStart=0,float bladeSpace=0,
            Vector3 meleeFlinch=default,float lowered=0,CharacterHealth impact=default)
        {
            Lowered=lowered;
            bool covering=pirate && role!=Player && pirate.HearCannon(Recruit,action,load,alert,dt,
                weapon==Item.Empty && !impact.Disabled && !impact.Staggered && gettingUp<=0 && lowered==0);
            if(pirate && pirate.Motion)
            {
                var reaction=covering && alert.Cause==CrewReaction.Sound.Cannon ? default : alert;
                pirate.Motion.Prepare(action,time,dt,time-actionStart,lowered,impact,reaction,meleeFlinch);
                pirate.Motion.SetGun(load);
            }
            if(gettingUp>0) pelvis.Turn(0);
            if(bottle!=null)
            {
                handL.bone.localPosition=restHandL;
                handR.bone.localPosition=restHandR;
            }
            if(uniform && (action is TaskAtSea.Cheer or TaskAtSea.Surrender ||
                (action==TaskAtSea.Stunned && !impact.Staggered))) weapon=Item.Empty;
            bool armed=Stack.IsMusket(weapon) && action!=TaskAtSea.Cheer;
            if(uniform) BeginWatchPose(weapon);
            shortGrip=0;
            bool working=action==TaskAtSea.Gun && load.Side!=0;
            float reload=working ? load.Time : GunLoading.End;
            bool resting=!armed && (!uniform || weapon==Item.Empty) && (action==TaskAtSea.Ready || action==TaskAtSea.Walk) &&
                !(stain && stain.gameObject.activeSelf) && !alert.Active;
            bool onWatch=!uniform && resting && role is PatrolGunner or Captain or Carpenter;
            bool prop=onWatch || (resting && role is JackalGunner or Physician);
            if(freeHands>=0) SetGrip(freeHands,prop ? 0 : 100);
            float t=time+role*.81f+Recruit*.37f;
            float wave=Mathf.Sin(t*2), sway=Mathf.Sin(t*.81f);
            float blend=1-Mathf.Exp(-15*dt);
            float since=firedAt>0 ? time-firedAt : float.PositiveInfinity;
            var recoil=new PowderKick(since,armed);
            float loadAge=action==TaskAtSea.LoadMusket ? time-actionStart : since;
            if(uniform && armed && action==TaskAtSea.LoadMusket) loadAge=FirearmView.WatchLoadAge(loadAge,since);
            ReloadPhase=(action is TaskAtSea.Aim or TaskAtSea.LoadMusket) && loadAge>0 && loadAge<DeckSession.MusketReload
                ? loadAge/DeckSession.MusketReload : 0;
            if(uniform && !armed)
                ReloadPhase=action==TaskAtSea.LoadMusket ? Mathf.Clamp01(loadAge/DeckSession.ReloadSeconds) : 0;
            float workingStock=AtDrill(.03f,.085f)-AtDrill(.943f,1);
            float upright=AtDrill(.30f,.395f)-AtDrill(.916f,.95f);
            float bite=AtDrill(.14f,.18f)-AtDrill(.197f,.231f);
            float tamp=ReloadBeat.Press(ReloadPhase);
            KneelWeight(action,time-actionStart);
            if(uniform) pirate.HandsUp(action==TaskAtSea.Surrender ? Ease(time-actionStart,0,.52f) : -1);
            bool sighting=action is TaskAtSea.Aim or TaskAtSea.Kneel or TaskAtSea.Rise or TaskAtSea.LoadMusket;
            shoulder=Mathf.MoveTowards(shoulder,sighting ? 1-workingStock : 0,dt*4);
            // Port arms ends before the trigger finger moves. The separate
            // upright reload and the bayonet use their own wrist targets.
            bool carrying=ServiceGrip && armed && ReloadPhase==0 && !Fighting(action);
            port=carrying ? 1-Ease(shoulder,0,.66f) : 0;
            // Let the support wrist finish turning as the gunner draws the
            // stock back. Its heel stays seated while the elbow swings out.
            bool raising=carrying && role==PatrolGunner && shoulder>0 && shoulder<1;
            cradle=raising ? 1-Ease(shoulder,.25f,.94f) : port;
            float gunnerLift=raising ? 16*shoulder*shoulder*(1-shoulder)*(1-shoulder) : 0;
            if(ServiceGrip) StockFingers(armed);
            float Weight(float weight,TaskAtSea task) => Mathf.Lerp(weight,action==task ? 1 : 0,blend);
            walk=Mathf.Lerp(walk,Walking(action) ? 1 : 0,blend);
            gun=Weight(gun,TaskAtSea.Gun);
            repair=Weight(repair,TaskAtSea.Repair);
            bail=Weight(bail,TaskAtSea.Bail);
            stun=Weight(stun,TaskAtSea.Stunned);
            float idle=Mathf.Clamp01(1-walk-gun-repair-bail-stun);
            float beat=(cycle+.05f)*2*Mathf.PI;
            float swing=Mathf.Cos(beat)*walk, rock=Mathf.Sin(beat)*walk;
            float bounce=(.5f+.5f*Mathf.Cos(2*beat))*walk;
            float scoop=.5f+.5f*Mathf.Cos(t*4.65f);
            float strike=.5f+.5f*Mathf.Sin(t*10);

            // Brace, turn to lift the charge, drive the rammer, haul back,
            // then lean into the carriage as it runs out. Match GunView's clock.
            float Ramp(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,reload));
            float kick=gun*(Ramp(0,.14f)-Ramp(.24f,.55f));
            float fetch=gun*(Ramp(.72f,1.44f)-Ramp(1.54f,2.48f));
            float seat=gun*(Ramp(1.93f,2.54f)-Ramp(2.54f,3.1f));
            float pull=load.Grip*(1-load.Drive);
            // Set the feet before the wheels move. Bear down again as the
            // carriage gathers speed, then straighten as it reaches the port.
            float heave=gun*(Ramp(6.68f,7.02f)-.34f*Ramp(7.02f,7.19f)
                +.34f*Ramp(7.19f,7.48f)-Ramp(7.63f,7.97f));
            // Set the feet and start the hips just ahead of each blow.
            float braceIn=working ? Ramp(3.98f,4.53f)-Ramp(4.74f,5.04f)
                +Ramp(5.05f,5.32f)-Ramp(5.45f,5.77f) : 0;
            float push=load.Drive+heave;
            float aim=gun*load.Elevation/34;
            float age=alert.Duration-alert.Remaining;
            float flinch=covering && alert.Cause==CrewReaction.Sound.Cannon ? 0 :
                Mathf.SmoothStep(0,1,age/.075f)*Mathf.SmoothStep(0,1,alert.Remaining/(alert.Duration*.52f));
            float turn=Mathf.Clamp(Mathf.DeltaAngle(heading,alert.Bearing),-62,62);
            bool timber=alert.Timber;
            bool close=timber && alert.Cause==CrewReaction.Sound.Splinters;
            // Twist away first. As the feet follow, the head can untwist.
            // A second, smaller motion through the shoulders outlasts the snap.
            float splinterRecoil=0;
            if(timber)
            {
                float angle=Mathf.DeltaAngle(Root.localEulerAngles.y,alert.Bearing);
                // Latch the struck side before the sailor turns their back.
                if(hitSide==0) hitSide=Mathf.Sign(angle);
                turn=-Mathf.Sign(angle)*Mathf.Min(68,180-Mathf.Abs(angle));
                splinterRecoil=flinch*Mathf.SmoothStep(0,1,(.41f-age)/.28f)*(1-stun);
            }
            else hitSide=0;
            float shrug=close ? 0 : splinterRecoil*(1-.74f*gun);
            float jerk=shrug*(idle+walk);
            float duck=flinch*(alert.Cause==CrewReaction.Sound.SmallArm ? .72f :
                alert.Cause==CrewReaction.Sound.Cannon ? .89f : 1)*(1-.55f*gun)*(1-stun)*(1-kick);
            if(timber) duck*=close ? 1.14f : .28f;
            bool wounded=alert.Active && alert.Cause==CrewReaction.Sound.Wounded;
            if(wounded) duck=0;
            float shield=timber ? 0 : duck*(idle+walk);
            float cover=close && !armed && !working ? flinch*(idle+walk) : 0;
            // Tuck an arm over the brow while the legs keep moving.
            swing*=1-Mathf.Max(shield,cover);
            glance=Mathf.Lerp(glance,turn*flinch*(1-.66f*gun),blend);
            // The hired lookout shades his eyes. Keep the player's support hand clear of the lock.
            float scan=role==Player || uniform ? 0 : idle*(1-flinch)*Mathf.SmoothStep(0,1,(Mathf.Sin(t*1.42f)-.25f)/.55f);
            float hold=idle*(role switch { 3=>56, 1=>22, _=>0 });

            float drop=.009f+.081f*bounce+.12f*Mathf.Abs(stairs)*walk+.046f*gun+
                (.058f+.033f*strike)*repair+(.025f+.112f*scoop)*bail+.29f*duck+
                .194f*kick+.125f*fetch+.045f*push+.052f*heave+.14f*stun;
            drop=Mathf.Min(.36f,drop);
            float back=.04f*gun+.07f*repair+(.025f+.084f*scoop)*bail+.14f*duck+
                .154f*kick+.075f*pull+.05f*push+.06f*stun;
            float shift=.048f*rock+.048f*sway*idle-.085f*fetch+.04f*pull-.0014f*glance;
            shift*=1-shoulder;
            shift-=.03f*upright;
            drop+=.022f*upright+.045f*tamp;
            // Plant the feet apart, shifting weight from the butt to the head
            // of the rammer. Short steps flank the carriage on the way in/out.
            float handling=Mathf.Clamp01(load.Grip+load.Seat);
            float stride=4*load.Step*(1-load.Step);
            float pickup=working ? Ramp(2.48f,2.98f)-Ramp(3.83f,GunLoading.Align)+
                Ramp(GunLoading.Clear,6.12f)-Ramp(GunLoading.SetDown,6.66f) : 0;
            drop=Mathf.Lerp(drop,.17f+.018f*load.Drive+.014f*braceIn+.07f*duck-
                .68f*load.HeightOffset,handling)+.04f*stride*bounce;
            shift=Mathf.Lerp(shift,load.Shift+.045f*braceIn*load.Side,handling);
            back=Mathf.Lerp(back,-.265f+.151f*pickup,handling);
            if(working)
            {
                shift=Mathf.Lerp(shift,-.095f*load.Side,load.Push);
                drop=Mathf.Lerp(drop,.36f+.031f*heave-.64f*load.HeightOffset,load.Push);
                back=Mathf.Lerp(back,(load.Pirate ? -.37f : -.253f)-.034f*heave,load.Push);
                // Steps are tied to travel, including the faster magazine refit.
                stride=Mathf.Max(stride,load.Return*(1-.46f*heave));
            }
            drop=drop*(1-kneel)+KneeDepth/Root.localScale.x;
            float sideStep=4*load.Across*(1-load.Across);
            float phase=cycle,direction=1,cross=0;
            float workAge=time-actionStart;
            float stance=.057f*load.Push,lead=-load.Side*.045f*load.Push;
            if(load.Return>0)
            {
                phase=Mathf.Lerp(phase,Mathf.Repeat(1.36f*load.Recoil+.25f,1),load.Return);
                direction=2*Ramp(6.66f,6.94f)-1;
            }
            Balance feet=default;
            if(load.Push>0) feet.Shift(shift*load.Push);
            if(pirate && (repair>0 || bail>0))
            {
                // Sink into the forward leg for the low scoop and shift the
                // hips back over the heels as the water comes up.
                drop+=.067f*repair+.256f*scoop*bail;
                shift-=.055f*repair+(.035f+.043f*scoop)*bail;
                stance+=.048f*(bail+repair);
                lead-=.078f*bail+.05f*repair;
                feet.Shift(shift);
            }
            bool waiting=working && reload>=GunLoading.End;
            float atRest=working ? gun*(1-Ramp(0,.13f)+Ramp(7.83f,8)) : 0;
            bool watching=(waiting || uniform && action is TaskAtSea.Ready or TaskAtSea.Walk) && !alert.Active;
            if(watching && action!=TaskAtSea.Walk)
            {
                shift=.046f*idlePose.Weight;
                feet.Shift(shift);
                drop+=.018f-.005f*idlePose.Breath;
                stance+=.039f;
                lead-=.045f;
            }
            float absorb=recoil.brace*shoulder;
            if(absorb!=0)
            {
                float slip=TriggerSide*.018f*absorb*(1-kneel);
                shift+=slip;
                feet.Shift(slip);
                back+=.031f*absorb;
                drop+=.026f*absorb*(1-kneel);
            }
            if(Fighting(action))
            {
                CombatStep(action,workAge,armed,bladeSpace,wave,ref feet,ref lead,ref stance,
                    ref drop,ref shift,ref back);
                direction=stepDirection.z;
                cross=stepDirection.x;
            }
            else if(action==TaskAtSea.Cast)
            {
                float loadUp=Ease(workAge,0,Boarding.Pickup)-Ease(workAge,.77f,Boarding.Windup);
                float release=Ease(workAge,.86f,Boarding.Windup)-Ease(workAge,1.4f,1.98f);
                drop+=.095f*loadUp+.046f*release;
                back+=.082f*loadUp-.065f*release;
                shift+=.06f*loadUp-.066f*release;
                if(FleetRack is Vector3 rack)
                {
                    // Shift weight toward the hook before drawing back. The
                    // narrowest gun gaps put one hook across the throwing arm.
                    float reach=Ease(workAge,0,Boarding.Pickup)-Ease(workAge,Boarding.Pickup,.79f);
                    float across=Vector3.Dot(rack-Root.position,Root.right);
                    shift=Mathf.Lerp(shift,Mathf.Clamp(.58f*across-.09f,-.23f,.16f),reach);
                    back-=.12f*reach;
                }
            }
            else if(action==TaskAtSea.Haul)
            {
                float tension=Boarding.Heave(workAge);
                drop+=(.11f+.06f*tension)*Ease(workAge,0,.24f);
                back+=.085f*tension;
            }
            else if(action==TaskAtSea.Plank)
            {
                var lift=new Boarding.Lift(workAge);
                drop+=.422f*lift.Grip+.095f*lift.Dip+.035f*lift.Hold;
                back+=.165f*lift.Grip+.05f*lift.Dip-.048f*(lift.Push-lift.LetGo);
                // Fleet planks are already beside their lane. Take one short
                // side step, then brace instead of marching the Jackal's length.
                float carry=FleetRack.HasValue ? 0 : lift.Carry;
                sideStep=Mathf.Clamp01(18*(carry*(1-carry)+lift.Shift*(1-lift.Shift)));
                if(sideStep>0)
                {
                    if(lift.Shift<1)
                    {
                        direction=0;
                        cross=(FleetRack.HasValue ? .27f : .43f)*Mathf.Sign(Root.position.x*Root.forward.z);
                        phase=Mathf.Repeat((FleetRack.HasValue ? 1 : 2)*lift.Shift,1);
                    }
                    else
                    {
                        direction=Mathf.Sign(Root.forward.z);
                        phase=Mathf.Repeat(lift.Carry*(Boarding.Lane-Boarding.StowZ)/(Stride*Root.localScale.x),1);
                    }
                    shift=0;
                }
            }
            // Fold toward the injury and catch the weight on bent knees.
            // The authority still moves the feet away from the incoming blow.
            Blow blow=default;
            Vector3 stagger=default;
            if(meleeFlinch!=Vector3.zero || impact.Disabled)
            {
                if(!DeckSession.Blocking(action)) stagger=struck.Stagger(meleeFlinch.magnitude);
                blow=new Blow(impact,Root.localRotation,meleeFlinch);
                blow.Brace(ref feet,walk,stagger,ref drop,ref shift,ref back);
            }
            // Bend both knees instead of planting one, so a crouched sailor
            // can still walk. Keep the feet on deck as the hips move aft.
            float crouch=lowered/DeckLayout.CrouchDrop;
            drop=Mathf.Max(drop,lowered/Root.localScale.x);
            back=Mathf.Lerp(back,WornStrap==0 ? .15f : .035f,crouch);
            stance+=.065f*crouch;
            hips.position=Root.TransformPoint(hipRest+new Vector3(shift,-drop,-back));
            float moving=Mathf.Max(walk,Mathf.Max(stride,sideStep));
            if(working) moving*=1-.54f*Ramp(7.74f,7.88f);
            Step(legL,kneeL,shoeL,phase,drop,back-lead,moving,(.047f-shift)*handling+stance,direction,cross,Mathf.Max(handling,.55f*load.Push),feet.right);
            Step(legR,kneeR,shoeR,Mathf.Repeat(phase+.5f,1),drop,back+lead,moving,(-.047f-shift)*handling-stance,direction,cross,Mathf.Max(handling,.55f*load.Push),feet.left);
            if(kneel>0) KneelingStance(kneel,kneeFold);

            float sprint=run*walk;
            float lean=1.8f+wave+walk*4+sprint*11+bounce*3+stairs*6+repair*(26+10*strike)+bail*(11+40*scoop)+
                25*gun+6*aim-42*kick+13*fetch+9*seat-14*pull+8*push+7*heave+33*duck+stun*(29+4*wave);
            if(pirate) lean-=8*repair+16*scoop*bail;
            lean=Mathf.Lerp(lean,30+2*load.Drive+3*braceIn+6*duck,handling)-6*pickup;
            lean=Mathf.Lerp(lean,33+5*heave,load.Push)-18*atRest;
            lean=Mathf.Lerp(lean,WornStrap==0 ? Mathf.Max(16,lean) : 9,crouch);
            float twist=Mathf.Lerp(4*sway+(11-7*StrapCrouch)*swing+repair*(10-14*strike)-43*fetch+12*seat+
                glance*.27f+9*scan+19*kick,load.Side*(5-9*load.Drive-7*braceIn),handling);
            if(pirate) twist+=bail*(12*scoop-6*(1-scoop))+repair*(21*strike-11);
            twist=Mathf.Lerp(twist,(armed ? 24-39*upright : 12-14*upright)*TriggerSide,workingStock);
            if(watching)
            {
                lean+=idlePose.Lean;
                twist+=idlePose.Turn;
            }
            // A one-handed shot leads with the firing shoulder. The musket
            // instead needs the support shoulder forward under the stock.
            float shootingTurn=uniform && Stack.IsFirearm(weapon) && !Stack.IsMusket(weapon) ? -14 : 49*TriggerSide;
            chest.Turn(Mathf.Lerp(lean,6-(armed ? 8 : 5)*recoil.brace,shoulder)+8*shrug+5*workingStock+6*tamp,
                Mathf.Lerp(twist,shootingTurn,shoulder)-13*hitSide*shrug+TriggerSide*absorb*(armed ? 4 : 8),
                (5*StrapCrouch-7)*rock+7*bail+6*fetch+5*stun*sway+(timber ? -.18f : .14f)*glance-9*kick+16*hitSide*shrug+(4*shoulder+3*upright)*-TriggerSide);
            float sightLine=uniform ? (armed ? 11 : 5)*shoulder : 0;
            float watchTool=pirate ? 1 : 0;
            neck.Turn(-wave-3*bounce-6*repair+8*bail-14*gun-8*aim+48*kick+21*fetch+sightLine+
                watchTool*((14+5*strike)*repair+10*scoop*bail)+
                (watching ? idlePose.Nod-idlePose.Lean : 0)+
                (close ? 13 : 23)*duck+22*stun+22*handling+14*pickup+(close ? 5 : 16)*splinterRecoil+
                workingStock*21-upright*(armed ? 13 : 18)+7*bite-elevation*shoulder+5*absorb-3*recoil.slide,
                Mathf.Lerp((watching ? idlePose.Look-idlePose.Turn : 18*sway*idle)-8*swing+glance*.7f+12*fetch+21*kick-
                (19-9*braceIn-13*pickup)*load.Side*handling,-shootingTurn,shoulder)+
                (upright*(armed ? 22 : -12)-workingStock*(16-6*sway)-4*absorb)*TriggerSide-
                watchTool*(18*repair+24*bail),
                sway*3+5*rock-shoulder*12*TriggerSide);
            // Bend the elbows to leave room above the outside of each knee.
            float brace=StrapCrouch*(idle+walk);
            float armSwing=(26-14*brace)*swing;
            armL.Turn(armSwing-10*brace-31*repair-43*bail-43*gun+(37+4*wave)*atRest+9*fetch-26*seat+9*pull-16*push-
                35*stun-62*shield-31*jerk,-hold*.23f-10*gun,3+hold*.18f+4*walk+11*stun+11*shield+8*kick+23*jerk);
            armR.Turn(-armSwing-10*brace-repair*(62-18*strike)-58*bail-43*gun+(46-3*sway)*atRest+23*fetch+21*pull-17*push-
                33*stun-98*shield-62*scan-10*kick-31*jerk,8*(repair+bail+gun)+29*shield+19*kick,-4-4*walk-10*stun-8*shield-9*kick-15*scan-23*jerk);
            foreL.Turn(-4-53*brace-hold-10*walk-44*sprint-28*repair-26*bail-19*gun-34*pull-21*kick+12*push-
                78*stun-70*shield-66*jerk,-hold*.17f);
            foreR.Turn(-6-53*brace-10*walk-44*sprint-repair*(71-50*strike)-bail*(55-scoop*51)-gun*(19+6*wave)-
                33*pull+12*push-66*kick-64*stun-95*shield-83*scan-66*jerk);
            // Counter the arm swing with a small delayed wrist motion.
            float loose=idle+walk;
            float trail=(5*rock-2*swing)*(1+.55f*run);
            handL.Turn(-9+trail+12*fetch,5*loose,-3*loose);
            handR.Turn(-9-trail,-5*loose,3*loose);
            void Fingers(int side)
            {
                float curl=0,shot=0;
                if(armed) curl=ServiceGrip ? 0 : 100;
                else if(working)
                {
                    curl=load.Fingers(side);
                    if(side==-load.Side) shot=load.Seat*(1-Ramp(2.34f,2.43f));
                }
                else if(prop && side==1)
                {
                    if(role is PatrolGunner or JackalGunner) shot=1;
                    else curl=100;
                }
                else if(action<TaskAtSea.Cast)
                {
                    float open=Mathf.Max(cover,Mathf.Max(shield,side<0 ? scan : 0));
                    curl=Mathf.Min(30,30*open+13*jerk+9*stun+3*walk*(1+side*rock));
                }
                Shape(side,curl,0,shot);
            }
            Fingers(1);
            Fingers(-1);
            if(onWatch)
            {
                // Keep the cup upright and the glass and shot clear of the moving thigh.
                Vector3 grip=role switch {
                    Captain=>new(.306f,1.061f,.336f),
                    Carpenter=>new(.184f,1.165f,.383f),
                    _=>new(.354f,1.008f,.262f)
                };
                grip.y+=.019f*wave+.032f*bounce;
                var palm=role switch {
                    Captain=>Quaternion.Euler(-40+4*wave,-109,108),
                    Carpenter=>Quaternion.Euler(-90,0,0),
                    _=>Quaternion.Euler(-39,0,-16)
                };
                Reach(armL.bone,foreL.bone,handL,1,Root.TransformPoint(grip),Root.rotation*palm,1);
                Relax(1,48);
            }
            if(wounded && stain) Recoil(age-GunEffects.FlashAt,1-handling);
            if(cover>0) CoverFace(cover);
            if(armed) CarryMusket(elevation,recoil,loadAge,close ? flinch : 0,kneel,gunnerLift);
            else if(musket && musket.gameObject.activeSelf) musket.gameObject.SetActive(false);
            if(!pirate && !armed && working)
            {
                // The FBX conversion mirrors authored X in model space.
                Reach(armL.bone,foreL.bone,handL,1,load);
                Reach(armR.bone,foreR.bone,handR,-1,load);
            }
            bool usingKit=pirate && pirate.Motion && pirate.Motion.CanWorkHull;
            Tool(ref mallet,"Mallet",!usingKit && action==TaskAtSea.Repair,-12+88*strike-7*Mathf.Cos(t*10),strike);
            Tool(ref pail,"Pail",!usingKit && action==TaskAtSea.Bail,94*Mathf.Pow(1-scoop,3),scoop);
            BoardingPose(action,time-actionStart,t,armed,bladeSpace,dt);
            if(uniform)
            {
                WatchPose(weapon,action,time-actionStart,since,elevation,kneel,recoil,dt);
                DrawInAxe(action,time-actionStart,bladeSpace);
            }
            if(blow.Active) Reel(blow,stagger,DeckSession.Blocking(action));
            if(uniform && !armed && weapon!=Item.Empty && !working && !close && !wounded)
                BalanceArm(action,workAge,edge,blow,stagger,since,shoulder);
            if(action==TaskAtSea.ButtStrike && pirate && pirate.Motion && uniform && stock && bladeSpace>0)
                PresentButt(time-actionStart,bladeSpace);
            MeetBlade(action);
            if(uniform)
            {
                SeatWatchHands(elevation,recoil.rise);
                if(!pirate.Motion && armed && !edge && uniform.Held && Fighting(action))
                {
                    bool butt=action==TaskAtSea.ButtStrike || action==TaskAtSea.Recoil && lastSwing==TaskAtSea.ButtStrike;
                    pirate.GuardStock(stock,1,Contact,butt,edgeBase,edgeTip);
                }
            }
            else if(pirate && !pirate.Motion && pirate.Gear.DrawingBlade && blade)
                pirate.JoinBlade(blade,pirate.RightBlade,Grasp.Edge,action==TaskAtSea.Guard ? 1 : gripForce,Contact,bladeRoll,highCut);
            if(pirate && pirate.Motion)
                pirate.Motion.Weapon(weapon,uniform ? drawAmount : 1,blockWeight,since,
                    ReloadPhase,shoulder,kneel,uniform && uniform.Held && uniform.Held.family=="Axe",-elevation);
            if(working && pirate) pirate.AtGun(Root.parent,post,load);
            Rise(dt);
            Drape(dt);
        }
    }

    internal sealed class CrewDisplay
    {
        PirateModel[] bodies=new PirateModel[Crew.Capacity];
        readonly Transform parent;
        internal CrewDisplay(Transform root) => parent=root;
        internal PirateModel Body(int slot) => (uint)slot<bodies.Length ? bodies[slot] : null;
        internal void Clear()
        {
            for(int i=0;i<bodies.Length;i++) Remove(i);
        }
        void Remove(int i)
        {
            if(bodies[i]!=null && bodies[i].Root) Object.Destroy(bodies[i].Root.gameObject);
            bodies[i]=null;
        }

        internal void Show(Crew hands,CrewWatch watch,GunBattery battery,float time,bool lost,DeckSession deck,bool react=true,bool blood=true)
        {
            if (bodies.Length!=watch.Poses.Length)
            {
                Clear();
                bodies=new PirateModel[watch.Poses.Length];
            }
            var fight=deck.ActionAboard;
            bool cutlasses=fight.Bridged && !deck.GunnerBaseline && GunnerPilot.Available;
            bool crossing=fight.Bridged && (cutlasses || VoyageMotion.Available);
            BoardingDeck source=crossing ? deck.CutlassCrossing : default;
            Pose displayed=crossing ? fight.Relative(deck.Sea,deck.Range.Brigs[fight.Ship]) : default;
            for(int i=0;i<bodies.Length;i++)
            {
                var pose=watch.Poses[i];
                var m=bodies[i];
                if(m!=null && m.Recruit!=pose.Recruit) { Remove(i); m=null; }
                if(pose.Recruit==0) continue;
                if(m==null)
                {
                    var h=hands.Find(pose.Recruit);
                    if(h==null) continue;
                    bodies[i]=m=new PirateModel((int)h.Specialty,parent,h.Id) { HomeDeck=deck };
                }
                var hand=hands.Find(pose.Recruit);
                if(hand!=null) m.Dress(hand.Outfit,hand.Strap,hand.Look,hand.Face);
                int gun=battery.Held(CrewWatch.Id(i));
                if(lost || (pose.Action==TaskAtSea.Gun && gun<0)) pose.Action=TaskAtSea.Ready;
                var loading=pose.Action==TaskAtSea.Gun ?
                    GunLoading.Jackal(battery,gun,deck.DisplayGun(gun,false)) : default;
                if(pose.Action is TaskAtSea.Cast or TaskAtSea.Haul or TaskAtSea.Plank)
                {
                    m.FleetRack=deck.HireRack(i);
                    deck.PresentHire(i,ref pose);
                    pose.ActionStart=time-deck.ActionAboard.Clock;
                }
                m.ShowBoarderCuts(pose.Health,blood);
                long before=deck.crowdTest ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                var kit=m.Wardrobe.Gear.Kit;
                m.Wardrobe.RightBlade=cutlasses && Stack.IsCutlass(kit.Cutlass);
                // Only the displayed copy changes. Keep hires on the same
                // sampled hull as the watch once they have cleared the plank.
                bool aboard=crossing && (m.Wardrobe.RightBlade || m.Wardrobe.Motion) &&
                    pose.Feet.x*fight.Side>=source.Far(source.PathAt(pose.Feet)).x*fight.Side;
                if(crossing && m.Wardrobe.Motion) m.Wardrobe.Motion.Crossing(source,displayed,pose.Feet,aboard);
                if(aboard && (!pose.Health.Disabled || m.Wardrobe.Motion))
                {
                    pose.Feet=displayed.position+displayed.rotation*source.There(pose.Feet);
                    var line=displayed.rotation*source.Direction(Quaternion.Euler(0,pose.Facing,0)*Vector3.forward);
                    pose.Facing=Mathf.Atan2(line.x,line.z)*Mathf.Rad2Deg;
                }
                if(!(aboard && m.Wardrobe.RightBlade || m.Pilot && m.Pilot.Posing) ||
                    !m.TryCutlass(pose,aboard ? kit.Cutlass : Item.Empty,0,deck.SailingSnapshot.Seconds,
                        deck.InMenu && deck.IsSolo ? 0 : Time.deltaTime,false,displayed))
                    m.Follow(pose,time,Time.deltaTime,loading,react:react);
                if(before!=0) deck.GunnerTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-before;
            }
        }
    }
}
