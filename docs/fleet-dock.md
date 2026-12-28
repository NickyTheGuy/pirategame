# Fleet dock

The requested layout has British T1–T9 to port and Spanish T1–T9 to starboard, starting with the smaller hulls. Each row is fixed in sea coordinates. They are exhibition models. The anchored British targets and [moving patrols](enemy-watch.md) remain separate.

## Play in solo

Open B on foot, choose **Ships**, then choose a different hull. The menu closes and you face the bow at a checked berth near the stern. The director chose to keep Ships selected when B reopens for quick comparisons. Your sea position, heading, sail order, anchor and inventory carry over. B closes the menu without changing ships. Use E at the wheel, W/S for sail, A/D to steer, 0 for the anchor and E to step away.

## Arm and crew your ship

| Tier | Ship | Cannons | Hire limit | Planks | Hires with captain | Hires without captain |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| T1 | Red Jackal | 4 | 2 | 1 | 1 | 2 |
| T2 | Black Kite | 8 | 5 | 2 | 3 | 4 |
| T3 | Needlefish | 12 | 8 | 2 | 3 | 4 |
| T4 | Red Scorpion | 18 | 11 | 2 | 3 | 4 |
| T5 | Storm Petrel | 24 | 15 | 3 | 5 | 6 |
| T6 | Gilded Boar | 30 | 19 | 3 | 5 | 6 |
| T7 | Razorfin | 38 | 22 | 3 | 5 | 6 |
| T8 | Sea Viper | 50 | 30 | 4 | 7 | 8 |
| T9 | Widow’s Crown | 64 | 38 | 4 | 7 | 8 |

The director chose individual gun upgrades and a travelling crew with excess hands in reserve. B → Crew → Hire crew recruits one hand at a time. Specialists can be hired repeatedly within the total limit. On T2–T9 new gunners start on Fire and shipwrights on Damage control. Physicians tend fallen crew. Open Aboard to page through the roster and change orders. The earliest hires get berths first. When the ship fills up, the remaining hires wait in order and return automatically when space opens. A hand keeps their orders, skills, trust, condition and equipment for this voyage. Press **9** to manage equipment. Use the arrows beside the names to page through larger crews.

In B → Ship upgrades, choose a deck and a numbered port. Numbers run from stern to bow on each side. Compare the selected gun and both broadside totals, then apply or revert. Guns, the two groups of sails, hold bays, reloads and damage stay with their hull. Each different room effect applies once. The game keeps the shared sea chest contents when changing ships, even if the next hold is smaller.

Stand behind an unoccupied gun, look at it and press E. Aim with the mouse or arrows, left-click to fire and press E to leave. Gunners engage live British targets. Below deck, hold R in the damaged section to patch it with a plank and Q to bail. By a mast, hold R to mend sails with linen. H starts a practice leak in solo.

## Boarding and prizes

