using UnityEngine;
using UnityEditor;
using System.Linq;

public static class CoastalPalmBuilder
{
    public static void Proof()
    {
        Build();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
        SessionState.SetBool("CoastalPalmProof",true);
        EditorApplication.EnterPlaymode();
    }

    const string Folder = "Assets/CoastalPalm/";

    [MenuItem("Pirate Game/Art/Build Coastal Palm")]
    public static void Build()
    {
        string normal = Folder + "PalmNormal.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(normal);
        importer.textureType = TextureImporterType.NormalMap;
        importer.SaveAndReimport();
        string path = Folder + "CoastalPalm.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Pirate Game/Coastal Palm"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find("Pirate Game/Coastal Palm");
        string rough = Folder + "PalmRoughness.png";
        var linear = (TextureImporter)AssetImporter.GetAtPath(rough);
        linear.sRGBTexture = false;
        linear.SaveAndReimport();
        mat.SetTexture("_Roughness", AssetDatabase.LoadAssetAtPath<Texture2D>(rough));
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "PalmColor.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));

        mat.SetFloat("_Cull", 0);

        mat.doubleSidedGI = true;
        EditorUtility.SetDirty(mat);
        BuildTree("Palm",11.32f,mat);
        BuildTree("Dune",6.95f,mat);
        BuildTree("Bow",9.65f,mat);
        BuildTree("Spire",15.14f,mat);
        BuildTree("Sprout",5.37f,mat);
        BuildTree("Lagoon",8.74f,mat);
        BuildTree("Hook",10.04f,mat);
        BuildTree("Sway",11.99f,mat);
        BuildTree("Reach",13.35f,mat);
        BuildTree("Sentinel",15.78f,mat);
        BuildGrove();
    }

    static void BuildGrove()
    {
        var grove=new GameObject("SanTelmoPalms");
        void Plant(string type,float x,float z,float yaw,float scale)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+type+".prefab");
            var tree=(GameObject)PrefabUtility.InstantiatePrefab(prefab,grove.transform);
            tree.transform.localPosition=new Vector3(x,0,z);
            tree.transform.localRotation=Quaternion.Euler(0,yaw,0);
            tree.transform.localScale=Vector3.one*scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tree.transform);
        }
        try
        {
            Plant("Sentinel",-98,-54,244,.93f);
            Plant("Sprout",-93,-56,34,1.1f);
            Plant("Sway",-86,-49,211,.91f);
            Plant("Hook",-79,-42,251,1.05f);
            Plant("Dune",-82,-36,75,.87f);
            Plant("Reach",-62,-31,168,1.12f);
            Plant("Lagoon",-56,-29,212,1);
            Plant("Spire",-49,-23,50,1.04f);
            Plant("Bow",-42,-27,280,.95f);
            Plant("Sprout",-44,-17,116,.82f);
            Plant("Sway",-31,-15,228,.96f);
            Plant("Bow",-14,-10,235,1.07f);
            Plant("Sentinel",-9,-3,104,.92f);
            Plant("Lagoon",-4,-6,309,1.04f);
            Plant("CoastalPalm",1,3,184,1);
            Plant("Dune",4,9,53,.87f);
            Plant("Hook",14,1,296,1);
            Plant("Spire",23,12,267,1);
            Plant("Reach",27,8,220,.86f);
            Plant("Dune",33,10,22,1.12f);
            Plant("Bow",48,26,189,.94f);
            Plant("Spire",50,35,82,.96f);
            Plant("Sprout",55,32,43,.95f);
            Plant("CoastalPalm",63,39,197,1.12f);
            PrefabUtility.SaveAsPrefabAsset(grove,"Assets/Windward/Resources/SanTelmoPalms.prefab");
        }
        finally { Object.DestroyImmediate(grove); }
    }

    static void BuildTree(string type,float height, Material mat)
    {
        var tree = new GameObject(type=="Palm" ? "CoastalPalm" : type);
        try
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + type + ".fbx");
            var model = Object.Instantiate(source, tree.transform);
            model.name = "Palm";
            foreach (var group in model.GetComponentsInChildren<LODGroup>(true))
                Object.DestroyImmediate(group);
            var parts = model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name).ToArray();
            if (parts.Length != 2) throw new System.Exception("Expected two palm meshes");
            foreach (var r in parts)
            {
                r.gameObject.SetActive(true);
                r.enabled = true;
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                Debug.Log("Palm validation " + r.name + " " + r.bounds);
                if (Mathf.Abs(r.bounds.min.y) > .01f || Mathf.Abs(r.bounds.size.y - height) > .1f)
                    throw new System.Exception("Check palm ground contact or scale");
            }
            var lod = tree.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.32f, new Renderer[]{parts[0]}),
                                new LOD(.018f, new Renderer[]{parts[1]}) });
            lod.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(tree, Folder + tree.name + ".prefab");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(tree); }
    }
}
