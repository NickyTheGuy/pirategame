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
        readonly Dictionary<string, CombineInstance[]> layouts = new();
        readonly Dictionary<string, Mesh> batches = new();
        readonly Texture2DArray grain;
        readonly Material paint;

        internal DeckStores()
        {
            using var file = new BinaryReader(new MemoryStream(DockModel.Unpack(DockModel.Source("DeckStores"))));
            int layers = file.ReadInt32(), size = file.ReadInt32();
            pieces = new Mesh[file.ReadInt32()];
            grain = new Texture2DArray(size, size, layers, TextureFormat.RGBA32, true)
                { name = "Oak, cordage and sailcloth", anisoLevel = 4 };
            for (int i = 0; i < layers; i++)
                grain.SetPixelData(file.ReadBytes(size * size * 4), 0, i);
            grain.Apply(true, true);
            paint = new Material(Resources.Load<Shader>("Dock/Woodwork")) { name = "Deck stores" };
            paint.SetTexture("_Cloth", grain);

            for (int i = 0; i < pieces.Length; i++)
            {
                int vertices = file.ReadInt32(), indices = file.ReadInt32();
                var part = pieces[i] = new Mesh();
                part.SetVertexBufferParams(vertices,
                    new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
                part.SetVertexBufferData(file.ReadBytes(vertices * 20), 0, 0, vertices * 20);
                part.SetIndexBufferParams(indices, IndexFormat.UInt16);
                part.SetIndexBufferData(file.ReadBytes(indices * 2), 0, 0, indices * 2);
                part.subMeshCount = 1;
                part.SetSubMesh(0, new SubMeshDescriptor(0, indices));
                part.RecalculateBounds();
            }
            for (int n = file.ReadInt32(); n > 0; n--)
            {
                string key = new string(file.ReadChars(2));
                var layout = new CombineInstance[file.ReadInt32()];
                for (int i = 0; i < layout.Length; i++)
                {
                    layout[i].mesh = pieces[file.ReadInt32()];
                    var p = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                    var facing = Quaternion.Euler(0, file.ReadSingle(), 0);
                    layout[i].transform = Matrix4x4.TRS(p, facing, Vector3.one * file.ReadSingle());
                }
                layouts.Add(key, layout);
            }
        }

        internal MeshRenderer Install(Transform parent, string key, float rise = 0, bool alignWorld = false)
        {
            if (!batches.TryGetValue(key, out var batch))
            {
                var parts = layouts[key];
                int count = 0;
                foreach (var item in parts) count += item.mesh.vertexCount;
                batch = new Mesh { name = key + " deck stores",
                    indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                batch.CombineMeshes(parts);
                batch.UploadMeshData(true);
                batches.Add(key, batch);
            }
            var group = new GameObject(batch.name);
            // The original Jackal import can have a mirrored, rotated root.
            group.transform.SetParent(parent, alignWorld);
            group.transform.localPosition = Vector3.up * rise;
            group.AddComponent<MeshFilter>().sharedMesh = batch;
            var renderer = group.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            return renderer;
        }

        public void Dispose()
        {
            foreach (var batch in batches.Values) Object.Destroy(batch);
            foreach (var part in pieces) Object.Destroy(part);
            Object.Destroy(paint);
            Object.Destroy(grain);
        }
    }
}
