# Clothing and crew inventory

Start a Windows client with `-solo -clothingDrill`. Try dressing one hire, giving the other a stack of coins, then taking the coins back.

- **I** opens your own inventory. Drag a garment onto its fitted slot or right-click it in your pack. Drag the model horizontally to turn it.
- **E** opens the sea chest below deck. The drill starts here with four garments in your pack and two spare sets in the chest. Take a set into your pack. The 50 general spaces are separate from the nine armory, two cannonball and two repair spaces. A cargo hold adds eight general spaces.
- **9** opens crew inventory on foot. Choose a name. The selected hire is on the left and you are on the right. Drag between inventories or click the source and destination. Right-click moves an item to the other pack. Shift moves one. Select a weapon or tool and press a matching number to fit it on the hire. Press **9** or **Esc** to close.
- **B → Crew** still hires and issues orders. Empty a hire’s pack and equipment before dismissal. Regular voyages start without hires or sample clothing.

Each hire starts with an empty pack and equipment slots. Their working weapons and jobs stay the same throughout this test. Clothing changes the visible outfit on deck, in the inventory and in the Shipwright. On the original characters, test dyes mark the four garment areas. The bareheaded gunner borrows the player’s brim. Taking gear off restores the original appearance.

Try the four [pistol straps](pistol-straps.md) in `-solo -strapDrill`. The same torso joint carries the accessories over the original or modular clothes.

Use protocol 44 throughout. In co-op the server records the hiring player. Only that player receives the hire’s inventory and can move items. Others see the outfit and can still issue orders. A hire stays on duty after the owner disconnects. Their items remain locked until the voyage ends, even if that player rejoins. Each voyage starts fresh.

## Bring in a modular character

Keep the original [reference rigs](../Assets/Shipwright/Resources/Hands) in place. A prepared role can be tried independently. Unfinished roles keep their current models.

1. Choose the matching reference FBX. Use its skeleton, rest pose, joint names, bone axes and scale when fitting and weighting the Tripo parts. Raw meshes and unrelated auto-rigs need this art step first. Fit the body and clothes to the same skeleton. Use metres, feet at the origin, +Y up, +Z forward in Unity.
2. Keep the art sources outside Resources. Make one prefab or assembled FBX per role under `Assets/Shipwright/Resources/Wardrobe/`. Name it `Player`, `Sailor`, `Gunner`, `Shipwright` or `Physician`. Keep one asset per resource path. Use an identity root, the default rest pose, exposed bones and assigned URP materials. Do not add scripts, cameras, physics or an Animator.
3. Name the **Skinned Mesh Renderer objects** as below. Bind rigid pieces such as hats fully to the appropriate joint. Each name can take an underscore suffix, for example `Shoes_L` and `Shoes_R`. All four test slots need a wearable on a finished role.

| Renderer | Visible when |
| --- | --- |
| `Body` | Always. Include the head, hands and any uncovered skin. |
| `Hat`, `Shirt`, `Pants`, `Shoes` | The corresponding slot is filled. |
| `BaseHat`, `BaseShirt`, `BasePants`, `BaseShoes` | Optional. Shown only when the matching slot is empty. Use these for hair, basic clothing or body regions that would otherwise clip. |

4. Run **Pirate Game → Checks → Modular outfits** in Unity. Check the Console for missing layers, materials or joint mismatches. The [loader](../Assets/Shipwright/ModularOutfit.cs) maps each skin to the existing animated bones, including optional cloth joints. A rejected role logs a warning and keeps its original model.
5. Rebuild and launch the drill. Check from both sides, crouch, carry a crate, board, fire a gun and watch a hire patch. Compare the player from another client. Check hands, shoulders, knees and footwear for gaps or clipping. Test the empty slots as well as the full outfit.

The integration covers third-person skinned meshes and the inspection views. Custom first-person weapon hands, additional garment variants, authored shape keys and new animation rigs need separate work. Material previews use base texture and tint. Check final shading in play. Record the creator, source, permissions and redistribution terms for each model before adding it to the public repository.

## Repeatable checks

Run `-solo -clothingTest` on a graphical client for dressing, transfers, switching hires, dismissal protection, menu captures and a deck view. Run `-server -clothingTest` and two clients with `-connect 127.0.0.1 -clothingTest` for ownership, stale moves, public outfits and disconnect. The first player owns both staged hires in this drill. Run `-inventoryTest` separately for the ordinary chest, repairs and refit limits.
