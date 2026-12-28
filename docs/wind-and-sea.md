# Wind at sea

[Developer Options at the helm](wind-helm.png) · [Twenty visual references](wind-references.md)

The director chose one wind setting per voyage, the existing ocean at 50%, a much quieter surface in calm conditions and more breaking water in high winds. After comparing the low and raised views in grayscale we kept long folds and fine, uneven ripples even at zero. The palette stays tropical.

## Try it

Press **Shift+D** during play with the movement keys released. Drag **Developer Options** by its title. The voyage keeps running. **Esc**, the top-left close button or **Shift+D** returns control to the game and keeps the settings.

- **Water** — In Singleplayer, set **Wind Power** and **Blows To**. Degrees run clockwise from the starting course. The small arrow beside the label shows where the wind blows relative to the bow. The circular arrow at the top right restores 50% and 090° without changing the ship.
- **Ships** — Check **Simulate Damage** or press **H** for the first hit. Move **Damage** between 1 and 12, or press **H** to advance even with the panel closed. Hits 1–6 open six sections in order. Hits 7–12 widen those openings. The next **H** returns to 1. Reducing the count keeps combat hits and water already aboard.
- **Uncheck Simulate Damage** to restore the current hull completely and drain the hold. This also clears combat damage to the hull. It leaves wind, stores and sails alone.

The director kept **H** for cycling hits and made the checkbox the only off switch. The panel is read-only in co-op. The separate [server repair drill](red-jackal.md#crew-drill) still handles individual hits.

At the wheel, take the undamaged Jackal to full sail on its initial heading and allow time to accelerate. At full strength, 000° gives 10.35 m/s, 090° gives 9.00 m/s and 180° gives 7.20 m/s. A turn should change the drive continuously. Drop to half sail, anchor and change the wind again. The hull should stay on station.

## Change wind from code

```csharp
// On the active solo or dedicated server DeckSession.
bool accepted = deck.SetWind(1f, 180f);
```

Strength is clamped to 0–1. The bearing wraps. Invalid numbers, duels and multiplayer client writes are rejected. Read `WindStrength`, `WindBearing` and `WaterRoughness` on that session. The server shares all three through the crew snapshot. Use matching protocol 47 builds. A new voyage restores the defaults.

The director set the maximum modifiers at +15% with the wind and −20% against it. The signed projection onto the course sets the fraction of that modifier. It changes target speed, so existing acceleration, sail damage, flooding and anchor braking still apply. The patrol follows its lead to maintain spacing. We chose a starting crosswind to preserve the opening straight run, and a five-second transition from one sea extreme to the other. No weather cycle or regional model is assumed.

## Checks

Run `-solo -windTest` for speed, anchoring, clamp, midpoint and wave-height checks. Add `-windStudy` for the two comparison angles, `-wakeStudy` for three sail settings and a turn, `-windFilm` for helm frames or `-windFrames` for three frame timing samples. The solo test also checks all 12 hits on nine hull sizes, repairs and unrelated combat damage. Add `-windHudTest` in a focused window for the shortcut, slider, wind reset, hit cycle and recovery from flooding. The player writes `DeveloperOff.png` and `DeveloperPanel.png` under `Builds/`. For co-op, run `-windTest` on the server and two clients. Both clients should reject local changes and observe high wind, calm and the reset.

The Mac panel was checked at 1280 × 720 and 900 × 540. Both views kept the labels and controls aligned at the same gap. In solo, clearing the checkbox during a sinking returned the view to a dry deck. On a local drill server two clients contested a patch, then repeated the drill with the first sailor disconnecting. The second finished the repair and bailed the hold dry.

The Mac player passed the solo drive, anchor, HUD and sea checks. Measured root mean square water heights at 0%, 50% and 100% were 0.102, 1.097 and 1.633 m across 400 samples per setting. The dedicated server and two local clients passed live wind changes, reset and rejection of client writes. A separate two-client run passed the helm handoff after a disconnect.

In the combined wind and hull preview on an M4 Pro, the camera rendered at 3456 × 2168 with render scale 1.00. The eight-second samples at 0%, 50% and 100% averaged 101.6, 73.4 and 100.2 fps. The player reported no focus during these samples. The slowest setting had a 95th percentile frame time of 26.45 ms. Retest in the foreground before claiming a sustained frame rate.

The future voyage system will control the weather. No automatic changes, saved settings or placeholder assets were added. The local timing and picture checks target the Mac. Windows visuals and longer voyages still need a playtest.
