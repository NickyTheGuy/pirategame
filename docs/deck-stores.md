# Working decks

The director chose groups of gear by job, with more groups on the big ships and tidier navy decks. The sailmaker's corner on Widow’s Crown set the density. These are original visual fittings for all nine pirate hulls and both nine-tier navies, including the three classic practice brigs. They move with the ship and leave the combat, walking, salvage and repair rules alone. A water cask has no inventory. The shots in the racks do not count against ammunition.

## Look around

In Singleplayer open **B → Ships**. On Widow’s Crown look along the port rail by the wheel for spare canvas and a tool tray. Look to starboard for water casks and buckets. Go forward to see hanging rope, coiled line and racks of shot. Compare Red Jackal and Needlefish in the same menu. Visit the display rows to port and starboard or use `-solo -patrolBoard S9` to see a commissioned Spanish ship alongside.

PG-Test uses `-solo -dockTest -storesTest` with a graphics device. This checks both rows, visits all nine pirate ships, returns to the Jackal and flagship, then checks every patrol hull. It writes gameplay camera views under Builds. Use `-solo -dockTest` separately for wheel and stair access, `-solo -fleetService` for the batteries, `-solo -warshipTest` for the patrols and `-solo -fleetBoard` for boarding.

The design keeps the work areas out of the way of routine movement. They have no collision and a player can deliberately walk through them. Check active crew paths in crowded areas. Distant ships omit the detail with their other small fittings. The ship selection portraits and refit diagrams remain unchanged.

## Reference and art

The [Queen Anne’s Revenge project](https://www.qaronline.org/conservation/artifacts/tools-and-instruments) documents rigging, carpentry and sailmaking aboard the wreck. The [Greenwich marlinespike](https://www.rmg.co.uk/collections/objects/rmgc-object-70559) informed the small steel tool beside the mallet. [Naval History and Heritage Command](https://www.history.navy.mil/research/library/online-reading-room/title-list-alphabetically/o/origin-navy-terminology.html) describes the water cask. The [USS Constitution Museum](https://ussconstitutionmuseum.org/wp-content/uploads/2015/12/Crew-Questions-Answers-Feb.21.pdf#page=5) shows later examples of racks between guns. These are references for jobs and form. The groupings and colours are artistic choices.

All geometry and texture patterns were authored for Pirate Game. No external art or paid assets are needed. Edit [the layout list](../Tools/Stowage.py) in metres, then run `python -B Tools/DeckStores.py` with NumPy installed. The [generator](../Tools/DeckStores.py) writes one Git LFS asset under Resources/Dock. Keep its Unity metadata. The ship's +Z axis runs forward, +X to starboard, with Y measured from the main deck. Navy display heights account for the difference between the authored waterline and the commissioned hull.

The client combines each layout once per voyage and shares its mesh across ships of that design. It uses the existing woodwork shader and one renderer per nearby ship. The dedicated server has no deck view.
