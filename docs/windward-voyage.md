# Windward Banks VII solo scale test

This local build starts from main ed08442. The map director's Edition VII chart spans 48 by 32 km and includes six main islands, nine medium islands and 25 cays. The original chart and seabed come from the local Windward Banks/Edition 7 project. Its export-unity.cjs resamples the north-first 32 m grid to 3001 by 2001 signed decimeter heights at 16 m spacing, gzip compressed. The additional samples interpolate the source.

Launch Builds/Client/PirateGame.exe with -solo or choose Singleplayer. The Jackal starts east of San Telmo, 15.68 km east and 19.328 km north of the southwest corner, looking west-northwest at 282 degrees. Walk up the stern steps, face the wheel and press E. Tap W three times for full sail, steer with A and D, hold Space to center, and tap S to reduce sail. Hold M to check position. Sailing continues with the chart open.

Try steering right around San Telmo's northern tip, then check turning room and the time to the next island. The existing ocean, wave motion, flooding, patrols and 2.5 m grounding limit are unchanged. Dashed shipping lanes are planning marks, with no merchant spawns or new port interactions. Patrols still use open-water navigation. Multiplayer retains the practice ocean.

## Earlier Edition III test


The original chart test ran on a Windows client built on e3df525. The solo helm, patrol and incoming broadside tests passed. The patrol passed at 37.5 m and the Red Jackal had 96 integrity after the salvo. The starting water depth was 66.1 m. Multiplayer and patrol navigation near land were not tested.

![Windward Banks from the helm during the solo test](windward-helm.png)

## Island inspection

Run the survey client with `-solo -survey` to start above San Telmo. In singleplayer press F6 while walking or steering to enter or return. Leave cannon or station views first. The solo simulation pauses during inspection. The camera passes through land, stays within chart bounds and ranges from 2 to 4,500 m above sea level.

Use F7 and F8 to cycle through the six main islands, nine medium islands and 25 cays. The names Cay 1 through Cay 25 are inspection numbers. Look with the mouse and move horizontally using WASD. Use Space to climb, Ctrl to descend, Shift for fast travel and Alt for close inspection. Hold M for camera position on the chart. F9 toggles flight instructions.

Build the separate Windows client with Unity's `-executeMethod PirateBuild.SurveyClient`. Run `-solo -surveyTest` for the camera jump and resume check. The stop list is derived from the Edition VII outlines by survey-stops.cjs alongside the local map source.

## Survey rendering

Flight mode uses a 42 km camera limit. Haze fades the land by 34 km and water by 36.5 km. At close range the survey uses the same wave mesh as the ship. The distant view blends to filtered water shading between 85 and 270 m and tapers wave displacement on the sparse outer mesh. Returning to the deck restores the sailing camera settings. These changes do not alter the wave simulation.

WindwardSand, WindwardDirt, WindwardGrass and WindwardRock are original 1024 px repeating color maps generated locally for this project by Codex with terrain-tiles.cjs in the Edition 7 map folder. They contain no third-party imagery. The land shader blends the textures according to elevation, local slope and surface variation. The material uses the chart's existing height field.

The survey test now also saves SurveyBeach.png, SurveyRock.png and SurveyDistance.png under Builds for shore and horizon review.
