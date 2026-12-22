# Red Jackal deck and cannons

Use the Bootstrap scene or the Windows client, then choose Singleplayer. The player starts between the aft guns and the steps. Turn around to climb to the wheel. To go below, walk forward around the mast to either side of the hatch. Drop into the opening near the mast or walk down from the bow end. Go around the mast post to reach the workbench. Walk up the stairs toward the bow to return. Jumping is limited to the upper deck because of the overhead beams.

## Coordinates and gameplay

The weather deck is the reference plane. Dimensions are in metres with the mast at the origin, +X starboard, +Z bow and +Y up. Hull length is 19 and beam is 5.70. The helm platform is at +0.45 and the hold floor is at -2.32. The wheel controls a persistent rudder and four sail settings. All four stations use the textured DeckCannon prefab in play and in the Shipwright. Look at a nearby free gun for the hand cursor and press E or left-click to take it. Press E to leave. The hold has one workshop position.

The client sends move direction, yaw and action bits. Offline play and the dedicated server both run DeckLayout.Motion. The same gravity and stair slope apply to both. You can stop and reverse on the stairs. Clients receive positions as before. Run matching clients and servers for the new deck and actions.

## Helm

Look at the wheel from the raised stern deck. Take it with E or left click, then tap W twice for half sail. Hold D briefly and release. The turn continues even if you press E to walk away. Another sailor can take over, inherit the wheel angle and hold Space to straighten it. Release Space early to keep a smaller turn. Tap S twice from half sail to furl and coast. Orbit with the mouse. Camera distance follows speed.

Compare a full-lock turn at half sail with one at full sail using the striped channel markers. They are temporary, fixed, non-solid reference points. The bow rises and falls over travelling swells. Turn broadside to feel the roll. The chase view follows the horizon, walking compensates for part of the tilt and gun sights stay aligned with the moving barrels. Wind, regional sea states and enemies are outside this test.

The authority samples the sea at five points each tick and shares the resulting heave, pitch, roll, rates and wave time. Walking stays in deck coordinates. The client draws the displaced surface and moored targets in that frame. The sea has no effect on the steering or propulsion tuning.

## Shipwright

Press B in Singleplayer while away from the gun controls. Choose a marker or a slot below the inspection model. Drag to orbit, scroll to zoom and right-drag to pan. Select a fitting or Remove, then Apply refit. Revert clears the draft. B or Esc closes the panel. A draft stays available when you reopen it. A new voyage resets the loadout.

Each of the four deck guns can be fitted independently. Removing one opens its walking space and disables gunnery there. Stand clear of an empty bay before reinstalling its equipment. The starter sloop has a single port-side bay below deck. Swap the workshop for pumps, infirmary, galley, powder room or cargo hold. The workshop cuts a patch from four seconds to three. Pumps clear 14 L per stroke instead of 10 L. The powder room shortens reload from 3.2 to 2.56 seconds. Sail changes and gun sizes appear aboard. The remaining performance and crew effects are planning values for future systems. Multiplayer keeps its shared starting loadout.

The inspection panel renders the imported hull and fitted meshes. The below-deck view cuts through the starboard side to show the same equipment that appears in the world. Tools/JackalFittings.py contains the original Blender 5.3 source for the five additional modules, built for this project with the Red Jackal geometry helpers. The original workshop is part of the hull asset. Keep the shared Socket_Refit_01 pivot and the JackalPaint material names when exporting.

## Damage control

Press **H** while walking in Singleplayer to stage a hit. The first hit from the weather deck opens the starboard midships section, beside the mast. Subsequent hits cycle through the sections. Below deck, stand next to a section to hit it again. Hold **Tab** for section health and bilge level. A small six-section diagram appears automatically during damage or flooding. Port is left when facing the bow.

1. Go below through the hatch. Follow the rushing water to the damaged section. To reach port aft, walk down the centre aisle past the refit bay, then step left before the casks.
2. Look at the hole from close range and hold **E** or the **left mouse button**. Holding **R** beside it also works. Releasing the key, climbing, leaving the area or taking another hit there interrupts work. The last strike leaves two boards over the hole and restores that section. Floodwater stays in the hold.
3. Hold **Q** anywhere below deck to bail. One sailor can bail while another patches. The pump room improves every completed stroke. Other rooms retain the basic bucket.

Each side has aft, middle and forward sections worth 100 health each. At 60 or lower, a section leaks 1.25 L/s. At 20 or lower that rate doubles. A practice hit deals 55 damage. Left alone, a single fresh hole fills the 100 L gameplay meter in 80 seconds. At full flood or zero total hull health, the voyage ends. Return to the main menu with **Esc**. On the server the next crew gets a new hull once everyone has left a lost ship.

![Patching a midships breach in the hold](red-jackal-repair.png)

![Bailing after the patch has stopped the water](red-jackal-bail.png)

### Crew drill

Start a local server from the project folder, then join from two copies of the same client using Multiplayer. The first arrival starts a leak. Anyone on foot can press **H** on a drill server, subject to a shared three-second cooldown. Normal servers ignore practice hit requests.

```powershell
./Builds/Client/PirateGame.exe -batchmode -nographics -server -bind 127.0.0.1 -repairPreview -logFile Builds/repair-server.log
```

