# Carrying loot home

Start a regular voyage and [board a British ship](boarding.md), or run the Windows client with `-solo -lootDrill` to start at the Jackal’s starboard steps after a victory. Add `-lootCrew` to try it with two hired hands.

![Carrying a naval stores crate back to the Jackal](carrying-loot.png)

1. Cross the plank. Go to the middle of the enemy deck and take the stairs down toward the stern. Aim at a crate or chest and press **E** to pick it up.
2. Walk back up and across. Press **E** away from the Jackal’s rack to put the load at your feet. Aim at it and press **E** to pick it up again.
3. On the Jackal, enter the central stairs from the bow end. Walk aft past the mast. The rack is on the starboard side, opposite the workshop. Press **E** beside it to stow your load.
4. Aim at a racked piece and press **E** to inspect that container. Close with **E**, **I** or the cross. The lids stay closed.
5. Click a good to inspect it. Drag its model to turn it. Take one or take the displayed quantity. Right-click a good to take it directly, or hold **Shift** while right-clicking to take one.

After the victory cheer, hired hands fetch the same crates and chests. You can join them or do every trip yourself. They leave room for cargo already in transit. Flooding takes priority. If someone drops cargo along the route, a player can finish that trip.

Hires use the six starboard places first, then the extra port rack. A slot is reserved at pickup. They can set a crate down from beside the rack, even if you’re standing where they planned to stop. Loaded hires pass the mast on the starboard side and leave by the port side. On the stairs they can switch lanes to pass you.

If you block the way down, hires turn back and leave their loads on the upper deck. If the way back is blocked too, or an urgent order interrupts the trip, the crate goes straight to the deck unless the hire can already reach a shelf. Look forward of the guns first, then aft of the mast if both deck spaces were taken. Pick up a crate with **E** or free another shelf to let the crew try again. A hire blocked on the enemy side of the crossing can leave the crate on that ship’s upper deck. Bring it over before recall to keep it.

The starter rack holds six pieces. Hires put up to two more forward of the guns on the upper deck and leave any excess behind. Deck pieces stay sealed. Bring one down and aim at a racked piece to exchange them with **E**. The displaced piece goes into your hands. The rack is independent of the sea chest and workshop refits.

On larger pirate ships, the new rack faces the centre aisle from port. Each tier adds a column of two, giving Widow’s Crown room for 22 racked prizes. Stand beside the rack you want to use. Look at an occupied berth on that same side to exchange when it is full. The two temporary deck spots remain available after the racks fill.

**Ship changes during a voyage** leave the boarding crates on the ship you just left. Select it again to recover them, including loose parcels on deck, their exact positions and any remaining contents. Your sea chest and personal pack still follow you. A new voyage starts with empty prize racks.

The captain who ordered boarding can press **G** once after victory to recall the crew. Hires already home stay aboard. Hires going to collect more cargo turn around, and carriers bring their current load back. You can still put down or stow what you have. New pickups on the enemy ship and plank stop. Loose cargo left there stays behind.

Walk back to the Jackal and down the boarding steps. The lines release automatically as soon as every player and hire is aboard. If everyone is already aboard, the release is immediate. Hires finish their deliveries after release. Cargo lasts for this voyage.

## Inside the rack

Gold coins are physical loot. The silver [pieces of eight](pieces-of-eight.md) in the top right belong to your character and take no space. Opening a chest or taking its contents leaves your balance unchanged. The director reserved selling for a future port merchant.

For a quick look, run the Windows client with `-solo -goodsDrill`. It puts you beside a stocked rack in the starter hold.

![Inspecting a prize at the Jackal’s rack](prize-goods.png)

| Container | Contents |
| --- | --- |
| Cash crops | Cocoa, tobacco, sugar |
| Rum | Bottles of rum |
| Munitions | Cannonballs, musket ammo, pistol ammo |
| Naval stores | Planks, linen |
| Unmarked chest | Gold coins, rubies, emeralds, sapphires |

