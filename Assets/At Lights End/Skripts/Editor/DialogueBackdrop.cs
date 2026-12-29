using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AtLightsEnd.Editor
{
    // Keep only sprite assets and placement data when reading another scene.
    internal sealed class DialogueBackdrop
    {
        private readonly List<(Sprite sprite, Rect rect, Vector2 flip, Color tint, float depth, int order)> layers = new();
        private float aspect, padding;
        public string Name { get; private set; }
        public bool Found => layers.Count > 0;

        public DialogueBackdrop(Scene scene, DialogueAsset asset)
        {
            if (!scene.IsValid() || !scene.isLoaded || Read(scene, asset)) return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var context in root.GetComponentsInChildren<GameSceneContext>(true))
            {
                using var data = new SerializedObject(context);
                string path = data.FindProperty(context.IsNight ? "dayScenePath" : "nightScenePath").stringValue;
                if (path == scene.path || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) return;
                Scene other = SceneManager.GetSceneByPath(path);
                if (other.isLoaded) { Read(other, asset); return; }
                other = EditorSceneManager.OpenPreviewScene(path);
                try { Read(other, asset); }
                finally { EditorSceneManager.ClosePreviewScene(other); }
                return;
            }
        }

        private bool Read(Scene scene, DialogueAsset asset)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var nav in root.GetComponentsInChildren<RoomNavigationController>(true))
            {
                using var data = new SerializedObject(nav);
                foreach (string field in new[] { "rooms", "openingRooms", "dayTwoRooms", "dayThreeRooms" })
                {
                    var rooms = data.FindProperty(field);
                    for (int i = 0; i < rooms.arraySize; i++)
                    {
                        var entry = rooms.GetArrayElementAtIndex(i);
                        var room = entry.FindPropertyRelative("root").objectReferenceValue as GameObject;
                        var bg = entry.FindPropertyRelative("background").objectReferenceValue as SpriteRenderer;
                        if (!room || !bg || !bg.sprite) continue;
                        if (entry.FindPropertyRelative("firstVisitDialogue").objectReferenceValue != asset &&
                            !System.Array.Exists(room.GetComponentsInChildren<DialogueActor>(true), a => a.conversation == asset))
                            continue;
                        Name = room.name.Trim();
                        padding = Mathf.Max(1f, data.FindProperty("framingPadding").floatValue);
                        var bounds = bg.bounds;
                        aspect = bounds.size.x / bounds.size.y;
                        foreach (var sr in room.GetComponentsInChildren<SpriteRenderer>(true))
                        {
                            if (!sr.enabled || !sr.sprite || sr.GetComponentInParent<DialogueActor>(true)) continue;
                            var t = sr.transform;
                            while (t != room.transform && t.gameObject.activeSelf) t = t.parent;
                            if (t != room.transform) continue;
                            var b = sr.bounds;
                            var rect = new Rect((b.min.x - bounds.min.x) / bounds.size.x, (bounds.max.y - b.max.y) / bounds.size.y,
                                b.size.x / bounds.size.x, b.size.y / bounds.size.y);
                            var flip = new Vector2(sr.flipX ^ (sr.transform.TransformVector(Vector3.right).x < 0) ? -1 : 1,
                                sr.flipY ^ (sr.transform.TransformVector(Vector3.up).y < 0) ? -1 : 1);
                            layers.Add((sr.sprite, rect, flip, sr.color, b.center.z, sr.sortingOrder));
                        }
                        layers.Sort((a,b) => a.order != b.order ? a.order.CompareTo(b.order) : b.depth.CompareTo(a.depth));
                        return Found;
                    }
                }
            }
            return false;
        }

        public Vector2 Frame(float ratio) => Found
            ? new Vector2(Mathf.Min(1, aspect / ratio), Mathf.Min(1, ratio / aspect)) / padding
            : Vector2.one;

        public void Draw(VisualElement parent, float ratio, bool dim)
        {
            Vector2 frame = Frame(ratio);
            foreach (var layer in layers)
            {
                var art = new Image { sprite = layer.sprite, scaleMode = ScaleMode.StretchToFill };
                art.tintColor = dim ? layer.tint * new Color(.56f, .56f, .56f, 1) : layer.tint;
                art.style.position = Position.Absolute;
                art.style.scale = new Scale(new Vector3(layer.flip.x, layer.flip.y, 1));
                art.style.left = Length.Percent(50 + (layer.rect.x - .5f) * frame.x * 100);
                art.style.top = Length.Percent(50 + (layer.rect.y - .5f) * frame.y * 100);
                art.style.width = Length.Percent(layer.rect.width * frame.x * 100);
                art.style.height = Length.Percent(layer.rect.height * frame.y * 100);
                parent.Add(art);
            }
        }
    }
}
