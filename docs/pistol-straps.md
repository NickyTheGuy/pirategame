# Pistol straps

Start with `-solo -strapDrill`. Your pirate wears the four-pistol harness and the captain’s outfit. Two hired hands wear different slings over linen. Normal voyages keep the original two extra pistols and double sling. The other carriers are available in the drill pending a decision about where players should find them.

| Accessory | Extra keys on foot | Cut |
| --- | --- | --- |
| Single sling | 6 | A tan shoulder strap and one angled case |
| Double sling | 6, 7 | Two red-edged straps and a pair of inward-facing barrels |
| Triple bandolier | 6, 7, 8 | A broad teal strap with three staggered cases |
| Four-pistol harness | 6, 7, 8, 0 | Crossed back with a brass wind rose, two high cases and two low hangers |

Press **I** and drag your pirate to turn. Right-click a spare strap in your pack to exchange it with the worn one. Only one grants slots at a time. Move any pistols that would lose their slots first. For example, drag **0** into the pack to switch from four to three. To take the strap off completely, empty all its cases. The base pistol on **3** stays separate.

Select a pistol and press its key to fit it. Close inventory and press the key to draw. Press again to return it. The same slot is empty on your crewmate’s screen while you have the pistol in hand. A fired pistol still takes up its place when stowed. It keeps its charge state as it moves. **9** opens hired crew inventory. **0** still works the anchor at the wheel. Equipping a hire changes their appearance and storage. Their working weapons and combat decisions are unchanged.

## Historical references

An engraving and the accompanying early account describe [Blackbeard with three pairs of pistols](https://encyclopediavirginia.org/181hpr-b0ff445e6c963ff/). Compare the [1725 print in the Library of Congress](https://www.loc.gov/pictures/item/2007677050/). [Archaeology](https://archive.archaeology.org/online/reviews/pirates/) discusses a ribbon on a pistol from the Whydah and an account of Bartholomew Roberts carrying two pairs on a silk sling. A second loaded single-shot pistol spared its owner an immediate reload.

These sources informed the shoulder suspension, colored bands and visible grips. The fitted leather cases, waist stays, finishes and placement are original game designs. The waist band holds the lower ends close to the coat as the pirate moves. Open ends accommodate all three existing barrel lengths.

## Art and checks

The [Blender generator](../Tools/PistolStraps.py) builds all four carriers for each of the five [Jackal rigs](wardrobe.md). Run in Blender 5.3 from the repository root. Close Unity before regenerating. Each FBX in `Assets/Shipwright/Resources/Straps` holds four meshes. Each seat has a grip origin, a forward marker and a sight marker. The game shares the third-person flintlocks with the weapon view. The accessory uses the animated Chest joint independently of the four garment layers. Fit a new cut against any replacement clothing that changes the torso shape.

```text
blender --background --factory-startup --python-exit-code 1 --python Tools/PistolStraps.py
blender --background --factory-startup --python-exit-code 1 --python Tools/CheckPistolStraps.py
```

The [intersection check](../Tools/CheckPistolStraps.py) uses the imported rest meshes and all three pistol grades. The carrier may meet the clothing. The check rejects contact between a pistol and the body, the carrier or another pistol. It cannot certify moving limbs. The crouch animation shortens the stride and opens the knees around the planted boots to clear the barrels, especially on the four-pistol harness. The collision and cover rules are unchanged.

Run `-solo -strapTest` for slot rules, drawing, inventory and gameplay captures. Use a fresh `-server -strapTest` and two graphical clients with `-connect 127.0.0.1 -strapTest` on protocol 45. Check another player drawing and replacing one of two matching pistols. The server sends the worn capacity and visible finishes without sharing private bag contents. Recheck `-clothingTest`, `-inventoryTest` and `-pistolTest` after changes.

Codex authored the accessory meshes, vertex colors and tooling for Pirate Game using the project’s own reference art. No outside models, textures or reference images are included. No Tripo content or separate third-party license applies. Keep the original project terms for the rigs and weapons.
