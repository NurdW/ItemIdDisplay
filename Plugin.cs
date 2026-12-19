using BepInEx;
using BepInEx.Logging;

namespace ItemIdDisplay
{
    // Displays an item's TemplateId (the "item id") in the Tarkov inspect window,
    // with a copy-to-clipboard button. Works for vanilla and modded items alike,
    // since every item carries a TemplateId.
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.slopbot.itemiddisplay";
        public const string Name = "Item ID Display";
        public const string Version = "1.8.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private void Awake()
        {
            Log = Logger;
            Instance = this;

            // Put the id line + copy button under the item-type label in the inspect window.
            new InfoWindowShowPatch().Enable();

            Log.LogInfo($"{Name} v{Version} loaded.");
        }
    }
}
