using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace AtLightsEnd
{
    [CreateAssetMenu(menuName = "At Lights End/Dialogue/Conversation", fileName = "New Conversation")]
    public sealed class DialogueAsset : ScriptableObject
    {
        public bool hintDialog;
        [Tooltip("Each entry is saved as a separate note after the last line.")]
        public string[] hintNotes = Array.Empty<string>();
        [SerializeField, HideInInspector, FormerlySerializedAs("hintText")] private string legacyHintText;

        internal bool RecordHints()
        {
            if (!hintDialog) return false;
            bool added = PlayerSession.RecordHint(legacyHintText);
            foreach (string hint in hintNotes ?? Array.Empty<string>())
                added |= PlayerSession.RecordHint(hint);
            return added;
        }

        [Serializable] public sealed class PortraitLayout
        {
            public Rect twoPersonLeft, twoPersonRight, threePersonLeft, threePersonMiddle, threePersonRight;
            public float twoPersonLeftScale = 1, twoPersonRightScale = 1;
            public float threePersonLeftScale = 1, threePersonMiddleScale = 1, threePersonRightScale = 1;
            public Rect Frame(Speaker side, bool three) => side == Speaker.Middle ? threePersonMiddle :
                side == Speaker.Left ? (three ? threePersonLeft : twoPersonLeft) : (three ? threePersonRight : twoPersonRight);
            public float Scale(Speaker side, bool three) => side == Speaker.Middle ? threePersonMiddleScale :
                side == Speaker.Left ? (three ? threePersonLeftScale : twoPersonLeftScale) : (three ? threePersonRightScale : twoPersonRightScale);
        }
        [HideInInspector] public bool hasPortraitLayout;
        [HideInInspector] public PortraitLayout portraitLayout = new PortraitLayout();
        public DialogueCharacter leftCharacter;
        public DialogueCharacter rightCharacter;
        public DialogueCharacter middleCharacter;
        public bool narrator;
        [Tooltip("Main-character thoughts: blue bubble, room stays visible, no character close-ups.")]
        public bool playerThoughts;
        // Keep existing serialized Left=0 and Right=1 assignments intact.
        public enum Speaker { Left = 0, Right = 1, Middle = 2 }
        public enum LineKind { Default, PlayerThought, Narrator }
        [Serializable] public sealed class Line
        {
            public Speaker speaker;
            public LineKind kind;
            [TextArea(3, 10)] public string text;
            [Tooltip("Event at line start, e.g. cat-shadow or Screenshake 2 length=3 (levels 1–5, seconds).")]
            public string videoEventId;
            [Range(100, 400), Tooltip("100 = no new zoom. Select the target in Dialogue View.")]
            public float zoomPercent = 100;
            [HideInInspector] public Vector2 zoomCenter = new Vector2(.5f, .5f);
        }
        [Serializable]
        public sealed class Writing
        {
            [InspectorName("Typewriter Enabled")] public bool enabled = true;
            [InspectorName("Animations & Markup")]
            [Tooltip("Aus zeigt den Text im Standardtempo ohne Inline-Befehle, inklusive Pause, Wait und Event.")]
            public bool animationsEnabled = true;
            [Range(1, 120)] public float charactersPerSecond = 35;
            [Range(0, 2)] public float sentencePause = .22f;
            [Range(0, 1)] public float commaPause = .09f;
            [Range(0, 12)] public float animationStrength = 3;
            [Range(.1f, 4)] public float animationSpeed = 1;
            public AudioClip typingSound;
        }
        public Writing typewriter = new Writing();
        public Line[] lines = new Line[0];
        public DialogueCharacter CharacterFor(Speaker side) => side == Speaker.Left ? leftCharacter :
            side == Speaker.Right ? rightCharacter : middleCharacter;
        public bool IsNarrator(Line line) => line.kind == LineKind.Narrator || (line.kind == LineKind.Default && narrator);
        public bool IsThought(Line line) => line.kind == LineKind.PlayerThought ||
            (line.kind == LineKind.Default && !narrator && playerThoughts);
        public bool IsValid => lines != null && lines.Length > 0 &&
            Array.TrueForAll(lines, l => l != null &&
                (IsNarrator(l) || IsThought(l) || CharacterFor(l.speaker) != null));
    }
}
