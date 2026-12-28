# Pirate Game

**Joining the team?** [Choose your job and copy your first Codex prompt](docs/crew.md). The guide includes setup help, playtests and how to send work for review.

A co-op PvE game about keeping a ship afloat long enough to bring the loot home. Steer into range, fire cannons, patch holes and sing together on the voyage back.

Try the [Red Jackal duel](docs/melee-duel.md) with `-solo -duelDrill`. Press **F** to face a fixed bayonet and **R** to reset. Omit the flag for ordinary boarding.

**Current build** - Sail the Red Jackal, fire the four practice guns and [save a flooding sloop](docs/red-jackal.md#damage-control). Play offline or join a dedicated crew server. [Hire up to two pirates](docs/red-jackal.md#hired-crew) on the Jackal and face a [British and Spanish patrol](docs/enemy-watch.md). In solo you can also [switch ships](docs/fleet-dock.md) and take a larger crew.

See [naval combat direction](docs/design-direction.md) for playtest findings, agreed changes and open questions about the first enemy.

To try editable cursive in the Unity editor, open [Pirate Game → Journal hand](docs/journal-hand.md).

## Play

Try the [deck audio drill](docs/deck-audio.md) with `-solo -audioDrill` to start beside a brig with two hired hands, a cutlass and a musket.

Open `Builds/Client/PirateGame.exe` on Windows, [launch the macOS player](#macos-playtest-on-apple-silicon), or press Play in Unity's Bootstrap scene.

- **Single Player** starts on the Jackal at [Windward Banks VII](docs/windward-voyage.md). Hold **M** to view the chart while sailing. Multiplayer uses the open ocean. Use `-solo` to skip the menu during testing.
- **Multi Player** waits for a dedicated server on this computer by default. You can start the server before or after selecting it. Cancel or press Esc to go back. For a LAN server, launch with `-connect <server-ipv4>` to join directly.
- Walk with **WASD**, hold **Shift** to [sprint](docs/red-jackal.md#sprinting), look with the mouse and jump on the upper deck with **Space**. Hold **Left Ctrl** to [crouch](docs/red-jackal.md#crouching) and move at half speed. You can aim and fire while crouching. Carrying loot prevents sprinting. Walk up the two stern steps and around either side of the wheel. Walk down the stairs from the bow side of the hatch or drop through the open end by the mast. Walk toward the bow up the stairs to return. The shipwright bench is aft on the port side of the lower deck. **Esc** opens the [handwritten pause preview](docs/red-jackal.md#handwritten-pause-preview). Press **Esc** again to resume. Solo play pauses while the drawing is open. A multiplayer crew keeps playing.
- Draw a [flintlock](docs/flintlocks.md) with **3** (service), **6** (fine) or **7** (officer’s). Hold **right click** to aim, **left click** to fire once and tap **R** for a free 15-second reload. Use **E** for interactions and aimed repairs while armed. Press the same number again to holster. **I** opens the inventory.
- Turn around, climb the stern steps and look at the wheel. Press **E** or **left click** to take it. Tap **W/S** to step between furled, quarter, half and full sail. Hold **A/D** to turn the wheel, then release to keep that angle. Hold **Space** to wind it back to center. The mouse orbits the camera, which pulls back with speed. Press **E** to leave. The wheel and sails stay set.
- At the wheel, press **0** to [drop anchor](docs/red-jackal.md#helm) at half sail, quarter sail or with sails furled. The ship brakes faster than coasting and holds when you leave the wheel. Press **0** again to raise the anchor and keep your sail setting.
- Look at a nearby cannon. When the dot becomes a hand, press **E** or **left click** to take it. Aim with the mouse or arrows and use a separate **left click** to fire. Keep aiming through the eight-second reload. Press **E** to leave at any time. Three quiet targets lie to port. From spawn, look left for the 21 m patrol brig at 38 m, the 26 m heavy brig at 90 m and the 30 m brigantine at 142 m. The 52 m spacing leaves room to turn between them. For the [moving patrol](docs/first-battle.md), take the wheel and tap **W** twice. Sail straight at half sail and watch for the British T1, Spanish T4 and British T7 crossing ahead. Try full sail to escape. Sight down the barrel and time shots with the roll. The hollow ring shows relative accuracy. For shot prediction, enable **Cannon guide (debug)** under **Settings** before sailing or **Adjust** in the pause menu. It starts off each launch. Four direct hits disable one sail. Hold **Tab** to check both sails. Hold **R** on the upper deck near the mast for four seconds per sail, or look at the mast and hold **E** or **left click**. Shoot intact cloth around the holes. Aim low on the hull for faster flooding. The moving patrol fires bow to stern as soon as its guns can reach you. A square waterline hit can open a hole immediately. The anchored ships stay quiet. A sunken ship returns to its berth or its own slot in the column. Cannonballs inherit the muzzle’s motion at launch and fly independently after that. Fast shots grazing a wave can skip once, losing speed before they hit a ship or splash down. Submerged shot travels up to 4 m.
- Press **H** on foot in Singleplayer to stage a hit. Hold **Tab** to check six hull sections and [repair supplies](docs/red-jackal.md#damage-control). Go below through the hatch, aim at a nearby hole and hold **E** or **left click** to patch it. Hold **R** at a repair station to seal that section’s holes lowest first. Hold **Q** below deck to bail. A full bilge ends the voyage. For co-op drills, start the server with `-repairPreview`.
- On foot in solo or co-op, press **B** and open **Crew**. Hire up to two shipmates on the Red Jackal. In solo, choose **Ships** for [eight more hulls](docs/fleet-dock.md) with larger crews and multiple boarding planks. Choose **Damage control**, **Fire** or **Stand by** for each pirate. The roster is shared across the voyage. Human players use no berths. Use matching protocol 46 builds for the server and players.
- [Board an enemy ship](docs/boarding.md) with at least one living hire. Come alongside. With one hire, press **G** by either chain rack on the facing side. You each throw one grapple and lift the plank together. You regain control when it lands. With two hires, press **G** from the wheel or on foot to send the crew. Try `-solo -pairedBoardingDrill` with one hire or `-solo -boardingDrill` with two. Draw your cutlass with **5**. Hires secure the landing and advance when you cross. Tap right click with the blade drawn to parry an incoming bayonet, then left click to counter.
- [Carry loot home](docs/cargo.md) after victory. Press **E** to pick up a piece, put it down, stow it at the rack or inspect it there. Select a good to turn its model and take one or a stack into your pack. Break down empty containers for planks. Hires carry deck cargo to free rack spaces. Start at a stocked rack with `-solo -goodsDrill` or add hires and two deck loads with `-solo -salvageDrill`. Try `-solo -lootDrill` alone or add `-lootCrew` for two hired hands. The captain who gave the order can press **G** after victory to recall the crew. Walk back aboard to let the ships separate.
- **Revive a crewmate** with [rum](docs/red-jackal.md#rum-revival). Take a bottle from the shared sea chest into your pack. Select it, press **1** or **2**, close inventory and press that number to draw it. Face a fallen friendly up close and hold **E** or **left click** for five seconds. A physician can also use rum left in the chest. Try `-solo -reviveDrill` with a fallen hire and two bottles already in your pack.
- [Character health](docs/red-jackal.md#character-health) starts at 100. A direct cannon hit takes 90, knocks survivors off their station and stuns them for 2.5 seconds. Press **Tab** to check your health. Try `-solo -healthTest` for a short scripted demonstration.
- Press **B** while walking in Singleplayer to open the Shipwright. Choose a gun or sail, or open **Below deck** for the one port bay. Pick a part or **Remove**. **Apply refit** updates the sloop, and **Revert** cancels the pending draft. Press **B** or **Esc** to walk again. Applied changes last for the current voyage.
- Open **Keys** in the pause menu for the shortcut list. Open **Settings** before sailing or **Adjust** while paused to change **Fullscreen**, the cannon guide and melee options. **F11** also toggles fullscreen in the Windows and macOS players. Windowed mode supports dragging the edges to resize. Unity's Game view uses the editor's own sizing controls.

- Find the [three cutlasses](docs/cutlasses.md) in the first armory row of the sea chest. Draw your service blade with **5**. To change blades, select another cutlass and press **5** in the chest. **Left click** for one alternating cut. Use **E** to interact while armed.
- Find the three [British muskets](docs/muskets.md) in the shared sea chest below deck. Draw your service musket with **4**. Select another musket and press **4** in the chest to replace it. Left click thrusts or strikes with the butt at close range. Hold right click to aim a loaded musket or guard with an empty one. Left click while aiming to fire. Press **R** for a free 12-second reload. Try `-solo -bayonetDrill` for an on-deck practice partner. Against British sailors a pistol shot deals 50 damage and a musket shot deals 75. A brief cross around the dot confirms a hit.

### Inventory

Try `-solo -clothingDrill` to start at the sea chest with two hires and spare [clothing](docs/wardrobe.md). Players start in the captain’s outfit. Recruits bring their own work clothes, accessories, service cutlass and loaded service pistol. Clothes and accessories are visible to everyone. Removing them leaves hair, facial hair and basic linen in place. Press **9** to select a pirate you hired and exchange items with them. **B** still handles hiring and orders.

Press **I** on foot. The top row has a hat, shirt, pants, shoes and five accessory spaces. Use **1–2** for tools or rum, **3** for a pistol, **4** for a musket and **5** for a melee weapon. You start with a double sling. Move the extra pistols on **6–7** into your pack before removing it. Try all four [pistol straps](docs/pistol-straps.md) with `-solo -strapDrill`. The largest adds **6, 7, 8, 0** on foot.

To share items, go below deck and walk forward along the starboard side of the stairs. Face the sea chest beside the barrels and press **E** or left-click. Drag an item between slots or click the item and then its destination. Right-click to transfer quickly. Hold **Shift** when dropping to move one. See [equipment, capacity and co-op rules](docs/red-jackal.md#inventory).

The sea chest starts with 20 planks, 20 linen and 8 bottles of rum. Each completed patch costs one plank. Mending a sail at the mast costs one linen. The crew uses the Repairs slots first, then spare stacks in the 50 general slots. When a material runs out, stow more in the sea chest to resume that repair.

## macOS playtest on Apple Silicon

Open `Tools/Mac.command` to launch in fullscreen. The first run builds the player if needed. Choose **Single Player** for offline play, or run `./Tools/Mac.command play -solo` to start on deck. The pointer hides during play and returns for **Esc** and **B** menus. Once built, `Builds/Mac/Pirate Game.app` runs without the editor or Hub.

Fullscreen uses the actual game area in display points, accounting for space reserved around a camera housing. Switch with **F11** or **Settings**. A new window defaults to 70% of the screen in each direction, including the title bar. Resize the window and toggle fullscreen twice to return to your chosen size. Explicit launch dimensions take precedence. Hover any window circle to bring colour into all three.

To rebuild after source changes, run `./Tools/Mac.command build`. The script expects a licensed Unity editor at `/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app` and the Apple command line tools. Set `UNITY_EDITOR` to the path of your `Unity.app` if the same editor version is elsewhere.

The script stages assets, packages and settings under `~/ChatGPT/Pirate Game/run.*` and prints the run folder for logs. It accepts checked-out Git LFS files or verified objects already present in this checkout's `.git/lfs/objects`. Run `./Tools/Mac.command prepare` to check the copy without opening Unity. The corresponding editor menu item is **Pirate Game → Build → macOS Client**.

With the game closed, run `./Tools/Mac.command play -solo -frameTest` to measure frame pacing. Each view warms up for three seconds, then samples eight seconds on deck or at the cannon. The player writes resolution, cursor state, average FPS and frame-time percentiles to `player.log` and exits. Keep the game in focus. Add `-uncapped` to compare with display sync off.

### App artwork

The director supplied the [Icon Composer package](Pirate%20Game.icon) and [ICNS](Tools/PlayerIcon.icns) based on the Blender render of the [Red Jackal deck rose](Assets/Shipwright/Editor/ShipInlays.cs). With Xcode 26 or later selected, the Unity Mac build runs `actool` to compile the layered icon before signing. No Xcode project is needed. Older systems and builds with only the command line tools use the ICNS. Windows builds use the director’s separate [transparent compass PNG](Assets/CompassRose.png), supplied as `Frame.png` at 962 × 962 pixels.

## Windows setup

1. Install Git LFS and run `git lfs install` before cloning. For an existing checkout run `git lfs pull` too.
2. In Unity Hub install [**6000.7.1f1 (Unity 6.7 LTS)**](https://unity.com/releases/editor/whats-new/6000.7.1f1) with **Windows Dedicated Server Build Support**. Add the repository root as a project. Unity restores the pinned packages on first import.
3. Close the Unity editor before batch builds. From PowerShell in the repository root run the following commands.

```powershell
./Tools/Build.ps1
./Tools/Smoke.ps1
```

The first command builds both Windows executables. For a custom install, supply `-Editor` with the full path to Unity.exe. The smoke test checks offline play, then starts a multiplayer client before the server on UDP 17777. It verifies reconnect attempts, movement, jumping, a second player and replacement after a disconnect. It stops its processes on exit. Find build and test logs under `Builds/`.

On Windows the batch editor and its shader workers run at below-normal priority so the player can keep drawing during a build. A busy machine may take longer to build. For a [muted frame test](docs/red-jackal.md#flooding-and-frame-pacing), build the client and run `./Tools/FrameTest.ps1 Dry`, `Flood` or `Deck`. Add `-Visible` to show the test window.

## Updating an existing checkout

Close Unity and save your work on your feature branch before bringing in the latest `main`. Use the exact editor in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt), even if you already have 6000.7.0f1 installed. If your branch has accidental editor upgrade changes, have your agent separate those from your feature work before merging. Keep a backup of any uncommitted work.

Allow time for Unity to reimport assets, then rebuild both executables. Everyone joining a voyage should use builds from the same revision. Coordinate future editor upgrades with the lead in a dedicated change.

## Test two multiplayer windows

Run the server and two clients in separate terminals. These commands deliberately use small windows so both fit on the same screen.

```powershell
./Builds/Server/PirateServer.exe -batchmode -nographics -logFile Builds/voyage.log
./Builds/Client/PirateGame.exe -connect 127.0.0.1 -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew1.log
./Builds/Client/PirateGame.exe -connect 127.0.0.1 -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew2.log
```

Click a game window to capture the mouse. Other players appear as sailors in colored coats. If the server stops, the client returns to the waiting screen and retries automatically.

By default both sides use `127.0.0.1` on UDP port `7777`. On a trusted LAN use `-bind <server-ipv4>` on the server and `-connect <server-ipv4>` on clients. Pass `-port <number>` to all processes to change ports. This prototype has no authentication. Keep it off the public internet.

To capture the first-person view, run the graphical client from the repository root with `-solo -deckCapture`. It writes `Builds/Deck.png` after three seconds. The client loads the Red Jackal FBX from Resources and draws the sea in `DeckView.cs`. The shared walking rules are in `DeckLayout.cs`. Run **Pirate Game > Check Red Jackal walk** in the editor for collision and traversal checks. Launch the client with `-solo -jackalTest` from the project root to walk a scripted route, capture the first-person views in Builds and quit. See [Red Jackal asset and test notes](docs/red-jackal.md).

## Build targets

Use **Pirate Game → Build** in the editor or pass `Client`, `Server` or `LinuxServer` to `./Tools/Build.ps1`. Linux requires the Linux Dedicated Server Build Support module. Copy the entire output directory for a target, excluding Unity backup folders. Build outputs are ignored by Git.

See [architecture decisions](docs/tooling.md) and [contributor instructions](AGENTS.md) before changing gameplay.
