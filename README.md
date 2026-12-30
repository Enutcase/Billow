# Billow

Volumetric smoke, explosions, dust and water splashes for Kerbal Space Program (**KSP Retooled 1.13**).

![A rocket crashes near the Space Center](images/crash.webp)

**[Download Billow-1.3.1.zip](https://github.com/Enutcase/Billow/releases/download/v1.3.1/Billow-1.3.1.zip)** · [What is new](https://github.com/Enutcase/Billow/releases/tag/v1.3.1)

## Before you install

| You need | Notes |
|---|---|
| **KSP 1.13.0 "Retooled"** | It will **not** work on stock KSP 1.12.5: this build uses parts of Unity that 1.12.5 does not have. |
| **Windows, Direct3D 11** | The normal way KSP starts on Windows. Do not use `-force-d3d12`, `-force-glcore` or `-force-vulkan`. |
| **[Harmony 2](https://github.com/KSPModdingLibs/HarmonyKSP/releases)** | You may already have it: look for `GameData/000_Harmony`. |

## Install

1. Close KSP.
2. If `GameData/000_Harmony` is missing, install [Harmony 2](https://github.com/KSPModdingLibs/HarmonyKSP/releases) first.
3. Download `Billow-1.3.1.zip` with the link above. (The green **Code** button also works; the mod is in its `GameData` folder.)
4. Open the zip and copy its `GameData` folder into your KSP folder, the one with `KSP_x64.exe`. Say yes to merging.
5. Check that this file exists: `GameData/Billow/Plugins/Billow.dll`. If you see `GameData/GameData` or `GameData/Billow/Billow`, it went one folder too deep.
6. Start KSP and launch something. Engine smoke should appear straight away.

**Update:** close KSP and copy the new folder over the old one. Your settings are kept.
**Remove:** delete `GameData/Billow`. No other mod's files are changed.

## Recommended mods

Billow works without these, but some effects need them:

| Mod | What it adds to Billow |
|---|---|
| [Volumetric Explosion FX](https://github.com/warnix91/Volumetric-Explosion-FX) | **Needed for Billow's explosions.** Without it you see the stock ones. |
| [Firefly](https://github.com/M1rageDev/Firefly/releases/latest) | **Needed for the re-entry trails.** |
| [Volumetric Ground FX](https://github.com/warnix91/Volumetric-Ground-FX/releases) | More ground colours by planet, and its surface marks. |
| [Raymarched Plume Trails](https://github.com/deltaspacesystems-ksp/raymarched-plume-trails) | Not needed. If you have it, Billow takes over its engine smoke while switched on. Without it, Billow hides the stock engine smoke itself. |

Where two mods draw the same thing, Billow hides the other one's version. Switch a part of Billow off and the other mod draws it again.
Install the version of each mod that works with your copy of KSP. Billow was developed in a heavily modded game with all four, plus Deferred, Scatterer and volumetric clouds. It has not been tried in a game with only Harmony.

## What it does

- **Engine smoke** that depends on the fuel and the air pressure, leaves each nozzle by itself, drifts with the wind and mixes with other smoke it meets
- **Booster flames** that turn from white to orange to smoke
- **Space jellyfish**: near space the exhaust opens into a glowing bell, kilometres wide, best seen from the ground shortly after sunset. High smoke turns red, orange, blue and white on the way up
- **Launch pad cloud** that follows the ground and the flame trench
- **Explosions** tuned to footage of 40 real rocket failures. Fire, soot and smoke follow the fuel on board, the air pressure and the speed of the craft
- **Burning wreckage**: torn-off tanks leak burning fuel and trail smoke
- **Dust** from landings, wheels and wrecks, in the colour of the ground. It bends round rocks, and without air it races out as a flat sheet
- **Water**: spray, crown and foam where craft hit the sea, and no smoke under water
- **Re-entry trails** coloured by the metal that burns
- **Light and shadow**: fire lights the ground and nearby smoke, smoke casts shadows on the ground and on the rocket
- **Late sound**: far explosions are heard later, at the speed of sound

| | |
|---|---|
| ![Space jellyfish](images/jellyfish.jpg) Space jellyfish at dusk, 60 km away | ![Tumbling stage](images/jellyfish-tumbling.jpg) A stage that tumbles while it burns |
| ![Dusk colours](images/dusk-colours.jpg) A big booster at dusk: the colours of the light on the way up | ![Duna, Eve, Laythe and Jool](images/jellyfish-worlds.jpg) At Duna, Eve, Laythe and Jool |
| ![Exhaust through smoke](images/thrust.jpg) Exhaust blows through the smoke of an explosion | ![Launch on Eve](images/eve.jpg) Launch on Eve |
| ![Solid boosters](images/boosters.jpg) Solid boosters | ![Booster separation](images/separation.jpg) Booster separation: the trails join into one column |
| ![Booster separation at night](images/night-separation.jpg) The same at night | ![Fireball](images/fireball.jpg) 30 tonnes of fuel |
| ![Launch](images/launch.jpg) Launch ([video](videos/launch.mp4)) | ![Explosion](images/crash.jpg) Crash on land ([video](videos/crash-on-land.mp4)) |
| ![Explosion at night](images/night.jpg) The same crash at night ([video](videos/crash-at-night.mp4)) | ![Smoke after the explosion](images/column.jpg) Smoke and dust, 6 seconds later |
| ![Fast crash at sea](images/splash.jpg) Fast crash at sea ([video](videos/crash-at-sea.mp4)) | ![Explosion in the air](images/air.jpg) Explosion at 7 km and 350 m/s ([video](videos/explosion-in-the-air.mp4)) |
| ![Re-entry](images/plasma.jpg) Re-entry (the purple glow is Firefly) | ![Explosion during re-entry](images/reentry.jpg) Explosion during re-entry ([video](videos/reentry-explosion.mp4), [from the ground](videos/reentry-explosion-from-the-ground.mp4)) |
| ![Landing on Duna](images/dust.jpg) Landing on Duna | ![Landing on the Mun](images/mun.jpg) Landing on the Mun, without air |
| ![Wheel dust](images/wheels.jpg) Dust from each tyre | |

The first three rows: 1.2.2, some from test builds made just before it; the next two rows and the landings: 1.2.1, both at the standard picture quality of 150. The rest: 1.2.0 at 200 (wheel dust: 1.1.2). The sky, clouds and plants come from other mods. Clips are filmed at a fixed 30 fps, not in real time.

## Settings

- **Menu:** the Billow button in the game's mod list (right side in flight, bottom row at the Space Center). The **Fuels** page switches the trail of each fuel on or off.
- **Alt + F9** in flight turns Billow on and off. You can choose another key under Advanced settings, Behaviour.
- **Performance mode** (page Look): softer smoke, higher frame rates; Advanced settings, Performance, chooses what it leaves alone. **Keep all smoke** (same page): far less smoke is left out in big crashes, for strong graphics cards. Both are off by default.
- **Looks:** `GameData/Billow/SmokeRules.cfg` (smoke) and `GameData/Billow/Ground.cfg` (dust). After editing `SmokeRules.cfg`, press "Reload rules" in the menu.

### Advanced settings

The last switch on the page **Look** opens the tab **Advanced**: over 200 settings in 15 sections, from the size of explosions to the colour of the dust on each planet.

- **Search** finds a setting by name. Click a number to type one; it may go further than the slider.
- **A dot** marks what you changed. Click it to go back to standard. **Undo** takes back the last change.
- **Hold to compare** shows the standard look for as long as you hold it. Settings marked "New smoke only" show no difference on smoke that is already there.
- **Presets** keep your settings under a name. **Copy** puts them on the clipboard as text, so you can share a look; **Paste** reads such a text.
- **Use standard** on the page Look switches all changes off without deleting them. Hiding the tab does not: changed settings keep working.
- Two settings change the flight, not only the look: "Push of the jet" and "Chance that they blow up". They only touch loose wreckage and say so in the menu.
- Settings marked "High: slower" cost frame rate.

Only what you change is saved, in `GameData/Billow/PluginData/Advanced.cfg`. Delete that file to start afresh.

## Performance

Measured on a laptop with an RTX 3050 (4 GB), Ryzen 7 7435HS and 16 GB RAM, at 1920x1080 with many visual mods:

Launch, measured with an earlier version:

| Scene | Without Billow's smoke | With Billow |
|---|---|---|
| Launch, pad in view | 41.6 ms (24 fps) | 50.0 ms (20 fps) |
| Same launch with the other smoke mods instead | about 59.5 ms (17 fps) | 50.1 ms (20 fps) |

Looking along a long smoke trail costs the most. If it is slow, lower **Picture quality** in the menu to 80 to 100, then turn on **Performance mode**, then turn off **Smoke shadows**. A big explosion is the heaviest moment: 50 to 75 ms a frame on this laptop with 1.2.0, with single frames of up to 140 ms.

## If something is wrong

| You see | Try |
|---|---|
| Nothing at all | Check step 5, that Harmony is there, and that you run KSP Retooled 1.13 on Direct3D 11. |
| No Billow explosions | Install Volumetric Explosion FX. |
| No re-entry trail | Install Firefly. |
| Something else | Search `KSP.log` for `[Billow]`. "ready" means it started. "not linked" names an optional mod that is missing or has changed. |

**Slow, or it looks wrong?** Open the **Report** page of the menu, press "Record 30 seconds" while it happens and add the saved file to your issue. It holds your settings (also the advanced ones you changed), graphics card, frame times and mod folder names; nothing is sent by itself.

When you [open an issue](https://github.com/Enutcase/Billow/issues), add those log lines, your KSP version and your mod list. `KSP.log` can hold your Windows user name; remove it first.

Tried on Kerbin, the Mun, Duna, Eve, Laythe and above Jool. Not tested: Linux, macOS, very large craft, other planets.

See [what changed in each version](CHANGELOG.md).

## Licence and credits

MIT, see [LICENSE](LICENSE). The source is in [Source](Source).
The shader file uses a file container from Volumetric Ground FX by Warnix (MIT). Details: [CREDITS](GameData/Billow/CREDITS.md).
