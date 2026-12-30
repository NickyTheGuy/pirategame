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
            FreeArm(false);
            FreeArm(true);
            foreach(var sleeve in sleeves) sleeve.Restore();
        }
    }

    internal sealed partial class PirateModel
    {
        internal GunnerPilot Pilot {get;private set;}
        internal bool TryGunner(in WatchPose target,Item weapon,byte rangeCm,float clock,float dt,bool reset)
        {
            // Keep the full run outside the last two steps. A parry already
            // has its own recoil and steel bind on the normal path.
            bool closing=target.Action==TaskAtSea.Rush && rangeCm<=205;
            bool eligible=uniform && uniform.Current?.id=="EC-BG1" && weapon==Item.Cutlass &&
                !target.Health.Disabled && !target.Health.Staggered && !target.Reaction.Active &&
                (closing || target.Action is TaskAtSea.Fence or TaskAtSea.Slash);
            if(!eligible || !GunnerPilot.Available)
            {
                if(Pilot && Pilot.Posing) Pilot.Release();
                return false;
            }
            if(!Pilot)
            {
                Pilot=pirate.gameObject.AddComponent<GunnerPilot>();
                Pilot.Bind(this);
            }
            Stand();
            if(!uniform.Held || uniform.Held.transform.parent!=blade)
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
            lastWeapon=weapon;
            lastPose=target.Action;
            placed=true;
            transfer=default;
            onStation=false;
            heldSeconds=turnSpeed=0;
            velocity=default;
            heading=target.Facing;
            post=target.Feet;
            Root.SetLocalPositionAndRotation(post,Quaternion.Euler(0,heading,0));
            float hit=DeckSession.ContactTime(TaskAtSea.Slash);
            sweeping=target.Action==TaskAtSea.Slash && Mathf.Abs(clock-target.ActionStart-hit)<.15f;
            if(sweeping) lastSwing=TaskAtSea.Slash;
            Pilot.Sample(target,clock,dt,reset,hit,blade,edgeBase,edgeTip);
            // Skip JackalRig.Resolve and Gait. The existing bend and garment
            // LateUpdates at 10000 and 10100 now see the final leg pose once.
            pirate.HoldPose();
            return true;
        }
    }

    // Animation generated with Uthana (uthana.com).
    // Local EC-BG1 pilot. The normal player has no bundle and uses Follow.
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
        Transform wrist,pelvis;
        Quaternion elbowOffset=Quaternion.identity,handOffset=Quaternion.identity;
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
        internal float GripGap=>Vector3.Distance(wrist.position+wrist.rotation*Palm,owner.Kit.Held.transform.position);

        internal void Bind(PirateModel model)
        {
            owner=model;
            var rig=GetComponent<Animator>();
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var map=model.Wardrobe.Clothes.Surface.bones.ToDictionary(t=>t.name);
            wrist=map["RightHand"];
            pelvis=map["Hips"];
            left=new Plant(map["LeftFoot"]);
            right=new Plant(map["RightFoot"]);
            bones=map.Values.Where(t=>!t.name.Contains("Bend")).ToArray();
            old=new Vector3[bones.Length];
            origin=new Quaternion[bones.Length];
            previous=new Quaternion[bones.Length];
            graph=PlayableGraph.Create("EC-BG1");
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

        internal void Sample(in WatchPose p,float time,float dt,bool reset,float hit,
            Transform blade,Transform heel,Transform tip)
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
                key=age<hit ? 19*age/hit : Mathf.Lerp(19,36,(age-hit)/.31f);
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
                elbowOffset=handOffset=Quaternion.identity;
                // Matching guard keys need no transition. Other entries blend
                // from the last visible frame before taking a foot anchor.
                bool matched=current==Approach && frame>=66 && next==Cut ||
                    current==Cut && frame>=34 && next==Cut || current==Exit && frame>=11 && next==Cut ||
                    current==Cut && Mathf.Abs(frame-10)<2 && next==Exit;
                blend=matched ? 1 : 0;
                priorHips=pelvis.localPosition;
                for(int i=0;i<bones.Length;i++) previous[i]=bones[i].localRotation;
                for(int i=0;i<takes.Length;i++) mixer.SetInputWeight(i,i==next ? 1 : 0);
                Plants=0;
            }
            current=next;
            frame=key;
            action=p.Action;
            takes[current].SetTime(key/30.0);
            graph.Evaluate(0);
            blend=Mathf.MoveTowards(blend,1,dt*10);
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
            var deck=owner.Root.parent;
            Adjustment=0;
            if((plants&1)!=0) Adjustment=left.Solve(deck,(Plants&1)==0);
            if((plants&2)!=0) Adjustment=Mathf.Max(Adjustment,right.Solve(deck,(Plants&2)==0));
            Plants=plants;
            blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            // Only steer on confirmed contact. Share the correction between
            // forearm and wrist. Ease out in joint space as the edge continues
            // down, including frames between two replicated snapshots.
            if(action!=TaskAtSea.Slash || key<18.5f || key>=23) return;
            var elbow=wrist.parent;
            void Seat() => blade.SetPositionAndRotation(wrist.position+wrist.rotation*Palm,wrist.rotation*Grip);
            Quaternion Toward(Transform joint,float degrees)
            {
                var line=tip.position-heel.position;
                var point=heel.position+line*Mathf.Clamp01(Vector3.Dot(owner.Contact.Point-heel.position,line)/line.sqrMagnitude);
                var swing=Quaternion.FromToRotation(point-joint.position,owner.Contact.Point-joint.position);
                var turn=Quaternion.RotateTowards(Quaternion.identity,swing,degrees);
                return Quaternion.Inverse(joint.rotation)*turn*joint.rotation;
            }
            bool contact=owner.Contact.Fresh && !owner.Contact.Defending;
            float weight=Mathf.SmoothStep(1,0,Mathf.InverseLerp(19,23,key));
            if(contact) elbowOffset=Toward(elbow,4);
            elbow.localRotation*=Quaternion.Slerp(Quaternion.identity,elbowOffset,weight);
            if(contact)
            {
                Seat();
                handOffset=Toward(wrist,9);
            }
            wrist.localRotation*=Quaternion.Slerp(Quaternion.identity,handOffset,weight);
            Seat();
        }

        sealed class Plant
        {
            readonly Transform foot,knee,hip;
            Vector3 anchor;
            Quaternion rotation;
            internal Plant(Transform ankle){foot=ankle; knee=foot.parent; hip=knee.parent;}
            internal float Solve(Transform deck,bool begin)
            {
                if(begin)
                {
                    anchor=deck.InverseTransformPoint(foot.position);
                    rotation=Quaternion.Inverse(deck.rotation)*foot.rotation;
                }
                var move=Vector3.ClampMagnitude(deck.TransformPoint(anchor)-foot.position,.025f);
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
