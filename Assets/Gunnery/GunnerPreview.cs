using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame.Gunnery
{
    [DefaultExecutionOrder(-100)]
    public sealed class GunnerPreview : MonoBehaviour
    {
        readonly GunCycle cycle = new();
        Camera eyes;
        DeckSession session;
        Transform carriage, pivot, ball, rammer, charge, target;
        Material paint;
        Light flash;
        GunEffects effects;
        Transform scar;
        float hitTime=-10;
        bool usingGun, near;
        Transform platform;
        Canvas reticle;
        RectTransform dotRect;
        Texture2D dot;
        float walkFov;
        Pose walkView;
        float resultUntil;
        string result;
        float reach;


#if UNITY_EDITOR
        const string Menu = "Pirate Game/Gunnery Preview";
        [UnityEditor.MenuItem(Menu)]
        static void TogglePreview()
        {
            bool active = !UnityEditor.SessionState.GetBool(Menu,false);
            UnityEditor.SessionState.SetBool(Menu,active);
            UnityEditor.Menu.SetChecked(Menu,active);
            Debug.Log("Gunnery preview " + (active ? "enabled" : "disabled") + " for next Play.");
        }

        [UnityEditor.MenuItem(Menu,true)]
        static bool CheckMenu()
        {
            UnityEditor.Menu.SetChecked(Menu,UnityEditor.SessionState.GetBool(Menu,false));
            return !Application.isPlaying;
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            bool requested=System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a=="-gunnerPreview");
#if UNITY_EDITOR
            requested |= UnityEditor.SessionState.GetBool(Menu,false);
#endif
            if (Application.isBatchMode || !requested || System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-server")) return;
            new GameObject("Gunnery preview").AddComponent<GunnerPreview>();
        }

        IEnumerator Start()
        {
            while (!NetworkManager.Singleton || !(session=NetworkManager.Singleton.GetComponent<DeckSession>())) yield return null;
            if (NetworkManager.Singleton.IsServer) yield break;
            while (session && !session.Playing) yield return null;
            eyes = Camera.main;
            if (!session || !eyes) yield break;
            paint = Resources.Load<Material>("DeckPaint");
            BuildGun();
            var fx=new GameObject("Cannon smoke and impacts");
            fx.transform.SetParent(transform,false);
            effects=fx.AddComponent<GunEffects>();
            BuildReticle();
            ball = Part("Round shot", transform, Vector3.zero, Vector3.one*.24f, "191826", true);
            ball.gameObject.SetActive(false);
            target = new GameObject("Practice buoy").transform;
            target.SetParent(transform);
            target.position = GunCycle.Target;
            Part("Backboard",target,Vector3.zero,new(.32f,2.7f,3.3f),"743920");
            for (int i=0;i<3;i++)
            {
                float d = 2.55f-i*.79f;
                Part("Bullseye",target,new(-.18f-i*.035f,0,0),new(.075f,d,d),i==1?"FFE2AB":"D13426",true);
            }
            Part("Float",target,new(0,-1.24f,0),new(2,.5f,4),"E8993A");
            scar=Part("Shot hole",target,Vector3.zero,new(.055f,.44f,.44f),"261612",true);
            scar.gameObject.SetActive(false);
        }

        Transform Part(string label,Transform parent,Vector3 pos,Vector3 size,string hex,bool round=false,
            PrimitiveType shape=PrimitiveType.Cube)
        {
            var t=GameObject.CreatePrimitive(round?PrimitiveType.Sphere:shape).transform;
            Destroy(t.GetComponent<Collider>());
            t.name=label;
            t.SetParent(parent,false);
            t.localPosition=pos;
            t.localScale=size;
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            var renderer=t.GetComponent<Renderer>();
            renderer.sharedMaterial=paint;
            var props=new MaterialPropertyBlock();
            props.SetColor("_BaseColor",color);
            renderer.SetPropertyBlock(props);
            return t;
        }

        void Update()
        {
            if (!target) return;
            if (!session || !session.Playing)
            {
                Release();
                Destroy(gameObject);
                if (session) Launch();
                return;
            }
            reticle.enabled=usingGun && !session.InMenu;
            if (session.InMenu) return;
            var p=eyes.transform.position-GunCycle.Station;
            near=new Vector2(p.x,p.z).magnitude<2 && p.y<1.95f;
            var k=Keyboard.current;
            var m=Mouse.current;
            bool input=Application.isFocused && k!=null && m!=null && Cursor.lockState==CursorLockMode.Locked;
            if (Application.isFocused && k!=null && k.eKey.wasPressedThisFrame)
            {
                if (usingGun) Release();
                else if (near && input) Take();
            }
            if (usingGun && Application.isFocused && !input && m!=null && m.leftButton.wasPressedThisFrame)
                Cursor.lockState=CursorLockMode.Locked;
            float dt=Time.deltaTime;
            if (usingGun && input && cycle.Ready)
            {
                cycle.Aim(m.delta.ReadValue() * .002f,1);
                cycle.Aim(new(k.rightArrowKey.ReadValue()-k.leftArrowKey.ReadValue(),
                              k.upArrowKey.ReadValue()-k.downArrowKey.ReadValue()),dt);
            }
            var hit=cycle.Step(dt);
            if (hit!=GunCycle.Impact.None)
            {
                bool wood=hit==GunCycle.Impact.Wood;
                result=wood?"HIT":"SPLASH";
                resultUntil=Time.time+1.4f;
                effects.Impact(cycle.Position,cycle.Velocity,wood);
                if (wood)
                {
                    hitTime=Time.time;
                    scar.localPosition=cycle.Position-GunCycle.Target-Vector3.right*.30f;
                    scar.gameObject.SetActive(true);
                }
                Debug.Log("Gunnery "+result);
            }
            AnimateGun();
            if (usingGun && input && m.leftButton.wasPressedThisFrame) Shoot();
            ball.gameObject.SetActive(cycle.Flying);
            ball.position=cycle.Position;
            float age=Time.time-hitTime;
            float swing=Mathf.Sin(age*12)*Mathf.Exp(-age*3.2f);
            target.localRotation=Quaternion.Euler(0,0,-33*swing);
            target.position=GunCycle.Target+Vector3.right*(.57f*swing)+Vector3.down*(.26f*Mathf.Abs(swing));
        }

        void Shoot()
        {
            var mouth=pivot.position+pivot.forward*reach;
            if (!cycle.Ready || !cycle.Fire(mouth,pivot.rotation,Random.insideUnitCircle)) return;
            flash.transform.position=mouth;
            flash.intensity=65;
            effects.Fire(mouth,pivot.forward);
        }

        void OnGUI()
        {
            if (!target || !session || !session.Playing || session.InMenu) return;
            string text=usingGun?"Mouse / arrows aim    LMB fire    E leave":near?"E   Take cannon":"Cannon   •   Starboard, forward of mast";
            GUI.Box(new Rect(Screen.width/2-165,Screen.height-78,330,30),text);
            if (!usingGun) return;
            string state=cycle.Ready?"READY":$"Reloading {cycle.Remaining:0.0}s";
            GUI.Box(new Rect(Screen.width/2-165,Screen.height-48,330,30),
                $"Bearing {cycle.Traverse:+0;-0;0}°    Elevation {cycle.Elevation:0.0}°    {state}    {(Time.time<resultUntil?result:"")}");
        }


        void BuildReticle()
        {
            reticle=new GameObject("Aim dot",typeof(Canvas)).GetComponent<Canvas>();
            reticle.transform.SetParent(transform,false);
            reticle.renderMode=RenderMode.ScreenSpaceCamera;
            reticle.worldCamera=eyes;
            reticle.planeDistance=eyes.nearClipPlane+.01f;
            var image=new GameObject("White centre",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
            dotRect=image.rectTransform;
            dotRect.SetParent(reticle.transform,false);
            image.raycastTarget=false;
            // One soft dark edge keeps the white centre visible against clouds.
            dot=new Texture2D(32,32,TextureFormat.RGBA32,true);
            dot.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<32;y++)
                for(int x=0;x<32;x++)
                {
                    float r=new Vector2(x-15.5f,y-15.5f).magnitude;
                    float white=Mathf.Clamp01(12-r);
                    dot.SetPixel(x,y,new Color(white,white,white,Mathf.Clamp01(16-r)*(.6f+.4f*white)));
                }
            dot.Apply(true,true);
            image.texture=dot;
            reticle.enabled=false;
        }

        void Take()
        {
            session.SetStationLock(true);
            walkFov=eyes.fieldOfView;
            walkView=new Pose(eyes.transform.position,eyes.transform.rotation);
            usingGun=true;
            reticle.enabled=true;
        }

        void Release()
        {
            if (!usingGun) return;
            usingGun=false;
            if (reticle) reticle.enabled=false;
            if (session) session.SetStationLock(false);
            if (!eyes) return;
            eyes.fieldOfView=walkFov;
            if (session && session.Playing) eyes.transform.SetPositionAndRotation(walkView.position,walkView.rotation);
        }

        void OnDisable() => Release();

        void LateUpdate()
        {
            if (!effects || !eyes || !session || !session.Playing || session.InMenu) return;
            if (!usingGun) { effects.Draw(eyes.transform); return; }
            eyes.fieldOfView=43;
            dotRect.sizeDelta=
                Vector2.one*Mathf.Clamp(2*Mathf.Round(Screen.height/270f),6,14);
            // Preserve the 36 m zero while keeping the view clear above the barrel.
            // Keep the landing in view while the loader lowers the barrel.
            var bore=carriage.parent.rotation*Quaternion.Euler(-cycle.Elevation,0,0);
            var aim=bore*Quaternion.Euler(12.36f,0,0);
            var anchor=carriage.parent.TransformPoint(pivot.localPosition)+bore*new Vector3(0,.86f,-.65f);
            float age=GunCycle.Reload-cycle.Remaining;
            float kick=Mathf.Exp(-age*8)*Mathf.Sin(Mathf.Min(age*24,Mathf.PI));
            float shake=Mathf.Exp(-age*11)*Mathf.Sin(age*103);
            var jolt=Quaternion.Euler(-3.4f*kick+.55f*shake,.52f*shake,.68f*shake);
            eyes.transform.SetPositionAndRotation(anchor+aim*new Vector3(.024f*shake,.042f*kick,-.72f-.28f*kick),aim*jolt);
            effects.Draw(eyes.transform);
        }

        void BuildGun()
        {
            platform=new GameObject("Fixed gun bed").transform;
            var ship=GameObject.Find("Sloop");
            platform.SetParent(ship ? ship.transform : transform,false);
            platform.localPosition=GunCycle.Station+Vector3.up*.47f;
            platform.localRotation=Quaternion.Euler(0,90,0);
            Part("Gun platform",platform,new(0,-.25f,-.57f),new(2.5f,.44f,2.2f),"673A26");
            Part("Brass edge",platform,new(0,-.04f,-.57f),new(2.54f,.08f,2.24f),"CF8945");
            var mount=new GameObject("Traverse").transform;
            mount.SetParent(platform,false);
            carriage=new GameObject("Recoil").transform;
            carriage.SetParent(mount,false);
            pivot=new GameObject("Elevation").transform;
            pivot.SetParent(carriage,false);
            pivot.localPosition=Vector3.up*.8632f;
            reach=1.53f;
            BuildModel();
            charge=Part("Fresh shot",pivot,Vector3.zero,Vector3.one*.21f,"222431",true);
            rammer=Part("Rammer",pivot,Vector3.zero,new(.045f,.045f,1.3f),"A56739");
            Part("Swab",rammer,new(0,0,-.5f),new(3,3,.1f),"E5CAA0",true);
            flash=new GameObject("Muzzle flash").AddComponent<Light>();
            flash.transform.SetParent(transform);
            flash.color=new Color(1,.51f,.12f);
            flash.range=7;
            AnimateGun();
        }

        void BuildModel()
        {
            // A local art override can supply a carriage and separate barrel meshes.
            var prefab=Resources.Load<GameObject>("DeckCannon");
            if (prefab)
            {
                var model=Instantiate(prefab,carriage).transform;
                model.localScale=Vector3.one*.4f;
                model.localRotation=Quaternion.Euler(0,180,0);
                model.localPosition=Vector3.back*1.068f;
                pivot.localRotation=Quaternion.Euler(-11.8f,0,0);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
                    if (r.name=="Cannon" || r.name=="CannonRing") r.transform.SetParent(pivot,true);
                pivot.localRotation=Quaternion.identity;
                return;
            }

            // A self-contained deck gun for builds without local art.
            const string iron="25303B", brass="E4A548", oak="894828";
            void Drum(Transform parent,Vector3 centre,float radius,float length,string tint,bool axle=false)
            {
                var drum=Part("Turned iron",parent,centre,new(radius*2,length*.5f,radius*2),tint,
                    shape:PrimitiveType.Cylinder);
                drum.localRotation=axle?Quaternion.Euler(0,0,90):Quaternion.Euler(90,0,0);
            }
            Part("Bed",carriage,new(0,.32f,-.44f),new(.86f,.17f,1.6f),oak);
            foreach(int side in new[]{-1,1})
            {
                Part("Cheek",carriage,new(.35f*side,.58f,-.29f),new(.15f,.52f,1.14f),oak);
                Part("Cap",carriage,new(.35f*side,.85f,0),new(.18f,.12f,.39f),iron);
                Drum(carriage,new(.34f*side,.86f,0),.11f,.35f,brass,true);
                foreach(float z in new[]{-.94f,.13f})
                {
                    Drum(carriage,new(.51f*side,.24f,z),.24f,.18f,iron,true);
                    Drum(carriage,new(.61f*side,.24f,z),.16f,.04f,oak,true);
                    Drum(carriage,new(.64f*side,.24f,z),.07f,.06f,brass,true);
                }
            }
            Drum(pivot,new(0,0,.34f),.206f,2.31f,iron);
            Drum(pivot,new(0,0,-.28f),.254f,1.12f,iron);
            Part("Breech",pivot,new(0,0,-.83f),new(.5f,.5f,.32f),iron,true);
            Part("Cascabel",pivot,new(0,0,-1),Vector3.one*.17f,brass,true);
            foreach(float z in new[]{-.8f,-.57f,.24f,.35f,1.27f})
                Drum(pivot,new(0,0,z),z<.3f?.269f:.223f,.049f,brass);
            Drum(pivot,new(0,0,1.41f),.247f,.21f,iron);
            Drum(pivot,new(0,0,1.52f),.153f,.012f,"08090E");
        }

        void OnDestroy()
        {
            if (dot) Destroy(dot);
            if (platform) Destroy(platform.gameObject);
        }

        void AnimateGun()
        {
            float t=GunCycle.Reload-cycle.Remaining;
            float Blend(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            float kick=Blend(0,.09f)-.19f*Blend(.09f,.27f)-.81f*Blend(2.47f,3.18f);
            float loading=Blend(.19f,.75f)-Blend(2.5f,3.2f);
            carriage.parent.localRotation=Quaternion.Euler(0,cycle.Traverse,0);
            carriage.localPosition=Vector3.back*(.42f*kick);
            pivot.localRotation=Quaternion.Euler(-Mathf.Lerp(cycle.Elevation,4,loading)-3*(Blend(0,.08f)-Blend(.08f,.36f)),0,0);
            flash.intensity=65*(1-Blend(0,.145f));
            charge.gameObject.SetActive(t>.65f && t<1.49f);
            charge.localPosition=Vector3.forward*(reach+.24f-.54f*Blend(1.03f,1.48f))+Vector3.up*(.42f*(1-Blend(.65f,1.03f)));
            rammer.gameObject.SetActive(t>1.1f && t<2.56f);
            rammer.localPosition=Vector3.forward*(reach+.88f-.99f*(Blend(1.32f,1.88f)-Blend(1.98f,2.46f)))+
                Vector3.up*(.35f*(1-Blend(1.1f,1.32f)+Blend(2.46f,2.56f)));
        }
    }
}
