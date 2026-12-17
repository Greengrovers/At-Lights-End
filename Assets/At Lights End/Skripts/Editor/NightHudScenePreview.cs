using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AtLightsEnd.Editor
{
    internal sealed class NightHudScenePreview : IDisposable
    {
        private sealed class Item
        {
            public SerializedObject Settings;
            public string LayoutField;
            public Button Button;
            public TMP_Text Caption;
            public bool RightAligned;
            public Sprite Source;
            public Sprite Cropped;
            public Vector4 LastValues;
            public Vector2 LastSpriteOffset;
            public Vector2 LastCaptionOffset;
            public RectTransform Rect => (RectTransform)Button.transform;
            public SerializedProperty Layout => Settings.FindProperty(LayoutField);
        }

        private readonly Camera camera;
        private readonly Camera previewCamera;
        private readonly RectTransform surface;
        private readonly Item equipment;
        private readonly Item hint;
        private readonly Button originalHint;
        private RenderTexture cameraImage;
        private SceneView placementView;
        private Vector3 framedPosition;
        private float framedSize;
        private Item dragged;
        private string draggedOffset;
        private Vector2 dragStart;
        private Vector2 initialOffsets;
        private int undoGroup;
        private int capturedControl;

        public GameObject OriginalHint => originalHint.gameObject;

        public NightHudScenePreview(Camera camera, SessionUI session, HintController controller)
        {
            this.camera = camera;
            framedPosition = camera.transform.position;
            framedSize = camera.orthographicSize;
            var hintSettings = new SerializedObject(controller);
            originalHint = hintSettings.FindProperty("hintButton").objectReferenceValue as Button;
            if (originalHint == null) throw new InvalidOperationException("The night HUD has no Hint button.");

            var cameraObject = new GameObject("Night HUD (Preview Camera)", typeof(Camera));
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            previewCamera = cameraObject.GetComponent<Camera>();
            previewCamera.enabled = false;

            var root = new GameObject("Night HUD (Scene View Preview)", typeof(RectTransform), typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            surface = root.GetComponent<RectTransform>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = DialogueView.SortingOrder - 1;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;

            equipment = MakeItem(new SerializedObject(session), "equipmentButtonLayout", session.CreateEquipmentButton(surface), false);
            var hintCopy = UnityEngine.Object.Instantiate(originalHint, surface, false);
            hintCopy.gameObject.SetActive(true);
            hint = MakeItem(hintSettings, "hintButtonLayout", hintCopy, true);
            SceneView.duringSceneGui += HandleDrag;
            Refresh();
        }

        public void ShowIn(SceneView view)
        {
            placementView = view;
            view.Repaint();
        }

        public void SetFraming(Vector3 position, float orthographicSize)
        {
            framedPosition = position;
            framedSize = orthographicSize;
        }

        private static Item MakeItem(SerializedObject settings, string layoutField, Button button, bool rightAligned)
        {
            button.transition = Selectable.Transition.None;
            return new Item
            {
                Settings = settings, LayoutField = layoutField, Button = button, RightAligned = rightAligned,
                Caption = button.GetComponentInChildren<TMP_Text>(true),
                LastValues = new Vector4(float.NaN, 0f, 0f, 0f)
            };
        }

        public void Refresh()
        {
            float aspect = camera.aspect;
            if (aspect <= 0f) return;
            // Same reference units as Canvas Scaler's 1920 × 1080 / Match 0.5.
            float unitsHigh = 1080f * Mathf.Sqrt((1920f / 1080f) / aspect);
            var canvasSize = new Vector2(unitsHigh * aspect, unitsHigh);
            float distance = Mathf.Max(1f, camera.nearClipPlane + 0.1f);
            Vector3 center = framedPosition + camera.transform.forward * distance;
            float worldHeight = camera.orthographic
                ? 2f * framedSize : 2f * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float scale = worldHeight / unitsHigh;

            bool geometryChanged = surface.sizeDelta != canvasSize || surface.position != center ||
                surface.rotation != camera.transform.rotation || !Mathf.Approximately(surface.localScale.x, scale);
            if (geometryChanged)
            {
                surface.sizeDelta = canvasSize;
                surface.SetPositionAndRotation(center, camera.transform.rotation);
                surface.localScale = Vector3.one * scale;
            }

            bool equipmentChanged = RefreshItem(equipment);
            bool hintChanged = RefreshItem(hint);
            if (geometryChanged || equipmentChanged || hintChanged)
            {
                Canvas.ForceUpdateCanvases();
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }

        private bool RefreshItem(Item item)
        {
            item.Settings.UpdateIfRequiredOrScript();
            var layout = (HudButtonLayout)item.Layout.boxedValue;
            var values = new Vector4(layout.distanceFromSide, layout.distanceFromBottom, layout.spriteSize, layout.fontSize);
            var menu = item.Settings.FindProperty("menuText").objectReferenceValue as MenuText;
            Sprite source = item.RightAligned
                ? (item.Settings.FindProperty("revealButtonSprite").objectReferenceValue as Sprite)
                : (item.Settings.FindProperty("equipmentButtonSprite").objectReferenceValue as Sprite);
            var renderer = item.Settings.FindProperty(item.RightAligned ? "revealButtonArt" : "equipmentButtonArt")
                .objectReferenceValue as SpriteRenderer;
            if (renderer != null && renderer.sprite != null && (source == null || !item.RightAligned))
                source = renderer.sprite;
            if (source == null && item.RightAligned && originalHint.targetGraphic is Image image) source = image.sprite;

            bool artChanged = item.Source != source;
            if (artChanged)
            {
                if (item.Cropped != null) UnityEngine.Object.DestroyImmediate(item.Cropped);
                item.Source = source;
                item.Cropped = SessionUI.CreateHudSprite(source);
                if (item.Cropped != null) item.Cropped.hideFlags = HideFlags.HideAndDontSave;
            }
            if (item.Button.gameObject.activeSelf != (source != null))
                item.Button.gameObject.SetActive(source != null);

            string label = item.Caption != null ? item.Caption.text : "";
            string desiredLabel = menu == null ? label : item.RightAligned ? menu.hint : menu.equipmentButton;
            if (item.Caption != null && label != desiredLabel) item.Caption.text = desiredLabel;
            bool layoutChanged = item.LastValues != values || item.LastSpriteOffset != layout.spriteOffset ||
                item.LastCaptionOffset != layout.captionOffset;
            if (source != null && (artChanged || layoutChanged))
                SessionUI.ApplySpriteButton(item.Button, item.Cropped != null ? item.Cropped : source, layout, item.RightAligned);
            item.LastValues = values;
            item.LastSpriteOffset = layout.spriteOffset;
            item.LastCaptionOffset = layout.captionOffset;
            return artChanged || layoutChanged || label != desiredLabel;
        }

        private void HandleDrag(SceneView view)
        {
            if (view != placementView) return;
            var evt = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (camera.aspect <= 0f || view.position.width < 40f || view.position.height < 80f) return;
            var available = new Rect(10f, 36f, view.position.width - 20f, view.position.height - 46f);
            float width = Mathf.Min(available.width, available.height * camera.aspect);
            var gameFrame = new Rect(0f, 0f, width, width / camera.aspect) { center = available.center };
            if (evt.type == EventType.Repaint) DrawCameraImage(available, gameFrame);

            if (dragged != null && capturedControl == control && GUIUtility.hotControl == control &&
                (evt.type == EventType.MouseUp || evt.type == EventType.Ignore))
            {
                FinishDrag();
                evt.Use();
                return;
            }
            if (evt.alt || (!gameFrame.Contains(evt.mousePosition) && dragged == null)) return;
            Vector2 point = PointerToCanvas(gameFrame, evt.mousePosition);
            Vector3 world = surface.TransformPoint(point);
            var hit = HitPart(hint, world, out string offset) ? hint :
                HitPart(equipment, world, out offset) ? equipment : null;
            if (evt.type == EventType.Layout) HandleUtility.AddControl(control, 0f);

            if (evt.type == EventType.MouseDown && evt.button == 0 && hit != null && HandleUtility.nearestControl == control)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(offset == "spriteOffset" ? "Move Night HUD Sprite" : "Move Night HUD Caption");
                dragged = hit;
                draggedOffset = offset;
                capturedControl = control;
                GUIUtility.hotControl = control;
                dragStart = point;
                initialOffsets = hit.Layout.FindPropertyRelative(offset).vector2Value;
                evt.Use();
            }
            else if (evt.type == EventType.MouseDrag && dragged != null && capturedControl == control && GUIUtility.hotControl == control)
            {
                Vector2 delta = point - dragStart;
                dragged.Layout.FindPropertyRelative(draggedOffset).vector2Value = initialOffsets + delta;
                dragged.Settings.ApplyModifiedProperties();
                Refresh();
                evt.Use();
            }
        }

        private Vector2 PointerToCanvas(Rect frame, Vector2 mouse)
        {
            var normalized = new Vector2((mouse.x - frame.x) / frame.width, (frame.yMax - mouse.y) / frame.height);
            return surface.rect.min + Vector2.Scale(normalized, surface.rect.size);
        }

        private void DrawCameraImage(Rect available, Rect frame)
        {
            int height = Mathf.Clamp(Mathf.CeilToInt(frame.height * EditorGUIUtility.pixelsPerPoint), 256, 1080);
            int width = Mathf.Max(1, Mathf.RoundToInt(height * camera.aspect));
            if (cameraImage == null || cameraImage.width != width || cameraImage.height != height)
            {
                if (cameraImage != null) UnityEngine.Object.DestroyImmediate(cameraImage);
                cameraImage = new RenderTexture(width, height, 24) { hideFlags = HideFlags.HideAndDontSave };
            }

            previewCamera.CopyFrom(camera);
            previewCamera.enabled = false;
            previewCamera.transform.SetPositionAndRotation(framedPosition, camera.transform.rotation);
            previewCamera.targetTexture = cameraImage;
            previewCamera.aspect = camera.aspect;
            if (previewCamera.orthographic) previewCamera.orthographicSize = framedSize;
            previewCamera.Render();

            Handles.BeginGUI();
            try
            {
                EditorGUI.DrawRect(available, new Color(0.065f, 0.065f, 0.08f));
                GUI.DrawTexture(frame, cameraImage, ScaleMode.StretchToFill, false);
                DrawCaptionGuides(frame);
            }
            finally { Handles.EndGUI(); }
        }

        private void DrawCaptionGuides(Rect frame)
        {
            if (!TryCaptionLine(equipment, frame, out float equipmentY) ||
                !TryCaptionLine(hint, frame, out float hintY)) return;
            if (Mathf.Abs(equipmentY - hintY) < 0.75f)
            {
                EditorGUI.DrawRect(new Rect(frame.xMin, equipmentY, frame.width, 1f), new Color(0.55f, 0.95f, 0.63f, 0.85f));
                return;
            }
            EditorGUI.DrawRect(new Rect(frame.xMin, equipmentY, frame.width, 1f), new Color(0.52f, 0.86f, 1f, 0.85f));
            EditorGUI.DrawRect(new Rect(frame.xMin, hintY, frame.width, 1f), new Color(1f, 0.64f, 0.83f, 0.85f));
        }

        private bool TryCaptionLine(Item item, Rect frame, out float y)
        {
            y = 0f;
            if (!item.Button.gameObject.activeSelf || item.Caption == null) return false;
            var caption = item.Caption.rectTransform;
            float top = surface.InverseTransformPoint(caption.TransformPoint(new Vector2(0f, caption.rect.yMax))).y;
            y = frame.yMax - (top - surface.rect.yMin) / surface.rect.height * frame.height;
            return y >= frame.yMin && y < frame.yMax;
        }

        private static bool HitPart(Item item, Vector3 world, out string offset)
        {
            offset = null;
            if (!item.Button.gameObject.activeSelf) return false;
            if (item.Rect.rect.Contains(item.Rect.InverseTransformPoint(world)))
                offset = "spriteOffset";
            else if (item.Caption != null && item.Caption.rectTransform.rect.Contains(item.Caption.rectTransform.InverseTransformPoint(world)))
                offset = "captionOffset";
            return offset != null;
        }

        private void FinishDrag()
        {
            if (dragged == null) return;
            if (GUIUtility.hotControl == capturedControl) GUIUtility.hotControl = 0;
            Undo.CollapseUndoOperations(undoGroup);
            dragged = null;
        }

        public void Dispose()
        {
            SceneView.duringSceneGui -= HandleDrag;
            FinishDrag();
            if (surface != null) UnityEngine.Object.DestroyImmediate(surface.gameObject);
            if (previewCamera != null) UnityEngine.Object.DestroyImmediate(previewCamera.gameObject);
            if (cameraImage != null) UnityEngine.Object.DestroyImmediate(cameraImage);
            if (hint.Cropped != null) UnityEngine.Object.DestroyImmediate(hint.Cropped);
            if (equipment.Cropped != null) UnityEngine.Object.DestroyImmediate(equipment.Cropped);
        }
    }
}
