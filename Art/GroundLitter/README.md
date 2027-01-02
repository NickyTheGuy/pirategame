# San Telmo ground litter
Original fictional scenery by OpenAI Codex, Blender 4.5.3 and NumPy. Uses this project's original shrub surface generator with a dry palette and a new seed. No outside assets. Preview floor uses Windward sand from this project. Review release disclosures before publishing.
Static, two-sided, non-colliding accents for level sand and soil, viewed from 40 cm or more. Root at footprint centre on ground. Target under 6000 triangles each, one shared 2K atlas with grain running along the blades. Single mesh per variant, cull below 1% screen height.
Approximate plan lengths in cm
Grape Fall 32, Palm Ribbon 44, Forked Twig 42, Split Husk 16, Rust Leaves 42, Palm Tip 66, Seed Spill 22, Driftwood 53, Bloom Fall 30, Old Frond 86, Curled Bark 33, Forest Floor 60.
In Unity URP choose Pirate Game > Art > Build Ground Litter to generate 12 prefabs with shared material. Place manually on flat areas. No scene changes. Rebuild with Blender 4.5.3 -b --factory-startup --python-exit-code 1 -P Art/GroundLitter/litter.py followed by check.py. Seed 940 plus model index. Catalog uses OptiX. Measured 576 to 5760 triangles each. Dimensions are footprint extents in the sheet. Unity rendering and performance unverified.

Close camera review uses Art/TropicalShrubs/closeups.py with both packed sources. Thin surfaces use two-sided shading and transmission, with a rougher underside in Unity. Blender material approximates the game shader. These assets do not implement camera collision. Test wind and camera near clipping in Unity before release.
