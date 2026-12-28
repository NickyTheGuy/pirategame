# Sound aboard the Jackal

## Try it

Run the Windows client with `-solo -audioDrill -classicPatrol`. The drill starts with two hires beside a brig.

Stand still for a few seconds. Listen for water along the hull and a seabird overhead. Press **G** to grapple. Can you still pick out the order to charge and a parry over the drums? Listen for the sea again as the winners cheer, before the ships separate.

- Walk, hold **Shift**, then stop. Jump with **Space**. Listen for the difference between the upper deck, the hold and the boarding plank. Stand still on the captured ship while it rolls.
- Draw with **5** and make two cuts with left clicks. Press **5** again to stow. Draw with **4** and left click for the shorter bayonet thrust. Compare a miss with a hit. Use **3**, **6** or **7** for a pistol.
- Press **G** to board. Follow the hires across. With the cutlass out, face an incoming bayonet and tap right click just before contact. A clean parry should ring once. A missed guard should stay quiet. Listen for the side a nearby musket ball passes on.
- In a regular voyage, take the wheel with **E**, turn with **A/D** and set sail with **W**. Listen for the rope taking strain, the canvas filling and the wash growing with speed. Shoot at the practice brig's sails, then its hull.
- Hire hands under **B** and change an order. Wait a few seconds, then stage a solo leak with **H**. Check whether you can locate the speaker and still hear the leak. Stand by in quiet water for occasional laughter.
- Try `-solo -lootDrill -lootCrew` after a victory. Use **E** to lift, drop and rack cargo. Compare a wooden crate with a treasure chest. The [cargo guide](cargo.md) shows the route.

## How it works

The director chose a lively Caribbean sea with space between bird calls, and driving ship drums with a rolling snare from grapple to victory or defeat. Sailing has no score. Close water gives way to the wake as speed picks up. Seabirds use the local listener's position, including at the wheel. They stay quiet below deck and during a fight.

An accepted grapple starts the beat when the crew musters. The drums fade on victory, defeat, interruption or sinking. Looting stays quiet. The existing boarding state drives each client's audio, so joining mid-fight also starts the beat. The rhythm is local and the clients don't synchronize individual strikes.

Footfalls follow distance travelled relative to the deck. The crew, other players and combat sounds use short-range positional sources. Ocean wash follows speed. Sail flutter follows deployed canvas. The water and cloth beds soften below deck. Personal equipment uses the local mix. Crew calls share a cooldown. The game keeps the existing victory cheer, reactions, repairs, cannon and flintlock sounds.

The server resolves every multiplayer strike. It sends each non-player melee outcome with its position and participants. Human swings use the existing weapon report. A flesh hit plays Strike, a block or parry plays Parry and a miss plays Cut or Thrust. Each [melee sound](boarding.md#melee-feedback) can be switched off independently. Only the listener a ball actually passes receives the optional flyby. Playback has no effect on hit tests or AI hearing. Use matching builds to hear all cues.

## Checks

The deck audio test also checks water, a bird call, interruption, pause, resume, a repeat grapple and leaving mid-beat. Run `-solo -boardingTest -mute -deckSounds` to follow both results in the log. Use `-solo -deckAudioTest -classicPatrol -soundCheck` for an offline listener recording. This gives the sea ten seconds before the grapple and stages the final casualties to include the cheer. It writes `Boarding-<rate>-<channels>.f32` in the working directory as interleaved float samples.

Use `-solo -deckAudioTest -mute -deckSounds` in a graphical player to check movement, equipment, distinct attacks, flybys, orders, flooding and leaving the voyage. `-deckSounds` logs emitted cues and distance for other drills too. `-mute` silences this player without changing system settings. Run the [boarding](boarding.md), [cutlass](cutlasses.md), [musket](muskets.md) and [cargo](cargo.md) drills separately. Use a loopback server and two graphical clients for shared combat.

The Windows playtest caught two problems. Camera smoothing made standing on the other ship sound like repeated jumps. The chase camera also placed the pilot too far from the rigging. Footfalls now use the simulation deck, and nearby sounds use the pilot's position at the wheel. The repeat solo and two-client boarding tests had no false jumps. Both clients logged the same parry events. The helm drill logged steering and rigging cues.

Windows solo audio, helm, boarding, sprint and cargo checks passed, as did two-client boarding, cutlass and rifle fire with a headless Windows player. Earlier in the pass, solo cutlass, musket, sail and delivery checks passed. All automated playtests were muted. The director should judge live levels during a boarding fight. Internet play, native Dedicated Server and macOS remain untested. No placeholders or open gameplay decisions.

## Direction and sources

Codex edited three original OpenAI Sound recordings for this project. [Hull water](../Assets/Resources/DeckAudio/HullWater.wav) and [ship drums](../Assets/Resources/DeckAudio/BoardingDrums.wav) are stereo loops. Four short mono gull calls come from one seabird recording. Edits include cuts, equalization, level matching, loop crossfades and conversion to 24 kHz PCM WAV for Git LFS. No external samples, private continuation files or separate redistribution licence are included. The mix levels, bird spacing and fade times are first-pass choices for the director to judge.

The director chose a crew between gritty and rowdy, the full set of movement, melee, ship, gear, cargo and flyby cues, and approved the difference between the sweeping cutlass and the shorter bayonet. Cadence, levels and the spacing of calls are first-pass mix choices.

Codex made the [deck recordings](../Assets/Resources/DeckAudio) and the [canvas](../Assets/Resources/CannonAudio/Tear.wav) and [spar](../Assets/Resources/CannonAudio/Spar.wav) impacts for Pirate Game with OpenAI Sound. Seven original effects sessions covered boots, blades, air passes, waves, timbers and rigging, equipment and cargo, and sailcloth. Two VoiceCaster performances supply the pirates. The spar hit also uses the project's original [hull crack](../Assets/Resources/CannonAudio/HullCrack.wav). Edits include trimming, layering, pitch, loop crossfades and level matching. The shipped clips are mono 24 kHz PCM WAVs tracked by Git LFS. No external recordings, voice references or private continuation files are included. No separate public asset licence has been granted.
