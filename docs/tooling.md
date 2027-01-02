# Architecture and tooling

## Accepted 2026-12-20 — Dedicated server

In multiplayer every player connects as a client. The dedicated server simulates the ship's position, rotation and momentum, crew positions relative to the deck, station occupancy, projectiles, damage, repairs and loot. The voyage can continue when any individual player leaves. This requires running a separate server process and budgeting for hosting.

The server grants one nearby player the helm at a time. It validates steering inputs against the current occupant and their current turn at the wheel. Release or disconnect ends that permission. Discard delayed inputs from earlier turns, even if the same player returns. The ship keeps moving and everyone stays in the same deck coordinate system throughout.

## Accepted 2026-12-20 — Unity

Unity and C# give the team reviewable scripts, URP for stylized rendering, and standalone client and dedicated server builds from one project. The initial Windows prototype used 6000.6.7f1.

Netcode for GameObjects and Unity Transport handle connections. Use separate processes for multiplayer checks. Git LFS tracks large binary source formats. Keep scene, prefab and configuration files reviewable.

## Accepted 2026-12-20 — Unity 6.7 LTS

Standardize development and Windows builds on 6000.7.1f1. Sharing one LTS patch reduces accidental asset conversions and differences between collaborators' builds. The cost is a one-time editor and server module installation, asset reimport and rebuild. Keep [ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt) authoritative. Test future upgrades separately with the graphical client and the dedicated server smoke test.

The editor migration moved Netcode for GameObjects from 2.14.0 to 3.2.1 and Unity Transport from 2.6.0 to 6.7.0. Rebuild the server and clients together. The Windows build script checks the installed editor version, including custom paths. The pull request check compares the project version with the [setup instructions](../README.md).

## Accepted 2026-12-20 — Offline singleplayer

Solo play runs the same deck simulation locally without starting a server or opening a port. It has no remote crew. Multiplayer still runs on a dedicated server. Keep future gameplay rules reusable in both modes and test both paths. Use the multiplayer test for networking changes even if the solo test passes.

## Shared voyages and local profiles

Voyage messages separate small-arm launch and impact reports. Each reliable timber update includes critical severity and the number of seated repair planks. The server also sends ship and station snapshots, boarding morale, contacts and crew changes. The dedicated server owns all ships in one ocean. It routes inputs to a player's current ship and advances the common patrol once per tick. Human crew membership is independent of the hired watch. The director chose [server-local profiles and invitations](shared-voyages.md) for LAN play. Social connections and silver persist between voyages.

## Accepted 2027-01-01 — Shared sea chest

Use voyage protocol 59 on the server and every client. Each ship has 18 armory slots and 106 [general storage slots](red-jackal.md#inventory), or 114 with a cargo hold. The larger armory fits all weapon grades, tools and pistol slings. Two pages keep the general slots readable. Turning a page changes only the local view. Transfers still use the server’s slot numbers and chest revision.

The hammer brings the catalog to 96 entries. General keeps ten spare slots. Protocol 57 combines the new slot numbers, equipped tools and private silver balance. Rebuild the server and clients together so a transfer always addresses the same slot. The separate duel drill keeps its existing revision.

## Accepted 2027-01-01 — Character silver

The director chose one [prize](pieces-of-eight.md) split among the winning crew and a lasting balance for each character. Solo stores a whole number in local PlayerPrefs under `PirateGame.Solo.PiecesOfEight`. Each server adds an integer `silver` to the existing player record. Older records start at zero. A single profile write saves all shares together. Packs and ships still reset. Solo and different servers cannot transfer balances.

Use matching voyage protocol 59 clients and server. A private pack update now includes four bytes for that character’s balance. The server chooses the recipient crew and amount. This keeps the existing trusted LAN identity model and avoids a central account service. Losing the profile or its local identifier can lose access to the balance.

## Planned experiments

- Test client prediction and reconciliation against server state. Run an internet playtest before wider distribution.
- Prototype walking in deck coordinates. Start with simple steering and a stable collision deck. Add visual swell separately and check feet, camera and muzzle alignment. Networking packages alone won't settle motion under latency.

## Build and test tools

For a separate Windows server executable, add **Windows Dedicated Server Build Support** to the pinned editor in Unity Hub. Close the editor and run `./Tools/Build.ps1` in PowerShell to build both the game and server. Use `-Editor` with the full path to `Unity.exe` for a custom installation. The `LinuxServer` target requires Linux Dedicated Server Build Support.

Run `./Tools/Smoke.ps1` after building both Windows targets. It checks solo play, connection retries, movement, jumping and a replacement player on a local server. Use `./Tools/FrameTest.ps1` for the [frame pacing checks](red-jackal.md#flooding-and-frame-pacing).

## App artwork

The director supplied the [Icon Composer package](../Assets/Mac%20Icon.icon) and [ICNS](../Tools/PlayerIcon.icns) based on the Blender render of the [Red Jackal deck rose](../Assets/Shipwright/Editor/ShipInlays.cs). With Xcode 26 or later selected, the Unity Mac build runs `actool` to compile the layered icon before signing. No Xcode project is needed. Older systems and builds with only the command line tools use the ICNS. Windows builds use the director’s separate [transparent compass PNG](../Assets/Windows%20Icon.png), supplied as `Frame.png` at 962 × 962 pixels.

## Art test

Build one chunky cannon and a section of painted deck in Blender. Use broad shapes, exaggerated bevels, painted edge wear and a few bold shadow tones. Try selective outlines on interactable objects. Compare screenshots with effects enabled and disabled in daylight and smoke. A gunner should still see the enemy silhouette and impact.

Evaluate Humanoit with one rigged export through Blender. Check scale, skeleton, hand placement at the wheel and animation import before building a wardrobe. Verify rights for each asset before committing it.

## When to reconsider

If the [moving deck test](first-battle.md) fails under latency, isolate whether the issue is local collision, station transitions or network corrections. If custom movement prediction dominates the work, repeat that test in Unreal using Character Movement and a replicated ship before committing to production assets.

If joining by browser link becomes essential, evaluate Three.js with TypeScript, physics and an authoritative server using the same test. A browser rendering demo alone cannot validate crew movement.

## Local animation builds

See the [Voyage animation playtest](voyage-animation.md) for the two external Windows bundles, build checks and rig ownership.
