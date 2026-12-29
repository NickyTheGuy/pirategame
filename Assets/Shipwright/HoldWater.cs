using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Cosmetic floodwater inside the Jackal loft or the fitted hull profile.
    internal sealed class HoldWater : MonoBehaviour
    {
        // Two spans per model station. The GPU follows the hull at the displaced height.
        const int Rows = 97, Columns = 33;
        Mesh mesh;
        Material sea, bilge;
        internal Material Surface => sea;
        Texture2D ripples;
        MeshRenderer surface;
        public float Level { get; private set; }
        float shown, amplitude, clock, floor, beam, length, step;
        Vector2 fall,slope;
        BilgePools pools;
        PirateHull fitted;
        static readonly int Water=Shader.PropertyToID("_Water"), Keel=Shader.PropertyToID("_Keel"),
            Flow=Shader.PropertyToID("_Flow");

        // The Red Jackal loft is defined by deck stations. At depth, both ends
        // rake towards the mast. Return the actual longitudinal position at y.
        internal static float StationAt(float station, float y, out float depth)
        {
            float draft = Profile(station, out float rake);
            depth = -y / draft;
            return station + Mathf.Pow(depth, 1.7f) * rake;
        }

        static float Profile(float station, out float rake)
        {
            float aft = Mathf.Pow(Mathf.Max(0, -station / 10.5f), 3);
            float bow = Mathf.Max(0, station / 8.5f);
            rake = 1.85f * aft - 1.47f * bow * bow * bow;
            return 3.55f - .9f * aft - 1.08f * Mathf.Pow(bow, 4);
        }

        internal static float Inside(float z, float y)
        {
            float station = z;
            float depth = 0;
            for (int pass = 0; pass < 3; pass++)
                station += z - StationAt(station, y, out depth);
            return HalfBeam(station, depth) - .105f;
        }

        internal static float HalfBeam(float station, float depth) =>
            DeckLayout.WidthAt(station) * (1 - .97f * Mathf.Pow(depth, 3.15f)) +
                .06f * Mathf.Sin(Mathf.PI * depth);

        void Awake()
        {
            mesh = new Mesh { name = "Bilge surface" };
            var points = new Vector3[Rows * Columns];
            var uv = new Vector2[points.Length];
            var triangles = new int[(Rows - 1) * (Columns - 1) * 6];
            int t = 0;
            for (int row = 0; row < Rows; row++)
            {
                float station = Mathf.Lerp(DeckLayout.Stern, DeckLayout.Bow, row / (Rows - 1f));
                float draft = Profile(station, out float rake);
                var loft = new Vector2(DeckLayout.WidthAt(station), rake);
                for (int col = 0; col < Columns; col++)
                {
                    int i = row * Columns + col;
                    points[i] = new Vector3(col * 2f / (Columns - 1) - 1, 1 / draft, station);
                    uv[i] = loft;
                    if (col == Columns - 1 || row == Rows - 1) continue;
                    triangles[t++] = i; triangles[t++] = i + Columns; triangles[t++] = i + 1;
                    triangles[t++] = i + 1; triangles[t++] = i + Columns; triangles[t++] = i + Columns + 1;
                }
            }
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(0, -1.6f, -1), new Vector3(6, 1.6f, 19));
            mesh.UploadMeshData(true);
            gameObject.layer = LayerMask.NameToLayer("Water");
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface = gameObject.AddComponent<MeshRenderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.enabled = false;
            sea = new Material(Resources.Load<Material>("DeckPaint"));
            sea.SetFloat("_Smoothness", .82f);
            sea.EnableKeyword("_EMISSION");
            sea.SetColor("_EmissionColor", new Color(.008f, .07f, .09f));
            ripples = new Texture2D(128,128,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Repeat };
            var pixels = ripples.GetPixelData<Color32>(0);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float a = x * Mathf.PI / 64, b = y * Mathf.PI / 64;
                    float light = Mathf.Sin(a * 3 + Mathf.Sin(3*b)) + Mathf.Cos(b * 6 + Mathf.Sin(4*a))
                        + .6f * Mathf.Sin(9*b - 2*a + Mathf.Cos(3*a));
                    float rim = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(light) * 4);
                    var blue = Color.Lerp(new Color(.055f,.34f,.41f), new Color(.13f,.63f,.66f), .5f + .2f*light);
                    pixels[y*128+x] = Color.Lerp(blue,new Color(.55f,.93f,.89f),rim * .65f);
                }
            ripples.Apply(true,true);
            sea.mainTexture = ripples;
            bilge = new Material(Resources.Load<Shader>("Bilge"));
            bilge.SetTexture("_Ripples", ripples);
            surface.sharedMaterial = bilge;
            bilge.SetTexture("_Planking",Resources.Load<Texture2DArray>("Planking"));
            ResetHold(null);
        }

        internal void ResetHold(PirateHull ship)
        {
            fitted=ship;
            clock=shown=amplitude=step=0;
            fall=slope=default;
            pools?.Empty();
            floor=ship==null ? DeckLayout.Hold : PirateWalk.Hold;
            Level=floor+.009f;
            beam=ship?.beam ?? 5.7f;
            length=ship?.length ?? 19;
            bilge.SetVector(Keel,new Vector4(beam,length,ship==null ? -1 : FleetWater.Player(ship.tier),floor));
            surface.localBounds=new Bounds(new Vector3(0,floor+.78f,ship==null ? -1 : 0),
                new Vector3(beam+.6f,2,length+.6f));
            surface.enabled=false;
        }

        // Ease only the rendered water. The HUD, leaks, pumps, buoyancy
        // and sounds always use the simulated amount at the current tick.
        internal void Show(float fraction,float time,Quaternion orientation,PirateHull ship)
        {
            if(fitted!=ship || time<clock) ResetHold(ship);
            step=time-clock;
            if(clock==0 || fraction>=1) shown=fraction;
            else shown=Mathf.MoveTowards(shown,fraction,.48f*step);
            clock=time;
            Level=floor+.009f+shown*1.38f;
            amplitude=Mathf.Min(.037f,shown*.5f);
            if(shown<=0)
            {
                if(surface.enabled)
                {
                    surface.enabled=false;
                    pools?.Empty();
                }
                slope=fall=default;
                return;
            }
            surface.enabled=true;
            pools??=new BilgePools(bilge);
            pools.Begin(time,step,beam,length);

            // A rolling ship tips the water towards its low rail. Lag the
            // response and limit the slope so the floor stays below it even
            // at the corners. Use the same slope for spray contacts.
            var up=Quaternion.Inverse(orientation)*Vector3.up;
            var gravity=new Vector2(-up.x,-up.z);
            fall=Vector2.Lerp(fall,gravity,1-Mathf.Exp(-3.6f*step));
            float head=Mathf.Min(.19f,shown*.84f);
            float drop=.5f*(Mathf.Abs(fall.x)*beam+Mathf.Abs(fall.y)*(length+2));
            slope=fall*Mathf.Min(.52f,head/Mathf.Max(drop,.0001f));
            float drift=Mathf.Sin(time*.6f)*.079f;
            bilge.SetVector(Water,new Vector4(Level,amplitude,time,drift));
            bilge.SetVector(Flow,new Vector4(slope.x,slope.y,shown,0));
            sea.mainTextureOffset=new Vector2(.035f*time,drift);
        }

        internal void Feed(int index,Vector3 splash,float flow)
        {
            if(shown>0) pools.Feed(index,splash,flow);
        }

        internal void Spread()
        {
            if(shown>0) pools.Paint(shown,fall);
        }

        // Match the vertex waves at the end of each stream in deck metres.
        internal float Height(Vector3 p) => Level+slope.x*p.x+slope.y*p.z+amplitude*(
            .61f*Mathf.Sin(3.2f*p.x+2*p.z+clock*2)+
            .39f*Mathf.Cos(clock*3-4*p.z+2.6f*p.x));

        void OnDestroy()
        {
            pools?.Close();
            Destroy(mesh);
            Destroy(sea);
            Destroy(bilge);
            Destroy(ripples);
        }
    }
}
