# Wind at sea

[Developer Options at the helm](wind-helm.png) · [Twenty visual references](wind-references.md)

The director chose one wind setting per voyage, the existing ocean at 50%, a much quieter surface in calm conditions and more breaking water in high winds. After comparing the low and raised views in grayscale we kept long folds and fine, uneven ripples even at zero. The palette stays tropical.

## Try it

Press **Shift+D** during play with the movement keys released. Drag **Developer Options** by its 28-point glossy title bar. A narrow shadow falls into the six points of extra space above **Scene**. Check the top highlight and the continuous two-pixel rim over sky and water, including when the damage row appears. The voyage keeps running. Reopening the panel with **Shift+D** restores the last pointer position relative to the panel for this session. **Esc**, the top-left close button or **Shift+D** returns control to the game and keeps the settings.

- **Scene** is available in singleplayer. **Game** returns from **Island View**, **Fleet Dock** or **Open Ocean** to the same ship. These three pause the voyage while you inspect the world. Close the panel to fly, then press **Shift+D** to reopen it. **F6** also enters and leaves Island View.
- **Entering or leaving a drill starts a fresh session and discards the current ship, crew and cargo.** Below the second divider, **Gunnery Range** sets out stationary targets, **Boarding Drill** puts two hires beside a brig, and **Duel** stages a cutlass bout. Selecting the current scene leaves it intact. Reset restores developer settings within the current scene.
- **Wind Power** and **Wind Direction** adjust the wind in solo play. Degrees run clockwise from the starting course. The arrow to the right of the slider shows where the wind blows relative to the bow.
- **Simulate Ship Damage** or **H** starts the first practice hit. Move the slider beneath the checkbox between 1 and 12, or press **H** to advance even with the panel closed. Hits 1–6 open six sections in order. Hits 7–12 widen those openings. The next **H** returns to 1. Reducing the count keeps combat hits and water already aboard.
- **Combat** includes Cannon Guide, Hitstop, Knockback, Directional Reactions and Block and Parry Sparks.
- **Sound** controls Flesh Hit, Blade Clash and Miss independently.
- **Performance** controls Input Buffer (0.15 s) and Show FPS. The handwritten counter samples frames over half a second. It stays at the upper left during play, below any damage or supplies display.
- The **reset arrow** at the top right restores all editable developer options. Cannon Guide and Show FPS turn off, and combat feedback, sound and the input buffer return to their enabled defaults. Wind returns to 50% and 090°. If **Simulate Ship Damage** was on, reset turns it off exactly like unchecking it. **Both restore the entire hull, clear combat damage and drain the hold.** With simulation already off, reset leaves the hull and water alone. Player settings, stores and sails stay as they were.

The director kept **H** for cycling hits and chose the same recovery for reset and unchecking the box. Thin dividers separate the groups. In co-op, wind, ship damage and knockback are dimmed and controlled by the server. The other controls and reset operate locally. The separate [server repair drill](red-jackal.md#crew-drill) still handles individual hits.

At the wheel, take the undamaged Jackal to full sail on its initial heading and allow time to accelerate. At full strength, 000° gives 10.35 m/s, 090° gives 9.00 m/s and 180° gives 7.20 m/s. A turn should change the drive continuously. Drop to half sail, anchor and change the wind again. The hull should stay on station.

## Change wind from code

```csharp
// On the active solo or dedicated server DeckSession.
bool accepted = deck.SetWind(1f, 180f);
```

Strength is clamped to 0–1. The bearing wraps. Invalid numbers, duels and multiplayer client writes are rejected. Read `WindStrength`, `WindBearing` and `WaterRoughness` on that session. The server shares all three through the crew snapshot. Use matching protocol 56 builds. A new voyage restores the defaults.

The director set the maximum modifiers at +15% with the wind and −20% against it. The signed projection onto the course sets the fraction of that modifier. It changes target speed, so existing acceleration, sail damage, flooding and anchor braking still apply. The patrol follows its lead to maintain spacing. We chose a starting crosswind to preserve the opening straight run, and a five-second transition from one sea extreme to the other. No weather cycle or regional model is assumed.

## Extending the panel

Define each setting once in [DeveloperOptions.ForVoyage](../Assets/Scripts/DeveloperOptions.cs) with its edit permission, live getter, setter and default. Bind one or more rows to that setting. A hidden row still participates in reset if its setting is editable. [DeveloperPanel](../Assets/Scripts/DeveloperPanel.cs) computes row placement, separators, scrolling and pointer targets together. Keep the same authority checks in the underlying setter.

## Checks

On Mac, use the [background menu checks](settings.md#background-checks-on-mac) for automated runs. They leave the desktop and pointer alone. The windowed checks below also capture the Developer Options overlay.

Run `-solo -sceneMenuTest` in a graphical player to exercise every Scene option, check voyage preservation and fresh starts, and save menu and destination captures in `Builds/`.

Run `-solo -windTest` for speed, anchoring, clamp, midpoint and wave-height checks. Add `-windStudy` for the two comparison angles, `-wakeStudy` for three sail settings and a turn, `-windFilm` for helm frames or `-windFrames` for three frame timing samples. The solo test also checks all 12 hits on nine hull sizes, repairs and unrelated combat damage. Add `-windHudTest` in a focused window for the shortcut, cursor restoration after each close method, sliders, cancelled clicks, reset with and without practice damage, hit cycle and recovery from flooding. The player saves the direction at 359°, the collapsed and expanded panel, the handwritten counter with and without hull damage, and the reset state under `Builds/`. In a short window, the check also scrolls to the Performance controls and saves `DeveloperScrolled.png`. For co-op, run `-windTest` on the server and two clients. Both clients should reject local wind and damage changes and observe high wind, calm and the reset.

The Mac panel was checked at 1280 × 720 and 900 × 540. Both views kept the labels and controls aligned at the same gap. In solo, clearing the checkbox during a sinking returned the view to a dry deck. On a local drill server two clients contested a patch, then repeated the drill with the first sailor disconnecting. The second finished the repair and bailed the hold dry.

The Mac player passed the solo drive, anchor, HUD and sea checks. Measured root mean square water heights at 0%, 50% and 100% were 0.102, 1.097 and 1.633 m across 400 samples per setting. The dedicated server and two local clients passed live wind changes, reset and rejection of client writes. A separate two-client run passed the helm handoff after a disconnect.

In the combined wind and hull preview on an M4 Pro, the camera rendered at 3456 × 2168 with render scale 1.00. The eight-second samples at 0%, 50% and 100% averaged 101.6, 73.4 and 100.2 fps. The player reported no focus during these samples. The slowest setting had a 95th percentile frame time of 26.45 ms. Retest in the foreground before claiming a sustained frame rate.

The future voyage system will control the weather. No automatic changes, saved settings or placeholder assets were added. The local timing and picture checks target the Mac. Windows visuals and longer voyages still need a playtest.
