# Clothing and crew inventory

On a normal voyage each player starts in the captain’s outfit with a double pistol sling. Hire up to two people through **B → Crew**. Each brings a loaded service flintlock in the pistol slot, a service cutlass in the melee slot and an outfit for their specialty. Reassigning a job keeps the same person, clothes and gear.

- Press **I** on foot. Drag a garment onto a matching slot or right-click it in your pack. Drag the character to turn the preview. Stow the extra pistols before removing a [pistol sling](pistol-straps.md).
- Press **9** to manage your hires. Choose a name above the two inventories. The hire is on the left. Drag between slots or click the source and destination. Right-click transfers to the other pack. Hold **Shift** for one item. Press **9** or **Esc** to close.
- Press **E** at the sea chest below deck to share items. Garments and ornaments go in general storage. Weapons go in the armory.
- An untouched recruit can leave with the issued kit. Once the hire’s inventory has changed, empty all fitted slots and the pack before dismissal.

## What other players see

Use protocol 45 for the server and all clients. The server checks ownership, revisions, fit, empty pistol seats and conflicting accessories. Each player receives their own pack and the full inventories of the people they hired. Everyone receives the visible garment cuts, accessories and occupied sling seats. A hire stays aboard with their gear locked on disconnect. A new voyage resets the inventories.

Headwear, upper layers, breeches and footwear use the four existing garment slots. A shirt change includes the coat, waistcoat and neckwear from the selected style. A hat includes its trim. Any of the five accessory slots can hold jewelry, job equipment or a pistol sling. Only one item fits each physical attachment, so glasses and an eyepatch conflict. Hair, facial hair and basic linen belong to the character and cannot be looted. Taking off a hat restores the full hairstyle.

The four specialties each have two outfit sets. Some have no hat. Nell is the only female recruit and appears among the physicians. Player appearances use the connection number for the voyage. Persistent character selection is outside this change. The starting weapons are real inventory items. Crew combat still uses the existing boarding and work routines.

## Runtime assets

The [shared prefab](../Assets/Shipwright/Resources/Wardrobe/CrewBases1710.prefab) uses the 02U mesh, both body fits, eight identities, 1K maps and twelve deformation helpers. [JackalRig](../Assets/Shipwright/JackalRig.cs) follows the deck animation bones after the weapon and tool poses. It supplies the same dressed geometry to the inventory and Shipwright previews. The old third-person skinned renderers are removed at spawn. Keep the original pose skeletons and first-person grip and sleeve assets in [Hands](../Assets/Shipwright/Resources/Hands). The British models are unchanged.

[WardrobeItems](../Assets/Scripts/WardrobeItems.cs) assigns wearable types and style numbers. These numbers are part of the network protocol. Each worn garment contributes a four-bit style. The five ornament positions each contribute an item byte. A stored garment also carries its cut in its serialized item byte. The sling uses its existing seat data. [Wardrobe.json](../Assets/Shipwright/Wardrobe/Wardrobe.json) describes the art bundles and attachment names.

The project owner directed the Golden Age Crew art. Codex prepared the game meshes, rig, fittings and materials in Blender using the project’s Tripo Studio assets and original generated portrait references. The local CrewBases release retains editable sources, art checks and generation records. The runtime files here are for local project use. No independent redistribution license is granted. Confirm source and redistribution rights with the owner before making this branch public. Keep the FBX in Git LFS.

## Player hands

On deck, the character’s own hands close around the pistol, musket or cutlass. [PlayerHands](../Assets/Shipwright/PlayerHands.cs) fits each joint to the grip, stock, cartridge and ramrod. The close camera retains its detailed hand meshes and takes skin colour from the selected portrait.

Use `-solo -pistolTest -handFit` with graphics to check all eight identities, including holstering during a reload. Inspect the wrist, trigger, supporting hand and loading poses under `Builds`. Release is checked against a second unarmed rig at the same point in its breathing cycle.

## Friendly weapon carry

The director chose a two-handed rest for muskets, with back carry while the hands are busy. Press 3 for the belt pistol, 4 for the musket, 5 for the cutlass and 6 or 7 for the starting sling. Press the same key again to put the weapon away. The lowered musket is visible when the hands are free. Select it before aiming or attacking. Move it to the pack to clear the hands. Hires wear their own fitted kit and use their equipped cutlass in the existing boarding poses. This pass leaves combat decisions and weapon ownership unchanged.

[WeaponKit](../Assets/Scripts/WeaponKit.cs) reads the service, fine and officer prefabs in `FriendlyArmoury`. The nine assets retain the fleet package paths and GUIDs. Keep a single copy when integrating the fleet. Friendly shot and reload timing comes from the existing player action. The stock, pan, muzzle, trigger and rammer follow the same grip axes in both views. All pistols use the reduced sling size on the 0.93-scale body. Long guns and swords use the authored metre scale.

The high byte of the existing appearance word carries two bits per base weapon slot and two for hand use. The low 56 bits still identify clothing and accessories. Extra pistols keep the separate seat map, including gaps and duplicates. Stored items, ammunition and charges stay private. This preview adds no new item types or AI attacks.

Run `-solo -strapTest` with graphics for all nine mounted and drawn models. Use `-server -strapTest` and two `-connect 127.0.0.1 -strapTest` clients to check the second hire’s musket, all ten pistol seats, and the observer’s return to rest.

## PG-Test

- Start with `-solo -clothingDrill` for two hires and spare clothes near the sea chest. Regular voyages start with open berths.
- Run `-solo -clothingTest` with graphics for all nine issued looks on all eight identities, mixed garments, conflicting ornaments, inventory dragging, changing hires, dismissal, replacement and deck captures. Only the automated transfer fixtures start with empty clothing slots.
- Use `-server -wardrobeTest` and two graphical clients with `-connect 127.0.0.1 -wardrobeTest`. The first player hires a gunner and a physician. The observer checks a full removal and restoration for that player and both recruits, including the hair, beard, linen and actual rendered accessories. Inspect the captures under each client’s `Builds` folder.
- Repeat with `-clothingTest` to check rejection of stale and unauthorized moves and ownership after a disconnect. Run `-strapTest` and `-inventoryTest` separately for live pistol seats and shared storage.
