# Flintlock playtest

On foot, draw a pistol with **3**, **6** or **7**. Larger [pistol straps](pistol-straps.md) also open **8** and **0**. The same key puts it away. Left click fires at the centre dot. Hold right click to raise the pistol. Tap **R** once to reload. When armed, use **E** for stations, the chest and aimed repairs. Open **I** to check whether each pistol is loaded.

| Key | Item | Finish | [Icon](../Assets/Resources/ItemIcons) |
| --- | --- | --- | --- |
| 3 | Service pistol | Worn iron, plain brass and oiled hardwood | [Issue](../Assets/Resources/ItemIcons/Issue.png) |
| 6 | Fine pistol | Blued steel, brass bands and honey walnut | [Purchase](../Assets/Resources/ItemIcons/Purchase.png) |
| 7 | Officer’s pistol | Gold ornament on midnight blue and figured walnut | [Presentation](../Assets/Resources/ItemIcons/Presentation.png) |

## Decisions and test

Every player starts with one pistol slot and a [holster](red-jackal.md#inventory) that adds two more. The director chose **50 damage** per pistol shot against British sailors. Muskets deal **75** per shot. Neither weapon harms the Jackal’s players or hired crew. Each shot requires a free manual reload of **15 seconds for pistols** or **12 seconds for muskets**. All three finishes share their weapon’s timing. The paper cartridge is visual and consumes no inventory ammunition. Player rounds fly up to 100 m. Pistols launch at 350 m/s and muskets at 450 m/s. Allow for gravity, air resistance and the motion of both ships. Aiming a pistol narrows its spread from 0.65° to 0.30°. Muskets use 0.14°. These are half-angles. Grades share the same handling.

The server spends the loaded round and reports the muzzle once. On each physics step it checks the distance the ball actually travelled against cover and sailors. Only the first contact can wound. Changing weapons during flight leaves the round in play. The opening volleys and boarding guard use the same flight model with their own accuracy, damage and range.

The server owns the selected slot, loaded state, reload and hit. Use matching protocol 57 builds on the server and all clients.

1. Try the water over the rail, the nearest cannon barrel and the mast. Look for spray, sparks and splinters. Check that ship and crew remain unharmed.
2. Click twice, start a reload and switch weapons. The first pistol should still be empty when you switch back. Finish a reload and fire again.
3. Put an empty pistol in the sea chest, then take it back. It should still need a reload. In co-op, check the other player's hand and muzzle flash.
4. Use `-solo -pistolTest` for the scripted checks and camera captures. For co-op run a fresh server, then two clients with `-connect 127.0.0.1 -pistolTest`. Run `-inventoryTest` and `-cannonTest` separately. Each test exits on completion.

## Reading your shots

After the smoke clears, look for a dark hole with a chipped rim in timber, broken threads on canvas or a bright-edged dent in metal. Both pistols and muskets leave marks. Aim at a plank, switch weapons and compare the two strikes. The musket leaves a slightly wider mark. Water only splashes and a hit on a sailor uses the wound described below.

The server sends the actual contact in the struck ship's frame with the impact. A dent on one of your own guns follows the barrel as it turns. Broken cover and replacement ships lose their marks. These visual marks do not open leaks, cut sail panels or change collision. Each viewer keeps the latest 48 impacts from player firearms during the voyage. A late join starts with a clean view of these cosmetic marks.

For the camera check, run `-solo -pistolTest -impactStudy -mooredDrill -classicPatrol`. Repeat with the same drill flags on a local server and both clients. One sailor fires while both clients check the deck, gun and rolling target. Compare their local contact coordinates in the logs and the gameplay and detail captures in each Builds folder.

## Confirming a hit

[Spray and hit marker](handgun-hit.png) · [Stain and bullet hole after the smoke clears](handgun-wound.png)

Launch with `-solo -bayonetDrill`. Draw a pistol with **3** and aim at the practice sailor on the upper deck. Fire once and move closer as the smoke clears. Look for a brief spray and a small hole in a dark stain that follows the sailor as they turn. Draw a fresh pistol with **6** for the second hit. The practice sailor returns clean after ten seconds when the deck is clear. In normal play, defeated British crew stay out until their ship is replaced.

Only the shooter sees four short strokes around the dot, timed to the flash after the server confirms a character hit. Cover, the water, an empty gun and a miss give no confirmation. A bayonet can draw blood without making a bullet hole. The director chose the brief spray and lasting stain and kept the white marker after seeing it through the smoke. The hole is a visual puncture on the skin or clothing. It does not change collision geometry.

The authority stores a [position and bearing](../Assets/Scripts/CharacterHealth.cs) with health, so later snapshots carry the mark without replaying the impact. At 100 health a sailor can survive only one bullet. [ShotWound](../Assets/Shipwright/ShotWound.cs) projects onto the nearest surface on one of the three readable British models. It reuses the local bone weights and applies a [procedural stain](../Assets/Gunnery/Resources/ShotWound.shader). The existing capsule determines hits, so a grazing shot or a moving arm can place the mark slightly away from the aim point. The droplets reuse the firearm effects mesh. No outside art or audio was added.

Run `-solo -hitTest` to check cover, damage, a miss, the marker, a finishing shot and respawn. With graphics, add `-allFrames` to capture the shot and approach.

For a shared wound, one grunt per listener and a shooter-only marker, use `-hitTest -classicPatrol -riflemanTest` on a fresh [loopback server and two local clients](shared-voyages.md#repeatable-checks). The pistol drill expects the players on the same deck. The [shared-deck test list](../Assets/Scripts/SharedFleet.cs) currently omits `-hitTest` on its own. Adding `-riflemanTest` selects that setup. The rifleman exercise itself only runs in solo play.

## Hit reactions and falls

[First hit](sailor-stagger.png) · [Knees buckling from the side](sailor-fall.png) · [Resting on deck](sailor-down.png)

In `-solo -bayonetDrill`, press **3** and left-click the practice sailor. Watch for the struck shoulder to pull back, the sailor to fold toward the wound and a boot to step out for balance. After two seconds, press **6** and fire again. Follow the knees, hips and shoulders down. Move around the body. It should stay on the planks until the sailor respawns. Stand clear of the spawn point to let the new sailor appear.

The director asked for a stronger flinch and faster knee buckle after seeing the first pass. The [animation](../Assets/Shipwright/Falling.cs) starts from the sailor’s current pose and checks the deck for space to fall. The shot direction and the existing health and reaction clocks drive the pose. The stagger is visual and keeps the same hit capsule and damage rules. Bodies move with their ship and stop animating once they settle. The fall is posed for a level deck, so a limb may overlap a fitting or a step in tight quarters.

Run `-solo -fallTest` for two shots, recovery, the lasting wound, movement through the fallen sailor and a clean respawn. Add `-allFrames -sideView` to capture both angles at 30 fps. Use the [health drill](red-jackal.md#verification) to check hired crew, remote players and the replacement British watch.

## Firing and reloading

Try `-solo -reloadDrill` for two 18-second passes on deck. The shipwright at right trades pistol and musket roles with the opposing watch. Esc closes the rehearsal. The shipwright demonstrates the player pose on the hired rig. Normal orders and equipment are unchanged. Use `-solo -reloadFit` to check both actors over 1,080 frames. Add `-allFrames -soundCheck` for a 30 fps sequence and the game mix.

The [1764 drill](https://www.battlefields.org/learn/primary-sources/manual-exercise-ordered-his-majesty-1764) describes drawing the long rod halfway, changing grip and completing the draw before turning it. The [Delahaye pistol of 1705–10](https://www.rijksmuseum.nl/en/collection/object/Militair-vuursteenpistool--44a9554abe442a8a83b84d8b197ae13e) has a brass cap on its rod. The distinct pause, secondary tap and framing are animation choices. The original 15 and 12 second clocks still govern when the weapons can fire.

[Pistol flash](flintlock-flash.png) · [Musket held between the arms](musket-lock.png) · [Turning the ramrod](musket-ramrod.png)

Watch the finger and trigger, the flint striking the steel and the little flash beside the pan. The barrel flash and kick follow. The muzzle flash and the hit now arrive separately. The smoke starts along the barrel and drifts independently of where you look. Try turning away and back, or shooting while underway. The [muskets](muskets.md) have a larger cloud. Try interrupting a reload with a thrust while the ramrod is out. The rod should return to the gun and the chamber should stay empty.

The [National Park Service drill](https://www.nps.gov/paal/planyourvisit/musket-drill.htm) informed the half-cock, cartridge, pan, muzzle and ramrod motions. It describes a later drill. The animation borrows its sequence for these earlier guns. [Charleston Museum’s pistol](https://www.charlestonmuseum.org/research/collection/flintlock-pistol/1E489930-3996-404C-844D-632861737499) illustrates a wooden rod under the barrel. The [Smithsonian](https://americanhistory.si.edu/collections/object/nmah_316227) describes the action of the flint and frizzen. The [U.S. Army’s historical account](https://history.army.mil/Revwar250/Continental-Soldier/tactics/tactics/tactics/) describes the white smoke. The timing, density and breeze are game tuning. No museum assets ship with the game.

The director kept the smoke density after reviewing both guns. The cloud fades over 2.8 seconds. Each shot reuses the same mesh with 14 smoke puffs for a pistol or 19 for a musket.

Run `-solo -pistolTest -actionClip` with graphics for sampled gameplay frames in Builds. Add `-allFrames` for 30 fps. Use `-solo -pistolTest -powderFrames` separately to repeat the musket effects once per second. After warmup this diagnostic renders 600 pairs of identical views, alternately drawing the powder mesh first or last. Each sample includes rendering at 1280 × 720 and a blocking pixel readback. The comparison measures the cost of drawing the mesh. It excludes simulation and mesh updates.

As the barrel comes up, watch the supporting palm slide along the stock. The loading fingers close around the paper, release it and take the rod. Look for the torn lip, falling grains, cupped brass tip and second grip on the long rod. The pan and barrel get separate pours. The short pistol rod comes out in one pull.

Watch the thumb as the rod reverses. It travels with the cap through the half turn. The wrist stays in line with the moving elbow. During a change of grip, the outer fingers loosen while the index finger guides the shaft. On the musket, the rod should pause while the hand slides. Check both the loading and return turns from either player's view.

The director asked for a heavier, more deliberate pistol after the first playback. Watch the wrist lead the lift. The muzzle dips against the closed hand, holds for about a quarter of a second and follows the draw. On the musket, look down the stock while priming. The guard and butt should stay clear of the left sleeve. Once the rod is stowed, watch the right hand come back around the barrel to the lock. The gameplay drill samples both forearms against each other, the opposite palm and the musket every frame. It uses rounded bounds, so also check the cuffs and fingers in the recording.

The [Unity importer](../Assets/Editor/FirearmRig.cs) separates the original moving parts and adds the brass ferrule to the close rod mesh. It bakes [loading hand poses](../Assets/Editor/LoadingHands.bytes) and [trigger hand detail](../Assets/Editor/TriggerHand.bytes) into the project's existing meshes. The loading hand blends between an open reach, a thumb and index pinch and a closed rod grip. Wrist weights let the cuff point toward the elbow while the finger pads stay on the object.

The tables are original project work derived from the crew hand. To regenerate after a model change, run [ExportLoadingHands.py](../Tools/ExportLoadingHands.py) with Blender 5.3 in background mode once on `BritishMuskets.blend` and once on `Flintlocks.blend`. It edits the control points in memory. Close without saving either study. Check both detail levels after a mesh change.

The exporter checks the four curled pads against the wood at both subdivision levels. The gameplay capture logs the maximum distance and angle between the moving grip and ramrod from draw to stow. It fails if the grip leaves the axis by 1 mm or tilts by 0.1 degrees. Inspect the wrist and elbow in the clip as well. The measurements test alignment and leave room for the fingers to slide along the shaft.

[FirearmReload.cs](../Assets/Scripts/FirearmReload.cs) generates the cartridge and drives the movement. It interpolates between crew updates for display. The server still controls the reload. Use the shared `ReloadBeat` timings for the pours, rod and matching sounds. Ammunition requirements remain deferred.

## Firearm sound

The director chose a natural close reload with the paper tear and ramrod clear between shots, then kept the balance after hearing the in-game mix. The pistol has a short crack. The musket has a deeper report and a longer tail. Listen for the trigger, strike and report in quick succession. The blast starts about 52 ms into each recording to match the flash.

[FirearmSound.cs](../Assets/Scripts/FirearmSound.cs) follows the same reload progress as the visible hand. It plays 14 cues, stretching slides and powder pours to fit each gun. Holster mid-stroke or thrust with an empty musket. The reload falls silent, and any previous shot can finish ringing out. Listen to a second player nearby and across the deck. Their sounds come from the gun and the report carries farther than the handling.

With graphics and stereo sound, add `-soundCheck` to `-solo -pistolTest -actionClip` to record Unity's mix. Add `-allFrames` for a matching image sequence. The test writes interleaved 32-bit float PCM to the working directory with the sample rate and channel count in the filename. It checks the solo peak and leaves time for the last echo. Run `-musketTest` solo and on two connected graphical clients to check cancellation and the other sailor's ramrod.

The [21 mono WAV files](../Assets/Resources/FlintlockAudio) were edited for this game from five original OpenAI Sound effects generated by Codex. The sources were the pistol, musket, lock, cartridge and ramrod. Edits include cutting, fades, layering both reports with mechanical clicks, timing, levels and softening the wooden rod. The WAVs use Git LFS. No external recordings or separate public licence are included.

## Wound and landing sounds

In `-solo -bayonetDrill`, press **3** and fire at the nearby practice sailor. Listen for a short reaction as he pulls back. Wait for him to recover. Press **6** and shoot again. Listen for a breath or a few words as he falls. You should hear a muted knee or hip knock and a heavier thump as he settles on the planks. Try `-riflemanDrill` for the musket-bearing sailor. In a normal voyage listen to a shot on the nearest British vessel. Voices carry farther than the wooden impacts and both fade with distance. A miss or a sailor ducking at a near miss should stay quiet.

The director wanted more varied reactions on deck. Pirates and British sailors each have 18 short hits and Spanish sailors have 19. Each crew has eight falls. The [voice rotation](deck-audio.md#crew-voices) mixes short gasps, grunts, cries and curses. Each reaction starts just after the crack of the shot.

The [client](../Assets/Scripts/SailorAudio.cs) compares consecutive health states and follows the same contact times as the fall animation. It skips past events when a sailor first comes into view. A small pool plays spatial clips at the affected sailor, with the listener’s own reactions centred. This uses the existing shared snapshots and adds no messages or damage rules.

The [crew voices](deck-audio.md#crew-voices) use ElevenLabs performances. The wooden impacts use OpenAI Sound. Both are mono 48 kHz clips and lose volume and fine detail with distance. Beyond ten metres they follow the same sound travel time as the cannons. Gun reports are unchanged.

Run `-solo -fallTest -soundMix` with graphics to record the listener output in `Sailors-<sample rate>-<channels>.f32` as interleaved floats. Add `-allFrames` for the gameplay frames. Add `-soundRange` to record three isolated reactions in `Distance-<sample rate>-<channels>.f32`. Listen straight ahead, to the right farther along the deck and to the left across the water. Keep playback gain fixed between all three hits.

Run `-solo -healthTest -soundMix` to hear the local player and a hire take cannon hits in `Pirates-<sample rate>-<channels>.f32`. Use `-healthTest -classicPatrol` on a fresh local server and two graphical clients to check shared cannon hits and falls. The practice target respawns. Players and hired pirates stay down until [revived with rum](red-jackal.md#rum-revival).

## Art

Codex made the pistol meshes, grain and ornament for Pirate Game. The grip adapts the project's crew hand. The [inventory icons](item-icons.md) use transparent 1024 × 1024 renders of the three pistol grades. The full models are for the local camera and the lighter copies are for other sailors.

The reference studies used Rijksmuseum objects NG-2002-23-139, NG-2002-23-135-A and NG-2002-23-136, plus The Met 1990.114.2. No museum imagery or external assets ship with the game. The art is for this project, with no separate public licence granted.

The [Blender exporter](../Tools/ExportPistols.py) uses the separate original study folder containing `Flintlocks.blend` and `Models/*-Light.glb`. Building the game only needs the exported assets and Git LFS. To regenerate in a working copy, run Blender 5.3 from the repository root with `blender -b --factory-startup --python-exit-code 1 -P Tools/ExportPistols.py -- path/to/Flintlocks`. This updates the model assets and writes icon studies to `Builds/ItemIconStudies`. The approved inventory PNGs stay in place. Keep the Unity metadata.
