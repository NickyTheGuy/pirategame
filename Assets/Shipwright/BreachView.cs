using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Repairs and water share the deck-space bearing of the cut in the inner planking.
    internal sealed class BreachView : MonoBehaviour
    {
        LeakJet jet;
        Gunnery.GunEffects chips;
        float struck = -1;
        Transform boards, stream;
        AudioSource rush, knocks;
        int side, previousHealth = 100, beat;
        bool patched;

        public sealed class Kit
        {
            readonly List<Material> materials = new();
            public readonly Material Split, Plank, Shadow, Iron, Water, Foam;
            public readonly AudioClip Flow, Hit, Knock, Splash;

            public Kit()
            {
                Material Paint(string color, string grain = null, bool bright = false)
                {
                    var paint = new Material(Resources.Load<Material>("DeckPaint"));
                    materials.Add(paint);
                    ColorUtility.TryParseHtmlString("#" + color, out var c);
                    paint.color = c;
                    if (grain != null) paint.mainTexture = Resources.Load<Texture2D>("JackalPaint/" + grain);
                    if (bright)
                    {
                        paint.EnableKeyword("_EMISSION");
                        paint.SetColor("_EmissionColor", c * .58f);
                    }
                    return paint;
                }

                Shadow = Paint("251418");
                Split = Paint("E58A3E");
                Plank = Paint("FFF2C8", "Ash");
                Iron = Paint("383543");
                Water = Paint("37BFD9", bright:true);
                Foam = Paint("C4F8F3", bright:true);
                Flow = Sound("Seawater", 2, 0, 0);
                Hit = Sound("Hull strike", .68f, 72, 6);
                Knock = Sound("Mallet", .22f, 172, 24);
                Splash = Sound("Bucket", .47f, 0, 8);
            }

            static AudioClip Sound(string name, float seconds, float tone, float decay)
            {
                const int rate = 22050;
                var samples = new float[(int)(rate * seconds)];
                var rng = new System.Random(518);
                float filtered = 0;
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)rate;
                    float noise = (float)rng.NextDouble() * 2 - 1;
                    filtered += (noise - filtered) * (tone > 0 ? .11f : .34f);
                    float wave = tone > 0 ? Mathf.Sin(2 * Mathf.PI * tone * t) * .46f : .06f * noise;
                    samples[i] = (filtered * .68f + wave) * Mathf.Exp(-decay * t) *
                        (.84f + .16f * Mathf.Sin(5 * Mathf.PI * t));
                }
                var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
                clip.SetData(samples, 0);
                return clip;
            }

            public void Dispose()
            {
                foreach (var m in materials) Destroy(m);
                Destroy(Flow); Destroy(Hit); Destroy(Knock); Destroy(Splash);
            }
        }

        Kit kit;
        internal static Transform Piece(Transform parent, string name, Material paint, Vector3 offset,
            Vector3 size, float roll = 0, PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = offset;
            t.localScale = size;
            t.localRotation = Quaternion.Euler(0,0,roll);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        int station;
        // Keep the station within the accessible hold, including damage above the ceiling.
        internal static float Height(float y) => Mathf.Clamp(y, -1.98f, -.44f);

        internal static Pose Location(int index, float height)
        {
            int side = HullDamage.Side(index);
            float z = HullDamage.Station(index);
            float y = Height(height);
            float width = HoldWater.Inside(z, y);
            return new Pose(new Vector3(side * (width - .055f), y, z), Quaternion.LookRotation(new Vector3(-side,
                (HoldWater.Inside(z, y+.05f) - width)*20, (HoldWater.Inside(z+.05f,y) - width)*20)));
        }

        public void Build(int index, Kit shared, Material water)
        {
            kit = shared;
            side = HullDamage.Side(index);
            station = index;
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(transform, false);
                return t;
            }
            boards = Group("Shored timbers");
            stream = Group("Sea spray");
            Piece(boards,"Tarred backing",kit.Shadow,new Vector3(0,0,-.04f),new Vector3(.76f,.433f,.087f));
            for (int j = -1; j <= 1; j+=2)
            {
                var board = Piece(boards, "Patch",kit.Plank,new Vector3(.014f*j,j*.119f,.045f),
                    new Vector3(.795f+.022f*j,.229f,.088f),j*.58f);
                for (int k=-1; k<=1; k+=2)
                    Piece(board, "Forged nail",kit.Iron,new Vector3(k*.37f,j*k*.073f,.51f),
                        new Vector3(.052f,.18f,.24f),0,PrimitiveType.Sphere);
            }
            jet = new LeakJet(stream,water,kit.Foam);
            chips = gameObject.AddComponent<Gunnery.GunEffects>();
            rush = gameObject.AddComponent<AudioSource>();
            rush.loop = true;
            rush.spatialBlend = 1;
            rush.minDistance = 2;
            rush.maxDistance = 15;
            rush.clip = kit.Flow;
            knocks = gameObject.AddComponent<AudioSource>();
            knocks.spatialBlend = .6f;
            knocks.minDistance = 2;
        }

        public void Show(HullDamage.Section s, float time, bool paused, float level)
        {
            if (transform.localPosition.y != Height(s.Height))
            {
                var location = Location(station, s.Height);
                transform.SetLocalPositionAndRotation(location.position, location.rotation);
            }
            boards.gameObject.SetActive(s.Patched);
            stream.gameObject.SetActive(s.Leaking);
            float severity = Mathf.Sqrt(Mathf.Min(2, s.Wet));
            if (s.Health < previousHealth)
            {
                struck = time;
                knocks.PlayOneShot(kit.Hit,1);
            }
            chips.InsideStrike(time<struck ? 1 : time-struck,level);
            if (s.Patched && !patched) knocks.PlayOneShot(kit.Knock,1);
            int next = (int)(s.Progress * 5);
            if (next > beat) knocks.PlayOneShot(kit.Knock,.75f);
            beat = next;
            previousHealth = s.Health;
            patched = s.Patched;
            if (s.Leaking) jet.Draw(time,severity,level,side,s.Fill,s.Radius);
            if (!s.Leaking || paused)
            {
                if (rush.isPlaying) rush.Stop();
                return;
            }
            rush.volume = .46f * severity;
            if (!rush.isPlaying) rush.Play();
        }

        void OnDestroy() => jet?.Close();
    }
}
