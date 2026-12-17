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
        [TextArea(2, 2)] public string equipmentButton = "Ghost hunting\nEquipment";
        public string equipmentTitle = "Ghost Hunting Equipment";
        [TextArea] public string emptyInventory = "No equipment yet.\nPick up items in the room.";
        [TextArea] public string inspectInstructions = "Select an item to inspect it. Press I to return it to your bag.";
        [TextArea] public string firstPickupHelp = "Press I to put it in your bag. Drag to inspect.";
        [Tooltip("Use {itemName} to insert the name of the item.")]
        public string itemAddedMessage = "{itemName} put to bag";

        [Header("Pause Menu")]
        public string pauseTitle = "Paused";
        public string resume = "Resume";
        public string settings = "Settings";
        public string mainMenu = "Main Menu";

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
