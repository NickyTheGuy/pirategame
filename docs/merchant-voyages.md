# Merchant voyages · PG-Test

Thirty NPC commissions use the same sea, gun crew, hull, sail, mast, boarding and prize systems as the fitted naval patrols. Free play starts with the sugar freighter between the escorts. Its successors share the three moving berths with both navies. The moored gunnery targets stay in place. The merchant ID identifies a design, independent of price or progression. Length selects weapons and boarding eligibility. [Civilian crews](merchant-crews.md) use their trading registry for clothes and voices. They flee when attacked and defend themselves while escaping.

## Play

Use matching voyage protocol 62 builds. In a normal voyage equip a T2 or larger pirate ship and hire carriers. See [boarding](boarding.md) and [cargo](cargo.md). For focused testing use either of the existing patrol launch options with a key from M01A through M15B.

- `-solo -patrolVoyage M11A -matchBoard` starts a fully hired ship facing an intact trader off starboard.
- `-solo -patrolBoard M11A -matchBoard` starts alongside with the target's sails disabled. Press **G**. In a fight use **4** for musket, **5** for cutlass, left click to attack and right click to guard.
- Try the open well on M02B, the sugar hoist on M11A and both batteries on M13A and M13B. Use **E** to take individual parcels after victory. Hired hands fetch from the same manifest. Walk back, stow with **E** by a free rack, then inspect with **E**. **G** recalls the boarding party.
- Six open boats and 24 below-deck holds provide 542 places in total. Each of the 4–44 loads per design has a separate origin and claim. Cargo depends on the drawn berth. The player still has to make room. Permanent deck dressing, tackle and furniture stay with the ship. Closed lids are cosmetic. The visibly fitted cannon and swivels use the naval battery simulation.

## Verification

Run from separate working directories so captures remain distinct. Use `-mute` on test clients and `-nosound` on headless servers.

- `-solo -warshipTest -merchantTest -merchantGuns` cycles all 30. It tests hull probes, independent canvas, mast breaks, live broadsides on armed ships, sinking depth, movement, both entry banks, routes to every rack, pickup conflicts, repeat boarding, generation changes and the replicated brig record.
- `-solo -moraleTest -patrolBoard M11A -matchBoard` stages casualties after the crew boards. The test waits for a parcel to reach home. A script sets the casualties, the normal morale and cargo systems decide the outcome.
- Run the [loopback](shared-voyages.md) server and two clients with `-moraleTest -patrolVoyage M11A` on all three. The fixture uses the existing T2 company. Check the intact-target rejection, the 28 parcels and the return trip.
- The regular `-warshipTest` continues to cover the two navies.

## Assets and rebuilding

The original Merchant Shipyard Blender drawings, layouts, trade marks and fittings were made for Pirate Game. Their wood, rigging and crate sources come from this project's BritishTierThree and HoldCargo work. They follow the existing project asset terms. No third-party ship artwork or external model service was used. The editable source package is the local MerchantShipyard folder beside the checkout. The playable meshes and bindings are included under Warships in Git LFS. A player build needs no Blender installation or external files.

To regenerate, run Blender 5.3 in background mode with `-P Tools/BakeWarships.py -- <MerchantShipyard> M01A M01B ... M15B`, listing all 30 keys. Run `python Tools/MerchantPlans.py <MerchantShipyard>` from the same checkout. The intermediate measurements in Temp/MerchantBake record the evaluated gun pivots and per-sheet vertex and triangle ranges. Keep the matching rig, mesh and plan together. Planking.waterlines also fixes the order used by the ocean, wake, rigging and deck shade importers.
