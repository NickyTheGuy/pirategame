# Windward island walk

Build **Pirate Game → Build → Island Walk** with the pinned Windows editor or call `PirateBuild.WalkClient`. Run `Island Walk.cmd` for a first-person landing, or `Island Forests.cmd` for a close tree inspection. Both use 2560 × 1440 fullscreen with Direct3D 12 and the default graphics jobs. Both require Git LFS assets before building. No generated player is checked into Git.

In solo play, choose Shift+D → Scene → Island View. F5 switches between flight and walking, F6 returns to the ship, F7/F8 change islands, F9 toggles help, F10 visits a tree and F3 shows performance. Use WASD and mouse, Shift to run, Ctrl to crouch and Space to jump. The detailed palette covers the entire chart in Island View. Leaving restores the sailing terrain, coastal groves and normal scene controls. The island walker is local and does not change multiplayer authority or saves.

## Rendering and placement

The chart uses metre coordinates and deterministic placement. Ground elevation, slope, planting density, clearings and canopy cover determine the species mix. The radial cache holds 192 m of nearby placement data. Directional tree views extend to 6.2 km. At unit scale the 3D blend ends at 120 m for palms, 140 m for hardwoods, 60 m for shrubs, 42 m for understory and 32 m for grass. The ground views fade through the last 34 percent of 170, 140 and 110 m respectively.

Detailed sediment uses a 6.25 cm grid and blends into the chart within 16 m. A worker computes normals across tile boundaries. Pooled mesh buffers and an expanded candidate list keep the camera from rebuilding the entire placement set as it turns. The terrain shader keeps the UV distortion fixed in chart space. Fine geometry, shadow and soil tint share a staggered blend across the edge.

## Rebuilding and verification

Use `-solo -survey -forestBench` for the accelerated 51 m approach, first and repeated turns, two 12-second camera traversals at 2.45 m/s and screenshots. Use `-solo -survey -islandWalk -checkIslandWalk` for all landing points and blocked trunk approaches. The camera traversal tests streaming independently of input and collision.

Open Pirate Game → Art → Island Vegetation Settings. Island View loads the palette on first entry. Change the seed to produce a new layout or tune canopy, bushes, ground cover and debris independently. Default high water is 1.65 m and maximum slope is 24 degrees. Clearings use chart metres in the order east, north, radius. Use Reserve clearing at camera and Regenerate all islands in Play Mode to test a landing or settlement. Keep intended settings in the asset outside Play Mode. Rebuild Island Vegetation Palette refreshes the prefab references.

The [National Park Service coastal communities guide](https://www.nps.gov/cana/learn/nature/plants.htm) informed the transition from dune grasses through coastal shrubs to inland woodland. [Epic's foliage tools](https://dev.epicgames.com/documentation/unreal-engine/open-world-tools-property-reference?application_version=4.27) informed spacing, variation and shade. The thresholds are artistic choices for this map.

Ground relief profile (metres), by Codex. Unity procedural meshes for walking and close inspection. 0.0625 grid, rounded hollows to -0.055, stones 0.025–0.16 across, fluted valves 0.055–0.13 long, hardwood laterals taper over 1–3 m. Stream nearby only, no physics change. Original geometry, existing project materials and procedural colour. No external inputs.

Close pass by Codex. Original procedural valves 5.6–12.9 cm, flared hardwood bases taper to buried tips over 1.45–3.04 m before scale, low clustered groundcover. Visual geometry only. Uses existing Hardwood bark atlas upper half, directional UVs and tangent normals. Research references only, no third-party assets copied. [Shell guide](https://naturalhistory.museumwales.ac.uk/britishbivalves/resources/Rafting%20guide%20ENGLISH.pdf#page=17), [buttress profiles](https://www.columbia.edu/itc/hs/pubhealth/p6322/3_2004/Lecture10Slides.pdf#page=33), [hammocks](https://www.nps.gov/bicy/learn/education/hardwood-hammocks.htm).

Original source models and URP materials by Codex. No external inputs. Run Unity in batch mode with -force-d3d11 -executeMethod FoliageViews.Bake -quit, then copy Builds/TreeViews.png to Assets/IslandFlora/CanopyCards.png and Builds/LowViews.png to Assets/Windward/Resources/GroundCards.png, preserving their meta files. This replaces the single-view bakes. Tree spans and GroundSizes.txt set each orthographic frame in metres. Preserve the palette order in IslandFloraBuilder and the corresponding widths in VisibilityStreaming. Each sheet holds 4 by 2 directions, spaced at 45 degrees. The shader computes the relative yaw and blends the nearest pair. Both representations stay full size and use complementary screen coverage from 68% to 100% of the handoff distance. The lowest mesh fades rather than changing plant height. Litter fades out without a distant image. Terrain collision and tree placement are unaffected. A small cache outside the visible footprint supports quick turns.

FoliageViews.Bake resolves a 2 by 2 sample grid in linear light. Both atlases store premultiplied color with fractional coverage. Keep sRGB enabled, compression disabled, alpha dilation disabled and coverage rescaling disabled so color and alpha receive identical mip filtering. Canopies.shader divides by coverage once after blending directions. The cards use captured daylight without a second realtime shadow multiplier. The forest benchmark also writes Builds/CanopyCoast.png.

## Integration handoff

[Beach capture](IslandBeach.png) and [Windows measurements](WalkResults.txt) come from the 1440p player on an RTX 5070 Ti. Consecutive walking tests bracket the accelerated camera pass and spins. The first traversal still recorded a 26.67 ms outlier. The repeat peaked at 10.50 ms. Loading the initial footprint and four camera views trades startup time and memory for fewer first-use stalls. Landing and trunk checks and the survey pause and return test passed. Multiplayer and other platforms were not tested. No new network or saved settings are required.
