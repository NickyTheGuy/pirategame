using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // Client-only blockout. Distances are local to the deck, with the mast at the origin.
    public sealed class DeckView : MonoBehaviour
    {
        const string Oak = "713D29", Trim = "E0A353", Tar = "322533", Paint = "174556";
        readonly Dictionary<string, Material> paints = new();
        Material basePaint, ocean;
        Transform parent;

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

        void Beam(string name, Vector3 a, Vector3 b, float width, float height, string color)
        {
            var beam = Part(name, (a + b) / 2, new Vector3(width, height, Vector3.Distance(a,b)), color);
            beam.localRotation = Quaternion.FromToRotation(Vector3.forward, (b-a).normalized);
        }

        void Round(Vector3 center, float radius, float height, string color)
        {
            Part("Turned wood", center, new Vector3(radius * 2, height / 2, radius * 2), color, PrimitiveType.Cylinder);
        }

        System.Collections.IEnumerator Start()
        {
            if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-deckCapture")) yield break;
            yield return new WaitForSecondsRealtime(3);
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
            System.IO.File.WriteAllBytes("Builds/Deck.png", image.EncodeToPNG());
            Destroy(image);
        }

        public void Create(Camera camera)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 75;
            camera.nearClipPlane = .04f;
            camera.farClipPlane = 700;
            var sun = FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(38, -48, 0);
            sun.color = new Color(1, .88f, .7f);
            sun.intensity = 2.1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f, .71f, .81f);

            var horizon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            horizon.name = "Sea and sky";
            Destroy(horizon.GetComponent<Collider>());
            horizon.transform.localScale = Vector3.one * 600;
            ocean = new Material(Resources.Load<Shader>("Seascape"));
            var renderer = horizon.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = ocean;

            parent = new GameObject("Sloop").transform;
            basePaint = Resources.Load<Material>("DeckPaint");
            string[] wood = { "B67548", "C38451", "B7794C", "D0925A", "CB8954" };
            for (int i = 0; i < 60; i++)
            {
                float z = DeckLayout.Stern + .125f + i * .25f;
                float span = DeckLayout.WidthAt(z);
                float seam = Mathf.Sin(i * 7.7f) * span * .57f;
                foreach (int sign in new[] { -1, 1 })
                {
                    float end = span * sign;
                    Part("Plank", new Vector3((end + seam)/2, -.1f, z),
                        new Vector3(Mathf.Abs(end-seam)-.009f, .2f, .241f), wood[(i*3+sign+2)%5]);
                }
            }

            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 Edge(float z) => new Vector3(sign * DeckLayout.WidthAt(z), 0, z);
                for (int z = -7; z <= 8; z++)
                {
                    var a = Edge(z);
                    Part("Stanchion", a + Vector3.up * .47f, new Vector3(.18f, 1.04f, .18f), Oak);
                    if (z == 8) break;
                    var b = Edge(z+1);
                    Beam("Hull", a - Vector3.up*.6f, b - Vector3.up*.6f, .21f, 2.2f, Paint);
                    Beam("Gunwale", a + Vector3.up, b + Vector3.up, .27f, .12f, Trim);
                    Beam("Bulwark", a + Vector3.up * .71f, b + Vector3.up * .71f, .14f, .19f, Paint);
                }
                foreach (float z in new[] { -2f, -.8f, .4f, 1.6f })
                    Beam("Shroud", Edge(z) + Vector3.up, Vector3.up * 8.6f, .04f, .04f, Tar);
            }
            foreach (float z in new[] { DeckLayout.Bow, DeckLayout.Stern })
            {
                var extent = Vector3.right * DeckLayout.WidthAt(z);
                var end = Vector3.forward * z;
                Beam("Transom", end - extent - Vector3.up*.4f, end + extent - Vector3.up*.4f, .2f, 2.7f, Paint);
                Beam("Cap", end - extent + Vector3.up, end + extent + Vector3.up, .26f, .12f, Trim);
            }
            Round(Vector3.up * 5, .22f, 10, Oak);
            Round(Vector3.up * .19f, .42f, .38f, Paint);
            foreach (float y in new[] { .35f, .62f, .72f, .82f, 2.4f, 3.3f, 8.7f })
                Round(Vector3.up * y, y < .4f ? .44f : .24f, .08f, Trim);
            Beam("Yard", new Vector3(-4,8,0), new Vector3(4,8,0), .19f, .19f, Oak);
            for (int i = 0; i < 12; i++)
            {
                float x = (i - 5.5f) * .58f;
                float bottom = 3.1f + x*x*.046f;
                Part("Canvas", new Vector3(x,(bottom+8)/2,.27f), new Vector3(.58f,8-bottom,.07f),
                    i % 2 == 0 ? "FFF0C3" : "F1DCA6");
                Part("Sail trim", new Vector3(x,bottom+.16f,.27f), new Vector3(.58f,.19f,.09f),"AD3D35");
            }
            Beam("Bowsprit", new Vector3(0,.9f,7.7f), new Vector3(0,2,11.8f), .19f,.19f,Oak);
            Beam("Stay", new Vector3(0,2,11.8f), Vector3.up*9, .045f,.045f,Tar);
        }

        public Transform MakeSailor(ulong id, Vector3 feet)
        {
            parent = new GameObject($"Sailor {id}").transform;
            parent.position = feet;
            var coat = id % 2 == 0 ? "BA3930" : "1B757A";
            foreach (int sign in new[] {-1,1})
            {
                Part("Boot", new Vector3(.12f*sign,.33f,0), new Vector3(.19f,.66f,.26f), Tar);
                Part("Sleeve", new Vector3(.31f*sign,1,0), new Vector3(.14f,.59f,.21f), "FFDEAE");
            }
            Part("Coat", Vector3.up*.99f, new Vector3(.49f,.76f,.32f), coat);
            Part("Belt", Vector3.up*.87f, new Vector3(.52f,.11f,.36f), Tar);
            Part("Head", Vector3.up*1.53f, Vector3.one*.42f, "BC744D", PrimitiveType.Sphere);
            Round(Vector3.up*1.68f,.34f,.055f,Tar);
            Round(Vector3.up*1.77f,.22f,.16f,Tar);
            Round(Vector3.up*1.74f,.23f,.05f,Trim);
            return parent;
        }

        void OnDestroy()
        {
            foreach (var paint in paints.Values) Destroy(paint);
            Destroy(ocean);
        }
    }
}