Choose a British or Spanish target at most one tier above yours. Destroy all its working sails and come alongside, parallel in either direction. Each sail has a [separate three-minute wait](boarding.md#give-the-order) before repair. Look for glowing hooks on the facing rail. Press G with two living hires per plank. With exactly one fewer, release the wheel and stand by a glowing chain rack on the weather deck to fill that position yourself. Fewer hands cannot start the order. The same pairs handle the hooks and the lift. Losing a carrier before the planks land breaks off the attempt.

The director asked for multiple simultaneous paths and two people per plank, allowing the captain to replace one hire. The current scale uses two paths on T2–T4, three on T5–T7 and four on T8–T9. The adjacent planks use steps between the guns. On commissioned patrols, landing positions follow the actual battery layout. A larger crew can leave shipwrights and physicians on the home deck while the boarding party fights. Both ships suspend cannon fire during boarding. Walk across any plank and fight the defenders.

After victory, descend the enemy's after stairs. Look at a crate or chest and press E to lift it. Cross back, descend your central stairs and press E beside the starboard prize rack. Look at a racked container and press E to inspect its contents. Empty crates and chests can be broken down for planks. Hired boarders also make physical trips after the cheer. Press G to recall them, then get back aboard. The plank stays out until the living party has returned. The director chose to carry secured prizes along on ship changes. All tiers retain the existing six rack spaces and two overflow spots, separate from the sea chest.

These changes run in the current solo voyage. Multiplayer ship authority and saved formats are unchanged.

## Check the result

PG-Test on Windows at `c43fcd9` covered all 244 gun stations across T2–T9 and all 23 plank paths in both directions. Compare the [T9 crossing](fleet-crossing.png) with the [last hire at 960 × 540](fleet-last-hire.png). The selected hire sits on page 19. Both national fleets passed the T1–T9 patrol drill, including the extra landing positions on the commissioned decks. The solo drill stages the final casualties. A complete battle on every possible pairing remains untested.

Run the Windows player with `-solo -dockTest` from the repository root. The test sends clicks through UI Toolkit, takes screenshots in Builds, checks the two rows, swaps at a nonzero position and heading, takes each new wheel, tries a blocked selection and returns to the original menus. The local test is labelled PG-Test.

Use `-solo -fleetService` for the T2–T9 battery, hire and equipment checks. It opens the real menu, switches ships, checks the stations, changes a single gun, tests the last port, fits sails and rooms, and exercises damage and repairs. T9 hires 26 gunners, six shipwrights, four sailors and two physicians, giving an example of a full crew. The test follows the hires down through the smaller ships and back to T9, then opens the last hire’s inventory and returns to the first. Run `-solo -warshipTest` to check the additional landing points on both sides of the commissioned hulls. The existing `-crewTest` and `-refitTest` cover Red Jackal.

Use `-solo -fleetBoard` for boarding. This drill stages close targets and the final enemy casualties. It checks the carrier minimum, an interrupted lift, both captain and crew orders, crossings, hold access, dropped cargo, hired deliveries, recall and prize transfer. Red Jackal retains its existing `-grappleTest`, `-boardingTest` and `-lootTest` checks.

Run `-solo -boardingMatrix` in a graphical player to check all 106 legal ship pairings. The drill stages an angled approach on each side with matching and opposing headings. It uses a captain and hires on two approaches and hires alone on the other two. It checks the order, rendered hook and plank grips, clearance from the guns, final alignment, the plank tips, and the crew landing. A separate walk checks both directions on each of the 1,288 routes. The drill also checks the 56 excluded pairings. It ends each encounter at the crossing. Use `-fleetBoard` for the return trip.

Add `-matrixPictures` for a 1920 × 1080 gameplay image per pairing and seven earlier poses against each same-tier British opponent. Look in `Builds` under the player's working directory. In the log, the final number after the two ship codes identifies the approach. 0 and 1 are matching headings, 2 and 3 are opposite headings. Even numbers are starboard, odd numbers port.

For continuous motion, run `-solo -patrolBoard S9 -raidTest -boardingClip`. This records a four-plank attack at 24 fps in `Builds/Film` and writes the listener mix beside `Builds`. Choose another target with B1–B9 or S1–S9.

## Art and regeneration

Source art comes from the project's existing AdmiraltyFleet, ArmadaFleet and Freebooters Blender collections. The portraits come from Freebooters/T1-Sail.png through T9-Sail.png. Existing project asset permissions apply. The editable sources remain in the local art workspace, outside the public repository. No third-party art was downloaded for this change.

Run Blender 5.3 in background mode with `-P Tools/BakeDock.py -- <art-root>`, then `-P Tools/CheckBerths.py -- <art-root>`. The root contains the three source directories. The second step reads the source ship manifests and balance CSV, checks all eight new standing positions and wheel stances against the exported triangles and regenerates the roster. The pirate hull files include separate shot collision meshes for wood, fittings and the two groups of canvas. Guns and hold equipment are fitted at runtime. Regenerate the eight hull files and roster together. Keep the generated Unity metadata stable.
