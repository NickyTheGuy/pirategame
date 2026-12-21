# Implementation notes for the team's agents

Read the [crew guide](crew.md) and the assigned brief. The [Red Jackal](red-jackal.md) now includes four working cannons, refits and damage control. Build on these systems. The original preview prompts in the role briefs are historical.

Start follow-up work from updated `main`. Before merging, verify the pull request's **base** is `main`. Merging into a feature branch after its original pull request landed leaves the new work off `main`.

## File ownership

| Assignment | Write here | Shared boundary |
| --- | --- | --- |
| Captain and integration | `Assets/Helm/`, existing `Assets/Scripts/`, shared scenes and tools | Owns deck coordinates, station occupancy, camera, network messages, server tick and integration |
| Gunner | `Assets/Gunnery/` and `Assets/Gunnery.meta` | Owns gun views, aim limits, reload, projectile flight, splash and impact feedback |
| Shipwright | `Assets/Shipwright/` and `Assets/Shipwright.meta` | Owns damage, breach and repair behavior, water level, cosmetic hull and sail variants |

Keep feature scripts, art, prefabs and tests under their feature root. Use separate C# namespaces. Let Unity generate meta files. Separate top-level roots avoid two agents generating different IDs for a new shared parent folder. Coordinate changes to another owner's files first. Leave packages, project settings, shared art, shared input actions, the bootstrap scene and build scripts alone for collaborator previews. Tell the lead if any are needed. Do not discard other work to clean up a diff.

## Original preview plan (superseded)

The existing boat is built at runtime by `DeckView`. There is no editable boat prefab. Read `DeckLayout` for dimensions. In deck-local metres the mast is the origin, +Z points to the bow and +X to starboard. Leave the stern center clear for the helm. Suggested starting points are X +2, Z +2 for the gun and X -2.7, Z -2 for the damaged panel.

- Gunner implements `-gunnerPreview`. Shipwright implements `-repairPreview`. Put a small, opt-in launcher in your own folder. A runtime initializer after scene load can check the exact command-line switch and wait for the player to enter a voyage. Skip the dedicated server, headless tests and normal launches. Keep both previews off by default.
- For quick solo feedback, launch the client with `-solo` and the preview flag. Wait for `DeckSession.Playing` before enabling interaction and suspend it while `DeckSession.InMenu` is true. For multiplayer checks, start the dedicated server and use `-connect 127.0.0.1` instead of `-solo`. Prototype only the feature's feedback with disposable local state and a mock target or breach. For example, use E near the prop, arrow keys for preview aim and left click for fire. Preserve the existing mouse look and movement. Release when out of range. Don't add a second camera controller or change the server's gameplay state. Tell the player which parts are simulated.
- Build using the [README](../README.md). Launch **one** graphical client with the assigned switch appended to its normal command. Run the standard smoke test without preview flags, then check the brief manually. The smoke test covers movement and connections only. It cannot verify a cannon shot or a repair.
- Send the lead a short note with the branch, launch switch, controls, expected outcome, evidence, assumptions and smallest shared change needed. Keep missing integration visible in the draft. Avoid implementing a permanent second version of a shared system.

## Connecting the features

1. **Captain** supplies the ship transform, station locations and one input path. The server validates distance and occupancy, rejects stale input and releases control on exit or disconnect. One player can use one station at a time. A helm or gun takes exclusive input. On foot, existing controls resume.
2. **Gunner** receives validated aim and fire requests. The server checks reload, creates one projectile and resolves one impact. Report a shot ID, affected ship, hit point in that ship's local coordinates and impact strength. A miss makes a splash. AI sends its firing decisions through the same rules.
3. **Shipwright** maps a confirmed hit to a hull section. Apply each impact once. The server validates repair range and progress. Two clients finishing the same patch must produce one repair. Share breach state and water level with all clients, including late arrivals.
4. **Lead** replaces preview triggers with the integrated paths, then removes obsolete preview code in coordination with each owner. Test with a dedicated server and two clients. Swap stations, disconnect during use, fire once, patch once and compare both views. Re-run the [moving deck test](first-battle.md) before promoting the combined build.

If two agents need the same file, the lead makes the common edit once. Others describe the behavior they need and keep working in their own folders. If a branch falls behind, fetch current main and inspect the overlap before merging. Never force-push over a teammate's work.
