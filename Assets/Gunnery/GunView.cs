using UnityEngine;
using PirateGame.Shipwright;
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
            public GunEffects effects, skipSpray;
            public uint shot, impact, skip;
            public bool settled, installed;
            public float traverse, elevation;
            public Vector3 scale;
        }

        sealed class BrigView
        {
            internal Transform ship;
            internal Rudder rudder;
            internal PirateModel[] hands;
            internal PatrolFlag ensign, pennant;
            internal readonly System.Collections.Generic.List<Renderer>[] lines = new System.Collections.Generic.List<Renderer>[6];
            internal readonly System.Collections.Generic.List<Renderer> details = new();
            internal bool near=true;
            internal readonly MeshRenderer[] whole = new MeshRenderer[6], torn = new MeshRenderer[6];
            internal PlankDamage planks;
        }

        readonly Mount[] patrol = new Mount[PatrolBattery.Count];
        readonly Mount[] mounts = new Mount[GunBattery.Count];
        readonly BrigView[] brigs = new BrigView[PatrolBrig.Count];
        readonly GunCycle aim = new();
        GunEffects guide;
        DeckSession session;
        Camera eyes;
        Material paint;
        Canvas reticle;
        RectTransform dotRect;
        Texture2D dot, hand, ring;
        internal bool GuideVisible => guide.gameObject.activeSelf;
        internal bool RingVisible => reticle.enabled && image.texture == ring;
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
            for (int i = 0; i < brigs.Length; i++) brigs[i] = BuildTarget(view, i);
            guide = Node(transform, "Shot path").gameObject.AddComponent<GunEffects>();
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
            AddEffects(gun,label);
            AnimateGun(gun, i, default);
            return gun;
        }

        void AddEffects(Mount gun, string label)
        {
            gun.ball = Part("Round shot", transform, Vector3.zero, Vector3.one*.215f, "191826", true);
            gun.flash = Node(transform, "Muzzle flash").gameObject.AddComponent<Light>();
            gun.flash.color = new Color(1,.51f,.12f);
            gun.flash.range = 6;
            gun.effects = Node(transform, label + " effects").gameObject.AddComponent<GunEffects>();
        }

        Mount PatrolMount(Transform ship, Transform model, int index)
        {
            string label = PatrolBattery.Label(index);
            var gun = new Mount { bed = Node(ship,label) };
            gun.bed.localPosition = PatrolBattery.Pivot(index);
            gun.bed.localRotation = GunBattery.Bore(PatrolBattery.Facing(index),0,0);
            gun.carriage = Node(gun.bed,"Recoil");
            gun.pivot = Node(gun.carriage,"Elevation");
            // The British barrel is modelled at four degrees above horizontal.
            gun.pivot.localRotation = Quaternion.Euler(-4,0,0);
            model.Find(label+" | carriage").SetParent(gun.carriage,true);
            model.Find(label+" | trucks & breeching").SetParent(gun.carriage,true);
            var barrel=model.Find(label+" | barrel pitch");
            if (Vector3.Distance(barrel.position,gun.bed.position)>.015f)
                throw new System.InvalidOperationException("Misaligned "+label+" on "+model.name);
            barrel.SetParent(gun.pivot,true);
            AddEffects(gun,"Patrol "+label);
            return gun;
        }

        BrigView BuildTarget(DeckView view, int index)
        {
            var target = new BrigView { ship = Node(transform, "British brig " + index) };
            var model = PatrolRange.Model(index);
            target.rudder = new Rudder(model,true);
            model.SetParent(target.ship, false);
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>())
            {
                var paints = mesh.sharedMaterials;
                bool gun = ShipFinish.IsGun(mesh.name);
                for (int i = 0; i < paints.Length; i++) paints[i] = view.ShipPaint(paints[i],gun);
                mesh.sharedMaterials = paints;
                if (mesh.name.StartsWith("Ensign") && mesh.name.EndsWith("1707"))
                    target.ensign = new PatrolFlag(mesh.GetComponent<MeshFilter>(),target.ship,index,false);
                if (mesh.name.StartsWith("Pennant"))
                    target.pennant = new PatrolFlag(mesh.GetComponent<MeshFilter>(),target.ship,index,true);
                int line=PatrolCanvas.Lines(mesh.name);
                if (line>=0) (target.lines[line] ??= new()).Add(mesh);
                if (mesh.name.StartsWith("Interior ") || mesh.name.Contains("ratlines") ||
                    mesh.name.Contains("pin rail") || mesh.name.Contains("side tackles") ||
                    mesh.name.Contains("head robands")) target.details.Add(mesh);
                int panel = PatrolCanvas.Panel(mesh.name);
                if (panel < 0) continue;
                target.whole[panel] = mesh;
                var cloth = Node(target.ship, mesh.name + " torn").gameObject;
                cloth.AddComponent<MeshFilter>().sharedMesh = session.Range.Surface(index,panel);
                target.torn[panel] = cloth.AddComponent<MeshRenderer>();
                target.torn[panel].sharedMaterial = paints[0];
            }
            int tier=index/2;
            if (index%2==1)
                for (int i=PatrolBattery.Start(tier);i<PatrolBattery.Start(tier+1);i++)
                    patrol[i]=PatrolMount(target.ship,model,i);
            target.planks = new PlankDamage(target.ship, view.Finish);
            PirateModel Post(int role,Vector3 feet,float yaw)
            {
                var m=new PirateModel(role,target.ship);
                m.Root.localPosition=feet;
                m.Root.localRotation=Quaternion.Euler(0,yaw,0);
                return m;
            }
            var crew=new System.Collections.Generic.List<PirateModel>();
            crew.Add(Post(5,tier==0 ? new Vector3(0,.45f,-9.545f) : tier==1 ? new Vector3(0,.9f,-11.469f) : new Vector3(0,1.1f,-13.169f),180));
            crew.Add(Post(6,new Vector3(-1.06f,0,tier==0?6.28f:tier==1?7.81f:10.67f),-81));
            for (int i=PatrolBattery.Start(tier);i<PatrolBattery.Start(tier+1) && PatrolBattery.Side(i)<0;i++)
            {
                var p=PatrolBattery.Pivot(i);
                float x=tier==0?1.154f:tier==1?1.4f:-p.x-1.62f;
                crew.Add(Post(4,new Vector3(x,0,p.z+(tier==0?-.887f:.135f)),84));
                if (tier==0) break;
            }
            target.hands=crew.ToArray();
            target.ship.gameObject.SetActive(false);
            return target;
        }

        void DrawTargets()
        {
            var sea = session.Sea;
            for (int i = 0; i < brigs.Length; i++)
            {
                var b = brigs[i];
                ref var state = ref session.Range.Brigs[i];
                var pose = state.At(sea.Time);
                var pos = sea.ToDeck(pose.position);
                bool visible = session.Playing && state.Visible(sea.Time) && pos.sqrMagnitude < 400*400;
                if (visible != b.ship.gameObject.activeSelf) b.ship.gameObject.SetActive(visible);
                if (!visible) continue;
                b.ship.SetPositionAndRotation(pos, Quaternion.Inverse(sea.Rotation) * pose.rotation);
                b.rudder.Set(state.Helm);
                if (pos.sqrMagnitude<70*70) foreach(var sailor in b.hands) sailor.Pose(TaskAtSea.Ready,sea.Time);
                bool near=pos.sqrMagnitude<105*105;
                if (b.near!=near)
                {
                    foreach (var part in b.details) part.forceRenderingOff=!near;
                    foreach (var hand in b.hands) hand.Root.gameObject.SetActive(near);
                    b.near=near;
                }
                b.ensign.Wave(sea.Time, pose.rotation, state.Speed);
                b.pennant.Wave(sea.Time, pose.rotation, state.Speed);
                for (int p = 0; p < b.whole.Length; p++)
                {
                    if (!b.whole[p]) continue;
                    bool damaged = state.Cloth(p).Hits > 0;
                    b.whole[p].enabled = !damaged;
                    b.torn[p].enabled = damaged;
                    if (b.lines[p]!=null)
                        foreach (var line in b.lines[p]) line.enabled=state.Cloth(p).Hits<3;
                }
                b.planks.Sync(state);
            }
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
            ring = SpreadRing();
            image.texture=dot;
            reticle.enabled=false;
        }

        static Texture2D SpreadRing()
        {
            var texture = new Texture2D(128,128,TextureFormat.RGBA32,true);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y=0; y<128; y++)
            for (int x=0; x<128; x++)
            {
                float edge = Mathf.Abs(new Vector2(x-63.5f,y-63.5f).magnitude - 56);
                float light = Mathf.Clamp01(3.5f-edge);
                texture.SetPixel(x,y,new Color(light,light*.97f,light*.88f,
                    Mathf.Clamp01(7-edge)*(.72f+.28f*light)));
            }
            texture.Apply(true,true);
            return texture;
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
                if (held >= 0 && mouse.leftButton.wasPressedThisFrame) session.RefreshCursor();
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
            session.LowerSpyglass();
            walkFov = eyes.fieldOfView;
            walkView = new Pose(eyes.transform.position, eyes.transform.rotation);
            aim.Traverse = session.Battery.Guns[held].Traverse;
            aim.Elevation = session.Battery.Guns[held].Elevation;
        }

        void LateUpdate()
        {
            if (!session || !eyes) return;
            if (session.LocalGun != selected) ChangeView(session.LocalGun);
            DrawTargets();
            bool active = session.Playing && !session.InMenu && !session.Shipyard.IsOpen && !session.Hull.Lost;
            guide.gameObject.SetActive(active && selected >= 0 && session.DebugShotGuide);
            reticle.enabled = active && !session.Surveying && !session.Piloting && !GuideVisible;
            if (reticle.enabled && selected >= 0)
            {
                // A fixed accuracy cue, independent of predicted hits, ship motion and reload.
                image.texture = ring;
                float diameter = eyes.pixelHeight * Mathf.Tan(GunCycle.SpreadDegrees * Mathf.Deg2Rad)
                    / Mathf.Tan(SightFov * .5f * Mathf.Deg2Rad);
                dotRect.sizeDelta = Vector2.one * Mathf.Max(20,diameter * (64f/56f));
            }
            else if (reticle.enabled)
            {
                bool interact = selected < 0 && (FocusedGun() >= 0 || session.FocusedRepair || session.FocusedHelm || session.FocusedChest);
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
                DrawShot(gun,state,session.Battery.ReloadTime,session.Battery.Length(i));
            }
            for (int i=0;i<patrol.Length;i++)
            {
                var enemy = patrol[i];
                var incoming = session.Enemy.Guns[i];
                AnimateMount(enemy,PatrolBattery.Facing(i),incoming,GunCycle.Reload);
                DrawShot(enemy,incoming,GunCycle.Reload,GunBattery.Reach);
            }
        }

        void DrawShot(Mount gun, GunBattery.State state, float reload, float reach)
        {
            if (state.Shot == 0) gun.shot = gun.impact = gun.skip = 0;
            if (gun.shot != state.Shot)
            {
                gun.shot = state.Shot;
                if (state.Remaining > reload - .35f)
                {
                    var bore = gun.pivot.forward;
                    gun.flash.transform.position = gun.bed.position + bore * reach;
                    gun.effects.Fire(gun.flash.transform.position,bore);
                }
            }
            if (state.SkipTime > 0 && gun.skip != state.Shot && session.Sea.Time >= state.SkipTime)
            {
                gun.skip = state.Shot;
                if (session.Sea.Time - state.SkipTime < .4f)
                {
                    if (!gun.skipSpray) gun.skipSpray = Node(transform, "Skipping spray").gameObject.AddComponent<GunEffects>();
                    gun.skipSpray.Skim(state.SkipPoint, state.Velocity, state.SkipTime);
                }
            }
            if (gun.skipSpray) gun.skipSpray.Draw(eyes.transform, session.Sea);
            if (state.Impact != GunCycle.Impact.None && gun.impact != state.Shot)
            {
                gun.impact = state.Shot;
                if (session.Sea.Time - state.ImpactTime <= .4f)
                    gun.effects.Impact(state.Position,state.Velocity,state.Impact,state.Normal);
            }
            gun.effects.Draw(eyes.transform, session.Sea);
        }

        void AnimateGun(Mount gun, int index, GunBattery.State state)
        {
            var battery=session.Battery;
            bool installed = battery.Installed(index);
            var scale = battery.Scale[index];
            // Leave a resting mount alone until it moves, fires or gets refitted.
            // Always draw the final frame after a reload or an airborne shot.
            if (state.Ready && gun.settled && gun.installed == installed && gun.scale.Equals(scale)
                && gun.traverse == state.Traverse && gun.elevation == state.Elevation) return;
            gun.settled = state.Ready;
            gun.installed = installed;
            gun.scale = scale;
            gun.traverse = state.Traverse;
            gun.elevation = state.Elevation;
            gun.bed.gameObject.SetActive(installed);
            gun.barrel.localScale=BoreScale(scale);
            float reach=battery.Length(index);
            float t = AnimateMount(gun,index,state,battery.ReloadTime);
            float Blend(float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            gun.charge.gameObject.SetActive(t>.65f && t<1.49f);
            gun.charge.localPosition = Vector3.forward*(reach+.24f-.54f*Blend(1.03f,1.48f))
                + Vector3.up*(.42f*(1-Blend(.65f,1.03f)));
            gun.rammer.gameObject.SetActive(t>1.1f && t<2.56f);
            gun.rammer.localPosition = Vector3.forward*(reach+.78f-.89f*(Blend(1.32f,1.88f)-Blend(1.98f,2.46f)))
                + Vector3.up*(.35f*(1-Blend(1.1f,1.32f)+Blend(2.46f,2.56f)));
        }

        float AnimateMount(Mount gun, int index, GunBattery.State state, float reload)
        {
            float t = GunCycle.Reload*(1-state.Remaining/reload);
            float Blend(float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            float kick = Blend(0,.09f)-.19f*Blend(.09f,.27f)-.81f*Blend(2.47f,3.18f);
            gun.bed.localRotation = GunBattery.Bore(index, state.Traverse, 0);
            gun.carriage.localPosition = Vector3.back*(.36f*kick);
            gun.pivot.localRotation = Quaternion.Euler(-state.Elevation
                -3*(Blend(0,.08f)-Blend(.08f,.36f)),0,0);
            gun.flash.intensity = 65*(1-Blend(0,.145f));
            gun.flash.enabled = t < .145f;
            gun.ball.gameObject.SetActive(state.Flying);
            if (state.Flying) gun.ball.position = session.Sea.ToDeck(state.Position);
            return t;
        }

        const float SightFov = 43;
        void Sight(int i, GunBattery.State state)
        {
            eyes.fieldOfView = SightFov;
            var bore = GunBattery.Bore(i, state.Traverse, state.Elevation);
            var origin = GunBattery.Pivot(i);
            var camera = origin + bore * new Vector3(0,.94f,-1.38f);
            // Keep the camera stable as the predicted contact moves between sail, hull and sea.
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
            if (guide.gameObject.activeSelf) guide.Trajectory(session, eyes, i, state);
        }

        void OnDisable()
        {
            if (selected >= 0) ChangeView(-1);
            if (reticle) reticle.enabled = false;
            if (guide) guide.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            foreach (var brig in brigs)
                if (brig != null)
                {
                    brig.ensign?.Close();
                    brig.pennant?.Close();

                    brig.planks?.Close();
                }
            if (dot) Destroy(dot);
            if (ring) Destroy(ring);
            if (hand) Destroy(hand);
        }
    }
}
