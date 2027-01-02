# Pistol straps

Start with `-solo -strapDrill`. Your pirate wears the four-pistol harness and the captain’s outfit. Two hired hands wear different slings over linen. Normal voyages keep the original two extra pistols and double sling. The other carriers are available in the drill pending a decision about where players should find them.

| Accessory | Extra keys on foot | Cut |
| --- | --- | --- |
| Single sling | 6 | A tan shoulder strap and one angled case |
| Double sling | 6, 7 | Two brown straps and a pair of inward-facing barrels |
| Triple bandolier | 6, 7, 8 | A broad teal strap with three staggered cases |
| Four-pistol harness | 6, 7, 8, 0 | Red leather with two high cases and two low hangers |

Press **I** and drag your pirate to turn. Right-click a spare strap in your pack to exchange it with the worn one. Only one grants slots at a time. Move any pistols that would lose their slots first. For example, drag **0** into the pack to switch from four to three. To take the strap off completely, empty all its cases. The base pistol on **3** stays separate.

Select a pistol and press its key to fit it. Close inventory and press the key to draw. Press again to return it. The same slot is empty on your crewmate’s screen while you have the pistol in hand. A fired pistol still takes up its place when stowed. It keeps its charge state as it moves. **9** opens hired crew inventory. **0** still works the anchor at the wheel. Equipping a hire changes their appearance and storage. Their working weapons and combat decisions are unchanged.

## Drawing and returning a pistol

In the drill, alternate the belt pistol on **3** and a loaded spare on **6**. The belt draw starts below the right elbow. A spare crosses the shirt before its muzzle clears the sling. Raise the sights and watch the hand roll the grip while the muzzle holds its aim. A full pistol reload still takes 15 seconds.

Ask a crewmate to watch the same sequence. Return the pistol halfway through the draw, then draw again during the return. Check that just one case empties and that the pistol goes back into the same case, even with two matching finishes. Fire as soon as the controls allow. The observer should see the in-hand flash and recoil even if the reach has just started.

The [camera hand](../Assets/Scripts/HandMotion.cs) follows the equipped slot. The [crew rig](../Assets/Shipwright/PistolMotion.cs) handles the reach, transfer, lift and interrupted return on the visible body. Inventory ownership and the timing of the shot stay with the server.

## Historical references

An engraving and the accompanying early account describe [Blackbeard with three pairs of pistols](https://encyclopediavirginia.org/181hpr-b0ff445e6c963ff/). Compare the [1725 print in the Library of Congress](https://www.loc.gov/pictures/item/2007677050/). [Archaeology](https://archive.archaeology.org/online/reviews/pirates/) discusses a ribbon on a pistol from the Whydah and an account of Bartholomew Roberts carrying two pairs on a silk sling. A second loaded single-shot pistol spared its owner an immediate reload.

These sources informed the shoulder suspension, colored bands and visible grips. The fitted leather cases, waist stays, finishes and placement are original game designs. The waist band holds the lower ends close to the coat as the pirate moves. Open ends accommodate all three existing barrel lengths.

## Art and checks

The [02U slings](../Assets/PG_Slings1710) are four Tripo Studio meshes fitted in Blender to the crew wardrobe. Each case is open at both ends and takes the existing third-person Issue, Purchase or Presentation model. The accessory shares the upper chest and chest bones with the crew. The shirt, waistcoat and coat fits interpolate between the two body shapes. Two additive shape keys let the cases pivot over a raised knee with the pistols.

The [display](../Assets/PG_Slings1710/PistolSling.cs) reads only the server-approved appearance word. The inspection view bakes the same leather and draws the same visible weapon meshes. The strap temporarily covers the pistol frog, captain’s baldric and rosette, and gunner’s crossbelt. Those wardrobe items remain equipped. The standalone fitting tool under Tools → Pirate Game runs on a preview actor in Play Mode. Live actors follow their inventory.

Run `-solo -strapTest` for slot rules, drawing, inventory and gameplay captures. Use a fresh `-server -strapTest` and two graphical clients with `-connect 127.0.0.1 -strapTest` on protocol 62. Check another player drawing and replacing one of two matching pistols. The server sends the worn capacity and visible finishes without sharing private bag contents. Recheck `-clothingTest`, `-inventoryTest` and `-pistolTest` after changes.

Tripo Studio HD 3.5 generated the leather and hardware from four project-authored pattern renders. Source exports, job IDs, Blender files, outfit studies, and the separate PG-Test checks are in the local workspace under `PistolStraps/ModelRework`. The owner cleared these slings for this public repository. The project's existing asset terms apply.
