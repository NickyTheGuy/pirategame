# Pirate Game

Start aboard the T1 *Red Jackal* solo or with friends. Fire broadsides, [bring down masts](docs/mast-damage.md), patch leaks and switch to a larger ship to board enemies.

**Building from source?** Clone with Git LFS enabled and activate Unity **6000.7.1f1 (Unity 6.7 LTS)** in Unity Hub. Run commands from the project folder.

## Windows Setup

1. To build or update, close Unity and run `.\Tools\Build.ps1 Client` in PowerShell.
2. Open `Builds\Client\PirateGame.exe` to play.

## Mac Setup

Double-click `Tools/Mac.command` in Finder to build and play. Building requires Apple silicon, Apple’s Command Line Tools and Unity’s Mac Build Support.

After updates, run `./Tools/Mac.command build` in Terminal and reopen `Builds/Mac/Pirate Game.app`.

## Multiplayer Setup

Use matching builds on a trusted local network. Replace `192.168.1.42` with the host’s local IPv4 address. Keep UDP port `7777` off the public internet.

One person starts the server. Everyone joins, including the host from a second terminal window. Use matching voyage protocol 62 builds.

| Action | Command |
| --- | --- |
| Host on Windows | `.\Builds\Client\PirateGame.exe -batchmode -nographics -server -bind 192.168.1.42` |
| Host on Mac | `"Builds/Mac/Pirate Game.app/Contents/MacOS/Pirate Game" -batchmode -nographics -server -bind 192.168.1.42` |
| Join on Windows | `.\Builds\Client\PirateGame.exe -connect 192.168.1.42` |
| Join on Mac | `open -n "Builds/Mac/Pirate Game.app" --args -connect 192.168.1.42` |

Each player starts with their own T1 in the same ocean. In **B → Friends**, share your six-digit code. One player sends a friend request and the other accepts. The captain can then invite that friend to join their crew. Choose **Return to my ship** to sail separately again. Human players use no hired berths. See [shared voyages](docs/shared-voyages.md) for profile storage and test commands.

## Gameplay

Choose **Single Player**. Look left for practice targets or sail ahead to meet the patrol and [merchant ships](docs/merchant-voyages.md).

- Move with **WASD**. Press **E** to take or leave a station.
- At the wheel, adjust sail with **W/S** and steer with **A/D**.
- Press **Shift+D** for [Developer Options](docs/wind-and-sea.md). Adjust wind or cycle practice damage with **H** in solo play. In co-op the panel shows the server’s wind.
- Aim cannons with the mouse and left-click to fire.
- Watch the top-right [pieces of eight](docs/pieces-of-eight.md) total or press **I** on foot. Sinking and winning a boarding pay the same prize. Only boarding opens the hold for looting.
- Choose a hull in **B → Ships**. [Boarding](docs/boarding.md) unlocks at T2. Shoot down all sails on a target no more than one tier above yours. Hire at least three crew on the Black Kite and press **G** at a glowing rack alongside a target.
- Below deck, hold **E** to patch a leak or **Q** to bail.
- Press **Esc** → **Keys** for more controls.
