# Working on Pirate Game

Read [README.md](README.md), the [first battle plan](docs/first-battle.md) and [architecture decisions](docs/tooling.md) before changing gameplay. Use the pinned Unity version in ProjectSettings/ProjectVersion.txt.

## Scope and decisions

- For team feature work, read [crew assignments](docs/crew.md), the assigned role brief and [file ownership and handoffs](docs/handoffs.md). Confirm the assignment from the user's request. If unclear and it affects ownership, ask which role they are directing before editing shared files.
- Let the human direct the feel. Handle Git, Unity setup, builds and diagnostics for them where authorized. Explain the controls and how to try the result. Distinguish local preview behavior from shared gameplay. Leave a short plain-language handoff with what changed, how to test and any unresolved dependencies.
- Start a fresh task branch from current main after checking local work. Collaborators submit their own branches for review. Only the project lead integrates into main. A role brief is not permission to publish.

- Preserve the co-op PvE focus. Prioritize aiming, firing, visible damage, crew coordination and getting loot home. Use original names, art, audio and worldbuilding.
- Work on one requested outcome per branch. Inspect the working tree first, preserve other people's edits and avoid incidental formatting, migrations or asset reimports.
- Make routine implementation decisions independently. Get maintainer agreement before changing the engine, network authority, save format, target platforms or core game loop, introducing paid services or adding major dependencies. An explicit request for that decision counts as agreement.
- For agreed architectural changes, record the date, decision, reason and trade-offs in docs/tooling.md. Keep pending proposals distinct from accepted choices.

## UI commandment — show it

- Communicate with the world, animation, sound, camera, and clear symbols. If a hint seems necessary, improve the presentation first. Keep the play view quiet.
- Never add routine key prompts, tooltips, tutorial banners, or text that repeats visible feedback (aim angles, reload timers, hits, splashes). Keep controls in Settings. Use **E** consistently for interaction. On foot, left click can also interact. The centre dot becomes a hand only over a usable target. A single **E** beside the hand is a symbol and is welcome. Keep instructional sentences out of the reticle.
- Keep menu labels concise. Reserve explanatory text for essential errors or decisions. Put diagnostics in logs or opt-in developer tools. Review gameplay captures for clutter before handoff.

## Implementation

- The dedicated server owns the multiplayer simulation. All crew members are clients. Offline singleplayer runs the same rules locally. Taking a station grants temporary permission to send inputs. Never transfer ship authority or change the deck coordinate system on a role swap.

- Keep simulation rules testable apart from rendering, audio and input. Give each gameplay result one authority. A cosmetic effect must never apply damage or grant loot.
- Keep tuning values together with units. Reuse existing systems. Avoid speculative frameworks and unrelated features.
- Track source assets and their provenance, including creator, license and redistribution terms. This repository is public. Keep secrets, private assets, caches and builds out of Git. Check LFS tracking before adding large binaries.
- Coordinate before editing shared scenes or binary art. Prefer small independent prefabs or scenes. Retain matching .meta files and stable GUIDs.

## Verification and review

- Run relevant documented tests. Cover rule changes with repeatable tests when a runner exists. For multiplayer changes, check a dedicated server and two clients, including the affected failure case.
- For visual changes, include a capture from the gameplay camera. For documentation, check links and consistency. Report what ran, what passed and what remains unverified.
- Review the diff and untracked files before handoff. Update setup instructions when commands change. Use a focused pull request for shared changes and flag decisions for human review. Never publish or merge without authorization.
