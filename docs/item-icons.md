# Inventory icons

The director approved the full set after reviewing it outside Unity. Press **I** on foot to compare your pack, clothing and hotbar. Press **9** to inspect a hire’s gear or **E** at the sea chest below deck to compare weapon grades. Move a garment between sailors and check that its icon follows the garment’s cut. Empty slots keep their silhouettes.

Try `-solo -goodsDrill` for a stocked cargo rack, `-solo -clothingDrill` for spare clothes and two hires, or `-solo -strapDrill` for all four pistol carriers. Run each separately.

## Coverage and file names

[ItemArt](../Assets/Scripts/ItemArt.cs) uses [92 transparent PNGs](../Assets/Resources/ItemIcons) for 96 entries. The 63 nonempty item types include four garment types. The ten [wardrobe styles](../Assets/Scripts/WardrobeItems.cs) supply 37 variations of those garments alongside the other 59 items. This includes rehearsal gear and the unissued pistol frog. The art does not change what sailors receive.

- Clothing uses the style and slot together, as in `CaptainShirt`. Gunner, Carpenter and Surgeon have no issued hat.
- Four shoe entries reuse the same footwear art as another style. Carpenter uses `DeckShoes`, Yard uses `TarShoes`, and Physician and Privateer use `SurgeonShoes`.
- The weapon files keep their original names. Service, fine and officer’s pistols use `Issue`, `Purchase` and `Presentation`. Muskets and cutlasses add the `Musket` or `Cutlass` prefix. Other file names follow the reviewed icon IDs.

## Art sources

Codex used OpenAI’s built-in image generator and the game’s item and outfit references for 82 illustrations. The hammer is a 512 × 512 rendering of the original hand-tool illustration from the equipment preview. The nine weapon icons are Blender Cycles renders of the project’s flintlock, British musket and cutlass studies. The weapon icons and `PrivateerHat` are 1024 × 1024. All others are 512 × 512. The project’s existing asset terms apply. No separate art licence is granted.

The approved PNGs are independent of the 3D models. [GoodsModels.py](../Tools/GoodsModels.py) and [ExportPistols.py](../Tools/ExportPistols.py) write study images to `Builds/ItemIconStudies`. Keep each PNG’s Unity metadata when replacing reviewed art.

## PG-Test

Run each command in a separate working directory with a graphical Windows player. Check the log and inspect the captures in `Builds` at their original size. Check small slots for clipped edges, obscured stack counts and weapon grades that look alike.

| Player arguments | Captures to compare | Expected log |
| --- | --- | --- |
| `-solo -inventoryTest` | `Personal`, `QuickKeys`, `Inventory`, `CargoSmall` | `Inventory test passed` |
| `-solo -goodsTest` | `GoodsRumBottle`, `GoodsRuby`, `GoodsFull` | `Goods test passed` |
| `-solo -clothingTest` | `ClothingChest`, `CrewDressed`, `CrewSmall` | `Clothing test passed` |
| `-solo -strapTest` | `StrapPack`, `StrapSmall` | `Pistol straps passed` |

For co-op, run `-server -wardrobeTest` and two graphical clients with `-connect 127.0.0.1 -wardrobeTest`. Compare `IssuedKit.png` and `PhysicianKit.png` on the hiring client. Look for `PG-Test Wardrobe passed` on both clients.
