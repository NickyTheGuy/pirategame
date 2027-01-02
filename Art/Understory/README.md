# San Telmo understory
Original fictional scenery by OpenAI Codex, Blender 4.5.3 and NumPy. Uses the project shrub generator as a starting point for original surfaces and export. No external assets. Catalog floor uses the existing Windward sand. Review store disclosures before publishing.
Static non-colliding accents for clearings and beneath palms. Ground-centred pivots and flexible foliage. Close camera target 20 cm. Triangle budgets 65k / 22k / 6k. Guide in metres, approximate crown height by spread
Sword Fern .65 x 1.2, Button Fern .30 x .70, Copper Fern .8 x 1.5, Silver Fern .46 x 1.1, Nest Fern .52 x 1.1
Elephant Ear 1.1 x 1.6, Split Leaf .86 x 1.4, Prayer Leaf .52 x .86, Paddle Leaf 1.55 x 1.8, Arrow Leaf .7 x 1.1

All ten models share an original 2048 atlas with 16 inset tiles. Color is sRGB and tangent normals and roughness are linear. Seed 1280 drives the maps. Geometry uses deterministic seeds per stem and leaflet. The close meshes have 23,904 to 60,552 triangles, medium 6,500 to 16,104 and far 1,450 to 3,150. Heights range from 27 to 173 cm.
Use Pirate Game > Art > Build Understory in Unity URP to set up the shared two-sided material, wind, shadows and prefab LOD groups. Switches at 62% and 16% screen height and culls at 2%. No scene placement or collisions. Unity lighting, animation and performance remain unverified.
From the Palm project run Blender 4.5.3 -b --factory-startup --python-exit-code 1 -P Art/Understory/understory.py then repeat with check.py for FBX validation, including separate leaf pair intersections within each static mesh. Catalog.py and closeups.py use OptiX and Windward sand. The mixed preview also needs the project's TropicalShrubs.blend.


The 14 blade tiles include separate basal fan veins, lobed foliage, pale arrow leaves, variegated stripes and parallel paddle veins. Slots 14 and 15 remain opaque stalks. Update the shader and maps together with the revised meshes. The folds.py test checks for intersections between nonadjacent triangles within and between broadleaf blades. It excludes stalks and uses the static mesh. Recreate detail renders with broad_detail.py, broad_catalog.py and Catalog.ps1.
