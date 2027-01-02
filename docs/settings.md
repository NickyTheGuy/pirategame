# Settings and Developer Options

**Settings is for players.** Developer controls live in **Developer Options** (**Shift+D**). Playable test scenes go in that panel’s **Scene** menu. The panel brings together test controls that used to live in player preferences or behind keyboard shortcuts.

## Does this need a setting?

**Agents should generally add a setting only when a human asks for one.** Start with a sensible default. Most features need no control. If the team needs to vary a value during testing, use Developer Options. Only add a player preference when players have a reason to choose for themselves.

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

Match the two-column layout. Within each section, line up the heading with the checkbox column and indent **every field label** by the same amount, including slider labels. Reuse the hand-drawn sliders with individual diamond thumbs. On hover or drag, the label fades into its value in place and returns when the interaction ends.

| Section | Controls |
| --- | --- |
| General | Look sensitivity, Aim sensitivity, Invert Y, Field of view |
| Sound | Master, World, Crew |
| Graphics | Fullscreen, Render scale, VSync, Frame limit |
| Effects | Camera kick, Blade trails, Blood and cuts |

**Master** affects all sound. **Crew** covers voices and vocal reactions only. **World** covers everything else, including footsteps and weapons. **VSync** disables the frame limit while active.

Use [MenuSheet](../Assets/Scripts/MenuSheet.cs) for the shared page and [PlayerOptions](../Assets/Scripts/PlayerOptions.cs) for local preferences. Check both entry points and relaunch to verify the saved choice.

## Developer Options

During play, release the movement keys and press **Shift+D** to open the [floating inspector](developer-options.png). The voyage keeps running so you can see the effect of an adjustment immediately. Drag the title bar to move the panel. Press **Shift+D** again or **Esc** to return control to the game.

| Group | Controls |
| --- | --- |
| Wind | Wind Power, Wind Direction |
| Damage | Simulate Ship Damage and a 1–12 hit slider while active |
| Combat | Cannon Guide, Hitstop, Knockback, Directional Reactions, Block and Parry Sparks |
| Sound | Flesh Hit, Blade Clash, Miss |
| Performance | Input Buffer (0.15 s), Show FPS |

For example, a player adjusts **World** to make the environment quieter. A developer switches off **Blade Clash** to isolate one sound during a combat test.

Register each approved option once in [DeveloperOptions.ForVoyage](../Assets/Scripts/DeveloperOptions.cs). Bind it to the live value, its edit permissions and its reset default. In co-op, the server controls wind, damage and knockback.

**Reset** restores all editable developer settings, including hidden ones. It leaves player preferences and the selected scene alone. If simulated damage is active, Reset also repairs the entire hull and drains the hold, just like turning that option off. With simulation off, Reset preserves combat damage and water. See [panel checks and defaults](wind-and-sea.md).

### Form layout

Match the [existing panel](developer-options.png). Add rows in [DeveloperOptions](../Assets/Scripts/DeveloperOptions.cs) and reuse the layout in [DeveloperPanel](../Assets/Scripts/DeveloperPanel.cs) and [DeveloperPopup](../Assets/Scripts/DeveloperPopup.cs).

- **Center the form as a unit.** The gap from the left panel edge to the leftmost label must equal the gap from the rightmost control to the right panel edge. Right-align the field and group labels, line up the controls on one left edge and right-align the values. Keep each control vertically centered with its text.
- **Group by purpose.** Put related controls together and use a thin separator between sections, including Combat and Sound. Put the group label on the first row and align subsequent checkboxes underneath. Skip standalone section headings.
- **Keep labels and values short.** End field and group labels with a colon, as in **Wind Power:** or **Combat:**. Use concise checkbox names such as **Hitstop**. Show only the precision and units needed to compare values, such as **50%**, **090°** or **3/12**. Dim unavailable controls without adding an explanation to the label.
- **Use desktop-class controls.** Choose checkboxes with clickable labels for on/off choices, sliders for ranges and pop-up menus for lists of choices. **Never use switches.**

Check the layout in a small window with the longest labels and values visible. Toggle **Simulate Ship Damage** to check that the extra row preserves alignment and separator spacing.

### Developer keyboard shortcuts

Make each developer setting or scene discoverable through **Shift+D** even when it has a shortcut or launch flag. Route both paths through the same underlying action so the panel always shows the current state. For example, in solo play **H** advances the same practice hit count as the damage slider. Check the binding for conflicts, try both paths and update this guide in the same change.

## Scene menu

Use the [Scene menu](scene-menu.png) at the top of Developer Options as the shared picker for every playable test scene, inspection view or drill in singleplayer. Add each destination to **Shift+D → Scene** so testers can find it without a dedicated navigation screen or memorized shortcut. Search and submenus are planned for later.

| Menu position | Destinations | What happens |
| --- | --- | --- |
| First item | Game | Return to ordinary play. |
| Between the dividers | Island View, Fleet Dock, Open Ocean | Pause the voyage. Returning to Game restores the same ship, crew and cargo. |
| Below the final divider | Gunnery Range, Boarding Drill, Duel, [Combat Moves](combat-moves.md) | **Changing into or out of a drill starts a fresh session and discards the current voyage.** |

In solo **Island View**, press **F5** to land or resume flight. Use WASD and the mouse, Shift to run, Ctrl to crouch and Space to jump. F7 and F8 cycle islands, F9 toggles help, F10 inspects a tree and F3 shows timing. F6 restores the previous game view. The [island walk guide](../Art/IslandFlora/README.md) covers the fullscreen Windows launcher and reproducible checks.

Add the entry in [DeveloperOptions](../Assets/Scripts/DeveloperOptions.cs) and handle entering and leaving it in [DeveloperScenes](../Assets/Scripts/DeveloperScenes.cs). Mark the selected item with a checkmark and right-align any active shortcut beside its current destination. For example, **F6** opens Island View from Game and returns to Game from a camera view.

Before handoff, open the scene through the menu and return to Game. Check which state survived. Update this list whenever controls or scenes change.

## Background checks on Mac

After building the current player with `Tools/Mac.command build`, run `python3 -B Tools/MenuTests.py`. The runner uses the signed app in `~/ChatGPT/Pirate Game/`. It runs up to three muted players in parallel with separate output folders and test preferences. Each Settings check relaunches its own player to verify and clear the saved values.

The runner captures Settings, pause and gameplay offscreen at 1280 × 720 and 900 × 540. It exercises Developer Options with virtual input, checks the title button positions, visits every scene and verifies audio routing. Unity omits the Developer Options overlay from offscreen images. Checking its final appearance and the physical pointer requires a window.
