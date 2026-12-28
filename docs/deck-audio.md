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

In **Settings**, turn down **World** to isolate voices, including orders, laughter, pain and the victory cheer. Turn down **Crew** to hear the ship, footsteps, equipment, repairs and weapons alone. **Master** affects both groups. The [player settings](red-jackal.md#player-settings) apply locally.

## How it works

The director chose a lively Caribbean sea with space between bird calls, and driving ship drums with a rolling snare from grapple to victory or defeat. Sailing has no score. Close water gives way to the wake as speed picks up. Seabirds use the local listener's position, including at the wheel. They stay quiet below deck and during a fight.

An accepted grapple starts the beat when the crew musters. The drums fade on victory, defeat, interruption or sinking. Looting stays quiet. The existing boarding state drives each client's audio, so joining mid-fight also starts the beat. The rhythm is local and the clients don't synchronize individual strikes.

Footfalls follow distance travelled relative to the deck. The crew, other players and combat sounds use short-range positional sources. Ocean wash follows speed. Sail flutter follows deployed canvas. The water and cloth beds soften below deck. Personal equipment uses the local mix. Crew calls share a cooldown.

## Crew voices

The director picked the rasp in the first pirate “Arrr!” and wanted different crew voices in the response. Listen for four layered pirate cheers and three British celebrations. The Queen reigns in the game's setting. British sailors call **“For the Queen!”** both in action and after a win.

British orders come from the far deck when the hooks go out, as the crew lays the plank and during a longer fight. A living defender calls out after the initial rush and then at intervals of six to eight seconds. Each listener cycles through the recordings for a cue in shuffled order. Even across the end of a cycle the same clip can't play twice in succession. Clients can hear different takes of the same event.

Each side has ten [wound reactions](flintlocks.md) and six falls. A player who completes a [revival](red-jackal.md#rum-revival) shouts “Up, fool!” A physician says “Got you, Cap’!” on saving a player. Both lines have three takes. The client checks for recovery before speaking. Crew orders, damage and spending rum still use the existing simulation.

The server resolves every multiplayer strike. It sends each non-player melee outcome with its position and participants. Human swings use the existing weapon report. A flesh hit plays Strike, a block or parry plays Parry and a miss plays Cut or Thrust. Each [melee sound](boarding.md#melee-feedback) can be switched off independently. Only the listener a ball actually passes receives the optional flyby. Playback has no effect on hit tests or AI hearing. Use matching builds to hear all cues.

### Fleet calls

The director chose British English and Spanish spoken by sailors from Spain. British survivors call “We yield!”, “Mercy!” or “Quarter! For God's sake!” Spanish survivors call “¡Nos rendimos!”, “¡Piedad, por Dios!” or “¡Dadnos cuartel!” One nearby survivor speaks before the pirate cheer. A wiped-out watch makes no plea. The surrender trigger depends on the victory with living disarmed defenders in `codex/boarding-morale`.

The Spanish watch also has two warnings, two orders to defend the rail, four rally cries, three victory mixes, three wound cries and three last breaths. The script draws on [Spanish naval history](https://armada.defensa.gob.es/archivo/mardigitalrevistas/rhn/1993/1993n42.pdf#page=11) for “¡Viva el rey!” and “¡Viva España!” and [accounts of naval combat](https://publicaciones.defensa.gob.es/media/downloadable/files/links/r/h/rhn_109.pdf#page=13) for asking for quarter. The lines are original dramatic performances. Modern Peninsular voices approximate the period.

For the Spanish audio drill use `-solo -deckAudioTest -patrolBoard S1 -soundCheck`. For the British drill use `-solo -deckAudioTest -classicPatrol -soundCheck`. Both check orders, injuries, falls and a victory with no survivors. Leave audio enabled for the recording. With boarding morale included, run `-solo -moraleTest -patrolBoard S2 -deckSounds` to hear a surrender and add `-escape` to hear the defenders win instead.

## Checks

The deck audio test also checks water, a bird call, interruption, pause, resume, a repeat grapple and leaving mid-beat. Run `-solo -boardingTest -mute -deckSounds` to follow both results in the log. Use `-solo -deckAudioTest -classicPatrol -soundCheck` for an offline listener recording. This gives the sea ten seconds before the grapple and stages the final casualties to include the cheer. It writes `Boarding-<rate>-<channels>.f32` in the working directory as interleaved float samples.

Use `-solo -deckAudioTest -mute -deckSounds` in a graphical player to check movement, equipment, distinct attacks, flybys, orders, flooding and leaving the voyage. `-deckSounds` logs emitted cues and distance for other drills too. `-mute` silences this player without changing system settings. Run the [boarding](boarding.md), [cutlass](cutlasses.md), [musket](muskets.md) and [cargo](cargo.md) drills separately. Use a loopback server and two graphical clients for shared combat.

The Windows playtest caught two problems. Camera smoothing made standing on the other ship sound like repeated jumps. The chase camera also placed the pilot too far from the rigging. Footfalls now use the simulation deck, and nearby sounds use the pilot's position at the wheel. The repeat solo and two-client boarding tests had no false jumps. Both clients logged the same parry events. The helm drill logged steering and rigging cues.

The earlier Windows pass covered solo audio, helm, boarding, sprint, cargo, cutlass, musket, sail and delivery. Two clients passed boarding, cutlass and rifle fire with a headless Windows player.

The crew voice pass covered both fleet settings, four consecutive cycles of pirate cheers, solo falls, player and physician revivals and both boarding outcomes. A 32.6 second stereo recording captured the listener from quiet deck through victory. The remaining checks used muted players. On a loopback server both clients passed boarding, revivals, health and distant hits. One client missed the short flinch during overlapping tests. Both passed the same hit check in isolation. Internet play, native Dedicated Server and macOS remain untested. The director can judge the levels on their speakers during a boarding fight.

## Direction and sources

Codex wrote and edited 23 additional clips for Pirate Game using ElevenLabs v4. Jase, Matthias and Gideon supplied the British voices. Fernando, David and Gaspar supplied the Spanish voices. The Spanish celebrations layer those calls over the existing nonverbal crew cheer. The files are mono 48 kHz PCM WAVs under DeckAudio, Boarding and SailorAudio. The project and applicable ElevenLabs terms apply. No cloned voices, standalone asset licence or runtime service were added.

Codex edited three original OpenAI Sound recordings for this project. [Hull water](../Assets/Resources/DeckAudio/HullWater.wav) and [ship drums](../Assets/Resources/DeckAudio/BoardingDrums.wav) are stereo loops. Four short mono gull calls come from one seabird recording. Edits include cuts, equalization, level matching, loop crossfades and conversion to 24 kHz PCM WAV for Git LFS. No external samples, private continuation files or separate redistribution licence are included. The mix levels, bird spacing and fade times are first-pass choices for the director to judge.

The director chose a crew between gritty and rowdy, the full set of movement, melee, ship, gear, cargo and flyby cues, and approved the difference between the sweeping cutlass and the shorter bayonet. Cadence, levels and the spacing of calls are first-pass mix choices.

Codex made the earlier [deck effects](../Assets/Resources/DeckAudio) and the [canvas](../Assets/Resources/CannonAudio/Tear.wav) and [spar](../Assets/Resources/CannonAudio/Spar.wav) impacts for Pirate Game with OpenAI Sound. Seven original effects sessions covered boots, blades, air passes, waves, timbers and rigging, equipment and cargo, and sailcloth. The spar hit also uses the project's original [hull crack](../Assets/Resources/CannonAudio/HullCrack.wav). These clips are mono 24 kHz PCM WAVs.

Codex generated and edited the 88 crew clips for Pirate Game with ElevenLabs Voice Design v3 and Sound Effects. The set covers 28 pirate calls and laughs, 15 British orders, seven [victory mixes](../Assets/Resources/Boarding), six [rescue lines](../Assets/Resources/ReviveAudio) and 32 [hit and fall reactions](../Assets/Resources/SailorAudio). Original scripts and voice descriptions supplied the performances. The edits include cutting individual takes, matching levels and mixing voices with crowd reactions. The game uses local mono 48 kHz PCM WAVs in Git LFS. No cloned voices, outside recordings, account details or runtime service are included. Use is subject to the project's terms and the applicable ElevenLabs terms. No separate public asset licence is granted.
