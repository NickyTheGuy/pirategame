# Windward Banks III in Singleplayer

The map director requested the deeper archipelago with the current game’s water physics. This build combines the chart with the six British ships, wave-driven flooding and the living ocean. The test uses Singleplayer in Bootstrap. The original map editor and trial scene stay separate.

Start the Windows client and choose Singleplayer, or launch with `-solo`. Turn around, walk up the stern steps and take the wheel with E. Tap W three times for full sail. Hold A or D to steer. Hold Space to center the wheel. Tap S to reduce sail. E releases the wheel. Hold M for the chart. Sailing continues while the chart is visible.

The existing simulation drives sail changes, heave, pitch, roll and flooding. The camera sees farther in this voyage and the existing ocean mesh extends its outer row to the horizon. The islands use the same moving coordinate frame as the practice targets. The windward heading at the origin maps to 282 degrees on the north-up chart. The start is at 9.3 km east and 7.04 km north of the southwest corner. The three inspection ships remain anchored to port. The British patrol starts ahead and to starboard. Sail straight at half sail to meet it.

The geometry and chart are original Windward Banks III data from the deeper revision. WindwardBottom.bytes stores 3600 by 2400 signed little-endian 16-bit heights in decimeters from sea level, gzip compressed, north row first. The colors and shoreline materials are for testing. The local preview blocks translation in water shallower than 2.5 m but allows turning away under sail. It does not simulate grounding damage. Multiplayer stays on the normal practice ocean. There are no new ports or landing mechanics. Patrol navigation uses the existing open-ocean logic and does not plan around islands.

For review, check the view ahead from the wheel and the turning room around the first island. The map director decides whether the distances feel right. Terrain tests on this branch do not imply multiplayer approval.

## Playtest results

The original chart test ran on a Windows client built on e3df525. The solo helm, patrol and incoming broadside tests passed. The patrol passed at 37.5 m and the Red Jackal had 96 integrity after the salvo. The starting water depth was 66.1 m. Multiplayer and patrol navigation near land were not tested.

![Windward Banks from the helm during the solo test](windward-helm.png)
