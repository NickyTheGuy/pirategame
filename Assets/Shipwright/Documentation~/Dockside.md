# Dockside crew management

Crew and Ship upgrades share a Shipwright window. Recruit, rotate the full-body inspection model, check skills and traits, and issue an order. Reopen Ship upgrades to see the same crew on the sloop model. The roster lasts for this session.

## Trying it in Unity

1. Choose **Pirate Game > Shipwright > Ship upgrades**, then **Crew**. For the optional deck integration, turn on **Pirate Game > Shipwright > Enable B on deck** before Play and enter Singleplayer. Leave the gunnery preview off. A client built with this branch can also launch with `-solo -shipwrightPreview`.
2. On the offline deck press **B** to open and close the window. Verify that walking and looking resume after closing. The standard launch and online play are unchanged.
3. Select a recruit, drag to turn, scroll to zoom and right-drag to pan. Hire them and pick a duty other than their specialty. Switch tabs and check the assignment and appearance. Leaving the window open should never advance skills or trust.
4. Choose **Pirate Game > Shipwright > Check upgrade rules** for repeatable checks, including progression with explicit work and service inputs.

## Integration still needed

The models are static inspection meshes. Live walking, animation, AI tasks, saved crew and network orders remain outside this panel. The voyage authority will need to call `Crew.RecordService(hand, baseTrust)` for service credit and `Crew.RecordWork(hand, role, seconds)` for completed work. No watch timer runs in the UI. Provisional tuning gives a specialist 60% more XP in their specialty. One First Mate can be appointed at 60 trust and receives one effective level in every duty.

## Art and verification

The Shipwright geometry, scenery and UI shapes were drawn programmatically for Pirate Game. The [Smithsonian Ocean pirate history collection](https://ocean.si.edu/human-connections/history-cultures/pirates-golden-age) and period engravings of Anne Bonny, Mary Read and Bartholomew Roberts informed the clothing. No third-party scans or models are bundled.

The Windows UI viewer uses the same menu and model code with a desktop renderer. Its captures show the inspection view. The C# runtime and editor assemblies compiled and the rule checks passed. Confirm the shader, controls and gameplay camera in a licensed Unity session before integration. The local batch build could not connect to Unity Licensing.
