# The enemy watch

**Try a boarding.** Launch with `-solo -boardingDrill`. Press G for the two hires to rig the crossing. Draw your cutlass with 5. Watch the kneeling fire, rush and guards falling back to reload. An enemy pressed while loading can abandon the cartridge and return to melee. Try `-solo -rifleFireDrill` for a moving pass.

**Inspect the art.** Launch with `-solo -watchDrill`. The four roles cycle from kneeling to aimed fire, loading, a melee exchange and a second draw. The drill uses the deck actors with scripted timestamps on the Jackal. It does no damage. Each pass advances one grade and the next fleet follows Officer.

| Key | Action |
|---|---|
| 1, 2, 3, 4 | Captain, gunner, shipwright, rifleman |
| Tab | Full watch |
| A / D | Orbit |
| W / S or wheel | Zoom |
| Space / R | Pause or resume / restart |
| F / T | Change fleet / grade |
| Esc | Close the drill |

## Integration

The existing six vessels are British tiers 1–3. All use the Green watch and Service finish. The 02U roster maps ships 4–6 to Seasoned and Fine, 7–9 to Veteran and Officer. Spanish uniforms and higher grades are available in the drill. There are no new hulls or patrol spawns. The crew use the existing male portraits.

The rifleman keeps one musket with its fixed bayonet. British captains carry hangers, Spanish captains cup-hilt swords, gunners cutlasses and shipwrights axes. Each has a flintlock pistol. The existing firearm and single-handed cut states select the visual prefab for the role. The opening shot and existing 35-point unblocked defender hit retain their tuning. Blades use the existing cutlass measure. The rifleman keeps the longer bayonet reach and stock attack. Reload durations follow the player's 12-second musket and 15-second pistol. The server still owns hits and actions. Use matching builds on protocol 45. Player inventory and friendly loadouts are unchanged.

[The roster](../Assets/PG_Enemy1710/Uniforms.json) and [prefab](../Assets/PG_Enemy1710/Resources/EnemyCrew.prefab) use the [shared wardrobe](wardrobe.md). The 24 uniforms have close and distant meshes. [FleetWatch](../Assets/Shipwright/FleetWatch.cs) seats hand targets after the deck actions. [WatchFirearm](../Assets/Scripts/WatchFirearm.cs) uses the existing third-person reload path, a cartridge and the gun's actual pivot and ramrod. Independent action clips animate the lock. The blade meets the pistol wrist at the belt. This is a handoff with one visible weapon. There are no persistent scabbards or holster items. Inactive legacy meshes and the original pose skeletons remain available for existing tools and comparisons.

## PG-Test checks

- `-solo -watchFit` checks both fleets and all grades and captures movement frames in Builds. It verifies the firing wrist against each weapon marker, barrel handling, hammer travel, ramrod alignment and exchanges in both directions.
- `-solo -rifleFireTest -reloadStudy` follows a live rifleman through a full reload. `-solo -boardingTest` drives a boarding and a reversal.
- Run the dedicated server and two graphical clients with `-rifleFireTest`, then a fresh session with `-boardingTest`. Check the first visible frame when the patrol approaches, reload behind cover, switching after a shot, both outcomes and recovery. Use the [project instructions](../README.md) for startup.
- Review tight cuffs, hat edges and coat folds in extreme poses. Joint checks measure target alignment. They do not test every triangle or fingertip.

The project owner directed the original wardrobe and weapons. Codex prepared fitted clothing from the project's Tripo Studio sources and built the articulated weapon masters in Blender. The single-piece gun studies serve as finish references. Local generation records and editable sources live in EnemyCrew1710/Production. Keep the FBXs in LFS. Confirm rights before making the art public. No separate redistribution license is granted.
