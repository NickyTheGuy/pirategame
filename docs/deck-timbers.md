# Deck timbers · references and fitting notes

The game's ships sail around 1710. This pass keeps the established ships, openings, guns, interior height and boarding routes. It uses early eighteenth-century models to decide where to concentrate the ornament and how the joinery should read at eye level.

## What informed the work

- The [Greenwich 50-gun fourth rate, circa 1703](https://www.rmg.co.uk/collections/objects/rmgc-object-66179) is the main reference. Look at the [wheel and rail](https://collections.rmg.co.uk/media/575/552/l2419_005.jpg), the [belfry and capstan](https://collections.rmg.co.uk/media/575/549/l2419_004.jpg) and the [stern carving](https://collections.rmg.co.uk/media/575/555/l2419_006.jpg). Its shaped posts, close-set balusters, narrow painted friezes and small panes inspired the new rails and framed cabin lights. The game's broad stair openings and jump clearance take priority over copying the model’s proportions.
- A [Greenwich sloop of about 1712](https://www.rmg.co.uk/collections/objects/rmgc-object-66361) has a long quarterdeck without another raised level above it. Smaller ships keep their low profiles. The brief calls for the first walk-in rooms below deck near the stern.
- The Spanish Naval Museum's [shipbuilding collection](https://armada.defensa.gob.es/ArmadaPortal/page/Portal/ArmadaEspannola/cienciaorgano/prefLang-en/01cienciamuseo--03colecciones--02fondos--01construccionnaval?showVolver=1) includes a 2000 model of the 1687–1705 galleon *Nuestra Señora de la Concepción y de las Ánimas*. Its [painted bands and gilded stern](https://armada.defensa.gob.es/archivo/museonaval/03colecciones/02fondos/01%20Construcci%C3%B3n%20naval%20militar/3.Concepcion.jpg) informed the Spanish trim. The shell badge, red paint, arched heads and fleet colour schemes are art choices.
- North Carolina’s [account of the capture of La Concorde](https://www.dncr.nc.gov/blog/2016/11/22/blackbeards-death-his-head) gives an example of pirates using a captured vessel. The pirate ships retain different construction and finishes. Their crossed blades and compass devices are fictional.
- The [John Bellinger backstaff at Greenwich](https://www.rmg.co.uk/collections/objects/rmgc-object-42260), circa 1700, provided the 612 mm and 84 mm radii for the navigation instrument above the charts. The two arcs, contrasting scales, rivets and timber frame are modelled in the game. The mounting hooks are an interpretation.
- For a later, explicit mechanical drawing, see the USS Constitution Museum’s [gun deck framing plan, sheet 2](https://ussconstitutionmuseum.org/wp-content/uploads/dlm_uploads/2020/01/15644-Gun.pdf#page=2). The beam sections and knee details help explain the bearing surfaces, bevels and how timber frames surround openings. The dimensions in the game come from its own exported decks.

These sources guide the design. No museum images are packed into the game. The desks, berths, rugs and dramatic tier progression are artistic choices. The cabin windows use inset reflective panes against the solid stern.

## Fitting and checks

- Pirate planks are 136 mm thick and the naval decks 145 mm. Fit posts to the underside of each beam, leaving clearance for existing hatch rails, mast collars, guns, stair finials and the sloping mizzen. The shadow and close views use the same timber. Shots use simplified solid surfaces.
- Fit each row of stern lights to that hull’s spacing and omit bays outside the room. Keep the T3–4 pirate hold walls against the original bulkhead, the T3 Spanish chart above the rack, and the existing folded doors on the T3 British brigantine.
- The Sea Viper grating now rests on the quarterdeck at a longitudinal position of −11.50 m. It previously extended 0.875 m over the edge. The export correction changes the position of its 240 vertices. Nineteen loose items were repositioned around the timber and cabin walls. Breakable cover retains its locations.
- The grain follows the long axis of the new stock. Existing deck materials use a finer grain layer, recessed fixings and different wear from board to board. Small relief details fade as the view recedes.
- In PG-Test, run `-solo -dockTest -storesTest` for the cabin walk and triangle checks. Compare the framing, stair and door views. Check `-solo -fleetService` and `-solo -fullWatch -gunCrewTest` for loading room, `-solo -tacticsTest -escortTest` for vaults and `-solo -coverTest` for solid fittings. Inspect the seams on the move. A still image cannot show every possible intersection with moving crew or rigging.

## Hull relief

The director wanted the sides to have the same depth as the deck fittings. Keep the existing livery and openings. The projecting lip and hollow on the heavier wales, staggered plank ends and treenails are interpretations. Check them at water level as well as from the next ship.

- For the packed ships, the Brightwork importer reads the outer corners of each sweep. It uses the sea mesh for naval dimensions because the exhibition hulls round their stations to 50 mm. A missing pair of faces ends a run. The near mesh adds the profiles in the same draw and damage shader as the hull. The distant mesh and hit surfaces retain the original cost and shape.
- The Jackal and first three patrols have separate FBX parts. The visible copy replaces the outer quads, keeping the imported material slots and the working damage cuts. The original shot colliders stay in place.
- The raised naval guns keep their round gilt rings. The galliot has two bow guns and a low breastwork. There is no row of side ports to frame there.
- Use `-solo -dockTest -storesTest` to capture `PG-Test-<ship>-Hull.png` and `PG-Test-<ship>-Ports.png` for each ship. Compare the same tier and lens before and after a change. Check firing arcs, board through the gate and watch the bow and gun lids from a moving ship.

## Bow and stern fittings

The director wanted deeper figureheads, carvings and windows, increasing in grandeur by tier. The choices of animal, colour and level of ornament follow the existing fleet devices. Inspect the side view and the returning view over the stem together. The Jackal, watch lions, paired sea serpents, Castilian lion and Hispania retain their original carvings beneath the new details. On the pirate ships with replacement heads the new face range takes the place of the original at upload. Keep the original welded vertex IDs for rigging, damage and cloth.

- `Tools/BakeDock.py` visits each visible evaluated mesh in order. For a new pirate bake, count the triangles before and within each `Figurehead |` object, excluding the same guns, bays and flax, and refresh `OriginalHead` in `Figureheads.cs`. Check both the index count and the location before changing a range.
- `RigLeads.cs` uses the original triangle ranges of the bowsprit leads. The first three British exhibits have their own seats. Keep the 50 mm dock weld separate from the sea rig. Check `ClassicLeads` importer warnings on the four FBXs. After a new export, verify `SheetLeads` against the new tubes and their paired endpoints before keeping the belaying blocks.
- Real timber supports the fighting-top corners and spans the centre of the square yards. The raised windows and split mouldings follow the original counters. The panes sit on a solid backing. Keep the existing shot surfaces and gameplay hull.
- `-solo -dockTest -storesTest` captures Bow, Figure, Stern and Gallery for each ship. Check the rope separation log, test reefing and reload clearance, then view the crest from either quarter. This covers the inspected poses. It cannot certify every combination of moving sails, damage, oars, crew and camera angle.
