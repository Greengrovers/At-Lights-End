using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace AtLightsEnd.Editor
{
    [CustomEditor(typeof(DialogueAsset))]
    public sealed class DialogueAssetEditor : UnityEditor.Editor
    {
        private SerializedProperty hintDialog;
        private ReorderableList notes;

        private void OnEnable()
        {
            hintDialog = serializedObject.FindProperty("hintDialog");
            notes = new ReorderableList(serializedObject, serializedObject.FindProperty("hintNotes"), true, true, true, true);
            notes.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Hints");
            notes.drawElementCallback = (rect, index, active, focused) =>
            {
                rect.y += 2f;
                rect.height = EditorGUIUtility.singleLineHeight;
                EditorGUI.PropertyField(rect, notes.serializedProperty.GetArrayElementAtIndex(index), GUIContent.none);
            };
            notes.onAddCallback = list =>
            {
                int index = list.serializedProperty.arraySize;
                list.serializedProperty.arraySize++;
                list.serializedProperty.GetArrayElementAtIndex(index).stringValue = "";
                list.index = index;
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(hintDialog);
            if (hintDialog.boolValue) notes.DoLayoutList();
            EditorGUILayout.HelpBox(DialogueWriter.Help, MessageType.None);
            DrawPropertiesExcluding(serializedObject, "m_Script", "hintDialog", "hintNotes");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
