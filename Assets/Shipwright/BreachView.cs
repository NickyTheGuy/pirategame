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
        Transform[] braces;
        int seatedBoards;
        AudioSource rush, knocks;
        int previousHits, beat;
        float covered;

        public sealed class Kit
        {
            readonly List<Material> materials = new();
            public readonly Material Split, Plank, Shadow, Iron, Water;
            public readonly AudioClip Flow, Hit, Knock, Splash;
            readonly VoiceTakes mallets, buckets;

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
                Flow = Sound("Seawater", 2, 0, 0);
                Hit = Sound("Hull strike", .68f, 72, 6);
                Knock = Sound("Mallet", .22f, 172, 24);
                Splash = Sound("Bucket", .47f, 0, 8);
                // Each kit belongs to one listener. All holes share the mallet,
                // including both repair strokes and seating a reinforcing board.
                mallets = new VoiceTakes("DeckAudio/Mallet", 3, Knock);
                buckets = new VoiceTakes("DeckAudio/Bucket", 3, Splash);
            }

            internal AudioClip Strike(AudioSource source, float gain) => Play(source, mallets, gain);
            internal AudioClip Bail(AudioSource source) => Play(source, buckets, .8f);

            static AudioClip Play(AudioSource source, VoiceTakes takes, float gain)
            {
                if (!source.isActiveAndEnabled) return null;
                var clip = takes.Next();
                source.PlayOneShot(clip, gain);
                return clip;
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

        // Real strikes keep the contact and surface orientation in deck coordinates.
        // Practice hits have no contact normal, so place them on the inside of the loft.
        internal static Pose Location(HullDamage.Hole cut)
        {
            var normal = new Vector3(cut.Nx,cut.Ny,cut.Nz);
            if (normal.sqrMagnitude > .01f)
            {
                var inward = -normal.normalized;
                var point = new Vector3(cut.X,cut.Y,cut.Z);
                return new Pose(point + inward*.16f, Quaternion.LookRotation(inward,
                    Mathf.Abs(inward.y) > .85f ? Vector3.forward : Vector3.up));
            }
            int side = HullDamage.Side(cut.Section);
            float z = cut.Z, y = Mathf.Clamp(cut.Y,-1.98f,-.44f);
            float width = HoldWater.Inside(z, y);
            return new Pose(new Vector3(side * (width - .055f), y, z), Quaternion.LookRotation(new Vector3(-side,
                (HoldWater.Inside(z, y+.05f) - width)*20, (HoldWater.Inside(z+.05f,y) - width)*20)));
        }

        public void Build(HullDamage.Hole cut, Kit shared, Material water)
        {
            kit = shared;
            var location = Location(cut);
            transform.SetLocalPositionAndRotation(location.position, location.rotation);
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
            jet = new LeakJet(stream,water);
            chips = gameObject.AddComponent<Gunnery.GunEffects>();
            rush = gameObject.AddComponent<AudioSource>();
            rush.outputAudioMixerGroup = VoyageMix.World;
            rush.loop = true;
            rush.spatialBlend = 1;
            rush.minDistance = 2;
            rush.maxDistance = 15;
            rush.clip = kit.Flow;
            knocks = gameObject.AddComponent<AudioSource>();
            knocks.outputAudioMixerGroup = VoyageMix.World;
            knocks.spatialBlend = .6f;
            knocks.minDistance = 2;
        }

        void ShowBoards(HullDamage.Hole cut)
        {
            boards.gameObject.SetActive(cut.Patched && !cut.Critical);
            if (!cut.Critical || cut.Boards==0 && braces==null) return;
            if (braces==null)
            {
                braces=new Transform[HullDamage.CriticalPlanks];
                // Shore the top and bottom first, leaving the jet and the
                // existing repair action centred until the last plank seals it.
                for(int i=0;i<braces.Length;i++)
                {
                    int row=i==0 ? 1 : i==1 ? -1 : 0;
                    var brace=braces[i]=Piece(transform,"Reinforcement "+(i+1),kit.Plank,
                        Vector3.zero,Vector3.one,row*.72f);
                    Piece(brace,"Tarred backing",kit.Shadow,new Vector3(0,0,-.61f),new Vector3(.95f,1.12f,.84f));
                    for(int j=-1;j<=1;j+=2)
                        Piece(brace,"Forged nail",kit.Iron,new Vector3(j*.39f,row*j*.082f,.51f),
                            new Vector3(.041f,.16f,.24f),0,PrimitiveType.Sphere);
                }
            }
            float pitch=(2*cut.Radius+.12f)/braces.Length;
            for(int i=0;i<braces.Length;i++)
            {
                var brace=braces[i];
                brace.gameObject.SetActive(i<cut.Boards);
                int row=i==0 ? 1 : i==1 ? -1 : 0;
                brace.localPosition=new Vector3(.014f*row,pitch*row,i==2 ? .049f : .045f);
                brace.localScale=new Vector3(2.46f*cut.Radius+.32f+.02f*row,pitch*.98f,.088f);
            }
        }

        public void Show(HullDamage.Hole cut, float progress, float time, bool paused, HoldWater water, Plane[] frustum,
            List<Vector3> aprons)
        {
            if (cut.Hits == 0)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                previousHits = 0;
                covered = 0;
                return;
            }
            if (previousHits == 0 && !gameObject.activeSelf) gameObject.SetActive(true);
            ShowBoards(cut);
            bool leaking = cut.Open && cut.Fill > 0;
            stream.gameObject.SetActive(leaking);
            float severity = Mathf.Sqrt(HullDamage.SubmergedArea(cut.Fill));
            if (cut.Hits > previousHits && !cut.Patched)
            {
                struck = time;
                knocks.PlayOneShot(kit.Hit,1);
            }
            chips.InsideStrike(time<struck ? 1 : time-struck,water.Level);
            if (!paused && cut.Boards>seatedBoards && previousHits!=0) kit.Strike(knocks,1);
            seatedBoards=cut.Boards;
            int next = (int)(progress * 5);
            if (!paused && next > beat) kit.Strike(knocks,.75f);
            beat = next;
            previousHits = cut.Hits;
            // The board interrupts the stream before the last nail seals
            // the leak. A released brace lets it resume at the same cut.
            if(!leaking) covered=0;
            else
            {
                if(!paused)
                    covered=Mathf.MoveTowards(covered,progress>0 ? .28f : 0,
                        Time.deltaTime*(progress>0 ? 1 : 1.42f));
                // Catch the stream as the patch comes in. Only move the
                // outlet down once the timber covers the mouth of the cut.
                float catchWater=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.067f,.201f,covered));
                float seated=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.142f,.263f,covered));
                jet.Draw(time,severity,water,cut,frustum,catchWater,seated,aprons);
            }
            if (!leaking || paused)
            {
                if (rush.isPlaying) rush.Stop();
                return;
            }
            rush.volume = .46f * severity * cut.Scale;
            if (!rush.isPlaying) rush.Play();
        }

        void OnDestroy() => jet?.Close();
    }
}
