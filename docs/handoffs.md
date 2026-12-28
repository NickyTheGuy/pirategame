# Implementation notes for the team's agents

Read the [crew guide](crew.md) and the assigned brief. The [Red Jackal](red-jackal.md) now includes four working cannons, refits and damage control. Build on these systems. The original preview prompts in the role briefs are historical.

Start follow-up work from updated `main`. Before merging, verify the pull request's **base** is `main`. Merging into a feature branch after its original pull request landed leaves the new work off `main`.

## Background menu checks · 28 December 2026

The director requested [background checks](settings.md#background-checks-on-mac) that can run in parallel. The Mac runner passed both Settings sizes and relaunches, Developer Options with virtual input, all seven Scene destinations and deck audio routing. The title bar is 28 points tall with six points of space around each 16-point icon. The Scene menu shows F6 beside its current destination.

In a 900 × 432 window before the final icon repositioning, the physical pointer returned one pixel left and two pixels high after clicking Close. The final geometry and virtual pointer passed. The panel maintainer can check the new spacing and physical pointer in the next windowed playtest.

## Player settings · 28 December 2026

Open [Settings](player-settings.png) from the title screen or pause menu. Lower World, leave Crew up, then resume. The director chose Crew for voices and vocal reactions only. World covers the other sounds. Personal settings persist on this computer. VSync takes priority over the frame limit.

After the first playtest, the director requested shorter tracks and a shared indent for every field label, with headings flush to the checkbox column. Each slider has a distinct handwritten diamond. Hover or drag to see the value replace the label. The [Mac checks](red-jackal.md#player-settings) passed at 1280 × 720 and 900 × 540, including interrupted drags and relaunch. Mixer routing and levels passed with playback muted. Listening and Windows visuals still need review.

## Developer Options · 28 December 2026

Press **Shift+D** at the helm. Turn on simulated damage and Show FPS, close the panel and press **H**. Reopen it and reset. The director chose a full repair and dry hold when resetting active practice damage. With practice damage off, reset leaves combat damage and water alone. The counter defaults off. The director chose 8-point panel corners and asked for the pointer to return to its previous position on reopen. Player preferences stay in Settings. [Controls, defaults and checks](wind-and-sea.md) include the [gameplay capture](wind-helm.png).

The director chose a checked Scene menu with Game first, three reversible views, then a second divider before the three drills. Each drill change starts a fresh solo session. Scene is disabled for connected crews. The panel stays open when switching views. The highlighted row uses translucent white over the blurred backdrop. Center the options as a group by matching the space before the widest label to the space after the Scene field.

The Mac panel test passed at 1280 × 720 and 900 × 432, including scrolling in the short window. Keep the test player focused for its keyboard checks. A local server and two clients passed the shared wind and reset checks. Windows visuals still need review. No new dependencies.
## Boarding morale and shared voyages · 28 December 2026

Continue on `codex/boarding-morale`. The director chose a T1 start for everyone, T2+ boarding, free hull selection for testing, mutual friend codes and captain invitations in one shared ocean. [Shared voyages](shared-voyages.md) covers joining and testing. [Boarding](boarding.md#morale) covers casualty-only morale, rescue, retreat and ransom. Normal rum rescues remain available until retreat. All lost boardings cost loot, even if the player escapes.

The 60% break point and double captain loss are first-pass tuning. The director should judge the time to beat the last hire home. The two bars are opt-in for testing. Gradual crew behavior cues and future purchase locks remain design work. Two local clients cover sailing, fleet selection, crew changes and boarding outcomes. Larger groups and separate physical machines still need playtesting.

## Spyglass · 28 December 2026

On `codex/spyglass`, choose **1**, turn left toward the anchored ships and hold **right click**. Release halfway and raise again. Try **I** or switch to **2** during the lift. The hand, field of view and reticle should return to normal. This is a local first-person effect. It makes no changes to spotting, crew messages or enemy reactions.

The director chose one lift from offscreen, a black surround and a heavy gold rim. The clear circle spans 95% of the shorter screen dimension. The director kept the sharp center and curved edges, requested continuous refraction and softer glass while moving, then asked for the fade to lead the lift and outlast the drop. After the first playtest, the director asked for a smoother lift, a later fade on entry and an earlier return to daylight. The wrist now turns as the hand rises and eases into position. The preview keeps 0.72 seconds up and 0.64 seconds down. The director asked for the fade to start 20% later. The initial delay increased from 57.6 to 69.1 ms, still just ahead of the hand. Reversing the same curve leaves the final 61.4 ms of the return clear. The director approved the timing and asked to keep the spyglass above the uniform fade. Only the world darkens behind the instrument, hand and sleeve. The director wanted the handheld gold lip to become the magnified rim. The same grooves and highlights continue around the opening as the brass narrows to the final rim width. The surround reaches black at eye contact. No placeholders or new dependencies.

The original runtime mesh and shaders were made for this project by Codex. The profile follows the captain’s glass in [JackalGunner.py](../Tools/JackalGunner.py) and reuses the project’s cutlass hand and clothing. No external art or separate redistribution licence was added.

[Mac playtest steps](red-jackal.md#verification) cover the lens, reversal and interruptions. The Mac camera test passed at 60 fps in batch mode, including reversals and interruptions. Frame review confirmed the hand and instrument stayed lit during the world fade. Both edges of the rim expanded continuously through eye contact and contracted on release. The pistol test passed on a repeat after one failure at the final ammo check. The cause is unconfirmed. Classic patrol inventory and local two-client smoke and inventory checks passed before the pull. The default solo inventory test also fails on unmodified main at `independent hulls`. The inventory maintainer can reconcile that check with higher-tier cutlasses separately. Windows rendering and a live multiplayer spyglass session remain unverified.
## Live boarding combat · 28 December 2026

The director chose visible blade trails, short steel sparks and restrained reactions and wounds. After seeing the first cut they asked for the whole arc to stand out more. Try a cut, a miss and a timed parry in [boarding](boarding.md#melee-feedback). The player, other clients, hired sailors and the watch share the rehearsed motion curves on the existing boarding rules. The new [blade check](boarding.md#repeatable-checks) complements the normal boarding test. Use matching builds. Boarder marks come from live hit reports, so only watch wounds are restored for late joiners. The director owns final feel review. Internet latency remains untested.

## Elbow height and repeated hits · 28 December 2026

The director wanted subtle and more pronounced variation on both sides of a hit. After seeing the first comparison, they asked to tuck the attacking arm closer to the ribs. Watch **092 Chained parries** from the attacker's side. Loop **159 Clean hit** in the [rehearsal](combat-moves.md#comparing-repeated-hits) to see all three takes. U locks the current one for comparison. The [duel](melee-duel.md#repeated-attacks) uses the existing blow counters for visual variations. Normal boarding and the duel's contact rules are unchanged. The director owns the final feel review.

## Footwork and chained parries · 28 December 2026

The director kept aimed cuts and independent movement. In the [duel](melee-duel.md) press attack during a forward or backward sprint for a thrust. Diagonals with a forward or backward component count. Try walking forward or sprinting sideways for the same cut. In the [rehearsal](combat-moves.md) use M and N on the same cut, then compare both arms through the two catches in **092 Chained parries**. This replaces 21 separate movement attacks with footwork controls. Previous 050, 113 and 114 are now 047, 092 and 093. Normal boarding is unchanged. The director owns the feel review.

## Combat elbows and signet · 28 December 2026

The director flagged the pistol and musket signet, the supporting sailors in both multi-blade parries and the back-right sprint. The local rehearsal now adjusts the firearm grips around the ring, eases the shoulder through long reaches and keeps the high-left windup on one rotation arc. Compare **050**, **113** and **114** at quarter speed. Use the [arm sweep](combat-moves.md#repeatable-checks) for both elbows across the roster of moves. The director owns the final feel review. The shared duel and its rules are unchanged.

## Combat cuffs and guards · 28 December 2026

The director asked for a close pass on the existing Tripo crew across all 246 entries. The rehearsal now fits fingers, the signet and sleeves around the weapons. St George, Hanging, Retreat and Protect casualty turn the bow around the hilt-to-point line. Use **J**, **A / D** and **W / S** to inspect a wrist while switching outfits. Review the musket thrust, both swaps and the disarm from below. The director owns the visual review. Mesh sampling covers discrete instants and cannot certify every cloth fold between them. See [combat moves](combat-moves.md) for controls and repeatable roster checks. Live duel rules and private art stay unchanged.

## Combat rehearsal · 27 December 2026

The director liked the sword motion and finger curl and flagged the wrist and heel of the palm. The hand pass preserves the blade paths, shares the turn with the elbow and follows either hand with **J**. Use **T** twice and orbit with **A / D** to review the cutlass, stock blow and hip swaps. The director still owns the feel review. Monitor the knuckle guard, cuffs and close contact with another crew member. Private weapons and study projects stay local.

On `codex/combat-motion`, use [the solo move browser](combat-moves.md) to compare a single loop across crew, weapons and camera angles. The director chose to preserve the duel rules and keep the same move playing through each change. Try **Read the point** first. The director owns the timing and contact review, including close holds and the rail. Dirty-fighting input and live finisher rules remain open.

## Reloads · 27 December 2026

The director chose all reloads, the existing Tripo crews combined locally, and a heavier pistol after the first review. Start with [the paired rehearsal and firearm checks](flintlocks.md#firing-and-reloading) and [the two cannon views](red-jackal.md#practice-gunnery). Watch the pause before the rod comes up and the leading cuff at full reach. The director owns the final feel review.

On `codex/reload-choreography`, the 02U crew branches share the articulated armoury. The camera keeps its sculpted hands. Existing game art supplies the tools and ash grain. The rehearsal scripts a hire's firearm handling. Human cannon sights keep the reticle clear and show the tools, while deck gunners use both hands. The combined patrols and reloads use matching protocol 46 builds.

## Where to start

| Role | Usual files | Areas of focus |
| --- | --- | --- |
| Captain and integration | `Assets/Helm/`, existing `Assets/Scripts/`, shared scenes and tools | deck coordinates, station occupancy, camera, network messages, server tick and integration |
| Gunner | `Assets/Gunnery/` and `Assets/Gunnery.meta` | gun views, aim limits, reload, projectile flight, splash and impact feedback |
| Shipwright | `Assets/Shipwright/` and `Assets/Shipwright.meta` | damage, breach and repair behavior, water level, cosmetic hull and sail variants |

Anyone can work across these areas. Keep scripts, art, prefabs and tests with the feature they belong to. Use separate C# namespaces and let Unity generate meta files. Check for overlapping edits and coordinate before changing shared scenes or binary art. Keep unrelated setup changes out of previews. Do not discard other work to clean up a diff.

## Original preview plan (superseded)

The existing boat is built at runtime by `DeckView`. There is no editable boat prefab. Read `DeckLayout` for dimensions. In deck-local metres the mast is the origin, +Z points to the bow and +X to starboard. Leave the stern center clear for the helm. Suggested starting points are X +2, Z +2 for the gun and X -2.7, Z -2 for the damaged panel.

- Gunner implements `-gunnerPreview`. Shipwright implements `-repairPreview`. Put a small, opt-in launcher in your own folder. A runtime initializer after scene load can check the exact command-line switch and wait for the player to enter a voyage. Skip the dedicated server, headless tests and normal launches. Keep both previews off by default.
- For quick solo feedback, launch the client with `-solo` and the preview flag. Wait for `DeckSession.Playing` before enabling interaction and suspend it while `DeckSession.InMenu` is true. For multiplayer checks, start the dedicated server and use `-connect 127.0.0.1` instead of `-solo`. Prototype only the feature's feedback with disposable local state and a mock target or breach. For example, use E near the prop, arrow keys for preview aim and left click for fire. Preserve the existing mouse look and movement. Release when out of range. Don't add a second camera controller or change the server's gameplay state. Tell the player which parts are simulated.
- Build using the [README](../README.md). Launch **one** graphical client with the assigned switch appended to its normal command. Run the standard smoke test without preview flags, then check the brief manually. The smoke test covers movement and connections only. It cannot verify a cannon shot or a repair.
- Send the lead a short note with the branch, launch switch, controls, expected outcome, evidence, assumptions and smallest shared change needed. Keep missing integration visible in the draft. Avoid implementing a permanent second version of a shared system.

## Connecting the features

1. **Captain** supplies the ship transform, station locations and one input path. The server validates distance and occupancy, rejects stale input and releases control on exit or disconnect. One player can use one station at a time. A helm or gun takes exclusive input. On foot, existing controls resume.
2. **Gunner** receives validated aim and fire requests. The server checks reload, creates one projectile and resolves one impact. Report a shot ID, affected ship, hit point in that ship's local coordinates and impact strength. A miss makes a splash. AI sends its firing decisions through the same rules.
3. **Shipwright** maps a confirmed hit to a hull section. Apply each impact once. The server validates repair range and progress. Two clients finishing the same patch must produce one repair. Share breach state and water level with all clients, including late arrivals.
4. **Lead** replaces preview triggers with the integrated paths, then removes obsolete preview code in coordination with each owner. Test with a dedicated server and two clients. Swap stations, disconnect during use, fire once, patch once and compare both views. Re-run the [moving deck test](first-battle.md) before promoting the combined build.

If two people need the same edit, agree who will make it once. Keep working on independent parts while resolving the overlap. If a branch falls behind, fetch current main and inspect the overlap before merging. Never force-push over a teammate's work.
