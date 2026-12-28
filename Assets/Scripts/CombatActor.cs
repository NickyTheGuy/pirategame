using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    // Dress and re-pose the existing playable skeleton. Only the visible prop is
    // exchanged. A costume or camera change must never start the move again.
    internal sealed partial class CombatActor
    {
        readonly Transform parent;
        readonly PirateModel[] models=new PirateModel[2];
        readonly Dictionary<int,Transform> props=new();
        readonly Transform hand;
        internal readonly Transform Grip;
        internal PirateModel Model {get;private set;}
        internal JackalRig Rig=>Model.Wardrobe;
        internal string Name {get;private set;}
        internal int Face {get;private set;}
        internal int Suit {get;private set;}
        internal int Grade;
        internal Transform Head,Chest,Right,Left,Shoulder,OffShoulder,Elbow,OffElbow;
        internal Transform Pad,OffPad;
        internal float Span,OffSpan;
        Transform collar,offCollar;
        Quaternion upperRest,offUpperRest,lowerRest,offLowerRest;
        readonly Vector3[] shoulderRest=new Vector3[2];
        readonly Quaternion[][] rest=new Quaternion[2][];
        internal const int Looks=34;
        Transform shown;
        HandHold originalLeft,originalRight;
        static readonly string[] Roles={"Captain","Gunner","Shipwright","Rifleman"};
        static readonly string[] Grades={"Service","Fine","Officer"};
        internal string GradeName=>Grades[Grade];

        internal CombatActor(Transform parent,int suit,int face)
        {
            this.parent=parent;
            Grip=new GameObject("Rehearsal weapon").transform;
            Grip.SetParent(parent,false);
            hand=new GameObject("Hand frame").transform;
            hand.SetParent(parent,false);
            Dress(suit,face);
        }

        internal void Dress(int suit,int face)
        {
            Suit=(suit+Looks)%Looks; Face=(face+8)%8;
            bool enemy=Suit>=10;
            int slot=enemy ? 1 : 0;
            if(Model!=null && Model!=models[slot]) Model.Root.gameObject.SetActive(false);
            if(models[slot]==null)
                models[slot]=enemy ? new PirateModel(PirateModel.British(PatrolRange.WatchRole.Gunner),parent,
                    2,duty:PatrolRange.WatchRole.Gunner) : new PirateModel(PirateModel.Player,parent);
            bool changed=Model!=models[slot];
            Model=models[slot];
            Model.Root.gameObject.SetActive(true);
            var identity=Rig.Clothes.Library.identities[Face].id;
            if(enemy)
            {
                string fleet=Suit<22 ? "British" : "Spanish";
                string role=Roles[(Suit-10)%4];
                int tier=((Suit-10)/4)%3;
                if(!Model.Kit.Assign(fleet,role,tier*3+1,identity)) throw new System.InvalidOperationException(role);
                Name=fleet+" "+role+" "+(tier+1);
            }
            else
            {
                var bag=Inventory.Sailor();
                bag.Issue((byte)(Suit+1));
                Model.Dress(15,0,bag.Attire,Face);
                Name=WardrobeItems.Label((byte)(Suit+1));
            }
            Name+="  /  "+identity;
            if(!changed) return;
            var bones=Rig.Clothes.Surface.bones;
            Transform Bone(string name)=>System.Array.Find(bones,t=>t.name==name);
            Pad=Bone("RightMiddleDistal"); OffPad=Bone("LeftMiddleDistal");
            Head=Bone("Head"); Chest=Bone("UpperChest");
            Right=Bone("RightFoot"); Left=Bone("LeftFoot");
            Shoulder=Bone("RightUpperArm"); OffShoulder=Bone("LeftUpperArm");
            Elbow=Bone("RightLowerArm"); OffElbow=Bone("LeftLowerArm");
            collar=Bone("RightShoulder"); offCollar=Bone("LeftShoulder");
            if(rest[slot]==null) shoulderRest[slot]=Shoulder.localPosition;
            var neutral=rest[slot]??=new[]{Shoulder.localRotation,OffShoulder.localRotation,Elbow.localRotation,OffElbow.localRotation};
            upperRest=neutral[0]; offUpperRest=neutral[1];
            lowerRest=neutral[2]; offLowerRest=neutral[3];
            Span=Vector3.Distance(Shoulder.position,Elbow.position)+Vector3.Distance(Elbow.position,Rig.PalmAt(true));
            OffSpan=Vector3.Distance(OffShoulder.position,OffElbow.position)+Vector3.Distance(OffElbow.position,Rig.PalmAt(false));
        }

        // These meshes and maps were read from local studies at runtime.
        // The shared wardrobe and standard weapons remain owned by Resources.
        internal void Dispose()
        {
            foreach(var pair in props)
            {
                if(pair.Key<(int)Weapon.Rapier*3) continue;
                foreach(var part in pair.Value.GetComponentsInChildren<MeshFilter>(true))
                {
                    var paint=part.GetComponent<MeshRenderer>().sharedMaterial;
                    if(paint.mainTexture && paint.mainTexture.name=="Rehearsal study") Object.Destroy(paint.mainTexture);
                    Object.Destroy(paint);
                    Object.Destroy(part.sharedMesh);
                }
            }
        }

        void Equip(Weapon tool)
        {
            int id=(int)tool*3+Grade;
            if(!props.TryGetValue(id,out var prop))
            {
                prop=new GameObject(tool.ToString()).transform;
                prop.SetParent(Grip,false);
                if(tool>=Weapon.Rapier) CombatStudies.Mount(prop,tool,Grade);
                else if(tool==Weapon.Bottle)
                {
                    var glass=Object.Instantiate(Resources.Load<GameObject>("Goods/RumBottle"),prop,false);
                    glass.transform.localPosition=Vector3.down*.197f;
                }
                else
                {
                    Item item=tool switch {
                        Weapon.Musket=>Grade==0 ? Item.Musket : Grade==1 ? Item.FineMusket : Item.OfficerMusket,
                        Weapon.Pistol=>WeaponKit.PistolAt(Grade+1),
                        _=>Grade==0 ? Item.Cutlass : Grade==1 ? Item.FineCutlass : Item.OfficerCutlass };
                    var weapon=WeaponKit.Mount(item,prop,false);
                    if(tool==Weapon.Pistol) weapon.transform.localScale=Vector3.one*WeaponKit.PistolScale;
                }
                props.Add(id,prop);
            }
            if(shown==prop) return;
            if(shown) shown.gameObject.SetActive(false);
            shown=prop; prop.gameObject.SetActive(true);
        }

        // Let the collar follow the wrist before limiting the hand to arm's length.
        static void LeadShoulder(Transform collar,Transform shoulder,Vector3 wrist,float span)
        {
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1.09f,(wrist-shoulder.position).magnitude/span));
            var reach=Quaternion.FromToRotation(shoulder.position-collar.position,wrist-collar.position);
            collar.rotation=Quaternion.RotateTowards(Quaternion.identity,reach,32*lift)*collar.rotation;
        }

        static Vector3 Limit(Vector3 shoulder,Vector3 wrist,float span) =>
            shoulder+Vector3.ClampMagnitude(wrist-shoulder,span*.996f)-wrist;


        // The reach solve can move a hilt. Turn the other weapon about its
        // *seated wrist* to meet the resulting point without stretching either arm.
        internal Vector3 Edge(float metres)
        {
            float rise=Grade==0 ? .0371f : Grade==1 ? .0641f : .0774f;
            return Grip.TransformPoint(0,rise*metres*metres/.49f,metres);
        }

        internal void Intercept(Vector3 point,float weight,Vector3 elbow)
        {
            if(weight<=0) return;
            var wrist=Rig.PalmAt(true);
            Vector3 offset=Grip.InverseTransformPoint(wrist);
            Vector3 target=point-wrist;
            float along=Mathf.Clamp(offset.z+Mathf.Sqrt(Mathf.Max(.001f,
                target.sqrMagnitude-offset.x*offset.x-offset.y*offset.y)),.095f,.663f);
            var arc=Quaternion.FromToRotation(Edge(along)-wrist,target);
            var correction=Quaternion.Slerp(Quaternion.identity,arc,weight);
            Grip.SetPositionAndRotation(wrist+correction*(Grip.position-wrist),correction*Grip.rotation);
            Rig.JoinWeapon(true,HandHold.Sword(Grip,true));
            Shoulder.localRotation=upperRest; Elbow.localRotation=lowerRest;
            Rig.EndRehearsal(elbow);
        }

        internal void Sample(in CombatMotion.Pose pose)
        {
            bool visible=pose.Tool!=Weapon.Empty;
            if(Model.Root.gameObject.activeSelf!=visible) Model.Root.gameObject.SetActive(visible);
            if(Grip.gameObject.activeSelf!=visible) Grip.gameObject.SetActive(visible);
            if(!visible) return;
            Equip(pose.Tool);
            var frame=pose.Facing;
            Model.Root.SetPositionAndRotation(pose.Root,frame);
            Rig.BeginRehearsal(pose);
            Shoulder.localPosition=shoulderRest[Suit>=10 ? 1 : 0];
            Shoulder.localRotation=upperRest; OffShoulder.localRotation=offUpperRest;
            Elbow.localRotation=lowerRest; OffElbow.localRotation=offLowerRest;
            hand.SetPositionAndRotation(pose.At(pose.Steel.Grip),frame*pose.Steel.Turn);
            if(pose.Air>0) Grip.SetPositionAndRotation(pose.At(pose.Thrown),frame*pose.Spin);
            else Grip.SetPositionAndRotation(hand.position,hand.rotation);
            HandHold right=pose.Tool switch {
                Weapon.Pistol=>new HandHold(HandShape.Pistol,hand),
                Weapon.Musket=>new HandHold(HandShape.Musket,hand),
                Weapon.Bottle=>HandHold.Wrapped(hand.position,hand.rotation,true),
                _=>HandHold.Sword(hand,true) };
            if(pose.Release>0)
            {
                right.open=pose.Release;
                right.load=Mathf.Max(right.load,pose.Release);
            }
            HandHold left;
            if(pose.Tool==Weapon.Musket)
            {
                left=new HandHold(HandShape.Support,hand);
                left.wrist+=hand.forward*(pose.Support-.349f);
            }
            else if(pose.Tool==Weapon.Pike)
                left=HandHold.Wrapped(hand.position+hand.forward*.496f,hand.rotation*Quaternion.Euler(90,0,0),false);
            else
            {
                left=HandHold.Wrapped(pose.At(pose.Palm),frame*Quaternion.Euler(14,-15,-30),false);
                left.open=pose.Open;
            }
            LeadShoulder(collar,Shoulder,right.wrist,Span);
            LeadShoulder(offCollar,OffShoulder,left.wrist,OffSpan);
            bool pole=pose.Tool is Weapon.Pike or Weapon.Musket;
            Vector3 move=Limit(Shoulder.position,right.wrist,Span);
            if(pole)
            {
                // Alternately project both grips onto their reachable spheres,
                // preserving their separation along the rigid stock or haft.
                for(int i=0;i<5;i++)
                {
                    move+=Limit(OffShoulder.position,left.wrist+move,OffSpan);
                    move+=Limit(Shoulder.position,right.wrist+move,Span);
                }
                left.wrist+=move;
            }
            else
            {
                // A balancing hand can yield instead of locking the elbow
                // against the reach limit and then snapping back.
                var reach=left.wrist-OffShoulder.position;
                float t=Mathf.Clamp01((reach.magnitude/OffSpan-.78f)/.30f);
                if(t>0) left.wrist=OffShoulder.position+reach.normalized*(OffSpan*(.78f+.15f*t*(2-t)));
            }
            right.wrist+=move;
            if(pose.Air==0) Grip.position+=move;
            originalRight=right; originalLeft=left;
            Rig.JoinWeapon(true,right);
            Rig.JoinWeapon(false,left);
            Rig.EndRehearsal(pose.Elbow);
        }
    }
}
