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
        internal int NearbyMast => Canvas.BrokenAt(Canvas.ReachableMasts(deck.LocalFeet));
        internal bool AtBrokenMast => NearbyMast>=0;
        internal bool CanMendHere => Canvas.SailAt(Canvas.ReachableMasts(deck.LocalFeet))>=0;
        internal bool HasTools => tools?.Active==true;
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
            if (!AtRigging || !CanMendHere && !AtBrokenMast) return false;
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
        Transform hold,scuppers;
        HoldWater water;
        internal bool WetBoots(Vector3 feet) => water && !Hull.Lost && Hull.Water>0 &&
            water.Height(feet)>feet.y;
        PlankDamage planks;
        readonly List<BreachView> breaches = new();
        internal readonly List<Vector3> Aprons = new();
        readonly Plane[] frustum = new Plane[6];
        Camera eyes;
        BreachView.Kit kit;
        internal BreachView.Kit Fittings=>kit;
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
            scuppers=JackalScuppers.Fit(transform,kit);
            scuppers.gameObject.SetActive(false);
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
            bool fitted=deck.Playing && deck.OnJackal && VoyageMotion.Available;
            if(scuppers.gameObject.activeSelf!=fitted) scuppers.gameObject.SetActive(fitted);
            if (voyage != Hull)
            {
                tools.Reset();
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
                water.ResetHold(deck.Vessel);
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
            if (Hull.Water < previousWater && !quiet) kit.Bail(bucket);
            previousWater = Hull.Water;
            water.Show(Hull.Water / HullDamage.Capacity,clock,deck.Sea.Rotation,deck.Vessel);
            if (Hull.Leaks > 0) GeometryUtility.CalculateFrustumPlanes(eyes,frustum);
            float patch = 0;
            Transform target=null;
            HullDamage.Hole active=null;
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
                float work = section.RepairIndex == cut.Index ? section.Progress : 0;
                if(work>0 && deck.Working(cut.Section))
                {
                    patch=work;
                    active=cut;
                    target=breaches[cut.Index].transform;
                }
                breaches[cut.Index].Show(cut,work,clock,quiet,water,frustum,Aprons);
            }
            water.Spread();
            tools.Animate(deck,quiet,patch,Stroke,target,active);
        }

        void OnGUI()
        {
            if (!deck.Playing || deck.MenuVisible || deck.Shipyard.IsOpen) return;
            // Keep the surround clear unless the player explicitly checks the ship.
            if (deck.UsingSpyglass && UnityEngine.InputSystem.Keyboard.current?.tabKey.isPressed != true) return;
            hud.Draw(this, deck.StationLocked, deck.LocalHealth, deck.ShowFps, deck.ShowSilver);
        }

        void OnDestroy()
        {
            hud.Dispose();
            planks?.Close();
            if(scuppers) Destroy(scuppers.gameObject);
            tools?.Dispose();
            kit?.Dispose();
        }
    }

    // First-person tools follow the real patch and bailing progress.
    internal sealed partial class RepairTools
    {
        readonly Transform mallet, pail, load;
        readonly Transform eyes;
        readonly Mesh[] bucketParts = new Mesh[3];

        public RepairTools(Transform parent, BreachView.Kit kit)
        {
            eyes = Camera.main.transform;
            mallet = new GameObject("Shipwright's mallet").transform;
            mallet.SetParent(parent,false);
            // The existing swing measures its grip 35 mm above the tool pivot.
            var hammer=new GameObject("Oak hammer");
            hammer.transform.SetParent(mallet,false);
            hammer.transform.localPosition=.035f*Vector3.up;
            hammer.AddComponent<MeshFilter>().sharedMesh=HandToolMesh.For(Item.Hammer);
            hammer.AddComponent<MeshRenderer>().sharedMaterial=HandToolMesh.Finish;

            pail = new GameObject("Bailing bucket").transform;
            pail.SetParent(parent,false);
            // Only the water moves independently. Batch the 48 rigid pieces by paint once.
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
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
            FitTools(parent,kit);
            foreach (Transform piece in pail) piece.gameObject.layer = LayerMask.NameToLayer("Water");
            mallet.gameObject.SetActive(false);
            pail.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if(armMesh) Object.Destroy(armMesh);
            if(surface) Object.Destroy(surface);
            if(stream) Object.Destroy(stream);
            foreach (var part in bucketParts) Object.Destroy(part);
        }
    }
}