The server or offline session owns the simulation. For future incoming projectiles, call `DeckSession.HitHull(impactId, localPoint, strength)` once on the authority after confirming the ship was struck. Use a unique ID across all guns in the voyage. X selects the side and Z selects the section, in metres relative to the mast. The client sends button states only. Server checks use the sailor's feet, current station and ladder state. One worker owns each patch. Snapshots include damage, patch ownership, progress, bilge level and strokes for late arrivals. There is no hostile ship firing yet.

## Practice gunnery

Look at a free gun and left-click or press E to take it. Aim with the mouse or arrow keys, then left-click to fire. You can aim throughout the reload. Early clicks do not queue shots. The dot is a fixed practice-range reference. Watch the buoy rise in the sight and time the shot. Both boards stay moored 38 metres to either side of the starting point. Try sailing away in a turn after firing. The ball inherits the muzzle's linear and angular motion at launch, then travels through the world under gravity and air resistance. A wave can intercept a low shot. The ball has a small random spread. A hit rocks the board and throws splinters. Lower the barrel to see a splash. Press E to step away at any time. A fired gun reloads on its own over 3.2 seconds, so another sailor can take over without cancelling the reload. Ammunition is unlimited. Practice shots do no hull damage.

The offline session and multiplayer server use the same GunBattery and GunCycle rules. The server checks the sailor's deck position, ownership, aim limits and reload. Aim, shot motion and results travel with the crew positions. A disconnect releases the gun. Use matching protocol version 5 builds. The old -gunnerPreview flag is no longer needed.

## Windows playtest captures

The Shipwright uses the Red Jackal hull and its equipped gun and sail meshes.

![Shipwright showing the four gun stations on the Red Jackal](red-jackal-shipwright.png)

The gameplay camera shows the galley in the single port bay after applying the refit.

![Galley installed in the hold on the port side of the Red Jackal](red-jackal-galley.png)

## Verification

- Run the client with `-solo -helmTest` to walk to the wheel, accelerate, leave a turn unattended, interrupt centering and coast to a stop. The test also checks a turning launch and a single wave impact. Compare the two side views in Builds/Swell.png and Builds/SwellNext.png. For a handoff, start a fresh dedicated server and launch two clients together with `-connect 127.0.0.1 -helmTest`. Check for **Helm disconnect underway** on the first pilot and **Helm test passed** on the other.

- Open `Assets/Scenes/Bootstrap.unity`, press Play and stay at the main menu. Run **Pirate Game > Checks > Deck startup**. This starts a solo voyage, takes and releases the nearby gun, then returns to the menu. Check the Console for the pass message and no exceptions. Run this after changing ship rendering or refits. Headless tests skip the views.

- **Pirate Game > Shipwright > Check hull damage** covers section mapping, repeated impacts, repair range, interruption, contention, volume, room bonuses and both loss conditions.
- **-solo -damageTest** checks access to all six sections and walks the sailor through a hit, a broken-off patch, a completed patch, bailing and loss. The graphical player saves gameplay camera captures in Builds. For a manual solo drill with an immediate leak, use **-solo -repairPreview**.
- With a fresh **-server -repairPreview** process, start two **-connect 127.0.0.1 -damageTest** clients about a second apart. Check for **Hull playtest passed** on both and one **Contested=True**. Repeat on a fresh server with **-dropPatch** on the first client. It leaves while repairing. The second should log **Contested=True Acquired=True** and pump dry.

- **Pirate Game > Shipwright > Check upgrade rules** checks equipment, crew, aim markers and clearance.
- **-solo -refitTest** exercises the menu, removal and reinstallation of all four guns, all six bay choices, live reload and reset. Use graphics for the UI and deck captures under Builds.

- **Pirate Game > Checks > Gunnery** covers range, aim limits, trajectory, spread, reload and station ownership on all four mounts.
- **-solo -cannonTest** chooses a firing angle for the current wave and runs a hit, a rejected second shot and an aim change during reload, a return to the deck, a fresh aim and a splash. With graphics enabled it saves five gameplay views in Builds. For a two-player run, start a fresh local server and launch two clients together with **-connect 127.0.0.1 -cannonTest**. Each client checks that it received the other gun's shot. Look for **Cannon test passed** in both logs.

- **Pirate Game > Check Red Jackal walk** checks the model, all six spawns, steps, wheel access, obstructions and a round trip from each side.
- **-solo -jackalTest** feeds movement to the normal fixed tick at the project's 50 Hz rate. Run with graphics enabled from the project folder. Check the log for Helm, Hatch, Workshop and Bow, the final round trip message and no errors. Inspect the PNG captures in Builds.
- **Tools/Smoke.ps1** checks the offline and server movement paths. The manual multiplayer check is to follow another sailor through the opening and confirm both remain on the same floor after returning.

## Art source

Red Jackal v01 is original project art created for Pirate Game with Codex and Blender 5.3 from the owner's approved sloop concept. The editable source and generation scripts are in the owner's RedJackal-Sloop-v01 package. The working asset is Assets/Resources/RedJackal.fbx. Its 10 original packed PNG images were extracted to JackalPaint with material names as filenames. No third-party ship meshes or textures were added. This local integration grants no separate redistribution license. Confirm rights before publishing.

For re-export use metre units, -Z forward, Y up, FBX units scale, applied mesh modifiers, external textures, no animation, meshes and empties only. Retain the socket empties. Keep the wheel and cannon pivots separate and verify alignment before changing bounds.
