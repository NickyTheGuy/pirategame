# Pirate Game

Sail the *Red Jackal* solo or with friends. Fire broadsides, board enemy ships and patch the leaks before your loot goes down with you.

**Building from source?** Clone with Git LFS enabled and activate Unity **6000.7.1f1 (Unity 6.7 LTS)** in Unity Hub. Run commands from the project folder.

## Windows Setup

1. To build or update, close Unity and run `.\Tools\Build.ps1 Client` in PowerShell.
2. Open `Builds\Client\PirateGame.exe` to play.

## Mac Setup

Double-click `Tools/Mac.command` in Finder to build and play. Building requires Apple silicon, Apple’s Command Line Tools and Unity’s Mac Build Support.

After updates, run `./Tools/Mac.command build` in Terminal and reopen `Builds/Mac/Pirate Game.app`.

## Multiplayer Setup

Use matching builds on a trusted local network. Replace `192.168.1.42` with the host’s local IPv4 address. Keep UDP port `7777` off the public internet.

One person starts the server. Everyone joins. The host can join from a second terminal window.

| Action | Command |
| --- | --- |
| Host on Windows | `.\Builds\Client\PirateGame.exe -batchmode -nographics -server -bind 192.168.1.42` |
| Host on Mac | `"Builds/Mac/Pirate Game.app/Contents/MacOS/Pirate Game" -batchmode -nographics -server -bind 192.168.1.42` |
| Join on Windows | `.\Builds\Client\PirateGame.exe -connect 192.168.1.42` |
| Join on Mac | `open -n "Builds/Mac/Pirate Game.app" --args -connect 192.168.1.42` |

## Gameplay

Choose **Single Player**. Look left for practice targets or sail straight ahead to meet the patrol.

- Move with **WASD**. Press **E** to take or leave a station.
- At the wheel, adjust sail with **W/S** and steer with **A/D**.
- Press **Shift+D** for [Developer Options](docs/wind-and-sea.md). Adjust wind or cycle practice damage with **H** in solo play. In co-op the panel shows the server’s wind.
- Aim cannons with the mouse and left-click to fire.
- Below deck, hold **E** to patch a leak or **Q** to bail.
- Press **Esc** → **Keys** for more controls.
