using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // A moving surface clipped to the inside of the Red Jackal's loft. The mesh has no physics.
    internal sealed class HoldWater : MonoBehaviour
    {
        internal const float Aft = -8.36f, Forward = 6.8f;
        const int Rows = 68, Columns = 23;
        readonly Vector3[] points = new Vector3[Rows * Columns];
        Mesh mesh;
        Material sea;
        internal Material Surface => sea;
        Texture2D ripples;
        MeshRenderer surface;
        public float Level { get; private set; }

        // The Red Jackal loft is defined by deck stations. At depth, both ends
        // rake towards the mast. Return the actual longitudinal position at y.
        internal static float StationAt(float station, float y, out float depth)
        {
            float aft = Mathf.Pow(Mathf.Max(0, -station / 10.5f), 3);
            float bow = Mathf.Max(0, station / 8.5f);
            depth = -y / (3.55f - .9f * aft - 1.08f * Mathf.Pow(bow, 4));
            return station + Mathf.Pow(depth, 1.7f) * (1.85f * aft - 1.47f * bow * bow * bow);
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
            mesh.MarkDynamic();
            var uv = new Vector2[points.Length];
            var triangles = new int[(Rows - 1) * (Columns - 1) * 6];
            int t = 0;
            for (int i = 0; i < points.Length; i++)
            {
                int row = i / Columns, col = i % Columns;
                uv[i] = new Vector2(col * .115f, row * .093f);
                if (col == Columns - 1 || row == Rows - 1) continue;
                triangles[t++] = i; triangles[t++] = i + Columns; triangles[t++] = i + 1;
                triangles[t++] = i + 1; triangles[t++] = i + Columns; triangles[t++] = i + Columns + 1;
            }
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface = gameObject.AddComponent<MeshRenderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.enabled = false;
            sea = new Material(Resources.Load<Material>("DeckPaint"));
            sea.SetFloat("_Smoothness", .82f);
            sea.EnableKeyword("_EMISSION");
            sea.SetColor("_EmissionColor", new Color(.008f, .07f, .09f));
            ripples = new Texture2D(128,128,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float a = x * Mathf.PI / 64, b = y * Mathf.PI / 64;
                    float light = Mathf.Sin(a * 3 + Mathf.Sin(3*b)) + Mathf.Cos(b * 6 + Mathf.Sin(4*a))
                        + .6f * Mathf.Sin(9*b - 2*a + Mathf.Cos(3*a));
                    float rim = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(light) * 4);
                    var blue = Color.Lerp(new Color(.055f,.34f,.41f), new Color(.13f,.63f,.66f), .5f + .2f*light);
                    ripples.SetPixel(x,y,Color.Lerp(blue,new Color(.55f,.93f,.89f),rim * .65f));
                }
            ripples.Apply(true,true);
            sea.mainTexture = ripples;
            surface.sharedMaterial = sea;
        }

        public void Show(float fraction, float time)
        {
            Level = DeckLayout.Hold + .009f + fraction * 1.38f;
            surface.enabled = fraction > 0;
            if (!surface.enabled) return;
            float amplitude = Mathf.Min(.037f, fraction * .5f);
            float level = Level;
            sea.mainTextureOffset = new Vector2(.035f * time, Mathf.Sin(time * .6f) * .079f);
            for (int row = 0; row < Rows; row++)
            {
                float z = Mathf.Lerp(Aft, Forward, row / (Rows - 1f));
                float half = Inside(z, level) + .042f;
                for (int col = 0; col < Columns; col++)
                {
                    float x = half * (col * 2f / (Columns - 1) - 1);
                    float wave = .61f * Mathf.Sin(3.2f*x + 2*z + time*2) +
                        .39f * Mathf.Cos(time*3 - 4*z + 2.6f*x);
                    points[row * Columns + col] = new Vector3(x, level + wave * amplitude, z);
                }
            }
            mesh.vertices = points;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(sea);
            Destroy(ripples);
        }
    }
}
