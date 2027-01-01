using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    // One holder per equipped hand, shared by the tools. The crew rig
    // supplies its own fingers. Only the camera needs a separate sleeve.
    internal sealed class HeldToolView
    {
        readonly Transform grip,fist;
        readonly Camera eyes;
        readonly MeshFilter model;
        readonly Material paint;
        readonly MeshRenderer sleeve;
        readonly MaterialPropertyBlock arm;
        readonly Quaternion mount;
        readonly Vector3 socket;
        Transform compassHand;
        internal Transform Needle { get; private set; }
        static readonly Vector3 CuffPivot=new(.031f,.068f,-.031f);
        static readonly Vector3 CuffAxis=new Vector3(.18f,.77f,-.61f).normalized;
        Quaternion palm;
        int coatStyle=-1;
        Light lamp;
        internal Item Kind { get; private set; }
        internal bool Lit=>lamp && lamp.isActiveAndEnabled;

        internal HeldToolView(Transform parent,Material material)
        {
            paint=material;
            grip=new GameObject("Hand tool").transform;
            grip.SetParent(parent,false);
            grip.localScale=Vector3.one/parent.lossyScale.x;
            model=grip.gameObject.AddComponent<MeshFilter>();
            grip.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            grip.gameObject.SetActive(false);
        }

        internal HeldToolView(Camera camera,int face):this(camera.transform,FirearmView.HandMaterial(face,true))
        {
            eyes=camera;
            fist=FirearmView.Mount("Cutlasses/Grip",grip,paint);
            mount=fist.localRotation;
            socket=fist.localPosition;
            sleeve=fist.Find("Body").GetComponent<MeshRenderer>();
            arm=new MaterialPropertyBlock();
            var body=grip.GetComponent<MeshRenderer>();
            body.shadowCastingMode=ShadowCastingMode.Off;
            body.receiveShadows=false;
            grip.gameObject.layer=sleeve.gameObject.layer=LayerMask.NameToLayer("UI");
        }

        Transform CompassPart(string name,Mesh mesh)
        {
            var part=new GameObject(name).transform;
            part.SetParent(grip,false);
            part.gameObject.layer=grip.gameObject.layer;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var surface=part.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial=paint;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            surface.receiveShadows=false;
            return part;
        }

        internal bool PalmVisible=>compassHand && compassHand.gameObject.activeInHierarchy;

        internal void Select(Item kind)
        {
            if(Kind==kind) return;
            Kind=kind;
            if(kind!=Item.Empty) model.sharedMesh=HandToolMesh.For(kind);
            bool compass=kind==Item.Compass;
            if(compass && !Needle)
            {
                Needle=CompassPart("North needle",HandToolMesh.Needle);
                if(eyes) compassHand=CompassPart("Open palm",Shipwright.JackalRig.CompassPalm);
            }
            if(Needle) Needle.gameObject.SetActive(compass);
            bool lantern=kind==Item.Lantern;
            if(lantern && !lamp)
            {
                lamp=new GameObject("Flame").AddComponent<Light>();
                lamp.transform.SetParent(grip,false);
                lamp.transform.localPosition=HandToolMesh.Flame;
                lamp.color=new Color(1,.69f,.32f);
                lamp.intensity=eyes ? 3.5f : 1.15f;
                lamp.range=6;
            }
            if(lamp) lamp.enabled=lantern;
            if(fist)
            {
                if(compassHand) compassHand.gameObject.SetActive(compass);
                paint.SetFloat("_OpenPalm",compass ? 1 : 0);
                palm=kind switch {
                    Item.Compass=>Quaternion.FromToRotation(CuffAxis,Shipwright.JackalRig.CompassForearm),
                    Item.Lantern=>Quaternion.LookRotation(Vector3.left,Vector3.back),
                    _=>Quaternion.Euler(-90,0,0)
                };
                var shift=compass ? Shipwright.HandShape.Compass.wrist-palm*CuffPivot : Vector3.zero;
                fist.SetLocalPositionAndRotation(socket+shift,palm*mount);
            }
            grip.gameObject.SetActive(kind!=Item.Empty);
        }

        // The dial moves with the hand. A clockwise turn of the viewer
        // moves north counterclockwise on the dial, even at a steep look angle.
        internal void SetBearing(float degrees) => Needle.localRotation=Quaternion.Euler(0,-degrees,0);

        internal void Carry(Item kind,Vector3 point,Quaternion turn,Vector3 east)
        {
            Select(kind);
            grip.SetPositionAndRotation(point,turn);
            if(kind==Item.Compass)
            {
                // Intersect the tilted face with the north-south vertical plane.
                // The tip's horizontal projection stays north as either deck rolls.
                Needle.rotation=Quaternion.LookRotation(Vector3.Cross(east,grip.up),grip.up);
            }
        }

        internal void Move(Item kind,float fov,ulong attire,in HandMotion gait)
        {
            Select(kind);
            if(kind==Item.Empty) return;
            Shipwright.JackalRig.DressGrip(paint,attire,ref coatStyle);
            float half=Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*Mathf.Min(1,eyes.aspect/(16f/9));
            if(kind==Item.Compass)
            {
                var position=new Vector3(.124f,-.093f,.055f+.190f/half);
                grip.SetLocalPositionAndRotation(position+.4f*gait.Offset,Quaternion.Euler(-54,17,0));
                return;
            }
            bool lantern=kind==Item.Lantern;
            var point=lantern ? new Vector3(.278f,.032f,.09f+.38f/half) : new Vector3(.225f,-.125f,.09f+.30f/half);
            var angle=lantern ? new Vector3(0,-8,0) : new Vector3(16,-42,7);
            grip.SetLocalPositionAndRotation(point+.55f*gait.Offset,Quaternion.Euler(angle+.55f*gait.Angle));
        }

        // Fit the wrist in world space after the camera follows the head.
        internal void PoseArm()
        {
            if(Kind==Item.Empty) return;
            bool compass=Kind==Item.Compass;
            var wrist=grip.TransformPoint(compass ? Shipwright.HandShape.Compass.wrist : palm*CuffPivot);
            var axis=grip.TransformDirection(palm*CuffAxis);
            var eye=eyes.transform;
            var reach=eye.TransformPoint(.36f,-.34f,.12f)-wrist;
            var line=compass ? axis : Vector3.RotateTowards(axis,reach.normalized,55*Mathf.Deg2Rad,0);
            FirearmView.PoseArm(arm,wrist,axis,axis,wrist+.305f*line,
                eye.TransformPoint(FirearmView.CameraShoulder(1)),1,sword:true);
            sleeve.SetPropertyBlock(arm);
        }

        internal void Dispose()
        {
            if(grip) Object.Destroy(grip.gameObject);
            if(eyes) Object.Destroy(paint);
        }
    }
}
