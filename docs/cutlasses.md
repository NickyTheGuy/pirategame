# Sea cutlasses

## Try a cutlass

Press **5** to draw your service cutlass. For another grade, go below deck on the Red Jackal. The sea chest is on the starboard side just forward of the stairs. Look at it and press **E**. Select a different cutlass in the top armory row. Press **5** to exchange blades. Close with **I** or **Esc** and press the same number to draw. Press it again to stow.

Left click once per swing. Tap right click facing a bayonet to parry just before impact. A successful parry knocks the weapon aside and gives you time to counter with left click. Hold right click to stay in guard and take 25% less damage from frontal melee hits. Holding the button does not repeat the parry. Successive cuts alternate sides. Aim the centre dot at the sailor’s upper body and step close. Use **E** for stations, the chest and aimed repairs while armed. Try a [boarding fight](boarding.md) or launch with `-solo -bayonetDrill` and return to the upper deck after taking a sword. The British practice sailor is just aft of the mast.

[Sea chest](equipment-chest.png) · [Player view](cutlass-ready.png) · [Swing](cutlass-strike.png)

Four successive clicks give a diagonal cut, a rising return, a steep chop and a level backhand. Each has the same reach, contact time and recovery. The other players see the same sequence.

| Shared armory | Damage | Hits to defeat a sailor with 100 HP |
| --- | ---: | ---: |
| Service cutlass | 35 | 3 |
| Fine cutlass | 40 | 3 |
| Officer’s cutlass | 50 | 2 |

## Decisions and tests

The director chose one of each grade in the shared armory, a single alternating cut per click, 0.6 seconds between attacks and the damage above. Only British sailors are targets. The three blades share their timing and reach. Initial tuning uses 1.32 m to the body surface, a 48° arc and contact 0.23 seconds after starting. Compare with the 1.95 m bayonet. A cut prioritizes the aimed sailor, then checks either side for an exposed target. A swing can hurt only one sailor. The surface effects are cosmetic.

The solo game and dedicated server share the same hit checks. The server uses the selected item, inventory revision and player cooldown. Switching weapons cancels pending contact without clearing recovery. All players and the server need protocol 54 for the new equipment slots.

- Run `-solo -cutlassTest` to check the chest, cover, reach, alternating cuts, grade damage, defeat, interruption, hand poses, weapon changes and a fresh voyage. A graphical player saves captures under Builds. Add `-gripStudy` to record both officer cuts at 30 fps as `Grip00.png` through `Grip43.png`.
- Run `-cutlassTest` on a local server and two clients with matching versions. The test starts both sailors by the chest, contests the same officer’s cutlass, checks the shared parry pose, all four cuts and friendly safety, then returns the blade. Use `-connect 127.0.0.1` for the clients.
- Use `-inventoryTest`, `-musketTest` and `-pistolTest` separately to check the original equipment and storage paths.

## Art

The [models](../Assets/Resources/Cutlasses) and [transparent icons](../Assets/Resources/ItemIcons) are original Pirate Game assets created by Codex from the local Cutlasses study. The player sees detailed geometry. Other players see lighter models. The right hand has a cutlass-specific grip and shares the crew’s linen sleeve. The original study’s scabbards stay outside the game. No external models, textures or museum photographs are included. No separate public art licence has been granted.

The pose uses [first-person cutlass framing](https://x.com/SeaOfThieves/status/1415627725587505152) and the [Academy of Historical Fencing’s grip photos](https://swordfight.uk/hold-the-sword/) as visual references. The index sits just below the guard and the thumb crosses it toward the middle finger. The outer fingers tighten through contact and ease on recovery. The [hand study](hands.md) covers the full crew and the joint between the wrist and cuff.

The service guard draws on [Greenwich’s slotted iron hanger](https://www.rmg.co.uk/collections/objects/rmgc-object-78877). The fine grade pairs antler with brass after [a British hanger of 1690–1710](https://emuseum.colonialwilliamsburg.org/objects/79539/british-antler-and-brass-hilted-hanger). The officer’s piece combines the set’s wind rose with a sculpted lion inspired by a [zoomorphic pommel](https://emuseum.colonialwilliamsburg.org/objects/98826/british-dogs-head-hanger) and the dark and gold contrast of [a wealthy owner’s hanger](https://www.rijksmuseum.nl/en/collection/object/Hanger-of-Johannes-van-Leenen--edf2e5ee747af01965c908761973928d).

Use Git LFS for the FBX files. To regenerate from the separate study with Blender 5.3, run `blender -b --factory-startup --python-exit-code 1 -P Tools/ExportPistols.py -- --cutlasses path/to/Cutlasses` from the project root. For the two hand meshes alone, add `--grip-only` after `--cutlasses`. [CutlassGrip.py](../Tools/CutlassGrip.py) defines the fingers, wrist and sleeve axis. If you move the wrist, update the matching pivot in [CutlassView.cs](../Assets/Scripts/CutlassView.cs). Keep the import metadata.
