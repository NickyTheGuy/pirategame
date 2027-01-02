using UnityEditor;
using UnityEngine;
using System.Linq;

public static class ShoreGrassBuilder
{
    const string Folder="Assets/ShoreGrass/";
    public static void Proof()
    {
        Build();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
        SessionState.SetBool("ShoreGrassProof",true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Pirate Game/Art/Build Shore Grass")]
    public static void Build()
    {
        foreach(string name in new[]{"SaltMat","LimeFan","BlueDune","StrawCurl","SeaOats","SandRunner","CopperTips","RibbonGrass","TidalRush","MistPlume","Foxtail","GaleGrass"})
        {
            string path=Folder+name;
            Texture2D Map(string channel)
            {
                string file=path+channel+".png";
                var imp=(TextureImporter)AssetImporter.GetAtPath(file);
                if(channel=="Normal") imp.textureType=TextureImporterType.NormalMap;
                imp.sRGBTexture=channel=="Color";
                imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Pirate Game/Shore Grass"));
                AssetDatabase.CreateAsset(mat,path+".mat");
            }
            mat.SetTexture("_BaseMap",Map("Color"));
            mat.SetTexture("_BumpMap",Map("Normal"));
            mat.SetTexture("_Roughness",Map("Roughness"));
            mat.doubleSidedGI=true;
            EditorUtility.SetDirty(mat);
            var clump=new GameObject(name);
            try
            {
                var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx"),clump.transform);
                model.name="Blades";
                foreach(var group in model.GetComponentsInChildren<LODGroup>(true))
                    Object.DestroyImmediate(group);
                var parts=model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r=>r.name).ToArray();
                if(parts.Length!=2) throw new System.Exception(name);
                foreach(var r in parts)
                {
                    r.gameObject.SetActive(true);
                    r.enabled=true;
                    r.sharedMaterial=mat;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                    if(Mathf.Abs(r.bounds.min.y)>.01f || r.bounds.size.y<.075f || r.bounds.size.y>1.2f)
                        throw new System.Exception("Invalid bounds "+r.bounds);
                    Debug.Log("Grass check "+r.name+" "+r.bounds);
                }
                var lod=clump.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.09f,new Renderer[]{parts[0]}),new LOD(.014f,new Renderer[]{parts[1]})});
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(clump,path+".prefab");
            }
            finally { Object.DestroyImmediate(clump); }
        }
        AssetDatabase.SaveAssets();
    }
}
