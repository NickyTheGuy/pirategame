using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // FBX cylinders arrive split into flat strips. Blend coincident corners
    // across a curve, retaining square joints, end caps and opposite faces.
    sealed class ShipNormals : AssetPostprocessor
    {
        public override uint GetVersion() => 7;

        void OnPostprocessModel(GameObject root)
        {
            if (assetPath != "Assets/Resources/RedJackal.fbx" &&
                assetPath != "Assets/Resources/JackalFittings.fbx" &&
                assetPath != "Assets/Shipwright/Resources/Patrol/BritishPatrol.fbx") return;

            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                var name = part.name;
                if(assetPath=="Assets/Resources/RedJackal.fbx" &&
                    name is "Ladder" or "Coaming" or "Weather deck - hatch opening" or "Running tackle")
                    FitWaist(root.transform,part);
                if (ShipFinish.IsGun(name) || name.StartsWith("Canvas") || name.StartsWith("Ensign") ||
                    name.StartsWith("Pennant") || name == "Gaff mainsail" || name == "Flying jib" ||
                    name == "Swallowtail") continue;
                Smooth(part.sharedMesh,part.GetComponent<MeshRenderer>().sharedMaterials);
            }
        }

        // Fit the Jackal in deck metres, leaving the source FBX and the
        // patrol ship alone. Translate both faces of each rail and bevel.
        static void FitWaist(Transform root,MeshFilter part)
        {
            float bow=-Mathf.Sign(root.Find("Socket_Helm").localPosition.z);
            var deck=Matrix4x4.Scale(new Vector3(1,1,bow))*root.worldToLocalMatrix*part.transform.localToWorldMatrix;
            var local=deck.inverse;
            var mesh=part.sharedMesh;
            var vertices=mesh.vertices;
            var deckUV=part.name=="Weather deck - hatch opening" ? new Vector2[vertices.Length] : null;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=deck.MultiplyPoint3x4(vertices[i]);
                float x=Mathf.Abs(p.x),side=Mathf.Sign(p.x);
                if(part.name=="Running tackle")
                {
                    // Lead the low diagonal over the shroud at (2.16,3.59)
                    // before it drops to the belaying pin. Keep both ends fixed.
                    if(x<.32f || x>2.3f || p.z<-.74f || p.z>-.54f || p.y>2.55f || p.y<1) continue;
                    float t=Mathf.Round(x/.374f)/6;
                    p.x-=side*.085f*t;
                    p.y+=t*(2.795f-.25f*t);
                    p.z+=.104f*t;
                }
                else if(part.name=="Weather deck - hatch opening")
                {
                    if(Mathf.Abs(x-.82f)>.01f || p.z<.59f || p.z>3.34f)
                    {
                        deckUV[i]=ShipFinishImporter.DeckUV(p);
                        continue;
                    }
                    // Adjacent strakes have staggered subdivisions. Bring
                    // their two corners together under each end of the rim.
                    if(p.z<.78f) p.z=p.z<.7f ? .7904f : p.z+.062f;
                    else if(p.z>3.14f) p.z=3.13f;
                    else
                    {
                        p.x-=side*DeckLayout.HatchInset;
                        if(p.z>1 && p.z<1.1f) p.z=.9145f;
                        if(p.z>2.95f && p.z<3) p.z=3.0055f;
                    }
                }
                else
                {
                    // Treads sit inside the handrails. Keep the stringers
                    // and step noses at full thickness.
                    p.x-=side*DeckLayout.HatchInset*(x<.6f ? .5f : 1);
                }
                if(deckUV!=null) deckUV[i]=ShipFinishImporter.DeckUV(p);
                vertices[i]=local.MultiplyPoint3x4(p);
            }
            mesh.vertices=vertices;
            if(deckUV!=null) mesh.uv=deckUV;
            mesh.RecalculateBounds();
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
