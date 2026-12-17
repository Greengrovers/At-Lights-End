using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AtLightsEnd.Editor
{
    [CustomPropertyDrawer(typeof(HudButtonLayout))]
    public sealed class HudButtonLayoutDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var foldout = new Foldout { text = property.displayName, value = property.isExpanded };
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) property.isExpanded = evt.newValue;
            });
            foreach (string field in new[] { "distanceFromSide", "distanceFromBottom", "spriteSize", "fontSize", "spriteOffset", "captionOffset" })
                foldout.Add(new PropertyField(property.FindPropertyRelative(field)));

            var owner = property.serializedObject.targetObject as Component;
            if (owner != null && !property.serializedObject.isEditingMultipleObjects)
            {
                var button = new Button(() => RoomPreviewWindow.OpenForHud(owner.gameObject.scene))
                    { text = "In Scene View platzieren" };
                foldout.Add(button);
            }
            return foldout;
        }
    }
}
