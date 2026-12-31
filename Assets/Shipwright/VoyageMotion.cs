using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PirateGame.Shipwright
{
    // Animation generated with Uthana (uthana.com).
    // Generic clips live in a private, animation-only companion to the Windows player.
    // Motion numbers follow the director's 70-source checklist. Extra clips have
    // independent curves for the other lead, return or entry, never a negative scale.
    [DefaultExecutionOrder(11000)]
    internal sealed partial class VoyageMotion : MonoBehaviour
    {
        internal const int Turn=71,TurnL=72,SideL=73,Lower=74,Down=75,Retreat=76,CircleL=77;
        internal const int DodgeL=78,DodgeB=79;
        internal const int FlinchL=80,WoundL=81,PlankL=82;
        internal const int LoadL=83,RamL=84,HeaveL=85;
        internal const int LiftChest=86,CarryChest=87,StowChest=88;
        static readonly string[] variants={"06Turn","06TurnL","07L","09Low","10D","13B","14L","15L","15B",
            "31L","33L","42L","55L","56L","57L","64S","65S","66S"};
        static byte[][] contacts;
        internal static byte[] PlantTiming(int id) => contacts?[id];
        static AnimationClip[] clips;
        static bool read;
        internal static bool Available
        {
            get
            {
                if(read) return clips!=null;
                read=true;
                string path=Path.Combine(Application.dataPath,"..","PG-Test.voyage");
                if(!File.Exists(path)) return false;
                var bundle=AssetBundle.LoadFromFile(path);
                if(!bundle) return false;
                var all=new AnimationClip[71+variants.Length];
                var paths=new HashSet<string>(bundle.GetAllAssetNames());
                int count=0;
                for(int i=1;i<all.Length;i++)
                {
                    var name="assets/v"+(i<=70 ? i.ToString("00") : variants[i-71].ToLowerInvariant())+".anim";
                    if(!paths.Contains(name)) continue;
                    var clip=bundle.LoadAsset<AnimationClip>(name);
                    if(!clip || clip.length<=0 || clip.humanMotion || clip.legacy || clip.isLooping) continue;
                    all[i]=clip;
                    ++count;
                }
                if(paths.Contains("assets/timing.csv"))
                    ReadPlants(bundle.LoadAsset<TextAsset>("assets/timing.csv"),all);
                bundle.Unload(false);
                if(!all[1] || !all[2]) return false;
                clips=all;
                Debug.Log($"PG-Test voyage loaded {count} Generic clips on PirateMaster 02U.");
                return true;
            }
        }

        // The measured flat frames are exported with the clips. A table for
        // a different take or a truncated import is never used for this rig.
        static void ReadPlants(TextAsset table,AnimationClip[] all)
        {
            if(!table) return;
            contacts=new byte[all.Length][];
            var byName=new Dictionary<string,int>(System.StringComparer.OrdinalIgnoreCase);
            for(int i=1;i<all.Length;i++) if(all[i])
                byName["V"+(i<=70 ? i.ToString("00") : variants[i-71])]=i;
            var list=new Dictionary<int,List<byte>>();
            using var reader=new StringReader(table.text);
            reader.ReadLine();
            while(reader.ReadLine() is string line)
            {
                var row=line.Split(',');
                if(row.Length!=13 || !byName.TryGetValue(row[0],out int id) ||
                    !int.TryParse(row[1],out int frame)) continue;
                if(!list.TryGetValue(id,out var keys)) list[id]=keys=new List<byte>();
                if(keys.Count!=frame) continue;
                keys.Add((byte)((row[5]=="1" ? 2 : 0)+(row[6]=="1" ? 1 : 0)));
            }
            foreach(var entry in list)
                if(entry.Value.Count==Mathf.RoundToInt(all[entry.Key].length*30)+1)
                    contacts[entry.Key]=entry.Value.ToArray();
            Debug.Log("PG-Test voyage read boot timings for "+contacts.Count(x=>x!=null)+" clips");
        }

        PirateModel model;
        internal BladeContact EdgeContact=>model.Contact;
        internal float Sheathed=>DrawingSteel ? 1-Ramp(.692f,.752f,bare) : 0;
        Transform root,hips,spine,chest,head,neck;
        Dictionary<string,Transform> map;
        Transform[] joints;
        Vector3[] rest;
        Quaternion[] bind,source,striding;
        bool[] lower;
        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationClipPlayable[] tracks;
        int trackId,feetId,layer;
        float feetU,layerU;
        Vector3 fromHips;
        float mix,blendSeconds;
        bool fresh=true;
        bool releaseDigits;
        bool[] digit;
        int requested=-1,serial,consumed;
        int role;
        float persona,tempo;
        float clock,dt,age,duck;
        bool airborne;
        TaskAtSea action;
        CharacterHealth health;
        CrewReaction noise;
        Vector3 impact;
        internal int Id {get; private set;}
        internal float Progress {get; private set;}
        internal bool Active=>Id!=0;
        internal int Plants {get; private set;}
        internal float Drift {get; private set;}
        internal float Stretch {get; private set;}
        internal float Weight=>mix;
        internal float Crouch=>duck;
        // The undecided sailor still cradles the long arm at rest, as in the
        // original strapped kit. A stop or a turn is not a request to sling it.
        internal bool FreeCarry=>action is TaskAtSea.Walk or TaskAtSea.Ready &&
            drawnOn!=requested && !DrawingSteel && Id is not (38 or 39 or >=58 and <=70 or LiftChest or CarryChest or StowChest);
        internal bool KeepStock=>Id is 34 or 37 && !health.Dead && !DrawingSteel && drawnOn!=requested;
        internal int Footwork=>feetId;
        internal int LastSample {get; private set;}=-1;

        internal void Bind(PirateModel owner,int job)
        {
            model=owner;
            root=owner.Root;
            role=job;
            // Distinct crew clocks survive an off-screen interval or a wardrobe swap.
            persona=Mathf.Repeat(owner.Recruit*.618033989f+role*.371f+.119f,1);
            tempo=.925f+.15f*Mathf.Repeat(persona*8.53f,1);
            phase=persona;
            map=owner.Wardrobe.Clothes.Surface.bones.ToDictionary(b=>b.name);
            hips=map["Hips"]; spine=map["Spine"]; chest=map["UpperChest"];
            head=map["Head"]; neck=map["Neck"];
            headBasis=Quaternion.Inverse(head.rotation)*root.rotation;
            left=new Foot(map["LeftFoot"],-1);
            right=new Foot(map["RightFoot"],1);
            // Exclude sockets and all 12 bend drivers. They run once after the last grip.
            joints=map.Where(p=>!p.Key.Contains("Bend") && p.Value.IsChildOf(hips)).Select(x=>x.Value).ToArray();
            rest=new Vector3[joints.Length]; bind=new Quaternion[joints.Length];
            lower=new bool[joints.Length]; source=new Quaternion[joints.Length];
            striding=new Quaternion[joints.Length];
            digit=new bool[joints.Length];
            for(int i=0;i<joints.Length;i++)
            {
                var b=joints[i];
                digit[i]=b.parent && (b.parent.IsChildOf(map["RightHand"]) || b.parent.IsChildOf(map["LeftHand"]));
                b.GetLocalPositionAndRotation(out rest[i],out bind[i]);
                lower[i]=b==hips || b.IsChildOf(left.thigh) || b.IsChildOf(right.thigh);
            }
        }

        void Open()
        {
            var animator=GetComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("02U deck motion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output=AnimationPlayableOutput.Create(graph,"PirateMaster",animator);
            tracks=new AnimationClipPlayable[clips.Length];
            graph.Play();
        }

        void Sample(int id,float progress)
        {
            if(id==Id && StudyActive)
            {
                ReadMusket();
                return;
            }
            if(!graph.IsValid()) Open();
            var track=tracks[id];
            if(trackId!=id)
            {
                if(!track.IsValid())
                {
                    tracks[id]=track=AnimationClipPlayable.Create(graph,clips[id]);
                    track.SetApplyFootIK(false);
                    track.SetSpeed(0);
                }
                output.SetSourcePlayable(track);
                trackId=id;
            }
            StartArms.Sample(id,Mathf.Clamp01(progress)*clips[id].length,track,graph,map);
        }

        // A B cut and the full-body graph take turns driving the same
        // joints. Capture the visible pose before the outgoing graph
        // restores its bind transforms, in either direction.
        int cutExit=-2;
        Vector3 cutHip;
        Quaternion cutFacing;
        internal void FromCut()
        {
            cutExit=Time.frameCount;
            cutHip=root.parent.InverseTransformPoint(hips.position);
            cutFacing=Quaternion.Inverse(root.parent.rotation)*hips.rotation;
            fromHips=hips.localPosition;
            for(int i=0;i<joints.Length;i++) source[i]=joints[i].localRotation;
        }

        void OnDisable() { ResetInstruments(); atWheel=false; routeLength=0; tools?.Reset(); Release(); }
        void OnDestroy(){ tools?.Dispose(); if(graph.IsValid()) graph.Destroy(); }

        internal void Release()
        {
            if(Active)
            {
                for(int i=0;i<joints.Length;i++)
                    if(joints[i]) joints[i].SetLocalPositionAndRotation(rest[i],bind[i]);
                Id=feetId=Plants=0;
            }
            StudyActive=false;
            fresh=true;
            requested=-1;
            moving=false;
            stepAge=stopAge=travelled=pivot=speed=0;
            airTime=landTime=0;
            supported=false;
            sink=0;
        }

        // All input comes from the existing presentation snapshot. This class
        // never sends commands, advances a gameplay timer or displaces a root.
        internal void Prepare(TaskAtSea state,float time,float seconds,float since,float lowered,
            in CharacterHealth condition,in CrewReaction reaction,Vector3 hit)
        {
            requested=Time.frameCount;
            serial++;
            floorClip=0;
            BedFit=0;
            action=state; clock=time; dt=Mathf.Clamp(seconds,0,.16f);
            age=Mathf.Max(0,since);
            duck=Mathf.Clamp01(lowered/DeckLayout.CrouchDrop);
            health=condition; noise=reaction; impact=hit;
            SelectDeck();
            airborne=false;
        }
        internal void Jump(bool inAir) => airborne=inAir;
        internal void ResetTravel() => fresh=true;

        static float Ramp(float from,float to,float x) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,x));

        // Called between release of the last attached prop and this frame's
        // physical hand constraints. No driver-bone copy follows a successful sample.
        internal bool Render()
        {
            // A wardrobe inspection can prepare the next pose at the end
            // of a frame. Consume each prepared request once at most.
            if(serial==consumed || requested<Time.frameCount-1)
            {
                if(Active) Release();
                return false;
            }
            consumed=serial;
            StepOnDeck();
            layer=0;
            int id=Select(out float u);
            // The chest has a narrower cradle. Keep the same task clock
            // and choose the corresponding 02U fit before sampling plants.
            if(little && id is >=64 and <=66 && clips[LiftChest+(id-64)])
                id=LiftChest+(id-64);
            if(id==0 || !clips[id])
            {
                Release();
                return false;
            }
            if(!clips[layer]) layer=0;
            int next=layer==0 ? id : layer;
            bool wheel=id==58 && Id==58 && wheelChange==serial;
            bool enter=fresh || id!=Id || next!=feetId || wheel;
            // A continuous loading take crosses the three original stage IDs.
            // Do not crossfade back to the previous pose between stages.
            if(PrepareMusket(id) && !fresh && layer==0 && feetId==Id) enter=false;
            PrepareLanding(next);
            if(feetId==34 && next==37) GatherAfterStun();
            if(enter)
            {
                // Reload interruption frees the fingers immediately. Do not
                // blend in the transient relax pose that replaced the grip.
                releaseDigits=id==1 && Id is >=46 and <=49 or >=52 and <=54;
                blendSeconds=wheel ? .117f : Transition(Id,id);
                if(ladder && next is 10 or Down && Mathf.Abs((Quaternion.Inverse(deck.rotation)*root.forward).z)<.65f)
                    blendSeconds=.124f;
                bool leaving=cutExit==Time.frameCount;
                mix=leaving ? 0 : !Active || fresh ? 1 : 0;
                if(leaving)
                {
                    blendSeconds=id==22 ? .114f : Mathf.Clamp(blendSeconds,.093f,.157f);
                    var point=hips.parent.InverseTransformPoint(root.parent.TransformPoint(cutHip));
                    if((point-fromHips).sqrMagnitude<.86f*.86f)
                    {
                        fromHips=point;
                        source[System.Array.IndexOf(joints,hips)]=
                            Quaternion.Inverse(hips.parent.rotation)*root.parent.rotation*cutFacing;
                    }
                }
                if(mix<1 && !leaving)
                {
                    fromHips=hips.localPosition;
                    for(int i=0;i<joints.Length;i++) source[i]=joints[i].localRotation;
                }
                // The same kneel continues across the two treatment takes.
                // Keep the deck marks while the upper body changes action.
                if(fresh || feetId!=next && !(feetId==68 && next==69)) Plants=0;
            }
            fresh=false;
            Id=id; Progress=Mathf.Clamp01(u);
            feetId=next; feetU=layer==0 ? Progress : layerU;
            LastSample=Time.frameCount;
            if(layer>0)
            {
                // Keep the weight-bearing leg pair and pelvis from a distance
                // sample while the upper body follows an independent action.
                Sample(layer,feetU);
                var stepCentre=hips.localPosition;
                for(int i=0;i<joints.Length;i++)
                    if(lower[i]) striding[i]=joints[i].localRotation;
                Sample(id,Progress);
                hips.localPosition=stepCentre;
                for(int i=0;i<joints.Length;i++)
                    if(lower[i]) joints[i].localRotation=striding[i];
            }
            else if(id==39 && Progress>.87f) SettleCheer();
            else Sample(id,Progress);
            if(OnDeck)
            {
                var fall=Quaternion.AngleAxis(floorYaw,root.up);
                hips.SetPositionAndRotation(root.position+fall*(hips.position-root.position),fall*hips.rotation);
            }
            else
            {
                if(id is 68 or 69) Attend();
                if(id is 60 or 61) BraceBody();
                if(id==17) AcrossBelt();
                if(!StudyActive) Detail();
                Reactions();
            }
            if(next==1 && (left.finish>0 || right.finish>0))
            {
                // Gather onto the actual standing soles. Using a boot
                // mid-blend here would preserve the raised heel of a kneel.
                left.returnPose=new Pose(left.ankle.position,left.ankle.rotation);
                right.returnPose=new Pose(right.ankle.position,right.ankle.rotation);
            }
            if(mix<1)
            {
                mix=Mathf.Min(1,mix+dt/blendSeconds);
                float t=Ramp(0,1,mix);
                hips.localPosition=Vector3.Lerp(fromHips,hips.localPosition,t);
                for(int i=0;i<joints.Length;i++)
                    if(!releaseDigits || !digit[i])
                        joints[i].localRotation=Quaternion.Slerp(source[i],joints[i].localRotation,t);
            }
            if(OnDeck) { Plants=0; sink=Stretch=Drift=0; SettleFallingFeet(); }
            else CorrectFeet();
            if(id==59) Lookout();
            if(liftStamp==serial) CarryParcel();
            if(!Observer) model.CheckSteel(this,action,age);
            return true;
        }

        static float Transition(int from,int to) =>
            from==34 && to==37 ? .158f :
            from is 68 or 69 && to is 1 or 2 or 3 or 4 or 6 or 7 or 8 or Turn or TurnL ? .384f :
            to switch
        {
            6 or 11 or Turn or TurnL or 10 or Down=>.074f,
            18 or 19 or 20 or 21 or 23 or 24 or 25 or 26 or 27 or 28=>.071f,
            31 or 32 or 33 or 34=>.059f,
            FlinchL or WoundL=>.059f,
            35 or 36=>.085f,
            38 or 39=>.154f,
            64 or 66 or LiftChest or StowChest=>.046f,
            65 or CarryChest=>.073f,
            67 or 70=>.115f,
            1=>.19f,
            2 or 3 or 4 or 5 or 7 or SideL or 8=>.115f,
            _=>.095f
        };

        int Select(out float u)
        {
            stride=0;
            u=0;
            int response=Response(out u);
            if(response>0) return response;
            if(health.Disabled) return 0;
            int station=Station(out u);
            if(station>0) return station;
            int weapon=Combat(out u);
            if(weapon>0 && clips[weapon]) return weapon;
            layer=0;
            stride=0;
            switch(action)
            {
                case TaskAtSea.Ready:
                case TaskAtSea.Walk:
                    return Locomotion(out u);
                default:return 0;
            }
        }

        void Detail()
        {
            // Roll and pitch are measured relative to gravity on this hull.
            // The camera stays in the original ship frame. Only the body counters.
            float style=role switch { 1 or 2=>1.25f,4 or 7=>.71f,5=>.54f,6=>1.14f,_=>1 };
            float breath=Mathf.Sin(1.72f*clock*tempo+persona*6.283f);
            float focus=1-Mathf.InverseLerp(1.3f,4.7f,speed);
            float sway=Mathf.Clamp(-gravity.x*25,-4,4);
            float pitch=Mathf.Clamp(gravity.z*24,-4,4);
            float roll=sway+style*focus*(persona-.5f)*2;
            float lean=pitch+style*(.8f+.38f*breath)+(role==5 ? -1.9f : 0);
            void Balance(Transform joint,float amount)
            {
                joint.rotation=Quaternion.AngleAxis(roll*amount,root.forward)*
                    Quaternion.AngleAxis(lean*amount,root.right)*joint.rotation;
            }
            Balance(hips,.22f); Balance(spine,.37f); Balance(chest,.41f);
            float look=Mathf.Sin(clock*.86f*tempo+persona*19f);
            float glance=focus*style*7*look*Mathf.Pow(Mathf.Abs(look),6);
            float lead=Mathf.Clamp(yawRate*.039f,-13,13)+glance;
            head.rotation=Quaternion.AngleAxis(lead*.63f,root.up)*head.rotation;
            neck.rotation=Quaternion.AngleAxis(lead*.37f,root.up)*neck.rotation;
            Balance(head,-.62f);
        }
    }
}
