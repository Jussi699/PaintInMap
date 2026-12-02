# Paint in Map

A mod for **The Long Dark** that lets you draw directly on the in-game map, similar to MS Paint. Sketch routes, shade zones with a translucent marker, place rotatable icons (including your own custom PNG/JPG stamps), and add editable text labels without fast-forwarding in-game time.

By default (**Realistic** mode), **Pen / Stamps / Text** require at least one piece of **Charcoal** in your inventory, and **Marker** / **colored Pen inks** require a non-ruined **Spray Paint Can** (neither item is consumed). Every requirement can be switched individually to **Simplified** in Mod Settings for unrestricted drawing.

---

## Features

- **Freehand Pen & Colored Inks** — draw crisp charcoal lines directly over the map (adjustable size `1`–`15`), plus 4 additional colored inks (red, orange, green, blue) unlocked with a Spray Paint Can or via Simplified settings.
- **Translucent Marker (Highlighter)** — shade routes, danger zones, or looted areas with 5 semi-transparent marker colors (adjustable diameter `12`–`120`) without obscuring underlying map details.
- **Stamp Palette (3x3 Grid) & Rotation** — click any icon, rotate it to any angle (`R` / `Shift+R` or `Shift`/`Alt` + scroll wheel), and click on the map to place it (adjustable size `10`–`64`). Includes vanilla map icons extracted from the game atlas, **38 built-in presets**, and support for custom user stamps.
- **Custom Stamps (`Mods/PaintInMap_Stamps/`)** — drop your own `.png`, `.jpg`, or `.jpeg` icons into `Mods/PaintInMap_Stamps/`;
> **Note:** large images are automatically scaled down to a `128px` max dimension and reloaded when opening the map..
- **Editable Text Labels** — click the map with **Text** selected to place labels (up to `80` characters, size `2`–`80`), click existing labels to edit or delete them, and drag labels with Left Mouse Button to reposition them.
- **Paint-style Eraser** — erases freehand pen strokes, marker shading, individual pixels of placed stamps, and overlapping text labels (adjustable size `1`–`50`).
- **Pan & Zoom Aware** — drawings, stamps, and text label pan and scale seamlessly with the region map and stay visible outside drawing mode. While drawing, you can also pan (`Right-click`, `Middle-click`, or `Space + Left-click` drag) and zoom (`Scroll Wheel`) directly.
- **No Time Skip** — unlike vanilla charcoal surveying, drawing does not pass or accelerate game time.
- **Undo, Confirmation & Persistence** — supports `Ctrl+Z` / `Undo` (up to `20` steps across canvas, marker, stamps, and text labels), and automatic per-save-slot / per-region storage in `Mods/PaintInMap_Drawings/`.

---

## Requirements

