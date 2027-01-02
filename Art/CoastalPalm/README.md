# Coastal palm 01
Original mature coconut palm for a tropical shore, wind-animated, naturalistic, period neutral. Target camera 2 m and out. Metres, ground pivot at origin. Design profile before detailing

    11.5             /|\    new growth
     9         ____/  |  \____   radius ~4
     8       /        *        \ fruit at x=1.6
     6               /          hanging old leaves
     4             /       diameter .32
     2           /
     0          |          flare .62
                0

Aim under 65k triangles near and 12k distant. No gameplay changes.

## Source and use

Created for Pirate Game by OpenAI Codex with Blender 4.5.3, Python and NumPy. Original procedural geometry and surfaces, no external mesh, scan or texture data. No third-party asset attribution or redistribution conditions. Review store disclosures and visual approval before release. Dimensions are artistic estimates. Seeds 214, 714 and 4031.

Open Palm.blend with the textures packed. LOD1 is hidden. In Blender's Scripting workspace run palm.py from disk in a fresh session to rebuild, then check.py in another clean session. Both scripts clear the scene. Rebuild overwrites the source, maps, proofs and FBX, so preserve hand edits separately. For command line use Blender with -b --factory-startup --python-exit-code 1 -P followed by the script path.

In Unity 6000.7.1f1 run Pirate Game > Art > Build Coastal Palm. Drag Assets/CoastalPalm/CoastalPalm.prefab onto level ground in a local test scene. Check against the sky from eye level and walk back to inspect the transition. No collider. The Unity vertex shader animates the tree, while Blender shows the rest pose. The ground pivot is at the trunk base. Height 11.32 m. LOD0 has 57,844 triangles above 32% screen height, LOD1 has 9,640 until 1.8%, then culls. These provisional settings preserve folded blades near the camera and thin out distant foliage. Profile groups before mass placement.

One 2048-square atlas repeats bark every two metres and shares longitudinal strips across leaf ages, stems and fruit. Blender uses tangent normals and linear roughness. Unity uses a two-sided URP palm shader with linear roughness, normal mapping and approximate sunlight transmission limited to the blade strips. The coast receives nearby directional shadows. Portrait, Crown, Bark and Angle0 through Angle7 are Cycles proofs with daylight and a neutral ground. PalmGame0 through PalmGame9 use the actual solo survey camera in Unity Editor Play Mode. The palm is placed temporarily at San Telmo, not saved into the island. Visual approval is pending.



## Rebuild the game views

With this checkout closed in the editor, run the pinned Unity executable from the project root with these arguments in PowerShell

    -batchmode -force-d3d11 -solo -survey -projectPath "$PWD" -executeMethod CoastalPalmBuilder.Proof -logFile "$PWD/Builds/Palm.log"

Keep graphics enabled and omit -quit so Play Mode can finish. This editor-only test exits Unity after capturing. Check the log for ten captures and shader errors. The proof uses DeckView.Capture without HUD and the default survey FOV. Review.png is a separate thumbnail sheet. Blender does not reproduce the Unity leaf shader.


## Wind preview

Add -palmFilm to the above command for TradeWinds.mp4. Unity MediaEncoder captures three five-second survey shots at 30 fps. The survey pauses the sea. Run verify_film.py in Blender after capture to check the movie and sample frame differences. Keep the Builds/Wind PNGs for this test.

UV2 stores frond reach and phase, UV3 stores blade leverage and flutter phase. Preserve both channels and leave secondary lightmap generation disabled. The shader uses the broad Ocean.Wind drift direction as a reference and independent procedural gusts with a Trade wind material slider. Set it to zero for a still pose. Color, shadow and depth passes share deformation. This approximates bending without simulating collisions or coupling to a weather simulation.

## San Telmo grove profiles before modeling

Use the same near camera, atlas and budgets as the master. Trunk station heights and horizontal offsets in metres from ground to crown

    Form             Base     Midpoint     Crown       Fronds
    Dune             0,0      .18,2.2      .35,4.4       31
    Bow              0,0      2.9,3.3      4.2,6.6       23
    Spire            0,0     -.33,5.8       .6,11.6      19

