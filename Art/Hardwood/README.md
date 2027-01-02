# San Telmo hardwoods
Original fictional tropical hardwood family by OpenAI Codex for Pirate Game. Artistic dimensions in metres. Wind moves the crown, root pivot on flat ground. Non-colliding scenery, near view from 2 m. Target 195k triangles at close range, 65k medium and 12k far. No third-party inputs. Blender 4.5.3 and NumPy, with this project's leaf shader, generator and Windward sand for preview. Review store disclosures and visual approval before release.

    11             __/\__       top shoots
     9        _/~~~      ~~~\_  irregular crown spread 9 m
     6        \___/Y  Y\____/   lateral scaffolds
     4             \ /          forks
     2              |           trunk diameter .6
     0            __/|\__       buttress reach 1.5 m

Ten FBX files with three mesh levels and one shared two-sided material. Heights 6.16 to 16.44 m. Close 125,762 to 188,984 triangles, medium 37,576 to 57,676, far 7,434 to 11,804. Screen-height thresholds 78%, 32% and 1.8%. Leaf overlap is intentional. The shared 2048 atlas has eight leaf tiles and a broad bark strip reused along the limbs. Tangent normals and roughness are linear. Albedo is sRGB. Seeds 3052 and 932 plus model index.
Use Pirate Game > Art > Build Hardwood in Unity 6000.7.1f1 with URP. Generates individual trees and HardwoodGrove.prefab without editing the scene. Grounded wind is implemented in the shader. Verified in Unity Editor Play Mode at San Telmo. Profile performance on target hardware before populating the island.
From Palm run Blender 4.5.3 with -b --factory-startup --python-exit-code 1 -P Art/Hardwood/hardwood.py to regenerate the packed blend, FBX and textures. Preserve hand edits first. Repeat with check.py to validate imports. Use catalog.py then Catalog.ps1 for the sheet. Run proofs.py for eight angles, details and the mixed grove. Renders require OptiX and the existing Windward sand. The grove uses the Understory.blend source.


## Unity reproduction
Close this checkout in Unity. Run ./Art/Hardwood/Unity.ps1 from PowerShell in Palm for a prefab build, add -Stills for the San Telmo survey or -Film for four 4-second shots. This uses the installed Unity Hub alias and existing signed-in session. A valid local Unity license is required. Search initialization finishes before scene changes and recording returns to Edit Mode before exit. The editor can report an online token refresh warning in batch mode despite resolving the local entitlement.

HardwoodProof.cs and the editor builder use this game's survey, vegetation builders and Bootstrap scene. The proof instantiates temporary trees and companion plants in Play Mode. It does not persist changes to San Telmo. The standalone asset archive contains the FBX files, shader, textures, generated material and prefabs with their Unity GUIDs. Game-specific automation is stored under Art in the archive to avoid compiling game dependencies when importing assets into another URP project. In this checkout keep HardwoodProof.cs under Assets/Hardwood and HardwoodBuilder.cs under Assets/Editor.
Continuous base revision by Codex in Blender. Original procedural geometry and existing maps. Target inspection at 0.6–2 m. Seven tapering buttresses per trunk, roughly 4–7 trunk radii of reach at grade, fluting into the first 1.3 m. Single circumferential lattice at each LOD with one longitudinal bark unwrap and shared geometry through the join. No new collision or third-party content.

Bark close pass. Original procedural surface by Codex for inspection at 0.5–3 m. Blender Python and NumPy seed 8451, no outside inputs. One 2048 square repeating linear detail map for the existing connected mesh. Millimetre-scale fissures, raised lenticels and weathered scales. Existing atlas retained for broad colour, branches and leaves. No changes to pivots, geometry, LOD thresholds or collision.
Regenerate HardwoodDetail.png with Blender -b --factory-startup -P Art/Hardwood/bark.py. RG stores signed surface slopes biased by 0.5, B tone and A lichen. Linear RGBA32 with mipmaps uses about 21.3 MiB shared. The material samples two angular scales with explicit derivatives and fades from 4 to 12 m. Run the IslandFloraBuilder proof with -floraFilm -floraWalk -rootOrbit to capture BarkOrbit.mp4. BarkReview.png shows the old material on the left and current material on the right.
