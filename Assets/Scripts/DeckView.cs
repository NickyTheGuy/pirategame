using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PirateGame.Shipwright;

namespace PirateGame
{
    // Client-only ship and crew. Distances are local to the deck, with the mast at the origin.
    public sealed class DeckView : MonoBehaviour
    {
        const string Trim = "E0A353", Tar = "322533";
        readonly Dictionary<string, Material> paints = new();
        Material basePaint, ocean, sky;
        Mesh water;
        Texture2D holdWidths;
        Transform surface, skyBox;
        readonly Gunnery.GunEffects[] spray = new Gunnery.GunEffects[1 + PatrolBrig.Count];
        SurfaceWaves waves;
        SeaReflection reflection;
        DeckSession session;
        internal void Splash(Vector3 contact, float strength) => waves.Strike(contact, strength);
        Transform viewer;
        Transform parent;
        public Transform Ship { get; private set; }
        Transform kit;
        internal ShipFinish Finish { get; private set; }
        MaterialPropertyBlock canvas;

        public void Fit(Refit plan)
        {
            Ship.Find(ShipFittings.Workshop).gameObject.SetActive(plan[Berth.LowerDeck]==Shipwright.Part.Workshop);
            foreach (Transform part in kit) part.gameObject.SetActive(part.name==plan[Berth.LowerDeck].ToString());
            for (int i=0;i<2;i++)
            {
                var sail=plan[(Berth)i];
                var name=ShipFittings.Sails[i];
                var source = folds[i] ? folds[i] : Ship;
                var cloth=source.Find(name);
                bool fitted=sail!=Shipwright.Part.Empty;
                if (folds[i]) folds[i].gameObject.SetActive(fitted);
                cloth.gameObject.SetActive(fitted);
                var edging=source.Find(name+" boltrope");
                if (edging) edging.gameObject.SetActive(fitted);
                canvas.SetColor("_BaseColor",ShipFittings.Canvas(sail));
                cloth.GetComponent<Renderer>().SetPropertyBlock(canvas);
                if (torn[i]) torn[i].SetPropertyBlock(canvas);
            }
        }

        Material PaintFor(string hex)
        {
            if (paints.TryGetValue(hex, out var result)) return result;
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return paints[hex] = new Material(basePaint) { color = color };
        }

        Transform Part(string name, Vector3 center, Vector3 size, string color, PrimitiveType shape = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(shape);
            Destroy(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = center;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = PaintFor(color);
            return part.transform;
        }

        void Round(Vector3 center, float radius, float height, string color)
        {
            Part("Turned wood", center, new Vector3(radius * 2, height / 2, radius * 2), color, PrimitiveType.Cylinder);
        }

        System.Collections.IEnumerator Start()
        {
            if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-deckCapture")) yield break;
            yield return new WaitForSecondsRealtime(3);
            Capture("Deck");
        }

        public void Capture(string name)
        {
            System.IO.Directory.CreateDirectory("Builds");
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var previous = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            System.IO.File.WriteAllBytes("Builds/" + name + ".png", image.EncodeToPNG());
            Destroy(image);
        }

        public void Create(Camera camera)
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // Match the display instead of queueing frames as fast as Metal allows.
            QualitySettings.vSyncCount = 1;
#endif
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 75;
            camera.nearClipPlane = .04f;
            camera.farClipPlane = 700;
            // Smooth thin rope and brass silhouettes in the existing final pass.
            // Respect any AA already selected on the camera.
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
            {
                if (data.renderPostProcessing && data.antialiasing == AntialiasingMode.None)
                    data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                // The sea, spray and inspection shaders never sample a copy of the opaque scene.
                data.requiresColorTexture = false;
            }
            var sun = daylight = FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(38, -48, 0);
            sun.color = new Color(1, .88f, .7f);
            sun.intensity = 2.1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f, .71f, .81f);

