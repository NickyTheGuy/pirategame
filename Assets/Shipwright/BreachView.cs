using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Each mark sits on the inner planking of the playable hull, separate from the refit meshes.
    internal sealed class BreachView : MonoBehaviour
    {
        const int Beads = 24;
        readonly Transform[] spray = new Transform[Beads];
        Transform wound, boards, stream;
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

        public void Build(int index, Kit shared)
        {
            kit = shared;
            side = HullDamage.Side(index);
            float z = HullDamage.Station(index);
            const float y = -1.59f;
            float width = HoldWater.Inside(z, y);
            transform.localPosition = new Vector3(side * (width - .055f), y, z);
            transform.localRotation = Quaternion.LookRotation(new Vector3(-side,
                (HoldWater.Inside(z, y+.05f) - width)*20, (HoldWater.Inside(z+.05f,y) - width)*20));
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(transform, false);
                return t;
            }
            wound = Group("Splintered planks");
            boards = Group("Shored timbers");
            stream = Group("Sea spray");
            for (int i = 0; i < 5; i++)
            {
                float span = .52f - Mathf.Abs(2-i) * .125f;
                Piece(wound, "Fracture", kit.Shadow, new Vector3(.03f * Mathf.Sin(5*i), .067f*(i-2), 0),
                    new Vector3(span,.079f,.045f),i%2==0 ? -9 : 7);
                for (int j=-1; j<=1; j+=2)
                    Piece(wound,"Exposed grain",kit.Split,new Vector3(j*span*.53f,.067f*(i-2),.022f),
                        new Vector3(.122f,.028f,.038f), j*(i-2)*15);
            }
            for (int j = -1; j <= 1; j+=2)
            {
                var board = Piece(boards, "Patch",kit.Plank,new Vector3(0,j*.119f,.025f),
                    new Vector3(.79f,.224f,.09f),j*1.6f);
                for (int k=-1; k<=1; k+=2)
                    Piece(board, "Forged nail",kit.Iron,new Vector3(k*.37f,0,.52f),
                        new Vector3(.06f,.23f,.29f),0,PrimitiveType.Sphere);
            }
            for (int i=0; i<Beads; i++)
                spray[i] = Piece(stream,"Spindrift",i>=12 ? kit.Foam : kit.Water,Vector3.zero,
                    Vector3.one * .06f,0,PrimitiveType.Sphere);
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
            wound.gameObject.SetActive(s.Health < HullDamage.MaxHealth);
            boards.gameObject.SetActive(s.Patched);
            stream.gameObject.SetActive(s.Leaking);
            float severity = s.Flow > 2 ? 1.4f : s.Leaking ? 1 : .68f;
            wound.localScale = Vector3.one * severity;
            if (s.Health < previousHealth) knocks.PlayOneShot(kit.Hit,1);
            if (s.Patched && !patched) knocks.PlayOneShot(kit.Knock,1);
            int next = (int)(s.Progress * 5);
            if (next > beat) knocks.PlayOneShot(kit.Knock,.75f);
            beat = next;
            previousHealth = s.Health;
            patched = s.Patched;
            if (!s.Leaking || paused)
            {
                if (rush.isPlaying) rush.Stop();
                return;
            }
            rush.volume = .46f * severity;
            if (!rush.isPlaying) rush.Play();
            // Follow a jet to the moving surface. As it submerges, foam marks the source.
            float drop = Mathf.Max(0,transform.position.y - level);
            float flight = (.17f + Mathf.Sqrt(.17f*.17f + 3.64f*drop)) / 1.82f;
            if (level >= transform.position.y) flight = 0;
            float reach = Mathf.Max(flight*1.07f*severity,transform.position.y < level ? .23f : 0);
            Vector3 splash = new Vector3(transform.position.x - side * reach,level+.018f,transform.position.z);
            for (int i = 0; i < Beads; ++i)
            {
                var bead = spray[i];
                if (i < 12 && flight > 0)
                {
                    float f = (i+.5f)/12 * flight;
                    float radius = severity * (.128f - .035f*f + .017f*Mathf.Sin(time*18-15*f));
                    bead.position = transform.position + new Vector3(-side*f*1.07f*severity,
                        .17f*f-.91f*f*f,.013f*Mathf.Sin(11*f+time*9));
                    bead.rotation = Quaternion.LookRotation(new Vector3(-side*1.07f*severity,.17f-1.82f*f,0));
                    bead.localScale = new Vector3(radius,radius,.245f*severity);
                }
                else
                {
                    float t = Mathf.Repeat(time * (1.9f + .15f*(i%5)) + .381f*i,1);
                    float angle = 2.4f*i;
                    float hop = i%3 == 0 ? .56f*t*(1-t) : .005f;
                    float r = (i%3 == 0 ? .046f : .15f)*(1-.66f*t);
                    bead.position = splash + new Vector3(t*.36f*Mathf.Cos(angle),hop,t*.36f*Mathf.Sin(angle));
                    bead.rotation = Quaternion.identity;
                    bead.localScale = new Vector3(r, r*.53f, r);
                }
            }
        }
    }
}
