using UnityEditor;
using UnityEngine;
using System.Linq;

public static class HardwoodBuilder
{
    public static void Proof()
    {
        // Allow startup callbacks to finish before the scene and domain change.
        EditorApplication.delayCall += () => EditorApplication.delayCall += BeginSurvey;
    }
    static void BeginSurvey()
    {
        Build();
        UnderstoryBuilder.Build();
        TropicalShrubBuilder.Build();
        GroundLitterBuilder.Build();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
        SessionState.SetBool("HardwoodProof",true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void MonitorSurveyExit()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if(state!=PlayModeStateChange.EnteredEditMode || !SessionState.GetBool("HardwoodDone",false))return;
            SessionState.EraseBool("HardwoodDone");
            EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        };
    }

    const string Folder="Assets/Hardwood/";
    [MenuItem("Pirate Game/Art/Build Hardwood")]
    public static void Build()
    {
        string path=Folder+"Hardwood";
            Texture2D Map(string channel)
            {
                string file=path+channel+".png";
                var imp=(TextureImporter)AssetImporter.GetAtPath(file);
                if(channel=="Normal") imp.textureType=TextureImporterType.NormalMap;
                imp.maxTextureSize=2048;
                imp.anisoLevel=channel=="Detail"?16:8;
                if(channel=="Detail")imp.filterMode=FilterMode.Trilinear;
                imp.textureCompression=channel=="Detail"?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
                imp.sRGBTexture=channel=="Color";
                imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Pirate Game/Hardwood"));
                AssetDatabase.CreateAsset(mat,path+".mat");
            }
            mat.SetTexture("_BaseMap",Map("Color"));
            mat.SetTexture("_BarkDetail",Map("Detail"));
            mat.SetTexture("_BumpMap",Map("Normal"));
            mat.SetTexture("_Roughness",Map("Roughness"));
            mat.doubleSidedGI=true;
            EditorUtility.SetDirty(mat);
        string[] names={"Cay","Rainshade","Headland","Greenheart","Gully","Squall","Lantern","Cove","Highwood","Saltbend"};
        foreach(string name in names)
        {
            var clump=new GameObject(name);
            try
            {
                var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".fbx"),clump.transform);
                model.name="Tree";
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
                    if(Mathf.Abs(r.bounds.min.y)>.01f || r.bounds.size.y<4f || r.bounds.size.y>19f)
                        throw new System.Exception("Invalid bounds "+r.bounds);
                    Debug.Log("Hardwood check "+r.name+" "+r.bounds);
                }
                var lod=clump.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.78f,new Renderer[]{parts[0]}),new LOD(.32f,new Renderer[]{parts[1]}),new LOD(.018f,new Renderer[]{parts[2]})});
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(clump,Folder+name+".prefab");
            }
            finally { Object.DestroyImmediate(clump); }
        }
        var grove=new GameObject("HardwoodGrove");
        try
        {
            float[] x={0,1,-12,13,5,-9,-3,-6,7,13};
            float[] z={0,10,2,12,-1,13,16,3,6,1};
            for(int i=0;i<names.Length;i++)
            {
                var src=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+names[i]+".prefab");
                var tree=(GameObject)PrefabUtility.InstantiatePrefab(src,grove.transform);
                tree.transform.localPosition=new Vector3(x[i],0,z[i]);
                tree.transform.localRotation=Quaternion.Euler(0,137.508f*i,0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(tree.transform);
            }
            PrefabUtility.SaveAsPrefabAsset(grove,Folder+"HardwoodGrove.prefab");
        }
        finally { Object.DestroyImmediate(grove); }
        AssetDatabase.SaveAssets();
    }
}
