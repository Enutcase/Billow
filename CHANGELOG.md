# Changelog

## 1.3.1 (2026-12-30)

**New**
- Spilled fuel burns on after a crash, simulated as a fluid: a round pool when a craft comes straight down, a long streak when it comes in flat and fast. It lasts 8 to 20 seconds, by how much fuel there was. It needs oxygen in the air or oxidizer in the wreck, and only looks: it damages nothing.
- Fuels of other mods, such as RealFuels: Billow looks through all installed engines, lists the fuels it does not know with a guess for their smoke, and asks once at the Space Center. Change them in the menu, page Fuels.
- A menu page Crashes: burning fuel, dust and size of explosions, leaking tanks.
- Tanks with oxidizer, hydrogen or methane vent a little white mist on the pad, with a puff now and then. At lift-off frost and flakes of ice come off them.
- Control thrusters (RCS) blow thin, faint jets.
- Engines light with a short sooty puff, and uneven wisps of smoke come off the rim of the nozzle after cut-off. Clean fuels show little.
- Automatic quality (page Look, off by default): smoke is drawn coarser while the game is slower than you want, and finer again afterwards.
- BDArmory: missiles smoke, warheads and bombs become Billow blasts, burning and leaking aircraft leave whole trails.

**Better**
- Torn tanks: most only let out a little smoke that drifts up, some sputter, few are violent. Gas leaves far slower and pushes the piece less. They leak only where a fuel line or tank broke, and small tanks are empty sooner.
- Plumes of rockets with several engines grow out of the nozzles at ignition and follow a turn from the start. They used to appear at full length as a stiff bar.
- Explosions kick up about half as much dust, and it is darker on Kerbin.
- The first dust of an explosion on Duna has the colour of the ground. It was too pale.
- Folds of a plume move with the exhaust; the plume is whole from far away.
- Plumes of boosters and liquid engines no longer snap together, and no longer start with a straight cut at the nozzle.
- Steam over water goes by the thrust of the whole craft, however many engines it has, and the thin outer steam dries up in patches.
- Smoke of a tumbling engine spreads over the ground where it lands and stays there, and the next pass of the engine blows it away.
- Plumes of several liquid engines widen into one, without strands that end or a waist below the engines.
- Foam and mist after something hits the water reach out the way it came in, further the flatter and the faster.

