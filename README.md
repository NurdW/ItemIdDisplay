# Item ID Display

An [SPT](https://spt-foundry.com) (Single Player Tarkov) **4.1.x** client mod that shows an
item's **TemplateId** — the "item id" you see in databases, commands, and mod configs —
inside the Tarkov inspect window, on its own line right under the item-type text in the
top-left, with a small **copy icon** beside it.

```
PP-19-01 Vityaz 30-round magazine
Weapon parts & mods > Gear mods > Magazines
ID: 599860ac86f77436b225ed1a   ⧉
```

Clicking the icon copies just the id (no `ID: ` prefix) to your clipboard; the icon flashes
green to confirm.

Works for **vanilla and modded items** alike — every item carries a `TemplateId`, so nothing
special is needed for mod-added items.

## How it works

It's a small C# BepInEx plugin (SPT 4.x client mods are C#, not the old JavaScript style).
It uses a Harmony *postfix* on `EFT.UI.InfoWindow.Show(...)` — the method that opens the
inspect window — and adds a small row (id text + copy button) under the item-type label.
The row is built at runtime by cloning the game's own type label, so it matches the game
font and moves with the window. The copy fires on pointer-down and calls `eventData.Use()`
so the window's drag handler can't swallow the click. No game files are edited; it loads as
a normal mod.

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

Spacing constants live at the top of `InfoWindowShowPatch.cs`: `RowIndent`, `RowDrop`,
`ButtonGap`. If a future SPT/EFT update redesigns the inspect window, these may need a nudge.

## Known limitation

If you *examine* an unexamined item while the window is already open, the row stays put;
reopening the window always lays it out fresh.

## License

GPL-3.0-or-later. See [LICENSE](LICENSE).
