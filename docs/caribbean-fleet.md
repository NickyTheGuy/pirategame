# Caribbean fleet

The art direction is roughly three parts natural light and materials to one part stylization. Keep the crest colours, pennants and silhouettes legible in action. Let the stronger Caribbean colour come from the sand under the water, the light through a wave or sail and the contrast between warm decks and cool shade.

## See it in play

- Start a normal solo voyage. Look over both rails while stopped, then set full sail, cross a swell and turn hard. Look down the hatch while heeled. There should be a dark seam and a little movement at rest. Under way a wave should climb the bow, curl around the shoulders and spread into a trailing V. Spray can still clear the rail.
- Approach the surveyed islands. Watch the light over the shallows, the wet strip of sand and the change from palms to wooded slopes. The chart, soundings and collision stay as before.
- Try `-solo -fullWatch -patrolVoyage S9`. Take the tier 9 pirate ship at the dock. Compare the ships with and without the glass. Watch a battery from the side and fire one gun yourself. Follow a hit on timber, one on canvas and a miss into the sea. Warm flashes should reach the carriage, planks and water. Wind should expose the sight again as the powder rises.
- Try `-solo -patrolBoard B9 -matchBoard`. Check the ship and crew in close light, look back at the other hull across the planks and parry a blade. Repeat with a small target. Use the [dock](fleet-dock.md) to compare the nine pirate hulls with the British and Spanish fleets.

## Where the sea stops

[Hull entry](hull-entry.md) still determines the motion. The sea surface now also follows the shape of the timber. The importer reads the four original models and the collision planking in the other 23 hulls. Each slice of `Planking.waterlines` stores a half-width by station and height. Seams and gunports close vertically. A small inset puts the cut inside the planking. Above the waist the mask follows the upper course. Below the keel the sea remains visible.

The director asked for the holds to stay dry as the new swells pass. Raised gunport covers and the ropes behind the guns can sit on the same collision surface as the boards. The importer now bridges those openings between continuous runs of timber and fills short gaps where the scan picked up the narrow sternpost. The ocean, spray below deck and camera stop 12 mm inside the outer face. The wake and drying mark still use the original 42 mm contact inset. Only outside faces near the planking receive the tide mark. Hold walls and posts should stay free of a turquoise band.

Run `-solo -fullWatch -fleetRigTest` in a graphical player. Each of the 27 hulls gets two overhead checks with only the ocean tiles visible. The first checks the moving surface against the interior down to a metre below the nominal waterline. The second lifts the sea above the rails to check the entire deck outline and a strip of water outside it. Expect zero interior water pixels and zero exterior gaps in the sampled regions. Use `-solo -windTest -windDeck` to look down the deck in a gale. Check real flooding separately with `-solo -frameTest -flood -uncapped`.

`FleetWater` bins the visible ships into cells in the viewer's deck frame. A water sample can meet several ships during boarding. Each test uses the full inverse pose, including pitch and roll. The surface lifts beyond the bow, dips beside the hull and breaks into foam. The wake solver and bow spray use the same section data. The crew ship and fitted patrols also use the existing reserve buoyancy at their lowest gunports. The patrol correction runs after the normal six samples, fades with flooding and drops out for the plunge. The same corrected pose drives the crew, hull, sights and shot contacts.

When a ship starts to founder, remove its dry interior from the mask. Real leaks, the amount of water in the bilge and the moment of sinking stay with the simulation. This is a waterline approximation with local waves. It does not simulate a sealed volume of fluid. The full trail and individual spray particles run for the player's ship and nearby patrols. Moored ships and other player crews also displace the visible sea.

The first three seconds of a loss still use the original descent. After that, taller rigs sink farther so the last flags pass beneath the waves before removal. The nine-second wreck lifetime and the relief ship’s arrival time stay the same. The solo warship check measures the last visible rig against the sea on both heels.

### Where the wave meets the boards

