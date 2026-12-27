# Fleet dock

The requested layout has British T1–T9 to port and Spanish T1–T9 to starboard, starting with the smaller hulls. Each row is fixed in sea coordinates. They are exhibition models. The original British combat targets and moving patrol remain separate.

## Play in solo

Open B on foot, choose **Ships**, then choose a different hull. The menu closes and you face the bow at a checked berth near the stern. The director chose to keep Ships selected when B reopens for quick comparisons. Your sea position, heading, sail order, anchor and inventory carry over. B closes the menu without changing ships. Use E at the wheel, W/S for sail, A/D to steer, 0 for the anchor and E to step away.

T2–T9 are walkable sailing models. Each has its own deck profile, wheel position, speed, acceleration and turn rates. The four-gun combat simulation, crew stations, boarding and room refits belong to Red Jackal. Switch back to T1 to resume those systems. Multiplayer ship authority and saved formats are unchanged.

## Check the result

Run the Windows player with `-solo -dockTest` from the repository root. The test sends clicks through UI Toolkit, takes screenshots in Builds, checks the two rows, swaps at a nonzero position and heading, takes each new wheel, tries a blocked selection and returns to the original menus. The local test is labelled PG-Test.

## Art and regeneration

Source art comes from the project's existing AdmiraltyFleet, ArmadaFleet and Freebooters Blender collections. The portraits come from Freebooters/T1-Sail.png through T9-Sail.png. Existing project asset permissions apply. The editable sources remain in the local art workspace, outside the public repository. No third-party art was downloaded for this change.

Run Blender 5.3 in background mode with `-P Tools/BakeDock.py -- <art-root>`, then `-P Tools/CheckBerths.py -- <art-root>`. The root contains the three source directories. The second step reads the source ship manifests and balance CSV, checks all eight new standing positions and wheel stances against the exported triangles and regenerates the roster. Keep the generated Unity metadata stable.
