# Item ID Display

An [SPT](https://spt-foundry.com) (Single Player Tarkov) **4.1.x** client mod that shows an
item's **TemplateId** — the "item id" you see in databases, commands, and mod configs —
inside the Tarkov inspect window, as a **tag in the bottom attribute row** (the same row
as "Cannot be listed on flea market" / "Cash balance").

```
┌──────────────────────────────────────────────┐
│ PP-19-01 Vityaz 30-round magazine            │
│ Weapon parts & mods > Gear mods > Magazines  │
│                                              │
│   [ item image ]                             │
│                                              │
│ ⚖ 1.5 kg        [durability bar]             │
│                                              │
│ [🗙 Cannot be listed on flea market] [🗐 ID: 599860ac86f77436b225ed1a] │
└──────────────────────────────────────────────┘
```

Clicking the tag copies just the id (no `ID: ` prefix) to your clipboard; the tag text
flashes green to confirm.

## Toggle key

The id tag can be switched on and off with a key — **F7 by default**. The current state is
remembered, so the mod comes back the way you left it next launch.

Both settings live in the BepInEx config (`BepInEx/config/com.slopbot.itemiddisplay.cfg`),
so they show up in the in-game **F12 settings menu** — including [Better
BepInEx](https://sp-mod.com/mod/3207/better-bepinex), where the key also appears on its
Keybinds page. You can change the key there (modifier combos like `Ctrl + F7` work), flip
the display on/off from the menu too, or set the key to `None` to disable the hotkey.
Toggling — by key or menu — updates inspect windows that are already open.

Works for **vanilla and modded items** alike — every item carries a `TemplateId`, so nothing
special is needed for mod-added items.

## How it works

It's a small C# BepInEx plugin (SPT 4.x client mods are C#, not the old JavaScript style).
The inspect window's bottom tag row is built by the game itself: `ItemSpecificationPanel.
RecreateAttributeBars()` walks `item.Attributes` and renders every "compact" attribute as
one of those boxes. The mod puts a Harmony *prefix + finalizer* on that method and injects
a temporary fake attribute (`"ID: …"`) while it runs — so the game lays the tag out itself,
in its own style, and the attribute list stays clean afterwards. A postfix on
`CompactCharacteristicPanel.Show` makes the tag clickable (click = copy), and a prefix on
`StaticIcons.GetAttributeIcon` gives it a small copy icon drawn at runtime. A postfix on
`InfoWindow.Show` just remembers open windows so toggling refreshes them live. No game
files are edited; it loads as a normal mod.

## Want to see *which mod* added an item?

An item doesn't carry "which mod added me" data — that has to be recorded server-side.
Pair this mod with **[ModSource](https://github.com/hjal-dev/Mod-Source)**, which tracks
provenance on the server and shows the source mod in the inspect window and tooltips. They
coexist (different patch targets).

## Install

Copy `ItemIdDisplay.dll` into:

```
<game>/BepInEx/plugins/ItemIdDisplay/ItemIdDisplay.dll
```

## Build

Requires the .NET SDK. Point the build at your game folder, then build:

```bash
# either set the env var...
SPT_GAME_DIR="/path/to/SPT/game" dotnet build -c Release
# ...or pass it directly
dotnet build -c Release -p:GameDir="/path/to/SPT/game"
```

Output: `bin/Release/netstandard2.1/ItemIdDisplay.dll`

The default game path is set in `ItemIdDisplay.csproj` (`<GameDir>`); override it with
`SPT_GAME_DIR` or `-p:GameDir=` as above.

## Uninstall

Delete the `ItemIdDisplay` folder from `BepInEx/plugins`. Nothing else was touched.

## Tuning

The fake attribute id and tag name live at the top of `InfoWindowShowPatch.cs`
(`IdTag.AttributeId`, `IdTag.AttributeName`). The id tag is appended after the game's own
tags in the row; if a future SPT/EFT update changes the compact row, that's where to nudge.

## Known limitation

The id tag only appears in **inspect windows** (right-click → Inspect), not in handbook or
trader item views — those reuse the same panel, and the mod deliberately skips them.

## License

GPL-3.0-or-later. See [LICENSE](LICENSE).
