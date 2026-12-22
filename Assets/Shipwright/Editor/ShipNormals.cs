using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // FBX cylinders arrive split into flat strips. Blend coincident corners
    // across a curve, retaining square joints, end caps and opposite faces.
    sealed class ShipNormals : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject root)
        {
            if (assetPath != "Assets/Resources/RedJackal.fbx" &&
                assetPath != "Assets/Resources/JackalFittings.fbx" &&
                assetPath != "Assets/Shipwright/Resources/Patrol/BritishPatrol.fbx") return;

            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                var name = part.name;
                if (ShipFinish.IsGun(name) || name.StartsWith("Canvas") || name.StartsWith("Ensign") ||
                    name.StartsWith("Pennant") || name == "Gaff mainsail" || name == "Flying jib" ||
                    name == "Swallowtail") continue;
                Smooth(part.sharedMesh,part.GetComponent<MeshRenderer>().sharedMaterials);
            }
        }

        static void Smooth(Mesh mesh,Material[] materials)
        {
            var position = mesh.vertices;
            var normal = mesh.normals;
            var result = new Vector3[normal.Length];
            var area = new float[normal.Length];
            var faces = mesh.triangles;
            for (int i=0; i<faces.Length; i+=3)
            {
                int a=faces[i], b=faces[i+1], c=faces[i+2];
                float weight = Vector3.Cross(position[b]-position[a], position[c]-position[a]).magnitude;
                area[a]+=weight;
                area[b]+=weight;
                area[c]+=weight;
            }

            // Keep split UVs and material indices, never weld or move geometry.
            var corners = new Dictionary<Vector3Int,List<int>>();
            for (int i=0; i<position.Length; i++)
            {
                var key = Vector3Int.RoundToInt(position[i]*10000);
                if (!corners.TryGetValue(key,out var group)) corners.Add(key, group=new List<int>(4));
                group.Add(i);
            }
            foreach (var group in corners.Values)
            foreach (int i in group)
            {
                Vector3 sum=default;
                foreach (int j in group)
                {
                    if (Vector3.Dot(normal[i], normal[j]) < .45f) continue;
                    // Broad faces outweigh slim chamfers. Equal-sized staves meet smoothly.
                    sum += normal[j] * Mathf.Sqrt(area[j]);
                }
                result[i] = sum.sqrMagnitude > 1e-12f ? sum.normalized : normal[i];
            }
            mesh.normals = result;
            if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) return;
            // The original plank projection collapses lathed end caps into a line.
            // Use an oblique projection on the metal fittings to keep the stipple even.
            var uv = mesh.uv;
            for (int slot=0; slot<materials.Length; slot++)
            {
                string paint = materials[slot].name;
                if (paint!="Iron" && paint!="Bronze" && paint!="Brass" && paint!="Gold") continue;
                foreach (int i in mesh.GetTriangles(slot))
                {
                    var p = position[i];
                    uv[i] = new Vector2(p.x-.58f*p.z,p.y+.71f*p.z);
                }
            }
            mesh.uv=uv;
            mesh.RecalculateTangents();
        }
    }
}
