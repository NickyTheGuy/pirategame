# Hands on deck

Start a Windows player with `-solo -pairedBoardingDrill`. Press **G** at the rack. Watch the fingers open after the throw, curl around the chain, and rise together under the tilted plank. After it lands, draw the cutlass with **3**. Alternate single left clicks and tap right click to parry. See [boarding](boarding.md) and [cutlasses](cutlasses.md) for the drills.

## Movement references

- [Forearm rotation and wrist motion](https://pubmed.ncbi.nlm.nih.gov/25097812/) informed the separate roll at the cuff. The palm can bend while the forearm turns.
- [Hand shaping during a reach](https://pmc.ncbi.nlm.nih.gov/articles/PMC6757566/) and [different kinds of grasp](https://pubmed.ncbi.nlm.nih.gov/35684800/) informed the spread, cup, wrap and release. Compare a round shot to a narrow handle.
- [Sword grips](https://swordfight.uk/hold-the-sword/) informed the steady thumb and index finger. [Hammering kinematics](https://pubmed.ncbi.nlm.nih.gov/20610055/) informed the follow-through of the mallet. These are visual guides. Timing and reach follow the game.

## Rig notes

All nine crew models come from [JackalGunner.py](../Tools/JackalGunner.py). Preserve the existing hand size and the 48 mm rammer. Export mirrors X. HandL is the sailor’s right hand. Local down points from wrist to knuckles and local forward follows the shaft toward the thumb. Each Roll bone shares its wrist pivot and follows the forearm. Include both Roll bones when cropping the first-person sleeves.

[FreeHands.cs](../Assets/Shipwright/Editor/FreeHands.cs) packs the relaxed, spread, cupped and wrapped shapes at weights 0, 30, 65 and 100. Handle adds the difference between the narrow grip and full wrap. Shot has its own thumb span. The service musket has separate contacts for the stock, lock, paper and ramrod.

For the player and physician, the rum bottle uses the narrow handle pose. The importer fits the index finger to the wax rim and opens the little finger over the wider glass shoulder. The bottle follows the palm as the forearm turns. The grip is centred 197 mm above the base in the original model.

The right hand uses `SlapL` for the revival. The importer starts from `SpreadL` and bends each finger around its three joints, keeping the nail with the fingertip. The relaxed, raised and contact shapes sit at weights 35, 72 and 100. The ring and little fingers retain more curl during the wind-up. The wrist turns palm-in for the side of the cheek. The swing takes 83 ms after the wind-up, travels about 26 mm with the head, then rebounds on the same side. The camera stays on the original face position.

The player’s weapons use separate near and far meshes. [FirearmRig.cs](../Assets/Editor/FirearmRig.cs) packs the cutlass grip pressure and skin coordinates for the shared weapon shader. All mesh and texture data are original project assets. No outside photos or recordings are bundled.

## Repeatable checks

Run each flag set separately from a working directory containing a writable `Builds` folder. Use a graphical player for captures.

| Solo flags | What to inspect |
| --- | --- |
| `-solo -wardrobeStudy -handStudy` | Both wrist pivots, moving poses, prop release, cargo contacts and close-ups. Add `-filmHands` for 30 fps studies. |
| `-solo -reviveTest` | Check `InHand`, `RumThumb` and `RumFingers` for contact on both sides of the bottle. The test checks wrist alignment, grip stability during the pour and release after the last bottle. Add `-filmRevive` to record the full motion and check palm speed, cheek contact, rebound and head recoil at 50 fps. Inspect `Close2` through `Close4` from the eye line and `Back2` through `Back4` from above the knuckles for crowding as the hand opens and relaxes. |
| `-solo -watchTest` | Both batteries, open fingers on pickup, grip during both tamps and release. |
| `-solo -pairedBoardingTest -boardingClip` | Captain’s actual view of both chains and four hands on the plank. |
| `-solo -cutlassTest -gripStudy` | Guard and both directions of cut. |
| `-solo -pistolTest -actionClip -allFrames` | Pistol and musket reloads, rod drift, rotation and sleeve clearance. |
| `-solo -pistolTest -crewStudy` | Remote weapon wrists and sleeves. |
| `-solo -riflemanTest -patrolStudy` | Four British roles at port arms and aim. |
| `-solo -rifleFireTest -reloadStudy` | Cartridge, both rod turns and support hand. Add `-marineStudy` for the closer view. |
| `-solo -lootTest`, `-solo -splinterTest`, `-solo -fallTest -riflemanDrill -poseStudy` | Carry, shielding and deck contact. |

The isolated study cycles the bodies through poses. Use the live drills to judge timing with moving props, other sailors and the ship. Contact checks measure named points. They cannot rule out every intersection between triangles.
