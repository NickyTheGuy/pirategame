using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PirateGame.Shipwright;

namespace PirateGame
{
    // Client-only ship and crew. Distances are local to the deck, with the mast at the origin.
    public sealed partial class DeckView : MonoBehaviour
    {
        const string Trim = "E0A353", Tar = "322533";
        readonly Dictionary<string, Material> paints = new();
        Material basePaint, ocean, sky;
        Shader sailcloth;
        const int Tiles = 8, Cells = 56;
        readonly Mesh[] water = new Mesh[Tiles * Tiles];
        FleetWater fleetWater;
        internal bool Sheltered(Vector3 eye) => fleetWater.Sheltered(eye);
        WaterView crossing;
        LooseTimber wreckage;
        Transform surface, skyBox;
        readonly Gunnery.GunEffects[] spray = new Gunnery.GunEffects[1 + PatrolBrig.Count];
        SurfaceWaves waves;
        SeaReflection reflection;
        DeckSession session;
        internal void Splash(Vector3 contact, float strength) => waves.Strike(contact, strength);
        internal void MuzzleWash(Vector3 muzzle,Vector3 bore,float time) => waves.Blast(muzzle,bore,time);
        Transform viewer;
        Camera viewCamera;
        Transform parent;
        public Transform Ship { get; private set; }
        internal BowerAnchors Anchors { get; set; }
        Transform kit;
        internal ShipFinish Finish { get; private set; }
        MaterialPropertyBlock canvas;
        Color mainCloth=Color.white,jibCloth=Color.white;
        internal Color JackalCloth(float z)=>z>0 ? jibCloth : mainCloth;

        // Distance at a reference 1080p, 65 degree view. The spyglass and
        // higher pixel densities keep the finer mesh further out.
        internal static float DetailScale(Camera camera)
        {
            const float reference = 1080f / .63707f; // tan(65° / 2)
            float angle = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            return Mathf.Clamp(angle * reference / Mathf.Max(1, camera.pixelHeight), .30f, 1.35f);
        }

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
                var dye=ShipFittings.PirateCanvas;
                if(i==0) mainCloth=dye.linear; else jibCloth=dye.linear;
                canvas.SetVector("_BaseColor",dye.linear);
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

        public void Capture(string name,int width=1280,int height=0)
        {
            System.IO.Directory.CreateDirectory("Builds");
            var camera = Camera.main;
            if (height == 0) height=width*9/16;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previous = RenderTexture.active;
            camera.targetTexture = target;
            var oldSky=skyBox.position;
            skyBox.position=camera.transform.position;
            ShowDisplays(session.Sea);
            camera.Render();
            skyBox.position=oldSky;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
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
                {
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                }
                // PlayerEffects requests the scene colour only when needed.
                data.requiresColorTexture = false;
                data.requiresDepthTexture = true;
            }
            var sun = daylight = FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(38, -48, 0);
            sun.color = new Color(1, .937f, .836f);
            sun.intensity = 2.54f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.49f, .635f, .825f);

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
            foreach (var map in Resources.LoadAll<Texture2D>("TradeWinds"))
            {
                if (map.name == "Cumulus") sky.SetTexture("_Cumulus", map);
                else
                {
                    sky.SetTexture("_Clouds", map);
                    ocean.SetTexture("_Clouds", map);
                }
            }
            renderer.sharedMaterial = sky;
            CreateSurface();
            viewCamera = camera;
            viewer = camera.transform;
            RenderPipelineManager.beginCameraRendering += PlayerEffects;
            session = GetComponent<DeckSession>();
            Stores = new DeckStores();
            StartCoroutine(LaunchDisplays());
            int waterLayer = LayerMask.NameToLayer("Water");
            horizon.layer = waterLayer;
            wreckage=new LooseTimber(transform) { Changed=session.HearTimber };
            waves = new SurfaceWaves(ocean,wreckage,Tiles*Cells/2);
            fleetWater = new FleetWater(ocean);
            crossing = new WaterView(ocean,Tiles*Cells/2);
            reflection = new SeaReflection(camera, ocean);
            for (int i = 0; i < spray.Length; i++)
            {
                spray[i] = new GameObject("Bow spray").AddComponent<Gunnery.GunEffects>();
                spray[i].transform.SetParent(transform, false);
            }

