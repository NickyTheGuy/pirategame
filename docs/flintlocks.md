# Flintlock playtest

On foot, draw a pistol with **3**, **4** or **5**. The same key puts it away. Left click fires at the centre dot. Hold right click to raise the pistol. Tap **R** once to reload. When armed, use **E** for stations, the chest and aimed repairs. Open **I** to check whether each pistol is loaded.

| Key | Item | Finish | [Icon](../Assets/Resources/ItemIcons) |
| --- | --- | --- | --- |
| 3 | Service pistol | Worn iron, plain brass and oiled hardwood | [Issue](../Assets/Resources/ItemIcons/Issue.png) |
| 4 | Fine pistol | Blued steel, brass bands and honey walnut | [Purchase](../Assets/Resources/ItemIcons/Purchase.png) |
| 5 | Officer’s pistol | Gold ornament on midnight blue and figured walnut | [Presentation](../Assets/Resources/ItemIcons/Presentation.png) |

## Decisions and test

The director chose all three on every player's quick keys, one shot per free manual reload and visual impacts without damage. No ammunition check or consumption occurs. The three finishes share the same handling for this test. The 1.55-second reload, 100 m sight line and right-click pose are tuning choices. The server owns the selected slot, loaded state, reload and hit. Use matching protocol 19 clients and server.

1. Try the water over the rail, the nearest cannon barrel and the mast. Look for spray, sparks and splinters. Check that ship and crew remain unharmed.
2. Click twice, start a reload and switch weapons. The first pistol should still be empty when you switch back. Finish a reload and fire again.
3. Put an empty pistol in the sea chest, then take it back. It should still need a reload. In co-op, check the other player's hand and muzzle flash.
4. Use `-solo -pistolTest` for the scripted checks and camera captures. For co-op run a fresh server, then two clients with `-connect 127.0.0.1 -pistolTest`. Run `-inventoryTest` and `-cannonTest` separately. Each test exits on completion.

Reloading uses a wrist and lock animation. Crew AI still has its previous orders. The [muskets](muskets.md) use character health. Pistol damage, ammunition requirements and firearm sounds remain deferred. The next playtest question for the director is whether the moment a pistol becomes ready is clear from the animation.

## Art

The pistol meshes, grain, ornament and transparent 512 × 512 icons are original project work made by Codex. The grip adapts the project's crew hand. The icons have no frame, number or background. Use them directly in a future UI. The full models are for the local camera and the lighter copies are for other sailors.

The reference studies used Rijksmuseum objects NG-2002-23-139, NG-2002-23-135-A and NG-2002-23-136, plus The Met 1990.114.2. No museum imagery or external assets ship with the game. The art is for this project, with no separate public licence granted.

The [Blender exporter](../Tools/ExportPistols.py) uses the separate original study folder containing `Flintlocks.blend` and `Models/*-Light.glb`. Building the game only needs the exported assets and Git LFS. To regenerate in a working copy, run Blender 5.3 from the repository root with `blender -b --factory-startup --python-exit-code 1 -P Tools/ExportPistols.py -- path/to/Flintlocks`. This replaces the generated assets. Keep the Unity metadata.
