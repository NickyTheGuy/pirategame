# First battle

This is the original five-minute playtest proposal for two people. The flat sea, blockout ship and single gun were early milestones. Keep the current waves, handling and working stations. Read the [lead’s combat decisions](design-direction.md) before designing the moving enemy or tuning damage. The enemy pass and reward loop below are proposals.

## 1. Stay aboard

Connect two clients to a separate dedicated server. A steers a continuous turn. B walks from stern to bow, stops at the rail, takes the cannon and releases it. Swap roles and repeat with about 100 ms round-trip latency.

- Check that idle feet stay planted relative to the planks and that leaving a station causes no jump or fall through the hull.
- Mid-turn, A releases the wheel and runs below. Leave the helm empty briefly, then have B take over. Check that the ship keeps moving, neither player snaps to a new position and delayed steering from A has no effect.
- Have both players grab the same station at once. Exactly one gets control. Disconnect that player and verify the other can take over without restarting the voyage. Repeat for the helm and cannon.
- Record both views and any corrections. Resolve persistent drift or double ownership before adding waves.

## 2. Make one cannon worth firing

Let the gunner aim in a limited arc, fire a visible projectile and reload. The helm must turn to keep the target in range. Give a miss a tall splash and a hit a sharp crack, flying timber and a lasting scar. Clear smoke quickly enough to see where the shot landed.

The enemy sails a predictable pass and telegraphs a broadside. A hit opens a leak. The gunner can finish reloading or run below to patch it. Tune the timing until both choices can make sense.

Repeat the helm handoff during flooding. A patches the leak while B steers. Check that each shot consumes one charge and can damage the target only once. Both players should agree on the breach, water level and repair result. A sinking ship ends the run.

## 3. Get home

Sinking the enemy leaves one floating crate. Sail through it and return to a marked harbor. Bank it once on arrival. Sink on the way back and lose it. Test both outcomes after switching pilots.

Try a shared shanty on the voyage home using an original placeholder recording. Save quest chains, permanent upgrades and a larger ocean for later.

After the test, ask each player when they needed their crewmate, how they knew a shot landed and whether they want another run. If the crew never argues about taking one more shot, revisit the timing before adding content.
