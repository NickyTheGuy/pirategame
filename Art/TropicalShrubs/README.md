# San Telmo tropical shrubs

Original fictional tropical plants by OpenAI Codex for Pirate Game. Static scenery for beach, scrub and shaded interior viewed from 0.4 m and beyond. Unity wind bends foliage and stems. No collisions or harvest behavior. Target 115,000 close, 24,000 medium and 4,500 distant triangles per shrub. Root pivot at ground level. Profiles in metres, height x spread before detailing.

    Beach Grape     .85 x 1.9   squat spreading branches, round red-veined leaves
    Coral Bloom    1.20 x 1.5   domed shrub with clusters of scarlet flowers
    Silver Thicket  .70 x 1.8   sand-hugging woody mat, pale narrow leaves
    Torch Leaf     1.65 x 1.3   cane tips with burgundy strap leaves
    Golden Bell    1.30 x 1.8   arching sprays with yellow flowers
    Indigo Berry   1.90 x 1.7   upright loose canopy with hanging blue fruit
    Emerald Fan    1.20 x 2.0   glossy layered broad foliage, lime new growth
    Windward Bush  1.55 x 2.5   crooked leaning trunks and swept olive foliage

Procedural geometry and surfaces authored in Blender 4.5.3 and NumPy. No external models, photos or third-party texture data. Catalog uses the game's existing Windward sand as a studio floor only. Review store disclosure and appearance before release.

In Unity URP run Pirate Game > Art > Build Tropical Shrubs to assign the shared two-sided material and generate eight prefabs. LOD switches at 62% and 16% screen height and culls at 2%. The meshes measure 0.68–1.96 m tall and use 33,616–80,586 triangles close, 7,320–23,080 medium and 1,038–4,314 far. Unity import and placement remain unverified.

The 4096 square atlas has 64 tiles with UV insets. Color is sRGB. Normal is tangent space and roughness is linear. Four versions of eleven foliage tiles with seeded mirroring share space with petals, fruit, wood and floral details. Avoid extreme macro shots where repeated vein patterns and faceted edges become visible.

From the Palm project run Blender 4.5.3 with -b --factory-startup --python-exit-code 1 -P Art/TropicalShrubs/shrubs.py to regenerate FBXs, maps and packed blend. Repeat with check.py to validate the exports. Catalog and detail scripts use the project's Windward sand and OptiX.


Leaf placement tests each candidate against previously accepted leaves using triangle intersections. Crowded sites retry with alternate orientations and shorter leaves, skipping blocked sites. Each lower LOD first tries the close pose. The FBX check counts distinct intersecting leaf pairs at rest, excluding stems, flowers and fruit.

Close camera review uses Art/TropicalShrubs/closeups.py with both packed sources. Thin surfaces use two-sided shading and transmission, with a rougher underside in Unity. Blender material approximates the game shader. These assets do not implement camera collision. Test wind and camera near clipping in Unity before release.
