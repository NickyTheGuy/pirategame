# Working decks

The director chose groups of gear by job, with more groups on the big ships and tidier navy decks. The sailmaker's corner on Widow’s Crown set the density. These are original fittings for all nine pirate hulls and both nine-tier navies, including the three classic practice brigs. A water cask has no inventory. The shots in the racks do not count against ammunition.

## Look around

In Singleplayer open **B → Ships**. On Widow’s Crown look along the port rail by the wheel for spare canvas and a tool tray. Look to starboard for water casks and buckets. Go forward to see hanging rope, coiled line and racks of shot. Compare Red Jackal and Needlefish in the same menu. Visit the display rows to port and starboard or use `-solo -patrolBoard S9` to see a commissioned Spanish ship alongside.

PG-Test uses `-solo -dockTest -storesTest` with a graphics device. This checks both rows, visits all nine pirate ships, returns to the Jackal and flagship, then checks every patrol hull. It writes gameplay camera views under Builds. Use `-solo -dockTest` separately for wheel and stair access, `-solo -fleetService` for the batteries, `-solo -warshipTest` for the patrols and `-solo -fleetBoard` for boarding.

## Walking around stores

On Red Jackal, walk forward past the aft guns. The cask to starboard and the long canvas bundle to port stop movement. You can walk over the adjacent bucket and tool tray. Upright pin rails with hanging lines are also solid. Low shot racks and loose rope coils are walkable. The director requested solid large gear and clear lanes over small items. The exact split follows the height and bulk of the models.

[StorePlan](../Assets/Shipwright/StorePlan.cs) gives the solo and server simulation the same ship-local footprints. Crew navigation, detours and boarding use them too. A cask has a round footprint. A canvas roll and a pin rail have rounded ends. The clearance includes the sailor's radius and applies on the fitting's own level. Distance culling only affects the visuals.

Run the fleet tour above to test the split, forced movement across a footprint, backing out and deck separation. Use `-solo -trafficTest -spacingTest` for passing a stationary captain, `-solo -crewTest` for repairs and `-solo -grappleTest -spacingTest` for the three original patrols. The traffic drill checks the selected defender's own reload time. The grapple drill uses the original ships for its fixed crew slots. Use `-warshipTest` for the full navy roster.

For a dedicated check launch a server with `-server -batchmode -nographics -bind 127.0.0.1`, then two matching players with `-connect 127.0.0.1 -sprintTest -storesTest`. They walk up from opposite starting berths, hold against the canvas or barrel, reverse and report the contact positions. Use separate working directories for captures.

## Taking cover

The director asked for protection from pistols and muskets and for cannonballs to smash through. Try a shot into the middle of the Jackal's water barrel, then aim above the rim. [StoreCover](../Assets/Gunnery/StoreCover.cs) follows the visible shape, so exposed shoulders, gaps under a pin rail and the air over a canvas roll remain open. Crouching helps where the angle permits. The small walkable gear gives no cover. Both crews use the same rule.

The first live cannonball through a fitting destroys it. The ball can clear another fitting and still hit a sailor or the hull at full speed. Aiming previews leave everything in place. Splinters and cloth scraps fade and the space opens to movement and gunfire. The damage stays with each hull through ship changes. A new voyage or a replacement patrol starts intact. The exhibition fleet stays intact.

Run PG-Test with `-solo -coverTest` for six directions on each solid, both firearms, the enemy sight line, a shot through two casks, ship changes and a fresh voyage. Gameplay captures go to Builds. For the shared check run `-server -batchmode -nographics -bind 127.0.0.1 -coverTest` and two players with `-connect 127.0.0.1 -sprintTest -coverTest`. Both players hold against the gear until the server fires. Both should walk through and see the same broken patrol cask. Use matching voyage builds (protocol 47).

## Reference and art

The [Queen Anne’s Revenge project](https://www.qaronline.org/conservation/artifacts/tools-and-instruments) documents rigging, carpentry and sailmaking aboard the wreck. The [Greenwich marlinespike](https://www.rmg.co.uk/collections/objects/rmgc-object-70559) informed the small steel tool beside the mallet. [Naval History and Heritage Command](https://www.history.navy.mil/research/library/online-reading-room/title-list-alphabetically/o/origin-navy-terminology.html) describes the water cask. The [USS Constitution Museum](https://ussconstitutionmuseum.org/wp-content/uploads/2015/12/Crew-Questions-Answers-Feb.21.pdf#page=5) shows later examples of racks between guns. These are references for jobs and form. The groupings and colours are artistic choices.

All geometry and texture patterns were authored for Pirate Game. No external art or paid assets are needed. Edit [the layout list](../Tools/Stowage.py) in metres, then run `python -B Tools/DeckStores.py` with NumPy installed. The [generator](../Tools/DeckStores.py) writes the mesh library DeckStores.bytes and shared placements Stowage.bytes under Resources/Dock. Keep both Git LFS assets and their Unity metadata together. The ship's +Z axis runs forward, +X to starboard, with Y measured from the main deck. Navy display heights account for the difference between the authored waterline and the commissioned hull.

Intact ships of the same design share one combined mesh. A damaged ship builds a private mesh when its damage changes. The client uses the existing woodwork shader and one renderer per nearby ship. The server reads only the three solid meshes for shot tests. Each ship can have up to 32 solid fittings in its snapshot, with 29 on the busiest current deck.
