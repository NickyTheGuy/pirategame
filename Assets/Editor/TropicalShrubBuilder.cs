using UnityEditor;
using UnityEngine;
using System.Linq;

public static class TropicalShrubBuilder
{
    const string Folder="Assets/TropicalShrubs/";
    [MenuItem("Pirate Game/Art/Build Tropical Shrubs")]
    public static void Build()
    {
        string path=Folder+"Tropical";
            Texture2D Map(string channel)
            {
                string file=path+channel+".png";
                var imp=(TextureImporter)AssetImporter.GetAtPath(file);
                if(channel=="Normal") imp.textureType=TextureImporterType.NormalMap;
                imp.maxTextureSize=4096;
                imp.sRGBTexture=channel=="Color";
                imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Pirate Game/Tropical Shrub"));
                AssetDatabase.CreateAsset(mat,path+".mat");
            }
            mat.SetTexture("_BaseMap",Map("Color"));
            mat.SetTexture("_BumpMap",Map("Normal"));
            mat.SetTexture("_Roughness",Map("Roughness"));
            mat.doubleSidedGI=true;
            EditorUtility.SetDirty(mat);
        foreach(string name in new[]{"BeachGrape","CoralBloom","SilverThicket","TorchLeaf","GoldenBell","IndigoBerry","EmeraldFan","WindwardBush"})
        {
            var clump=new GameObject(name);
            try
            {
                var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".fbx"),clump.transform);
                model.name="Branches";
                foreach(var group in model.GetComponentsInChildren<LODGroup>(true))
                    Object.DestroyImmediate(group);
                var parts=model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r=>r.name).ToArray();
                if(parts.Length!=3) throw new System.Exception(name);
                foreach(var r in parts)
                {
                    r.gameObject.SetActive(true);
                    r.enabled=true;
                    r.sharedMaterial=mat;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                    if(Mathf.Abs(r.bounds.min.y)>.01f || r.bounds.size.y<.57f || r.bounds.size.y>2.1f)
                        throw new System.Exception("Invalid bounds "+r.bounds);
                    Debug.Log("Shrub check "+r.name+" "+r.bounds);
                }
                var lod=clump.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.62f,new Renderer[]{parts[0]}),new LOD(.16f,new Renderer[]{parts[1]}),new LOD(.02f,new Renderer[]{parts[2]})});
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(clump,Folder+name+".prefab");
            }
            finally { Object.DestroyImmediate(clump); }
        }
        AssetDatabase.SaveAssets();
    }
}
