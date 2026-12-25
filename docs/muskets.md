# British muskets and bayonets

## Try a musket

1. On the Red Jackal, go below deck and walk forward on the starboard side of the stairs. Face the sea chest by the barrels and press **E**.
2. Select any musket in the second armory row. Press **3**, **4** or **5** to exchange it for a pistol. Close the chest and press that number again to draw. Right-clicking a chest item takes it into your pack instead.
3. **Left click** for a bayonet thrust. **Hold right click** to sight along the barrel and **left click** once to shoot. Tap **R** once for a free 12-second reload. An empty musket still has its bayonet. A thrust cancels a reload. Tap **R** again after recovering to start over.
4. Open **I** and select a weapon to see its load state. Use **E** for ship interactions and aimed repairs while armed. Return scarce pieces to the chest before disconnecting. As with other gear, leaving the voyage discards your personal inventory.

A fresh voyage stocks one service, one fine and one officer’s musket. The director chose 75 damage per shot and 35 per thrust against British sailors only. All three have the same handling. Firearms leave hulls, sails, hires and players unharmed. A thrust never spends a shot. Swapping, stowing, taking a station or being stunned interrupts a reload. After re-equipping, start a fresh reload if needed.

**Practice at close range.** Launch with `-solo -bayonetDrill` for an optional British sparring partner on the Jackal’s upper deck, just aft of the mast on the port side. Collect a musket from the usual place. Try a shot followed by a thrust or three thrusts. The partner stands still, takes pistol, musket and bayonet damage and returns after ten seconds once the spot is clear. This partner only appears in the drill. Ordinary British sailors stay aboard their ships until boarding is available. Look for an exposed sailor on the quiet brig to port for ranged practice.

[Sea chest](musket-chest.png) · [Firing from the shoulder](musket-shot.png) · [Bayonet thrust](musket-thrust.png)

The deeper report and iron rod distinguish the musket from the pistol. See [firearm sound](flintlocks.md#firearm-sound) for the timing, source credits and listening checks.

## Implementation and checks

Use matching protocol 22 clients and server. Muskets share their inventory and firing code with [flintlocks](flintlocks.md) and use [character health](red-jackal.md#character-health) for British targets. The server resolves the weapon in the selected slot, its chamber, reload, attack timing and first exposed British hit. A shot uses the existing instantaneous 100 m sight line. The first tuning gives the bayonet 1.95 m of reach, a 0.16 s windup and 0.62 s between attacks. Check whether the point reaches where you expect at arm’s length.

- Run `-solo -musketTest` for the chest, grade swaps, a moored gunner, cover, damage, interrupted actions, holstering, reloads and a fresh voyage. A graphical run writes captures in Builds.
- On a fresh server, pass `-musketTest` to the server and both clients. The two players compete for the same officer’s musket. Both check the shot, thrust, reload, safe friendly crew and the return. Use `-connect 127.0.0.1` on clients for local play.
- Run the inventory, pistol, health and cannon drills separately. The optional solo sparring flag is independent of the automated tests.

## Art

The [models](../Assets/Resources/Muskets) and [transparent icons](../Assets/Resources/ItemIcons) are original Pirate Game work made by Codex from the separate BritishMuskets Blender study. Full geometry is for the player’s view. Lighter copies are for other sailors. Both grips use the project’s hand topology with the Jackal crew’s linen sleeves. The socket bayonets stay fitted. The lock and the two-handed pose move during firing and reloading. No other crew orders or AI equipment changed.

The service dog-lock draws on [Richard Woolridge’s 1704 musket](https://collection.nam.ac.uk/detail.php?acc=1984-08-96-1). The fine model takes cues from [John Dafte’s London musket](https://emuseum.colonialwilliamsburg.org/objects/43966/infantry-musket). The fictional officer’s commission pairs a crowned wind rose with the richness of [Henry Crisp’s presentation gun](https://www.memorialfund.org.uk/projects/17th-century-silver-mounted-sporting-gun). All three use the [early flat-bladed socket form](https://emuseum.colonialwilliamsburg.org/objects/29976/british-flatbladed-bayonet). No museum images or external models ship with the game. No separate public art licence was granted.

Git LFS supplies the FBX files. To regenerate the exports with the original study, run `blender -b --factory-startup --python-exit-code 1 -P Tools/ExportPistols.py -- --muskets path/to/BritishMuskets` from the project root in Blender 5.3. Keep the existing import metadata.
