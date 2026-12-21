# Dockside crew management

Crew and Ship upgrades share a Shipwright window. Recruit, rotate the full-body inspection model, check skills and traits, and issue an order. Reopen Ship upgrades to see the same crew on the sloop model. The roster lasts for this session.

## Trying it in Unity

1. Open Singleplayer and press B while walking. Select Crew for recruitment. The editor inspection window is also available under Pirate Game > Shipwright > Ship upgrades. No launch flag is needed.
2. On the offline deck press **B** to open and close the window. Verify that walking and looking resume after closing. Apply refit changes the ship for this solo voyage. Online play uses the original loadout.
3. Select a recruit, drag to turn, scroll to zoom and right-drag to pan. Hire them and pick a duty other than their specialty. Switch tabs and check the assignment and appearance. Leaving the window open should never advance skills or trust.
4. Choose **Pirate Game > Shipwright > Check upgrade rules** for repeatable checks, including progression with explicit work and service inputs.

## Integration still needed

The models are static inspection meshes. Live walking, animation, AI tasks, saved crew and network orders remain outside this panel. The voyage authority will need to call `Crew.RecordService(hand, baseTrust)` for service credit and `Crew.RecordWork(hand, role, seconds)` for completed work. No watch timer runs in the UI. Provisional tuning gives a specialist 60% more XP in their specialty. One First Mate can be appointed at 60 trust and receives one effective level in every duty.

## Art and verification

The Shipwright geometry, scenery and UI shapes were drawn programmatically for Pirate Game. The [Smithsonian Ocean pirate history collection](https://ocean.si.edu/human-connections/history-cultures/pirates-golden-age) and period engravings of Anne Bonny, Mary Read and Bartholomew Roberts informed the clothing. No third-party scans or models are bundled.

The Unity Windows playtest covers the live ship and the inspection view. See [the Red Jackal test notes](../../../docs/red-jackal.md) for captures and the singleplayer refit test.
