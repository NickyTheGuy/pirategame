# Pirate Game

**Joining the team?** [Choose your job and copy your first Codex prompt](docs/crew.md). The guide includes setup help, playtests and how to send work for review.

A co-op PvE game about keeping a ship afloat long enough to bring the loot home. Steer into range, fire cannons, patch holes and sing together on the voyage back.

**Current build** — Explore a stationary sloop in first person on an animated sea. Every crew member joins the dedicated server as a client. The server controls walking, jumping and collision with the mast and rails. [Ship movement and steering](docs/first-battle.md) come later.

## Windows setup

1. Install Git LFS and run `git lfs install` before cloning. For an existing checkout run `git lfs pull` too.
2. In Unity Hub install [**6000.7.1f1 (Unity 6.7 LTS)**](https://unity.com/releases/editor/whats-new/6000.7.1f1) with **Windows Dedicated Server Build Support**. Add the repository root as a project. Unity restores the pinned packages on first import.
3. Close the Unity editor before batch builds. From PowerShell in the repository root run the following commands.

```powershell
./Tools/Build.ps1
./Tools/Smoke.ps1
```

The first command builds both Windows executables. For a custom install, supply `-Editor` with the full path to Unity.exe. The smoke test starts a local server on UDP 17777, connects two clients, terminates one and connects a replacement. Each client checks its walk, jump and landing against server updates. It stops its processes on exit. Find build and test logs under `Builds/`.

## Updating an existing checkout

Close Unity and save your work on your feature branch before bringing in the latest `main`. Use the exact editor in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt), even if you already have 6000.7.0f1 installed. If your branch has accidental editor upgrade changes, have your agent separate those from your feature work before merging. Keep a backup of any uncommitted work.

Allow time for Unity to reimport assets, then rebuild both executables. Everyone joining a voyage should use builds from the same revision. Coordinate future editor upgrades with the lead in a dedicated change.

## Join a local voyage

Run the server and two clients in separate terminals. Leave the server running.

```powershell
./Builds/Server/PirateServer.exe -batchmode -nographics -logFile Builds/voyage.log
./Builds/Client/PirateGame.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew1.log
./Builds/Client/PirateGame.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew2.log
```

Click a game window to capture the mouse. Use **WASD** to walk, **mouse** to look, **Space** to jump and **Esc** to release the cursor. Other players appear as sailors in colored coats. You can also open `Assets/Scenes/Bootstrap.unity` and press Play to join as a client. Restart Play or relaunch a client to reconnect.

By default both sides use `127.0.0.1` on UDP port `7777`. On a trusted LAN use `-bind <server-ipv4>` on the server and `-connect <server-ipv4>` on clients. Pass `-port <number>` to all processes to change ports. This prototype has no authentication. Keep it off the public internet.

To capture the first-person view, run the graphical client from the repository root with `-deckCapture`. It writes `Builds/Deck.png` after three seconds. The boat and sea are generated at runtime in `DeckView.cs`. Edit `DeckLayout.cs` for shared deck dimensions and collision bounds.

## Build targets

Use **Pirate Game → Build** in the editor or pass `Client`, `Server` or `LinuxServer` to `./Tools/Build.ps1`. Linux requires the Linux Dedicated Server Build Support module. Copy the entire output directory for a target, excluding Unity backup folders. Build outputs are ignored by Git.

See [architecture decisions](docs/tooling.md) and [contributor instructions](AGENTS.md) before changing gameplay.
