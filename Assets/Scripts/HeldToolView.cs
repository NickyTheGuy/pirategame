using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    // One holder per equipped hand, shared by the two tools. The crew rig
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
            sleeve=fist.Find("Body").GetComponent<MeshRenderer>();
            arm=new MaterialPropertyBlock();
            var body=grip.GetComponent<MeshRenderer>();
            body.shadowCastingMode=ShadowCastingMode.Off;
            body.receiveShadows=false;
            grip.gameObject.layer=sleeve.gameObject.layer=LayerMask.NameToLayer("UI");
        }

        internal void Select(Item kind)
        {
            if(Kind==kind) return;
            Kind=kind;
            if(kind!=Item.Empty) model.sharedMesh=HandToolMesh.For(kind);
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
                // The thumb follows the handle, across the bail or up the shaft.
                palm=lantern ? Quaternion.LookRotation(Vector3.left,Vector3.back) : Quaternion.Euler(-90,0,0);
                fist.localRotation=palm*mount;
            }
            grip.gameObject.SetActive(kind!=Item.Empty);
        }

        internal void Carry(Item kind,Vector3 point,Quaternion turn)
        {
            Select(kind);
            grip.SetPositionAndRotation(point,turn);
        }

        internal void Move(Item kind,float fov,ulong attire,in HandMotion gait)
        {
            Select(kind);
            if(kind==Item.Empty) return;
            Shipwright.JackalRig.DressGrip(paint,attire,ref coatStyle);
            float half=Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*Mathf.Min(1,eyes.aspect/(16f/9));
            bool lantern=kind==Item.Lantern;
            var point=lantern ? new Vector3(.278f,.032f,.09f+.38f/half) : new Vector3(.225f,-.125f,.09f+.30f/half);
            var angle=lantern ? new Vector3(0,-8,0) : new Vector3(16,-42,7);
            grip.SetLocalPositionAndRotation(point+.55f*gait.Offset,Quaternion.Euler(angle+.55f*gait.Angle));
        }

        // Fit the wrist in world space after the camera follows the head.
        internal void PoseArm()
        {
            if(Kind==Item.Empty) return;
            var wrist=grip.TransformPoint(palm*new Vector3(.031f,.068f,-.031f));
            var axis=grip.TransformDirection(palm*new Vector3(.18f,.77f,-.61f).normalized);
            var eye=eyes.transform;
            var reach=eye.TransformPoint(.36f,-.34f,.12f)-wrist;
            var line=Vector3.RotateTowards(axis,reach.normalized,55*Mathf.Deg2Rad,0);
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
