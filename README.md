# MusicBee Milkdrop Visualiser 3.7

A [MusicBee](https://getmusicbee.com/) plugin that adds two visualiser engines to MusicBee:

- **MilkDrop 3**: your installed [MilkDrop3](https://github.com/milkdrop2077/MilkDrop3) runs inside MusicBee's tabs and windows, with a preset browser.
- **Retro Visualizer**: built-in visualisers in the style of classic media players. 8 visualisers with 47 presets, including **Night Drive**, a 3D car drifting down a neon highway to the music.

Both can run in a MusicBee tab, a docked panel, a "Now Playing" window, or full screen across all your monitors.

## Screenshots

### MilkDrop 3 inside MusicBee

| | |
|---|---|
| ![martin - blue haze (MilkDrop2077 remix)](docs/screenshots/milkdrop-blue-haze.jpg) | ![Altunenes - MilkDrop2077 - circuit network9](docs/screenshots/milkdrop-circuit-network.jpg) |
| *martin – blue haze (MilkDrop2077 remix)* | *Altunenes – MilkDrop2077 – circuit network9* |
| ![MilkDrop2077.023 Ultra Plasma 3b](docs/screenshots/milkdrop-ultra-plasma.jpg) | ![yufengjie - MilkDrop2077 - bumpy sphere](docs/screenshots/milkdrop-bumpy-sphere.jpg) |
| *MilkDrop2077.023 Ultra Plasma 3b* | *yufengjie – MilkDrop2077 – bumpy sphere* |
| ![MilkDrop2077 - Shader Spirale3b](docs/screenshots/milkdrop-shader-spirale.jpg) | ![XorDev - MilkDrop2077 - A Drop of Milk3](docs/screenshots/milkdrop-drop-of-milk.jpg) |
| *MilkDrop2077 – Shader Spirale3b* | *XorDev – MilkDrop2077 – A Drop of Milk3* |

The presets shown come with MilkDrop3 and were made by their named authors.

### Retro Visualizer

| | |
|---|---|
| ![Now Playing window](docs/screenshots/now-playing.jpg) | ![Classic Analyzer - Bars](docs/screenshots/retro-classic-analyzer.jpg) |
| *Now Playing window: album art, title and progress over the visualiser* | *Classic Analyzer – Bars* |
| ![Plasma Drop - Starburst](docs/screenshots/retro-plasma-starburst.jpg) | ![Kaleido Cell - Mandala](docs/screenshots/retro-kaleido-mandala.jpg) |
| *Plasma Drop – Starburst* | *Kaleido Cell – Mandala* |
| ![Alchemist - Rose](docs/screenshots/retro-alchemist-rose.jpg) | ![Star Scope - Tunnel](docs/screenshots/retro-star-tunnel.jpg) |
| *Alchemist – Rose* | *Star Scope – Tunnel* |
| ![Night Drive - Synthwave night](docs/screenshots/night-drive-synthwave.jpg) | ![Night Drive - Sunset drive](docs/screenshots/night-drive-sunset.jpg) |
| *Night Drive – Synthwave night* | *Night Drive – Sunset drive* |

## Features
- **MusicBee tabs:** under **Services** in the left navigator, click **MilkDrop 3** or **Retro Visualizer**. To keep one as a tab, right-click it and choose **Open in New Tab**.
- **Hover buttons:** move the mouse to the top-right corner of a visualiser and two buttons appear, **Presets** and **Full screen**. They fade out again when the mouse leaves.
- **Full screen** covers every monitor. When you leave full screen, MilkDrop goes back into its tab without restarting.
- **MilkDrop preset browser:**
  - A searchable list of all your presets. Click one or use the arrow keys, and it shows straight away.
  - Previous, Next, Random and Back buttons.
  - **Randomise every N seconds**.
- **Keyboard:** click the visualiser, then use **→/↓** for the next preset and **←/↑** for the previous one.
- **MilkDrop's own auto-switching is off.** Presets change only when you change them or when Randomise is on.
- **Frame rate follows your monitors:** visualisers run at the refresh rate of the monitor they're on (60, 120, 144 Hz…).
- **Night Drive:** a PS1-style 3D scene. A low-poly supercar drifts endlessly down a curving highway while the city, road edges and sky pulse with the music; louder music means harder drifts, and when the music kicks in the turbo fires flames out of the diffuser. Each tunnel, lit by colour-changing lamps that strobe across the car, leads to a random area: the neon city, a vaporwave landscape of wireframe hills and palm trees, or a coast road between a cliff and the sea with the sun reflecting off the water. Also jet fighters flying past in formation, blimps showing the song's elapsed time, shooting stars, road signs showing the playing artist and song, and a PS1-style spinning CD with the album art.
- **Now Playing window** (**View → Milkdrop Visualiser - Now Playing**): album art, title, artist, album and a progress bar over the visualiser. Press **N** to show or hide the card.
- **Robust MilkDrop hosting:** MilkDrop runs as its own process. A crash or a stuck shader can't take MusicBee down, and a hung MilkDrop is closed automatically.

## Install
1. Download `MusicBee-Milkdrop-Visualiser-3.7.2-Setup.exe` from the [latest release](../../releases/latest) and run it.
2. It installs the plugin into `%APPDATA%\MusicBee\Plugins`, with **MilkDrop 3.37 bundled** in a `MilkDrop3` folder next to it, so there's nothing else to download. For a portable or Program Files copy of MusicBee, pick its `Plugins` folder on the folder page. If MusicBee is open, the installer offers to close it.
3. Start MusicBee and enable **MusicBee Milkdrop Visualiser 3.7** under **Preferences → Plugins**, if it isn't enabled already.

**Manual install:** download `mb_MilkdropVisualiser.dll` instead, close MusicBee and copy it into the `Plugins` folder. For the MilkDrop tab, also install [MilkDrop 3](https://github.com/milkdrop2077/MilkDrop3/releases); the tab finds `MilkDrop 3.exe` on your Desktop, in Downloads or in Program Files, and otherwise asks where it is.

**Requirements:** Windows 10 or 11, MusicBee 3.x and .NET Framework 4.8. The Retro Visualizer works without MilkDrop.

## How it works
- **Retro Visualizer:**
  - It's a small software renderer, drawn on a background thread so MusicBee's interface stays responsive.
  - It listens to what your PC is playing (WASAPI loopback) and reacts only while MusicBee is playing.
  - If the loopback is silent, for example with MusicBee in WASAPI exclusive mode, it falls back to MusicBee's own spectrum data.
- **MilkDrop 3:**
  - The plugin starts MilkDrop and places its window inside MusicBee.
  - It talks to MilkDrop through the same shared-memory channel that MilkDrop's companion app MilkPanel uses. That channel isn't documented anywhere; [docs/milkdrop3-ipc.md](docs/milkdrop3-ipc.md) has what I worked out for MilkDrop 3.37.
  - There is no "load this file" command, so a preset is chosen by driving MilkDrop's own preset list. The plugin then checks MilkDrop's report of the current preset to confirm it loaded.
  - While the plugin runs MilkDrop, it temporarily writes the window and frame-rate options into MilkDrop's `settings.ini`. Your original file is put back afterwards.

## Build
```
dotnet build plugin/RetroVis.csproj -c Release    # -> plugin/bin/Release/net48/mb_MilkdropVisualiser.dll
dotnet build harness/Harness.csproj -c Release    # RetroVisPreview.exe: preview and test harness
.\installer\build.ps1 -MilkDrop "C:\path\to\MilkDrop 3.37"   # -> dist\...-Setup.exe (needs Inno Setup 6)
```
`RetroVisPreview.exe --shots DIR` renders every Retro preset to PNG. The `--milk*` options run the MilkDrop integration tests against a copy of a MilkDrop 3 install.

## Credits
- MilkDrop was created by Ryan Geiss at Nullsoft. MilkDrop 3 is by [milkdrop2077](https://github.com/milkdrop2077/MilkDrop3); its source is BSD-licensed. This plugin is not affiliated with either.
- The installer bundles the MilkDrop 3.37 release as distributed, with its `LICENSE.txt`. That licence allows personal use only: commercial and professional use of MilkDrop 3 needs a [pro licence](https://buymeacoffee.com/milkdrop2077/extras) from its author.
- The MilkDrop presets are by their respective authors and are distributed with MilkDrop 3.
- `plugin/MusicBeeInterface.cs` is the MusicBee plugin API file by Steven Mayall.
- Night Drive car: ["Hot Wheels MS-T Suzuka (Hot Wheels: Velocity X)"](https://sketchfab.com/3d-models/hot-wheels-ms-t-suzuka-hot-wheels-velocity-x-8e479690a8104322acd1774d12e72591) by maregajavier, licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The model file is unmodified and embedded in the plugin from `assets/car/suzuka.glb`; at run time the plugin straightens its wheels and animates the wheels, body lean, tail lights and turbo flames.

## License
MIT, see [LICENSE](LICENSE). This covers this plugin's own code only; the car model in `assets/car` is CC BY 4.0, as credited above.
