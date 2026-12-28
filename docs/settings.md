# Settings and Developer Options

**Settings is for players.** Developer controls live in **Developer Options** (**Shift+D**). Playable test scenes go in that panel’s **Scene** menu.

## Does this need a setting?

**Agents should generally add a setting only when a human asks for one.** A request for a feature does not imply a request for a switch to turn it off. Start with a sensible default.

Before adding a control, identify who would change it and what they would do differently.

| Reason to change it | Where it belongs |
| --- | --- |
| A player wants a lasting preference for how the game looks, sounds or responds. | **Settings** |
| A developer needs to vary a condition, compare behavior or inspect a result during play. | **Developer Options** |
| A tester needs to enter a particular view, setup or drill. | **Developer Options → Scene** |
| The value is an implementation detail, nobody expects to vary it, or there is no clear test for it. | Keep the value in the code or asset that owns it. |

Space in Developer Options is limited. Keep a one-off measurement in its test. If a feature’s purpose is uncertain, resolve that design question with the human before adding a toggle. A checkbox makes the player or tester responsible for a decision the team still needs to make.

**If a request conflicts with these guidelines, raise the conflict before implementing the control.** Explain the trade-off, recommend a simpler option and ask the person directing the feature to decide. For example, if someone asks for a permanent slider for the ink’s settling time, ask what they want to compare. For a single visual adjustment, recommend tuning the shared animation directly. For repeated comparisons during play, propose a developer control.

## Settings

The title screen and pause menu open the same [handwritten page](player-settings.png). Preferences are saved on this computer. **Keys** is a separate shortcut reference on the pause menu.

| Section | Controls |
| --- | --- |
| General | Look sensitivity, Aim sensitivity, Invert Y, Field of view |
| Sound | Master, World, Crew |
| Graphics | Fullscreen, Render scale, VSync, Frame limit |
| Effects | Camera kick, Blade trails, Blood and cuts |

**Master** affects all sound. **Crew** covers voices and vocal reactions only. **World** covers everything else, including footsteps and weapons. **VSync** disables the frame limit while active.

Use [MenuSheet](../Assets/Scripts/MenuSheet.cs) for the shared page and [PlayerOptions](../Assets/Scripts/PlayerOptions.cs) for local preferences. Check both entry points and relaunch to verify the saved choice.

## Developer Options

Press **Shift+D** during play to open the [panel](developer-options.png). It contains the [Scene menu](scene-menu.png) and these controls.

| Group | Controls |
| --- | --- |
| Wind | Wind Power, Wind Direction |
| Damage | Simulate Ship Damage and a 1–12 hit slider while active |
| Combat | Cannon Guide, Hitstop, Knockback, Directional Reactions, Block and Parry Sparks |
| Sound | Flesh Hit, Blade Clash, Miss |
| Performance | Input Buffer (0.15 s), Show FPS |

For example, a player adjusts **World** to make the environment quieter. A developer switches off **Blade Clash** to isolate one sound during a combat test.

Register each approved option once in [DeveloperOptions.ForVoyage](../Assets/Scripts/DeveloperOptions.cs). Bind it to the live value, its edit permissions and its reset default. Keep shortcuts and launch flags as additional ways to reach the same behavior. In co-op, the server controls wind, damage and knockback.

**Reset** restores all editable developer settings, including hidden ones. It leaves player preferences and the selected scene alone. If simulated damage is active, Reset also repairs the entire hull and drains the hold, just like turning that option off. With simulation off, Reset preserves combat damage and water. See [panel checks and defaults](wind-and-sea.md).

## Scene menu

Every new playable test scene, inspection view or drill must be accessible through **Shift+D → Scene** in singleplayer. A launch flag alone is easy for other testers to miss.

| Menu position | Destinations | What happens |
| --- | --- | --- |
| First item | Game | Return to ordinary play. |
| Between the dividers | Island View, Fleet Dock, Open Ocean | Pause the voyage. Returning to Game restores the same ship, crew and cargo. |
| Below the final divider | Gunnery Range, Boarding Drill, Duel | **Changing into or out of a drill starts a fresh session and discards the current voyage.** |

Add the entry in [DeveloperOptions](../Assets/Scripts/DeveloperOptions.cs) and handle entering and leaving it in [DeveloperScenes](../Assets/Scripts/DeveloperScenes.cs). Show an existing shortcut beside its current destination. For example, **F6** opens Island View from Game and returns to Game from a camera view.

Before handoff, open the scene through the menu and return to Game. Check which state survived. Update this list whenever controls or scenes change.

## Background checks on Mac

After building the current player with `Tools/Mac.command build`, run `python3 -B Tools/MenuTests.py`. The runner uses the signed app in `~/ChatGPT/Pirate Game/`. It runs up to three muted players in parallel with separate output folders and test preferences. Each Settings check relaunches its own player to verify and clear the saved values.

The runner captures Settings, pause and gameplay offscreen at 1280 × 720 and 900 × 540. It exercises Developer Options with virtual input, checks the title button positions, visits every scene and verifies audio routing. Unity omits the Developer Options overlay from offscreen images. Checking its final appearance and the physical pointer requires a window.
