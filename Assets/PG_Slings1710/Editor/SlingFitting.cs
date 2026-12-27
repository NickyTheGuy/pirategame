using UnityEditor;
using UnityEngine;
using System.Linq;

namespace PG.CrewBases1710 {
/// Local fitting room, for the standalone wardrobe Play Mode scene only.
public sealed class SlingFitting : EditorWindow {
    CrewWardrobe subject;
    int capacity=4;
    int[] grades={1,2,3,1};
    static readonly string[] finishes={"Empty","Issue","Purchase","Presentation"};
    static readonly int[] keys={6,7,8,0};

    [MenuItem("Tools/Pirate Game/Pistol strap fitting")]
    static void ShowFitting()=>GetWindow<SlingFitting>("Pistol straps");
    void OnGUI(){
        EditorGUILayout.LabelField("PG-Test    /    02U",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Use a standalone crew preview in Play Mode. All changes are temporary.",MessageType.Info);
        if(!EditorApplication.isPlaying)return;
        if(!subject && Selection.activeGameObject)
            subject=Selection.activeGameObject.GetComponentInParent<CrewWardrobe>();
        subject=(CrewWardrobe)EditorGUILayout.ObjectField("Crew",subject,typeof(CrewWardrobe),true);
        if(!subject || !subject.isActiveAndEnabled || subject.Library==null || EditorUtility.IsPersistent(subject))return;
        var looks=subject.Library.looks.Select(q=>q.id).ToArray();
        int index=EditorGUILayout.Popup("Dress in",0,new[]{"Keep current outfit"}.Concat(looks).ToArray());
        if(index>0)subject.Preset(looks[index-1]);
        capacity=EditorGUILayout.IntSlider("Cases",capacity,0,4);
        for(int i=0;i<capacity;i++)grades[i]=EditorGUILayout.Popup("Key "+keys[i],grades[i],finishes);
        if(GUILayout.Button("Show on crew")){
            int value=capacity;
            for(int i=0;i<capacity;i++)value|=grades[i]<<(3+2*i);
            PistolSling.Attach(subject).Apply((ushort)value);
        }
        if(GUILayout.Button("Remove strap") && subject.TryGetComponent<PistolSling>(out var s))s.Apply(0);
    }
}
}