Each ship has its own quantities. Reboarding the same ship keeps its original loads. Your crew sees changes to shared containers. Withdrawals fill matching stacks in your pack first. Anything that cannot fit stays in the container. You cannot put goods back. To free space in the pack, move items to the sea chest through the regular [inventory](red-jackal.md#inventory).

## Recovering planks

![An empty rum crate yields one plank for the pack and one for the sea chest](crate-salvage.png)

After taking the last goods, you can leave the empty container in place or select **Break down**. An empty crate yields two planks and a small chest yields one. The panel shows how many will fit in your pack and how many will go to the Jackal’s sea chest. If the combined space is insufficient, the container stays intact. Make room in either inventory and try again.

Breaking down a container frees its rack space immediately. A hired hand walks to cargo on the upper deck and carries it down the stairs, even after cast-off. Flooding takes priority. You can still pick up a load yourself until a hand lifts it. Without hires, bring it down with **E** as usual.

Try `-solo -salvageDrill` to start beside a full rack with two hires and two pieces on deck.

## Models

Run the Windows client with `-solo -cargoStudy` to start below deck facing the samples. Walk with WASD and look with the mouse. Check the names from across the aisle, then look down at the lids. In the Shipwright, fit another room and return to the workshop to hide and restore the display. Start without the switch to see the regular workshop.

![Four stenciled crates and two unmarked chests in the Jackal’s work bay](cargo-hold.png)

The director picked the dark stencil after comparing paint, stencil and paper in the hold. Both long faces and the lid carry the mark. The two smaller chests use the same unmarked model for gems and gold coins. All five models stay closed.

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

The [13 goods](../Assets/Shipwright/Resources/Goods) share a 2048 × 2048 atlas. Shipwright created the meshes, labels and materials under the same terms as the containers. The goods use the same local font setup. Blender writes its Cycles studies to `Builds/ItemIconStudies`. The approved 512 × 512 [inventory icons](item-icons.md) are separate from the model export. To rebuild just the revised pieces, append `-- Ruby Emerald Sapphire Tobacco Sugar` to the Blender command. The first UV set addresses the atlas. The other three encode roughness and metallic finish, red and green tint, then blue tint and an optical flag (positive for cut gems, negative for sugar crystals) for the inspection shader.

```text
python Tools/GoodsPaint.py
blender -b -t 6 --factory-startup --python-exit-code 1 -P Tools/GoodsModels.py
```

## Handoff

The director chose two planks for an empty crate and one for a small chest, with overflow from the pack going to the sea chest. The first pass keeps the container intact if there is no room for the full yield.

The director chose physical trips, automatic help from hired hands, a dedicated starter rack, two overflow spots and retention at the Jackal’s rail. The trial uses one of each crate and two small chests per ship, six berths on each enemy rack and five spaces per container. The director chose rendered icons, a larger 3D view, the goods above, separate musket and pistol ammo, quantities that vary by ship and take-only transfers. Cocoa outranks tobacco, then sugar, in [game data](../Assets/Shipwright/TradeGoods.cs) only. The quantity ranges and larger loads on bigger ships are initial tuning. Prices and firing costs remain open. Stow planks and linen from naval stores or planks from salvage in the Jackal’s sea chest for [repairs](red-jackal.md#damage-control).

After the first inspection, the director requested mixed cuts and rough stones, more definition in the tobacco and finer detail on the sugar. Each gem model now groups three cuts with three rough crystals of the same kind. The stack number gives the actual quantity. The tobacco has raised veins and curled leaf edges. Sugar keeps the original sack, cane and scoop silhouette.

## Checks

- Run `-solo -fleetBoard` to check every rack and upper-deck position, withdrawals, full racks, exchange, crew delivery to port, and saved prizes on return. On a local server and two clients run `-companyTest` for the full flagship manifest and the T2 return trip.

- Run `-solo -deliveryTest -spacingTest` for two loaded hires recalled from either side, a captain in the rack aisle, blocked stairs, interrupted deliveries and a full deck. With `-deliveryTest` on a private server and two connected clients, the captain recalls both carriers while the other player stands at the rack. Both clients should report `Network delivery checks passed`.
- Run `-solo -salvageTest` for both wood yields, split and full inventories, repeated requests, deck pickup, player intervention and the walk down to the rack.
- Run `-solo -goodsTest` for the 13 models, selection, withdrawals, reinspection, pack limits, a trip to the sea chest and small-window captures.
- Run `-solo -lootTest` for all three stair layouts, pickup, drop, redelivery, inspection, crew trips, overflow, exchange and recall with empty and loaded hires. Gameplay captures go under `Builds`.
- Run a private `-server -lootTest` and two matching `-connect 127.0.0.1 -lootTest` clients. The drill stages a race for the same crate and a recall with one player still on the plank. Expect one winner, automatic release when the second player returns and two successful inspections. Both players should see the same planks disappear, with just one pack receiving them. After the last linen is taken, both players try to break down the same crate. Expect a single award of two planks and both views to close. Use protocol 57 throughout.
- Repeat with `-lateSalvage` on just one client. That client waits for the other player to dismantle the crate before submitting its claim. Check for `Late salvage claim awarded no planks` on the delayed client and `Network salvage gained 2` on the other.
- Run `-solo -boardingTest` for the original fight and release, `-solo -jackalTest` for the workshop aisle, `-solo -crewTest` for repair routes, `-solo -inventoryTest` for the sea chest and `-solo -cargoStudy -cargoTest` for the workshop display.
