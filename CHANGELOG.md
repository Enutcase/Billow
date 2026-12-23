# Changelog

## 1.2.0 (2026-12-23)

| 1.1.2 | 1.2.0 |
|---|---|
| ![Crash on land, 1.1.2](images/changelog/1.2.0-land-before.jpg) | ![Crash on land, 1.2.0](images/changelog/1.2.0-land-after.jpg) |
| ![Crash at sea, 1.1.2](images/changelog/1.2.0-sea-before.jpg) | ![Crash at sea, 1.2.0](images/changelog/1.2.0-sea-after.jpg) |

Same rocket and crash site, two seconds after impact; the clouds and the side of the camera differ. Video, old and new side by side: [crash on land](videos/changelog/1.2.0-land-old-and-new.mp4)

**Added**
- Burning wreckage: torn-off tanks leak burning fuel, with thrust that depends on what was in them. Works with tanks from other mods.
- Smoke is moved a little by shockwaves and by craft and parts that pass through it, and carries some of the speed of what made it.
- Fire lights the ground, plants and nearby smoke. The shaded side of smoke gets light from the sky.
- Explosions in the air use the same live smoke as those on the ground.

**Changed**
- Explosions, fire and smoke are rebuilt from footage of 40 real rocket failures: rounder lobes that shade each other, fire in the folds, soot that closes in patches.
- Each fuel has its own look: hydrogen white vapour, methane pale flame and thin grey, kerosene black, storable fuel rust brown, solid fuel white with burning chunks.
- An explosion starts as several uneven bursts and spreads in under a second, instead of growing as a smooth ball.
- The shockwave in the air is much weaker; the ring of dust it raises on the ground is stronger and runs out past the fire.
- Trails of debris fit the size and shape of the piece.
- Trails thrown out by an explosion start inside its smoke, arc over and fall, then are left behind to fade.
- A fast craft that explodes leaves a blast that races on along its path and lays smoke that stays where it was made.
- Explosions get weaker with air pressure, down to a faint wisp at the edge of the atmosphere.
- Water splashes forward when a fast craft hits the sea.
- Heat haze appears only behind a craft.

**Fixed**
- Crashes no longer stop the game for a third of a second or more, on land and in water.
- Water spray costs about a third of the frame time it did.
- Flying fast through smoke costs less.
- Smoke seen from very far away no longer turns spotty or thin.
- Two craft that touch no longer make every effect twice.
- Explosions more than 10 km away are drawn.
- Old smoke no longer pulses, breaks into spots or shows faint lines.
- Debris trails fade out instead of vanishing with the piece, and are no longer cut off beside the camera.
- Plants at the edge of smoke are no longer black.

## 1.1.2 (2026-12-23)

**Added**
- Look page: "Smoke gone (atm)" sets the air pressure at which engine smoke is gone. Set it to "never" for the old behaviour.

**Changed**
- Anything that touches the ground and moves raises dust where it touches. A long part that is dragged raises it along its whole length.
- Wheel dust starts just behind the tyre.
- The menu page "What it draws" is now called "Toggles".

**Fixed**
- Wheel dust comes from each tyre. With landing gear from some mods it was one trail in the middle of all wheels on the ground, and with stock gear it could start up to a metre beside the tyre.
- Engine smoke no longer stays up to the edge of space. It fades from 0.03 atm and is gone at 0.003 atm, on Kerbin about 19 and 31 km.

## 1.1.1 (2026-12-23)

**Fixed**
- The stock engine smoke no longer shows through Billow's trails. Switch a fuel's trail off and its stock smoke comes back.
- The re-entry glow no longer appears in almost empty air. On Kerbin it now fades in at about 62 km.
- Shadows of smoke trails are soft and unbroken, instead of sharp and in segments.
- Smoke in front of a low sun is no longer almost black.
- Old smoke drifts with the wind instead of changing shape in place, and an old launch pad cloud thins into haze instead of breaking into shreds.
- The repeating pattern along the smoke of a fast climb is much weaker.
- Smoke trails no longer jump now and then, for example when a new ground cloud starts.
- The light of the engines no longer stops at a sharp line where the trail meets the launch cloud. It now runs on through the smoke and lights the cloud around it.
- Smoke and dust stay near the ground. Only really hot smoke rises; launch clouds roll out over the grass, landing dust stays low, and explosions keep a skirt of dust at their foot.
- Thin smoke no longer casts a dark, solid shadow. Shadows now match the smoke you see.

## 1.1.0 (2026-12-23)

**Added**
- Report page: "Record 30 seconds" saves a file to send when something is slow or looks wrong. Nothing is sent by itself.
- Fuels page: switch the engine trail of each fuel on or off.

**Changed**
- The picture quality slider now works: higher is sharper, lower is faster. 150 looks the same as 1.0.0.
- The heat shimmer around re-entering craft moves about twice as fast.
- Dust on Kerbin's green land is brown earth instead of pale sand. Beaches, deserts and ice keep their colours. `Ground.cfg` can now give higher ground its own colour (`colourAbove`).
- The source moved from the mod folder to `Source` in the repository. The download holds only the mod.

**Fixed**
- Smoke and volumetric clouds are drawn in the right order.

## 1.0.0 (2026-12-23)

- First release: volumetric engine smoke, explosions, ground dust and re-entry trails.
