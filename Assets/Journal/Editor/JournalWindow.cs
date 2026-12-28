using UnityEditor;
using UnityEngine;

namespace PirateGame.Journal
{
    public sealed class JournalWindow : EditorWindow
    {
        JournalProof proof;
        Texture2D blank, reference;

        [MenuItem("Pirate Game/Journal hand")]
        static void ShowProof() => GetWindow<JournalWindow>("Journal hand");

        void OnEnable()
        {
            minSize = new Vector2(800, 560);
            proof = new JournalProof();
            proof.SetImages(blank, reference);
        }

        void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            GUILayout.Label("Blank spread", GUILayout.Width(92));
            blank = EditorGUILayout.ObjectField(blank, typeof(Texture2D), false, GUILayout.Width(190)) as Texture2D;
            GUILayout.Label("Reference", GUILayout.Width(80));
            reference = EditorGUILayout.ObjectField(reference, typeof(Texture2D), false, GUILayout.Width(190)) as Texture2D;
            if (EditorGUI.EndChangeCheck()) proof.SetImages(blank, reference);
            EditorGUILayout.EndHorizontal();
            GUI.BeginGroup(new Rect(0, 22, position.width, position.height - 22));
            proof.Draw(position.width, position.height - 22);
            GUI.EndGroup();
        }

        void OnDisable() => proof?.Dispose();
    }
}