            var horizon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            skyBox = horizon.transform;
            horizon.name = "Sea and sky";
            Destroy(horizon.GetComponent<Collider>());
            horizon.transform.localScale = Vector3.one * 600;
            ocean = new Material(Resources.Load<Shader>("Seascape"));
            var renderer = horizon.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Draw both after the hull and rigging so hidden pixels fail the depth test
            // before evaluating the procedural sky. Keep them ahead of smoke and spray.
            sky = new Material(ocean) { renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast };
            renderer.sharedMaterial = sky;
            CreateSurface();
            viewer = camera.transform;
            RenderPipelineManager.beginCameraRendering += BlurPlayer;
            session = GetComponent<DeckSession>();
            int waterLayer = LayerMask.NameToLayer("Water");
            horizon.layer = surface.gameObject.layer = waterLayer;
            waves = new SurfaceWaves(ocean);
            reflection = new SeaReflection(camera, ocean);
            for (int i = 0; i < spray.Length; i++)
            {
                spray[i] = new GameObject("Bow spray").AddComponent<Gunnery.GunEffects>();
                spray[i].transform.SetParent(transform, false);
            }

            basePaint = Resources.Load<Material>("DeckPaint");
            // Unity requires native objects to be created after component construction.
            canvas = new MaterialPropertyBlock();
            CreateSloop();
            SetupRig();
        }

        internal void SetArchipelago(WindwardMap map)
        {
            bool active = map;
            if (active)
            {
                ocean.SetTexture("_Sounding", map.Sounding);
                ocean.SetVector("_ChartBasis", WindwardMap.ChartBasis);
            }

            viewer.GetComponent<Camera>().farClipPlane = active ? 12000 : 700;
            sky.SetFloat("_Archipelago", active ? 1 : 0);
            ocean.SetFloat("_Archipelago", active ? 1 : 0);
        }

        internal void SurveyWater(Ocean.Frame frame, Vector3 centre)
        {
            skyBox.position = viewer.position;
            ocean.SetFloat("_Survey", 1);
            surface.position = frame.ToDeck(centre);
            ocean.SetVector("_Voyage", new Vector4(centre.x, centre.z, frame.Time, Ocean.Level));
            dial.Show(false,0);
        }

        internal void EndSurvey()
        {
            skyBox.position = Vector3.zero;
            ocean.SetFloat("_Survey", 0);
        }

