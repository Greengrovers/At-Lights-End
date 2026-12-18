using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AtLightsEnd.Editor
{
    // A private scene keeps the preview out of the user's hierarchy and undo history.
    internal sealed class DialogueWriterPreview : VisualElement
    {
        private readonly Image image = new Image { scaleMode = ScaleMode.ScaleToFit };
        private readonly Label status = new Label();
        private readonly Button pause, next;
        private DialogueAsset asset;
        private SerializedObject data;
        private int index;
        private float aspect;
        private TMP_FontAsset font;
        private Color paper;
        private Scene scene;
        private Camera camera;
        private TextMeshProUGUI label;
        private RenderTexture texture;
        private DialogueWriter writer;
        private bool paused;
        private double last;
        private string eventId;
        public System.Action NextLine;
        public System.Action TextChanged;

        public DialogueWriterPreview()
        {
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.Add(new Button(Play) { text = "▶ Abspielen" });
            pause = new Button(() => { paused = !paused; last = EditorApplication.timeSinceStartup; Refresh(); });
            next = new Button(Advance) { text = "Weiter" };
            buttons.Add(pause);
            buttons.Add(next);
            buttons.Add(new Button(Stop) { text = "Stopp" });
            Add(buttons);
            image.style.height = 100;
            image.style.display = DisplayStyle.None;
            Add(image);
            status.style.whiteSpace = WhiteSpace.Normal;
            Add(status);
            Add(new IMGUIContainer(Edit));
            var help = new Foldout { text = "Befehle im Dialogtext", value = false };
            help.Add(new HelpBox(DialogueWriter.Help + "\nDie Vorschau zeigt Events nur an und bleibt stumm.", HelpBoxMessageType.None));
            Add(help);
            RegisterCallback<DetachFromPanelEvent>(_ => Stop());
            Stop();
        }

        public void SelectLine(DialogueAsset selected, int line, float ratio, TMP_FontAsset selectedFont, Color color)
        {
            if (selected == asset && line == index && ratio == aspect && font == selectedFont && paper == color) return;
            Stop();
            asset = selected;
            index = line;
            aspect = ratio;
            font = selectedFont;
            paper = color;
            data?.Dispose();
            data = asset ? new SerializedObject(asset) : null;
            MarkDirtyRepaint();
        }

        private bool Valid => asset && asset.lines != null && index >= 0 && index < asset.lines.Length && asset.lines[index] != null;

        private void Edit()
        {
            if (!Valid) return;
            data.Update();
            EditorGUILayout.PropertyField(data.FindProperty("typewriter"), new GUIContent("Typewriter für diesen Dialog"), true);
            var line = data.FindProperty("lines").GetArrayElementAtIndex(index);
            EditorGUILayout.PropertyField(line.FindPropertyRelative("text"), new GUIContent("Text der Zeile " + (index + 1)));
            if (data.ApplyModifiedProperties())
            {
                restart?.Pause();
                restart = schedule.Execute(() =>
                {
                    TextChanged?.Invoke();
                    if (writer != null) Play();
                }).StartingIn(150);
            }
        }

        private IVisualElementScheduledItem restart;

        private void Advance()
        {
            if (writer == null) return;
            last = EditorApplication.timeSinceStartup;
            if (writer.Advance()) Refresh();
            else if (index + 1 < asset.lines.Length)
            {
                NextLine?.Invoke();
                Play();
            }
        }

        public void Play()
        {
            Stop();
            if (!Valid) return;
            var line = asset.lines[index];
            bool thought = asset.IsThought(line);
            float scale = Mathf.Sqrt(aspect / (16f / 9f));
            float width = 1920 * scale * DialogueView.PaperBounds.width * (thought ? .885f : .89f);
            float height = 1080 / scale * DialogueView.PaperBounds.height * (thought ? .67f : .63f);
            scene = EditorSceneManager.NewPreviewScene();
            var cameraObject = EditorUtility.CreateGameObjectWithHideFlags("Text preview", HideFlags.HideAndDontSave, typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.scene = scene;
            camera.transform.position = Vector3.back * 10;
            camera.orthographic = true;
            camera.orthographicSize = height * .5f + 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = paper;
            texture = new RenderTexture(Mathf.CeilToInt(width + 20), Mathf.CeilToInt(height + 20), 24);
            texture.hideFlags = HideFlags.HideAndDontSave;
            camera.targetTexture = texture;

            var canvas = EditorUtility.CreateGameObjectWithHideFlags("Paper", HideFlags.HideAndDontSave, typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvas, scene);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var text = EditorUtility.CreateGameObjectWithHideFlags("Line", HideFlags.HideAndDontSave, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(text, scene);
            text.transform.SetParent(canvas.transform, false);
            label = text.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.font = font ? font : TMP_Settings.defaultFontAsset;
            label.fontSize = thought ? 29 : 30;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.overflowMode = TextOverflowModes.Page;
            label.color = thought ? new Color(.39f, .20f, .55f) : new Color(.20f, .15f, .14f);
            image.image = texture;
            image.style.display = DisplayStyle.Flex;
            image.style.backgroundColor = paper;
            writer = new DialogueWriter(label, asset.typewriter, line.text, "Spielername", id => eventId = id, true);
            last = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.playModeStateChanged += ModeChanged;
            writer.Tick(0);
            Refresh();
        }

        private void ModeChanged(PlayModeStateChange change) => Stop();

        private void Step()
        {
            if (!Valid || !camera || panel == null) { Stop(); return; }
            double now = EditorApplication.timeSinceStartup;
            if (paused || now - last < 1d / 30 || ((writer.Complete || writer.Waiting) && !writer.Animated)) return;
            writer.Tick((float)(now - last));
            last = now;
            Refresh();
        }

        private void Refresh()
        {
            if (writer == null) return;
            label.ForceMeshUpdate();
            camera.Render();
            image.MarkDirtyRepaint();
            pause.SetEnabled(true);
            pause.text = paused ? "Fortsetzen" : "Pause";
            next.SetEnabled(!writer.Complete || writer.Page < writer.Pages || writer.Fading || index + 1 < asset.lines.Length);
            string state = paused ? "Pause" : writer.Waiting ? "Wartet auf Weiter" : writer.Complete ? "Fertig" : "Schreibt …";
            status.text = $"Zeile {index + 1}/{asset.lines.Length} · Seite {writer.Page}/{writer.Pages} · {state}" + (eventId == null ? "" : " · Event " + eventId);
        }

        public void Stop()
        {
            EditorApplication.update -= Step;
            AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            EditorApplication.playModeStateChanged -= ModeChanged;
            writer?.Dispose();
            writer = null;
            eventId = null;
            paused = false;
            image.image = null;
            image.style.display = DisplayStyle.None;
            if (camera) camera.targetTexture = null;
            if (texture) Object.DestroyImmediate(texture);
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            pause.SetEnabled(false);
            pause.text = "Pause";
            next.SetEnabled(false);
            status.text = "Vorschau der ausgewählten Zeile";
        }
    }
}
