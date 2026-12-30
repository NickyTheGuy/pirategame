using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The deck hairstyles are rigid on one bone. Use Unity's own skinning
    // once per fit with the head at identity, then let that same head carry
    // the result. Clothes with moving joints or other shapes stay skinned.
    internal sealed class DeckHair
    {
        readonly Dictionary<(Mesh hair,Mesh beard,int fit),Mesh> styles=new();
        SkinnedMeshRenderer stand;

        static bool Rigid(SkinnedMeshRenderer part,Transform head,out int fit)
        {
            fit=0;
            var mesh=part.sharedMesh;
            if(!part.enabled || !mesh || !mesh.isReadable || mesh.bindposeCount!=1 ||
                mesh.subMeshCount!=1 || part.HasPropertyBlock()) return false;
            var bones=part.bones;
            if(bones.Length!=1 || bones[0]!=head) return false;
            for(int i=0;i<mesh.blendShapeCount;i++)
            {
                int bit=mesh.GetBlendShapeName(i) switch { "FemaleFit"=>1, "HatFit"=>2, _=>0 };
                float weight=part.GetBlendShapeWeight(i);
                if(bit==0 || (weight!=0 && weight!=100)) return false;
                if(weight==100) fit|=bit;
            }
            return true;
        }

        internal Mesh Fit(Transform head,SkinnedMeshRenderer hair,SkinnedMeshRenderer beard)
        {
            if(!Rigid(hair,head,out var fit)) return null;
            if(beard)
            {
                if(hair.sharedMaterial!=beard.sharedMaterial || !Rigid(beard,head,out var other))return null;
                fit|=other<<2;
            }
            var key=(hair.sharedMesh,beard ? beard.sharedMesh : null,fit);
            if(styles.TryGetValue(key,out var style)) return style;
            if(!stand)
            {
                stand=new GameObject("Hair forms").AddComponent<SkinnedMeshRenderer>();
                stand.enabled=false;
                stand.bones=new[]{stand.transform};
                stand.rootBone=stand.transform;
            }
            style=Bake(hair);
            if(beard)
            {
                var second=Bake(beard);
                var pair=new Mesh();
                pair.CombineMeshes(new[]{new CombineInstance{mesh=style},new CombineInstance{mesh=second}},true,false);
                Object.Destroy(style);
                Object.Destroy(second);
                style=pair;
            }
            style.name="Deck hair";
            style.RecalculateBounds();
            styles.Add(key,style);
            return style;
        }

        Mesh Bake(SkinnedMeshRenderer part)
        {
            var mesh=new Mesh();
            stand.sharedMesh=part.sharedMesh;
            for(int i=0;i<stand.sharedMesh.blendShapeCount;i++)
                stand.SetBlendShapeWeight(i,part.GetBlendShapeWeight(i));
            stand.BakeMesh(mesh,false);
            stand.sharedMesh=null;
            return mesh;
        }

        internal void Close()
        {
            foreach(var mesh in styles.Values) Object.Destroy(mesh);
            if(stand) Object.Destroy(stand.gameObject);
        }
    }

    internal sealed partial class JackalRig
    {
        DeckHair hairStyles;
        int dressed=-1;
        MeshFilter hairMesh;
        MeshRenderer strands;
        SkinnedMeshRenderer hair,beard;

        void FitHair()
        {
            if(hairStyles==null || dressed==clothes.Revision) return;
            dressed=clothes.Revision;
            if(hair) hair.forceRenderingOff=outside;
            if(beard) beard.forceRenderingOff=outside;
            hair=beard=null;
            if(strands) strands.enabled=false;
            var outfit=clothes.Worn;
            if(!outfit.TryGetValue("Hair",out var id))return;
            var first=Parts[id];
            var second=outfit.TryGetValue("FacialHair",out var face) ? Parts[face] : null;
            var head=torso[4];
            var mesh=hairStyles.Fit(head,first,second);
            if(!mesh)return;
            if(!strands)
            {
                var node=new GameObject("Deck hair");
                node.transform.SetParent(head,false);
                hairMesh=node.AddComponent<MeshFilter>();
                strands=node.AddComponent<MeshRenderer>();
            }
            hairMesh.sharedMesh=mesh;
            strands.gameObject.layer=first.gameObject.layer;
            strands.sharedMaterial=first.sharedMaterial;
            strands.renderingLayerMask=first.renderingLayerMask;
            strands.shadowCastingMode=first.shadowCastingMode;
            strands.receiveShadows=first.receiveShadows;
            strands.forceRenderingOff=outside;
            strands.enabled=true;
            hair=first;
            beard=second;
            hair.forceRenderingOff=true;
            if(beard)beard.forceRenderingOff=true;
        }
    }
}
