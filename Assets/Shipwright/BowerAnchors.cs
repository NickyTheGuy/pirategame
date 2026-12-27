using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Bind the pair in deck metres before placing the hull at sea. Only the
    // irons and wooden stocks travel. The beams and tackle stay on the rail.
    internal sealed class BowerAnchors
    {
        const float DropSeconds = 1.1f, HaulSeconds = 1.65f;
        const float Pitch = .16f;
        const int Links = 38;
        readonly Transform pair;
        readonly Transform[] cables = new Transform[2];
        readonly Mesh supports, irons, chain;
        readonly int perLink;
        readonly SubMeshDescriptor full;
        int paid;
        float phase, previousTime;
        internal float Travel => -pair.localPosition.y;

        // The Jackal takes the small brig's gear, a little farther aft on
        // its narrower bow. Do not copy the hawse holes from the other hull.
        internal static BowerAnchors Jackal(MeshFilter source, Transform ship)
        {
            var copy = Object.Instantiate(source, source.transform.parent, false);
            copy.transform.SetParent(ship, true);
            return new BowerAnchors(copy, 0, true);
        }

        internal BowerAnchors(MeshFilter mount, int tier, bool jackal = false)
        {
            // Starboard ring centres from the three aligned FBXs. Mirror for port.
            var eye = tier switch {
                0 => new Vector3(2.5232f, .848f, 6.997f),
                1 => new Vector3(3.0431f, 1.087f, 9.189f),
                _ => new Vector3(3.236f, 1.1f, 11.29f)
            };
            var gear = new GameObject("Catheads").transform;
            gear.SetParent(mount.transform.parent, true);
            mount.transform.SetParent(gear, true);
            pair = new GameObject("Bower anchors").transform;
            pair.SetParent(gear, false);
            var moving = Object.Instantiate(mount, pair, false);
            supports = mount.mesh;
            irons = moving.mesh;
            var paints = mount.GetComponent<Renderer>().sharedMaterials;
            Separate(mount, eye, paints, jackal);
            if (jackal) gear.position = new Vector3(0, 0, -.36f);

            var link = BoardingView.Link();
            perLink = (int)link.GetIndexCount(0);
            chain = Cable(link);
            full = chain.GetSubMesh(0);
            Object.Destroy(link);
            var iron = System.Array.Find(paints, m => m.name == "Iron");
            for (int i = 0; i < cables.Length; i++)
            {
                var cable = new GameObject("Anchor chain");
                cable.AddComponent<MeshFilter>().sharedMesh = chain;
                cable.AddComponent<MeshRenderer>().sharedMaterial = iron;
                cables[i] = cable.transform;
                cables[i].SetParent(pair, false);
                cables[i].localPosition = i == 0 ? eye : new Vector3(-eye.x, eye.y, eye.z);
            }
            Set(jackal ? 0 : 1, Vector3.down);
        }

        void Separate(MeshFilter mount, Vector3 eye, Material[] paints, bool jackal)
        {
            var vertices = supports.vertices;
            var fixedParts = new List<int>();
            var movingParts = new List<int>();
            for (int s = 0; s < supports.subMeshCount; s++)
            {
                var indices = supports.GetTriangles(s);
                fixedParts.Clear();
                movingParts.Clear();
                string material = paints[s].name;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 p = mount.transform.TransformPoint(vertices[indices[i]]);
                    bool hawse = Mathf.Abs(p.x) < 1.5f && (material == "Iron" || material == "Keel");
                    if (hawse && jackal) continue;
                    // Replace the baked lashings with working chain. Retain
                    // the short falls running between the pulley blocks.
                    if (material == "Cord" && (p.y < eye.y + .12f || Mathf.Abs(p.z - eye.z) > .15f)) continue;
                    bool moves = material == "Oak" || (material == "Iron" && !hawse) ||
                        (material == "Tar" && p.y < eye.y + .1f);
                    var parts = moves ? movingParts : fixedParts;
                    parts.Add(indices[i]);
                    parts.Add(indices[i+1]);
                    parts.Add(indices[i+2]);
                }
                supports.SetTriangles(fixedParts, s, false);
                irons.SetTriangles(movingParts, s, false);
            }
        }

        // Both cables share a single strip of alternating forged links.
        static Mesh Cable(Mesh link)
        {
            var links = new CombineInstance[Links];
            for (int i = 0; i < Links; i++)
            {
                links[i].mesh = link;
                links[i].transform = Matrix4x4.TRS(Vector3.up * (.17f + Pitch * i),
                    Quaternion.Euler(-90, i % 2 * 90, 0), Vector3.one);
            }
            var result = new Mesh { name = "Bower cable" };
            result.CombineMeshes(links);
            return result;
        }

        internal void Moored(Quaternion rotation) => Set(1, Quaternion.Inverse(rotation) * Vector3.down);

        void Set(float amount, Vector3 down)
        {
            phase = amount;
            // Accelerate through the fall and ease into the blocks on recovery.
            float length = Pitch * (Links - 1) * phase * phase;
            pair.localPosition = down * length;
            var turn = Quaternion.FromToRotation(Vector3.down, down);
            foreach (var cable in cables) cable.localRotation = turn;
            // Feed links through the block without stretching them.
            int count = 1 + Mathf.RoundToInt(length / Pitch);
            if (paid == count) return;
            paid = count;
            var strip = full;
            strip.indexCount = perLink * count;
            chain.SetSubMesh(0, strip, MeshUpdateFlags.DontRecalculateBounds);
        }

        internal void Draw(DeckView view, Sailing.State state, Ocean.Frame sea)
        {
            float target = state.Anchored ? 1 : 0;
            float dt = sea.Time - previousTime;
            bool reset = previousTime <= 0 || dt < 0 || dt > 2;
            previousTime = sea.Time;
            if (phase == 0 && target == 0) return;
            float next = reset ? target : Mathf.MoveTowards(phase, target,
                dt / (state.Anchored ? DropSeconds : HaulSeconds));
            var before = pair.localPosition;
            // Keep the chain plumb as the deck rolls, trailing slightly under way.
            Vector3 down = Quaternion.Inverse(sea.Rotation) * Vector3.down;
            down.z -= state.Speed * .045f;
            Set(next, down.normalized);
            if (reset || !state.Anchored || before.y <= pair.localPosition.y || before.y < -3) return;
            foreach (var cable in cables)
            {
                var tip = cable.position - Vector3.up * 1.508f;
                var point = sea.ToWorld(tip);
                float water = Ocean.Level + Ocean.Rise(point, sea.Time);
                if (point.y <= water && sea.ToWorld(tip - pair.localPosition + before).y > water)
                    view.Splash(point, .8f);
            }
        }

        internal void Close()
        {
            Object.Destroy(supports);
            Object.Destroy(irons);
            Object.Destroy(chain);
        }
    }
}
