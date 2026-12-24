using PirateGame.Gunnery;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace PirateGame
{
    // Share a grip between finishes. Muskets use a separate two-handed pose.
    internal sealed class FirearmView
    {
        readonly Camera eyes;
        readonly bool firstPerson;
        readonly Transform root, sleeve, left;
        Transform grip;
        readonly Vector3 sleevePosition, sleeveScale, leftPosition, leftScale;
        readonly Material finish;
        readonly GunEffects effects;
        Transform model, cock, steel;
        Quaternion cockRest, steelRest;
        Item shown;
        float lastShot=-10, raised, draw;
        internal bool Visible=>root.gameObject.activeSelf;
        internal Item Shown=>shown;

        public FirearmView(Camera camera,Transform sailor,Transform parent)
        {
            eyes=camera;
            firstPerson=!sailor;
            root=new GameObject("Firearm grip").transform;
            root.SetParent(firstPerson ? camera.transform : sailor,false);
            if(sailor)
            {
                foreach(Transform part in sailor)
                    if(part.name=="Sleeve")
                    {
                        if(part.localPosition.x>0) sleeve=part;
                        else left=part;
                    }
                if(left)
                {
                    leftPosition=left.localPosition;
                    leftScale=left.localScale;
                }
                if(sleeve)
                {
                    sleevePosition=sleeve.localPosition;
                    sleeveScale=sleeve.localScale;
                }
            }
            finish=new Material(Resources.Load<Shader>("Pistols/Flintlock"));
            finish.SetFloat("_InHand",firstPerson?1:0);
            var emitter=new GameObject("Powder and impact");
            emitter.transform.SetParent(parent,false);
            effects=emitter.AddComponent<GunEffects>();
            root.gameObject.SetActive(false);
        }

        Transform Mount(string name)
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
            if(model)
            {
                model.gameObject.SetActive(false);
                Object.Destroy(model.gameObject);
            }
            var name=ItemArt.FirearmAsset(kind);
            bool longArm=Stack.IsMusket(kind);
            var folder=longArm ? "Muskets/" : "Pistols/";
            if(!grip || longArm!=Stack.IsMusket(shown))
            {
                if(grip)
                {
                    grip.gameObject.SetActive(false);
                    Object.Destroy(grip.gameObject);
                }
                RestoreArms();
                grip=Mount(folder+(longArm && !firstPerson ? "GripFar" : "Grip"));
            }
            finish.SetTexture("_Grain",Resources.Load<Texture>(folder+name));
            model=Mount(folder+name+(firstPerson ? "" : "Far"));
            cock=model.Find("Cock");
            steel=model.Find("Steel");
            if(cock) cockRest=cock.localRotation;
            if(steel) steelRest=steel.localRotation;
            shown=kind;
            lastShot=-10;
            draw=0;
        }

        void RestoreArms()
        {
            if(sleeve)
            {
                sleeve.localPosition=sleevePosition;
                sleeve.localScale=sleeveScale;
                sleeve.localRotation=Quaternion.identity;
            }
            if(left)
            {
                left.localPosition=leftPosition;
                left.localScale=leftScale;
                left.localRotation=Quaternion.identity;
            }
        }

        static float Length(Item kind)=>kind switch {
            Item.Musket=>1.155f, Item.FineMusket=>1.106f, Item.OfficerMusket=>1.140f,
            Item.Flintlock=>.374f, Item.FineFlintlock=>.405f, _=>.432f
        };

        internal void Strike(PistolSurface surface,Vector3 hit,Vector3 normal)
        {
            if(surface!=PistolSurface.Air) effects.BayonetImpact(surface,hit,normal);
        }

        internal void Fire(Item kind,Vector3 eye,Vector3 aim,PistolSurface surface,Vector3 hit,Vector3 normal)
        {
            lastShot=Time.time;
            var muzzle=Visible && kind==shown ? root.TransformPoint(0,Stack.IsMusket(kind) ? .035f : .076f,Length(kind)) : eye+aim*.68f;
            effects.FirearmShot(muzzle,aim,surface,hit,normal,Stack.IsMusket(kind));
        }

        internal void Draw(Item kind,bool spent,float remaining,float thrust,float pitch,Ocean.Frame sea,bool sight)
        {
            effects.DrawPistol(eyes.transform,sea);
            if(kind==Item.Empty)
            {
                if(Visible)
                {
                    root.gameObject.SetActive(false);
                    RestoreArms();
                    draw=raised=0;
                }
                return;
            }
            if(kind!=shown) Swap(kind);
            if(!Visible) root.gameObject.SetActive(true);
            float age=Time.time-lastShot;
            float kick=Mathf.Clamp01(age*23)*Mathf.Exp(-Mathf.Max(0,age-.047f)*10);
            float cycle=1-remaining/DeckSession.ReloadTime(kind);
            float reload=Mathf.SmoothStep(0,1,Mathf.Min(cycle*4,(1-cycle)*4));
            float tilt=reload*Mathf.Sin(cycle*Mathf.PI);
            float settle=.003f*Mathf.Sin(sea.Time*2.1f);
            draw=Mathf.MoveTowards(draw,1,Time.deltaTime*5);
            float lift=Mathf.SmoothStep(1,0,draw);
            raised=Mathf.MoveTowards(raised,sight && remaining==0 && thrust==0 ? 1 : 0,Time.deltaTime*6);
            if(Stack.IsMusket(kind))
                LongArm(pitch,settle,cycle,reload,tilt,lift,kick,thrust);
            else if(firstPerson)
            {
                float offset=Mathf.Min(1,eyes.aspect/1.45f);
                root.localPosition=Vector3.Lerp(new Vector3(.249f*offset,-.241f,.397f),
                    new Vector3(.021f,-.118f,.442f),raised)+
                    new Vector3(-.08f*tilt,settle-.17f*lift-.032f*reload+.022f*kick,-.052f*kick-.067f*tilt);
                root.localRotation=Quaternion.Euler(Mathf.Lerp(-7,-2,raised)+lift*42-kick*16-tilt*37,
                    Mathf.Lerp(-19*offset,-2,raised)-26*tilt,Mathf.Lerp(-11,0,raised)+57*tilt+kick*4);
            }
            else
            {
                var shoulder=new Vector3(.31f,1.29f,0);
                root.localRotation=Quaternion.Euler(pitch-10+lift*54-kick*17+33*tilt,-7,23*tilt);
                var forward=root.localRotation*Vector3.forward;
                root.localPosition=shoulder+forward*(.54f-.03f*kick);
                if(sleeve)
                {
                    sleeve.localPosition=shoulder+forward*.13f;
                    sleeve.localScale=new Vector3(.14f,.36f,.16f);
                    sleeve.localRotation=Quaternion.FromToRotation(Vector3.up,forward);
                }
            }
            float fallen=spent || age<.1f ? 1 : 0;
            if(remaining>0) fallen=1-Mathf.SmoothStep(0,1,(cycle-.66f)*5);
            // Local FBX axes differ by import convention. Rotate around the grip's transverse axis.
            if(cock) cock.localRotation=Quaternion.AngleAxis(fallen*23,Quaternion.Inverse(model.localRotation)*Vector3.right)*cockRest;
            if(steel) steel.localRotation=Quaternion.AngleAxis(fallen*54,Quaternion.Inverse(model.localRotation)*Vector3.right)*steelRest;
        }

        // The same pulse as the authoritative contact tick, followed by a slower recovery.
        void LongArm(float pitch,float settle,float cycle,float reload,float tilt,float lift,float kick,float thrust)
        {
            float age=DeckSession.ThrustSeconds-thrust;
            float jab=Mathf.SmoothStep(0,1,age/DeckSession.ContactDelay)*Mathf.SmoothStep(0,1,thrust/.41f);
            float lever=reload*Mathf.Sin(4*Mathf.PI*cycle);
            if(firstPerson)
            {
                float offset=Mathf.Min(1,eyes.aspect/1.45f);
                var rest=new Vector3(.244f*offset,-.215f,.279f);
                var sight=new Vector3(.003f,-.131f,.242f);
                var gripPoint=Vector3.Lerp(rest,sight,raised);
                var angles=Vector3.Lerp(new Vector3(-4,-26*offset,22),new Vector3(-2.12f,0,0),raised);
                gripPoint=Vector3.Lerp(gripPoint,new Vector3(.138f,-.133f,.433f),jab);
                angles=Vector3.Lerp(angles,new Vector3(-3.7f,-6.75f,-6),jab);
                root.localPosition=gripPoint+new Vector3(-.085f*tilt,settle-.19f*lift-.051f*reload+.022f*kick,
                    -.061f*kick+.052f*lever+.069f*tilt);
                root.localRotation=Quaternion.Euler(angles+new Vector3(lift*30-kick*11-tilt*38+lever*5,
                    -tilt*12,tilt*44+kick*3));
            }
            else
            {
                var rotation=Quaternion.Euler(pitch,0,0);
                root.localRotation=rotation*Quaternion.Euler(lift*37-kick*12-tilt*45+lever*6,
                    -8+4*jab-tilt*10,10+tilt*31);
                root.localPosition=new Vector3(.178f,1.27f,0)+rotation*
                    new Vector3(-.06f*jab,-.05f*reload+.07f*jab,.31f-.045f*kick+.247f*jab);
                // Upper arms connect the sailor's shoulders to the authored forearms.
                Connect(sleeve,new Vector3(.29f,1.25f,0),new Vector3(.169f,-.175f,-.204f));
                Connect(left,new Vector3(-.29f,1.25f,0),new Vector3(-.084f,-.23f,.195f));
            }
        }

        void Connect(Transform arm,Vector3 shoulder,Vector3 elbow)
        {
            if(!arm) return;
            var delta=root.localPosition+root.localRotation*elbow-shoulder;
            arm.localPosition=shoulder+delta*.5f;
            arm.localScale=new Vector3(.136f,delta.magnitude+.058f,.136f);
            arm.localRotation=Quaternion.FromToRotation(Vector3.up,delta);
        }

        internal void Dispose()
        {
            if(root) Object.Destroy(root.gameObject);
            if(effects) Object.Destroy(effects.gameObject);
            Object.Destroy(finish);
        }
    }
}