**Fixed**
- Clouds and flames on a launch pad where nothing is launching: a joint reported as broken, or a part taken away, counted as a torn tank although the craft was whole (#1).
- Black streak under the horizon towards a low sun (#2), and black squares in smoke at a dark horizon.
- Engines that burn ethanol, Syntin, aniline, furfuryl, Tonka, UH25, NGNC or peroxide had no smoke (#3).
- Trees and the horizon no longer show as an outline through thick smoke in front of them, most visible at low quality.
- The flat white smoke of the game's own launch pads no longer shows next to Billow's.
- Smooth crashes no longer switch themselves off after wrecks without a root part.

The report (menu, page Report) now lists the running engines, what they burn and what Billow takes that for.

## 1.3.0 (2026-12-27)

**Engine plumes**
- Plumes of engines side by side no longer pinch to less than the width of the engines. Each keeps its own line until they have grown together.
- Exhaust of a flying craft reaches about twice as far, by the physics of a jet along the flight path.
- An engine held still makes a tall pillar instead of a ball of smoke; a swinging one leaves a clean spiral.
- Smoke trails are rough and irregular, without ribs or repeating patterns.
- Plumes go from smooth to rough gradually and leave the nozzle wider the higher you are.
- The pattern of a still plume keeps moving, also near the nozzle.
- Ground dust starts when the exhaust reaches the ground, not when the engine lights.
- Pale exhaust has soft grey shadows instead of charcoal ones, and its foot matches the dust around it.
- No more thick beams of smoke on the ground as a craft climbs away.
- Plumes that hit the ground or a wall build up and are pushed outward.
- An engine without smoke of its own blows a gap in a smoke pillar, and the smoke it pushes aside thins out.
- After burn-out the end of the plume fades instead of being cut off.

**Torn-off parts and debris**
- Parts sputter suddenly and violently, from an opening that fits the part, with smoke to match its size.
- Debris trails rise, churn and fade like the smoke of an explosion. They start all over a wreck, each tank throws its own, and they curve.
- Smoke of fast spinning wreckage curves instead of forming straight bars.
- In fast collisions much of the wreckage blows up at once; what survives and spills fuel mostly blows up later.

**Explosions**
- A blast in the air follows the motion of the part that blew up, at every speed, and no two look alike.
- Two craft that hit each other hard burn where they meet, not only in two separate fireballs.
- Smoke that had to go to save time no longer comes back.
- Blasts in still air open to all sides, then the hot smoke rises.
- Blasts in thin air no longer look like pillars that keep their shape.
- Ground dust follows the ground shock first, then the air shock.
- Very large explosions climb faster and higher.
- Explosions on the ground throw up uneven bunches of dark dirt. Lumps fall and leave a trail of finer dirt, and the finest dust hangs in the air.
- Explosions a little above the ground blow dust along it, weaker the higher they are.
- Without air an explosion is a short flash with sparks, scraps and a thin curtain of dust, which all fall at the gravity of that world. No smoke stays behind.
- With air, thrown earth is a torn curtain that bursts out and hangs. Without air it is a sheet of fine threads on clean arcs.
- The shock through the ground makes the dust hop.
- Several ground blasts close together each keep their own smoke.
- Explosions in a row, small or strong, on the ground or in the air, no longer make older smoke vanish, change colour or flash orange by day.
- Small blasts in the air leave clean puffs, with almost no threads and no white mist.

**Looks**
- Fixed: the picture was upside down without Scatterer, EVE or Deferred.
- Fixed: engines heat the smoke cloud under them again, so it rises a little higher. This was lost in 1.2.1.
- Fixed: dust that races along the ground on planets with air has soft edges, and billows where the dust of two engines meets.
- Fixed: black smoke that blows close past the camera no longer shows curved stripes, round holes or coarse grain.
- Fixed ribs, layers and warping in smoke, smoke snapping into place, and the angular dust ring.

**Space jellyfish**
- New look: older gas drifts out behind the bell in long wisps.
- New: "Seen from this distance on, km" (Look, Advanced settings, Near space). At 0 you also see it from beside the craft, as a faint, shimmering mist. Standard: 4 km, as before.
- When a stage drops, the old bell breaks free, swells and fades, and the next stage blows a smaller, brighter one ahead.
- Drawn much faster, above all after stages have dropped.

**Speed**
- Looking back along a long trail, smoke takes about a third less time to draw; the launch cloud from half a kilometre away about a fifth less. Many explosions at once run about as fast as before (picture quality 60, RTX 3050 laptop).
- With a lot of thick smoke close to the camera, as in a crash, Billow now works out fewer rays by itself. The picture stays almost the same.
- New: Performance mode, in the menu under Look. Softer smoke for higher frame rates: about 30 % more than 1.2.2 with twelve explosions at once. Off by default.
- New: "Keep all smoke", in the menu under Look, for strong graphics cards. Off by default.

**Advanced settings**
- New: "Advanced settings", the last switch on the page Look. It opens a tab with over 200 settings in 15 sections: smoke, engines, each fuel, explosions, wreckage, dust and water, the soil of each planet, re-entry, materials, near space, light, wind and sound, limits, behaviour.
- Colours can be changed too: smoke and flame of each fuel, dust of each planet, fire (edge, middle, core) and the shadow of smoke.
- Search, typed numbers, undo, reset for each section, and "Hold to compare" with the standard look.
- Presets, and copy and paste to share a look as text.
- "Use standard" switches all changes off and keeps them.
- The key that turns Billow on and off can be changed.
- "Record 30 seconds" lists the advanced settings you changed.
- Nothing changes if you leave the switch alone: the standard look is the same.
- A section Performance chooses what Performance mode leaves alone.

## 1.2.2 (2026-12-24)

![Space jellyfish](images/jellyfish.jpg)

| Before | 1.2.2 |
|---|---|
| ![Trail after a break-up, 1.2.1](images/changelog/1.2.2-trail-before.jpg) 1.2.1: the trail is gone | ![Trail after a break-up, 1.2.2](images/changelog/1.2.2-trail-after.jpg) The trail stays |
| ![Nozzles, 1.2.1](images/changelog/1.2.2-nozzle-before.jpg) 1.2.1: smoke over the nozzles | ![Nozzles, 1.2.2](images/changelog/1.2.2-nozzle-after.jpg) A clean cone out of each nozzle |
| ![31 km up, 1.2.1](images/changelog/1.2.2-thin-air-before.jpg) 1.2.1, 31 km up: cut off | ![31 km up, 1.2.2](images/changelog/1.2.2-thin-air-after.jpg) Spreads and thins out with the air |
| ![Engines over an explosion, before](images/changelog/1.2.2-thrust-before.jpg) Before (an early 1.2.2) | ![Engines over an explosion, 1.2.2](images/changelog/1.2.2-thrust-after.jpg) The exhaust blows a channel through the smoke |

Sky, clouds and moment differ in most pairs.

**Added**
- Space jellyfish. Near space the exhaust opens into a hollow, glowing bell many kilometres wide, with a bright jet down the middle. It shines at dusk and dawn, while it is still in the sun and the ground is dark, and is faint by day. It is hidden within 4 km and clear from about 11 km away: look from the ground or from another craft.
- The bell is different every time: uneven thrust, a stronger side, streaks that wind up when the craft rolls. An engine that burns while the craft tumbles leaves a torn, swirling cloud.
- A cloud when engines stop near space, then vents that sputter. A spinning stage draws a spiral. This is only for the eye: no fuel is used.
- Dusk colours for high smoke: red and orange low down, then blue where the light has passed the ozone layer, then white. The blue band needs a world with oxygen.
- Engines blow a channel through smoke at any height, and spread it along the ground.
- Eddies along the edge of a plume: smooth at the nozzle, curling more and more further down.

**Changed**
- Smoke of solid boosters follows the air pressure: wider, smoother and fainter with height, gone at about 60 km on Kerbin.
- Exhaust leaves the nozzle as a smooth cone and breaks up further down.
- A plume takes up the dust it rises from, and dust keeps the colour of the soil, purple on Eve for example.
- In thick air, engines carry the smoke of explosions along instead of pushing it sideways.
- The starting cloud on the ground has no straight edge any more.

**Fixed**
- The trail of a rocket vanished when it broke up, or when many new trails appeared.
- The launch cloud vanished when something exploded near it.
- Trails that met lost smoke.
- In a dust storm, smoke flickered, broke up into spots and showed the line of the horizon.
- Smoke covered the nozzles.

## 1.2.1 (2026-12-24)

| Before | 1.2.1 |
|---|---|
| ![Booster separation, 1.2.0](images/changelog/1.2.1-separation-before.jpg) 1.2.0 | ![Booster separation, 1.2.1](images/changelog/1.2.1-separation-after.jpg) Trails join and stay smooth |
| ![Trails after separation, 1.2.0](images/changelog/1.2.1-trails-before.jpg) 1.2.0 | ![Trails after separation, 1.2.1](images/changelog/1.2.1-trails-after.jpg) The same from the side |
| ![Solid boosters, 1.2.0](images/changelog/1.2.1-launch-before.jpg) 1.2.0 | ![Solid boosters, 1.2.1](images/changelog/1.2.1-launch-after.jpg) White flame, orange, then smoke |
| ![Landing on the Mun, 1.1.2](images/changelog/1.2.1-mun-before.jpg) 1.1.2 | ![Landing on the Mun, 1.2.1](images/changelog/1.2.1-mun-after.jpg) A flat sheet of dust instead of a cloud |
| ![Fireball, 1.2.0](images/changelog/1.2.1-fireball-before.jpg) 1.2.0 | ![Fireball, 1.2.1](images/changelog/1.2.1-fireball-after.jpg) As big as before, with soil mixed in at the foot |

Camera, moment and landing site differ in most pairs; the two fireballs are the same charge from the same camera.

**Added**
- Smoke trails that meet slow each other down, mix and drift on as one.
- Ground dust on worlds without air: a fast, flat sheet that races out from under each engine, leans the way the jet points and settles soon after cut-off.
- Dust bends round rocks: it piles up in front, jumps over and leaves a gap behind.
- Exhaust makes wind along the ground that pushes dust and smoke away.
- "Smoke clears" slider on the Look page, from 0.2 (hangs for minutes, nearer to real life) to 3 (fast). It changes how fast smoke goes, not how thick it starts.

**Changed**
- Solid boosters have a long flame that turns from white to orange to smoke. Its length follows the thrust.
- Smoke leaves each nozzle by itself, as wide as that nozzle, and the streams merge further down. This works with parts from any mod.
- Engines side by side make one plume. Engines that are angled or far apart keep a trail each.
- Exhaust keeps its full thickness first, then clears at a pace set by the fuel. It clears sooner than in 1.2.0.
- The cloud on the launch pad goes at the same pace as the trail above it.
- Methane and hydrogen leave almost no smoke in warm air.
- Explosions take the colour of the fuel that burns most, are mixed with soil at the foot, and blend with other explosions they touch.
- Crashes on worlds without air: a short flash and a fast ring of dust along the ground, gone in seconds.
- Off Kerbin, dust takes the colour of the ground you see, whatever texture mod you use.
- Landing dust in air is thinner, faster and stays low, with a sunny and a dark side.
- Launch smoke is smoother and closer in colour to the trail above it.
- By day the engine lights smoke only close to the flame, so smoke has shadows and depth.
- Separation motors make only a light puff. The shadow of high smoke is wider and fainter.

**Fixed**
- Trails of dropped boosters bent into loops, ran in zigzags or sprayed out sideways as a wide skirt.
- A plume could turn suddenly fat and then thin again as the rocket climbed out of the launch cloud.
- Smoke went from flat white to dark in an instant when boosters left or engines stopped.
- Old smoke vanished when a new explosion started.
- Large explosions became a few puffs, without trails, when two clouds already stood.
- A dropped booster that lost its nose on impact could disappear without exploding.
- Trails went through the ground and through buildings.
- The lower part of a rocket turned white next to its flames by day.
- The flame trench of the launch pad was missed on many launches, so the launch cloud was sometimes small.
- Thin trails vanished near big clouds.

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
