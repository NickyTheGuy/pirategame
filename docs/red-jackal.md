# Red Jackal deck and cannons

Use the Bootstrap scene or the Windows client, then choose **Single Player**. The player starts between the aft guns and the steps. Turn around to climb to the wheel. To go below, walk forward around the mast to either side of the hatch. Drop into the opening near the mast or walk down from the bow end. Go around the mast post to reach the workbench. Walk up the stairs toward the bow to return. Jumping is limited to the upper deck because of the overhead beams.

## Sprinting

Hold **Shift** while moving on foot to sprint in solo or co-op. Release it to walk. Sprint lasts as long as you hold it and raises speed from 4.5 to 6.3 m/s. You cannot sprint while carrying a crate or chest. In the inventory, Shift still moves one item.

Try `-solo -boardingDrill` and press **G**. Hires run to the chains and across the plank. Defenders rush into position. Both sides slow down for close combat. Gun crews run to battle stations and hires hurry to leaks and bailing jobs. Routine patrols, hauling loot and the time spent doing each job stay the same.

![Two hired pirates crossing the boarding plank under musket fire](crew-sprint.png)

## Crouching

Hold **Left Ctrl** on foot to duck 48 cm and move at half walking speed (2.25 m/s). Release to stand. Crouch takes priority over sprint and blocks jumping. You can still aim, fire and reload. Use solid cover. Musket and cannon shots can pass overhead, but exposed body parts can still be hit. Check that the muzzle clears the cover before firing.

Free hired hands duck and move low toward their safer lookout when a shot passes close or wood splinters nearby. They rise when the danger passes. Repairs, gun orders and boarding take priority.

![A crouched player sights a pistol behind the aft cannon as a hired sailor ducks by the rail](player-crouch.png)

## Inventory

Press **I** on foot. Each sailor has ten pack spaces, four clothing spaces and five accessory spaces. Drag the pirate to turn the view. The [wardrobe](wardrobe.md) uses the same clothes here and on deck. Press **9** to manage pirates you hired. Their slots follow the same rules as yours. Hires bring a service cutlass, a loaded service pistol and clothing for their specialty. Their boarding routines remain unchanged.

| Key | Accepts | Starting item |
| --- | --- | --- |
| 1, 2 | Tool or rum | Spyglass, lantern |
| 3 | Pistol | Service pistol |
| 4 | Rifle | Service musket |
| 5 | Melee weapon | Service cutlass |
| 6, 7 | Pistols in the starting double sling | Fine pistol, officer’s pistol |
| 8, 0 | Third and fourth slots on larger [pistol straps](pistol-straps.md) | Available in the strap drill |

Select an item and press a matching number to assign it. On deck, press the number to draw or stow. To take off the holster, move both extra pistols to the pack or armory first. Right-click the holster in personal inventory to stow it. The last two keys disappear. Put it in any accessory space to bring back both empty keys. One holster can be worn at a time. Each [pistol](flintlocks.md) keeps its own loaded state, even when moved.

[Starting equipment](equipment.png) · [Holster and spare pistols in the pack](holster-off.png) · [Hotbar on deck](equipment-bar.png)

Press **1** to hold the spyglass in your right hand. Your crewmates can see it there before you raise it and after you lower it. Hold **right click** to [raise it to your eye](spyglass-raise.png). The gold eyepiece expands into the rim of the [magnified view](spyglass-look.png). Release to lower it back into view. Press **1** again to put it away.

Press **2** to carry the lit lantern. To equip the hammer, press **I**, select the hammer in your pack and press **1** or **2**. Close the inventory and press that number to draw it. Press the same number again to put it away. You and other players can see both tools in hand, including the lantern’s moving light. The hammer takes one pack space at the start of a voyage.

The compass starts in the first pack space. Select it and press **1** or **2**, then use that number on deck to draw or stow it. The case rests in your right palm with your thumb on the right and fingers around the opposite rim. The red tip points north. When you face east it points left. The number beside Compass shows the direction you face, measured clockwise from north. Looking up or down leaves that bearing unchanged. Crewmates and sailors on nearby ships can also see the compass in your hand.

You can still hold **E** on a breach to repair it with any item selected. The working hands take over during a repair or while bailing with **Q**. Your selected tool returns when the work ends.

For a multiplayer check, run a fresh server and two graphical clients with `-heldToolTest`. Look for `Network held tool test passed` on both clients. Compare `Compass.png`, `Lantern.png` and `Hammer.png` in each client’s Builds directory. The observer’s `CompassGrip.png`, `CompassSide.png` and `CompassArm.png` show the right hand, the case sitting on the palm and the full arm. Run `-solo -compassTest` to check the four cardinal directions, independent ship and sailor turns, steep views and crossing north. The `Compass` shot in `-voyageFilm` turns from west through north to east. Run `-solo -damageTest` to check the handoff during repairs and bailing.

With a pistol drawn, hold **right click** to aim and use **left click** for a single shot. Tap **R** to reload for free. Pistols deal 50 damage to British sailors. The [three muskets](muskets.md) in the shared chest damage British sailors with aimed shots or bayonet thrusts. The [three cutlasses](cutlasses.md) in the first armory row swing with left click. While a weapon is drawn, use **E** for interactions and aimed repairs.

The shared sea chest sits on the starboard side just forward of the stairs. Look at it and use **E** or left-click. Move items by dragging or by clicking two slots. Right-click for a quick transfer, or to equip and stow gear when only the pack is open. Hold **Shift** to move one item. Press **I** or **Esc** to close. Solo pauses while open. A co-op voyage continues.

Every ship has **106 General slots**. The first page holds 60 and the second holds 46. Use the chevrons beside **General** or the mouse wheel to change pages. To move an item between pages, click the item, turn the page and click the destination. The cargo hold adds eight spaces to the second page for **114 total**. Move excess cargo out before removing the hold.

The **Armory** has two rows of nine slots. It holds all nine weapon grades, the spyglass, hammer, lantern and compass, and all four [pistol slings](pistol-straps.md) with one space left. Store garments, ornaments, rum and valuables in **General**. Cannonballs and repair materials keep their dedicated slots.

![Planks and linen in the Jackal’s sea chest](equipment-chest.png)

| Ship | Armory | Cannonballs | Repairs | General |
| --- | ---: | ---: | ---: | ---: |
| Red Jackal | 18 | 2 | 2 | 106 |
| British patrol brig | 18 | 3 | 0 | 106 |
| British heavy brig | 18 | 4 | 0 | 106 |
| British brigantine | 18 | 5 | 0 | 106 |

A fresh Jackal carries **20 planks**, **20 linen** and **8 bottles of rum** in its stores. The two **Repairs** slots each accept only the pictured material. Right-click a stack in your pack to stow it in the matching slot first. If that slot is full, use **General** for spares. The director chose to show each stack’s count in the chest and the combined totals on **Tab**.

Cannonballs stack to 50, valuables to 20 and gear takes one slot per piece. Firing still uses unlimited ammunition. Each British hull has independent stores, replenished on replacement.

After [boarding](boarding.md), bring the [sealed cargo](cargo.md) across to the dedicated rack in the starter hold. Inspect a racked container to take goods into your pack. Break down an empty crate for two planks or a small chest for one. Planks go into the pack first, then the sea chest. Hires bring deck cargo down to open berths. The rack is independent of the sea chest and its upgrades. The enemy’s other stores stay inaccessible.

Starter items are playtest values. Inventories last for the voyage. A disconnect discards the departing sailor’s pack and equipment, so stow anything the crew should keep. The server checks who owns the pack, distance to the chest, slot types and revisions on each transfer. Run `-solo -inventoryTest` for clothing fit, holster removal, storage, UI and refits. Run a local server and two clients with `-inventoryTest` for a staged race to take and return the same cutlass. Both sailors test removing a loaded holster, emptying it, restoring the keys and trying a locked key. They then try to patch two holes with one plank in **General**. Check that only one closes until one sailor puts the rest of the planks back.

## Coordinates and gameplay

The weather deck is the reference plane. Dimensions are in metres with the mast at the origin, +X starboard, +Z bow and +Y up. Hull length is 19 and beam is 5.70. The helm platform is at +0.45 and the hold floor is at -2.32. The wheel controls a persistent rudder and four sail settings. All four stations use the textured DeckCannon prefab in play and in the Shipwright. Look at a nearby free gun for the hand cursor and press E or left-click to take it. Press E to leave. The hold has one workshop position.

The client sends move direction, yaw and action bits. Offline play and the dedicated server both run DeckLayout.Motion. The same gravity and stair slope apply to both. You can stop and reverse on the stairs. Clients receive positions as before. Run matching clients and servers for the new deck and actions.

## Helm

Look at the wheel from the raised stern deck. Take it with E or left click, then tap W twice for half sail. Hold D briefly and release. The turn continues even if you press E to walk away. Another sailor can take over, inherit the wheel angle and hold Space to straighten it. Release Space early to keep a smaller turn. Tap S twice from half sail to furl and coast. Orbit with the mouse. Camera distance follows speed.

Press **0** at the wheel to drop anchor at half sail, quarter sail or with sails furled. From full sail, tap **S** and wait for the canvas to reach half before pressing **0**. An early press is ignored. Listen for the chain and look for the anchor beside the rudder dial. The ship brakes, then holds position and heading as the waves roll under it. You can leave the helm or disconnect. The next pilot can press **0** again to raise the anchor. The sails stay where the crew set them, so the ship gets underway if canvas is up. The number row and keypad both work.