        // Closely spaced vertices around the hull, widening towards the horizon.
        void CreateSurface()
        {
            const int n = 449;
            var points = new Vector3[n * n];
            var triangles = new int[(n-1)*(n-1)*6];
            float Axis(int i)
            {
                float f = (i - n/2) / (float)(n/2);
                float f4 = f*f*f*f;
                return f * (44 + 278 * f4*f4*f4);
            }
            int k = 0;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int v = x + z*n;
                points[v] = new Vector3(Axis(x), 0, Axis(z));
                if (x == 0 || z == 0) continue;
                triangles[k++] = v-n-1; triangles[k++] = v-1; triangles[k++] = v;
                triangles[k++] = v-n-1; triangles[k++] = v; triangles[k++] = v-n;
            }
            water = new Mesh
            {
                name = "Swell", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = points, triangles = triangles
            };
            water.bounds = new Bounds(Vector3.zero, new Vector3(80000, 16, 80000));
            water.UploadMeshData(true); // Only the vertex shader moves the surface.
            surface = new GameObject("Ocean surface").transform;
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh = water;
            var renderer = surface.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ocean.renderQueue = sky.renderQueue - 1;
            ocean.EnableKeyword("JACKAL_WATER");
            ocean.SetVectorArray("_Waves", Ocean.Waves);
            ocean.SetVectorArray("_WindBands", Ocean.Wind);
            CreateHullMask();
            renderer.sharedMaterial = ocean;
        }

        void CreateHullMask()
        {
            // Use the whole shell, not the shorter part covered by the bilge floor.
            // The mask ends midway through the 105 mm planks and 124 mm end caps.
            const int columns = 192, rows = 64;
            var profile = new Vector4[rows * columns];
            for (int row = 0; row < rows; row++)
            {
                float y = DeckLayout.Hold * row / (rows - 1f);
                float aft = HoldWater.StationAt(DeckLayout.Stern, y, out _) + .062f;
                float bow = HoldWater.StationAt(DeckLayout.Bow, y, out _) - .062f;
                for (int col = 0; col < columns; col++)
                {
                    float z = Mathf.Lerp(DeckLayout.Stern, DeckLayout.Bow, col / (columns - 1f));
                    // Invert the rake by bisection. The bilge's short iteration
                    // loses accuracy near the steeply sloping ends.
                    float lo = DeckLayout.Stern, hi = DeckLayout.Bow;
                    for (int step = 0; step < 15; step++)
                    {
                        float mid = (lo + hi) * .5f;
                        if (HoldWater.StationAt(mid, y, out _) < z) lo = mid;
                        else hi = mid;
                    }
                    HoldWater.StationAt(lo, y, out float depth);
                    float width = HoldWater.HalfBeam(lo, depth) - .0525f;
                    profile[row * columns + col] = new Vector4(width, aft, bow, 0);
                }
            }
            holdWidths = new Texture2D(columns, rows, TextureFormat.RGBAFloat, false, true)
            {
                name = "Red Jackal shell profile", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            holdWidths.SetPixelData(profile, 0);
            holdWidths.Apply(false, true);
            ocean.SetTexture("_HoldWidths", holdWidths);
            ocean.SetVector("_ProfileStep", new Vector4(1f / columns, 1f / rows, 0, 0));
            ocean.SetVector("_HoldBounds", new Vector4(DeckLayout.Stern, DeckLayout.Bow, DeckLayout.Hold, 0));
        }

        Transform wheel;
        PatrolFlag swallowtail;
        Rudder rudder;
        RudderDial dial;
        internal bool DialVisible => dial.Visible;
        Quaternion wheelRest;
        Renderer rim;
        readonly Renderer[] intact = new Renderer[2], torn = new Renderer[2], seams = new Renderer[2];
        readonly Transform[] folds = new Transform[2];
        readonly Transform[] marks = new Transform[6];
        readonly Vector3[] moorings = new Vector3[6];
        Light daylight;

        void SetupRig()
        {
            wheel = Ship.Find("Wheel - spin Y");
            rudder = new Rudder(Ship);
            swallowtail=new PatrolFlag(Ship.Find("Swallowtail").GetComponent<MeshFilter>(),transform,6,true);
            dial = RudderDial.Create(viewer.GetComponent<Camera>(), transform);
            wheelRest = wheel.rotation;
            rim = wheel.GetComponent<Renderer>();
            for (int i = 0; i < folds.Length; i++)
            {
                string name = ShipFittings.Sails[i];
                var cloth = Ship.Find(name);
                var bounds = cloth.GetComponent<Renderer>().bounds;
                var fold = new GameObject(name).transform;
                fold.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                fold.SetParent(Ship, true);
                cloth.SetParent(fold, true);
                var rope = Ship.Find(name + " boltrope");
                if (rope) rope.SetParent(fold, true);
                folds[i] = fold;
                intact[i]=cloth.GetComponent<Renderer>();
                if (rope) seams[i]=rope.GetComponent<Renderer>();
                var tatters=new GameObject(name+" torn");
                tatters.transform.SetParent(fold,true);
                tatters.AddComponent<MeshFilter>().sharedMesh=session.Range.JackalHull.Surface(i);
                torn[i]=tatters.AddComponent<MeshRenderer>();
                torn[i].sharedMaterial=intact[i].sharedMaterial;
                torn[i].enabled=false;
            }
            // Temporary non-solid channel markers, fixed in sea coordinates.
            var anchors = new Vector4[marks.Length];
            for (int i = 0; i < marks.Length; i++)
            {
                parent = marks[i] = new GameObject("Channel mark").transform;
                float lateral = (i % 2 == 0 ? -13 : 13) + (i / 2 == 1 ? 23 : 0);
                moorings[i] = new Vector3(lateral, Ocean.Level, 42 + (i / 2) * 72);
                anchors[i] = new Vector4(lateral, moorings[i].z, .85f, 0);
                var paint = i % 2 == 0 ? "B34227" : "198578";
                Round(Vector3.up * .15f, .85f, .65f, Tar);
                Round(Vector3.up * 1.1f, .46f, 1.5f, paint);
                Round(Vector3.up * 1.3f, .47f, .35f, "FFDEAE");
                Round(Vector3.up * 2, .6f, .3f, Trim);
            }
            waves.Markers(anchors);
        }

        internal bool WheelInSight(Transform eye) =>
            rim.bounds.IntersectRay(new Ray(eye.position, eye.forward));

        // Render the ocean around a stable deck frame, including for observers on foot.
        internal void ShowVoyage(Sailing.State state, Ocean.Frame sea, bool piloting = false)
        {
            wheel.rotation = Quaternion.AngleAxis(-state.Wheel * 270, Vector3.forward) * wheelRest;
            rudder.Set(state.Wheel);
            swallowtail.Wave(sea.Time,sea.Rotation,state.Speed);
            dial.Show(piloting, state.Wheel);
            foreach (var fold in folds)
                fold.localScale = new Vector3(1, ShipFittings.Hoist(state.Canvas), 1);
            for(int i=0;i<2;i++)
            {
                int hits=session.Range.JackalHull.State(i).Hits;
                intact[i].enabled=hits==0;
                torn[i].enabled=hits>0;
                if(seams[i]) seams[i].enabled=hits<3;
            }
            waves.Advance(sea, state, session.Range.Brigs);
            spray[0].BowSpray(viewer, sea, new Pose(sea.Origin, sea.Rotation), state.Speed);
            for (int i = 0; i < session.Range.Brigs.Length; i++)
            {
                ref var brig = ref session.Range.Brigs[i];
                var pose = brig.At(sea.Time);
                float speed = brig.Afloat(sea.Time) && (pose.position - sea.Origin).sqrMagnitude < 10000 ? brig.Speed : 0;
                spray[i+1].BowSpray(viewer, sea, pose, speed);
            }
            var inverse = Quaternion.Inverse(sea.Rotation);
            surface.SetPositionAndRotation(inverse * Vector3.down * sea.Origin.y, inverse);
            sky.SetMatrix("_ToSea", Matrix4x4.Rotate(sea.Rotation));
            ocean.SetMatrix("_ToSea", Matrix4x4.Rotate(sea.Rotation));
            ocean.SetVector("_Voyage", new Vector4(sea.Origin.x, sea.Origin.z, sea.Time, Ocean.Level));
            ocean.SetFloat("_Foundering", state.Foundering);
            daylight.transform.rotation = inverse * Quaternion.Euler(38, -48, 0);
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].SetPositionAndRotation(sea.ToDeck(sea.Float(moorings[i])), inverse);
                marks[i].gameObject.SetActive(marks[i].position.sqrMagnitude < 260 * 260);
            }
        }

        void CreateSloop()
        {
            var root = Ship = ShipFittings.Jackal();
            var ship = root.gameObject;

            kit=Instantiate(Resources.Load<GameObject>("JackalFittings")).transform;
            var source=kit.Find(ShipFittings.Socket).localPosition;
            kit.localScale=new Vector3(-Mathf.Sign(source.x),1,-Mathf.Sign(source.z));
            kit.SetParent(root,true);
            if (Vector3.Distance(kit.Find(ShipFittings.Socket).position,root.Find(ShipFittings.Socket).position)>.01f)
                throw new System.InvalidOperationException("Hold modules are off their socket");
            Finish = new ShipFinish();
            foreach (var mesh in ship.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = mesh.sharedMaterials;
                bool gun = ShipFinish.IsGun(mesh.name);
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = ShipPaint(materials[i],gun);
                mesh.sharedMaterials = materials;
            }
            Finish.Install(root,kit);

            Fit(new Refit());

            foreach (var point in new[] { new Vector3(-.85f,-.86f,-7.42f), new Vector3(-.55f,-.85f,-2.84f),
                new Vector3(-.65f,-.86f,3.32f), new Vector3(-.35f,-.86f,6.35f) })
            {
                var lamp = new GameObject("Hold lantern").AddComponent<Light>();
                lamp.transform.SetParent(root, true);
                lamp.transform.position = point;
                lamp.type = LightType.Point;
                lamp.color = new Color(1, .63f, .29f);
                lamp.range = 3.6f;
                lamp.intensity = 2.2f;
            }
        }

        internal Material ShipPaint(Material imported, bool gun)
        {
            var name = imported.name;
            if (!gun && Finish.Paint(name) is Material finish) return finish;
            if (paints.TryGetValue(name, out var paint)) return paint;
            var grain = Resources.Load<Texture2D>("JackalPaint/" + name) ?? Resources.Load<Texture2D>("Patrol/" + name);
            if (grain && !gun)
            {
                grain.anisoLevel = 4;
                grain.filterMode = FilterMode.Trilinear;
            }
            paint = new Material(basePaint) { name = name };
            paint.mainTexture = grain;
            paint.color = grain ? Color.white : imported.color;
            if (name == "Gold" || name == "Brass" || name == "Bronze" || name == "Iron")
            {
                paint.SetFloat("_Metallic", .32f);
                paint.SetFloat("_Smoothness", .52f);
            }
            if (name == "Amber")
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", new Color(2f, .86f, .13f));
            }
            return paints[name] = paint;
        }


        // Remote players have a simpler silhouette than the hired crew.
        // Hinge the existing parts at the hips, knees and shoulders.
        internal sealed class Shipmate
        {
            internal const float SeatAt=.58f, ShoulderAt=.85f;
            internal Transform Root,body;
            internal readonly Transform[] thighs=new Transform[2],boots=new Transform[2],arms=new Transform[2];
            internal bool Down { get; private set; }
            float heading;

            internal void Show(Vector3 feet,float yaw,CharacterHealth health,float blend)
            {
                if(!health.Dead && !Down)
                {
                    Root.position=Vector3.Lerp(Root.position,feet,blend);
                    Root.rotation=Quaternion.Euler(health.Disabled ? 15 : 0,yaw,0);
                    return;
                }
                var facing=Quaternion.Euler(0,yaw,0);
                if(!Down) heading=PirateModel.FallDirection(feet,facing,health.Travel,null,-1);
                Down=health.Dead;
                float t=health.FallenFor;
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                bool front=Mathf.Abs(heading)<90;
                float sign=front ? 1 : -1;
                float drop=Ease(.10f,SeatAt),rest=Ease(.42f,.87f);
                float bend=42*(Ease(.08f,.42f)-rest);
                float turn=(front ? heading : Mathf.DeltaAngle(180,heading))*drop;
                Root.SetPositionAndRotation(feet,facing*Quaternion.Euler(0,turn,0));
                body.localPosition=new Vector3(0,.66f-.46f*drop,.39f*drop*sign);
                body.localRotation=Quaternion.Euler(12*Ease(.06f,.26f)+
                    (83*sign-12)*Ease(.26f,ShoulderAt)-5*sign*(Ease(ShoulderAt,.93f)-Ease(.93f,1.14f)),0,0);
                for(int i=0;i<2;i++)
                {
                    float side=i*2-1;
                    thighs[i].localPosition=body.localPosition+Vector3.right*(.12f*side);
                    thighs[i].localRotation=Quaternion.Euler(sign*80*drop-bend,0,side*(10+5*i)*rest);
                    boots[i].localRotation=Quaternion.Euler(2*bend+sign*(18+4*i)*rest,0,0);
                    var shoulder=body.localPosition+body.localRotation*new Vector3(.31f*side,.635f,0);
                    var swing=body.localRotation*Quaternion.Euler(-27*(drop-rest),0,side*(30+24*i)*drop);
                    arms[i].SetLocalPositionAndRotation(shoulder+swing*Vector3.down*.295f,swing);
                }
            }
        }

        internal Shipmate MakeSailor(ulong id, Vector3 feet)
        {
            parent = new GameObject($"Sailor {id}").transform;
            parent.position = feet;
            var figure=new Shipmate { Root=parent };
            Transform Pivot(Transform root,string name,Vector3 at)
            {
                var pivot=new GameObject(name).transform;
                pivot.SetParent(root,false);
                pivot.localPosition=at;
                return pivot;
            }
            figure.body=Pivot(parent,"Hips",Vector3.up*.66f);
            var coat = id % 2 == 0 ? "BA3930" : "1B757A";
            for(int i=0;i<2;i++)
            {
                int sign=i*2-1;
                parent=figure.thighs[i]=Pivot(figure.Root,"Thigh",new Vector3(.12f*sign,.66f,0));
                Part("Leg",Vector3.down*.165f,new Vector3(.19f,.33f,.26f),Tar);
                parent=figure.boots[i]=Pivot(parent,"Knee",Vector3.down*.33f);
                Part("Boot",Vector3.down*.165f,new Vector3(.19f,.33f,.26f),Tar);
                // FirearmView drives the sleeves in the player's own frame.
                parent=figure.Root;
                figure.arms[i]=Part("Sleeve",new Vector3(.31f*sign,1,0),new Vector3(.14f,.59f,.21f),"FFDEAE");
            }
            parent=Pivot(figure.body,"Upper body",Vector3.down*.66f);
            Part("Coat", Vector3.up*.99f, new Vector3(.49f,.76f,.32f), coat);
            Part("Belt", Vector3.up*.87f, new Vector3(.52f,.11f,.36f), Tar);
            Part("Head", Vector3.up*1.53f, Vector3.one*.42f, "BC744D", PrimitiveType.Sphere);
            Round(Vector3.up*1.68f,.34f,.055f,Tar);
            Round(Vector3.up*1.77f,.22f,.16f,Tar);
            Round(Vector3.up*1.74f,.23f,.05f,Trim);
            parent=figure.Root;
            return figure;
        }

        Volume injury;
        readonly StunBlur blur = new();
        Vignette edges;

        void BlurPlayer(ScriptableRenderContext context, Camera camera)
        {
            if (blur.Strength > 0 && camera.transform == viewer)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(blur);
        }

        void LateUpdate()
        {
            reflection?.Align(session.Sea);
            var health = session.LocalHealth;
            bool active = health.Disabled && !session.Hull.Lost;
            if (!active && !injury) return;
            if (!injury)
            {
                injury = gameObject.AddComponent<Volume>();
                injury.isGlobal = true;
                injury.priority = 100;
                edges = injury.profile.Add<Vignette>();
                edges.smoothness.Override(.84f);
            }
            injury.weight = active ? 1 : 0;
            blur.Strength = 0;
            if (!active) return;
            float intensity = Mathf.SmoothStep(0,1,Mathf.Clamp01(health.Remaining/.65f));
            if (!health.Dead) blur.Strength = intensity;
            edges.color.Override(health.Dead ? Color.black : new Color(.24f,.015f,.01f));
            edges.intensity.Override((health.Dead ? .88f : .37f)*intensity);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BlurPlayer;
            if (injury)
            {
                Destroy(edges);
                Destroy(injury.profile);
            }
            swallowtail?.Close();
            reflection?.Dispose();
            waves?.Dispose();
            foreach (var paint in paints.Values) Destroy(paint);
            Destroy(ocean);
            Destroy(sky);
            Destroy(water);
            Destroy(holdWidths);
        }
    }
}
