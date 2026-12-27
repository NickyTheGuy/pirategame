using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // A role prefab is art only. The existing rig owns movement, hand IK and tools.
    // All meshes are exported together in the reference rig's rest pose.
    internal sealed class ModularOutfit
    {
        internal readonly struct Piece
        {
            internal readonly SkinnedMeshRenderer Skin;
            internal readonly int[] Bones;
            readonly int bit;
            readonly bool under;
            internal Piece(SkinnedMeshRenderer skin,int[] bones,int bit,bool under)
            {
                Skin=skin; Bones=bones; this.bit=bit; this.under=under;
            }
            internal bool Visible(byte worn) => bit==0 || ((worn & bit)!=0)!=under;
        }
        internal readonly List<Piece> Parts=new();
        static readonly string[] Slots={"Hat","Shirt","Pants","Shoes"};

        internal static ModularOutfit Read(GameObject asset,GameObject reference)
        {
            var kit=new ModularOutfit();
            var rig=reference.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            bool body=false;
            int items=0;
            void Require(bool ok,string why)
            {
                if(!ok) throw new System.ArgumentException(asset.name+" wardrobe — "+why);
            }
            Require(asset.GetComponentsInChildren<MeshRenderer>(true).Length==0,
                "rigid meshes must be skinned to the reference joints");
            foreach(var part in asset.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Suffixes allow separate left and right shoes or multiple shirt layers.
                var key=part.name.Split('_')[0];
                bool under=key.StartsWith("Base",System.StringComparison.Ordinal);
                int slot=System.Array.IndexOf(Slots,under ? key.Substring(4) : key);
                Require(key=="Body" || slot>=0,"unknown region "+part.name);
                int bit=slot<0 ? 0 : 1<<slot;
                if(!under) items|=bit;
                if(key=="Body") body=true;
                var bones=part.bones;
                Require(part.sharedMesh && bones.Length>0 && part.sharedMesh.bindposeCount==bones.Length,
                    "missing skin weights on "+part.name);
                var mats=part.sharedMaterials;
                Require(mats.Length==part.sharedMesh.subMeshCount && System.Array.TrueForAll(mats,m=>m),
                    "missing materials on "+part.name);
                var map=new int[bones.Length];
                for(int i=0;i<map.Length;i++)
                {
                    var bone=bones[i];
                    Require(bone,"missing joint on "+part.name);
                    int index=System.Array.FindIndex(rig,t=>t.name==bone.name);
                    Require(index>=0,"unknown joint "+bone.name);
                    var from=asset.transform.worldToLocalMatrix*bone.localToWorldMatrix;
                    var to=reference.transform.worldToLocalMatrix*rig[index].localToWorldMatrix;
                    Require(Vector3.Distance(from.GetColumn(3),to.GetColumn(3))<.003f &&
                        Quaternion.Angle(from.rotation,to.rotation)<1f &&
                        (from.lossyScale-to.lossyScale).magnitude<.001f,
                        "different rest pose or units at "+bone.name);
                    map[i]=index;
                }
                kit.Parts.Add(new Piece(part,map,bit,under));
            }
            Require(body,"missing Body");
            for(int i=0;i<Slots.Length;i++) Require((items & 1<<i)!=0,"missing "+Slots[i]);
            return kit;
        }

        internal SkinnedMeshRenderer[] Bind(SkinnedMeshRenderer driver)
        {
            var rig=driver.bones;
            var result=new SkinnedMeshRenderer[Parts.Count];
            for(int i=0;i<result.Length;i++)
            {
                var part=Parts[i];
                var obj=new GameObject(part.Skin.name) { layer=driver.gameObject.layer };
                obj.transform.SetParent(driver.transform,false);
                var skin=result[i]=obj.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=part.Skin.sharedMesh;
                skin.sharedMaterials=part.Skin.sharedMaterials;
                skin.bones=System.Array.ConvertAll(part.Bones,index=>rig[index]);
                skin.rootBone=driver.rootBone;
                skin.localBounds=driver.localBounds;
                skin.enabled=part.Visible(0);
            }
            driver.enabled=false;
            return result;
        }
    }

    internal sealed partial class PirateModel
    {
        static readonly Dictionary<int,ModularOutfit> kits=new();
        internal static string KitPath(int role) => "Wardrobe/"+Names[role];

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Pirate Game/Checks/Modular outfits")]
        static void CheckKits()
        {
            int count=0;
            kits.Clear();
            for(int i=0;i<Names.Length;i++)
            {
                if(!Jackal(i)) continue;
                var asset=Resources.Load<GameObject>(KitPath(i));
                if(!asset) { Debug.Log(KitPath(i)+" uses the original pirate."); continue; }
                var outfit=ModularOutfit.Read(asset,Template(i));
                Debug.Log(KitPath(i)+" has "+outfit.Parts.Count+" compatible parts.",asset);
                count++;
            }
            Debug.Log("Modular outfits checked. "+count+" imported roles.");
        }
#endif
        static ModularOutfit Kit(int role)
        {
            if(kits.TryGetValue(role,out var kit)) return kit;
            var asset=Resources.Load<GameObject>(KitPath(role));
            if(asset)
            {
                try { kit=ModularOutfit.Read(asset,Template(role)); }
                catch(System.ArgumentException ex) { Debug.LogWarning(ex.Message+". Using original pirate."); }
            }
            return kits[role]=kit;
        }

        ModularOutfit kit;
        SkinnedMeshRenderer[] layers;
        MaterialPropertyBlock dye;
        GameObject borrowedHat;
        internal byte Worn { get; private set; }

        static Vector4 Colours(int worn) => new(worn&1,(worn>>1)&1,(worn>>2)&1,(worn>>3)&1);
        internal void Dress(byte worn,ushort strap=0)
        {
            FitStrap(strap);
            if(Worn==worn) return;
            Worn=worn;
            if(kit!=null)
            {
                for(int i=0;i<layers.Length;i++) layers[i].enabled=kit.Parts[i].Visible(worn);
                return;
            }
            dye??=new MaterialPropertyBlock();
            dye.SetVector("_Worn",Colours(worn));
            body.SetPropertyBlock(dye);
            if(role!=JackalGunner) return;
            if(!borrowedHat && (worn&1)!=0)
            {
                borrowedHat=new GameObject("Trial hat");
                borrowedHat.transform.SetParent(neck.bone,false);
                borrowedHat.AddComponent<MeshFilter>().sharedMesh=GunnerHat();
                borrowedHat.AddComponent<MeshRenderer>().sharedMaterial=hatMaterial;
            }
            if(borrowedHat) borrowedHat.SetActive((worn&1)!=0);
        }

        // The only bareheaded hire borrows a copy of the player's original brim.
        static Mesh hat;
        static Material hatMaterial;
        static Transform Head(int role) => System.Array.Find(
            Template(role).GetComponentInChildren<SkinnedMeshRenderer>().bones,b=>b.name=="Neck");
        static Mesh GunnerHat()
        {
            if(hat) return hat;
            var src=Template(Player).GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh=src.sharedMesh;
            var mask=new List<Vector4>();
            mesh.GetUVs(3,mask);
            var points=mesh.vertices;
            var tri=new List<int>();
            var verts=new List<Vector3>();
            var indices=new Dictionary<int,int>();
            var head=Head(JackalGunner);
            var toHead=head.worldToLocalMatrix*Matrix4x4.TRS(head.position+Vector3.up*.017f,
                Quaternion.identity,Vector3.one*1.12f)*Matrix4x4.Translate(-Head(Player).position)*src.localToWorldMatrix;
            var faces=mesh.GetTriangles(2);
            for(int i=0;i<faces.Length;i+=3)
            {
                if(mask[faces[i]].x<.5f) continue;
                for(int j=i;j<i+3;j++)
                {
                    int v=faces[j];
                    if(!indices.TryGetValue(v,out int index))
                    {
                        indices[v]=index=verts.Count;
                        verts.Add(toHead.MultiplyPoint3x4(points[v]));
                    }
                    tri.Add(index);
                }
            }
            hat=new Mesh {name="Trial felt",hideFlags=HideFlags.HideAndDontSave};
            hat.SetVertices(verts);
            hat.SetTriangles(tri,0);
            hat.RecalculateNormals();
            hatMaterial=new Material(Resources.Load<Material>("DeckPaint")) {
                color=new Color(.66f,.17f,.11f),mainTexture=Texture2D.whiteTexture,hideFlags=HideFlags.HideAndDontSave };
            return hat;
        }

        internal static void DrawOutfit(int role,byte worn,Matrix4x4 model,CommandBuffer draw,
            Material shader,MaterialPropertyBlock props,ushort strap=0)
        {
            void Part(Mesh mesh,Matrix4x4 basis,int sub,Texture texture,Color tint)
            {
                props.SetTexture("_MainTex",texture ? texture : Texture2D.whiteTexture);
                props.SetVector("_Paint",QualitySettings.activeColorSpace==ColorSpace.Linear ? tint.linear : tint);
                draw.DrawMesh(mesh,model*basis,shader,sub,0,props);
            }
            var outfit=Kit(role);
            props.SetVector("_Worn",outfit==null ? Colours(worn) : Vector4.zero);
            if(outfit!=null)
            {
                foreach(var piece in outfit.Parts)
                {
                    if(!piece.Visible(worn)) continue;
                    var skin=piece.Skin;
                    var materials=skin.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                        Part(skin.sharedMesh,skin.transform.localToWorldMatrix,i,materials[i].mainTexture,materials[i].color);
                }
            }
            else
            {
                var skin=Template(role).GetComponentInChildren<SkinnedMeshRenderer>();
                for(int i=0;i<skin.sharedMesh.subMeshCount;i++)
                    Part(skin.sharedMesh,skin.transform.localToWorldMatrix,i,Clothing(role,i),Color.white);
                if(role==JackalGunner && (worn&1)!=0)
                    Part(GunnerHat(),Head(role).localToWorldMatrix,0,null,hatMaterial.color);
            }
            props.SetVector("_Worn",Vector4.zero);
            props.SetVector("_Paint",Color.white);
            DrawStrap(role,strap,model,draw,shader,props);
        }
    }
}
