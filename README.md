# Pirate Game

A co-op PvE game about keeping a ship afloat long enough to bring the loot home. Steer into range, fire cannons, patch holes and sing together on the voyage back.

**Current build** — A dedicated server and a connection status screen. Every crew member joins as a client. The first gameplay milestone is [walking on a moving deck](docs/first-battle.md).

## Windows setup

1. Install Git LFS and run `git lfs install` before cloning. For an existing checkout run `git lfs pull` too.
2. In Unity Hub install **6000.6.7f1** with **Windows Dedicated Server Build Support**. Add the repository root as a project. Unity restores the pinned packages on first import.
3. Close the Unity editor before batch builds. From PowerShell in the repository root run the following commands.

```powershell
./Tools/Build.ps1
./Tools/Smoke.ps1
```

The first command builds both Windows executables. For a custom install, supply `-Editor` with the full path to Unity.exe. The smoke test starts a local server on UDP 17777, connects two clients, terminates one and connects a replacement. It stops its processes on exit. Find build and test logs under `Builds/`.

## Join a local voyage

Run the server and two clients in separate terminals. Leave the server running.

```powershell
./Builds/Server/PirateServer.exe -batchmode -nographics -logFile Builds/voyage.log
./Builds/Client/PirateGame.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew1.log
./Builds/Client/PirateGame.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile Builds/crew2.log
```

Each window should show a different crew ID. You can also open `Assets/Scenes/Bootstrap.unity` and press Play to join as a client. Restart Play or relaunch a client to reconnect.

By default both sides use `127.0.0.1` on UDP port `7777`. On a trusted LAN use `-bind <server-ipv4>` on the server and `-connect <server-ipv4>` on clients. Pass `-port <number>` to all processes to change ports. This prototype has no authentication. Keep it off the public internet.

## Build targets

Use **Pirate Game → Build** in the editor or pass `Client`, `Server` or `LinuxServer` to `./Tools/Build.ps1`. Linux requires the Linux Dedicated Server Build Support module. Copy the entire output directory for a target, excluding Unity backup folders. Build outputs are ignored by Git.

See [architecture decisions](docs/tooling.md) and [contributor instructions](AGENTS.md) before changing gameplay.
