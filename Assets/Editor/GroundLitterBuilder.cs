using UnityEditor;
using UnityEngine;
using System.Linq;

public static class GroundLitterBuilder
{
    const string Folder="Assets/GroundLitter/";
    [MenuItem("Pirate Game/Art/Build Ground Litter")]
    public static void Build()
    {
        string path=Folder+"Litter";
            Texture2D Map(string channel)
            {
                string file=path+channel+".png";
                var imp=(TextureImporter)AssetImporter.GetAtPath(file);
                if(channel=="Normal") imp.textureType=TextureImporterType.NormalMap;
                imp.maxTextureSize=2048;
                imp.sRGBTexture=channel=="Color";
                imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Pirate Game/Ground Litter"));
                AssetDatabase.CreateAsset(mat,path+".mat");
            }
            mat.SetTexture("_BaseMap",Map("Color"));
            mat.SetTexture("_BumpMap",Map("Normal"));
            mat.SetTexture("_Roughness",Map("Roughness"));
            mat.doubleSidedGI=true;
            EditorUtility.SetDirty(mat);
        foreach(string name in new[]{"GrapeFall","PalmRibbon","ForkedTwig","SplitHusk","RustLeaves","PalmTip","SeedSpill","Driftwood","BloomFall","OldFrond","CurledBark","ForestFloor"})
        {
            var clump=new GameObject(name);
            try
            {
                var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".fbx"),clump.transform);
                model.name="Debris";
                foreach(var group in model.GetComponentsInChildren<LODGroup>(true))
                    Object.DestroyImmediate(group);
                var parts=model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r=>r.name).ToArray();
                if(parts.Length!=1) throw new System.Exception(name);
                foreach(var r in parts)
                {
                    r.gameObject.SetActive(true);
                    r.enabled=true;
                    r.sharedMaterial=mat;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                    if(Mathf.Abs(r.bounds.min.y)>.01f || r.bounds.size.y<.001f || r.bounds.size.y>.25f)
                        throw new System.Exception("Invalid bounds "+r.bounds);
                    Debug.Log("Litter check "+r.name+" "+r.bounds);
                }
                var lod=clump.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.01f,new Renderer[]{parts[0]})});
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(clump,Folder+name+".prefab");
            }
            finally { Object.DestroyImmediate(clump); }
        }
        AssetDatabase.SaveAssets();
    }
}
