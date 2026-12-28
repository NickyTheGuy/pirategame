using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The 02U cuts are double-sided sheets. Roll only exposed garment borders
    // at import, keeping the shared body, seams, materials and runtime draws intact.
    sealed class GarmentEdges : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        // Fold width in millimetres. The original outer face stays in place.
        static float Width(string name) => name switch {
            "Physicians-Coat" or "Captains-Coat" or "Tar-Jacket" => 8,
            "Surgery-Waistcoat" or "Captains-Brocade" or "Gunners-Jerkin" or
                "Buff-Waistcoat" or "Carpenters-Vest" or "Verdant" => 6,
            "Pitch-Apron" or "Half-Apron" => 5,
            "Surgeons-Tricorn" or "Cocked-Felt" or "Round-Felt" or "Sea-Boots" => 7,
            "Linen-Rolled" or "Linen-Cropped" or "Linen-Full" or "Linen-Tied" or
                "Olive-Workshirt" or "Striped-Slops" or "Ochre-Slops" or "Canvas-Slops" or
                "Captains-Breeches" or "Coal-Breeches" or "Moss-Breeches" or "Walnut-Breeches" => 4,
            _ => 0
        };

        void OnPostprocessModel(GameObject root)
        {
            if(assetPath!="Assets/Shipwright/Wardrobe/Crew-Bases.fbx") return;
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                float mm=Width(skin.name);
                if(mm<=0)continue;
                var mesh=skin.sharedMesh;
                if(skin.name=="Linen-Rolled")
                {
                    // The lower shirt stays underneath the jerkin and the surgeon's vest.
                    // Preserve linen down the front opening, along sleeves and above the waist.
                    mesh.uv2=mesh.vertices.Select(v=>{
                        Vector3 p=skin.transform.TransformPoint(v);
                        return p.y<1.18f && (Mathf.Abs(p.x)>.055f || p.z<0) ? Vector2.one : Vector2.zero;
                    }).ToArray();
                }
                TurnEdge(mesh,mm*.001f/skin.transform.lossyScale.x,skin.name=="Gunners-Jerkin");
            }
        }

        static void TurnEdge(Mesh mesh,float width,bool outside)
        {
            var pos=mesh.vertices;
            var norm=mesh.normals;
            var tan=mesh.tangents;
            var weights=mesh.boneWeights;
            var uv=mesh.uv;
            var zone=mesh.uv2;
            var indices=new List<int>(mesh.triangles);
            if(mesh.subMeshCount!=1 || norm.Length!=pos.Length || weights.Length!=pos.Length)
                throw new InvalidOperationException("Unexpected garment layout "+mesh.name);

            // Match by position so UV seams, hard edges and the inside-coat mask
            // do not get trim. Never merge the vertices used by the original skin.
            var unique=new Dictionary<Vector3,int>();
            var weld=new int[pos.Length];
            for(int i=0;i<pos.Length;i++)
            {
                if(!unique.TryGetValue(pos[i],out int k)) unique.Add(pos[i],k=i);
                weld[i]=k;
            }
            var edges=new Dictionary<(int,int),(int a,int b,int count)>();
            void Visit(int a,int b)
            {
                int x=weld[a],y=weld[b];
                if(x==y) return;
                var key=x<y ? (x,y) : (y,x);
                edges.TryGetValue(key,out var prior);
                edges[key]=(a,b,prior.count+1);
            }
            for(int j=0;j<indices.Count;j+=3)
            {
                int a=indices[j],b=indices[j+1],c=indices[j+2];
                Visit(a,b); Visit(b,c); Visit(c,a);
            }
            var border=edges.Values.Where(e=>e.count==1).ToList();
            var normal=new Vector3[pos.Length];
            var rim=new Vector3[pos.Length];
            foreach(var (a,b,_) in border)
            {
                var direction=(pos[b]-pos[a]).normalized;
                foreach(int v in new[]{a,b})
                {
                    normal[weld[v]]+=norm[v];
                    rim[weld[v]]+=Vector3.Cross(direction,norm[v]);
                }
            }
            // One rounded corner and one turned-in lip. At a material split the
            // two copies keep their own UV, skin weights and shape deltas.
            var folded=new Dictionary<int,int>();
            var originals=new List<int>();
            var positions=new List<Vector3>(pos);
            var normals=new List<Vector3>(norm);
            int Add(int v)
            {
                if(folded.TryGetValue(v,out int start)) return start;
                start=positions.Count;
                folded.Add(v,start);
                // The short gunner's cut sits close to the hip. Turn its seam to the outside.
                var n=normal[weld[v]].normalized*(outside ? -1 : 1);
                var edge=Vector3.ProjectOnPlane(rim[weld[v]],n).normalized;
                void Point(Vector3 offset,Vector3 shading)
                {
                    positions.Add(pos[v]+width*offset);
                    normals.Add(shading.normalized);
                    originals.Add(v);
                }
                Point(Vector3.zero,n+edge);
                Point(.24f*edge-.55f*n,edge-.12f*n);
                Point(-.5f*edge-n,-n+.35f*edge);
                return start;
            }
            foreach(var (a,b,_) in border)
            {
                int i=Add(a),j=Add(b);
                for(int k=0;k<2;k++,i++,j++)
                {
                    int first=outside?i:j,second=outside?j:i;
                    indices.Add(first);indices.Add(second);indices.Add(second+1);
                    indices.Add(first);indices.Add(second+1);indices.Add(first+1);
                }
            }
            if(originals.Count==0) return;

            T[] Extend<T>(T[] src)
            {
                if(src.Length==0)return src;
                int start=src.Length;
                Array.Resize(ref src,positions.Count);
                for(int i=0;i<originals.Count;i++) src[start+i]=src[originals[i]];
                return src;
            }
            var frames=new List<(string name,float weight,Vector3[] dp,Vector3[] dn,Vector3[] dt)>();
            for(int k=0;k<mesh.blendShapeCount;k++)
            for(int f=0;f<mesh.GetBlendShapeFrameCount(k);f++)
            {
                var dp=new Vector3[pos.Length];var dn=new Vector3[pos.Length];var dt=new Vector3[pos.Length];
                mesh.GetBlendShapeFrameVertices(k,f,dp,dn,dt);
                frames.Add((mesh.GetBlendShapeName(k),mesh.GetBlendShapeFrameWeight(k,f),
                    Extend(dp),Extend(dn),Extend(dt)));
            }
            mesh.ClearBlendShapes();
            mesh.SetVertices(positions); mesh.SetNormals(normals);
            mesh.uv=Extend(uv);
            if(zone.Length>0)mesh.uv2=Extend(zone);
            if(tan.Length>0)mesh.tangents=Extend(tan);
            mesh.boneWeights=Extend(weights);
            mesh.SetTriangles(indices,0);
            foreach(var frame in frames)
                mesh.AddBlendShapeFrame(frame.name,frame.weight,frame.dp,frame.dn,frame.dt);
        }
    }
}
