# PG-Test combat rehearsal

Launch a Windows player with `PirateGame.exe -solo -classicPatrol -combatMoves`. Choose **Moves** on the Jackal. The last group, **Read the point**, replays a regular's bayonet thrust at one range. Compare the hold, parry, late tap and steps. Try changing the lead, then switching to first person while the point comes forward.

The director chose a replayable comparison with the existing Tripo crews. Outfits, faces, weapon grades and viewpoints all preserve the move, playback time, speed and pause state. These are local, reversible poses. The duel, normal voyages, networking, inventories and damage rules stay separate. Launch without `-combatMoves` for normal solo play.

## Controls

| Action | Key or control |
| --- | --- |
| Open list, browse groups and pick a move | Tab or Moves, then click. Scroll or page a long column |
| Move or group | Left / Right or Up / Down |
| Play or pause, restart, speed | Space, R, T |
| Hold a take for comparison | U or click Auto to lock the current take. Keep pressing to step through the remaining takes, then return to Auto |
| Seek, step a 60th of a second | Drag the timeline, comma or period |
| Change the person being edited | Click Lead, Partner or Third in a group scene |
| Change outfit or face | C or F. Shift reverses the direction |
| Change service, fine or officer weapon | G |
| Change strike height in the three cuts groups | 1, 2, 3 |
| Change footwork on the same attack | M or Shift M to cycle standing and eight directions. N toggles step and sprint |
| First person or full body, orbit, zoom | V, A / D, scroll |
| Follow the selected actor’s right hand, left hand or full body | J or Hands. Orbit with A / D and tilt up or down with W / S |
| Hide controls, open menu | H, Esc |

## Comparing repeated hits

Watch **Openings → 159 Clean hit** through three loops. Look at the captain's shoulder on the way in and the other sailor's head, hips and free hand on the way out. The second take is compact. The third opens the shoulder and turns farther through the return. The contact stays on the same beat. **R** replays the current take. In Auto, completing the loop advances to the next one. To compare an identical take on different outfits or at different angles, lock it with **U**.

With the local studies, 134 of the 225 entries have three takes. These include cuts, thrusts, counters, close strikes, chains, wound reactions and weapon studies. Footwork, idle stances and other single takes keep their existing loops. There are no extra entries to scroll past.

## Coverage and assets

The book includes light, heavy and charged cuts along eight lines, links and cancels, eight normal and eight sprint evasions, duck, leans and twists. Five guards lead into directional parries, held blocks, emergency catches, failures, two attackers, chains, light and heavy ripostes, clashes and binds. The remaining studies include stock and bayonet work, close fighting, thrown objects, environmental shoves, wounds, posture breaks, interruptions, finishes, stances, weapon changes, crew reactions and surrender.

Pause on a cut and change the footwork. Every step and a purely sideways sprint keep the same swing. A forward or backward sprint, including diagonals, previews a thrust at the chosen height and weight. Return to a step to see the selected cut again at the same time. The [playable duel](melee-duel.md) reads the sprint direction when you press attack.

The [crew wardrobe](wardrobe.md) and [two navies](enemy-watch.md) supply ten pirate looks, 24 naval uniforms and eight identities. The regular weapon fittings use the game's existing art. The rum bottle stands in for a throwable bottle. The wardrobe and issued equipment are unchanged on exit.

A stock player has 205 entries. To include all 225, convert the owner's fifteen local light weapon studies with Node, from the workspace above the repository.

```powershell
node .\pirategame\Tools\BakeCombatStudies.cjs .\Melee1710\Models .\PG-Test\CombatStudies
```

Use the actual player directory for `PG-Test`. All fifteen files in `CombatStudies` beside the executable enable the rapier, boarding axe, dagger, sabre and boarding pike. Each adds attack, guard, return and finish studies. The private source collection and generated display meshes stay out of Git. No account or online download is required to run the rehearsal.

## Choreography

