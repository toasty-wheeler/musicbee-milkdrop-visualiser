# MusicBee Milkdrop Visualiser 3.9

A [MusicBee](https://getmusicbee.com/) plugin that adds two visualiser engines to MusicBee:

- **MilkDrop 3**: your installed [MilkDrop3](https://github.com/milkdrop2077/MilkDrop3) runs inside MusicBee's tabs and windows, with a preset browser.
- **Retro Visualizer**: built-in visualisers in the style of classic media players. 10 visualisers with 56 presets, including **Night Drive**, a 3D car drifting down a neon highway to the music, **Kelp Run**, a fish weaving through a seaweed forest, and **Canyon Run**, a futuristic jet racing through canyons, tunnels and a sea battle.

Both can run in a MusicBee tab, a docked panel, a "Now Playing" window, or full screen on the monitors you choose.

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
| ![Night Drive - crossroads in the city](docs/screenshots/night-drive-city.jpg) | ![Night Drive - coast road](docs/screenshots/night-drive-coast.jpg) |
| *Night Drive – crossroads in the city* | *Night Drive – coast road* |
| ![Kelp Run - Kelp Forest](docs/screenshots/kelp-run.jpg) | ![Canyon Run - Golden hour](docs/screenshots/canyon-run.jpg) |
| *Kelp Run – Kelp Forest* | *Canyon Run – Golden hour* |
| ![Canyon Run - under a walker with the XFA-36A](docs/screenshots/canyon-run-walker.jpg) | ![Canyon Run - glass tunnel on the sea floor](docs/screenshots/canyon-run-underwater.jpg) |
| *Canyon Run – between the legs of a walker (Teal haze)* | *Canyon Run – the leaking glass tunnel* |
| ![Canyon Run - warships and mines](docs/screenshots/canyon-run-sea.jpg) | ![Canyon Run - faces in the cliff](docs/screenshots/canyon-run-faces.jpg) |
| *Canyon Run – through the warships and the minefield* | *Canyon Run – the singing cliff faces* |

## Features
- **MusicBee tabs:** under **Services** in the left navigator, click **MilkDrop 3** or **Retro Visualizer**. To keep one as a tab, right-click it and choose **Open in New Tab**.
- **Hover buttons:** move the mouse to the top-right corner of a visualiser and two buttons appear, **Presets** and **Full screen**. They fade out again when the mouse leaves.
- **Full screen** covers the monitors you choose: hover over the **Full screen** button to pick them. When you leave full screen, MilkDrop goes back into its tab without restarting.
- **MilkDrop preset browser:**
  - A searchable list of all your presets. Click one or use the arrow keys, and it shows straight away.
  - Previous, Next, Random and Back buttons.
  - **Randomise every N seconds**.
- **Keyboard:** click the visualiser, then use **→/↓** for the next preset and **←/↑** for the previous one.
- **MilkDrop's own auto-switching is off.** Presets change only when you change them or when Randomise is on.
- **Frame rate follows your monitors:** visualisers run at the refresh rate of the monitor they're on (60, 120, 144 Hz…).
- **Night Drive:** a PS1-style 3D scene. A low-poly supercar drifts endlessly down a curving highway while the city, road edges and sky pulse with the music; louder music means harder drifts, and when the music kicks in the turbo fires flames out of the diffuser. Each tunnel, lit by colour-changing lamps that strobe across the car, leads to a random area: the neon city, a vaporwave landscape of wireframe hills and palm trees, or a coast road between a cliff and the sea with the sun reflecting off the water. In the city, two rival cars sometimes race ahead of you, and each turbo boost overtakes one of them. The city has crossroads, flyovers, long rail and road bridges, and small trucks that flash their high beams at you. The vaporwave desert has hills that move with the bass, statues, pyramids, dune buggies, a neon motel and, rarely, a giant sandworm. The coast has rolling surf, a lighthouse, sailboats, gulls, dolphins and the odd whale. Also swing-wing fighters that fly in formation, break away and sometimes send one down to show off over the road, blimps showing the song's elapsed time, shooting stars, road signs showing the playing artist and song, and a PS1-style spinning CD with the album art. It has a chunky pixelated look by default; right-click and open **Pixelated look (Night Drive)** to change the pixel size or turn it off, as in the screenshots above.
- **Kelp Run:** a fish seen over its shoulder, weaving through a dense seaweed forest that works as the equaliser: bass on the left, treble on the right. It follows the beat, notes and energy of the song, picks a side where the path splits, and barrel-rolls through holes in walls of kelp. 4 presets.
- **Canyon Run:** a futuristic jet on an endless course. First a canyon that makes it work: up over timber railway trestles with steam trains on them, down under low bridges, through windows in the rock, under the legs of a walker that is shot down across the river, along a ledge behind a great waterfall and out through the water, which leaves drops on the lens, past monorails that run into the cliffs, and through tight turns it drifts around, one of which uncovers four faces grown into the cliff, with glowing eyes and mouths that sing along with the vocals. It flies on its side through a crack narrower than its wings, dives under a rock tower as it topples onto a natural arch and brings it down, slips under a viaduct as it collapses, passes between the carriages of a train pouring off a broken bridge, weaves between the legs of a walker wading up the river, dives through the hole in a dam as it bursts, and races an armoured steam train into a double-track tunnel, dodging another one coming the other way. Up on the rim, huge grimy walkers on six or eight legs, some standing right across the canyon, trade lasers and railgun fire on the beat with an enemy you never see. Then a tunnel with revolver doors that never stop turning, pushed on by the beat, with one empty chamber the jet corkscrews into, barricades that wall off half the tube in a spiral it barrel-rolls around, forks whose doors slam shut until one is left, a giant fan, a glass stretch along the sea floor, with a swarm of jellyfish pulsing to the beat, submarines shaped like sea creatures and sinking ships outside and a waterfall pouring in where the glass has cracked, and blast doors at the way out that it only just slips through on its side. Then just above open water, ploughing a wake, between futuristic warships firing railgun broadsides and the burning wrecks of others, while destroyers chase it with tracer fire and flak that it dodges, through a minefield that goes off on the beat, between the hulls of a giant, smoking catamaran carrier, under the Nautilus as it leaps out of the sea, and into the next canyon. The tunnel's ribs are equalisers. Each of the 5 presets has its own jet, light and colours; the XFA-36A in the last one works its canards, flaps, wing tips and engine petals as it flies. The afterburners fire on the beat, and without music the jet slows to a cruise.
- **Now Playing window** (**View → Milkdrop Visualiser - Now Playing**): album art, title, artist, album and a progress bar over the visualiser. Press **N** to show or hide the card.
- **Robust MilkDrop hosting:** MilkDrop runs as its own process. A crash or a stuck shader can't take MusicBee down, and a hung MilkDrop is closed automatically.

## Install
1. Download `MusicBee-Milkdrop-Visualiser-3.10.0-Setup.exe` from the [latest release](../../releases/latest) and run it.
2. It installs the plugin into `%APPDATA%\MusicBee\Plugins`, with **MilkDrop 3.37 bundled** in a `MilkDrop3` folder next to it, so there's nothing else to download. For a portable or Program Files copy of MusicBee, pick its `Plugins` folder on the folder page. If MusicBee is open, the installer offers to close it.
3. Start MusicBee and enable **MusicBee Milkdrop Visualiser 3.9** under **Preferences → Plugins**, if it isn't enabled already.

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
- Canyon Run jets, all [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), modified as described in [assets/jets/CREDITS.txt](assets/jets/CREDITS.txt): ["Fighter jet"](https://sketchfab.com/3d-models/fighter-jet-36d5b9c904ee4eea9a55ab0eccf7dee8) by Kai Xiang, ["GD55_JohnnyChen_MOD2"](https://sketchfab.com/3d-models/gd55-johnnychen-mod2-59e6222e35ec4a11a02b211ec3da824c) by xplusn, ["Futuristic Jet Plane"](https://sketchfab.com/3d-models/futuristic-jet-plane-e74ee75e1aaf42deac16fe11aa4933e5) by Yash Dushettiwar, ["Sci Fi Jet Fighter Plane"](https://sketchfab.com/3d-models/sci-fi-jet-fighter-plane-2956c1941f8a46b49b2b63f9737a7f99) by Matrix Rex.

## License
MIT, see [LICENSE](LICENSE). This covers this plugin's own code only; `assets/car/suzuka.glb` and the models in `assets/jets` are CC BY 4.0, as credited above.
