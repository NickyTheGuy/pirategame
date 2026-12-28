# Journal hand

Open **Pirate Game → Journal hand** in Unity. Paste an entry in Manuscript, click a page to inspect it and click again for the full spread. Use **New seed** to rewrite the same entry. **Reset pen** restores the original hand. **View spread** hides the controls until you click or press Escape. The preview is temporary. Keep a copy of any writing you want to save.

The editor starts with plain paper. The two optional texture fields accept a blank 3∶2 spread and the matching original for comparison. The local Mac proof includes both. Editing the preview leaves the game, Escape background, title lettering and multiplayer state unchanged.

## Decisions and review

The director chose the fine, slanted writing in [Journal.jpeg](Journal.jpeg) for body text and reserved King James for key titles. The [illustration references](illustration-references.md#journal-hand) include the second open book used to check ruled margins, line density and slope. The Mac proof displays that spread on **Reference** and draws fresh text on a blank copy prepared with ImageGen. The blank copy stays local. The sample log is fiction.

The hand uses original cubic paths and simulated pen pressure. [Muse-CGH](https://github.com/MrVPlusOne/Muse-CGH) illustrates connecting and varying adjacent strokes. [Jitter](https://github.com/kako-jun/jitter) shows seeded shape variation. [Handwriting Synthesis](https://github.com/sjvasquez/handwriting-synthesis) demonstrates learned styles and neatness control. These are research references only. No third-party code, fonts, weights, generators or dependencies were added. The letterforms and sample were authored for this project.

The default slant, ink weight and amount of variation describe a journal entry. The [pause menu](red-jackal.md#handwritten-pause-preview) sets `pen.Style` to `JournalHand.Script.Caption` for closely joined labels with a broad nib. The Keys heading and shortcut pairs use `JournalHand.Script.CompactCaption` for shorter strokes and open tails. Extra space between small letters keeps the settled ink legible. The journal preview retains its original hand.

## Handwritten menu pages

[MenuText](../Assets/Scripts/MenuText.cs) assigns each label a role. The role selects body, section or display size and an animation with separate build-in and build-out times. Edit the shared `InkMotion` values to change every instance together. The leaf and label share the hover clock. The renderer centres the leaf using the distribution of ink in both the ornament and the word.

Use `MenuLayout.Title` for the start and connection screens. `MenuLayout.Pairs` lays out shortcut pairs and `MenuLayout.Groups` lays out settings. [MenuSheet](../Assets/Scripts/MenuSheet.cs) manages the shared transition, back action, checkmarks and row hit areas. Keep the settings getters tied to the live game values so a keyboard shortcut such as F11 also updates the ink.

The [shader](../Assets/Resources/PauseDrawing.shader) reads the time the nib first touched each point. A shared page clock draws the sheet from the upper left. A separate clock for each check lets a second click reverse it mid-stroke without redrawing the box.

## Use in game code

```csharp
using PirateGame.Journal;
using UnityEngine;

// Build the layout once, then reuse the texture as the reader turns pages.
var pen = JournalHand.Pen.Logbook;
pen.Seed = 1729;
var book = new JournalHand(entry, 1080, 1536, pen);
var ink = new Texture2D(1080, 1536, TextureFormat.RGBA32, true);
book.Draw(ink, 0);
```

Use zero-based pages below `book.PageCount`. Rebuild the layout when the text or pen changes. The texture contains transparent ink only. Destroy it when finished. The `Color32[]` overload can reuse one page buffer. Avoid drawing every frame.

English letters, numerals, printable ASCII punctuation, typographic quotes, dashes, degree signs, pounds and common Latin accents are supported. Unsupported characters appear as question marks and are counted in `MissingCharacters`. This is a Latin hand, with no general Unicode font fallback.

Run **Pirate Game → Check journal hand** for character coverage, deterministic seeds, wrapping, empty input, page order, margins and fallback checks. Visual review should include a dense spread, an enlarged page, a small window and a short replacement entry.

On `codex/journal-hand`, the Unity checks, macOS build, solo walk and jump check and deck capture passed. The private proof accepted keyboard edits, showed the reference and rendered both a full spread and a shorter entry. It was checked at 1536 × 1024 and 896 × 600. The full spread shows the rhythm of the hand. Use the page zoom to read individual words in small windows. Windows and multiplayer were not exercised for this lettering change.
