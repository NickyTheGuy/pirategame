using UnityEngine;
using UnityEngine.InputSystem;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    [DefaultExecutionOrder(-100)]
    public sealed class GunView : MonoBehaviour
    {
        sealed class Mount
        {
            public Transform bed, carriage, pivot, barrel, charge, rammer, ball;
            public MeshRenderer[] parts;
            public Light flash;
            public GunEffects effects;
            public uint shot, impact;
        }

        sealed class Buoy
        {
            public Transform target, scar;
            public float hitTime = -10;
        }

        readonly Mount[] mounts = new Mount[GunBattery.Count];
        readonly Buoy[] buoys = new Buoy[2];
        readonly GunCycle aim = new(Vector3.zero);
        DeckSession session;
        Camera eyes;
        Material paint;
        Canvas reticle;
        RectTransform dotRect;
        Texture2D dot, hand;
        UnityEngine.UI.RawImage image;
        int selected = -1;
        float walkFov, sendAfter;
        Pose walkView;
        bool dirty;
        // DeckCannon is authored facing -Z, with its trunnions 2.158 units above the wheels.
        internal static readonly Vector3 ModelScale = new(.32f, .79f/2.158f, GunBattery.Reach/3.825f);
        internal static readonly Vector3 ModelOffset = new(0, -.79f, -2.67f*ModelScale.z);
        internal static readonly Quaternion ModelFacing = Quaternion.Euler(0,180,0);
        // Correct the baked 11.8 degree pitch after fitting the height and reach independently.
        internal static readonly Quaternion RestPitch = Quaternion.Euler(
            -Mathf.Atan(Mathf.Tan(11.8f*Mathf.Deg2Rad)*ModelScale.y/ModelScale.z)*Mathf.Rad2Deg,0,0);
        internal static bool BarrelPart(string name) => name == "Cannon" || name == "CannonRing";
        internal static Vector3 BoreScale(Vector3 size) => new(size.y,size.z,size.x);

        public void Initialize(DeckSession deck, DeckView view, Camera camera)
        {
            session = deck;
            eyes = camera;
            paint = Resources.Load<Material>("DeckPaint");
            BuildReticle();
            for (int i = 0; i < mounts.Length; i++) mounts[i] = Rig(view.Ship, i);
            for (int i = 0; i < 2; i++) buoys[i] = BuildTarget(i*2);
        }

        static Transform Node(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }

        Mount Rig(Transform ship, int i)
        {
            string label = GunBattery.Label(i);
            var gun = new Mount();
            foreach (string suffix in new[] { " - carriage", " - trucks & breeching", " - barrel pitch" })
                ship.Find(label + suffix).gameObject.SetActive(false);
            gun.bed = Node(transform, label);
            gun.bed.position = GunBattery.Pivot(i);
            gun.bed.rotation = GunBattery.Bore(i, 0, 0);
            gun.carriage = Node(gun.bed, "Recoil");
            gun.pivot = Node(gun.carriage, "Elevation");
            var model = Instantiate(Resources.Load<GameObject>("DeckCannon"), gun.carriage).transform;
            model.SetLocalPositionAndRotation(ModelOffset, ModelFacing);
            model.localScale = ModelScale;
            gun.parts = model.GetComponentsInChildren<MeshRenderer>();
            gun.barrel = Node(gun.pivot, "Bore");
            // Preserve the authored trunnion while separating pitch from carriage recoil.
            gun.pivot.localRotation = RestPitch;
            foreach (var part in gun.parts)
                if (BarrelPart(part.name)) part.transform.SetParent(gun.barrel,true);
            gun.charge = Part("Fresh shot", gun.pivot, Vector3.zero, Vector3.one*.19f, "222431", true);
            gun.rammer = Part("Rammer", gun.pivot, Vector3.zero, new(.042f,.042f,1.12f), "A56739");
            Part("Swab", gun.rammer, new(0,0,-.5f), new(3,3,.1f), "E5CAA0", true);
            gun.ball = Part("Round shot", transform, Vector3.zero, Vector3.one*.215f, "191826", true);
            gun.flash = Node(transform, "Muzzle flash").gameObject.AddComponent<Light>();
            gun.flash.color = new Color(1,.51f,.12f);
            gun.flash.range = 6;
            gun.effects = Node(transform, label + " effects").gameObject.AddComponent<GunEffects>();
            AnimateGun(gun, i, default);
            return gun;
        }

        Buoy BuildTarget(int index)
        {
            var target = Node(transform, "Practice buoy");
            target.position = GunBattery.Target(index);
            if (GunBattery.Side(index) < 0) target.localRotation = Quaternion.Euler(0,180,0);
            Part("Backboard",target,Vector3.zero,new(.32f,2.7f,3.3f),"743920");
            for (int i=0;i<3;i++)
            {
                float d = 2.55f-i*.79f;
                Part("Bullseye",target,new(-.18f-i*.035f,0,0),new(.075f,d,d),i==1?"FFE2AB":"D13426",true);
            }
            Part("Float",target,new(0,-1.24f,0),new(2,.5f,4),"E8993A");
            var scar = Part("Shot hole",target,Vector3.zero,new(.055f,.44f,.44f),"261612",true);
            scar.gameObject.SetActive(false);
            return new Buoy { target = target, scar = scar };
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


        void BuildReticle()
        {
            reticle=new GameObject("Aim dot",typeof(Canvas)).GetComponent<Canvas>();
            reticle.transform.SetParent(transform,false);
            reticle.renderMode=RenderMode.ScreenSpaceCamera;
            reticle.worldCamera=eyes;
            reticle.planeDistance=eyes.nearClipPlane+.01f;
            image=new GameObject("Interaction",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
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
            hand = HandIcon();
            image.texture=dot;
            reticle.enabled=false;
        }

        // Reserve equal space on both sides so the hand stays centred on the ray.
        static Texture2D HandIcon()
        {
            var icon = new Texture2D(128,64,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Clamp };
            for (int y=0; y<64; y++)
                for (int x=0; x<128; x++)
                {
                    Vector2 p = new Vector2(x-32+.5f,y+.5f)*.5f;
                    float Stroke(float u, float top) =>
                        Vector2.Distance(p, new Vector2(u,Mathf.Clamp(p.y,10,top)))-1.85f;
                    float d = Mathf.Min(Mathf.Min(Stroke(10,28),Stroke(14.7f,22)),
                        Mathf.Min(Stroke(19.4f,20),Stroke(24.1f,17)));
                    d = Mathf.Min(d,Vector2.Distance(p,new Vector2(17,11))-8.7f);
                    float t = Mathf.Clamp01(Vector2.Dot(p-new Vector2(4,16),new Vector2(8,-9))/145);
                    d = Mathf.Min(d,Vector2.Distance(p,new Vector2(4+8*t,16-9*t))-2.1f);
                    // Single E glyph with the same soft outline as the hand.
                    float bar = Mathf.Min(Mathf.Abs(p.y-16),Mathf.Abs(Mathf.Abs(p.y-16)-6));
                    float spine = Mathf.Max(Mathf.Abs(p.x-33),Mathf.Abs(p.y-16)-6);
                    d = Mathf.Min(d,Mathf.Min(spine,Mathf.Max(bar,Mathf.Abs(p.x-37)-4))-1.25f);
                    float fill = Mathf.Clamp01(.5f-d*2);
                    icon.SetPixel(x,y,new Color(fill,fill,fill,Mathf.Clamp01(3-d*2)));
                }
            icon.Apply(true,true);
            return icon;
        }

        int FocusedGun()
        {
            if (session.StationLocked) return -1;
            var ray = new Ray(eyes.transform.position,eyes.transform.forward);
            for (int i=0; i<mounts.Length; i++)
            {
                if (session.Battery.Guns[i].Owner != 0 || !session.Battery.InRange(i,session.LocalFeet)) continue;
                foreach (var part in mounts[i].parts)
                    if (part.bounds.IntersectRay(ray)) return i;
            }
            return -1;
        }

        void Update()
        {
            if (!session || !session.Playing || session.InMenu || session.Shipyard.IsOpen) return;
            int held = session.LocalGun;
            if (selected != held) ChangeView(held);
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!Application.isFocused || keys == null || mouse == null) return;
            if (keys.eKey.wasPressedThisFrame && held >= 0)
            {
                session.GunCommand(held, Action.Leave);
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (held >= 0 && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
                return;
            }
            if (held < 0)
            {
                if (keys.eKey.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame)
                {
                    int gun = FocusedGun();
                    if (gun >= 0) session.GunCommand(gun, Action.Take);
                }
                return;
            }
            var current = session.Battery.Guns[held];
            var delta = mouse.delta.ReadValue() * .002f;
            var arrows = new Vector2(keys.rightArrowKey.ReadValue()-keys.leftArrowKey.ReadValue(),
                keys.upArrowKey.ReadValue()-keys.downArrowKey.ReadValue());
            aim.Aim(delta, 1);
            aim.Aim(arrows, Time.deltaTime);
            dirty |= delta != Vector2.zero || arrows != Vector2.zero;
            bool fire = current.Ready && mouse.leftButton.wasPressedThisFrame;
            if (fire || (dirty && (session.IsSolo || Time.time >= sendAfter)))
            {
                session.GunCommand(held, fire ? Action.Fire : Action.Aim, aim.Traverse, aim.Elevation);
                dirty = false;
                sendAfter = Time.time + .035f;
            }
        }

        void ChangeView(int held)
        {
            if (selected >= 0 && eyes)
            {
                eyes.fieldOfView = walkFov;
                if (session && session.Playing)
                    eyes.transform.SetPositionAndRotation(walkView.position, walkView.rotation);
            }
            selected = held;
            dirty = false;
            if (held < 0) return;
            walkFov = eyes.fieldOfView;
            walkView = new Pose(eyes.transform.position, eyes.transform.rotation);
            aim.Traverse = session.Battery.Guns[held].Traverse;
            aim.Elevation = session.Battery.Guns[held].Elevation;
        }

        void LateUpdate()
        {
            if (!session || !eyes) return;
            if (session.LocalGun != selected) ChangeView(session.LocalGun);
            reticle.enabled = session.Playing && !session.InMenu && !session.Shipyard.IsOpen && !session.Hull.Lost && !session.Piloting;
            if (reticle.enabled)
            {
                bool interact = selected < 0 && (FocusedGun() >= 0 || session.FocusedRepair || session.FocusedHelm);
                image.texture = interact ? hand : dot;
                float size = Mathf.Clamp(2*Mathf.Round(Screen.height/270f),6,14);
                dotRect.sizeDelta = (interact ? new Vector2(8,4) : Vector2.one) * size;
            }
            if (session.InMenu && session.IsSolo) return;
            for (int i = 0; i < mounts.Length; ++i)
            {
                var state = session.Battery.Guns[i];
                var gun = mounts[i];
                if (selected == i)
                {
                    state.Traverse = aim.Traverse;
                    state.Elevation = aim.Elevation;
                }
                AnimateGun(gun, i, state);
                if (selected == i) Sight(i, state);
                if (state.Shot == 0)
                {
                    gun.shot = gun.impact = 0;
                    continue;
                }
                if (gun.shot != state.Shot)
                {
                    gun.shot = state.Shot;
                    if (state.Remaining > session.Battery.ReloadTime - .35f)
                    {
                        var bore = GunBattery.Bore(i, state.Traverse, state.Elevation) * Vector3.forward;
                        gun.flash.transform.position = GunBattery.Pivot(i) + bore * session.Battery.Length(i);
                        gun.effects.Fire(gun.flash.transform.position, bore);
                    }
                }
                if (state.Impact == GunCycle.Impact.None || gun.impact == state.Shot) continue;
                gun.impact = state.Shot;
                if (state.Remaining <= 0) continue;
                bool hit = state.Impact == GunCycle.Impact.Wood;
                gun.effects.Impact(state.Position, state.Velocity, hit);
                if (hit)
                {
                    int side = state.Position.x < 0 ? -1 : 1;
                    var buoy = buoys[side < 0 ? 0 : 1];
                    buoy.hitTime = Time.time;
                    buoy.scar.localPosition = new Vector3(-.303f, state.Position.y - state.BoardHeight,
                        state.Position.z * side);
                    buoy.scar.gameObject.SetActive(true);
                }
            }
            foreach (var gun in mounts) gun.effects.Draw(eyes.transform, session.Sea);
            for (int j = 0; j < buoys.Length; j++)
            {
                var b = buoys[j];
                if (!session.Playing)
                {
                    b.scar.gameObject.SetActive(false);
                    b.hitTime = -10;
                }
                float age = Time.time - b.hitTime;
                float swing = Mathf.Sin(age*12) * Mathf.Exp(-age*3.2f);
                var sea = session.Sea;
                b.target.rotation = Quaternion.Inverse(sea.Rotation) * Quaternion.Euler(0, j == 0 ? 180 : 0, -33*swing);
                b.target.position = sea.ToDeck(sea.Float(GunBattery.Target(j*2))
                    + Vector3.right*(GunBattery.Side(j*2)*.57f*swing) + Vector3.down*(.26f*Mathf.Abs(swing)));
                b.target.gameObject.SetActive(b.target.position.sqrMagnitude < 260 * 260);
            }
        }

        void AnimateGun(Mount gun, int index, GunBattery.State state)
        {
            var battery=session.Battery;
            gun.bed.gameObject.SetActive(battery.Installed(index));
            gun.barrel.localScale=BoreScale(battery.Scale[index]);
            float reach=battery.Length(index);
            float t = GunCycle.Reload*(1-state.Remaining/battery.ReloadTime);
            float Blend(float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            float kick = Blend(0,.09f)-.19f*Blend(.09f,.27f)-.81f*Blend(2.47f,3.18f);
            gun.bed.rotation = GunBattery.Bore(index, state.Traverse, 0);
            gun.carriage.localPosition = Vector3.back*(.36f*kick);
            gun.pivot.localRotation = Quaternion.Euler(-state.Elevation
                -3*(Blend(0,.08f)-Blend(.08f,.36f)),0,0);
            gun.flash.intensity = 65*(1-Blend(0,.145f));
            gun.ball.gameObject.SetActive(state.Flying);
            if (state.Flying) gun.ball.position = session.Sea.ToDeck(state.Position);
            gun.charge.gameObject.SetActive(t>.65f && t<1.49f);
            gun.charge.localPosition = Vector3.forward*(reach+.24f-.54f*Blend(1.03f,1.48f))
                + Vector3.up*(.42f*(1-Blend(.65f,1.03f)));
            gun.rammer.gameObject.SetActive(t>1.1f && t<2.56f);
            gun.rammer.localPosition = Vector3.forward*(reach+.78f-.89f*(Blend(1.32f,1.88f)-Blend(1.98f,2.46f)))
                + Vector3.up*(.35f*(1-Blend(1.1f,1.32f)+Blend(2.46f,2.56f)));
        }

        void Sight(int i, GunBattery.State state)
        {
            eyes.fieldOfView = 43;
            var bore = GunBattery.Bore(i, state.Traverse, state.Elevation);
            var origin = GunBattery.Pivot(i);
            var camera = origin + bore * new Vector3(0,.94f,-1.38f);
            // Place the dot on the nominal trajectory at the practice range, ignoring spread.
            var forward = bore * Vector3.forward;
            float range = 36f / Mathf.Abs(forward.x);
            float flight = GunCycle.Duration(range - session.Battery.Length(i), GunCycle.Speed);
            var zero = origin + forward * range + Vector3.down * GunCycle.Drop(flight);
            var sight = Quaternion.LookRotation(zero-camera);
            float age = session.Battery.ReloadTime-state.Remaining;
            float kick = Mathf.Exp(-age*8)*Mathf.Sin(Mathf.Min(age*24,Mathf.PI));
            float shake = Mathf.Exp(-age*11)*Mathf.Sin(age*103);
            var jolt = Quaternion.Euler(-3.4f*kick+.55f*shake,.52f*shake,.68f*shake);
            eyes.transform.SetPositionAndRotation(camera+sight*new Vector3(.024f*shake,.042f*kick,-.24f*kick),sight*jolt);
        }

        void OnDisable()
        {
            if (selected >= 0) ChangeView(-1);
            if (reticle) reticle.enabled = false;
        }

        void OnDestroy()
        {
            if (dot) Destroy(dot);
            if (hand) Destroy(hand);
        }
    }
}
