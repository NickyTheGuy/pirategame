# First battle

Britain has a reigning **Queen** in this period. Use **“For the Queen!”** in British [battle calls and celebrations](deck-audio.md#crew-voices). Keep the same monarch in future dialogue, orders and written references to the Crown.

## Next playtest

Singleplayer starts at [Windward Banks VII](windward-voyage.md). Multiplayer uses the open ocean. Both use the same helm, damage and fleet simulation. See [combat direction](design-direction.md) for the wider damage and crew decisions.

**Phase 1 playtest.** The lead chose a crossing from starboard, unlimited preparation at spawn and a close brawler. The [port practice brig](red-jackal.md#practice-gunnery) stays 38 m away. Sail straight at half sail for contact. Look for a turn toward you, then a broadside at roughly 30–40 m. The patrol can chase at 8 m/s and turns a little wider than the Jackal. Try outrunning it at full sail. Three anchored ships remain quiet. The active patrol runs in tier order with the 21 m ship leading, then the 26 m heavy brig and the 30 m brigantine. Each ship tracks and fires independently when its own broadside can bear. Stations follow the same wake 58 m apart. Each damaged working sail reduces the pace of the formation.

The lead chose 120 m for spotting and 180 m for pursuit. The first tuning uses a 55 m patrol circle centered 202 m ahead and seven seconds of searching on the last known course after losing sight or range. The anchored hull can block sight. A shot directed at the patrol or a hit can start a chase. The lead accepted the first movement playtest and the combined crew, damage and rudder build.

Try sailing past unnoticed, approaching in view, firing first from beyond sight range, drawing the brig into a circle, escaping and re-engaging. Check that shots still land where the moving hull and canvas are. Repeat solo and with two clients on a dedicated server, including a helm handoff. Can the crew tell when the patrol commits, and can both ships keep their guns in play without long empty turns?

![The British brig passing to port at 37.5 m from the helm](patrol-pass.png)

**Phase 1 handoff.** Solo and dedicated crew tests reached a mutual broadside after sailing straight at half sail. Both clients reported 37.7 m after a helm handoff. Solo checks covered escape and moving hull and sail contacts. The multiplayer damage drill used anchored targets. See [verification steps](red-jackal.md#verification).

## Phase 2 · Rolling broadside

The lead chose a quick bow-to-stern pair for Tier I. The larger ships fire along the same side in sequence, with up to three shots on Tier II and six on Tier III. The patrol opens fire when a clear shot is within the guns’ physical reach. There is no extra distance cutoff. The aft gun follows 0.45 seconds later on the next simulation tick if it still bears. Each gun reloads in 12 seconds. Losing sight or sinking cancels an unfinished pair. Cannonballs already airborne finish their flight.

The Red Jackal is the patrol’s only target. A British ship can screen you, including one at anchor. Each gun checks its own view of the Jackal and holds fire if another British hull is likely to cross the shot before it reaches you. Sail behind a moored ship and come out the other side to see the patrol resume fire. Run `-solo -broadsideTest` to check all three tiers, a blocked bow gun, an interrupted volley and a moving escort.

Take the wheel and tap **W** twice. Watch for the two muzzle flashes as the brig turns. Leave the helm to shoot, or try spoiling the second shot by turning away. Check **Tab** for damage. The lead chose 25 damage per hull strike so solo captains have time to respond. Phase 3 updates penetration below. Use existing patches and bailing below deck. Spar hits stop the shot. Sail damage reduces drive and the crew can mend the Jackal’s sails at the mast.

![Aft flash during the patrol’s second pair, seen from the helm](rolling-broadside.png)

**Captain handoff.** The first range drill hit a stationary Jackal too often, so the gunners now estimate bearing and elevation separately from cannon spread. In 20 close encounters starting 35 m apart, 95 of 225 resolved shots connected, including 56 hull strikes. The split was 38 of 114 at rest and 57 of 111 at half sail. These are measurements from one seeded drill, not hit quotas. Two clients traded the helm during a 37.6 m pass and agreed on impact times, positions and 92% hull integrity. Internet latency remains untested. The lead accepted the return-fire playtest and deferred any change in gun count. There is no new cannon audio or individual gun crew simulation.

## Concentrated broadsides

The director chose stronger follow-up hits for both crews. Aim two guns low at the same section of the same side. In this first tuning, a second cannonball within 2.5 seconds opens a critical breach where it lands. Each further hit in that section renews the window. An overlapping hit can widen the same opening, but the cost stays at three planks and the fully submerged flow stays at 3.75 L/s. A hit high above the waves stays dry until the sea reaches it. Single shots, spread and reload times are unchanged.

Try the two port guns on the first moored brig with a second gunner. Compare a tight pair amidships with two shots spread from bow to stern. Run `-solo -broadsideTest` for the timing, overlap, flooding and section checks on both sides.

## Phase 3

The lead chose flooding as the sole cause of sinking. A square waterline shot can open fresh wood. Higher and glancing shots usually take a follow-up. Actual waves reach each hole independently. The British crews do not patch or bail yet. A completed patch seals one hole completely, even at zero strength. Structural damage lasts through the voyage. Chronic leaks and port restoration are deferred.

First tuning uses the existing 25 damage and 60 breach threshold per section. For immediate penetration, try within 35 cm above the local sea with at least 75% of muzzle speed into the plank. Each fully submerged hole admits 1.25 L/s. Full handling lasts through half a hold, then speed and turning power fall together by up to 25%. Uneven damage adds up to four degrees of list as the hold fills. Bailing reverses these effects.

Try low shots on the port target, then sail straight at half sail to trade fire. In solo, press **H** on deck, go below and find the leak beside the mast. Hold **R** to patch and **Q** to bail. To try a wider hole, set **Damage** to 7 in [Developer Options](wind-and-sea.md) and watch the other five leaks. Check **Tab** for the remaining weakness. The lead should judge whether there is time to leave the guns, save the ship and rejoin the fight.

![Water rising around the repair bench during the solo drill](flooded-hold.png)

**Captain handoff.** Solo repair, bailing, loss and reset passed. Two clients on a local dedicated server agreed on a 39.7 m pass and completed the repair drill, including takeover after a disconnect. Internet latency remains untested. Each brig still displays the five most recent impact marks, while older openings continue admitting water.

The lead saw dry holes drawn below the waterline. The old station drew every strike at the same depth. The first correction showed only the lowest hole. Further hits and completed repairs made that single cut jump between positions. The lead chose to keep the patrol’s aim and actual wave contact unchanged. Zero strength alone never admits water.

Before the water-entry change, 11 of 20 close exchanges opened holes on the Jackal and two admitted water within the 20 seconds simulated per exchange. These short samples do not predict how long a full fight will last. The solo damage drill confirmed that patching the submerged hole stops the flow while the high openings stay dry.

![Water entering the same section after a low hit](jackal-low-breach.png)

The lead noticed that flow waited for the water to reach the centre and that near splashes stopped too soon. Flow now follows the submerged area from the bottom edge up. Half coverage admits 0.625 L/s. The lead chose up to 4 m of travel through water and progressively lower penetration. The first tuning slows a ball to half its entry speed along that path. Aim, spread and structural damage per hit stay unchanged.

In the same 20 seeded exchanges, 14 opened holes and 10 admitted water. Of 225 resolved shots, 80 hit the hull, up from 56. The lead should judge whether this leaves time to patch and return to the guns during a full fight.

![Flow from a partially covered opening](jackal-partial-breach.png)

The lead chose a separate fixed opening, stream and patch at each hit on the Jackal. Overlapping strikes widen one opening and one patch seals it. Aim with **E** or left click for a specific hole. **R** and hired hands work lowest first at the existing stations. The first reach check allows 2.5 m from eye height below deck. Switching targets restarts progress. The merged ocean and shot-skip changes keep one shallow bounce before underwater travel.

In the earlier protocol 14 build, the solo drill kept two high holes and an older patch fixed when a lower opening was sealed. Compare [before](patch-before.png) and [after](patch-after.png). Nearby boards can overlap. The seeded sample now had 81 hull strikes in 225 shots, 14 breached exchanges and 9 taking water. Both protocol 14 clients agreed on a 38.4 m pass and the same skip followed by a wood strike. Shared repairs and takeover after disconnect passed on the local server. The lead should check aimed repairs during a normal voyage.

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
