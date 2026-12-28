# Sound aboard the Jackal

## Try it

Run the Windows client with `-solo -audioDrill`. The drill starts with two hires beside a brig.

- Walk, hold **Shift**, then stop. Jump with **Space**. Listen for the difference between the upper deck, the hold and the boarding plank. Stand still on the captured ship while it rolls.
- Draw with **5** and make two cuts with left clicks. Press **5** again to stow. Draw with **4** and left click for the shorter bayonet thrust. Compare a miss with a hit. Use **3**, **6** or **7** for a pistol.
- Press **G** to board. Follow the hires across. With the cutlass out, face an incoming bayonet and tap right click just before contact. A clean parry should ring once. A missed guard should stay quiet. Listen for the side a nearby musket ball passes on.
- In a regular voyage, take the wheel with **E**, turn with **A/D** and set sail with **W**. Listen for the rope taking strain, the canvas filling and the wash growing with speed. Shoot at the practice brig's sails, then its hull.
- Hire hands under **B** and change an order. Wait a few seconds, then stage a solo leak with **H**. Check whether you can locate the speaker and still hear the leak. Stand by in quiet water for occasional laughter.
- Try `-solo -lootDrill -lootCrew` after a victory. Use **E** to lift, drop and rack cargo. Compare a wooden crate with a treasure chest. The [cargo guide](cargo.md) shows the route.

In **Settings**, turn down **World** to isolate voices, including orders, laughter, pain and the victory cheer. Turn down **Crew** to hear the ship, footsteps, equipment, repairs and weapons alone. **Master** affects both groups. The [player settings](red-jackal.md#player-settings) apply locally.

## How it works

Footfalls follow distance travelled relative to the deck. The crew, other players and combat sounds use short-range positional sources. Ocean wash follows speed. Sail flutter follows deployed canvas. The water and cloth beds soften below deck. Personal equipment uses the local mix. Crew calls share a cooldown. The game keeps the existing victory cheer, reactions, repairs, cannon and flintlock sounds.

The server resolves every multiplayer strike. It sends each non-player melee outcome with its position and participants. Human swings use the existing weapon report. A flesh hit plays Strike, a block or parry plays Parry and a miss plays Cut or Thrust. Each [melee sound](boarding.md#melee-feedback) can be switched off independently. Only the listener a ball actually passes receives the optional flyby. Playback has no effect on hit tests or AI hearing. Use matching builds to hear all cues.

## Checks

Use `-solo -deckAudioTest -mute -deckSounds` in a graphical player to check movement, equipment, distinct attacks, flybys, orders, flooding and leaving the voyage. `-deckSounds` logs emitted cues and distance for other drills too. `-mute` silences this player without changing system settings. Run the [boarding](boarding.md), [cutlass](cutlasses.md), [musket](muskets.md) and [cargo](cargo.md) drills separately. Use a loopback server and two graphical clients for shared combat.

The Windows playtest caught two problems. Camera smoothing made standing on the other ship sound like repeated jumps. The chase camera also placed the pilot too far from the rigging. Footfalls now use the simulation deck, and nearby sounds use the pilot's position at the wheel. The repeat solo and two-client boarding tests had no false jumps. Both clients logged the same parry events. The helm drill logged steering and rigging cues.

Windows solo audio, helm, boarding, sprint and cargo checks passed, as did two-client boarding, cutlass and rifle fire with a headless Windows player. Earlier in the pass, solo cutlass, musket, sail and delivery checks passed. All automated playtests were muted. The director should judge live levels during a boarding fight. Internet play, native Dedicated Server and macOS remain untested. No placeholders or open gameplay decisions.

## Direction and sources

The director chose a crew between gritty and rowdy, the full set of movement, melee, ship, gear, cargo and flyby cues, and approved the difference between the sweeping cutlass and the shorter bayonet. Cadence, levels and the spacing of calls are first-pass mix choices.

Codex made the [deck recordings](../Assets/Resources/DeckAudio) and the [canvas](../Assets/Resources/CannonAudio/Tear.wav) and [spar](../Assets/Resources/CannonAudio/Spar.wav) impacts for Pirate Game with OpenAI Sound. Seven original effects sessions covered boots, blades, air passes, waves, timbers and rigging, equipment and cargo, and sailcloth. Two VoiceCaster performances supply the pirates. The spar hit also uses the project's original [hull crack](../Assets/Resources/CannonAudio/HullCrack.wav). Edits include trimming, layering, pitch, loop crossfades and level matching. The shipped clips are mono 24 kHz PCM WAVs tracked by Git LFS. No external recordings, voice references or private continuation files are included. No separate public asset licence has been granted.
