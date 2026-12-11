using UnityEngine;

namespace AtLightsEnd
{
    [CreateAssetMenu(menuName = "At Lights End/Menu Text")]
    public sealed class MenuText : ScriptableObject
    {
        [Header("Navigation")]
        public string sleep = "Sleep till nighttime";
        public string nextSchoolDay = "Next school day";
        public string hint = "Hint";

        [Header("Dialogs and Panels")]
        public string next = "Next  ›";
        public string end = "End  ›";
        public string close = "Close ×";
        public string closeHint = "×";

        [Header("Notes")]
        public string notesButton = "Notes";
        public string notesTitle = "Notes";
        [TextArea] public string emptyNotes = "No notes added yet.";

        [Header("Inventory")]
        public string equipmentButton = "Ghost Hunting Equipment";
        public string equipmentTitle = "Ghost Hunting Equipment";
        [TextArea] public string emptyInventory = "No equipment yet.\nPick up items in the room.";
        [TextArea] public string inspectInstructions = "Select an item to inspect it. Press Esc to return it to your inventory.";
        [Tooltip("Use {itemName} to insert the name of the item.")]
        public string itemAddedMessage = "{itemName} added to inventory";

        private static MenuText defaults;

        internal static MenuText Resolve(MenuText assigned)
        {
            if (assigned != null) return assigned;
            if (defaults == null)
            {
                defaults = CreateInstance<MenuText>();
                defaults.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaults;
        }
    }
}
