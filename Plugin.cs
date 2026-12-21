using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace ItemIdDisplay
{
    // Displays an item's TemplateId (the "item id") in the Tarkov inspect window,
    // as a compact attribute tag in the bottom tag row (next to the game's own tags
    // like "Cash balance"). Clicking the tag copies the id to the clipboard.
    // Works for vanilla and modded items alike, since every item carries a TemplateId.
    //
    // The display can be toggled with a configurable key (default F7). Both settings
    // are plain BepInEx config entries, so they show up in the stock F12 menu and in
    // BetterBepInEx (including its Keybinds page) without any extra integration.
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.slopbot.itemiddisplay";
        public const string Name = "Item ID Display";
        public const string Version = "1.10.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        // Key that flips IdsEnabled. KeyboardShortcut supports modifiers ("Ctrl + F7");
        // None disables the hotkey entirely.
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;

        // Whether the id tag is shown. Persisted, so the last state survives restarts.
        internal static ConfigEntry<bool> IdsEnabled;

        private void Awake()
        {
            Log = Logger;
            Instance = this;

            ToggleKey = Config.Bind(
                "General",
                "ToggleKey",
                new KeyboardShortcut(KeyCode.F7),
                new ConfigDescription(
                    "Key that shows/hides the item id tag. Supports modifiers, e.g. 'Ctrl + F7'. " +
                    "Set to None to disable the hotkey (the Enabled setting then applies as-is)."));

            IdsEnabled = Config.Bind(
                "General",
                "Enabled",
                true,
                new ConfigDescription(
                    "Whether the item id tag is shown in the inspect window. Press ToggleKey " +
                    "(default F7) to flip this; the last state is remembered between launches."));

            // React when Enabled is flipped from the F12 settings menu instead of the key.
            Config.SettingChanged += OnSettingChanged;

            // Track open inspect windows (for live refresh when toggling).
            new InfoWindowShowPatch().Enable();
            // Inject the id as a compact attribute tag into the bottom tag row.
            new AttributeBarsPatch().Enable();
            // Give the tag its copy icon.
            new AttributeIconPatch().Enable();
            // Make the tag clickable (click = copy the id).
            new CompactTagShowPatch().Enable();

            Log.LogInfo($"{Name} v{Version} loaded. Toggle key: {ToggleKey.Value.Serialize()}, display {(IdsEnabled.Value ? "ON" : "OFF")}.");
        }

        private void OnDestroy()
        {
            Config.SettingChanged -= OnSettingChanged;
        }

        private void Update()
        {
            // IsDown() fires once per key press (GetKeyDown semantics) and only when
            // exactly the configured modifier combination is held.
            if (ToggleKey.Value.IsDown())
            {
                // Assigning .Value writes the cfg file (BepInEx auto-save), which is
                // what makes the state persist to the next launch.
                IdsEnabled.Value = !IdsEnabled.Value;
                InfoWindowShowPatch.RefreshOpenWindows();
            }
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (e.ChangedSetting == IdsEnabled)
            {
                InfoWindowShowPatch.RefreshOpenWindows();
            }
        }
    }
}