The five guard shapes draw on [Zachary Wylde's 1711 backsword lesson](https://collegiuminarmis.com/wp-content/uploads/2012/12/wylde-backsword.pdf#page=1). The hand precedes the lead foot during the lunge, following [L'Abbat's fencing text, chapter III](https://www.gutenberg.org/files/12135/12135-h/12135-h.htm). The [1764 drill manual, page 9](https://cdn.muzzleloadingforum.com/attach/299/299589-DrillManualOf1764-2167044R.pdf#page=9) is a later comparison for musket support. These sources inform original game choreography. Timing, reach, camera and dramatic responses are artistic choices.

### Hands

Try the opening cut at quarter speed. Pause at the guard and switch outfits and weapon grades. Check the heel of the palm where the thumb meets the cuff, then follow the other hand through a shove. Compare a stock blow, a dropped weapon, a wrist grab, the two hip swaps and surrender.

The original blade contacts drive a second arm solve. For a blade, haft or broadside stock, the rehearsal evaluates the elbow, wrist and handle together at 49 points in the move. It includes the shoulder shift, head clearance and distance the elbow travels between poses. It chooses a continuous sequence of grip angles and interpolates it on the playback clock. Grip pressure rises before impact. The thumb and outer fingers separate at different times during a release. The off hand can brace, pinch, cup, seize or spread. All of this runs on the existing crew bones.

The pose studies in [Hand Posing Pirates](https://github.com/MephestoKhaan/HandPosing_Demo), [Godot XR Tools](https://github.com/GodotVR/godot-xr-tools) and [FPS Mode Godot](https://github.com/michel-adelino/fps-mode-godot) informed relative finger motion. [Godot OpenVR FPS](https://github.com/GodotVR/godot_openvr_fps) and [Veloren](https://github.com/veloren/veloren) provided whole-hand attachment and attack timing references. The game uses original grip positions and joint directions fitted to the crew. No external animation files or runtime dependencies are required.

## Cuffs and guards

Use **J** on Hanging, St George, Retreat and Protect casualty. Stop on the raised wrist and tilt below the hand. The bow turns around the line between hilt and point in these poses. The elbow and collar follow the grip. The cutlass, rapier and sabre have separate limits for rolling the hand inside the guard.

Compare the captain’s signet with the fleet cuffs. The lining gathers as the wrist bends, with additional room beside the musket butt. The rear hand opens wider for a cross guard. Follow both hip swaps and Recover weapon at quarter speed to see the fingers clear the bow. The camera may pass behind a sleeve, a partner or the deck. Orbit to expose the other side.

## Elbow and signet review

Watch **047** from the sword side, then orbit behind the free arm. The elbow stays out from the head as the torso leans. In **092 Chained parries** follow the attacking sailor's sword arm. The elbow stays beside the ribs as the point moves from the first catch to the second. In **093 Two blades** watch the third sailor draw back from the crossing. Press **T** twice for quarter speed. Pause and step in either direction with comma and period to compare the same pose.

On a captain wearing the signet, press **J** during the pistol whip and the musket return. The index finger carries the ring as the wrist turns clear of the wood. Inspect the inner edge of the band from below.

## Repeatable checks

Use separate writable working directories. Run a graphics player at 16:9 with the launch flags above and add `-motionCheck`. Repeat with `-motionCheck -motionRoster`. Both exit automatically after returning to the menu.

- The detailed pass samples each action at intervals of at most 1/60 s and checks each visible actor. Strike height has three samples where supported. The roster pass repeats 15 instants per entry and height on every lead outfit, rotating faces and grades. For all 816 combinations of outfit, face and weapon grade, use `-motionCheck -motionMatrix`. Optionally add `-motionGrade 0`, `-motionGrade 1` or `-motionGrade 2` to run one grade in a separate directory. Partners change with the lead. Each test uses the same grade on both sides.
- `PG-Test-fit.csv` records right and left reach fractions and minimum distances in metres from weapon centre lines to the head joint, chest joint, free hand and deck, plus ankle height. The free-hand distance excludes intentional two-handed grips. `PG-Test-crossings.csv` samples the centre lines at the intended meeting times. `PG-Test-lane.csv` records encroachment on walking clearances. Only the partner pushed against the mast or cannon may enter those margins.
- Add `-motionArms` to the detailed pass for a separate sweep at 360 Hz or finer. It samples both arms on each visible sailor at each supported height and all three weapon grades. `PG-Test-elbows.csv` uses the browser's one-based move numbers. It records the largest elbow step relative to the sailor, the largest change in that step vector and the phase of peak travel. The check flags a step of 30 mm or a change of 22 mm in one interval.
- All passes sample each available take. The fit file reports the limits across takes. The elbow and crossing files identify individual takes. The arm pass checks for two distinct contacts in Chained parries, keeps the attacking elbow below the shoulder and limits wrist bend and forearm proximity to the head. It compares 25 instants of every moving attack at each height and grade against the standing swing, checking the sprint thrust exception and deck clearance.
- The checks also exercise selecting a move, seeking, changing footwork, rigs and cameras while paused and running, replay and exit. Review the pictures under `Builds` at large and small sizes. These checks cannot prove cloth, scenery, hands or curved edges clear each other between every pair of samples.
- The log reports wrist deflection and distance from a middle finger joint to the grip axis on held blades and shafts. This catches detached hands and badly misplaced grips. The check uses bone landmarks and does not resolve individual triangles or cloth.
- The director still owns the feel review, dirty-fighting input, eligibility and interruption rules for finishers, and the consequences of going overboard. Actors reset at the end of a take. No voyage outcome follows.