Small sheltered palms fill gaps under the taller crowns. The bowed trunks reach toward open sand.

Run palm.py normally for the original and again with -- --grove after the script path for the other nine FBXs and Grove.blend. Both commands write the same atlas. Run check.py after both. The Blender lineup separates trees by 12 m after export, so each FBX keeps its base pivot.

| Mesh | Height | Fronds | Coconuts | Seed | Near triangles | Far triangles |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Sprout | 5.37 m | 21 | 0 | 33 | 41,854 | 7,102 |
| Dune | 6.95 m | 31 | 4 | 301 | 58,498 | 9,902 |
| Lagoon | 8.74 m | 30 | 20 | 336 | 62,666 | 10,704 |
| Bow | 9.65 m | 23 | 7 | 620 | 48,992 | 8,086 |
| Hook | 10.04 m | 18 | 2 | 558 | 39,854 | 6,520 |
| Original | 11.32 m | 28 | 11 | 214 | 57,844 | 9,640 |
| Sway | 11.99 m | 26 | 14 | 476 | 55,302 | 9,244 |
| Reach | 13.35 m | 22 | 9 | 873 | 48,152 | 8,008 |
| Spire | 15.14 m | 19 | 5 | 921 | 42,320 | 6,874 |
| Sentinel | 15.78 m | 24 | 17 | 512 | 53,108 | 9,008 |

The Unity builder saves the ten trees and a 24-tree nested prefab under Windward/Resources. SanTelmoPalms.cs places the roots 6.5 cm into the actual mesh triangles and offsets gust timing by position. The singleplayer map loads this cosmetic group near chart coordinates 13472 east, 19456 north. The isolated master test hides the group. Add -beachFilm instead of -palmFilm to the proof command to record SanTelmoTen.mp4 in Play Mode. This uses the same paused survey mode as the original film.

## Additional design profiles

Metres from the root to the crown. The profiles below show horizontal offsets at half and full height. Retain the same two LOD budgets and ground contact.

    Form       Height    Mid     End    Leaves    Fruit
    Sprout      3.3      .36     .65      21        0
    Lagoon      5.6      .75    1.75      30       20
    Hook        7.2     3.2     3.1       18        2
    Sway        8.8     -.7      .8       26       14
    Reach      10.2     1.4     4.6       22        9
    Sentinel   12.8      .1      .2       24       17


## Crown revision profile

The user supplied a coconut palm photograph for visual reference only. No photograph pixels or files are included. Original mesh and atlas work follow the overlapping sheaths, branching stalks and frayed material visible at the trunk transition.

    Relative to lowest live frond     Radius, metres
    +0.32    green branching stalks     .25 to .60
     0       overlapping leaf bases     .20 to .43
    -.35     torn ochre sheaths         .16 to .38
    -.75     sparse loose fibres        .15 to .28

Use the same two LOD budgets and frond counts. The upper layers carry more fine strands.



Each crown has 18 curved sheath sections, plus a fan of tapered strands on each near section. Dry sheaths use the last atlas strip. Smooth green stalks and fruit share the adjacent strip. Fine strands and secondary stalks drop out in LOD1. Fibres follow the trunk sway. The individual strands have no collision simulation.

Use -crownFilm in the Unity proof command for PalmDetails.mp4. The first two shots inspect the crowns of Lagoon and the original palm. The last two shots are from 1.7 m above the beach. Sampled PNGs are under Builds/Detail. Earlier videos and Fibre images predate this revision.

UV3.y below zero tags crown surfaces with no leaflet movement. Values between -1 and 0 vary individual fruit ripeness in Unity, while values below -2 shade loose fibres. Geometry uses seeded length, width, taper, bend, tilt and three subtle longitudinal ribs per fruit. The Blender studio view uses the shared atlas without the runtime tint. The near mesh trades one intermediate trunk ring per scar, two stem segments and some short leaflet segments for curled husk lips and 54 fibre bundles. Inspect the near-to-far transition before release.
