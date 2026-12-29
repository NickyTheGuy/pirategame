using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Presentation only. Both network and solo players see the same deck-local damage state.
    internal sealed class DamageControl : MonoBehaviour
    {
        internal Gunnery.JackalTarget Canvas => deck.Range.JackalHull;
        internal HullDamage Hull => deck.Hull;
        internal float Stroke => deck.LocalStroke;
        internal int Planks => deck.ShipPlanks;
        internal int Linen => deck.ShipLinen;
        internal bool AimingAtHole => deck.AimedCut!=0;
        internal bool AtRigging => Canvas.NearMast(deck.LocalFeet);
        internal int Nearby
        {
            get
            {
                var p = deck.LocalFeet;
                return Hull.AtStation(p.x,p.y,p.z);
            }
        }

        internal bool AtMast(Ray ray)
        {
            if (!Canvas.Damaged || !Canvas.NearMast(deck.LocalFeet)) return false;
            var aim=new Vector2(ray.direction.x,ray.direction.z);
            var origin=new Vector2(ray.origin.x,ray.origin.z);
            if(!deck.OnJackal)
            {
                foreach(float z in deck.Vessel.masts)
                {
                    var offset=origin-Vector2.up*z;
                    float along=-Vector2.Dot(offset,aim)/Mathf.Max(.001f,aim.sqrMagnitude);
                    if(along>0 && along<3.5f && (offset+aim*along).sqrMagnitude<.25f) return true;
                }
                return false;
            }
            float t=-Vector2.Dot(origin,aim)/Mathf.Max(.001f,aim.sqrMagnitude);
            var p=ray.GetPoint(t);
            return t>0 && t<3.5f && p.y>0 && p.x*p.x+p.z*p.z<.12f;
        }

        // Zero is reserved for station work. Aimed repairs use a stable, one-based cut ID.
        internal int Target(Ray ray)
        {
            var feet = deck.LocalFeet;
            float best = float.PositiveInfinity;
            int target = 0;
            foreach (var cut in Hull.Cuts)
            {
                if (cut.Index >= breaches.Count || !Hull.Reach(cut,feet.x,feet.y,feet.z)) continue;
                var section = Hull.Sections[cut.Section];
                if (section.Worker != 0 && !deck.Working(cut.Section)) continue;
                var breach = breaches[cut.Index].transform;
                var plane = new Plane(breach.forward,breach.position);
                if (!plane.Raycast(ray,out float distance)) continue;
                var point = breach.InverseTransformPoint(ray.GetPoint(distance));
                float score = point.x*point.x + point.y*point.y;
                if (score >= best || score > (cut.Radius+.16f)*(cut.Radius+.16f)) continue;
                target = cut.Index+1;
                best = score;
            }
            return target;
        }

        DeckSession deck;
        HullDamage voyage;
        Transform hold;
        HoldWater water;
        PlankDamage planks;
        readonly List<BreachView> breaches = new();
        readonly Plane[] frustum = new Plane[6];
        Camera eyes;
        BreachView.Kit kit;
        RepairTools tools;
        AudioSource bucket;
        float clock, previousWater;
        bool lost;
        readonly DamageHud hud = new();

        internal void Initialize(DeckSession session)
        {
            deck = session;
            eyes = Camera.main;
            var view = session.GetComponent<DeckView>();
            planks = new PlankDamage(view.Ship,view.Finish);
            // Generate ripple pixels and repair sounds during loading. Keep
            // the hold asleep until the first hit, including on a new voyage.
            CreateEffects();
            hold.gameObject.SetActive(false);
        }

        void CreateEffects()
        {
            hold = new GameObject("Red Jackal damage").transform;
            hold.SetParent(transform,false);
            var surface = new GameObject("Floodwater");
            surface.transform.SetParent(hold,false);
            water = surface.AddComponent<HoldWater>();
            kit = new BreachView.Kit();
            bucket = hold.gameObject.AddComponent<AudioSource>();
            bucket.outputAudioMixerGroup = VoyageMix.World;
            tools = new RepairTools(hold,kit);
        }

        internal bool Measure;
        internal long SampleTicks;
        void LateUpdate()
        {
            if (!Measure)
            {
                ShowDamage();
                return;
            }
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            ShowDamage();
            SampleTicks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }

        void ShowDamage()
        {
            if(deck.OnJackal) planks.Sync(Hull);
            if (voyage != Hull)
            {
                foreach (var breach in breaches)
                {
                    breach.gameObject.SetActive(false);
                    Destroy(breach.gameObject);
                }
                breaches.Clear();
            }
            if (!deck.Playing)
            {
                if (hold && hold.gameObject.activeSelf) hold.gameObject.SetActive(false);
                return;
            }
            if (voyage != Hull)
            {
                voyage = Hull;
                lost = false;
                previousWater = clock = 0;
                hold.gameObject.SetActive(false);
            }
            if (Hull.Lost && !lost)
            {
                lost = true;
                deck.RefreshCursor();
            }
            if (!hold.gameObject.activeSelf)
            {
                if (Hull.Integrity == 100 && Hull.Water == 0) return;
                hold.gameObject.SetActive(true);
            }
            bool quiet = deck.InMenu || deck.Shipyard.IsOpen || Hull.Lost;
            if (!quiet) clock += Time.deltaTime;
            if (Hull.Water < previousWater && !quiet) bucket.PlayOneShot(kit.Splash,.8f);
            previousWater = Hull.Water;
            water.transform.localScale=deck.OnJackal ? Vector3.one :
                new Vector3(deck.Vessel.beam/6.3f,1,deck.Vessel.length/22);
            water.transform.localPosition=deck.OnJackal ? Vector3.zero : Vector3.down*.17f;
            water.Show(Hull.Water / HullDamage.Capacity,clock);
            if (Hull.Leaks > 0) GeometryUtility.CalculateFrustumPlanes(eyes,frustum);
            float patch = 0;
            foreach (var cut in Hull.Cuts)
            {
                if (cut.Index == breaches.Count)
                {
                    var go = new GameObject(HullDamage.Label(cut.Section) + " " + cut.Index);
                    go.transform.SetParent(hold,false);
                    var breach = go.AddComponent<BreachView>();
                    breach.Build(cut,kit,water.Surface);
                    breaches.Add(breach);
                }
                var section = Hull.Sections[cut.Section];
                if (deck.Working(cut.Section)) patch = section.Progress;
                float work = section.RepairIndex == cut.Index ? section.Progress : 0;
                breaches[cut.Index].Show(cut,work,clock,quiet,water,frustum);
            }
            tools.Animate(quiet ? 0 : patch,quiet ? 0 : Stroke);
        }

        void OnGUI()
        {
            if (!deck.Playing || deck.MenuVisible || deck.Shipyard.IsOpen) return;
            // Keep the surround clear unless the player explicitly checks the ship.
            if (deck.UsingSpyglass && UnityEngine.InputSystem.Keyboard.current?.tabKey.isPressed != true) return;
            hud.Draw(this, deck.StationLocked, deck.LocalHealth, deck.ShowFps);
        }

        void OnDestroy()
        {
            hud.Dispose();
            planks?.Close();
            tools?.Dispose();
            kit?.Dispose();
        }
    }

    // First-person tools follow the real patch and bailing progress.
    internal sealed class RepairTools
    {
        readonly Transform mallet, pail, load;
        readonly Transform eyes;
        readonly Mesh[] bucketParts = new Mesh[3];
        float displayedStroke;

        public RepairTools(Transform parent, BreachView.Kit kit)
        {
            eyes = Camera.main.transform;
            mallet = new GameObject("Shipwright's mallet").transform;
            mallet.SetParent(parent,false);
            BreachView.Piece(mallet,"Ash handle",kit.Plank,new Vector3(0,.06f,0),new Vector3(.042f,.41f,.046f));
            var head = BreachView.Piece(mallet,"Head",kit.Plank,new Vector3(0,.27f,0),new Vector3(.096f,.094f,.185f));
            foreach (int k in new[]{-1,1})
                BreachView.Piece(mallet,"Iron collar",kit.Iron,new Vector3(0,.27f,k*.067f),new Vector3(.1f,.1f,.022f));
            BreachView.Piece(mallet,"Wedge",kit.Split,new Vector3(0,.27f,-.094f),new Vector3(.046f,.012f,.009f),11);

            pail = new GameObject("Bailing bucket").transform;
            pail.SetParent(parent,false);
            // Only the water moves independently. Batch the 48 rigid pieces by paint once.
            Mesh cube = head.GetComponent<MeshFilter>().sharedMesh;
            var staves = new List<CombineInstance>();
            var pale = new List<CombineInstance>();
            var bands = new List<CombineInstance>();
            for (int j = 0; j < 16; j++)
            {
                var rotation = Quaternion.Euler(0,j * 22.5f,0);
                CombineInstance Piece(Vector3 offset, Vector3 size) => new CombineInstance
                {
                    mesh = cube, transform = Matrix4x4.TRS(rotation * offset, rotation, size)
                };
                (j%3 == 0 ? pale : staves).Add(Piece(new Vector3(0,0,.114f),new Vector3(.045f,.224f,.013f)));
                for (int k = -1; k <= 1; k += 2)
                    bands.Add(Piece(new Vector3(0,k*.074f,.12f),new Vector3(.049f,.021f,.006f)));
            }
            void Batch(int index, string name, List<CombineInstance> pieces, Material material)
            {
                var mesh = bucketParts[index] = new Mesh { name = name };
                mesh.CombineMeshes(pieces.ToArray());
                mesh.UploadMeshData(true);
                var group = new GameObject(name);
                group.transform.SetParent(pail,false);
                group.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = group.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Batch(0,"Staves",staves,kit.Plank);
            Batch(1,"Light staves",pale,kit.Split);
            Batch(2,"Hoops",bands,kit.Iron);
            BreachView.Piece(pail,"Bottom",kit.Shadow,new Vector3(0,-.105f,0),new Vector3(.22f,.008f,.22f),0,PrimitiveType.Cylinder);
            load = BreachView.Piece(pail,"Seawater",kit.Water,Vector3.zero,new Vector3(.215f,.007f,.215f),0,PrimitiveType.Cylinder);
            foreach (Transform piece in pail) piece.gameObject.layer = LayerMask.NameToLayer("Water");
            mallet.gameObject.SetActive(false);
            pail.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            foreach (var part in bucketParts) Object.Destroy(part);
        }

        public void Animate(float patch, float stroke)
        {
            mallet.gameObject.SetActive(patch > 0);
            pail.gameObject.SetActive(stroke > 0);
            if (patch > 0)
            {
                float swing = Mathf.Sin(patch * 5 * Mathf.PI);
                mallet.SetPositionAndRotation(eyes.TransformPoint(.25f,-.405f,.47f),
                    eyes.rotation * Quaternion.Euler(50 - 72*swing*swing, -20, 14));
            }
            // Interpolate between simulation ticks, never backwards through a new scoop.
            displayedStroke = stroke < displayedStroke ? stroke :
                Mathf.Lerp(displayedStroke, stroke, 1 - Mathf.Exp(-32 * Time.deltaTime));
            if (stroke > 0)
            {
                stroke = displayedStroke;
                float lift = Mathf.Sin(Mathf.PI*stroke);
                float tip = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.91f,stroke));
                pail.SetPositionAndRotation(eyes.TransformPoint(.235f,-.66f+.43f*lift,.53f),
                    eyes.rotation * Quaternion.Euler(-12 - 32*(1-lift),0,9+94*tip));
                load.localPosition = Vector3.up*Mathf.Lerp(-.089f,.065f, Mathf.Clamp01(stroke*3));
                load.gameObject.SetActive(tip < .62f);
            }
        }
    }
}
