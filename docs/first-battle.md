# First battle

## Next playtest

The lead chose the **normal ocean**. Keep the Red Jackal's handling, persistent helm controls, waves and working stations. See [combat direction](design-direction.md) for the wider damage and crew decisions. The [current build](red-jackal.md) still has two anchored targets.

**Recommended first step for review.** Turn one British brig into a moving patrol and leave the other anchored for practice. Start far enough apart to organize the crew. Let the patrol spot the player, close, turn its guns toward the player, pursue and break contact. Test movement before adding return fire. Which brig moves, its starting position, handling, preferred distance and sight and pursuit ranges are open for the lead to tune.

Try sailing past unnoticed, approaching in view, firing first from beyond sight range, drawing the brig into a circle, escaping and re-engaging. Check that shots still land where the moving hull and canvas are. Repeat solo and with two clients on a dedicated server, including a helm handoff. Can the crew tell when the patrol commits, and can both ships keep their guns in play without long empty turns?

## Agreed encounter behavior

- **Contact.** The patrol is hostile once it spots you. Use range and unobstructed sight lines. Firing on it alerts it even from outside normal sight range. Pursue while catching up is plausible. Gradually abandon a chase after losing sight or falling too far behind. This brig fights to the end while engaged. Flight and surrender can vary by opponent later.
- **Movement.** Close aggressively, then react to the player's course to keep a broadside bearing. Circling is fine. Different speeds, turning ability and piloting should decide who gains position. Let players read the ship's maneuvers and gun movements directly. Avoid attack indicators and special warning sequences.
- **Pacing.** Favor frequent exchanges. Early small-ship fights may take 1–2 minutes. A Ship of the Line could take 3–5 or 5–10+ minutes. These are examples, never timers. Ship strength, skill, positioning and additional opponents should change the outcome.
- **Fire.** Disciplined naval crews roll shots down the broadside. Less organized crews fire independently. Initially aim at the ship in general. More capable crews may target specific areas later. Use physical shots with spread, muzzle motion and waves. For an ordinary opponent at close range, try 30–50% connecting with any part of the ship. Measure the result without forcing hits. Equal guns and equally skilled NPCs reload equally fast on either side.
- **Damage.** Resolve structural damage and breaches from location, angle, projectile power and remaining local strength. A hit on a fitting need not flood the ship. Let the circumstances shape the sinking. Flooding can cause gradual foundering. Fire and magazine explosions are possible later ideas.
- **Crew.** A captain chooses priorities. Individual sailors carry out orders at stations, including gunnery, patching and bailing. Diverting gunners to repairs should reduce outgoing fire. Start with temporary incapacitation and repairable gun damage. The lead still needs to decide how interruptions affect human players, especially solo.

## Lookouts and spyglasses

Start with ordinary sight and range. Later, give each sailor a limited field of view. Several sailors can cover different directions. A deck lookout scans farther with a spyglass, and a crow's nest improves elevation and sight lines. Players can use a personal spyglass or take the elevated position. A hired lookout can watch while friends are busy.

In sunlight, show faint intermittent glints while scanning and a brighter, sustained reflection when trained on a spotted ship. Allow some artistic freedom in the reflection angle. Apply this both ways. **Only an observer looking toward the flash with a clear view can notice it.** Using a spyglass never automatically alerts every nearby ship. A player looking away can miss the signal too. At night the sunlight cue disappears. Darkness and eventually weather can limit visibility. Exact ranges, scan timing and how quickly a glint leads to identification remain open.

## Original prototype checklist

The following exercises are historical. The current encounter decisions above supersede the scripted pass and advance warning. The reward loop remains a proposal.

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
