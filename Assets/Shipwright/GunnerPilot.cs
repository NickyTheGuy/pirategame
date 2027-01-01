using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        internal void LeaveWeaponIK()
        {
            CancelPistol();
            FreeArm(false);
            FreeArm(true);
            foreach(var sleeve in sleeves) sleeve.Restore();
        }

        internal void SeatBelt() =>
            Gear.Pose(false,clothes.Worn.ContainsKey("Coat"),0,sling && sling.Capacity>0);
    }

    internal sealed partial class PirateModel
    {
        internal GunnerPilot Pilot {get;private set;}
        internal bool TryCutlass(in WatchPose target,Item weapon,byte rangeCm,float clock,float dt,bool reset,
            Pose? away=null)
        {
            bool known=placed;
            // Keep the full run outside the last two steps. A parry already
            // has its own recoil and steel bind on the normal path.
            bool closing=uniform && target.Action==TaskAtSea.Rush && rangeCm<=205;
            // A watchman's one-handed item can also stand for an axe or hanger.
            // Hires have a real belt slot and may have lost their weapon.
            bool eligible=Stack.IsCutlass(weapon) && !falling && gettingUp<=0 &&
                !target.Health.Disabled && !target.Health.Staggered &&
                // Noise can turn a head, but only a direct wound interrupts a
                // committed cut. Never switch to the alternate stroke midway.
                (!target.Reaction.Active || target.Action==TaskAtSea.Slash &&
                    target.Reaction.Cause is not (CrewReaction.Sound.Wounded or CrewReaction.Sound.SplinterFlinch)) &&
                (target.Action==TaskAtSea.Slash || target.Health.Flinch==Vector3.zero) &&
                // A defender may start pursuing on the same tick that a
                // block lands. Finish the bind in the contact-aware pose
                // before returning to the free guard or closing steps.
                (target.Action==TaskAtSea.Slash || !Contact.Defending || Contact.Weight<=0) &&
                (closing || target.Action is TaskAtSea.Fence or TaskAtSea.Slash) &&
                (uniform ? uniform.Current?.melee?.StartsWith("Cutlass-",System.StringComparison.Ordinal)==true :
                    pirate.Gear.Blade && !pirate.Gear.LostGrip);
            if(!eligible || !GunnerPilot.Available)
            {
                if(Pilot && Pilot.Posing)
                {
                    if(!reset && !target.Health.Dead && pirate.Motion) pirate.Motion.FromCut();
                    Pilot.Release();
                }
                return false;
            }
            if(!Pilot)
            {
                Pilot=pirate.gameObject.AddComponent<GunnerPilot>();
                Pilot.Bind(this);
            }
            if(pirate.Motion && pirate.Motion.Active)
            {
                if(!reset) Pilot.FromBody();
                pirate.Motion.Release();
            }
            if(!uniform)
            {
                pirate.Gear.DrawingBlade=true;
                blade=pirate.Gear.Blade;
                if(mallet) mallet.gameObject.SetActive(false);
                if(pail) pail.gameObject.SetActive(false);
            }
            else if(!uniform.Held || uniform.Held.transform.parent!=blade)
            {
                stock.gameObject.SetActive(false);
                blade.gameObject.SetActive(true);
                uniform.ShowWeapon(blade,true);
            }
            drawAmount=1;
            edge=true;
            ReloadPhase=0;
            FindEdge();
            // Give Follow the correct starting point when another action takes over.
            lastWeapon=uniform ? weapon : Item.Empty;
            boardingTake=target.Take;
            blockWeight=0;
            lastPose=target.Action;
            placed=true;
            transfer=default;
            onStation=false;
            heldSeconds=turnSpeed=0;
            velocity=default;
            float turn=target.Action==TaskAtSea.Slash ? 890 : 425;
            heading=reset || !known || dt<=0 ? target.Facing :
                Mathf.MoveTowardsAngle(heading,target.Facing,dt*turn);
            post=target.Feet;
            var facing=Quaternion.Euler(0,heading,0);
            var deck=new Pose(Root.parent.position,Root.parent.rotation);
            // Hired hands stay parented to their own ship while boarding. Use
            // the opponent's deck axes for planted feet and the body's up axis.
            if(away.HasValue)
            {
                var other=away.Value;
                var up=other.rotation*Vector3.up;
                facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(facing*Vector3.forward,up),up);
                deck=other.GetTransformedBy(deck);
            }
            Root.SetLocalPositionAndRotation(post,facing);
            float hit=DeckSession.ContactTime(TaskAtSea.Slash);
            sweeping=target.Action==TaskAtSea.Slash && Mathf.Abs(clock-target.ActionStart-hit)<.15f;
            if(sweeping) lastSwing=TaskAtSea.Slash;
            Pilot.Sample(target,clock,dt,reset,hit,blade,edgeBase,edgeTip,deck);
            if(pirate.Motion) pirate.Motion.RememberSteel(blade);
            if(!uniform) pirate.SeatBelt();
            // Skip JackalRig.Resolve and Gait. The existing bend and garment
            // LateUpdates at 10000 and 10100 now see the final leg pose once.
            pirate.FitArmContours(true);
            pirate.HoldPose();
            return true;
        }
    }

    // Animation generated with Uthana (uthana.com).
    // Local cutlass clips. A player without the review bundle uses Follow.
    internal sealed class GunnerPilot : MonoBehaviour
    {
        const int Approach=0,Cut=1,Exit=2;
        static AnimationClip[] clips;
        static bool checkedBundle;
        internal static bool Available
        {
            get
            {
                if(checkedBundle) return clips!=null;
                checkedBundle=true;
                var path=Path.Combine(Application.dataPath,"..","PG-Test.gunner");
                if(!File.Exists(path)) return false;
                var source=AssetBundle.LoadFromFile(path);
                if(!source) return false;
                var set=new[]{"approach","cut","exit"}.Select(s=>source.LoadAsset<AnimationClip>("assets/"+s+".anim")).ToArray();
                source.Unload(false);
                if(set.Any(c=>!c || c.humanMotion || c.isLooping)) return false;
                clips=set;
                return true;
            }
        }

        // Wrist offset in metres. Axial roll clears the basket from the knuckles.
        static readonly Vector3 Palm=new(.03107807f,.07532819f,.00847176f);
        static readonly Quaternion Grip=new(-.03245821f,.22102550f,.96438471f,.14162268f);
        PirateModel owner;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] takes=new AnimationClipPlayable[3];
        Transform[] bones;
        Quaternion[] previous,origin;
        Vector3[] old;
        Transform wrist,pelvis,upper;
        Quaternion upperOffset=Quaternion.identity,elbowOffset=Quaternion.identity,handOffset=Quaternion.identity;
        Vector3 priorHips;
        Plant left,right;
        int current=-1;
        float frame,started,yaw,blend;
        Vector3 start;
        TaskAtSea action;
        internal bool Posing {get;private set;}
        internal int Clip=>current;
        internal float Frame=>frame;
        internal int Plants {get;private set;}
        internal float Adjustment {get;private set;}
        internal float GripGap=>Vector3.Distance(wrist.position+wrist.rotation*Palm,
            owner.Kit ? owner.Kit.Held.transform.position : owner.Wardrobe.Gear.Blade.position);

        internal void Bind(PirateModel model)
        {
            owner=model;
            var rig=GetComponent<Animator>();
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var map=model.Wardrobe.Clothes.Surface.bones.ToDictionary(t=>t.name);
            wrist=map["RightHand"];
            upper=map["RightUpperArm"];
            pelvis=map["Hips"];
            left=new Plant(map["LeftFoot"]);
            right=new Plant(map["RightFoot"]);
            bones=map.Values.Where(t=>!t.name.Contains("Bend")).ToArray();
            old=new Vector3[bones.Length];
            origin=new Quaternion[bones.Length];
            previous=new Quaternion[bones.Length];
            graph=PlayableGraph.Create("Crew cutlass");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,3);
            for(int i=0;i<takes.Length;i++)
            {
                takes[i]=AnimationClipPlayable.Create(graph,clips[i]);
                takes[i].SetApplyFootIK(false);
                takes[i].SetSpeed(0);
                graph.Connect(takes[i],0,mixer,i);
            }
            AnimationPlayableOutput.Create(graph,"PirateMaster",rig).SetSourcePlayable(mixer);
            graph.Play();
        }

        void OnDestroy(){ if(graph.IsValid()) graph.Destroy(); }
        void OnDisable(){ if(Posing) Release(); }
        internal void Release()
        {
            for(int i=0;i<bones.Length;i++)
                if(bones[i]) bones[i].SetLocalPositionAndRotation(old[i],origin[i]);
            Posing=false;
            current=-1;
            Plants=0;
        }

        static float Phase(float fraction) =>
            .5f-Mathf.Sin(Mathf.Asin(1-2*Mathf.Clamp01(fraction))/3);
        float Closing(in WatchPose p,float clock)
        {
            // Invert the authored smooth travel curve using actual deck motion.
            // Never apply the clip's 90 degree turn to the simulation.
            float travel=Vector3.Distance(p.Feet,start)/(.96f*PirateModel.BodyScale);
            float turn=Mathf.DeltaAngle(yaw,p.Facing)/90;
            float age=clock-started;
            if(travel<.0001f) return Mathf.Min(8,30*age);
            float step=8+42*Phase(travel);
            if(turn>.001f && step>=37)
                return turn>=.999f ? Mathf.Clamp(30*age,60,71) : 37+23*Phase(turn);
            return Mathf.Min(46,step);
        }

        int bodyExit=-2;
        Vector3 arrival;
        Quaternion arrivalTurn;
        float blendRate=10;
        internal void FromBody()
        {
            bodyExit=Time.frameCount;
            // The normal chase pose trails the server post. Preserve its
            // position on this deck, not just its local bone rotations,
            // through the instant we switch to the tightly timed cut.
            var parent=owner.Root.parent;
            arrival=parent.InverseTransformPoint(pelvis.position);
            arrivalTurn=Quaternion.Inverse(parent.rotation)*pelvis.rotation;
            priorHips=pelvis.localPosition;
            for(int i=0;i<bones.Length;i++) previous[i]=bones[i].localRotation;
        }

        float measure,meet;
        Vector3 guardLine;

        // Solve a shortened reach on the original elbow plane. Small
        // anticipatory folds can be eased in joint space. For a confirmed
        // strike keep the existing joint bounds.
        bool Bend(Vector3 shift,bool confirmed)
        {
            var elbow=wrist.parent;
            var hand=wrist.position;
            var a=upper.position;
            var arm=elbow.position-a;
            var fore=hand-elbow.position;
            var angle=wrist.rotation;
            var goal=hand+shift-a;
            var line=goal.normalized;
            float d=Mathf.Clamp(goal.magnitude,Mathf.Abs(arm.magnitude-fore.magnitude)+.002f,
                arm.magnitude+fore.magnitude-.0001f);
            var pole=Vector3.ProjectOnPlane(arm,line);
            if(line.sqrMagnitude<.5f || pole.sqrMagnitude<1e-7f) return false;
            float along=(arm.sqrMagnitude+d*d-fore.sqrMagnitude)/(2*d);
            var bend=line*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,arm.sqrMagnitude-along*along));
            var shoulder=upper.localRotation;
            var forearm=elbow.localRotation;
            var grip=wrist.localRotation;
            upper.rotation=Quaternion.FromToRotation(arm,bend)*upper.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,line*d-bend)*elbow.rotation;
            wrist.rotation=angle;
            if(!confirmed)
            {
                float limit=Mathf.Max(1,Quaternion.Angle(shoulder,upper.localRotation)/19,
                    Quaternion.Angle(forearm,elbow.localRotation)/34,Quaternion.Angle(grip,wrist.localRotation)/22);
                upper.localRotation=Quaternion.Slerp(shoulder,upper.localRotation,1/limit);
                elbow.localRotation=Quaternion.Slerp(forearm,elbow.localRotation,1/limit);
                wrist.localRotation=Quaternion.Slerp(grip,wrist.localRotation,1/limit);
                return true;
            }
            if(Quaternion.Angle(shoulder,upper.localRotation)>24 ||
                Quaternion.Angle(forearm,elbow.localRotation)>42 ||
                Quaternion.Angle(grip,wrist.localRotation)>26)
            {
                upper.localRotation=shoulder;
                elbow.localRotation=forearm;
                wrist.localRotation=grip;
                return false;
            }
            return true;
        }

        internal void Sample(in WatchPose p,float time,float dt,bool reset,float hit,
            Transform blade,Transform heel,Transform tip,in Pose deck)
        {
            if(reset && Posing) Release();
            if(!Posing)
            {
                owner.Wardrobe.LeaveWeaponIK();
                for(int i=0;i<bones.Length;i++) bones[i].GetLocalPositionAndRotation(out old[i],out origin[i]);
                Posing=true;
            }
            int next=Cut;
            float key=0;
            if(p.Action==TaskAtSea.Rush)
            {
                next=Approach;
                if(current!=Approach){start=p.Feet; yaw=p.Facing; started=time;}
                key=Closing(p,time);
            }
            else if(p.Action==TaskAtSea.Slash)
            {
                float age=owner.Impact.PoseAge(Mathf.Max(0,time-p.ActionStart),hit);
                // The impact cue can arrive one snapshot ahead of the pose.
                // Sample the approved contact during the actual pause.
                if(owner.Contact.Fresh && !owner.Contact.Defending && Mathf.Abs(age-hit)<.072f) age=hit;
                key=age<hit ? 19*age/hit : Mathf.Lerp(19,36,(age-hit)/(owner.Kit ? .31f : .29f));
            }
            else if(current==Cut && action==TaskAtSea.Slash && frame<19 ||
                    current==Exit && time-started<.4f)
            {
                next=Exit;
                if(current!=Exit) started=time;
                key=Mathf.Clamp(30*(time-started),0,12);
            }
            if(next!=current || key<frame-1)
            {
                upperOffset=elbowOffset=handOffset=Quaternion.identity;
                // Matching guard keys need no transition. Other entries blend
                // from the last visible frame before taking a foot anchor.
                bool matched=current==Approach && frame>=66 && next==Cut ||
                    current==Cut && frame>=34 && next==Cut || current==Exit && frame>=11 && next==Cut ||
                    current==Cut && Mathf.Abs(frame-10)<2 && next==Exit;
                blend=matched ? 1 : 0;
                bool entering=bodyExit==Time.frameCount;
                blendRate=entering ? 7.45f : 10;
                if(entering)
                {
                    var parent=owner.Root.parent;
                    var point=pelvis.parent.InverseTransformPoint(parent.TransformPoint(arrival));
                    if((point-priorHips).sqrMagnitude<.86f*.86f)
                    {
                        priorHips=point;
                        previous[System.Array.IndexOf(bones,pelvis)]=
                            Quaternion.Inverse(pelvis.parent.rotation)*parent.rotation*arrivalTurn;
                    }
                }
                else
                {
                    priorHips=pelvis.localPosition;
                    for(int i=0;i<bones.Length;i++) previous[i]=bones[i].localRotation;
                }
                for(int i=0;i<takes.Length;i++) mixer.SetInputWeight(i,i==next ? 1 : 0);
                Plants=0;
            }
            current=next;
            frame=key;
            action=p.Action;
            takes[current].SetTime(key/30.0);
            graph.Evaluate(0);
            // Keep the guard off the skirt of the long coat and the hire's
            // tool apron. Both corrections are zero throughout the strike.
            if(current==Approach && owner.Kit && owner.Kit.Current?.id=="EC-BG2" && key>4 && key<22)
            {
                float w=Window(key,4,9,16,22);
                upper.rotation=Quaternion.AngleAxis(1.5f*w,owner.Root.forward)*upper.rotation;
            }
            if(current==Cut && !owner.Kit && key>21 && key<35)
            {
                float w=Window(key,21,26,29,35);
                upper.rotation=Quaternion.AngleAxis(8*w,owner.Root.up)*Quaternion.AngleAxis(-6*w,owner.Root.right)*upper.rotation;
            }
            blend=Mathf.MoveTowards(blend,1,dt*blendRate);
            if(blend<1)
            {
                float mix=Mathf.SmoothStep(0,1,blend);
                pelvis.localPosition=Vector3.Lerp(priorHips,pelvis.localPosition,mix);
                for(int i=0;i<bones.Length;i++)
                    bones[i].localRotation=Quaternion.Slerp(previous[i],bones[i].localRotation,mix);
            }
            int plants=current switch
            {
                Approach=>(key<=22 || key>=39 && key<=47 || key>=62 ? 1:0) |
                          (key<=12 || key>=27 && key<=38 || key>=52 ? 2:0),
                Cut=>(key<=8 || key>=17 && key<=24 || key>=34 ? 1:0) | (key<=10 || key>=29 ? 2:0),
                _=>key>=9 ? 3 : 2
            };
            if(blend<1) plants=0;
            Adjustment=0;
            if((plants&1)!=0) Adjustment=left.Solve(deck,(Plants&1)==0);
            if((plants&2)!=0) Adjustment=Mathf.Max(Adjustment,right.Solve(deck,(Plants&2)==0));
            Plants=plants;
            owner.Wardrobe.FinishArms(false,false);
            blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            // A crewmate can walk into a committed swing after the opening
            // was checked. Clear a passing body with the whole arm. Keep
            // the approved warning and all confirmed contacts on their keys.
            bool checkSwing=current==Cut && key>=12 && !owner.Contact.Fresh && owner.Contact.Weight<=0;
            bool clearGuard=action!=TaskAtSea.Slash && !owner.Contact.Fresh && owner.Contact.Weight<=.01f;
            if(owner.Wardrobe.Motion && (clearGuard || current==Approach || current==Cut && key<12 || checkSwing))
            {
                owner.Wardrobe.Motion.GuardElbow(owner,upper,wrist.parent,wrist,heel,tip,
                    clearGuard || current==Approach || checkSwing,dt,clearGuard);
                blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            }
            if(action==TaskAtSea.Slash && key>12 && key<24 && !owner.Kit && owner.HomeDeck)
            {
                if(key<19) measure=Mathf.MoveTowards(measure,owner.HomeDeck.InsideMeasure(owner.Root),2*dt);
                if(measure>.0003f && Bend(-owner.Root.forward*(measure*Window(key,12,18.7f,19,24)),false))
                    blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            }
            else measure=0;
            // A raised guard shortens the stroke before it reaches the
            // player. Turn the forearm with the edge and keep the original
            // grip. There is no pause here, even if the guard stays up.
            if(action==TaskAtSea.Slash && key>11.5f && key<24 && owner.Kit && owner.HomeDeck && heel && tip)
            {
                bool seen=owner.HomeDeck.ReadGuard(owner.Root,1.74f,out var mark);
                if(seen) guardLine=Quaternion.Inverse(deck.rotation)*(mark-owner.Root.position);
                meet=Mathf.MoveTowards(meet,seen ? 1 : 0,dt*10);
                float brace=Window(key,11.5f,19,19.4f,24)*meet;
                if(brace>.0001f)
                {
                    var guard=owner.Root.position+deck.rotation*guardLine;
                    var edge=tip.position-heel.position;
                    var onBlade=Mathf.Clamp(Vector3.Dot(guard-heel.position,edge)/Mathf.Max(.001f,edge.sqrMagnitude),.115f,.78f);
                    var correction=guard-(heel.position+edge*onBlade);
                    Bend(Vector3.ClampMagnitude(correction,.216f)*brace,false);
                    blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
                    var aim=guard-wrist.position;
                    var lever=heel.position+onBlade*(tip.position-heel.position)-wrist.position;
                    if(lever.sqrMagnitude>.0001f && aim.sqrMagnitude>.0001f)
                    {
                        var arc=Quaternion.FromToRotation(lever,aim);
                        var give=Quaternion.RotateTowards(Quaternion.identity,arc,34*brace);
                        wrist.parent.rotation=Quaternion.Slerp(Quaternion.identity,give,.48f)*wrist.parent.rotation;
                        wrist.rotation=Quaternion.Slerp(Quaternion.identity,give,.52f)*wrist.rotation;
                    }
                    blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
                }
            }
            else meet=0;
            // Only steer to the exact mark on confirmed contact. Share the correction along
            // the arm. Ease out in joint space as the edge continues
            // down, including frames between two replicated snapshots.
            if(action!=TaskAtSea.Slash || key<18.5f || key>=23 || !heel || !tip) return;
            var elbow=wrist.parent;
            void Seat() => blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            Quaternion Toward(Transform joint,float degrees)
            {
                var line=tip.position-heel.position;
                if(line.sqrMagnitude<.000001f) return Quaternion.identity;
                // Find the piece of the edge at the mark's radius from this
                // joint. A perpendicular projection will miss when the deck
                // heights differ, even after a perfectly aligned rotation.
                var target=owner.Contact.Point-joint.position;
                var baseAt=heel.position-joint.position;
                float centre=-Vector3.Dot(baseAt,line)/line.sqrMagnitude;
                var foot=baseAt+line*centre;
                float span=Mathf.Sqrt(Mathf.Max(0,(target.sqrMagnitude-foot.sqrMagnitude)/line.sqrMagnitude));
                var point=baseAt+line*Mathf.Clamp01(centre+(Vector3.Dot(target,line)<0 ? -span : span));
                var swing=Quaternion.FromToRotation(point,target);
                var turn=Quaternion.RotateTowards(Quaternion.identity,swing,degrees);
                return Quaternion.Inverse(joint.rotation)*turn*joint.rotation;
            }
            bool contact=owner.Contact.Fresh && !owner.Contact.Defending;
            var baseUpper=upper.localRotation;
            var baseElbow=elbow.localRotation;
            var baseHand=wrist.localRotation;
            float weight=Mathf.SmoothStep(1,0,Mathf.InverseLerp(19,23,key));
            if(contact) elbowOffset=Toward(elbow,6.4f);
            elbow.localRotation*=Quaternion.Slerp(Quaternion.identity,elbowOffset,weight);
            if(contact)
            {
                Seat();
                handOffset=Toward(wrist,10.5f);
            }
            wrist.localRotation*=Quaternion.Slerp(Quaternion.identity,handOffset,weight);
            // A target on the other rolling deck can sit outside the wrist
            // correction. Finish the reach without translating the hilt.
            if(contact)
            {
                Seat();
                // Across two rolling decks the near shoulder may be
                // below waist height. Let the upper arm follow the step
                // instead of stretching the elbow or sliding the grip.
                float height=Vector3.Dot(owner.Contact.Point-owner.Root.position,owner.Root.up);
                float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.093f,.862f,height));
                upperOffset=Toward(upper,10.5f+10*low);
            }
            upper.localRotation*=Quaternion.Slerp(Quaternion.identity,upperOffset,weight);
            Seat();
            if(contact && owner.Contact.Gap(heel,tip)>.004f)
            {
                // At very close measure the hit can be just inside the heel
                // of the cut. Fold the elbow to shorten that last inch while
                // retaining the wrist's angle to the actual hilt. Keep each
                // bone at its authored length and carry the bend through exit.
                var span=tip.position-heel.position;
                var relative=owner.Contact.Point-heel.position;
                var shift=relative-span*Mathf.Clamp01(Vector3.Dot(relative,span)/Mathf.Max(.00001f,span.sqrMagnitude));

                // Keep the keyed warning and hand socket. A higher landing
                // can ask for a steeper cut after a defender steps up. Roll
                // the edge about the fingers before moving the whole arm.
                if(shift.sqrMagnitude>.0001f && Vector3.Dot(relative,span)>-.018f)
                {
                    var before=wrist.localRotation;
                    wrist.localRotation*=Toward(wrist,14);
                    Seat();
                    if(owner.Contact.Gap(heel,tip)>=shift.magnitude)
                    {
                        wrist.localRotation=before;
                        Seat();
                    }
                    else
                    {
                        handOffset=Quaternion.Inverse(baseHand)*wrist.localRotation;
                        span=tip.position-heel.position;
                        relative=owner.Contact.Point-heel.position;
                        shift=relative-span*Mathf.Clamp01(Vector3.Dot(relative,span)/Mathf.Max(.00001f,span.sqrMagnitude));
                        if(shift.sqrMagnitude<.004f*.004f) return;

                    }
                }
                var shoulder=upper.localRotation;
                var forearm=elbow.localRotation;
                var grip=wrist.localRotation;
                if(!Bend(Vector3.ClampMagnitude(shift,.094f),true)) return;
                Seat();
                if(owner.Contact.Gap(heel,tip)>=shift.magnitude)
                {
                    upper.localRotation=shoulder;
                    elbow.localRotation=forearm;
                    wrist.localRotation=grip;
                    Seat();
                    return;
                }
                upperOffset=Quaternion.Inverse(baseUpper)*upper.localRotation;
                elbowOffset=Quaternion.Inverse(baseElbow)*elbow.localRotation;
                handOffset=Quaternion.Inverse(baseHand)*wrist.localRotation;
            }
        }

        static float Window(float f,float a,float b,float c,float d) =>
            Mathf.SmoothStep(0,1,(f-a)/(b-a))*Mathf.SmoothStep(1,0,(f-c)/(d-c));

        sealed class Plant
        {
            readonly Transform foot,knee,hip;
            Vector3 anchor;
            Quaternion rotation;
            internal Plant(Transform ankle){foot=ankle; knee=foot.parent; hip=knee.parent;}
            internal float Solve(in Pose deck,bool begin)
            {
                if(begin)
                {
                    anchor=Quaternion.Inverse(deck.rotation)*(foot.position-deck.position);
                    rotation=Quaternion.Inverse(deck.rotation)*foot.rotation;
                }
                var move=Vector3.ClampMagnitude(deck.position+deck.rotation*anchor-foot.position,.025f);
                if(move.sqrMagnitude>1e-10f)
                {
                    var a=hip.position;
                    var goal=foot.position+move;
                    var axis=(goal-a).normalized;
                    var pole=Vector3.ProjectOnPlane(knee.position-a,axis).normalized;
                    float upper=Vector3.Distance(a,knee.position),lower=Vector3.Distance(knee.position,foot.position);
                    float d=Mathf.Clamp(Vector3.Distance(a,goal),Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
                    float x=(upper*upper-lower*lower+d*d)/(2*d);
                    var target=axis*x+pole*Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
                    hip.rotation=Quaternion.FromToRotation(knee.position-a,target)*hip.rotation;
                    knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,goal-knee.position)*knee.rotation;
                }
                foot.rotation=Quaternion.RotateTowards(foot.rotation,deck.rotation*rotation,3);
                return move.magnitude;
            }
        }
    }
}
