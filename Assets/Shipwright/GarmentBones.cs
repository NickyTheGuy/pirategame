using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Prepare the inactive wardrobe once. A hoop follows one bone, a shirt
    // can follow several dozen. Each keeps its complete set of weights,
    // bind poses, shape channels and vertices without the unused matrices.
    internal sealed class GarmentBones : MonoBehaviour
    {
        readonly Dictionary<Mesh,Pattern> patterns=new();
        internal readonly DeckHair Hair=new();
        internal readonly DeckKit Kits=new();
        internal Transform Shelf {get;private set;}

        internal static GarmentBones Create()
        {
            var holder=new GameObject("Deck wardrobe").AddComponent<GarmentBones>();
            var shelf=new GameObject("Outfit patterns");
            shelf.SetActive(false);
            shelf.transform.SetParent(holder.transform,false);
            holder.Shelf=shelf.transform;
            return holder;
        }

        sealed class Pattern
        {
            internal readonly Mesh mesh;
            readonly int[] order;

            internal Pattern(Mesh source)
            {
                // Reassign just the four imported indices. SetBoneWeights
                // normalizes even an existing list and rounds some weights.
                // Leave meshes with extra influences completely untouched.
                var sizes=source.GetBonesPerVertex();
                for(int i=0;i<sizes.Length;i++)if(sizes[i]>4)return;
                var bind=source.bindposes;
                var weights=source.GetAllBoneWeights();
                if(bind.Length==0 || weights.Length==0)return;
                var map=new int[bind.Length];
                Array.Fill(map,-1);
                for(int i=0;i<weights.Length;i++)map[weights[i].boneIndex]=0;
                int count=0;
                for(int i=0;i<map.Length;i++)if(map[i]>=0)map[i]=count++;
                if(count==0 || count==bind.Length)return;

                order=new int[count];
                var poses=new Matrix4x4[count];
                for(int i=0;i<map.Length;i++)
                {
                    int j=map[i];
                    if(j<0)continue;
                    order[j]=i;
                    poses[j]=bind[i];
                }

                var copy=source.boneWeights;
                for(int i=0;i<copy.Length;i++)
                {
                    ref var w=ref copy[i];
                    w.boneIndex0=w.weight0==0 ? 0 : map[w.boneIndex0];
                    w.boneIndex1=w.weight1==0 ? 0 : map[w.boneIndex1];
                    w.boneIndex2=w.weight2==0 ? 0 : map[w.boneIndex2];
                    w.boneIndex3=w.weight3==0 ? 0 : map[w.boneIndex3];
                }
                mesh=UnityEngine.Object.Instantiate(source);
                mesh.name=source.name;
                mesh.bindposes=poses;
                mesh.boneWeights=copy;
            }

            internal void Fit(SkinnedMeshRenderer part)
            {
                if(!mesh)return;
                var bones=part.bones;
                var used=new Transform[order.Length];
                for(int i=0;i<used.Length;i++)used[i]=bones[order[i]];
                part.sharedMesh=mesh;
                part.bones=used;
            }
        }

        internal void Prepare(GameObject source,SkinnedMeshRenderer uniform=null)
        {
            foreach(var part in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // The body is the lookup skeleton for the hands and weapons.
                // The issued uniform switches between independently bound meshes.
                if(part.name=="Body" || part==uniform)continue;
                var mesh=part.sharedMesh;
                if(!mesh || !mesh.isReadable || mesh.GetBlendShapeIndex("FemaleFit")<0)continue;
                if(!patterns.TryGetValue(mesh,out var pattern))patterns.Add(mesh,pattern=new Pattern(mesh));
                pattern.Fit(part);
            }
        }

        void OnDestroy()
        {
            Hair.Close();
            Kits.Close();
            foreach(var pattern in patterns.Values)if(pattern.mesh)Destroy(pattern.mesh);
        }
    }
}
