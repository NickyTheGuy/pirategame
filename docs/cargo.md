# Closed cargo models

Run the Windows client with `-solo -cargoStudy` to start below deck facing the samples. Walk with WASD and look with the mouse. Check the names from across the aisle, then look down at the lids. In the Shipwright, fit another room and return to the workshop to hide and restore the display. Start without the switch to see the regular workshop.

![Four stenciled crates and two unmarked chests in the Jackal’s work bay](cargo-hold.png)

The director picked the dark stencil after comparing paint, stencil and paper in the hold. Both long faces and the lid carry the mark. The two smaller chests use the same unmarked model for gems and currency. All five models stay closed.

| Model | Mark |
| --- | --- |
| Cash crops | Gold grain |
| Rum | Bottle |
| Munitions | Powder keg and round shot |
| Naval stores | Anchor wrapped in rope |
| Treasure chest | None |

## Using the art

The [Unity models](../Assets/Shipwright/Resources/Cargo) share the Cooperage material and one 2048 × 1024 atlas. Place the pivot on the floor. Each crate measures 0.835 × 0.624 × 0.598 m including handles. Stack crates at 0.598 m intervals. The 0.530 × 0.364 × 0.387 m chest fits between the lid battens at 0.584 m.

The project’s Shipwright created the meshes, grain and symbols for Pirate Game. These original assets can ship with the game and its source. [CargoPaint.py](../Tools/CargoPaint.py) uses NumPy and Pillow to draw the atlas. It rasterizes Georgia Bold locally. No font file is included. Pass the path to a locally licensed copy as the first argument if needed. Rebuild the geometry with Blender 5.3 from the project root.

```text
python Tools/CargoPaint.py
blender -b --factory-startup --python-exit-code 1 -P Tools/CargoModels.py
```

## Handoff

The layout is a solo display in the Jackal’s existing workshop footprint. Normal voyages and [enemy stores](red-jackal.md#inventory) are unchanged. The director wants loot aboard every enemy. The lead still needs to choose how crews reach it and which goods each ship carries before connecting the models to boarding and inventory. There are no open art decisions for this pass.

Run `-solo -cargoStudy -cargoTest` for material, clearance, refit and cleanup checks plus two gameplay captures. Run `-solo -inventoryTest` separately for the normal sea chest. Both passed on Windows. A static clearance check found space for the display on all three British lower decks. The enemy layouts have not been playtested. Multiplayer and macOS were not tested.
