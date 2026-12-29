using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AtLightsEnd.Editor
{
    internal sealed class DialogueZoomControls : VisualElement
    {
        private readonly VisualElement preview, selection;
        private readonly Slider percent;
        private readonly Button pick;
        private readonly Label caption;
        private readonly DialogueZoom zoom = new DialogueZoom();
        private DialogueAsset asset;
        private int index;
        private Vector2 frame, start, shake;
        private VisualElement room;
        private bool picking, dragging;
        private double last;
        private int pointer;
        public System.Action StopPlayback;
        public System.Func<bool> Paused;

        public DialogueZoomControls(VisualElement preview)
        {
            this.preview = preview;
            caption = new Label();
            Add(caption);
            percent = new Slider("Zoom (%)", 100, 400) { showInputField = true };
            percent.RegisterValueChangedCallback(e =>
            {
                if (!Valid) return;
                StopPlayback?.Invoke();
                Pick(false);
                Save(Line.zoomCenter, Mathf.Clamp(e.newValue, 100, 400));
                Aim(true);
            });
            Add(percent);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            pick = new Button(() => { StopPlayback?.Invoke(); Pick(!picking); }) { text = "Bereich wählen" };
            row.Add(pick);
            row.Add(new Button(() => { Pick(false); Aim(true); }) { text = "Zoom testen" });
            row.Add(new Button(() => { Pick(false); Aim(false); }) { text = "Reset (Vorschau)" });
            Add(row);
            Add(new HelpBox("Bereich im Bild aufziehen, dann Zoom anpassen. 100 % entfernt den Zoom dieser Zeile. [zoom] startet ihn im Satz, [reset] fährt zurück.", HelpBoxMessageType.None));
            selection = new VisualElement { pickingMode = PickingMode.Ignore };
            selection.style.position = Position.Absolute;
            selection.style.backgroundColor = new Color(.3f, .8f, 1, .18f);
            selection.style.borderLeftColor = selection.style.borderRightColor = selection.style.borderTopColor = selection.style.borderBottomColor = Color.cyan;
            selection.style.borderLeftWidth = selection.style.borderRightWidth = selection.style.borderTopWidth = selection.style.borderBottomWidth = 2;
            preview.RegisterCallback<PointerDownEvent>(Down, TrickleDown.TrickleDown);
            preview.RegisterCallback<PointerMoveEvent>(Move);
            preview.RegisterCallback<PointerUpEvent>(Up);
            preview.RegisterCallback<PointerCaptureOutEvent>(_ => { dragging = false; selection.RemoveFromHierarchy(); });
            RegisterCallback<DetachFromPanelEvent>(_ => EditorApplication.update -= Tick);
        }

        private bool Valid => asset && index >= 0 && index < asset.lines.Length;
        private DialogueAsset.Line Line => asset.lines[index];

        public void Bind(DialogueAsset dialog, int line, VisualElement layer, Vector2 size, string name)
        {
            if (dialog != asset || index != line || frame != size) Pick(false);
            asset = dialog;
            index = line;
            room = layer;
            frame = size;
            caption.text = name == null ? "Kein Raum zugeordnet · Testraster" : "Raum · " + name;
            SetEnabled(Valid);
            percent.SetValueWithoutNotify(Valid ? Mathf.Max(100, Line.zoomPercent) : 100);
            Apply();
        }

        private void Save(Vector2 point, float value)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(value)) return;
            Undo.RecordObject(asset, "Dialogzoom anpassen");
            Line.zoomCenter = point;
            Line.zoomPercent = value;
            percent.SetValueWithoutNotify(value);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        private void Pick(bool active)
        {
            picking = active;
            if (dragging) preview.ReleasePointer(pointer);
            dragging = false;
            selection.RemoveFromHierarchy();
            pick.text = active ? "Auswahl abbrechen" : "Bereich wählen";
            foreach (var child in preview.Children())
                if (child != room) child.style.visibility = active ? Visibility.Hidden : Visibility.Visible;
            if (active) Aim(false);
        }

        private Vector2 Point(Vector2 mouse)
        {
            var local = preview.WorldToLocal(mouse);
            return new Vector2(Mathf.Clamp01(local.x / preview.contentRect.width), Mathf.Clamp01(local.y / preview.contentRect.height));
        }

        private void Down(PointerDownEvent e)
        {
            if (!picking || !Valid || e.button != 0 || !(preview.contentRect.width > 0 && preview.contentRect.height > 0)) return;
            dragging = true;
            pointer = e.pointerId;
            preview.CapturePointer(pointer);
            start = Point(e.position);
            preview.Add(selection);
            Draw(start);
            e.StopPropagation();
        }

        private void Draw(Vector2 end)
        {
            var min = Vector2.Min(start, end);
            var max = Vector2.Max(start, end);
            selection.style.left = Length.Percent(min.x * 100);
            selection.style.top = Length.Percent(min.y * 100);
            selection.style.width = Length.Percent((max.x - min.x) * 100);
            selection.style.height = Length.Percent((max.y - min.y) * 100);
        }

        private void Move(PointerMoveEvent e)
        {
            if (dragging && pointer == e.pointerId) Draw(Point(e.position));
        }

        private void Up(PointerUpEvent e)
        {
            if (!dragging || pointer != e.pointerId) return;
            var end = Point(e.position);
            var center = (start + end - Vector2.one) * .5f;
            var focus = new Vector2(Mathf.Clamp01(.5f + center.x / frame.x), Mathf.Clamp01(.5f + center.y / frame.y));
            var span = Mathf.Max(Mathf.Abs(end.x - start.x), Mathf.Abs(end.y - start.y));
            float value = span < .02f ? (Line.zoomPercent > 100 ? Line.zoomPercent : 175) : Mathf.Clamp(Mathf.Round(100 / span), 100, 400);
            Pick(false);
            Save(focus, value);
            Aim(true);
        }

        public void Shake(Vector2 offset) { shake = offset; Apply(); }

        public void Aim(bool active)
        {
            if (active && Valid && Line.zoomPercent > 100) zoom.Aim(Line.zoomCenter, Line.zoomPercent, frame);
            else if (!active || !Valid || Line.zoomPercent <= 100) zoom.Reset();
            if (!zoom.Moving) return;
            last = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (Paused?.Invoke() != true) zoom.Tick((float)(now - last));
            last = now;
            Apply();
            if (!zoom.Moving || panel == null) EditorApplication.update -= Tick;
        }

        private void Apply()
        {
            if (room == null || !float.IsFinite(preview.contentRect.height)) return;
            Vector2 size = preview.contentRect.size;
            float scale = picking ? 1 : zoom.Scale;
            Vector2 offset = picking ? Vector2.zero : Vector2.Scale(zoom.Offset, size) + new Vector2(shake.x,-shake.y) * size.y;
            room.style.scale = new Scale(new Vector3(scale,scale,1));
            room.style.translate = new Translate(offset.x, offset.y);
        }
    }
}
