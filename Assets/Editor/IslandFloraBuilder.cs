using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using PirateGame;

public static class IslandFloraBuilder
{
    [MenuItem("Pirate Game/Art/Rebuild Island Vegetation Palette")]
    public static void Build()
    {
        const string path="Assets/Windward/Resources/WindwardFlora.asset";
        var config=AssetDatabase.LoadAssetAtPath<IslandFlora>(path);
        if(!config)
        {
            config=ScriptableObject.CreateInstance<IslandFlora>();
            AssetDatabase.CreateAsset(config,path);
        }
        if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShoreGrass/GaleGrass.prefab"))ShoreGrassBuilder.Build();
        var models=new List<GameObject>();
        void Add(string folder,string names)
        {
            foreach(string name in names.Split(' '))
            {
                var item=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/{folder}/{name}.prefab");
                if(!item || !item.GetComponent<LODGroup>())throw new System.Exception("Missing vegetation model "+name);
                models.Add(item);
            }
        }
        Add("Hardwood","Cay Rainshade Headland Greenheart Gully Squall Lantern Cove Highwood Saltbend");
        Add("CoastalPalm","CoastalPalm Dune Bow Spire Sprout Lagoon Hook Sway Reach Sentinel");
        Add("TropicalShrubs","BeachGrape SilverThicket WindwardBush CoralBloom TorchLeaf GoldenBell IndigoBerry EmeraldFan");
        Add("Understory","SwordFern ButtonFern CopperFern SilverFern NestFern ElephantEar SplitLeaf PrayerLeaf PaddleLeaf ArrowLeaf");
        Add("GroundLitter","GrapeFall PalmRibbon ForkedTwig SplitHusk RustLeaves PalmTip SeedSpill Driftwood BloomFall OldFrond CurledBark ForestFloor");
        Add("ShoreGrass","SaltMat LimeFan BlueDune StrawCurl SeaOats SandRunner CopperTips RibbonGrass TidalRush MistPlume Foxtail GaleGrass");
        config.models=models.ToArray();
        config.spans=new float[]{12.1163f,14.0867f,12.7559f,15.8544f,6.4364f,14.0854f,13.2913f,12.0421f,17.1825f,11.3822f,11.9201f,7.6548f,17.3277f,15.8174f,6.7494f,11.9061f,14.9381f,12.5263f,17.8174f,16.4905f};
        const string atlas="Assets/IslandFlora/CanopyCards.png";
        var imp=(TextureImporter)AssetImporter.GetAtPath(atlas);
        imp.alphaIsTransparency=false;
        imp.textureCompression=TextureImporterCompression.Uncompressed;
        imp.mipMapsPreserveCoverage=false;
        imp.alphaTestReferenceValue=.38f;
        imp.npotScale=TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
        if(!config.cards)
        {
            config.cards=new Material(Shader.Find("Pirate Game/Distant Canopies"));
            AssetDatabase.CreateAsset(config.cards,"Assets/IslandFlora/Canopies.mat");
        }
        config.cards.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(atlas);
        EditorUtility.SetDirty(config.cards);
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        Debug.Log("Island palette ready "+models.Count);
    }
    public static void Proof()
    {
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>
        {
            Build();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
            SessionState.SetBool("IslandProof",true);
            EditorApplication.EnterPlaymode();
        };
    }
    [InitializeOnLoadMethod]
    static void Monitor()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state!=PlayModeStateChange.EnteredEditMode || !SessionState.GetBool("IslandProofDone",false))return;
            SessionState.EraseBool("IslandProofDone");
            EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        };
    }
}

[CustomEditor(typeof(IslandFlora))]
public sealed class IslandFloraInspector : Editor
{
    [MenuItem("Pirate Game/Art/Island Vegetation Settings")]
    static void SelectSettings()
    {
        Selection.activeObject=Resources.Load<IslandFlora>("WindwardFlora");
    }
    float radius=15;
    public override void OnInspectorGUI()
    {
        var settings=(IslandFlora)target;
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Clearings use X = east, Y = north and Z = radius in chart metres. Edits persist. Apply in Play Mode or reload the chart.",MessageType.Info);
        if(!Application.isPlaying || settings.replant==null)return;
        EditorGUILayout.LabelField("Generated trees",settings.treeCount.ToString("N0"));
        EditorGUILayout.LabelField("Camera east / north",settings.surveyPoint.ToString("F1"));
        radius=EditorGUILayout.Slider("Clearing radius (m)",radius,3,200);
        if(GUILayout.Button("Reserve clearing at camera"))
        {
            Undo.RecordObject(settings,"Reserve clearing");
            var point=settings.surveyPoint;
            ArrayUtility.Add(ref settings.clearings,new Vector3(point.x,point.y,radius));
            EditorUtility.SetDirty(settings);
        }
        if(GUILayout.Button("Regenerate all islands"))settings.replant.Invoke();
    }
    public override bool RequiresConstantRepaint()=>Application.isPlaying;
}
