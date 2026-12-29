using System;
using System.Collections.Generic;
using UnityEngine;

namespace AtLightsEnd
{
    /// <summary>Shows a room hint, then outlines one remaining item.</summary>
    public sealed class HintController : MonoBehaviour
    {
        [Serializable]
        public sealed class Hint
        {
            public GameObject roomRoot;
            [Tooltip("Optional target. Leave empty to select an uncollected pickup in this room.")]
            public InspectableObject target;
            [Tooltip("Leave empty to use Default Message.")]
            [TextArea] public string message;
        }

        [SerializeField, TextArea] private string defaultMessage = "Der Pflanztopf soll in der Nähe des Globus sein, hat Mia gesagt.";
        [SerializeField] private Hint[] hints = new Hint[0];
        [SerializeField] private MenuText menuText;
        [SerializeField] private RoomNavigationController navigation;
        [SerializeField] private ObjectInspectionController inspection;
        [SerializeField] private UnityEngine.UI.Button hintButton;
        [Tooltip("Optional button artwork. Unity uses the button's current background when this field is empty.")]
        [SerializeField] private Sprite revealButtonSprite;
        [SerializeField] private SpriteRenderer revealButtonArt;
        [SerializeField] private HudButtonLayout hintButtonLayout = new HudButtonLayout(160f);
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private TMPro.TMP_Text dialogueText;
        [SerializeField] private HintOutline outline;
        [SerializeField, Min(0.1f)] private float outlineDuration = 6f;
        private readonly List<InventoryPickup> roomPickups = new List<InventoryPickup>();
        private GameObject currentRoom;
        private Hint currentHint;
        private InspectableObject textShownFor;
        private Sprite revealHudSprite;
        private bool revealLayoutApplied;
        private bool revealWasVisible;
        private float hideOutlineAt;
        public bool IsDialogueVisible => dialoguePanel != null && dialoguePanel.activeSelf;
        public bool IsOutlineVisible => outline != null && outline.Target != null;

        private void OnEnable()
        {
            if (hintButton != null)
            {
                if (!PlayerSession.IsNight)
                {
                    Sprite art = GetRevealSprite();
                    if (art != null) PlayerSession.RevealButtonSprite = art;
                    hintButton.gameObject.SetActive(false);
                }
                else
                {
                    if (!revealLayoutApplied)
                    {
                        Sprite art = revealButtonSprite != null ? revealButtonSprite : PlayerSession.RevealButtonSprite;
                        if (art == null) art = GetRevealSprite();
                        revealHudSprite = SessionUI.CreateHudSprite(art);
                        SessionUI.ApplySpriteButton(hintButton, revealHudSprite != null ? revealHudSprite : art, hintButtonLayout, rightAligned: true);
                        var caption = hintButton.GetComponentInChildren<TMPro.TMP_Text>(true);
                        if (caption != null)
                        {
                            if (menuText != null) caption.text = menuText.hint;
                            caption.raycastTarget = true;
                        }
                        revealLayoutApplied = true;
                    }
                    hintButton.onClick.AddListener(GameAudio.PlayClick);
                    hintButton.onClick.AddListener(RequestHint);
                }
            }
            if (closeButton != null)
            {
                if (menuText != null && closeButton.GetComponentInChildren<TMPro.TMP_Text>(true) is TMPro.TMP_Text caption)
                    caption.text = menuText.closeHint;
                closeButton.onClick.AddListener(GameAudio.PlayClick);
                closeButton.onClick.AddListener(CloseDialogue);
            }
        }

        private Sprite GetRevealSprite()
        {
            if (revealButtonSprite != null) return revealButtonSprite;
            if (revealButtonArt != null && revealButtonArt.sprite != null) return revealButtonArt.sprite;
            return (hintButton.targetGraphic as UnityEngine.UI.Image)?.sprite;
        }

        internal void HideRevealForDialogue()
        {
            if (hintButton == null) return;
            revealWasVisible = hintButton.gameObject.activeSelf;
            hintButton.gameObject.SetActive(false);
            CloseDialogue();
            ClearOutline();
        }

        internal void RestoreRevealAfterDialogue()
        {
            if (hintButton != null) hintButton.gameObject.SetActive(revealWasVisible);
        }

        private InspectableObject GetAvailableTarget()
        {
            if (!PlayerSession.IsNight || PlayerSession.BlocksWorldInput || navigation == null ||
                navigation.IsTransitioning || (inspection != null && inspection.IsInspecting) ||
                hintButton == null || !hintButton.isActiveAndEnabled) return null;

            GameObject room = navigation.ActiveRoomRoot;
            if (room != currentRoom)
            {
                currentRoom = room;
                currentHint = Array.Find(hints, hint => hint != null && hint.roomRoot == room);
                textShownFor = null;
                CloseDialogue();
                ClearOutline();
                roomPickups.Clear();
                if (room != null) room.GetComponentsInChildren(true, roomPickups);
            }

            if (room == null) return null;
            var target = currentHint?.target;
            if (target != null && target.isActiveAndEnabled && target.transform.IsChildOf(room.transform))
                return target;

            foreach (InventoryPickup pickup in roomPickups)
            {
                if (pickup != null && pickup.isActiveAndEnabled && pickup.CountsForProgress && !pickup.IsCollected &&
                    pickup.TryGetComponent(out InspectableObject inspectable) && inspectable.isActiveAndEnabled)
                    return inspectable;
            }
            return null;
        }

        private void Update()
        {
            if (hintButton != null && PlayerSession.IsNight && navigation != null && navigation.IsOpening)
                hintButton.gameObject.SetActive(!PlayerSession.IsLoading);
            if (hintButton != null && navigation != null && navigation.IsEndScreen)
                hintButton.gameObject.SetActive(false);
            InspectableObject target = GetAvailableTarget();
            if (hintButton != null) hintButton.interactable = target != null;
            if (target == null || target != textShownFor) CloseDialogue();
            if (IsOutlineVisible && (outline.Target != target || Time.unscaledTime >= hideOutlineAt)) ClearOutline();
        }

        public void RequestHint()
        {
            InspectableObject target = GetAvailableTarget();
            if (target == null) return;
            if (textShownFor != target)
            {
                textShownFor = target;
                string message = currentHint?.message;
                dialogueText.text = PlayerSession.ResolveText(string.IsNullOrWhiteSpace(message) ? defaultMessage : message);
                dialoguePanel.SetActive(true);
                ClearOutline();
            }
            else
            {
                CloseDialogue();
                outline.SetTarget(target);
                hideOutlineAt = Time.unscaledTime + outlineDuration;
            }
        }

        public void CloseDialogue()
        {
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
        }

        private void ClearOutline()
        {
            if (outline != null) outline.SetTarget(null);
        }

        private void OnDisable()
        {
            if (hintButton != null)
            {
                hintButton.onClick.RemoveListener(GameAudio.PlayClick);
                hintButton.onClick.RemoveListener(RequestHint);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(GameAudio.PlayClick);
                closeButton.onClick.RemoveListener(CloseDialogue);
            }
            CloseDialogue();
            ClearOutline();
        }

        private void OnDestroy()
        {
            if (revealHudSprite != null) Destroy(revealHudSprite);
        }
    }
}
