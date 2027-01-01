# Voyage animation playtest

For the Windows PG-Test, extract the complete archive. Start **Play PG-Test.cmd** for a boarding engagement or **PG-Test Gunnery.cmd** for station practice. Opening PirateGame.exe brings up the usual game. See [boarding](boarding.md), [hands](hands.md) and [pistols](pistol-straps.md).

## Rebuilding this local edition

The Git checkout holds the runtime, gameplay and model changes. The separate local production archive is in `Animation-Rebuild/Voyage` beside the worktrees. It contains the motion sources, editable actions, exports, contact records, build and capture scripts and evidence. Keep it with the checkout. The two Windows bundles are external to the player data folder. The packaging script checks their hashes and puts them next to the executable.

| File | Source relative to Animation-Rebuild | Purpose |
| --- | --- | --- |
| PG-Test.gunner | Shoulder/Isolated/Bundle/gunner | Existing Turn and approved B crew cut |
| PG-Test.voyage | Voyage/Isolated/Bundle/voyage | 70 sources and 18 local derivatives with contact data |

Build a clean committed checkout through the workspace Build-PirateGame.ps1 helper with the GunnerPilot worktree. Preserve the Unity log under Voyage/Records. For the follow-up test use Voyage/PackageEncore.ps1 with the matching short revision and a clear Encore output location. The original Voyage/Package.ps1 was used for the first release. Preserve both archives and their logs. Recheck the log for 88 Generic clips loaded and both bundles in the extracted player. A bare Unity build alone does not include the local animation library.

The later crew animation playtest can also read `PG-Test.musket` beside the executable. It supplies four synchronized musket takes for the 02U rig. Without this optional file, the game uses the existing musket poses. Keep the motion data and review recordings out of the public repository.

## Runtime ownership

Game simulation owns position, station use, hit outcomes, inventory and incapacitation. The client samples Generic Playables on PirateMaster 02U. VoyageMotion selects clips. VoyageSteps and VoyageFlight place the boots against the local deck or individual treads. Weapon, work, cargo, reach and stock helpers fit the grip to the displayed object. JackalRig and PirateModel resolve the dressed result. First person uses the same gameplay events and a separate view rig. Keep the approved early B warning, 0.38 s hire slash, 0.23 s player cut, 0.32 s backhand and 0.51 s chop. Pistol and musket reloads last 15 and 12 seconds. Revival lasts five seconds.

## Behaviour to retest

- Stand at the centre of a tight rack on tier seven with a full crew. Press G and watch the carriers pass. Giving a movement command cancels the short inboard step. Repeat while helping with the handle. Check both travel and interruption using the fleet boarding and live boarding tests.
- Approach the open Jackal hatch with a sailor beneath the drop. The landing must clear before you step off, and a second sailor cannot cut under you in the air. In the two-client damage test, check that the second sailor contests the patch. Give the first connecting client `-dropPatch` to test the handoff.
- Check the falling soles in both directions on the prize stairs. Watch the rifle heel around simultaneous hits and the first contact on a short returning cut. Repeat at quarter speed with the side camera. Keep the final guard and the early bayonet path in view.

- Follow the captain below on a rolling prize. The final approach connects the centre of the opening to the top tread. Test both fleets with the warship test and an actual live descent. A passing floor query alone cannot detect a blocked approach.
- Test attacks from both flanks. Hires prefer targets they can reach on their own level. Neighbours, rails and active swings limit a thrust or approach. Several opponents can still engage. The guard starts turning during recovery without receiving an earlier block.
- Interrupt loading and release either turn of the wheel. Gunner and gun use the same displayed travel. Check the free palm, sling and elbows through the catch.
- Watch an independent remote player step, jump, fall and revive while the local player works a station. Each has a separate walk state. Rejoin and compare wardrobe and weapon state.
- Keep the original fits and equipment. Recheck bindings on the dressed mesh after any import. Inspect the transitions between authored keys and the view through the player's own camera.

Animation generated with Uthana (uthana.com).
