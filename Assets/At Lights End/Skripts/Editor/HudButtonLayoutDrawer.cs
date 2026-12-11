using TMPro;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace AtLightsEnd.Editor
{
    [CustomPropertyDrawer(typeof(HudButtonLayout))]
    public sealed class HudButtonLayoutDrawer : PropertyDrawer
    {
        private static readonly Vector2 ReferenceSize = new Vector2(1920f, 1080f);

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var foldout = new Foldout { text = property.displayName, value = property.isExpanded };
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) property.isExpanded = evt.newValue;
            });
            foreach (string field in new[] { "distanceFromSide", "distanceFromBottom", "spriteSize", "fontSize" })
                foldout.Add(new PropertyField(property.FindPropertyRelative(field)));

            var zoom = new Toggle("Ecke vergrößern");
            foldout.Add(zoom);
            var preview = new IMGUIContainer(() => DrawPreview(property, zoom.value));
            zoom.RegisterValueChangedCallback(_ => preview.MarkDirtyRepaint());
            foldout.Add(preview);
            foldout.TrackSerializedObjectValue(property.serializedObject, _ => preview.MarkDirtyRepaint());
            return foldout;
        }

        private static void DrawPreview(SerializedProperty property, bool zoom)
        {
            var serialized = property.serializedObject;
            if (serialized.isEditingMultipleObjects) return;
            bool rightAligned = serialized.targetObject is HintController;
            var layout = property.boxedValue as HudButtonLayout;
            if (layout == null) return;

            Sprite sprite;
            TMP_Text caption = null;
            if (rightAligned)
            {
                var button = serialized.FindProperty("hintButton").objectReferenceValue as Button;
                caption = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
                sprite = serialized.FindProperty("revealButtonSprite").objectReferenceValue as Sprite;
                var artwork = serialized.FindProperty("revealButtonArt").objectReferenceValue as SpriteRenderer;
                if (sprite == null && artwork != null) sprite = artwork.sprite;
                if (sprite == null && button != null && button.targetGraphic is Image image) sprite = image.sprite;
            }
            else
            {
                var artwork = serialized.FindProperty("equipmentButtonArt").objectReferenceValue as SpriteRenderer;
                sprite = artwork != null ? artwork.sprite : null;
                if (sprite == null) sprite = serialized.FindProperty("equipmentButtonSprite").objectReferenceValue as Sprite;
            }

            if (sprite == null)
            {
                EditorGUILayout.HelpBox("Für die Vorschau braucht diese Szene ein Button-Sprite.", MessageType.Info);
                return;
            }

            var menu = serialized.FindProperty("menuText").objectReferenceValue as MenuText;
            string label = rightAligned ? (menu != null ? menu.hint : caption?.text ?? "Hint")
                : (menu != null ? menu.equipmentButton : "Ghost Hunting Equipment");
            var font = rightAligned ? caption?.font : serialized.FindProperty("font").objectReferenceValue as TMP_FontAsset;
            if (font == null) font = TMP_Settings.defaultFontAsset;

            Vector2 viewSize = zoom ? new Vector2(640f, 360f) : ReferenceSize;
            float viewLeft = zoom && rightAligned ? ReferenceSize.x - viewSize.x : 0f;
            EditorGUILayout.LabelField(zoom ? "Untere Ecke · 16:9" : "Bildschirmvorschau · 16:9", EditorStyles.miniLabel);
            Rect frame = GUILayoutUtility.GetAspectRect(viewSize.x / viewSize.y);
            if (Event.current.type != EventType.Repaint) return;

            float scale = frame.width / viewSize.x;
            Rect crop = HudButtonLayout.VisibleSpriteRect(sprite);
            Rect icon = layout.IconRect(crop.size, rightAligned);
            if (rightAligned) icon.x += ReferenceSize.x;
            Vector2 captionSize = layout.CaptionSize(rightAligned);
            float captionLeft = rightAligned ? icon.xMax - captionSize.x : icon.xMin;
            var captionRect = new Rect(captionLeft, layout.distanceFromBottom, captionSize.x, captionSize.y);
            var style = new GUIStyle(EditorStyles.label)
            {
                font = font != null ? font.sourceFontFile : null,
                fontSize = Mathf.Max(1, Mathf.RoundToInt(layout.fontSize * scale)),
                alignment = rightAligned ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                padding = new RectOffset()
            };
            style.normal.textColor = Color.white;

            EditorGUI.DrawRect(frame, new Color(0.06f, 0.09f, 0.14f));
            using (new GUI.GroupScope(frame))
            {
                Rect iconDraw = ToPreview(icon, viewLeft, viewSize.y, scale);
                if (sprite.packed)
                {
                    Texture2D texture = AssetPreview.GetAssetPreview(sprite);
                    if (texture != null) GUI.DrawTexture(iconDraw, texture, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    Texture2D texture = sprite.texture;
                    var uv = new Rect(crop.x / texture.width, crop.y / texture.height,
                        crop.width / texture.width, crop.height / texture.height);
                    GUI.DrawTextureWithTexCoords(iconDraw, texture, uv);
                }
                GUI.Label(ToPreview(captionRect, viewLeft, viewSize.y, scale), label, style);
            }
        }

        private static Rect ToPreview(Rect rect, float viewLeft, float viewHeight, float scale)
        {
            return new Rect((rect.x - viewLeft) * scale, (viewHeight - rect.yMax) * scale, rect.width * scale, rect.height * scale);
        }
    }
}
