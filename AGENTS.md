# Working on Pirate Game

Read [README.md](README.md), the [first battle plan](docs/first-battle.md) and [architecture decisions](docs/tooling.md) before changing gameplay. Use the pinned Unity version in ProjectSettings/ProjectVersion.txt.

## Scope and decisions

- Preserve the co-op PvE focus. Prioritize aiming, firing, visible damage, crew coordination and getting loot home. Use original names, art, audio and worldbuilding.
- Work on one requested outcome per branch. Inspect the working tree first, preserve other people's edits and avoid incidental formatting, migrations or asset reimports.
- Make routine implementation decisions independently. Get maintainer agreement before changing the engine, network authority, save format, target platforms or core game loop, introducing paid services or adding major dependencies. An explicit request for that decision counts as agreement.
- For agreed architectural changes, record the date, decision, reason and trade-offs in docs/tooling.md. Keep pending proposals distinct from accepted choices.

## Implementation

- The dedicated server owns the simulation. All crew members are clients. Taking a station grants temporary permission to send inputs. Never transfer ship authority or change the deck coordinate system on a role swap.

- Keep simulation rules testable apart from rendering, audio and input. Give each gameplay result one authority. A cosmetic effect must never apply damage or grant loot.
- Keep tuning values together with units. Reuse existing systems. Avoid speculative frameworks and unrelated features.
- Track source assets and their provenance, including creator, license and redistribution terms. This repository is public. Keep secrets, private assets, caches and builds out of Git. Check LFS tracking before adding large binaries.
- Coordinate before editing shared scenes or binary art. Prefer small independent prefabs or scenes. Retain matching .meta files and stable GUIDs.

## Verification and review

- Run relevant documented tests. Cover rule changes with repeatable tests when a runner exists. For multiplayer changes, check a dedicated server and two clients, including the affected failure case.
- For visual changes, include a capture from the gameplay camera. For documentation, check links and consistency. Report what ran, what passed and what remains unverified.
- Review the diff and untracked files before handoff. Update setup instructions when commands change. Use a focused pull request for shared changes and flag decisions for human review. Never publish or merge without authorization.