            basePaint = Resources.Load<Material>("DeckPaint");
            sailcloth = Resources.Load<Shader>("Sailcloth");
            Shader.SetGlobalTexture("_Brightwork",Resources.Load<Texture2D>("Brightwork"));
            Shader.SetGlobalTexture("_GunSmoke",Resources.Load<Texture2DArray>("GunSmoke"));
            Shader.SetGlobalTexture("_DeckShade",Resources.LoadAll<Texture2DArray>("Brightwork")[0]);
            // Unity requires native objects to be created after component construction.
            canvas = new MaterialPropertyBlock();
            CreateSloop();
            SetupRig();
            jackalMasts=new ClassicMasts(Ship,FleetWater.Player(1));
        }

        internal void SetArchipelago(WindwardMap map)
        {
            bool active = map;
            if (active)
            {
                ocean.SetTexture("_Sounding", map.Sounding);
                ocean.SetVector("_ChartBasis", WindwardMap.ChartBasis);
            }

            viewCamera.farClipPlane = active ? 12000 : 700;
            sky.SetFloat("_Archipelago", active ? 1 : 0);
            ocean.SetFloat("_Archipelago", active ? 1 : 0);
        }

        internal void SetWalkShore(bool enabled) => ocean.SetFloat("_WalkShore",enabled?1:0);

        internal void SurveyWater(Ocean.Frame frame, Vector3 centre, bool title = false)
        {
            skyBox.position = viewer.position;
            if (title)
            {
                ShowDisplays(frame);
                fleetWater.Hide();
            }
            else TouchWater(session.SailingSnapshot,frame,false);
            waves.HideGrid();
            ocean.SetFloat("_Survey", 1);
            ocean.SetFloat("_TitleSea", title ? 1 : 0);
            surface.position = frame.ToDeck(centre);
            SetWeather(frame);
            ocean.SetVector("_Voyage", new Vector4(centre.x, centre.z, frame.Time, Ocean.Level));
            dial.Show(false, 0, false);
        }

        internal void EndSurvey()
        {
            skyBox.position = Vector3.zero;
            ocean.SetFloat("_Survey", 0);
            ocean.SetFloat("_TitleSea", 0);
        }

        // Closely spaced vertices around the hull, widening towards the horizon.
        void CreateSurface()
        {
            surface = new GameObject("Ocean surface").transform;
            surface.gameObject.layer = LayerMask.NameToLayer("Water");
            ocean.renderQueue = sky.renderQueue - 1;
            ocean.EnableKeyword("JACKAL_WATER");
            ocean.SetFloat("_WaterBend",.55f);
            ocean.SetVectorArray("_Waves", Ocean.Waves);
            ocean.SetVectorArray("_WaveShape", WindWaves.Shape);
            ocean.SetVectorArray("_WindBands", Ocean.Wind);

            // Compute shared edges from the same integer grid. Each tile can
            // then be frustum culled independently, even with a zoomed view.
            const int n = Cells + 1, half = Tiles * Cells / 2;
            var points = new Vector3[n * n];
            var nodes = new Vector2[n * n];
            var triangles = new int[Cells * Cells * 6];
            int k = 0;
            for (int z = 1; z < n; z++)
            for (int x = 1; x < n; x++)
            {
                int v = x + z*n;
                triangles[k++] = v-n-1; triangles[k++] = v-1; triangles[k++] = v;
                triangles[k++] = v-n-1; triangles[k++] = v; triangles[k++] = v-n;
            }
            float Axis(int i) => WaterView.Axis(i-half,half);
            for (int row = 0; row < Tiles; row++)
            for (int col = 0; col < Tiles; col++)
            {
                for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    nodes[x + z*n] = new Vector2(col*Cells+x,row*Cells+z);
                    points[x + z*n] = new Vector3(Axis(col*Cells+x), 0, Axis(row*Cells+z));
                }

                var mesh = water[row*Tiles+col] = new Mesh
                    { name = $"Swell {col},{row}", vertices = points, uv = nodes, triangles = triangles };
                // Only the last row on each side stretches to the survey
                // horizon in Seascape.Vert. Allow for gale crests and wakes.
                var lo = points[0];
                var hi = points[^1];
                if (col == 0) lo.x = -40000;
                if (row == 0) lo.z = -40000;
                if (col == Tiles-1) hi.x = 40000;
                if (row == Tiles-1) hi.z = 40000;
                lo.y = Ocean.Level - 12;
                hi.y = Ocean.Level + 12;
                mesh.bounds = new Bounds((lo + hi) * .5f, hi - lo);
                mesh.UploadMeshData(true);
                var tile = new GameObject(mesh.name) { layer = surface.gameObject.layer };
                tile.transform.SetParent(surface, false);
                tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = tile.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = ocean;
            }
        }

        Vector2 cloudDrift;
        float lastWeatherTime;

        void SetWeather(Ocean.Frame frame)
        {
            var weather = SeaWind.Current;
            ocean.SetVector("_SeaState", weather.Surface);
            ocean.SetVector("_Air", weather.Air);
            Shader.SetGlobalVector("_CanvasWind",new Vector4(frame.Time,weather.Strength,
                weather.Direction.x,weather.Direction.y));
            // Integrate wind changes instead of moving the entire sky when
            // the bearing changes. Pause with the voyage.
            cloudDrift += weather.Direction * ((2 + 9*weather.Strength) * Mathf.Max(0, frame.Time-lastWeatherTime));
            lastWeatherTime = frame.Time;
            var offset = new Vector4(frame.Origin.x-cloudDrift.x, frame.Origin.z-cloudDrift.y,
                                     -cloudDrift.x, -cloudDrift.y);
            sky.SetVector("_CloudOrigin", offset);
            ocean.SetVector("_CloudOrigin", offset);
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
        readonly SailLoad[] loads=new SailLoad[2];
        readonly Transform[] marks = new Transform[6];
        readonly Vector3[] moorings = new Vector3[6];
        Light daylight;
        internal Vector3 ToSun => -daylight.transform.forward;

        ClassicMasts jackalMasts;
        void SetupRig()
        {
            wheel = Ship.Find("Wheel - spin Y");
            rudder = new Rudder(Ship);
            swallowtail=new PatrolFlag(Ship.Find("Swallowtail").GetComponent<MeshFilter>(),transform,6,true);
            dial = RudderDial.Create(viewCamera, transform);
            wheelRest = wheel.rotation;
            rim = wheel.GetComponent<Renderer>();
            for (int i = 0; i < folds.Length; i++)
            {
                string name = ShipFittings.Sails[i];
                var cloth = Ship.Find(name);
                var reef=session.Range.JackalHull.Reef(i);
                var fold=reef.Mount(name,Ship);
                loads[i].Lace(reef,Ship,Finish.Paint("Cord"));
                cloth.SetParent(fold, true);
                var rope = Ship.Find(name + " boltrope");
                if (rope) rope.SetParent(fold, true);
                folds[i] = fold;
                intact[i]=cloth.GetComponent<Renderer>();
                if (rope) seams[i]=rope.GetComponent<Renderer>();
                var tatters=new GameObject(name+" torn");
                tatters.transform.SetParent(fold,false);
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
            DressCanvas();
            wheel.rotation = Quaternion.AngleAxis(-state.Wheel * 270, Vector3.forward) * wheelRest;
            rudder.Set(state.Wheel);
            Anchors.Draw(this, state, sea);
            if(fitted==null) swallowtail.Wave(sea.Time,sea.Rotation,state.Speed);
            else
            {
                fitted.Rig.Wave(sea.Time,sea.Rotation,state.Speed);
                fitted.Rig.SetSail(state.Canvas,sea.Time,sea.Rotation,state.Speed);
                fitted.Rig.ShowCuts(session.Hull,fitted.Root,session.Range.JackalHull.Skin);
            }
            dial.Show(piloting, state.Wheel, state.Anchored);
            var wind=Quaternion.Inverse(sea.Rotation)*SeaWind.Current.Velocity-Vector3.forward*state.Speed;
            for(int i=0;fitted==null && i<2;i++)
            {
                int hits=session.Range.JackalHull.State(i).Hits;
                loads[i].Show(session.Range.JackalHull.Reef(i),folds[i],intact[i],torn[i],canvas,
                    sea.Time,wind,ShipFittings.Hoist(state.Canvas),hits,Quaternion.identity);
                intact[i].enabled=hits==0;
                torn[i].enabled=hits>0;
                if(seams[i]) seams[i].enabled=hits<3;
            }
            var masts=session.Range.JackalHull.Masts;
            if(fitted==null) jackalMasts.Show(masts,sea.Time);
            else fitted.Rig.ShowMasts(FleetWater.Player(session.PirateTier),masts,fitted.Root,sea.Time);
            try
            {
                TouchWater(state,sea,true);
                waves.Advance(sea);
            }
            finally { waves.FinishSpray(); }
            var inverse=Quaternion.Inverse(sea.Rotation);
            surface.SetPositionAndRotation(inverse * Vector3.down * sea.Origin.y, inverse);
            sky.SetMatrix("_ToSea", Matrix4x4.Rotate(sea.Rotation));
            ocean.SetMatrix("_ToSea", Matrix4x4.Rotate(sea.Rotation));
            SetWeather(sea);
            var voyage=new Vector4(sea.Origin.x,sea.Origin.z,sea.Time,Ocean.Level);
            ocean.SetVector("_Voyage",voyage);
            waves.BuildGrid(voyage,surface.localToWorldMatrix,fleetWater);
            daylight.transform.rotation = inverse * Quaternion.Euler(38, -48, 0);
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].SetPositionAndRotation(sea.ToDeck(sea.Float(moorings[i])), inverse);
                marks[i].gameObject.SetActive(marks[i].position.sqrMagnitude < 260 * 260);
            }
        }

        void TouchWater(Sailing.State state, Ocean.Frame sea, bool simulate)
        {
            fleetWater.Begin(viewer.position);
            if(simulate) waves.Begin();
            ShowDisplays(sea,fleetWater);
            var player=HullWaterline.Player(session.Vessel,WaterlineOffset);
            int slice=FleetWater.Player(session.PirateTier);
            if(simulate)
                wreckage.Observe(0,session.PirateTier,session.Hull,new Pose(sea.Origin,sea.Rotation),sea.Velocity,sea.Time,state.Foundering>0);
            spray[0].WaterMasts=session.Range.JackalHull.Masts;
            if (simulate)
                waves.Hull(true,new Pose(sea.Origin,sea.Rotation),player,state.Speed,
                    state.Foundering,sea,viewer,spray[0],fleetWater.Section(slice),FittedModel?.Rig,mainCloth);
            if (state.Foundering<=0)
                fleetWater.Add(Vector3.zero,Quaternion.identity,player,slice,state.Speed,spray[0]);

            var inverse=Quaternion.Inverse(sea.Rotation);
            for (int i=0;i<session.Range.Brigs.Length;i++)
            {
                ref var brig=ref session.Range.Brigs[i];
                var pose=brig.At(sea.Time);
                bool afloat=brig.Afloat(sea.Time);
                float speed=afloat ? brig.Speed : 0;
                var shape=HullWaterline.Patrol(brig);
                var centre=sea.ToDeck(pose.position);
                if(simulate)
                    wreckage.Observe(i+1,brig.Code,session.Range.Timber(i),pose,
                        pose.rotation*Vector3.forward*speed,sea.Time,!afloat);
                slice=FleetWater.Navy(brig);
                spray[i+1].WaterMasts=brig.Masts;
                if (simulate)
                    waves.Hull(false,pose,shape,speed,Mathf.Clamp01((sea.Time-brig.FounderedAt)/PatrolBrig.SinkSeconds),
                        sea,viewer,spray[i+1],fleetWater.Section(slice),session.Range.Ships[i]?.Rig);
                if (afloat && session.ShowingDeck && centre.sqrMagnitude<400*400)
                    fleetWater.Add(centre,inverse*pose.rotation,shape,slice,speed,spray[i+1]);
            }
            wreckage.Draw(sea,this,simulate && session.ShowingDeck);
            session.ShowCompany(fleetWater,simulate ? waves : null,viewer);
            fleetWater.Publish(sea);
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
                string part=mesh.name;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = ShipPaint(materials[i],part);
                mesh.sharedMaterials = materials;
            }
            Finish.Install(root,kit);
            jackalStores = Stores.Live(root, "P1", alignWorld: true);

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

        readonly Dictionary<(Material paint,bool deck),Material> weathered=new();
        Shader wetOak;
        internal Material ShipPaint(Material imported,string part)
        {
            bool jackal=part=="Weather deck - hatch opening";
            var dry=PaintShip(imported,ShipFinish.IsGun(part),jackal);
            // Deck and hull can share a stain, but only the shell meets the water.
            bool deck=jackal || part is "Sole" or "Weather deck" or "Quarterdeck" or
                "Interior Hold sole" or "Interior Lower deck sole";
            if(deck && (!dry.IsKeywordEnabled("_NORMALMAP") || dry.GetFloat("_Metallic")>.1f)) return dry;
            if(!deck && !part.EndsWith("strakes") && !part.EndsWith("shell") && !part.EndsWith("open gunports") &&
                !part.EndsWith("bulwarks") && !part.EndsWith("rubbing wales") && !part.EndsWith("wales and gilding") &&
                !part.StartsWith("Transom") && !part.Contains("solid stern")) return dry;
            if(weathered.TryGetValue((dry,deck),out var wet)) return wet;
            if(!wetOak) wetOak=Resources.Load<Shader>("WetOak");
            wet=new Material(wetOak){name=dry.name};
            wet.CopyPropertiesFromMaterial(dry);
            if(deck) wet.EnableKeyword("_DECK_TIMBER");
            return weathered[(dry,deck)]=wet;
        }

        Material PaintShip(Material imported,bool gun,bool exposed)
        {
            var name = imported.name;
            if (!gun && Finish.Paint(exposed ? "Deck "+name : name) is Material finish) return finish;
            if (paints.TryGetValue(name, out var paint)) return paint;
            var grain = Resources.Load<Texture2D>("JackalPaint/" + name) ?? Resources.Load<Texture2D>("Patrol/" + name);
            if (grain && !gun)
            {
                grain.anisoLevel = 4;
                grain.filterMode = FilterMode.Trilinear;
            }
            bool canvas = name is "Jackal" or "Jib" or "Fore stay" or "Unmarked flax" or "Unmarked flax - topsail" or "Ivory linen";
            paint = canvas ? new Material(sailcloth) : new Material(basePaint);
            paint.name = name;
            paint.mainTexture = grain;
            paint.color = name is "Jackal" or "Jib" ? ShipFittings.PirateCanvas
                : canvas || grain ? Color.white : imported.color;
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
            internal Transform Root;
            internal PirateModel Rig;
            internal Transform body => Rig.Torso;
            internal bool Down { get; private set; }

            internal void Show(Vector3 feet,float yaw,CharacterHealth health,float blend,Vector3 flinch=default,float lowered=0,bool airborne=false,
                FirearmView weapon=null)
            {
                var previous=Root.position;
                Root.SetPositionAndRotation(health.Dead ? feet : Vector3.Lerp(previous,feet,blend),
                    Quaternion.Euler(0,yaw,0));
                Down=health.Dead;
                if(Down)
                {
                    Rig.FreeArm(true);
                    Rig.FreeArm(false);
                    Rig.Fall(health,Vector3.zero,0,null,-1,Root,weapon);
                }
                else
                {
                    Rig.Root.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    Rig.MovePlayer(Root.position-previous,health.Disabled,flinch,lowered,airborne,health);
                }
            }
        }

        internal Shipmate MakeSailor(ulong id, Vector3 feet)
        {
            parent=new GameObject($"Sailor {id}").transform;
            parent.position=feet;
            var rig=new PirateModel(PirateModel.Player,parent,(int)id) { HomeDeck=session };
            rig.MovePlayer(Vector3.zero,false);
            return new Shipmate { Root=parent,Rig=rig };
        }

        Volume injury;
        readonly StunBlur blur = new();
        Vignette edges;

        // A sailor behind the camera can still cast a shadow onto the deck.
        // Clip the swept sphere against all planes along the same ray. The
        // reflection has its own oblique frustum and never renders shadows.
        internal readonly List<PirateModel> WatchModels=new();
        readonly Plane[] eyePlanes=new Plane[6],waterPlanes=new Plane[6];
        Matrix4x4 watchView;
        bool watchClipped,steadyView;
        Vector3 watchEye,watchSun,watchUp,watchForward;
        float deepestReceiver,lightFall,shadowRange;
        Quaternion watchLook;
        float watchFov,watchAspect;

        // Five metres covers bent limbs, a falling body and shadow filtering.
        bool Outside(Plane[] planes,Vector3 centre,Vector3 ray,float margin=5)
        {
            float enter=0,leave=float.PositiveInfinity;
            foreach(var plane in planes)
            {
                float distance=plane.GetDistanceToPoint(centre)+margin;
                float rate=Vector3.Dot(plane.normal,ray);
                if(distance<0)
                {
                    if(rate<=0) return true;
                    enter=Mathf.Max(enter,-distance/rate);
                }
                else if(rate<0) leave=Mathf.Min(leave,-distance/rate);
                // For example, a shadow may drop through the lower edge
                // long before it could cross a side of the view.
                if(enter>leave) return true;
            }
            if(enter<=0) return false; // The sailor can be seen directly.
            // Only the shadow could still enter the view. Its first
            // possible contact must be above the submerged hulls and in
            // reach of the active pipeline's last shadow cascade.
            var first=centre+enter*ray;
            if(lightFall>0 && Vector3.Dot(first,watchUp)<deepestReceiver-margin) return true;
            return Vector3.Dot(watchForward,ray)>=0 &&
                Vector3.Dot(first-watchEye,watchForward)>shadowRange+margin;
        }

        internal void BeginWatchFrame()
        {
            WatchModels.Clear();
            // Use the same shadow and reflection tests for our own deck.
            // This only culls renderers. Every hire keeps its full pose.
            session.GatherHires(WatchModels);
            steadyView=watchClipped && (viewer.position-watchEye).sqrMagnitude<.16f &&
                Mathf.Abs(Quaternion.Dot(viewer.rotation,watchLook))>.99996f &&
                viewCamera.fieldOfView==watchFov && viewCamera.aspect==watchAspect;
        }

        // Hold a settled stance only if the last complete view also ruled
        // out shadows and reflections, with room for movement before the
        // next camera draw. A turn, zoom or camera cut forces a fresh pose.
        internal bool StillOutside(PirateModel model)
        {
            if(!steadyView || !model.Wardrobe.Hidden) return false;
            var centre=model.Root.position+Vector3.up;
            return Outside(eyePlanes,centre,watchSun,8) &&
                (!reflection.Mirror || Outside(waterPlanes,centre,Vector3.zero,8));
        }

        void UpdateWatchVisibility()
        {
            if(WatchModels.Count==0) return;
            watchView=viewCamera.cullingMatrix;
            GeometryUtility.CalculateFrustumPlanes(watchView,eyePlanes);
            bool reflected=reflection.Mirror;
            if(reflected) GeometryUtility.CalculateFrustumPlanes(reflection.Mirror,waterPlanes);
            watchEye=viewer.position;
            watchLook=viewer.rotation;
            watchFov=viewCamera.fieldOfView;
            watchAspect=viewCamera.aspect;
            watchSun=daylight.transform.forward;
            watchForward=viewer.forward;
            var sea=session.Sea;
            watchUp=Quaternion.Inverse(sea.Rotation)*Vector3.up;
            // This is below the full 14 m planking depth, including the
            // bilge and storm troughs. Sky and distant seabed cast no deck shadows.
            deepestReceiver=Ocean.Level-sea.Origin.y-16;
            lightFall=-Vector3.Dot(watchSun,watchUp);
            shadowRange=GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset active
                ? active.shadowDistance : float.PositiveInfinity;
            watchClipped=false;
            foreach(var model in WatchModels)
            {
                var centre=model.Root.position+Vector3.up;
                bool hidden=Outside(eyePlanes,centre,watchSun) &&
                    (!reflected || Outside(waterPlanes,centre,Vector3.zero));
                model.Wardrobe.OutsideView(hidden);
                watchClipped|=hidden;
            }
        }

        void PlayerEffects(ScriptableRenderContext context, Camera camera)
        {
            // A manual capture can change the camera after LateUpdate.
            if(watchClipped && camera!=reflection.Mirror &&
               (camera!=viewCamera || camera.cullingMatrix!=watchView))
            {
                foreach(var model in WatchModels) model.Wardrobe.OutsideView(false);
                watchClipped=false;
            }
            if (camera.transform != viewer)
            {
                if(camera.orthographic) ocean.SetFloat("_ShallowLight",0);
                return;
            }
            bool atSea=session.ShowingDeck && !session.Surveying && surface.gameObject.activeSelf &&
                (camera.cullingMask & (1<<surface.gameObject.layer))!=0;
            // The moving spyglass needs the sea in its earlier opaque scene
            // copy. Otherwise draw waves and sky first in the transparent
            // queue, still writing depth ahead of the smoke, bilge and spray.
            bool transmit=atSea && !camera.orthographic && session.Spyglass?.InFrame!=true;
            var data=camera.GetUniversalAdditionalCameraData();
            data.requiresColorTexture=transmit || session.Spyglass?.InFrame==true;
            int last=(int)RenderQueue.GeometryLast;
            int waterQueue=transmit ? last+1 : last-1;
            if(ocean.renderQueue!=waterQueue)
            {
                ocean.renderQueue=waterQueue;
                sky.renderQueue=waterQueue+1;
            }
            ocean.SetFloat("_ShallowLight",transmit && !opaqueReference ? 1 : 0);
            if(atSea && crossing.Touching(surface,viewer.position,session.Sea,fleetWater))
                data.scriptableRenderer.EnqueuePass(crossing);
            if (blur.Strength > 0)
                data.scriptableRenderer.EnqueuePass(blur);
            session.Spyglass?.Enqueue();
            session.ToolView?.PoseArm();
        }

        bool InsideClosedHold()
        {
            // An intact hold has no sightline down to the ocean. Wait until the
            // camera itself has followed the sailor below the hatch. Keep the sky,
            // bilge and wave simulation live, including while the sea is hidden.
            var eye = viewer.position;
            return eye.y < -.35f && eye.y > DeckLayout.Hold &&
                session.Playing && !session.Surveying && !session.Hull.Lost &&
                session.LocalFeet.y == DeckLayout.Hold && session.Hull.Leaks == 0 &&
                DeckLayout.Clear(eye.x, eye.z, true, 0);
        }

        void LateUpdate()
        {
            bool showSea = !InsideClosedHold();
            if (surface.gameObject.activeSelf != showSea) surface.gameObject.SetActive(showSea);
            reflection.Align(session.Sea, showSea);
            UpdateWatchVisibility();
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
            CloseDock();
            Anchors?.Close();
            RenderPipelineManager.beginCameraRendering -= PlayerEffects;
            if (injury)
            {
                Destroy(edges);
                Destroy(injury.profile);
            }
            jackalMasts?.Close();
            swallowtail?.Close();
            reflection?.Dispose();
            waves?.Dispose();
            wreckage?.Close();
            fleetWater?.Dispose();
            foreach (var paint in paints.Values) Destroy(paint);
            foreach (var paint in weathered.Values) Destroy(paint);
            Destroy(ocean);
            Destroy(sky);
            foreach (var tile in water) Destroy(tile);
            if (surface) Destroy(surface.gameObject);
        }
    }
}
