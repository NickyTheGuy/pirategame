# Caribbean fleet

The art direction is roughly three parts natural light and materials to one part stylization. Keep the crest colours, pennants and silhouettes legible in action. Let the stronger Caribbean colour come from the sand under the water, the light through a wave or sail and the contrast between warm decks and cool shade.

## See it in play

- Start a normal solo voyage. Look over both rails while stopped, then set full sail, cross a swell and turn hard. Look down the hatch while heeled. There should be a dark seam and a little movement at rest. Under way a wave should climb the bow, curl around the shoulders and spread into a trailing V. Spray can still clear the rail.
- Approach the surveyed islands. Watch the light over the shallows, the wet strip of sand and the change from palms to wooded slopes. The chart, soundings and collision stay as before.
- Try `-solo -fullWatch -aboard 9 -patrolVoyage S9`. Compare the ships with and without the glass. Watch a battery from the side and fire one gun yourself. Follow a hit on timber, one on canvas and a miss into the sea. Warm flashes should reach the carriage, planks and water. Wind should expose the sight again as the powder rises.
- Try `-solo -patrolBoard B9 -matchBoard`. Check the ship and crew in close light, look back at the other hull across the planks and parry a blade. Repeat with a small target. Use the [dock](fleet-dock.md) to compare the nine pirate hulls with the British and Spanish fleets.

## Where the sea stops

[Hull entry](hull-entry.md) still determines the motion. The sea surface now also follows the shape of the timber. The importer reads the four original models and the collision planking in the other 23 hulls. Each slice of `Planking.waterlines` stores a half-width by station and height. Seams and gunports close vertically. A small inset puts the cut inside the planking. Above the waist the mask follows the upper course. Below the keel the sea remains visible.

`FleetWater` bins the visible ships into cells in the viewer's deck frame. A water sample can meet several ships during boarding. Each test uses the full inverse pose, including pitch and roll. The surface lifts beyond the bow, dips beside the hull and breaks into foam. The wake solver and bow spray use the same section data. The crew ship and fitted patrols also use the existing reserve buoyancy at their lowest gunports. The patrol correction runs after the normal six samples, fades with flooding and drops out for the plunge. The same corrected pose drives the crew, hull, sights and shot contacts.

When a ship starts to founder, remove its dry interior from the mask. Real leaks, the amount of water in the bilge and the moment of sinking stay with the simulation. This is a waterline approximation with local waves. It does not simulate a sealed volume of fluid. The full trail and individual spray particles run for the player's ship and nearby patrols. Moored ships and other player crews also displace the visible sea.

## Asset and damage rules

- The sky, timber relief, contact shade, smoke and foliage come from original procedural importers in this repository. They reuse the game's own geometry, chart and colours. No external texture library, new service or separate art licence is required.
- `Brightwork.carvel` bakes stationary contact on fitted decks. The original Jackal and patrol ships retain their separate finishes. Animated gear keeps its own motion. The distant rig import selects whole connected parts from the existing triangles so that thin stays, pennants and sails stay together. The close mesh and all hit surfaces are untouched.
- Volley light, airborne sparks, powder, wood and torn linen follow the shot. Only gameplay can register damage. The five most recent hull marks on fitted rigs use existing damage records. A patch darkens the damaged wood. The original cut determines both the sail opening and its shadow.
- For Windows checks use a graphical PG-Test player. Run `-solo -helmTest -classicPatrol -waterFrames`, `-solo -surveyTest`, `-solo -dockTest -storesTest`, `-solo -warshipTest`, `-solo -cannonTest -classicPatrol`, `-solo -sailTest -classicPatrol`, `-solo -musketTest` and `-solo -boardingTest -bladeTest -spacingTest` separately. For co-op check both views of the same close pass, boarding and subsequent sinking.
