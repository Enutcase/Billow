# Changelog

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
