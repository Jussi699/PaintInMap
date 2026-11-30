# Paint in Map

A mod for **The Long Dark** that lets you draw directly on the in-game map, similar to MS Paint. Sketch routes, mark shelters or wildlife, and place map icons without fast-forwarding in-game time.

Drawing requires at least one piece of **Charcoal** in your inventory (charcoal is not consumed).

---

## Features

- **Freehand Charcoal Pen** — draw crisp dark charcoal lines directly over the map (adjustable size `1`–`15`).
- **Stamp Palette (3x3 Grid)** — click an icon, then click anywhere on the map to place it (adjustable size `10`–`64`). Includes vanilla map icons loaded from the game atlas along with 27 built-in presets (House, Deer, Wolf, Rabbit, Bear, Moose, Campfire, Cave, Fishing, Vehicle, Corpse, Rope, Lookout, Tree, Plant, Cache, Shelter, Vista, Danger, Arrow, Cross, Circle, Star, Triangle, Square, Question, Alert).
- **Paint-style Eraser** — erases freehand lines and individual pixels of placed stamps (adjustable size `1`–`50`).
- **Pan & Zoom Aware** — drawings move and scale with the region map and stay visible even after closing the drawing toolbar.
- **No Time Skip** — unlike vanilla charcoal surveying, drawing does not pass or accelerate game time.
- **Undo & Persistence** — supports `Ctrl+Z` / `Undo` (up to 20 steps) and saves drawings per save slot and region in `Mods/PaintInMap_Drawings/`.

---

## Requirements

- [MelonLoader](https://github.com/LavaGang/MelonLoader/releases/latest) (`v0.6.1` or newer; tested on `v0.7.3`)
- [ModSettings](https://github.com/zeobviouslyfakeacc/ModSettings/releases/latest) (`ModSettings.dll` in your `Mods` folder)

> **Windows 11 note:** If the MelonLoader console does not appear when launching the game, rename `version.dll` in your game directory to `winhttp.dll`.

---

## Installation

1. Install **MelonLoader** into your *The Long Dark* directory and launch the game once.
2. Download `ModSettings.dll` and place it into `TheLongDark/Mods/`.
3. Download `PaintInMap.dll` from the Releases page on GitHub and place it into `TheLongDark/Mods/`.

---

## How to Use

1. Make sure you have **Charcoal** in your inventory.
2. Open the map (`M`). A small status bar appears in the bottom-left corner showing your current hotkey and whether charcoal was detected.
3. Press your configured hotkey (default: **`P`**) or click **`Draw`** on the bottom-left status bar to enter drawing mode.
4. Use the toolbar on the left side of the screen:
   - **Pen** — hold Left Mouse Button on the map to draw freehand.
   - **Eraser** — hold Left Mouse Button to erase lines or parts of stamps; use the **Eraser Size** slider above the buttons to adjust its size.
   - **3x3 Icon Grid** — use `<` and `>` to flip pages, click an icon to select it, then click on the map to place it.
   - **Undo / Clear** — `Ctrl+Z` or `Undo` reverts the last action; `Clear` wipes drawings for the current map.
5. Press the hotkey again (or click **`Done`**) to exit drawing mode and return to normal map panning/zooming.

---

## Settings

Configured under **Options -> Mod Settings -> Paint in Map**:

| Setting | Description | Default |
|---|---|---|
| Toggle Drawing Key | Main key to toggle drawing mode while the map is open | `P` |
| Modifier Key | Optional second key for a key combination (set to `None` for a single key) | `None` |
| Default Brush Size | Default freehand pen thickness (`1`–`15`) | `2` |
| Default Eraser Size | Default eraser size (`1`–`50`) | `8` |
| Default Stamp Size | Default stamp icon size (`10`–`64`) | `20` |

---

## Building from Source

Requires the **.NET 6.0+ SDK** (tested with .NET SDK 10/11 targeting `net6.0`).

```powershell
dotnet restore VisualStudio/PaintInMap.csproj
dotnet build VisualStudio/PaintInMap.csproj -c Release
```

The compiled `PaintInMap.dll` will be output to `VisualStudio/bin/Release/net6.0/PaintInMap.dll`. If `<TheLongDarkPath>` in [VisualStudio/PaintInMap.csproj](VisualStudio/PaintInMap.csproj) points to an existing `Mods` folder, the build will also copy the DLL there automatically.

---

## Credits & License

- Built on [Arkhorse/TLD-Mod-Template](https://github.com/Arkhorse/TLD-Mod-Template)
- Licensed under the **GNU General Public License v3.0** — see [LICENSE](LICENSE) for details.