The director chose ripples and wet reflections at rest and broken foam under way. The water samples the nearest planking at the current wave height. At the bow and stern it also looks a little farther inboard, so the colour and froth can wrap around the last section. The dry interior and two trailing arms remain. The ship responds to the new [swell pattern](living-ocean.md#moving-swells) using the existing weight and damping rules.

A thin sheet runs up the boards and drains away. Both sides use the same drifting ripple pattern and local wake height, including when another ship crosses the wake. Nearby dock exhibits keep a wet line too. On hardware with the wake solver, the sea and wet timber read the same displaced triangles on the current frame. Only the dark drying mark needs a history. It uses 32 samples per side, which also supply an approximate waterline on devices without compute support. The cosmetic film never admits water to the hold.

The director wanted a subtle reflection that breaks up with the waves. Water projects the change in direction from flat water to each tilted facet through the existing ship mirror. Rough water softens the image, while the wet edge holds it close to the planks. Foam and spray lie over the reflection. The camera size, refresh rules and single mirror lookup are unchanged.

The director wanted the first submerged planks to stay visible through the water. During a voyage, a short sightline through the moving surface lets the real colour behind it show through. Visibility falls with distance travelled through water and ends at 1.85 m. The first submerged planks show more clearly. The difference between a level surface and the local wave normal bends their image slightly. The shift fades at contact and at changes in depth. Dense foam and low viewing angles hide more. Camera depth can omit fitted ships, so the sea also checks for planking directly behind the wave near a hull. This is a local visual effect. The sea still writes depth and keeps intact holds dry. The title, survey and the moving eyepiece use the opaque view.

Use `-solo -helmTest -classicPatrol -mooredDrill` with `-waterlineFilm` and set `PG_TEST_FFMPEG` to a local FFmpeg executable. The existing helm drill records 20 seconds from rest to a broadside view at full sail as `PG-Test.mp4` and nine 1920 × 1080 stills under `Builds`. Five also have matching `-straight` and `-opaque` captures taken at the same instant. The straight view keeps the new clarity with the wave distortion switched off. Look for the stripe and wood grain continuing into the wave while open water stays unchanged. Check the line below the guns and along the bow. Six stills also have matching `-no-mirror` frames to isolate the ship reflection. For white sails, use `-solo -fullWatch -fleetRigTest -waterlineFilm` with the same encoder in a separate folder. The fleet check records six seconds beside the fourth Spanish hull and four matched pairs. Look for broken bands of hull colour and canvas following the swell. Run the same helm drill separately with `-wakeSpeeds -waterFrames` to measure the broadside and wake without the encoder. Leave out `-mooredDrill` to check a live patrol. A shot through the sails can take the ship below the full-speed threshold during the long turn.

## Asset and damage rules

- The sky, timber relief, contact shade, smoke and foliage come from original procedural importers in this repository. They reuse the game's own geometry, chart and colours. No external texture library, new service or separate art licence is required.
- `Brightwork.carvel` bakes stationary contact on fitted decks. The original Jackal and patrol ships retain their separate finishes. Animated gear keeps its own motion. The distant rig import selects whole connected parts from the existing triangles so that thin stays, pennants and sails stay together. The close mesh and all hit surfaces are untouched.
- Volley light, airborne sparks, powder, wood and torn linen follow the shot. Only gameplay can register damage. The five most recent hull marks on fitted rigs use existing damage records. A patch darkens the damaged wood. The original cut determines both the sail opening and its shadow.
- For Windows checks use a graphical PG-Test player. Run `-solo -helmTest -classicPatrol -waterFrames`, `-solo -surveyTest`, `-solo -dockTest -storesTest`, `-solo -warshipTest`, `-solo -cannonTest -classicPatrol`, `-solo -sailTest -classicPatrol`, `-solo -musketTest` and `-solo -boardingTest -bladeTest -spacingTest` separately. For co-op check both views of the same close pass, boarding and subsequent sinking.

## Checking a full watch

Start with the same resolution, shadow settings, render scale, camera path and crew. Use one standalone player at a time. Wait for imports, texture uploads and other builds to finish. Run each encounter several times. Log frame intervals separately from any screenshots or movie. Alongside average FPS, compare the 95th percentile frame time and count frames longer than 50 ms. Check these scenes individually.

| Launch after `-solo -uncapped` | What to watch |
| --- | --- |
| `-frameTest` | Warm deck and cannon views on the Jackal |
| `-fullWatch -patrolVoyage B5`, then take a tier 5 ship | Wakes and distant detail on a pass |
| `-patrolBoard S6 -matchBoard`, then `-patrolBoard B9 -matchBoard` | Hands and weapons as the camera turns, shadows on the ship beside you and the first melee |
| `-fullWatch -patrolVoyage S9`, once aboard tier 8 and again aboard tier 9 | Gun crews selecting targets, volleys, strikes that break cargo and the first reload |

The remaining checks protect gameplay while tuning.

- The server and solo watch can share one forecast during a single simulation tick. Interpolated motion only screens candidates. Rank the surviving leads using full ship motion. The final path checks the moving ship, crew, canvas and sea. Run `-warshipTest` for the forecast and collision checks and `-crewTest -classicPatrol` for the starter watch.
- A refit rebuilds the walk grid. When cargo breaks, keep the grid and reconnect the newly clear paths. Check `-fullWatch -gunCrewTest` for the naval guns and add `-gunPaths` for route selection.
- A sailor outside the camera can still reflect in the sea or cast a shadow on deck. Confirm both on a fast turn. Watch a guard reload and return to a steady firing stance, then switch to the spyglass and back.