Swing the camera around to the bow. [Both anchors drop together](bow-anchors.jpg), leaving chains running into the water. The crew can watch from the rail. Press **0** during a drop to haul them straight back up. The British practice ships have their anchors down and the moving patrol carries theirs at the bow.

Only the pilot sees the small dial at bottom right. Hold A for [port](helm-port.png) (red, left) or D for [starboard](helm-starboard.png) (green, right). The needle shows the rudder setting, even when the ship is stopped. Look forward from [behind the stern](rudder-port.png) to see the trailing edge swing the same way. Hold Space to bring the blade and needle back to centre. Everyone can see the blades move. The British patrol steers with its turns and the anchored brig stays centred.

Compare a full-lock turn at half sail with one at full sail using the striped channel markers. They are temporary, fixed, non-solid reference points. The bow rises and falls over travelling swells. Turn broadside to feel the roll. The chase view follows the horizon, walking compensates for part of the tilt and gun sights stay aligned with the moving barrels. Use [Shift+D](wind-and-sea.md) to try the same turn in light air and a strong wind. The starting crosswind leaves the opening straight run unchanged. Wind changes drive with heading, while the swell controls the hull’s attitude.

The authority samples both sides of nine hull sections each tick and shares the resulting heave, pitch, roll, rates and wave time. Walking stays in deck coordinates. The client draws the displaced surface and all six patrol hulls in that frame. [Bow spray and deck wash](hull-entry.md) are cosmetic. Breaches still determine how much water enters the hold.

## Shipwright

Press B in Singleplayer while away from the gun controls. Choose a marker or a slot below the inspection model. Drag to orbit, scroll to zoom and right-drag to pan. Select a fitting or Remove, then Apply refit. Revert clears the draft. B or Esc closes the panel. A draft stays available when you reopen it. A new voyage resets the loadout.

Each of the four deck guns can be fitted independently. Removing one opens its walking space and disables gunnery there. Stand clear of an empty bay before reinstalling its equipment. The starter sloop has a single port-side bay below deck. Swap the workshop for pumps, infirmary, galley, powder room or cargo hold. The workshop cuts a patch from four seconds to three. Pumps clear 14 L per stroke instead of 10 L. The powder room shortens reload from 12 to 9.6 seconds. Sail changes and gun sizes appear aboard. The remaining performance and crew effects are planning values for future systems. Multiplayer keeps its shared starting loadout.

The inspection panel renders the imported hull and fitted meshes. The below-deck view cuts through the starboard side to show the same equipment that appears in the world. Tools/JackalFittings.py contains the original Blender 5.3 source for the five additional modules, built for this project with the Red Jackal geometry helpers. The original workshop is part of the hull asset. Keep the shared Socket_Refit_01 pivot and the JackalPaint material names when exporting.

## Hired crew

On foot, press **B** and choose **Crew**. Multiplayer opens the crew panel directly. A vessel can hire two pirates across the whole voyage, in addition to the human players. Select an offer, hire and choose an order. Return to **Hire crew** for the second berth. Use **Aboard** to change orders or dismiss someone. Close with **B** or **Esc**. In solo the ship waits while the panel is open. The co-op server keeps running and any player can manage the shared roster.

- **Damage control** sends the pirate down the stairs to patch hull damage and bail water. Press **H** on foot to try a leak in solo. Co-op practice hits require a server launched with `-repairPreview`.
- **Fire** chooses a free cannon by travel time, reload and where the brig will be when the hire arrives. [The gunner](crew-gunner.png) turns the barrel, leads moving targets and keeps tracking through reloads. Paired guns start three hull sections apart. Each gun shifts its aim along the planking and varies its height after each shot. The crew can use nearby exposed wood when a wave or a hole blocks the preferred shot. They try intact canvas when the hull is out of reach. Ordinary limits and shot spread still apply.
- A brief roll out of view keeps the gunner at their post. A sustained better shot can draw them to another gun after reload. If a player takes a gun before the hire arrives, the hire looks for another. Turn broadside if no gun can bear.
- **Stand by** is the starting order. It releases a station or unfinished patch and sends the hire back on deck. Completed work and shots in flight remain. Idle hands walk their side of the hatch and scan the water. A new assignment takes priority.

### Crews under fire

Hire two sailors and leave one on **Stand by**. Fire a flintlock close to the idle hand, then give the other **Fire**. Watch the gunner sight along the barrel, brace, bend to load and heave the carriage forward. Turn toward the patrol at half sail to see the British gunners cross to the engaged side. At anchor, their crews walk the deck and react to shots but never open fire.

Both crews glance toward gunfire, [duck and move clear of close shots](crew-duck.png) when free. Look for a raised forearm, bent knees and a longer recoil pose. A working sailor can flinch without losing the job or delaying the next shot. A direct cannon hit still interrupts work.

Watch the sailors beside a plank when a cannonball hits [the Jackal](crew-splinters.png) or [a British brig](british-splinters.png). Within about three metres, free hands duck and cover their faces. A little farther out, up to about five metres, they flinch and turn away. Gunners keep their grip during the stroke and riflemen tuck behind the stock. Splinters cause no extra damage. The server measures distance from the hit on that ship and sends the reaction with the sailor’s pose.

On both ships, the gun rolls in and levels as the gunner steps around the wheels. The gunner seats the ball and opens both hands. [Fingers and thumbs close around the rammer](british-grip.png) before it lifts. The gunner pushes, draws back about 24 cm for a [second tamp](crew-ramrod.png), withdraws the rammer and opens both hands to let go. The gun returns to the tracked aim. The full reload takes 12 seconds, or 9.6 seconds with the powder room in solo play. Players keep control of their own sights when they take a gun.

The server sends positions, facing and reactions with the watch snapshots. Aim previews have no effect. The short walks, stance clearance and reaction distances are first-pass tuning. One gunner still serves the smallest British battery, alternating between the two carriages on a side. The broadside can continue while the sailor is crossing.

