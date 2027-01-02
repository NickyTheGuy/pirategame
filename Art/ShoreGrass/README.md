# San Telmo shore grasses

Original botanical studies by OpenAI Codex for Pirate Game. Warm coastal daylight, historical setting, decorative and noninteractive. Model in metres for a walking camera approaching within 0.7 m. Root pivot at sand height, no collider. Limit each near clump to 2,500 triangles and far mesh to 500. Wind flexes the tips.

Design profiles before detailing, with approximate height and spread

    Salt Mat     0.16 x 0.62    low creeping fans
    Lime Fan     0.34 x 0.55    curved green blades, pale margins
    Blue Dune    0.56 x 0.75    broad glaucous folded blades
    Straw Curl   0.43 x 0.78    bleached wiry arches with dark bases
    Sea Oats     1.12 x 0.68    tall stems above fine leaves, paired seeds

Visual references only, no image content distributed or sampled. Treat photos as restricted to their owners. All mesh, material and bitmap data generated from scratch in Python, NumPy and Blender 4.5.3. No third-party redistributable assets or attribution dependencies. Review platform disclosure before release.

- [Seashore dropseed](https://www.knowyourweeds.com/es/weeds/Sporobolus_virginicus)
- [Bitter panic grass](https://dunescience.com/panicum-amarum/)
- [Sea oats on Gulf Coast dunes](https://www.exclusive30a.com/blog/fall-on-30a-best-time-to-visit-florida-s-gulf-coast)


## Deliverables

Ground contains 12 repeating 1024 x 1024 texture sets in PNG. Each has sRGB Color, linear Roughness and tangent Normal (+Y). Try 0.8 to 1.3 m repeats. In URP Lit convert roughness to smoothness by subtracting the scalar from 1. The grass shader reads roughness directly. The grass preview blends Salt Mat and Straw Curl into the beach through the SHORE_GRASS keyword. It remains off for the normal map. Textures.png runs from Salt Mat to Sea Oats in the original five only.

| Form | Full height | Near triangles | Far triangles |
| --- | ---: | ---: | ---: |
| Salt Mat | 17 cm | 1836 | 152 |
| Lime Fan | 34 cm | 1376 | 112 |
| Blue Dune | 68 cm | 1266 | 104 |
| Straw Curl | 45 cm | 1946 | 164 |
| Sea Oats | 115 cm | 1832 | 340 |

ShoreGrass.blend contains all twelve editable clumps. Each FBX has a root pivot at ground and two meshes. UV strips on the separate 512 x 1024 blade maps are shared by growth and drying stage, from root to tip. Individual folded blades are open two-sided surfaces. Crossed stem faces support the seedheads. Unity prefabs under Assets/ShoreGrass switch to sparse ribbon geometry below 9% screen height and cull at 1.4%. Test dense placement on target hardware before release.

## Rebuild and inspect

Run Blender 4.5.3 with -b --factory-startup --python-exit-code 1 -P Art/ShoreGrass/grass.py -- --tiles from this checkout, then repeat with check.py without the trailing options. This overwrites source and exports, so save hand edits separately. Without --tiles existing ground textures are retained. For each zero-based style number, add that number to seeds 881 for maps, 919 for ground strokes, 1240 for geometry and 709 for blade detail.

Use Unity 6000.7.1f1 and Pirate Game > Art > Build Shore Grass. Drag any prefab onto terrain, sinking the roots 1 to 2 cm. For disposable preview placement in Play Mode run Unity with graphics enabled and -batchmode -force-d3d11 -solo -survey -projectPath pointing to this checkout and -executeMethod ShoreGrassBuilder.Proof. The proof exits automatically after capturing individual views, eight angles, eye-level Dunes and low Blades. Do not pass -quit. No scene placements are saved.


## Mixed verge revision

Grass clumps now use uneven fans of shoots, twisted blades, bent tips and fallen straw. GrassProof seeds irregular clusters on a 24 m patch of the San Telmo terrain grid. Height follows the triangle diagonal used by WindwardMap. A temporary root mask controls ground coverage and dry litter. The original five model prefabs change everywhere they are used. The mixed patch and mask are preview-only.

ShorePreview.mp4 is an offline Blender study, with approximate lighting, a simplified sea, static background plants and foreground grass wind. Run preview.py with -- --film in Blender 4.5.3 with OptiX to recreate the movie. It reads the game elevation grid and sand, the five updated grass models and the grove palm meshes. Preview PNGs are test stills. The previous Unity PNGs and Review.png predate this revision.

The Unity Play Mode capture command above targets GrassWalk.mp4, with a 29 cm close-up followed by two 1.7 m views. Requires an active Unity Editor license. The C# code compiled separately using the project references. The new shader and Play Mode visuals still need verification in Unity.
Run edit_preview.py from the project root after the Blender render for BeachGrass.mp4. It drops the last second of the low pass to avoid a foreground trunk.

## Second collection profiles

Same original art workflow, camera and triangle limits. Designed profiles in metres, height by spread before detailing.

    SandRunner    0.15 x 0.9   creeping, jointed lateral runners
    CopperTips    0.32 x 0.6   narrow blades with rust-red ends
    RibbonGrass   0.55 x 0.9   broad folded fountain
    TidalRush     0.85 x 0.5   stiff upright spikes with side clusters
    MistPlume     0.92 x 0.8   open, branched pink panicles
    Foxtail       0.72 x 0.6   woolly gold seed spikes
    GaleGrass     0.46 x 1.0   silver blades swept to one side


## Collection 02 exports

| Form | Measured height | Near triangles | Far triangles |
| --- | ---: | ---: | ---: |
| Sand Runner | 19 cm | 1716 | 274 |
| Copper Tips | 41 cm | 1986 | 168 |
| Ribbon Grass | 58 cm | 1086 | 88 |
| Tidal Rush | 96 cm | 1746 | 282 |
| Mist Plume | 114 cm | 2392 | 356 |
| Foxtail | 77 cm | 1686 | 236 |
| Gale Grass | 53 cm | 1676 | 140 |

Run catalog.py in Blender with OptiX after grass.py and then Catalog.ps1 for Grass7 and Grass12. The catalog fits each plant separately. Use the heights above for comparison. Seedheads use 4481 + 16 times the zero-based style index + stem index. The earlier offline movie still uses the first five forms. The Unity builder and mixed preview now include all twelve, pending editor activation and prefab generation. The seven FBXs each contain both detail levels. Use the matching Color, Normal and Roughness blade maps in a two-sided material. Ground contains the separate tileable textures.