- [MelonLoader](https://github.com/LavaGang/MelonLoader/releases/latest) (`v0.6.1` or newer; tested on `v0.7.3`)
- [ModSettings](https://github.com/zeobviouslyfakeacc/ModSettings/releases/latest) (`ModSettings.dll` in your `Mods` folder)

> **Windows 11 note:** If the MelonLoader console does not appear when launching the game, rename `version.dll` in your game directory to `winhttp.dll`.

---

## Installation

1. Install **MelonLoader** into your *The Long Dark* directory and launch the game once.
2. Download `ModSettings.dll` and place it into `TheLongDark/Mods/`.
3. Download [PaintInMap.dll](https://github.com/Jussi699/PaintInMap/releases/latest) from the Releases page on GitHub and place it into `TheLongDark/Mods/`.
4. Launch the game once — the mod will create `Mods/PaintInMap_Drawings/` (saved drawings) and `Mods/PaintInMap_Stamps/` (custom stamp icons).

---

## How to Use

1. In **Realistic** mode, keep **Charcoal** in your inventory for Pen/Stamps/Text (and a non-ruined **Spray Paint Can** for Marker or colored Pen inks).
2. Open the map (`M`). A compact status bar in the bottom-left corner shows your current hotkey and tool availability (`Charcoal: OK`, `Marker: OK`, `Free Draw`, or `No Charcoal`).
3. Press your configured hotkey (default: **`P`**) or click **`Draw`** on the bottom-left status bar to toggle drawing mode.
4. Use the toolbar on the left side of the screen:
   - **Size Slider & Swatches** — adjust size for the active tool above the tool buttons, and pick colors when **Pen** or **Marker** is selected.
   - **Pen** — hold Left Mouse Button on the map to draw freehand lines.
   - **Marker** — hold Left Mouse Button to shade areas with the translucent highlighter.
   - **Eraser** — hold Left Mouse Button to erase pen lines, marker strokes, parts of stamps, or text labels.
   - **Text** — click an empty spot on the map to create a label (`Enter` to save, `Esc` to cancel, `Ctrl+V` to paste, `-`/`+` to resize). Click an existing label to edit or `Del` to remove it, or drag it with Left Mouse Button to move it.
   - **3x3 Stamp Grid** — use `<` and `>` to flip pages, click an icon to select it, then click on the map to place it. Rotate the stamp with the `R` button on the panel, `R` / `Shift+R` (`±45°`), or `Shift`/`Alt + Scroll Wheel` (`±15°`).
   - **Undo / Clear** — `Ctrl+Z` or `Undo` reverts the last action; `Clear` turns into `Sure?` for 3 seconds to prevent accidental wipes.
5. **Pan & Zoom in Drawing Mode** — drag with **Right Mouse Button**, **Middle Mouse Button**, or **Space + Left Mouse Button** to pan the map; use the **Scroll Wheel** to zoom toward the cursor.
6. Press the hotkey again or click **`Done`** to exit drawing mode and save changes.

---

## Custom Stamps

Place any `.png`, `.jpg`, or `.jpeg` image file into `TheLongDark/Mods/PaintInMap_Stamps/`:

- File names (without extension) become stamp names shown on hover in the 3x3 palette.
- Images larger than `128px` are scaled down proportionally while preserving aspect ratio.
- The folder is checked each time you open the map, so newly added or updated icons appear immediately.
- Already placed custom stamps remain embedded in your region save file even if the source image is later removed.

---

## Settings

Configured under **Options -> Mod Settings -> Paint in Map**:

| Section | Setting | Description | Default |
|---|---|---|---|
| Gameplay | Charcoal Requirement | `Realistic` requires charcoal for Pen/Stamps/Text; `Simplified` allows drawing without charcoal | `Realistic` |
| Gameplay | Marker Requirement | `Realistic` requires a non-ruined spray paint can for Marker; `Simplified` allows free use | `Realistic` |
| Gameplay | Pen Color Requirement | `Realistic` requires a spray paint can for colored Pen inks (Charcoal remains free); `Simplified` unlocks all colors | `Realistic` |
| Hotkey | Toggle Drawing Key | Main key to toggle drawing mode while the map is open | `P` |
| Hotkey | Modifier Key | Optional second key for a key combination (set to `None` for a single key) | `None` |
| Brush | Default Brush Size | Default freehand pen thickness (`1`–`15`) | `2` |
| Eraser | Default Eraser Size | Default eraser diameter (`1`–`50`) | `8` |
| Stamps | Default Stamp Size | Default stamp icon size (`10`–`64`) | `20` |
| Text | Default Text Size | Default text label font size (`2`–`80`) | `16` |
| Highlighter | Default Marker Size | Default highlighter marker diameter (`12`–`120`) | `36` |

---

## Building from Source

Requires the **.NET 6.0+ SDK** (tested with .NET SDK 10/11 targeting `net6.0`).

```powershell
dotnet restore VisualStudio/PaintInMap.csproj
dotnet build VisualStudio/PaintInMap.csproj -c Release
```

The compiled `PaintInMap.dll` will be output to `VisualStudio/bin/Release/net6.0/PaintInMap.dll`. If `<TheLongDarkPath>` in [VisualStudio/PaintInMap.csproj](VisualStudio/PaintInMap.csproj) points to an existing `Mods` folder, the build will also copy the DLL there automatically.

### Project Structure

- `VisualStudio/PaintInMap.cs` — MelonMod entry point and lifecycle hooks
- `VisualStudio/Settings/` — ModSettings definitions and live size syncing
- `VisualStudio/Patches/` — Harmony patches for `Panel_Map` and input blocking
- `VisualStudio/Drawing/` — Drawing canvas, `DrawingManager` (`partial` modules for input, strokes/undo, stamps, text labels, map camera, inventory/overlays), stamp presets, vanilla icon extraction, and custom stamp loading
- `VisualStudio/UI/` — IMGUI toolbar, color swatches, status badge, and inline text editor popup
- `VisualStudio/Data/` — JSON/Base64 PNG save persistence (`PaintInMap_Drawings/`)

---

## Credits & License

- Built on [Arkhorse/TLD-Mod-Template](https://github.com/Arkhorse/TLD-Mod-Template)
- Licensed under the **GNU General Public License v3.0** — see [LICENSE](LICENSE) for details.
