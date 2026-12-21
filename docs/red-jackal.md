# Red Jackal deck and cannons

Use the Bootstrap scene or the Windows client, then choose Singleplayer. The player starts between the aft guns and the steps. Turn around to climb to the wheel. To go below, walk forward around the mast to either side of the hatch. Press F once to use the ladder. Go around the mast post to reach the workbench. Return to the foot of the ladder and press F to come up on the bow side. Jumping is limited to the upper deck because of the overhead beams.

## Coordinates and gameplay

The weather deck is the reference plane. Dimensions are in metres with the mast at the origin, +X starboard, +Z bow and +Y up. Hull length is 19 and beam is 5.70. The helm platform is at +0.45 and the hold floor is at -2.32. The wheel is decorative. The four guns use the carriages, wheels and barrels in the ship model. The hold has one workshop position. A guard around the hatch prevents accidental falls.

The client sends move direction, yaw and action bits. Offline play and the dedicated server both run DeckLayout.Motion. They validate hatch proximity and move feet through the opening. Clients receive positions as before. Run matching clients and servers for the new deck and actions.

## Shipwright

Press B in Singleplayer while away from the gun controls. Choose a marker or a slot below the inspection model. Drag to orbit, scroll to zoom and right-drag to pan. Select a fitting or Remove, then Apply refit. Revert clears the draft. B or Esc closes the panel. A draft stays available when you reopen it. A new voyage resets the loadout.

Each of the four deck guns can be fitted independently. Removing one opens its walking space and disables gunnery there. Stand clear of an empty bay before reinstalling its equipment. The starter sloop has a single port-side bay below deck. Swap the workshop for pumps, infirmary, galley, powder room or cargo hold. The powder room shortens reload from 3.2 to 2.56 seconds. Sail changes and gun sizes appear aboard. The remaining performance and crew effects are planning values for future systems. Multiplayer keeps its shared starting loadout.

The inspection panel renders the imported hull and fitted meshes. The below-deck view cuts through the starboard side to show the same equipment that appears in the world. Tools/JackalFittings.py contains the original Blender 5.3 source for the five additional modules, built for this project with the Red Jackal geometry helpers. The original workshop is part of the hull asset. Keep the shared Socket_Refit_01 pivot and the JackalPaint material names when exporting.

## Practice gunnery

Press E at a free gun, move the mouse or use the arrow keys to aim, then left-click to fire. The white dot is calibrated for the buoy. The ball has a small random spread. A hit rocks the board and throws splinters. Lower the barrel to see a splash. Press E to step away at any time. A fired gun reloads on its own over 3.2 seconds, so another sailor can take over without cancelling the reload. Ammunition is unlimited. The ship stays moored and practice shots do no hull damage.

The offline session and multiplayer server use the same GunBattery and GunCycle rules. The server checks the sailor's deck position, ownership, aim limits and reload. Aim, shot motion and results travel with the crew positions. A disconnect releases the gun. Use matching protocol version 2 builds. The old -gunnerPreview flag is no longer needed.

## Windows playtest captures

The Shipwright uses the Red Jackal hull and its equipped gun and sail meshes.

![Shipwright showing the four gun stations on the Red Jackal](red-jackal-shipwright.png)

The gameplay camera shows the galley in the single port bay after applying the refit.

![Galley installed in the hold on the port side of the Red Jackal](red-jackal-galley.png)

## Verification

- **Pirate Game > Shipwright > Check upgrade rules** checks equipment, crew, aim markers and clearance.
- **-solo -refitTest** exercises the menu, removal and reinstallation of all four guns, all six bay choices, live reload and reset. Use graphics for the UI and deck captures under Builds.

- **Pirate Game > Checks > Gunnery** covers range, aim limits, trajectory, spread, reload and station ownership on all four mounts.
- **-solo -cannonTest** runs a hit, a second click while reloading, a return to the deck, a fresh aim and a splash. With graphics enabled it saves five gameplay views in Builds. For a two-player run, start a fresh local server and launch two clients together with **-connect 127.0.0.1 -cannonTest**. Each client checks that it received the other gun's shot. Look for **Cannon test passed** in both logs.

- **Pirate Game > Check Red Jackal walk** checks the model, all six spawns, steps, wheel access, obstructions and a round trip from each side.
- **-solo -jackalTest** feeds movement to the normal fixed tick at the project's 50 Hz rate. Run with graphics enabled from the project folder. Check the log for Helm, Hatch, Workshop and Bow, the final round trip message and no errors. Inspect the PNG captures in Builds.
- **Tools/Smoke.ps1** checks the offline and server movement paths. The manual multiplayer check is to follow another sailor through the opening and confirm both remain on the same floor after returning.

## Art source

Red Jackal v01 is original project art created for Pirate Game with Codex and Blender 5.3 from the owner's approved sloop concept. The editable source and generation scripts are in the owner's RedJackal-Sloop-v01 package. The working asset is Assets/Resources/RedJackal.fbx. Its 10 original packed PNG images were extracted to JackalPaint with material names as filenames. No third-party ship meshes or textures were added. This local integration grants no separate redistribution license. Confirm rights before publishing.

For re-export use metre units, -Z forward, Y up, FBX units scale, applied mesh modifiers, external textures, no animation, meshes and empties only. Retain the socket empties. Keep the wheel and cannon pivots separate and verify alignment before changing bounds.
