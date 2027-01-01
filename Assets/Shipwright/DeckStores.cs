using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // One library per voyage. Reuse the same combined mesh for a commission,
    // its display model and any subsequent replacements of that hull.
    internal sealed class DeckStores : IDisposable
    {
        readonly Mesh[] pieces;
        readonly StoreFragments[] patterns;
        internal StoreFragments Fragments(StorePlan.Kind kind) => patterns[(int)kind];
        readonly Dictionary<string, Mesh> batches = new();
        readonly Dictionary<string, Mesh> carvings = new();
        readonly Dictionary<string, ShipGlass> glass = new();
        readonly Texture2DArray grain;
        readonly Material paint;
        internal Material Paint=>paint;
        internal Mesh PrizeRack(int columns)
        {
            string key="Prize rack "+columns;
            if(!batches.TryGetValue(key,out var mesh)) batches.Add(key,mesh=DeckCarving.PrizeRack(columns));
            return mesh;
        }

        internal DeckStores()
        {
            using var file = new BinaryReader(new MemoryStream(DockModel.Unpack(DockModel.Source("DeckStores"))));
            int layers = file.ReadInt32(), size = file.ReadInt32();
            pieces = new Mesh[file.ReadInt32()];
            patterns=new StoreFragments[pieces.Length];
            grain = new Texture2DArray(size, size, layers, TextureFormat.RGBA32, true)
                { name = "Oak, cordage and sailcloth", anisoLevel = 4 };
            for (int i = 0; i < layers; i++)
                grain.SetPixelData(file.ReadBytes(size * size * 4), 0, i);
            grain.Apply(true, true);
            paint = new Material(Resources.Load<Shader>("Dock/Woodwork")) { name = "Deck stores" };
            paint.SetTexture("_Cloth", grain);

            for (int i = 0; i < pieces.Length; i++)
            {
                // StoreCover uses the original solid meshes for gunfire.
                // Their finer display versions follow the seven base pieces.
                if ((StorePlan.Kind)i is StorePlan.Kind.Barrel or StorePlan.Kind.PinRail or StorePlan.Kind.Canvas)
                {
                    int vertices = file.ReadInt32(), indices = file.ReadInt32();
                    file.BaseStream.Position += vertices * 20 + indices * 2;
                }
                else pieces[i] = ReadPart(file);
            }
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] != null) continue;
                pieces[i] = ReadPart(file);
                patterns[i] = new StoreFragments((StorePlan.Kind)i, pieces[i]);
            }
        }

        internal static Mesh ReadPart(BinaryReader file)
        {
            int vertices = file.ReadInt32(), indices = file.ReadInt32();
            var part = new Mesh();
            part.SetVertexBufferParams(vertices,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4, 1));
            // A zero rig binding keeps stores fixed on deck with the shared wood shader.
            part.SetVertexBufferData(new Color32[vertices], 0, 0, vertices, 1);
            part.SetVertexBufferData(file.ReadBytes(vertices * 20), 0, 0, vertices * 20);
            part.SetIndexBufferParams(indices, IndexFormat.UInt16);
            part.SetIndexBufferData(file.ReadBytes(indices * 2), 0, 0, indices * 2);
            part.subMeshCount = 1;
            part.SetSubMesh(0, new SubMeshDescriptor(0, indices));
            part.RecalculateBounds();
            return part;
        }

        // The four original FBX ships have no packed near span. Keep their
        // fitted ends in the same draw as the moveable stores, even after
        // the last barrel has been destroyed. Exhibits use their own bows.
        internal Mesh Combine(string key, uint broken, bool exhibit=false)
        {
            var items = StorePlan.Get(key).Items;
            bool classic=!exhibit && key is "P1" or "B1" or "B2" or "B3";
            var parts = new CombineInstance[items.Length+(classic ? 1 : 0)];
            int count = 0, used = 0;
            if(classic)
            {
                if(!carvings.TryGetValue(key,out var ends))
                {
                    var carving=new DeckCarving(key);
                    carving.ClassicHold();
                    carvings.Add(key,ends=carving.EndMesh(key));
                    glass.Add(key,carving.glass);
                }
                parts[used++] = new CombineInstance { mesh=ends, transform=Matrix4x4.identity };
                count=ends.vertexCount;
            }
            foreach (var item in items)
            {
                if ((item.bit & broken) != 0) continue;
                var mesh = pieces[(int)item.kind];
                parts[used++] = new CombineInstance { mesh = mesh,
                    transform = Matrix4x4.TRS(item.at, item.rotation, Vector3.one * item.scale) };
                count += mesh.vertexCount;
            }
            Array.Resize(ref parts, used);
            var batch = new Mesh { name = key + " deck stores",
                indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            batch.CombineMeshes(parts);
            batch.UploadMeshData(true);
            return batch;
        }

        internal StoreBatch Live(Transform parent, string key, bool alignWorld = false)
        {
            var renderer = Install(parent, key, alignWorld: alignWorld, exhibit: false);
            var batch = renderer.gameObject.AddComponent<StoreBatch>();
            batch.Initialize(this, key, renderer);
            return batch;
        }

        internal MeshRenderer Install(Transform parent, string key, float rise = 0, bool alignWorld = false, bool exhibit = true)
        {
            string batchKey=exhibit && key is "B1" or "B2" or "B3" ? key+" dock" : key;
            if (!batches.TryGetValue(batchKey, out var batch))
            {
                batch = Combine(key, 0, exhibit);
                batches.Add(batchKey, batch);
            }
            var group = new GameObject(batch.name);
            // The original Jackal import can have a mirrored, rotated root.
            group.transform.SetParent(parent, alignWorld);
            group.transform.localPosition = Vector3.up * rise;
            group.AddComponent<MeshFilter>().sharedMesh = batch;
            var renderer = group.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            if(!exhibit && glass.TryGetValue(key,out var lights)) lights.Fit(group.transform);
            return renderer;
        }

        public void Dispose()
        {
            foreach (var lights in glass.Values) lights.Dispose();
            foreach (var carving in carvings.Values) Object.Destroy(carving);
            foreach (var batch in batches.Values) Object.Destroy(batch);
            foreach (var part in pieces) Object.Destroy(part);
            Object.Destroy(paint);
            Object.Destroy(grain);
        }
    }
}
