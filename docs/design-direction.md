# Naval combat direction

These choices come from the [PR #11 review](https://github.com/NickyTheGuy/pirategame/pull/11) and the subsequent encounter discussion. For controls and current rules, see [the Red Jackal](red-jackal.md). The lead owns the open design questions below.

## What the first fight should test

Make a chaotic brawl the usual experience. Keep guns in action and make destruction satisfying from either side of a broadside. Let tactical maneuvers and battles of attrition punctuate the action. Loot funds future ship upgrades. Preserve the sailing feel, persistent helm inputs and wave intensity.

**Phase 2** keeps one anchored British brig and gives the moving patrol a rolling broadside. Both respawn. Flooding or five solid hull hits can sink one. The lead found them too easy to sink. Use them for practice, not as a difficulty target.

The [first battle plan](first-battle.md) records the agreed British patrol encounter, detection rules and firing behavior. Start in the normal ocean. The first playtest should show whether the brig can stay engaged and give the crew frequent opportunities to fire.

## Give the gunner a choice of targets

- Keep the centered camera. The offset view made hits harder to predict. Keep 34° elevation and a static hollow ring sized by cannon spread. All current guns share the same spread. Reserve the predicted path and impact information for opt-in debugging.
- A hull hit can open a breach. A sail hit costs propulsion and never contributes directly to sinking. This leaves room for capture or boarding later.
- Today an impact tears cloth accurately but can also open holes elsewhere in the same sail group. Give each sail its own damage. A shot through one piece of canvas should leave its neighbors intact. Multiple sails can fall together if their common support actually fails.
- Round shot can already tear canvas. Chain shot as a specialist option, rigging failure rules and boarding mechanics remain open.

## Give both crews a chance to recover

Use the same damage and recovery rules for players and enemies. The current practice brigs still use a health cutoff and have no active damage control.

1. A crew can patch holes and bail at sea. Sectional structural damage lasts until port. A fully plugged, dry ship should stay afloat even when badly battered.
2. Weakened sections are more vulnerable to new hits. Occasionally, severe damage can leave a leak that needs attention all the way home. Reserve that pressure for unusually rough fights. Full restoration requires port.
3. As the hull settles, higher breaches can begin taking water. Flooding ultimately sinks the ship. Heavy flooding should also impair handling and speed, with recovery as the crew bails.
4. Keep a persistent list modest enough to walk the decks. It should help the crew read the damage without risking a capsize.

**Still open** are thresholds, leak rates, how individual waves affect exposed holes, the handling penalties and how quickly an enemy crew can respond.

## Make hires useful to friends and solo captains

The Red Jackal currently offers two free, voyage-only hires. They can work guns, handle repairs and bailing, or stand by. Human players use no hire berths.

- Friends should be able to join even when every useful station is taken. Ship size limits available work. Avoid an artificial human crew cap tied to berths. Larger purchasable ships can offer more stations later.
- Hires are optional and imperfect. Let them switch jobs and have strengths, while keeping every task achievable by a human. Moderate skill progression belongs to NPCs. Human sailing and shooting improve through practice.
- Recruit and maintain a persistent roster ashore. Choose whom to bring aboard and risk losing those sailors when the ship sinks. Pay should affect satisfaction.
- At sea, put status and immediate orders within reach even while steering or using a gun. Today the crew panel requires going on foot. Make sailors visibly acknowledge and carry out orders. Keep recruitment, roster management and major refits ashore.

**Still open** are wages, traits, consequences of missed pay (including abandonment or mutiny), survival after sinking and whether a game over would reset the shore roster. Menu layout and station controls need a separate playtest.

## Visual direction

Draw mainly on the Golden Age Caribbean. Historical nations, ensigns and heraldry give ships identity, with room for invention. Ship materials and fittings are provisional. Replace the temporary menus and characters in later work. Character generation remains separate in Organism Modeler.

Explore a painterly look through lighting, color and post-processing in a dedicated session. Compare old chart and illustration ideas such as cross-hatched shadows and dusty parchment colors on the same moving sea. Check that a gunner can still distinguish canvas tears, hull strikes and splashes. These are experiments, with no final palette or rendering technique selected.