All four hire types can perform either job. The physician automatically tends fallen crewmates using [rum from the sea chest](#rum-revival).

## Character health

Each player, hire and British sailor starts with 100 health. **Tab** shows your health, and the gauge stays visible while wounded. Living sailors block movement on the same deck. Cannonballs stop on the first sailor or solid ship part they hit. The same deck-relative capsule follows a sailor at the wheel, at a gun or on the stairs. Aiming and the optional shot guide cause no damage.

The director chose 90 damage per direct hit. Survivors lose their station, slide up to 2 m in the shot’s direction and cannot act for 2.5 seconds. The injured player’s view blurs. Rails, fittings and other sailors can shorten the slide. A direct hit at 90 health or less brings the sailor down. Players and hires stay down until revived. Players keep their pack, and hires resume their orders. A released wheel keeps its setting. There is no passive healing.

Compare the gameplay camera [during the stun](health-stunned.png) and [after recovery](health-recovered.png) in the solo health drill.

Fallen sailors remain on deck. You can walk and shoot past them. The view drops with the local player. Other players see the sailor fall. See [hit reactions and falls](flintlocks.md#hit-reactions-and-falls) for the pistol drill.

Try the port aft gun at spawn. Aim just above the near rail at the gunner aft of the mast on the 21 m brig. The moored crews are targets for practice. To see a change in return fire, take the wheel and tap **W** twice to meet the moving patrol. Its smallest ship has one gunner for both sides. On the larger ships each gunner serves the port and starboard guns at their post. A disabled gunner stops only those guns. Shots already in flight continue. The director chose to keep dead British sailors out until their ship is replaced. The captain and shipwright have no separate combat orders yet.

### Rum revival

Open the sea chest just forward of the stairs below deck. Move rum from **General** into your pack. Hold **Shift** on drop to take a single bottle. Select it in the pack and press **1** or **2** to swap it into that hotbar slot. Close the chest, then press the same number again to draw it. Replenish the supply from [rum crates](cargo.md).

Stand near the head of a fallen player or hired pirate, aim at them and hold **E** or **left click**. Keep still through the pour and slap. The sailor opens their eyes at five seconds and recovers **50 of 100 health** in place. One bottle leaves the drawn stack. Releasing early, looking away, moving or putting the bottle away cancels the attempt without spending rum. British sailors and stunned survivors cannot be treated.

A standing **physician** automatically approaches a fallen friendly, including the other hire, and uses one bottle from the Jackal’s sea chest on completion. Leave rum there for them. Only one rescuer can treat the same sailor at once. If all players go down, they need a standing physician and rum left in the chest. A physician carrying loot or laying a boarding plank finishes that job before tending the crew. In solo, use **Esc** to leave the voyage if stranded. The five seconds are fixed across all fittings and traits.

Listen for the bottle glug as the stream starts and a single smack when the palm meets the cheek. On a successful revival the player giving aid shouts **“Up, fool!”** A hired physician says **“Got you, Cap’!”** after saving a player and stays quiet after saving another hire. Nearby shipmates hear the sounds from the rescuer. Looking away mid-pour cuts the stream short.

Try `-solo -reviveDrill` for a fallen hire and two bottles already transferred to your pack. Press **I**, select the rum, press **2**, close with **I** and press **2** to draw. Run `-solo -reviveTest` for the hotbar, interruption, repeat and last bottle checks. Add `-filmRevive` to save frames under Builds and verify the slap starts on the contact frame with its peak in the first 3 ms. Run `-solo -physicianTest` for ship supplies, hired and human casualties and an incapacitated physician. Run `-reviveTest` on a fresh local server and both clients for a contested rescue followed by a player revival. Each graphical client checks for one slap and one call per player rescue.

Codex created the [pour and slap](../Assets/Resources/ReviveAudio) for Pirate Game with OpenAI Sound. They layer pitch-shifted copies of original effects. Trimming the slap’s lead-in puts the loudest part about 1.4 ms after the palm lands. The [crew voices](deck-audio.md#crew-voices) include three ElevenLabs takes for each rescue line.

The [shipboard argument](https://www.youtube.com/watch?v=uhSwCDBV_4E&t=93s), [PirateMatt](https://freesound.org/people/qalba4j/sounds/401931/) and [Wayne’s pirate shout](https://freesound.org/people/wayneoutthere/sounds/353135/) served as listening references only for the original pass. No external recordings or private continuation files are included. No separate public asset licence has been granted.

![The rescuer holds the rum bottle and slaps a fallen sailor on the cheek](red-jackal-revive.png)

## Damage control

An ordinary hole costs **one plank** and a critical breach costs **three planks**. Restoring a sail costs **one linen**. Players and hired hands draw from the reserved stack first, then from matching stacks on either page of **General**. Private packs and unopened cargo are out of reach. Stopping partway through a plank costs nothing. Completed planks stay in place. Each repair stops when its own material runs out. Hired hands on damage control can still bail and resume patching when planks return.

To try a shortage, take all the planks into your pack and stage a hit. The zero beside the plank icon at the damaged station shows the shortage. Stow one plank and patch the hole. For more supplies, open [naval stores or break down empty containers](cargo.md) at the rack, then stow the materials in the sea chest.

In Singleplayer, **H** starts practice damage beside the mast on the starboard side. Each press advances the [Developer Options](wind-and-sea.md) slider, even at the helm. The first six hits open individual sections. The next six widen them in the same order. After 12, **H** cycles back to 1. Unchecking **Simulate Ship Damage** or using reset while it is checked restores the entire hull and drains the hold. Hold **Tab** for section health and bilge level. A small six-section diagram appears automatically during damage or flooding. Port is left when facing the bow.

1. Go below through the hatch. Follow the rushing water to the damaged section. To reach either aft section, use the centre aisle between the refit bay and prize rack, then turn toward the hole. To watch the first opening widen, set **Damage** to 6, stand by the first leak and press **H**. Wood chips fly into the hold. All six sections now need attention. As the water rises inside, the jet travels a shorter distance before it hits the surface. One patch still seals the opening.
2. Aim at a nearby hole below deck and hold **E** or the **left mouse button**. The boards stay on that opening. Switching holes, releasing the key, climbing, leaving reach or another strike in that section interrupts work. Hold **R** at the section’s station for the lowest remaining hole, including inaccessible hits. Hired crew use the same lowest-first order. The planks remain weak and water already aboard stays in the hold.
3. Look for two boards nailed over a tarred backing when the patch is complete. Hold **Q** anywhere below deck to bail. One sailor can bail while another patches. The pump room improves every completed stroke. Other rooms retain the basic bucket.

Each side has aft, middle and forward sections worth 100 health each. Hits that bring a section to 60 or lower open a hole or widen an existing one. A hit on a patch can reopen it. A square waterline hit can penetrate fresh wood. A practice hit deals 55 damage. Even a section at 0% can stay dry if all its holes are high. Each separate opening stays on its own planks and needs its own patch. The waves at each actual impact determine whether water enters. Flow starts at the bottom lip and scales with the submerged area. A half-covered opening admits 0.625 L/s and a fully covered one admits 1.25 L/s. A single fully submerged hole fills the 100 L hold in 80 seconds. Crests can wash through higher holes as the hull rolls and settles. Both ships list slightly with uneven damage. Above half full, speed and turning power gradually fall by up to 25%. Bailing restores both. A dry hull stays afloat even at zero strength. Only a full hold ends the voyage. Return to the main menu with **Esc**. On the server the next crew gets a new hull once everyone has left a lost ship.

### Critical cannon hits

Aim square to the hull where the waves meet the planks. A hit within 35 cm above or below the local wave with at least 82% of muzzle speed directed into the hull tears a critical opening. The server uses the contact time and the struck plank's normal. The rule applies to both sides. High and glancing hits keep their usual penetration rules. Section damage is unchanged. Patrol guns divide their aim along your hull and shift after firing. Their estimates, the ship’s motion and shot spread can still send a ball into the sea.

A critical breach has three times the usual opening area for the same number of hits. It admits 1.875 L/s at half coverage and 3.75 L/s when submerged, enough to fill an empty 100 L hold in about 27 seconds. A dry breach stays dry. One opening still counts as one repair target. Another shot at that spot can widen the break or knock away boards, without compounding the multiplier.

Hold the usual repair control for three plank cycles (9 s with a workshop, 12 s without, at normal speed). Each completed plank draws one from shared stores. The leak stops on the third. A shipmate can finish a partly boarded hole. The existing practice slider still creates ordinary damage.

![Patching a midships breach in the hold](red-jackal-repair.png)

![Bailing after the patch has stopped the water](red-jackal-bail.png)

### Flooding and frame pacing

Add `-mute` to a test launch to silence that player for the session. Audio sources still run. The next normal launch uses the usual volume.

For a repeatable check on Windows, run `./Tools/Build.ps1 Client` first. Then run one of these from the repository root. Each starts the muted player at 1920×1080 with display sync off and saves a new folder under `Builds/Frames/`.

| Command | What to check |
| --- | --- |
| `./Tools/FrameTest.ps1 Dry` | Trace 24 seconds below deck with zero water. Check the longest frames in `Builds/DryTrace.csv` and the camera in `Builds/DryHold.png` inside the run folder. |
| `./Tools/FrameTest.ps1 Flood` | Compare five views from dry to bailing with visible jets. |
| `./Tools/FrameTest.ps1 Deck` | Check the open deck and the cannon sight. |

For a visible run, use `./Tools/FrameTest.ps1 Dry -Visible` or add `-Visible` to either other command. The player stays muted. The camera drives itself and leaves the mouse free. Keep the game focused and menus closed for comparable timings. The launcher warns about focus changes and pauses. It rejects a visible run if any draw fell back to a texture.

In the intact hold the hull blocks the ocean. The exterior surface and reflection stop drawing once the camera is inside. Waves keep moving. Opening a hole, climbing back out or sinking restores the ocean. In `player.log`, `multiCamera` counts frames with an extra camera. Expect zero in the dry hold. The reflection also switches off near or below the waterline.

If Windows skips a hidden window's draw, the test renders the active cameras to textures. `offscreen` counts these frames. Compare like runs and check a visible, focused player separately for display pacing. Each sample requires one completed gameplay camera draw. The test leaves screenshots and file writes until after sampling.

In the dry trace, `focused` and `paused` record the state at the end of each sample. `endOfFrameMs` is the elapsed time when Unity resumes the end-of-frame coroutine. In a hidden run the fallback camera draw happens after that point. The time before the camera can therefore include different work in visible and hidden runs.

To trace manually, use `-mute -solo -frameTest -dryTrace -uncapped`. The CSV divides each frame into time before, inside and after the camera callbacks, through the next update. These are elapsed times on the main thread. A rise in `collections` marks a garbage collection. On Windows compare UTC timestamps against the launcher's `Compilers.csv`. It samples the number of players and cumulative CPU seconds for editors and shader workers. Totals can drop when processes exit. For a quiet baseline, repeat after overlapping builds and other players finish.

Start with `-solo -floodDrill` to stand below deck with 60 litres and no leaks. Hold **Q** through a few scoops, release partway through one and start again. Look toward the barrels and along the ribs as the water drops. Press **H** to open a leak at starboard midships. Turn toward starboard to watch the jet meet the ripples. Patch with **E** and bail until the planks are dry. The test setup is solo only.

![Water spraying through the starboard planks as the player bails](red-jackal-flood-drill.png)

Each completed stroke still removes its full volume immediately. The surface settles over about a fifth of a second for a standard bucket. Waves follow the hull in the vertex shader. Spray stops drawing when the opening is below the water inside or outside the camera view. Inflow, audio, buoyancy and sinking still follow the simulation.

Run a standalone player with `-solo -frameTest -flood -uncapped`. Keep the game focused. Each view warms up for three seconds and records eight seconds at the same camera angle. The log compares the dry hold, 55 litres, continuous bailing from 85 litres, then bailing with six low holes in deep and shallow water. The shallow run exposes the jets. Compare the same resolution and render scale. Lower p95 and p99 frame times mean fewer long frames. `over60Hz` counts frames longer than 16.67 ms. `damageUs` measures average main-thread microseconds in the damage effects update, excluding GPU work and the HUD.

For a separate 13-second capture, run `-solo -frameTest -flood -floodFilm` from a fresh working folder. The player writes 390 gameplay-camera PNGs to `Builds/` at 30 frames per simulated second. This mode skips timing.

### Crew drill

Start a local server from the project folder, then join from two copies of the same client using **Multi Player**. The first arrival starts a leak. Anyone on foot can press **H** on a drill server, subject to a shared three-second cooldown. Normal servers ignore practice hit requests.

```powershell
./Builds/Client/PirateGame.exe -batchmode -nographics -server -bind 127.0.0.1 -repairPreview -logFile Builds/repair-server.log
```

The server or offline session owns the simulation. Incoming hull shots call `DeckSession.HitHull(impactId, localPoint, strength, normalPower, aboveSea, normal)` once on the authority after confirming the ship was struck. Use a unique ID across all guns in the voyage. X selects the side and Z selects the section, in metres relative to the mast. The client sends buttons and the chosen opening for aimed repairs. Server checks use the sailor's feet, current station and ladder state. One worker at a time can repair a section. Snapshots include damage, patch ownership, progress, bilge level and strokes for late arrivals. Each solid hit costs 25 of the section’s 100 health. The local height of each hole and the waves determine when it takes water. Cloth hits reduce drive. Spar hits give visual feedback only.

## Practice gunnery

Look for pale torn fibres and a dark rim where a ball struck the enemy hull. They follow the ship through each roll. Broken rails and open bores still leave a clear path for another shot. The original patrol brigs keep extra surface detail on up to 32 cuts per ship. The cut itself lasts until the ship is replaced. The fitted fleet draws the scars directly on the surviving timber.

Run `-solo -crewTest -classicPatrol` to check six paired shots and the crew at work. Use `-solo -broadsideTest` for the twenty patrol passes, rolling order and friendly cover checks.

For live fire, try `-solo -brigTest -criticalTest -mooredDrill -classicPatrol`. The drill aims just over the waves for the first 36 seconds or until the first critical strike. Normal spread still applies. The close-up and gun camera capture that strike when it happens.

For a camera check, run `-solo -cannonTest -mooredDrill -classicPatrol`. Compare `CannonHit.png` from the firing position with `CannonTimber.png` close to the same strike.

Look at a free gun and left-click or press E to take it. Aim with the mouse or arrow keys, then left-click to fire. You can aim throughout the reload. Early clicks do not queue shots. Press E to step away at any time. A fired gun reloads on its own over 12 seconds, so another sailor can take over. Ammunition is unlimited.

The camera looks down the barrel. The hollow ring represents the gun's spread. It stays the same size through aiming, waves and reload. All current guns share a 1.1° half-angle. Guns depress to −12° for waterline hits and elevate to 34° for high canvas. The Jackal and patrol fire at 70 m/s. On other pirate ships, carronades fire at 50 m/s, swivels at 60 m/s and long guns at 90 m/s. The range shown for a fitting describes its intended engagement distance. A high shot can fly farther. Each gun uses its own muzzle speed to judge penetration. The ball inherits the muzzle's motion, then travels independently under gravity and air resistance. A wave can intercept a low shot.

Watch the [flash at the muzzle](cannon-recoil.png), then follow the ball through the thinning smoke. The sight kicks briefly and settles within a quarter of a second. The jolt has no effect on the shot. From the deck, watch the wheels roll back and the breeching rope pull tight. After the second tamp the crew takes up the slack and runs the gun back out in two heaves. The carriage settles before the next shot.

The separate shot lift and rammer stroke adapt the [USS Constitution Museum gun drill](https://ussconstitutionmuseum.org/wp-content/uploads/dlm_uploads/2018/09/Activity-Book-All-Hands-on-Deck.pdf#page=41). The movement draws on the USS Constitution Museum’s accounts of [breeching during gun drill](https://ussconstitutionmuseum.org/wp-content/uploads/2018/09/Sailors-Stories-Wentworth-Exercising-the-Guns.pdf#page=2) and [running the guns in and out](https://ussconstitutionmuseum.org/2014/03/07/a-gun-by-any-other-name/). The game compresses a crew’s work into one gunner and the existing reload time.

At a nearby gun, listen for the sharp crack, rolling boom and creak as the rope checks the carriage. The ball goes in, the rammer scrapes and knocks twice, then the wheels rumble back to the port. The sounds follow each gun’s reload, including the powder room bonus. Leaving the gun or ordering **Stand by** silences the tools while the boom and carriage can finish. Across the water the boom reaches you after the flash and the small handling sounds drop away.

Watch where the ball lands. A [plank hit](cannon-splinters.png) throws pale, sharp splinters and darker chips, with a heavy crack and smaller taps as the pieces fall. A [direct water strike](cannon-splash.png) throws up a plume that falls back into a patch of foam. A skip leaves a low fan and a shorter slap. Keep following the ball for its final impact. Sounds from either crew’s shots come from the contact points, with quieter, later arrivals across the water.

The [16 mono WAV files](../Assets/Resources/CannonAudio) are original game effects edited by Codex. Four OpenAI Sound recordings supplied the cannon fire, distant report, carriage motion and loading. The edits layer in the project’s [wooden rod sounds](flintlocks.md), with cuts, fades, pitch and level changes. Two more original Sound effects supplied the splitting oak and deep splash. The three impact clips use layered cuts of those recordings, including a short, higher splash for a skip. The [National Park Service cannon demonstration](https://www.nps.gov/media/video/view.htm?id=DB7AEB35-BF0F-7EB9-6F868E162D3061DE) was a reference for the boom. The project stores the WAVs in Git LFS. No outside recordings or separate public licence are included.

For testing, press **Shift+D** on deck and enable **Cannon Guide** under **Combat**. It replaces the ring for this player until switched off or the game exits. The dotted line follows the centre of the shot cone and the outline samples its edge. Violet predicts a sail hit, gold marks hull planking, ivory marks fittings and spars, and turquoise marks water. A split outline means some shots may miss. Movement and network delay can change the result before the server accepts a shot.

[Inspection line](fleet-inspection.png) · [Patrol formation](fleet-column.png) · [Torn canvas](fleet-torn.png)

Three British targets lie abeam to port with their bows parallel to the Jackal. Take the wheel and turn left to inspect them. Keep near the starting line to avoid the [armed patrol](first-battle.md). The ships remain moored while they ride the swell.

| Tier | Hull | Length | Distance to port | Guns per side | Riflemen |
| --- | --- | --- | --- | --- | --- |
| I | Patrol brig | 21 m | 38 m | 2 | 1 |
| II | Heavy brig | 26 m | 90 m | 3 | 3 |
| III | Naval brigantine | 30 m | 142 m | 6 | 7 |

Look for a [rifleman](muskets.md#british-riflemen) in red at the opening in the near rail of the patrol brig. The same complement serves on each moving ship. Watch for a [musket volley](muskets.md#close-passes) when the patrol closes to 20 m. The captain, shipwright and gunners keep their own posts.

The second set sails in tier order with 58 m between stations along the lead ship’s wake. The patrol follows the same route around turns. The next ship keeps its place if one sinks. A replacement waits until its slot is clear. Only the moving patrol fires. Watch for a [short burst of wood chips](hull-impact.png), spray near the waterline and the hull listing toward the damaged side. All six hulls use the Jackal’s flooding rules. The British crews do not repair or bail yet. Solid fittings and spars interrupt shots without opening hull leaks. Fine rigging and flags let balls through. The brig sinks when its hold fills. Allow about 13 seconds from the start of sinking for a new brig. Its return waits if another hull is at its starting point. Hulls slide past each other using approximate waterline sections. Cannonballs sweep against the actual moving meshes. After first touching a wave, round shot continues up to 4 m along its entry direction. It slows to half its entry speed over that distance. A near splash can still punch through fresh planks. A deeper hit may need a follow-up. Both crews and the debug guide use these rules.

Try grouping two hits on the same plank. The [first hit](hull-first-hit.png) crushes the wood inward and leaves a narrow gap that still stops a ball. A second hit within roughly 40 cm along the plank or 28 cm across it makes a [wider opening](hull-open.png). Fire through the middle. A ball that clears the rim keeps going until it hits something else, which can include the far side of the ship.

Keep Read/Write enabled on the Jackal and all three fleet FBXs. Clients cut the visible planks from the original meshes when damage changes. The server and shot preview cut only the larger openings in the brig collision meshes. Each brig uses its own hit history and starts intact after replacement. The player's ship uses the six existing damage sections and repair positions in every refit. Use the same build on the server and clients.

Each square sail, gaff mainsail and jib takes four separate hits. Tier III also has a bundled spritsail that can be shot away. The first impact tears a hole. Later hits open larger gaps, leave hanging strips and finally remove the hitbox. Aim at intact cloth. A sail hit does no hull damage. Lost cloth slows the column to the pace of its most damaged working rig. Destroying all four working sails leaves the British patrol at one quarter speed. The bundled sail has no effect on speed.

Hold **Tab** to inspect the mast, main and jib. After a [mast loss](mast-damage.md), hold **R** at the stump to build three sections before restoring either sail. Both sails lose 25% of their individual drive per hit. Their shot surfaces follow the fitted state and hoist. On the upper deck within 2.5 m of the mast, hold **R** for four continuous seconds to restore a sail. Looking at the mast and holding **E** or **left click** also works. Keep holding to repair the second. Walking away or releasing the control interrupts work. One crew member can take over from another. Below deck R still patches planks. Repairing cloth restores propulsion without changing the helm setting.

The offline session and multiplayer server use the same GunBattery and GunCycle rules. The server checks the sailor's deck position, health, ownership, aim limits and reload. Aim, shot motion and results travel with the crew positions. A disconnect releases the gun. Use matching protocol 59 builds. Changes to individual holes arrive in a separate reliable message. Crew snapshots include the Jackal’s sails, repair progress and total planks and linen. Only sailors near the chest receive its full contents. Patrol ships send crew slices with their commission, motion, sail strikes, flooding, scars and replacement state. Groups of up to eight guns carry their own angles, reloads and shots. The old -gunnerPreview flag is no longer needed.

## Windows playtest captures

The physician and sailor aboard the Red Jackal take orders from the [shared crew panel](red-jackal-orders.png).

![Two hired pirates standing on the weather deck](red-jackal-crew.png)

The normal cannon view uses a fixed ring. The [closer view](british-watch.png) shows three British sailors and a hull strike.

![Normal cannon sight from behind the barrel](cannon-sight.png)

![Optional debug trajectory and spread outline](cannon-debug.png)

The Shipwright uses the Red Jackal hull and its equipped gun and sail meshes.

![Shipwright showing the four gun stations on the Red Jackal](red-jackal-shipwright.png)

The gameplay camera shows the galley in the single port bay after applying the refit.

![Galley installed in the hold on the port side of the Red Jackal](red-jackal-galley.png)

## Main menu

![The moving island scene and handwritten menu in the Mac paper window](paper-window.png)

On Mac, a word could react to hovering but miss the click. The menus now use the positions macOS reports at press and release. Try a quick tap on **Settings**, click the **Camera kick** label, then click its box to switch it back. Click the **Settings** heading to return. Press on **Settings** and release over **Single Player** to check that neither activates. During a fullscreen voyage, press **Esc**, click **Keys**, then press **Esc** twice. The first press returns to the pause menu and the second resumes play in the same fullscreen window. **F11** and **Fullscreen** still change the display mode.

The director chose to centre the Settings rows in the space between the heading and the foot of the page. Check both columns from the title screen and **Settings** during a voyage. In the Mac player, drag the paper title bar, resize the window and press **F11** twice. The same window should return with its paper rim visible immediately. Hover one circle to colour all three. The Mac build starts the paper before the first scene loads, using the pinned Unity player's native entry point. Recheck that entry point when upgrading Unity.

On a windowed launch the player centres its outer frame on the selected display and keeps the title reachable above the Dock or taskbar. Drag the window away from the centre, resize it and switch fullscreen on and off. The game should keep the new position until the next launch.

In fullscreen on Mac, move the pointer to the top of the display from the main menu or pause menu. The director wanted the [paper title bar and ink circles](mac-fullscreen-ink.png) to appear and recede with the system menu bar. AppKit handles the reveal and button clicks. The [soft shadow](mac-title-shadow.png) follows the bottom of the sliding bar. Check that it disappears with the bar and the deck stays the same size. The detail view shows the native layers against a neutral background. The Mac player passed checks for button alignment and switching out of fullscreen and back.

Mac checks covered three launch sizes and the return from fullscreen after moving the window. The shadow tracked the bar during reveal and retraction and left all three controls clickable. Windows placement checks used simulated primary and offset displays with different taskbar positions. A Windows playtester should verify launch placement on the native player.

On a windowed Mac launch, start a fresh drag on the paper strip just as the Unity logo fades. Release and drag again as **Pirate Game** writes itself. The player registers the strip with macOS before the first scene loads so the initial press can move the window while Unity is busy. Workers prepare ship collision meshes, the coastline and the shortcut lettering. The Mac build passed checks for the drag area, the three window controls and the game view at two sizes. A Mac playtester still needs to confirm the feel of a physical drag during the fade.

On Windows, hover over **Close**, move away and return before the red wash disappears. The [Windows control study](windows-close-wash.png) shows the resting controls, partial wash, full wash, press and return to rest. Unity checks at 100%, 150%, 200% and 300% scale covered the artwork and reversing the fade. A Windows playtester still needs to check the native hover timing.

The director requested a 15% brightness increase for the window paper on both platforms. The game pages keep their original brightness. Check the fibrous outer corners, faint outer outline and square opening with a fine brown edge and soft inward shadow. The colour should fade across each Mac circle, slightly crossing the ink. The Windows design keeps the familiar minimize, maximize or restore, and close symbols on the right. The Windows caption artwork and hit areas were checked in Unity. A Windows playtester still needs to check the new transparent compass in Explorer, drag and resize the frame, switch fullscreen and use each button at different display scales. The Mac icon remains layered on supported systems.

The title camera drifts along the cays west of Puerto Alondra. The wave strokes follow the ocean mesh. The palms are part of the title illustration and disappear when the voyage starts. The director chose the same lettering size for **Pirate Game** and the four actions. **Single Player** and **Multi Player** are centred vertically as a pair. **Settings** and **Quit** sit in the bottom left, aligned with the title and play choices. **Multi Player** shows **Waiting for Server** and the server IP address. Choose **Cancel** or press **Esc** to return.

When opening **Settings** from the title, the director wanted the moving shore to fade evenly. The strokes thin out across the page as the ink lifts. Returning reverses the effect, so the thin outlines and wave crests spread into the paper again. The shore starts to return as the rows clear, just ahead of the play choices so the two sets of labels stay legible. Try pressing **Esc** during the fade to reverse it partway through.

Both play modes share the same transition. As the last lettering fades, the pen picks up the rigging. Shading follows the dark side of edges, with short strokes in creases and open paper on broad surfaces. The director wanted a complete drawing beneath the colour and a gentler lead from the upper left. That lead fades out during the first strokes. To keep the watercolour brief, live detail starts coming through 0.55 seconds into the deck reveal, while the wash is still spreading. The live camera takes over fully at 1.50 seconds.

Start a voyage and turn the view as the ink comes in. Watch the water move and the lines follow the deck. On a fresh launch the game prepares the deck view behind the opening paper and loads the two ambient loops before play. In multiplayer the waiting text stays until the crew is ready. Direct test launches with `-solo` or `-connect` bypass the menu.

### Player settings

![The four groups with individual hand-drawn sliders](player-settings.png)

**Settings** opens the same handwritten page from the title and pause menus. Hover over a slider for its value. Click the track or drag the diamond. Moving outside the row during a drag keeps the original control selected. The settings stay on this computer. The two columns keep a common checkbox gutter below each heading.

- **General** controls mouse look and aim independently. Aim applies at the cannon, while sighting a firearm and through the spyglass. Invert Y affects both. Field of view sets the on-foot camera, from 55° to 100°.
- **Graphics** controls fullscreen, render scale, VSync and frame limit. The paper stays at window resolution. Render scale takes effect on the live deck. VSync takes precedence over the frame cap. Disable it to choose a limit or drag to **Off** at the right end.
- **Sound** has Master, World and Crew. Crew adjusts voices and vocal reactions. [World covers the remaining sounds](deck-audio.md).
- **Effects** controls camera kick, blade trails and blood and cuts.

Run a graphical title player with `-settingsTest` to check both routes, dragging, interruption and resumption. Launch again with `-settingsTest -settingsReload` to verify the saved readings and remove the test preferences. These runs use separate keys from personal settings.

Hover over a box or its label to draw more ink into both. Click either to change the setting. The stroke still takes 880 ms to draw and settle. The director requested a 40% faster reverse stroke, so clearing a full mark takes about 343 ms. Try reversing a mark partway through. The director requested 30% lighter outlines, full-strength checkmarks and 20% tighter checkbox rows. Click the arrow or the heading, or press **Esc**, to return. In co-op, **Knockback** in [Developer Options](wind-and-sea.md) shows the server setting at 30% opacity. The disabled row ignores hovering and clicks. The roster carries the value for display only. Clients assume the default of on with older servers that omit it.

Mac playtests covered the title at 960 × 540, 1440 × 900 and 1920 × 900, switching fullscreen on and off, both routes to settings, reversing a check, cancelling a connection and pausing during the deck reveal. The revised reveal also passed on replay and with two clients capped at 15 fps joining a local dedicated server. Hovering a box or its label produced identical captures. Both targets toggled settings in each column. Windows rendering still needs a playtest.

## Handwritten pause preview

![The pause drawing keeps both hands in place during a pistol reload](pause-reload.png)

Compare the outlines, spacing and curved hatching with the [illustration references](illustration-references.md).

Press **Esc** while walking, at a cannon or at the helm. If the pack, sea chest or Shipwright is open, **Esc** closes that panel first. The next press turns the current view into an ink drawing. Press **Esc** again to resume, or reverse the transition mid-stroke. Solo play resumes halfway through the return. A multiplayer crew keeps playing throughout.

The director wanted the player's hands and weapon in the same drawing as the ship. Start with the lowered musket, then try **3** for a pistol and **4** for the musket. Pause while aiming or mid-reload. Check that the grip stays in place through **Keys** and back, and that resuming continues the action. The graphical `-solo -pistolTest` also checks the grip on the capture frame and after a quick reversal.

The director chose the [journal hand](journal-hand.md) for the labels, edge flourish, back arrow and both columns of shortcuts. Hover over any label to draw the leaf from the left margin and let the strokes take up more ink. Move away and the lettering settles back to its original weight. A click takes effect when released over the same item.

**Resume** resumes play. **Abandon** quits the application immediately on release. **Settings** opens the same settings as the start screen. **Keys** lists keyboard, mouse and island survey controls on a read-only page. Click the arrow or the heading, or press **Esc**, to return. In multiplayer the page stays local and the voyage continues.

The director chose the same even ink lift and return for **Keys** and **Settings**. Watch the mast and outer cannons return together as the shortcut list fades. The paper grain should stay fixed. The last shortcut must disappear before **Resume** starts writing. Reverse the turn early with **Esc** and check the left margin for overlapping labels.

After the first hover and shortcut captures, the director chose about 40% less extra ink on hover and 10% tighter pair spacing. The print trial felt like a different writer, so the four main labels and the Keys sheet share a calligraphic hand. On review, the director asked for gentler curves and more even lettering in the smaller pairs.

The director wanted the heading aligned with the first action and about 4% more space between the two lists. The **K** redraws directly above **Move / sprint**. The back arrow centres on the body of **Keys**, above the tail of the **y**. Resize the window with the list open and check that the arrow and title both take you back.

The director found the ink spread hard to see and the lettering too curly. The Keys heading and both columns now use shorter strokes and open tails. Watch **Move / sprint** start with a fine stroke, then follow the ink across the gap to **Survey help**. The pen accelerates through the middle of the sheet and slows as the ink spreads. On Back or **Esc**, the edges recede first. Try reversing halfway through a word. The list takes 1.48 seconds to settle and 1.02 seconds to clear before the menu labels return.

The director wanted a finer, looser hand. The labels now start at the upper left in overlapping strokes. Each stroke fades in as the nib moves, then spreads into the nearby fibres and keeps the extra width. The director asked for another 25% less bleed. The leaf uses the same nib, ink and edge treatment as the hovered word. Its stem aligns with the body of each label so the long tails on **y** and **j** don’t pull it down.

Watch **Resume** over the sea and **Settings** over the cannon as the colour drains. The ink should darken the scene directly, with no pale backing around the letters. Hover, move away and return before the leaf has finished drawing to check that the pen can reverse smoothly.

The director requested a 20% faster transition with a quicker middle and gentler ends. The first pen stroke starts 150 ms into the drawing. The lower entries follow at short intervals. The paper reaches full opacity at 1.15 seconds, 200 ms before the last background strokes. The ink then keeps spreading for two more seconds. The full return takes about 0.52 seconds and can start at any time. Slow frames can extend the opening.

Mac playtests covered closing the inventory with Esc, reversing the fade, walking before the fade ended and keeping a second sailor moving on a dedicated server. The interactive pass covered all four hovers, leaving a row, returning from Keys by arrow and Esc, interrupting that transition, resizing to 960 × 540, resuming and quitting the player. Windows rendering remains unverified.

## Verification

- To check the crew view, start a dedicated server with `-server -spyglassTest` and two graphical clients with `-connect 127.0.0.1 -spyglassTest` in separate working directories. The second sailor checks the first sailor’s grip, raise, return and stow. Review `Builds/SpyglassCrewReady.png`, `SpyglassCrewLook.png` and `SpyglassCrewLowered.png` on that client.
- Run a focused graphical player with `-solo -spyglassTest`. Check the lift, a second raise during release, the inventory, changing tools and entering and leaving a cannon. Review `Builds/SpyglassReady.png`, `SpyglassRaise*.png`, `SpyglassLook.png` and `SpyglassLowered.png` in its working folder. In `SpyglassRaise28.png`, check that the brass, glass and sleeve stay lit while the sky and deck darken. Check `SpyglassWindow.png` at the actual window size. Add `-spyglassClip` for 60 fps frames under `Builds/Spyglass`. Follow the lip through frames 052–069 and 207–219. Its grooves should move with one continuous rim in both directions. For a background run on Mac, add `-batchmode` and leave graphics enabled. This checks the gold rim and black surround in the camera capture and skips the window screenshot.

- Run `-solo -anchorTest` to compare stopping from half sail by anchoring or furling. The drill also checks quarter sail, coasting, reversing a partial drop, a full-sail refusal and handing off the anchored ship. Compare `Builds/AnchorsStowed.png` and `Builds/AtAnchor.png` in the pilot’s working folder. For co-op, start a fresh server and two `-connect 127.0.0.1 -anchorTest` clients. Look for **Pilot disconnect at anchor** on one and **Anchor test passed** on the other.

- Run `-solo -crouchTest` or use a fresh `-server -crouchTest` with two `-connect 127.0.0.1 -crouchTest` clients. Check ducking under fire, firing from cover, half speed, jump and sprint priority, standing back up and dropped inputs.
- Run `-solo -sprintTest` to check the stairs, jumping, speed changes, opening the pack and carrying a crate. Join a fresh `-server` with two `-connect 127.0.0.1 -sprintTest` clients. Both measure movement on the server clock and check that movement stops when input packets stop. Use matching sprint builds throughout. Run `-solo -crewTest` for the rush to a leak and `-solo -grappleTest` for the defenders.

- Use `-solo -cannonTest -reloadClip -soundCheck` to watch the second shot return to ready through the sights. Use `-solo -watchTest -watchClip -soundCheck` for both crews. The 24 fps frames are in `Builds/Reload` and `Builds/Watch`, with `Sight` and `Cannons` audio respectively. The crew check measures both wrists on the visible skeleton and the leading cuff at the muzzle.
- Add `-recoilClip` to `-solo -watchTest` for a fixed view of the Jackal’s full cycle and the British broadside. Add it to `-solo -cannonTest` to check the flash, sight recovery and visibility of the first hit. The graphical player writes 24 fps frames to `Builds/Watch` or `Builds/Sight`. Use separate working directories to keep earlier captures.
- With stereo audio, add `-soundCheck` to either clip command to check the peak and save the listener mix as interleaved 32-bit float PCM in `Cannons-<rate>-<channels>.f32`. The watch drill checks that **Stand by** cuts off an active rammer stroke. For multiplayer, run two graphical clients with `-cannonTest -soundCheck` in separate working directories against a fresh `-server -mooredDrill`. Each client checks for the other gun’s blast, reload and impact.
- Run `-solo -cannonTest -impactClip -soundCheck` in a fresh working directory for two 24 fps sight captures. The player writes frames under `Builds/Timber` and `Builds/Water`, records matching PCM files prefixed with `Timber` and `Water`, and logs the frame of each contact. Run `-solo -skipTest -soundCheck` with graphics to check the order and playback of the skip and the final splash or hull strike.

- Run `-solo -splinterTest` to see one hit on the Jackal followed by one on a moored British brig. The drill stages the last few metres of both shots, checks the reactions and recovery, then exits. A graphical run saves deck and close views under Builds. Add `-splinterClip -soundCheck` for 24 fps frames and the listener mix. To check replication, launch `-server -splinterTest` and two clients with `-connect 127.0.0.1 -splinterTest` in separate working directories.
- Run `-solo -watchTest` to check a flintlock near a hire, movement, a nearby cannon blast, two shots, both tamps and release during reload. The drill brings the patrol alongside with the gunner on the engaged side. A graphical run saves the poses under `Builds/Watch*.png` and checks the open and closed finger poses and measures both palms against the shaft on both crews. It also checks all five working rigs with the three gun sizes. Add `-watchClip` to record the sequence as 24 fps frames in `Builds/Watch`.

- Launch `-solo -healthTest` for a scripted hit at the gun, blurred vision, recovery, a lethal hit and persistent casualties. It exits automatically. The graphical run saves Stunned, Recovered and Returning under Builds. For co-op use a private `-server -healthTest` and two matching `-connect 127.0.0.1 -healthTest` clients. Both should report **Health test passed**. The drill stages incoming shots and checks body collision, helm release, a reachable shot from the Jackal, all British posts, fallen hires and independent gun pairs. The solo run also checks ship replacement. Use the broadside drill to verify actual firing on each side after a gunner dies.

- Run `-solo -broadsideTest` for a repeatable close-range sample, an interrupted volley, reload and damage checks, then a live half-sail pass. The graphical client saves `Builds/RollingBroadside.png`. Add `-broadsideClip` in solo to capture 11 seconds of the pass at 24 fps as numbered PNGs under `Builds/Broadside`. Start a fresh dedicated server and join with two `-connect 127.0.0.1 -broadsideTest` clients. Compare the incoming shot results after the helm handoff and look for **Broadside test passed** on each.

- Run the client with `-solo -patrolTest` to exercise spotting, cover, provocation, escape, sustained broadside positioning, moving cloth and wood, sinking and replacement. The graphical run saves `Builds/PatrolPass.png` from the helm. On a fresh server, launch two clients with `-connect 127.0.0.1 -patrolTest`. Both should report **Patrol test passed** after trading pilots during pursuit and reaching a mutual broadside.
- The legacy cannon, brig, sail and crew drills need two stationary targets. Their solo flags select this setup automatically. For the two-client versions of those four drills, add `-mooredDrill` to the server command. Keep the normal server for patrol and helm tests.

- Run `-solo -crewTest` for the two-berth limit, all six repair routes, an interrupted patch, bailing without supplies, resuming after restocking, real cannon hits, human station ownership, two simultaneous gunners, stand by and dismissal. With graphics it also captures the first menu, four recruits, orders before and after reopening, and both crews in Builds.
- To check text across launches, run the graphical client several times with `-solo -crewTest -menuResize -screen-fullscreen 0 -screen-width 1280 -screen-height 720`. Compare CrewFirstOpen, Orders, OrdersReopened, OrdersSmall (960×540) and OrdersRestored before the next run overwrites them. Check the names, duty buttons and heading for missing or overlapping letters. Also open **B** in normal play, switch tabs, resize and reopen. A passing crew test alone confirms the actions, not readability.
- The solo crew test also runs a **Gunner drill**. Check for bow and stern hits with the centre out of traverse, gradual aim, retention during reload and brief gaps, sail fallback and a sustained change of side.
- On a fresh `-server -mooredDrill -repairPreview`, run two clients with `-connect 127.0.0.1 -crewTest`. Give graphical clients separate working directories so their captures cannot overwrite each other. Both must report **Crew test passed**. The clients request the same two hires, each assigns one job and both check that the same gun stays occupied through two shots. The server owns the roster, walking, station claims and work.

- Run a graphical client with `-solo -flagTest` to check that all six Red Ensigns, six pennants and the swallowtail have independent meshes, fixed staff edges and moving tips. The test saves five seconds of close-up frames at 25 fps under Builds. The ensigns, masthead pennants and Jackal swallowtail use pinned cloth with local wind, ship motion and gravity. They follow sea time and have no effect on ballistics.

- Run `-solo -fleetTest` for all 26 British cloth surfaces, both Jackal sails, six independent flooding checks, repairs, formation spacing, replacement and return fire. Use `-fleetTest` on a private test server and on two matching clients to stage a hit on each ship and mend the Jackal together. The test checks that mending together uses one linen and leaves the hull breach open. This switch moves the test crew to the mast.

- Run `-solo -sailTest` for projectile sweeps through the sixteen transitions on the first patrol brig, passage through torn cloth, hull strikes, restoration and a live volley. The graphical run saves Sail100, Sail75, Sail50, Sail25, Sail0 and HullScars under Builds. Use two `-connect 127.0.0.1 -sailTest` clients on a fresh `-mooredDrill` server to fire at opposite brigs and verify the shared results.

- Run `-solo -brigTest` or two `-connect 127.0.0.1 -brigTest` players on a fresh server. Check underwater hits at 0.25 and 3.95 m, a miss at 4.05 m, intermittent wave flooding, draft, handling and recovery, duplicated fire requests, damage, sinking and replacement. The graphical solo run saves BrigStrike, BrigDamage, BrigSink and BrigReset under Builds.

- Run the client with `-solo -helmTest` to walk to the wheel, accelerate, leave a turn unattended, interrupt centering and coast to a stop. On each British hull, the test checks that a shot hits the centred rudder, follows the blade at full lock in both directions and clears its old position. It also checks a turning launch and a single wave impact. Compare the two side views in Builds/Swell.png and Builds/SwellNext.png. For a handoff, start a fresh dedicated server and launch two clients together with `-connect 127.0.0.1 -helmTest`. Check for **Helm disconnect underway** on the first pilot and **Helm test passed** on the other.
- In the graphical solo helm run, compare `Builds/HelmPort.png` and `Builds/HelmSpeed.png` with `BladePort.png` and `BladeStarboard.png` in the same folder. The dial should stay hidden in `WheelApproach.png`. The test also checks the patrol's blade contacts on both turns and clearance through its old position.

- Open `Assets/Scenes/Bootstrap.unity`, press Play and stay at the main menu. Run **Pirate Game > Checks > Deck startup**. This starts a solo voyage, takes and releases the nearby gun, then returns to the menu. Check the Console for the pass message and no exceptions. Run this after changing ship rendering or refits. Headless tests skip the views.

- **Pirate Game > Shipwright > Check hull damage** covers section mapping, repeated impacts, repair range, interruption, contention, volume, room bonuses, dry survival and flood loss.
- **-solo -damageTest** checks access to all six sections and walks the sailor through a hit, an interrupted patch, one patch over overlapping hits, individual aimed and lowest-first repairs, bailing, high and submerged holes at zero strength, partial flow and loss. Compare `HullHigh.png`, `HullLow.png`, `OutOfPlanks.png` and `HullFixed.png` under Builds. For a manual solo drill with an immediate leak, use **-solo -repairPreview**.
- Add `-criticalTest` to `-solo -damageTest` to exercise an interrupted three-plank repair. Inspect `CriticalBreach`, `CriticalBoard1`, `CriticalBoard2` and `CriticalSealed`. Use a fresh `-server -repairPreview -criticalTest` with two `-damageTest -criticalTest` clients. Add `-dropPatch` to the first client to disconnect after the first board. The relief should finish with 17 planks left.
- In the graphical `-solo -damageTest` run, compare `Builds/HullRepair.png` during the first repair attempt, `Builds/HullBreak.png` after the second hit and `Builds/HullPatched.png` after the patch. Check that the second hit widens the same hole and that a single patch seals it for one plank.
- The solo `-sailTest` also checks the first and second wood strikes, passage to solid material beyond the opening, intact wood beside it, the other brig and reset. The graphical player saves `SplitPlank.png`, `OpenPlank.png` and `PlankImpact.png` under Builds.
- With a fresh **-server -repairPreview** process, start two **-connect 127.0.0.1 -damageTest** clients about a second apart. Check for **Hull playtest passed** on both and one **Contested=True**. Repeat on a fresh server with **-dropPatch** on the first client. It leaves while repairing. The second should log **Contested=True Acquired=True** and pump dry.

- **Pirate Game > Shipwright > Check upgrade rules** checks equipment, crew, aim markers and clearance.
- **-solo -refitTest** exercises the menu, removal and reinstallation of all four guns, all six bay choices, live reload and reset. Use graphics for the UI and deck captures under Builds.

- **Pirate Game > Checks > Gunnery** covers range, aim limits, trajectory, spread, reload and station ownership on all four mounts.
- **-solo -cannonTest** chooses a firing angle for the current wave and runs a hit, a rejected second shot and an aim change during reload, a return to the deck, a fresh aim and a splash. With graphics enabled it saves gameplay views in Builds, including CannonAim and CannonDebug. It checks the normal sight, debug mode, pause, return to the ring and station exit. Also toggle the guide from Developer Options and confirm that relaunching restores the ring. For a two-player run, start a fresh local server and launch two clients together with **-connect 127.0.0.1 -cannonTest**. Each client checks that it received the other gun's shot. Look for **Cannon test passed** in both logs.

- **Pirate Game > Check Red Jackal walk** checks the model, all six spawns, steps, wheel access, obstructions and a round trip from each side.
- **-solo -jackalTest** feeds movement to the normal fixed tick at the project's 50 Hz rate. Run with graphics enabled from the project folder. Check the log for Helm, Hatch, Workshop and Bow, the final round trip message and no errors. Inspect the PNG captures in Builds.
- **Tools/Smoke.ps1** checks the offline and server movement paths. The manual multiplayer check is to follow another sailor through the opening and confirm both remain on the same floor after returning.

## Art source

The director chose Weathered (B) and the hand studies, then approved the Red Jackal gunner in motion. The player, sailor, gunner, shipwright and physician use this style in the deck view. The four hires also use these meshes in Crew. After reviewing the [marine’s musket drill](muskets.md#british-riflemen), the director chose the same treatment for the rest of the British watch.

The British gunner wears a blue cap, a striped waistcoat over rolled sleeves and a red neckerchief. The captain wears the cocked hat and ochre waistcoat with the embroidered buttonholes from the first coat study. The shipwright keeps the blue shirt, leather apron, square, mallet and tea bowl. The round shot, telescope and tea bowl disappear when those hands are needed for work or combat. The shipwright carries his tools on his apron. His orders are unchanged.

Compare the [staged crew lineup](jackal-lineup.png) and [flintlock grip study](jackal-grip.png) with the [first-person view in a two-player session](jackal-coop.png). The lineup shows all five models together for review. The normal crew limit still applies in play.

The [British lineup](british-lineup.png) shows the gunner, captain, shipwright and marine at rest. Compare the [player’s view during boarding](boarding-deck.png) with a [close-up of the kneeling gunner](gunner-kneeling.png). Look for the rolled sleeve above his bent elbow and the marine’s coat lifting over his knee.

### Crew proportions

Compare [all nine models in the wardrobe drill](crew-fit.png) with [the gunner at his station from the player's camera](crew-fit-deck.png). In `-solo -boardingDrill`, press **G** to follow a hire and watch the elbows, cuffs and boots as the crew crosses the plank.

The player and both crews use build B. `fit_build` in `Tools/JackalGunner.py` reduces torso width by 12% and depth by 7%. It increases head width and depth by 6.4% and height by 5.5%, blending the change through the throat. Hair, hats and eyewear follow the head. Buckles, the watch and compass keep their aspect ratios. The rig and hand poses move together to retain the grips and leg lengths.

The director chose medium reach for both crews. `arms` adds 52% of the extra length above the elbow and 48% below, allowing for each character's height and the longer British sleeves. Hands are 12% smaller from the wrist. Keep `hand_size` in the exporter in sync with `HandSize` in `PirateModel.cs`. Weapons and tools stay full size. The rifleman reaches for the lid of the pouch at the back of his right hip. Boots taper into the calf from a sole 15.5% narrower and 11% shorter, with the ankle and ground level unchanged.

Re-export the nine FBXs after changing the fit. A proportion change alone uses the same skin UVs. In solo mode use `-pistolTest -crewStudy` for wrist joins, `-riflemanTest -raiseStudy` for musket clearance, `-rifleFireTest -reloadStudy` for loading and `-watchTest` for the rammer grip. If you change the torso depth, update the resting clearance in `Falling.cs` and check both landing directions with `-fallTest -riflemanDrill -poseStudy`.

### Clothing in motion

The hatbands sit against the hair above the ears. The outer brim, feathers, loose headscarf and soft caps have different amounts of give. The scarf knots, belt loops and hatbands follow their wearer. Free cloth, hanging tools, the watch and compass, the powder horn, scabbard and cartridge pouch can lag behind a turn. Each shipwright’s mallet pivots from the apron joint. The rifleman’s pouch and captain’s sword follow the hips separately from the neck cloth.

`CrewMotion` runs after the body pose and shares the visibility and distance checks with the hair. Each model adds one to three joints for clothing and accessories. Their motion uses damped springs with limited travel. The exporter bakes short-range shading at the seams into vertex colours. Keep the colour channel on the FBXs for `Resources/CrewWear.shader`. It uses the existing materials and textures.

Use `-solo -wardrobeStudy -tailorStudy` for a turn and stop on each model. Add `-filmTailor` for four seconds of 1280 × 720 frames at 30 fps per character. Look at the hatband over each ear, the folds at the throat and the hanging gear when the character stops. The log checks the shader, colour channel, joint motion and distance reset. It also records the mesh counts and the cost of 10,000 warmed-up motion updates per character. That timing excludes skinning and rendering.

Use `-filmTailor` when running this check in a hidden Windows player. Motion depends on renderer visibility. With only occasional captures, the sailor can report zero swing. Recording every frame keeps the character in view throughout the turn.

The player and both crews use fitted waists and sleeves that gather at bent elbows. The physician, captain and marine have split coat panels. A raised knee lifts the front on that side. The back can swing out on a retreating leg. Each shipwright wears a continuous leather apron that shares the lift across its width. The sailor’s and gunner’s loose sash ends settle after a step. These effects follow the visible pose locally. They have no effect on aim, collisions or orders.

For reference, [ClothCap](https://clothcap.is.tue.mpg.de/) tracks garments separately on moving people. [CAPE](https://cape.is.tue.mpg.de/dataset.html) shows how the shoulder area changes during arm rotation. [Motion Guided Deep Dynamic 3D Garments](https://arxiv.org/abs/2209.11449) considers recent movement when predicting loose cloth. Our rigs approximate these effects with skin weights, elbow shapes and a few extra joints. Tight contact between layers or tools can still cause small intersections.

Use a graphical client in an empty working folder. Run `-solo -wardrobeStudy` for 33 stills under `Builds`, or add `-filmWardrobe` for 648 full HD frames at 24 fps. The three groups start at 0, 9 and 18 seconds. Check the player’s reach, both aprons at mid-stride and the marine’s forward knee. These are staged actions on deck. For the two live cannon crews run `-solo -watchTest -watchClip`. For deck contact on all nine rigs run `-solo -fallTest -riflemanDrill -poseStudy`.

### Hair and beards

The roots follow the head. One to three weighted joints let loose hair and longer beards swing and settle after a turn. This is a local visual effect. Motion fades between 11 and 16 metres and stops when the model is out of view. The joints have limited travel and no collision checks.

The gunner and British shipwright share a hairline contour between the scalp texture and the first rows of hair. Their hair sweeps back over the ears. The gunner’s braids start behind them. Each role has its own strip of fine strands above the crown in its existing skin tile. The tapered locks and whiskers sample different parts of that strip. Keep the strip coordinates in `fibres` and `strand` aligned when changing the layout. A layout change requires a new skin bake and all nine exports.

Run `-solo -wardrobeStudy -hairStudy` in a graphical client for nine walking turns, stills and checks for drift, distance and frame hitches. Add `-filmHair` to record four seconds per character at 30 fps under `Builds`. The log times the joint updates alone.

### Rebuilding and checking the models

Save hand edits separately before regenerating exports. Run Blender 5.3 from the project root.

- The face and neck form a single surface. Each role has its own proportions and portrait landmarks in `Tools/JackalGunner.py`. After changing the face profiles, hairlines, UV layout or source portraits, run `-b --factory-startup --python-exit-code 1 -P Tools/JackalGunner.py -- CrewSkin` before exporting the affected models. This runs `Tools/CrewSkin.py` to bake all nine heads, including the roots and stubble, into `CrewSkin.png` using the existing crew artwork. Keep this shared map and the original PNGs alongside the FBXs.
- Use `-b --factory-startup -P Tools/JackalGunner.py -- Player` to replace `Assets/Shipwright/Resources/Hands/Player.fbx` and write the editable `Builds/Player/Player.blend`. Substitute `Sailor`, `Gunner`, `Shipwright` or `Physician` to rebuild just that role. The importer reads each horizontal UV tile as a material slot and combines the spread, curl and closed poses for each hand.
- Pass `BritishGunner`, `Captain`, `BritishShipwright` or `BritishRifleman` to the same script for the patrol. Each writes its own FBX and editable file in `Builds/<role>/<role>.blend`. Use `-b --factory-startup -P Tools/CrewModels.py` for the shared palette and tools. The combined `Crew.blend` keeps the older blockouts for reference. This command no longer exports any characters.
- Run `-solo -riflemanTest -patrolStudy` on a graphical client for a staged lineup, close views and a second lineup with muskets. It checks that the watch props stow and return, then measures [hand placement](muskets.md#british-hand-positions) on the posed meshes in carry and aim. Run `-solo -watchTest -patrolStudy -soundCheck` to capture the British gunner’s reload at 24 fps under `Builds/Watch` and record the game audio in the working directory.
- For firearm grips run Blender in background mode with the original `Flintlocks.blend` and then `BritishMuskets.blend`, each with `-P Tools/ExportLoadingHands.py`. The two generated pose tables in `Assets/Editor` include hand UVs and trigger weights. Regenerate both when changing the table format and update `FirearmRig` in the same change.
- The Windows client accepts `-solo -pistolTest -crewStudy` for staged deck portraits, all six holds, a reload for each family and a wrist alignment check. Use `-solo -pistolTest -actionClip -allFrames -soundCheck` for the first-person film. Run each in its own working folder.

Codex authored these character meshes and poses for this project. OpenAI image generation supplied `GunnerHide.png`, `GunnerHands.png`, `JackalFaces.png` and `JackalWeave.png` from the project's Weathered lineup and hand study, plus `MarineCloth.png` and `PatrolFaces.png` from the British concepts. The grips use the existing project weapons and hand meshes. No third-party character assets were added. Confirm redistribution rights before publishing.

Unity imports `Assets/Shipwright/Resources/ShipFinish.rigfinish` to bake shared wood and metal textures, relief maps and decorative meshes. ShipNormals smooths curved surfaces and projects metal textures on the two ships and the lower deck fittings. Keep the gun parts on their original materials. The gameplay camera uses high-quality SMAA to smooth the rigging when post-processing is on and no other anti-aliasing mode is selected.

The Jackal has a 1.30 m walkable opening above the hold stairs. The model importer fits the deck seams, coaming, rails and treads to the inset in DeckLayout. It also leads the two low lines over the shrouds to leave headroom for the [shared boarding plank](boarding.md). When changing the source FBX, check those named parts and run the walk and boarding tests.

ShipInlays places the compass roses, hatch straps, brass vents and room details in deck coordinates. They have no colliders. The original hulls and canvas still define shot contacts. The compass and gauges are decorative. After editing ShipInlays, reimport ShipFinish.rigfinish and check all six rooms both aboard and in the refit panel with `-solo -refitTest`.

The three British vessels are original Pirate Game art made in Blender by Codex for the director, reusing the project’s gun, helm, paint and crew designs. The director chose the hulls and batteries, plain sails, an ordered inspection line and a second armed patrol. After a successful [boarding](boarding.md), the after stairs lead down to each ship’s prize cargo.

The local BritishBrigs folder contains Patrol.blend, Heavy.blend and Brigantine.blend. To update all three runtime assets, use Blender 5.3 with `-b --factory-startup -P Tools/ExportFleet.py -- path/to/BritishBrigs` from the project root. The exporter bakes the opening trim and removes the posed watch. The game places its own crew and simulates flags. The FBXs use Git LFS. Keep their matching meta files, texture names and UV grids. The original BritishPatrol package is retained for earlier builds. No external meshes or textures are included. Confirm redistribution rights before publishing.

Red Jackal v01 is original project art created for Pirate Game with Codex and Blender 5.3 from the owner's approved sloop concept. The editable source and generation scripts are in the owner's RedJackal-Sloop-v01 package. The working asset is Assets/Resources/RedJackal.fbx. Its 10 original packed PNG images were extracted to JackalPaint with material names as filenames. No third-party ship meshes or textures were added. This local integration grants no separate redistribution license. Confirm rights before publishing.

For re-export use metre units, -Z forward, Y up, FBX units scale, applied mesh modifiers, external textures, no animation, meshes and empties only. Retain the socket empties. Keep the wheel and cannon pivots separate and verify alignment before changing bounds.

Keep `Rudder | stock axis Z` separate on every hull. Bind the shared `Rudder` after aligning each model to the deck. For a new stern design, check the hinge against both brass pins and verify the full 35° swing in each direction. Use the same bearing and deflection for projectile sweeps. Blade hits stop the shot and throw splinters without opening a hull leak.
