using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AtLightsEnd
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InspectableObject), typeof(MeshFilter))]
    public sealed class PhoneInspection : MonoBehaviour
    {
        [Serializable]
        private struct Message
        {
            public string sender;
            public string text;
            public Message(string sender, string text) { this.sender = sender; this.text = text; }
        }

        [SerializeField] private Message[] messages =
        {
            new Message("Steve", "Test."),
            new Message("Danica", "Test."),
            new Message("Bradley", "Test.")
        };
        [SerializeField] private Sprite[] photos = Array.Empty<Sprite>();
        [SerializeField, Tooltip("Use the opposite side if the phone model faces positive Z.")]
        private bool screenOnPositiveZ = true;

        private const int VisibleMessages = 3;
        private static readonly Color Screen = new Color32(233, 209, 216, 255);
        private static readonly Color Accent = SessionUI.NoticeInk;
        private static readonly Color Card = new Color32(249, 232, 237, 255);

        private GameObject interfaceRoot;
        private GameObject tutorial;
        private GameObject panel;
        private GameObject chat;
        private GameObject gallery;
        private Button messagesTab, photosTab, up, down;
        private Image photo;
        private TMP_Text counter;
        private readonly TMP_Text[] names = new TMP_Text[VisibleMessages];
        private readonly TMP_Text[] bodies = new TMP_Text[VisibleMessages];
        private bool showingPhotos;
        private int firstMessage, photoIndex;

        private void Awake()
        {
            Mesh mesh = GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null) return;
            Bounds bounds = mesh.bounds;
            var screen = CreateCanvas("Phone Model Screen", transform, RenderMode.WorldSpace, 1);
            screen.gameObject.layer = gameObject.layer;
            screen.sizeDelta = new Vector2(360, 640);
            // The white rim is at local Z 0.0000903. The lens protrudes beyond it.
            const float rimFromCenter = 0.4403f;
            float front = screenOnPositiveZ ? 1f : -1f;
            screen.localPosition = bounds.center + Vector3.forward * (front * bounds.size.z * rimFromCenter);
            screen.localRotation = screenOnPositiveZ ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            screen.localScale = new Vector3(bounds.size.x * 0.888f / 360, bounds.size.y * 0.938f / 640, 1f);
            var display = Image("Display", screen, Vector2.zero, Vector2.one, Screen).transform;
            Text("Title", display, "Messages", .07f, .84f, .93f, .97f, 35, Accent);
            var previews = Rect("Inbox Preview", display, .065f, .06f, .935f, .81f);
            for (int i = 0; i < Mathf.Min(messages.Length, VisibleMessages); i++)
            {
                MessageCard(previews, i, out var sender, out var body);
                sender.text = messages[i].sender;
                body.text = messages[i].text;
            }
        }

        internal void BeginInspection()
        {
            if (interfaceRoot == null) BuildInterface();
            interfaceRoot.SetActive(true);
            panel.SetActive(false);
            tutorial.SetActive(true);
        }

        internal void EndInspection()
        {
            if (interfaceRoot != null) interfaceRoot.SetActive(false);
        }

        internal bool HandleInput()
        {
            if (!isActiveAndEnabled || interfaceRoot == null) return false;
            bool canUse = !PlayerSession.BlocksWorldInput;
            if (interfaceRoot.activeSelf != canUse) interfaceRoot.SetActive(canUse);
            if (!canUse) return false;

            ReadKeys(out bool toggle, out bool previous, out bool next);
            if (toggle)
            {
                TogglePanel();
                return true;
            }
            if (!panel.activeSelf) return false;
            if (previous != next) Scroll(previous ? -1 : 1);
            return true;
        }

        private void TogglePanel()
        {
            bool open = !panel.activeSelf;
            panel.SetActive(open);
            tutorial.SetActive(!open);
            if (open) Refresh();
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ShowTab(bool galleryTab)
        {
            showingPhotos = galleryTab;
            Refresh();
        }

        private void Scroll(int direction)
        {
            if (showingPhotos) photoIndex = Mathf.Clamp(photoIndex + direction, 0, Mathf.Max(0, photos.Length - 1));
            else firstMessage = Mathf.Clamp(firstMessage + direction, 0, Mathf.Max(0, messages.Length - VisibleMessages));
            Refresh();
        }

        private static void StyleTab(Button tab, bool active)
        {
            tab.targetGraphic.color = active ? Accent : Card;
            var label = tab.GetComponentInChildren<TMP_Text>(true);
            label.color = active ? Screen : Accent;
            label.outlineColor = Color.black;
            label.outlineWidth = active ? .12f : 0f;
        }

        private void Refresh()
        {
            chat.SetActive(!showingPhotos);
            gallery.SetActive(showingPhotos);
            StyleTab(messagesTab, !showingPhotos);
            StyleTab(photosTab, showingPhotos);
            for (int i = 0; i < VisibleMessages; i++)
            {
                int index = firstMessage + i;
                var row = names[i].transform.parent.gameObject;
                row.SetActive(index < messages.Length);
                if (index >= messages.Length) continue;
                names[i].text = messages[index].sender;
                bodies[i].text = messages[index].text;
            }
            Sprite current = photos.Length > 0 ? photos[photoIndex] : null;
            photo.sprite = current;
            photo.enabled = current != null;
            counter.text = showingPhotos
                ? (current == null ? "No photos" : $"{photoIndex + 1} / {photos.Length}")
                : $"{messages.Length} messages";
            up.interactable = showingPhotos ? photoIndex > 0 : firstMessage > 0;
            down.interactable = showingPhotos ? photoIndex + 1 < photos.Length : firstMessage + VisibleMessages < messages.Length;
        }

        private void BuildInterface()
        {
            var root = CreateCanvas("Phone Inspection UI", null, RenderMode.ScreenSpaceOverlay, 550);
            interfaceRoot = root.gameObject;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            var tip = MakeButton("Phone Tutorial", root, "Press P to use the phone", .36f, .17f, .64f, .224f, SessionUI.NoticePaper, TogglePanel);
            tutorial = tip.gameObject;
            var shade = Image("Phone Backdrop", root, Vector2.zero, Vector2.one, new Color32(8, 10, 18, 192));
            shade.raycastTarget = true;
            panel = shade.gameObject;

            var holder = Rect("Device Frame", shade.transform, .18f, .06f, .82f, .94f);
            var phone = Image("Phone", holder, Vector2.zero, Vector2.one, Screen);
            var fit = phone.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = .65f;
            var display = phone.transform;
            var title = Text("Device Title", display, "Phone", .07f, .89f, .69f, .97f, 43, Accent);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            MakeButton("Close Phone", display, "Close", .71f, .90f, .93f, .955f, Card, TogglePanel);
            messagesTab = MakeButton("Messages", display, "Messages", .07f, .79f, .48f, .875f, Accent, () => ShowTab(false));
            photosTab = MakeButton("Photos", display, "Photos", .52f, .79f, .93f, .875f, Card, () => ShowTab(true));
            chat = Rect("Chats", display, .07f, .20f, .93f, .76f).gameObject;
            gallery = Rect("Gallery", display, .07f, .20f, .93f, .76f).gameObject;
            photo = Image("Photo", gallery.transform, Vector2.zero, Vector2.one, Color.white);
            photo.preserveAspect = true;
            for (int i = 0; i < VisibleMessages; i++)
                MessageCard(chat.transform, i, out names[i], out bodies[i]);
            up = MakeButton("Previous", display, "Up", .07f, .108f, .30f, .179f, Card, () => Scroll(-1));
            down = MakeButton("Next", display, "Down", .70f, .108f, .93f, .179f, Card, () => Scroll(1));
            counter = Text("Position", display, "", .31f, .108f, .69f, .179f, 25, Accent);
            Text("Controls", display, "Up / Down to scroll    ·    P to close", .07f, .026f, .93f, .085f, 24, Accent);
            Refresh();
        }

        private static void MessageCard(Transform parent, int index, out TMP_Text sender, out TMP_Text body)
        {
            float top = 1f - index * .325f;
            var row = Image("Message " + (index + 1), parent, new Vector2(0, top - .29f), new Vector2(1, top), Card).transform;
            sender = Text("Sender", row, "", .055f, .52f, .945f, .94f, 30, Accent);
            sender.alignment = TextAlignmentOptions.MidlineLeft;
            sender.fontStyle = FontStyles.Bold;
            body = Text("Message Text", row, "", .055f, .06f, .945f, .57f, 31, Accent);
            body.alignment = TextAlignmentOptions.MidlineLeft;
        }

        private static RectTransform CreateCanvas(string name, Transform parent, RenderMode mode, int order)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            canvas.renderMode = mode;
            canvas.sortingOrder = order;
            return (RectTransform)canvas.transform;
        }

        private static RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Image(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var image = Rect(name, parent, min.x, min.y, max.x, max.y).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(string name, Transform parent, string value,
            float left, float bottom, float right, float top, float fontSize, Color color)
        {
            var text = Rect(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * .55f;
            text.fontSizeMax = fontSize;
            text.color = color;
            text.text = value;
            text.richText = false;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static Button MakeButton(string name, Transform parent, string label,
            float left, float bottom, float right, float top, Color color, Action action)
        {
            var image = Image(name, parent, new Vector2(left, bottom), new Vector2(right, top), color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(GameAudio.PlayClick);
            button.onClick.AddListener(() => action());
            Text("Label", image.transform, label, .06f, .08f, .94f, .92f, 30, Accent);
            return button;
        }

        private static void ReadKeys(out bool toggle, out bool previous, out bool next)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            toggle = keyboard != null && keyboard.pKey.wasPressedThisFrame;
            previous = keyboard != null && keyboard.upArrowKey.wasPressedThisFrame;
            next = keyboard != null && keyboard.downArrowKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.P);
            previous = Input.GetKeyDown(KeyCode.UpArrow);
            next = Input.GetKeyDown(KeyCode.DownArrow);
#else
            toggle = previous = next = false;
#endif
        }

        private void OnDisable() => EndInspection();

        private void OnDestroy()
        {
            if (interfaceRoot != null) Destroy(interfaceRoot);
        }
    }
}
