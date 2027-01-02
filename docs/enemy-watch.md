# The enemy watch

**Board a patrol.** `-solo -patrolBoard S4` starts the T3 Needlefish beside San Sebastián with four hires and the enemy sails down. Press G to grapple, then draw your cutlass with 5. Follow a plank and stay clear of the opening volley. After victory G recalls the party. Use B1–B9 or S1–S9 to choose a ship. The drill starts you on the Black Kite for T1–T3, or one tier below the opponent for T4–T9. With `-solo -patrolVoyage S9` the flagship sails in formation. Take a T8 or T9 ship, hire enough hands and disable every working sail or bring down its mast before boarding. See the [boarding rules](boarding.md#give-the-order).

| Ship tier | Watch | Weapons | British crew | Spanish crew |
|---|---|---|---|---|
| 1–3 | Green | Service | 4 / 8 / 15 | 4 / 12 / 15 |
| 4–6 | Seasoned | Fine | 38 / 50 / 64 | 29 / 48 / 62 |
| 7–9 | Veteran | Officer | 76 / 94 / 118 | 76 / 94 / 118 |

**Try a boarding.** Launch with `-solo -boardingDrill`. Press G for the four hires to rig the Black Kite's two planks. Draw your cutlass with 5. Watch the kneeling fire, rush and guards falling back to reload. An enemy pressed while loading can abandon the cartridge and return to melee. Try `-solo -rifleFireDrill` for a moving pass.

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

The moving column opens with the British T1, Spanish T4 and British T7. Each moving berth cycles through its own replacement list on sinking. The existing three British practice ships remain at anchor. The patrol uses one formation and the same target. All four roles receive the full weapon grade of their ship, including non-captains. Grade changes the issued model and finish. Existing enemy damage, reload timing and player equipment are unchanged. The crew use the existing male portraits.

The server sends the ship commission with each slice of its roster on protocol 59. The frigates and 100-gun flagships keep the existing broadside cadence. The simulation rotates through the gun ports and checks their assigned gunners. The replicated port index selects the individual barrel, carriage and trucks. The original reload clock drives traverse, pitch, recoil and return. The muzzle position includes the scale of the gun. A submerged muzzle must clear the water before firing.

The nearest hands secure the entry. Other defenders hold their decks until approached. Once boarders move up the plank, the captain’s two escorts and the upper sentries can engage exposed boarders up to 45 metres away. They prefer targets on the prize, pause to aim, then commit to a direction 0.22 seconds before firing. They hold fire if an ally crosses the muzzle. The captain stays on blade duty. On a deep quarterdeck the forward sentries can see approaches hidden from the wheel. The high freeboards need a longer plank. Its length follows the span during the throw. The prize rack sits below the first aft staircase or on deck on the galliot.

The 15 new combat hulls come from the project's local AdmiraltyFleet and ArmadaFleet Blender masters and the BritishFleet47 and ArmadaFleet station plans. The game uses full walking decks, crew-free hull meshes, separate collision meshes and a distant index set. [BakeWarships.py](../Tools/BakeWarships.py) and [WarshipPlans.cjs](../Tools/WarshipPlans.cjs) rebuild them. The renderer and baker extend the project's Fleet Dock work. Keep Warships/*.bytes in LFS. Retain source and licensing records with the local art. No redistribution rights are implied.

The rifleman keeps one musket with its fixed bayonet. British captains carry hangers, Spanish captains cup-hilt swords, gunners cutlasses and shipwrights axes. Each has a flintlock pistol. The existing firearm and single-handed cut states select the visual prefab for the role. The opening shot and existing 35-point unblocked defender hit retain their tuning. Blades use the existing cutlass measure. The rifleman keeps the longer bayonet reach and stock attack. Reload durations follow the player's 12-second musket and 15-second pistol. The server still owns hits and actions. Use matching builds on protocol 59. Player inventory and friendly loadouts are unchanged.

[The roster](../Assets/PG_Enemy1710/Uniforms.json) and [prefab](../Assets/PG_Enemy1710/Resources/EnemyCrew.prefab) use the [shared wardrobe](wardrobe.md). The 24 uniforms have close and distant meshes. [FleetWatch](../Assets/Shipwright/FleetWatch.cs) seats hand targets after the deck actions. [WatchFirearm](../Assets/Scripts/WatchFirearm.cs) uses the existing third-person reload path, a cartridge and the gun's actual pivot and ramrod. Independent action clips animate the lock. The blade meets the pistol wrist at the belt. This is a handoff with one visible weapon. There are no persistent scabbards or holster items. Inactive legacy meshes and the original pose skeletons remain available for existing tools and comparisons.

## PG-Test checks

- `-solo -warshipTest` checks the two fleets across all tiers. Add `-raidTest` to an alongside start to drive the crossing. Use `-warshipTest` on two connected clients and their dedicated server to check the moving formation. Use `-classicPatrol` for old diagnostics dependent on fixed brig geometry.
- `-solo -watchFit` checks both fleets and all grades and captures movement frames in Builds. It verifies the firing wrist against each weapon marker, barrel handling, hammer travel, ramrod alignment and exchanges in both directions.
- `-solo -rifleFireTest -reloadStudy` follows a live rifleman through a full reload. `-solo -boardingTest` drives a boarding and a reversal.
- Run the dedicated server and two graphical clients with `-rifleFireTest`, then a fresh session with `-boardingTest`. Check the first visible frame when the patrol approaches, reload behind cover, switching after a shot, both outcomes and recovery. Use the [project instructions](../README.md) for startup.
- Review tight cuffs, hat edges and coat folds in extreme poses. Joint checks measure target alignment. They do not test every triangle or fingertip.

The project owner directed the original wardrobe and weapons. Codex prepared fitted clothing from the project's Tripo Studio sources and built the articulated weapon masters in Blender. The single-piece gun studies serve as finish references. Local generation records and editable sources live in EnemyCrew1710/Production. Keep the FBXs in LFS. The owner cleared this artwork for publication in this repository. No separate redistribution license is granted.
