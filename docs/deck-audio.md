# Sound aboard the Jackal

## Try it

Run the Windows client with `-solo -patrolBoard B1` to hear British sailors or `-solo -patrolBoard S1` to hear Spanish sailors. The drill starts the Black Kite alongside the target with hired pirates and the captain by a boarding rack.

Listen for the water and a seabird. Wait about a minute to hear both decks, then press **G** to grapple. Can you still pick out the order to charge and a parry over the drums? Listen for the sea again as the winners cheer, before the ships separate.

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

Orders come from the far deck when the hooks go out, as the crew lays the plank and during a longer fight. A living defender calls out after the initial rush and then at intervals of six to eight seconds. Each listener hears all the recordings for a cue in shuffled order. The most recent half of that set stays out of the draw across reshuffles. At least nine other hits from the same crew separate repeats of a wound recording. Clients can hear different takes of the same event.

| Crew | Quiet lines | Battle cries in rotation | [Wounds](flintlocks.md#wound-and-landing-sounds) | Falls |
| --- | ---: | ---: | ---: | ---: |
| Pirates | 10 | 6 | 18 | 8 |
| British | 10 | 13 | 18 | 8 |
| Spanish | 10 | 10 | 19 | 8 |

The director chose dry banter, short battle cries, occasional louder voices and a mix of grunts, gasps, pained words and curses. Repeated lines were distracting in long fights. The counts above include earlier takes. Orders, cheers, laughter and rescue lines have separate sets.

On a quiet deck the first line can start after 12–18 seconds. Leave another 22–38 seconds after a line for the next speaker. When both crews are close enough they take turns. A pirate sometimes laughs instead. A single nearby sailor speaks at a time, even on the largest ships. Orders and warnings interrupt chatter. Wounding the speaker, changing the watch or losing the ship cuts it short. During a gunfight the calls turn to shouts. When boarding, pirates answer in the gaps between defenders' rallies. Timing and levels are initial listening choices.

A player who completes a [revival](red-jackal.md#rum-revival) shouts “Up, fool!” A physician says “Got you, Cap’!” on saving a player. Both lines have three takes. The client checks for recovery before speaking. Crew orders, damage and spending rum still use the existing simulation.

The server resolves every multiplayer strike. It sends each non-player melee outcome with its position and participants. Human swings use the existing weapon report. A flesh hit plays Strike, a block or parry plays Parry and a miss plays Cut or Thrust. Each [melee sound](boarding.md#melee-feedback) can be switched off independently. Only the listener a ball actually passes receives the optional flyby. Playback has no effect on hit tests or AI hearing. Use matching builds to hear all cues.

### Fleet calls

The director chose British English and Spanish spoken by sailors from Spain. British survivors call “We yield!”, “Mercy!” or “Quarter! For God's sake!” Spanish survivors call “¡Nos rendimos!”, “¡Piedad, por Dios!” or “¡Dadnos cuartel!” After a victory with living disarmed defenders, one nearby survivor speaks before the pirate cheer. A wiped-out watch makes no plea.

The Spanish watch also has two warnings, two orders to defend the rail and three victory mixes. The script draws on [Spanish naval history](https://armada.defensa.gob.es/archivo/mardigitalrevistas/rhn/1993/1993n42.pdf#page=11) for “¡Viva el rey!” and “¡Viva España!” and [accounts of naval combat](https://publicaciones.defensa.gob.es/media/downloadable/files/links/r/h/rhn_109.pdf#page=13) for asking for quarter. The lines are original dramatic performances. Modern Peninsular voices approximate the period.

For the Spanish audio drill use `-solo -deckAudioTest -patrolBoard S1 -soundCheck`. For the British drill use `-solo -deckAudioTest -classicPatrol -soundCheck`. Both check orders, injuries, falls and a victory with no survivors. Leave audio enabled for the recording. Run `-solo -moraleTest -patrolBoard S2 -deckSounds` to hear a surrender and add `-escape` to hear the defenders win instead.

## Checks

Use `-solo -deckAudioTest -classicPatrol -mute -deckSounds` in a graphical player. The drill checks eight shuffles of each tested set and interrupts a pirate with a gun order. It also checks movement, weapons, flybys, flooding, a bird call, pausing, a second grapple and leaving mid-beat.

The `-soundCheck` drills shorten the initial waits so you hear both crews within ten seconds. Listen for a pirate answering a defender during the fight. The drill stages the final casualties so the recording includes the victory cheer. Chatter should stop by then. Each drill writes `Boarding-<rate>-<channels>.f32` in the working directory as interleaved float samples. Use a separate folder for each recording.

Run `-solo -boardingTest -mute -deckSounds` to follow both outcomes in the log. `-deckSounds` logs emitted cues and distance for other drills too. `-mute` silences this player without changing system settings. Run the [boarding](boarding.md), [cutlass](cutlasses.md), [musket](muskets.md) and [cargo](cargo.md) drills separately. Use a loopback server and two graphical clients for shared combat.

The Windows playtest caught two problems. Camera smoothing made standing on the other ship sound like repeated jumps. The chase camera also placed the pilot too far from the rigging. Footfalls now use the simulation deck, and nearby sounds use the pilot's position at the wheel. The repeat solo and two-client boarding tests had no false jumps. Both clients logged the same parry events. The helm drill logged steering and rigging cues.

The earlier Windows pass covered solo audio, helm, boarding, sprint, cargo, cutlass, musket, sail and delivery. Two clients passed boarding, cutlass and rifle fire with a headless Windows player.

The crew voice pass covered both fleet settings, four consecutive cycles of pirate cheers, solo falls, player and physician revivals and both boarding outcomes. A 32.6 second stereo recording captured the listener from quiet deck through victory. The remaining checks used muted players. On a loopback server both clients passed boarding, revivals, health and distant hits. One client missed the short flinch during overlapping tests. Both passed the same hit check in isolation. Internet play, native Dedicated Server and macOS remain untested. The director can judge the levels on their speakers during a boarding fight.

The Windows banter pass covered nine solo drills, including the classic, B1 and S1 boarding recordings, a crew order cutting in, injuries, falls, surrender and retreat. Two local clients passed shared [pistol and cannon hits](flintlocks.md#wound-and-landing-sounds), boarding with `-bladeTest` and surrender with `-moraleTest`. Both clients heard a rally followed by a pirate answer during combat, with different recordings on each client. The general two-client `-boardingTest` logged one cheer per outcome but failed the defender formation check on both this build and the unchanged baseline. The boarding team still needs to check the perimeter diagnostic. Internet play, a native Dedicated Server build and macOS remain untested.

## Direction and sources

Codex wrote and edited 89 additional ElevenLabs v4 performances for Pirate Game. Tom, Jack Smith, Gideon Briggs and Silver voiced the pirates. Jase, Matthias and Gideon voiced the British. Fernando, David and Gaspar voiced the Spanish. [DeckAudio](../Assets/Resources/DeckAudio) contains 30 quiet lines and 18 new battle cries. [SailorAudio](../Assets/Resources/SailorAudio) adds 32 hits and nine falls. Editing included selecting and trimming individual reactions, fades, light pitch and timing adjustments and level matching. Gameplay uses local mono 48 kHz PCM WAVs tracked in Git LFS. Project and applicable ElevenLabs terms apply. There is no separate redistribution licence for the sounds. There are no cloned voices, raw sessions, account details or service calls in the game.

Codex wrote and edited 23 additional clips for Pirate Game using ElevenLabs v4. Jase, Matthias and Gideon supplied the British voices. Fernando, David and Gaspar supplied the Spanish voices. The Spanish celebrations layer those calls over the existing nonverbal crew cheer. The files are mono 48 kHz PCM WAVs under DeckAudio, Boarding and SailorAudio. The project and applicable ElevenLabs terms apply. No cloned voices, standalone asset licence or runtime service were added.

Codex edited three original OpenAI Sound recordings for this project. [Hull water](../Assets/Resources/DeckAudio/HullWater.wav) and [ship drums](../Assets/Resources/DeckAudio/BoardingDrums.wav) are stereo loops. Four short mono gull calls come from one seabird recording. Edits include cuts, equalization, level matching, loop crossfades and conversion to 24 kHz PCM WAV for Git LFS. No external samples, private continuation files or separate redistribution licence are included. The mix levels, bird spacing and fade times are first-pass choices for the director to judge.

The director chose a crew between gritty and rowdy, the full set of movement, melee, ship, gear, cargo and flyby cues, and approved the difference between the sweeping cutlass and the shorter bayonet. Cadence, levels and the spacing of calls are first-pass mix choices.

Codex made the earlier [deck effects](../Assets/Resources/DeckAudio) and the [canvas](../Assets/Resources/CannonAudio/Tear.wav) and [spar](../Assets/Resources/CannonAudio/Spar.wav) impacts for Pirate Game with OpenAI Sound. Seven original effects sessions covered boots, blades, air passes, waves, timbers and rigging, equipment and cargo, and sailcloth. The spar hit also uses the project's original [hull crack](../Assets/Resources/CannonAudio/HullCrack.wav). These clips are mono 24 kHz PCM WAVs.

Codex generated and edited the 88 crew clips for Pirate Game with ElevenLabs Voice Design v3 and Sound Effects. The set covers 28 pirate calls and laughs, 15 British orders, seven [victory mixes](../Assets/Resources/Boarding), six [rescue lines](../Assets/Resources/ReviveAudio) and 32 [hit and fall reactions](../Assets/Resources/SailorAudio). Original scripts and voice descriptions supplied the performances. The edits include cutting individual takes, matching levels and mixing voices with crowd reactions. The game uses local mono 48 kHz PCM WAVs in Git LFS. No cloned voices, outside recordings, account details or runtime service are included. Use is subject to the project's terms and the applicable ElevenLabs terms. No separate public asset licence is granted.

## Battle sound playtest

The director chose all twelve takes with variation. Enemy and friendly cannonballs have to pass the listener before the air rush can play. Opening a new breach or knocking out a repair gets a split at the damaged plank. The ordinary hull strike, leak hiss and mallet remain. For each of these new short effects, the listener draws all three takes before reshuffling, with no consecutive repeats. Independent random choices have no effect on gunnery or damage.

Flood water follows the amount left in the hold. Stand below deck and listen while bailing. The shallow lap blends into a rolling surge, then bubbles as the hold fills. Above the surface the two wrecks alternate. Under exposed water the mix switches to the underwater take at the current point in the sinking. A sheltered hold stays in air. The loss camera still watches the ship from above the waves.

| Review ID | DeckAudio file |
| --- | --- |
| F1, F2, F3 | RoundPass, RoundPass2, RoundPass3 |
| H1, H2, H3 | HullSplit, HullSplit2, HullSplit3 |
| W1, W2, W3 | BilgeLap, BilgeRoll, BilgeAir |
| S1, S2, S3 | Wreck, Submerge, Wreck2 |

Use singleplayer for a local trial. Stage separate leaks with **H**, or raise the practice damage in Developer Options. Turn **Crew** down to focus on the effects. The automated check is part of the existing `-solo -deckAudioTest -classicPatrol -deckSounds` run.

Codex generated original recordings with OpenAI Sound for Pirate Game. Editing included timing, pitch, level matching, layering wood and water and crossfading the three water loops. The approved stereo 48 kHz WAVs are tracked with Git LFS. Project and applicable OpenAI terms apply. No external samples, separate redistribution licence or private continuation files are included.

## Impacts, repairs and boarding

The director chose all 63 takes for a local trial alongside the first battle mix. Each listener shuffles three recordings per effect. The last recording stays out of the next draw, including across a reshuffle. Only a free World source within earshot spends a take. The same material shares its rotation between shooters. The earlier cannon tamp fix stays in this local build.

| Review IDs | Where to listen | DeckAudio clip roots |
| --- | --- | --- |
| TW, IR, CV, WA, CT, DF | Small shot into timber, iron, canvas, water or clothing, and steel deflections | ShotTimber, ShotIron, ShotCanvas, ShotWater, ShotCoat, ShotBlade |
| PF, RS, WS | Reopened patch, completed repair and steps in standing water | PatchBreak, SealHull, WetStep |
| ST, SR | Installed sail panel lost or restored | SailRip, SailSet |
| GH, GT, GR | Hook catch, line tension and release | HookCatch, LineTight, HookRelease |
| AD, AR | Drop and recover the anchor | AnchorDrop, AnchorLift |
| BL, PY, SB, SW, BT | Block, timed parry, stock against a sailor, wood contact and bayonet thrust | BladeBlock, BladeParry, StockBlow, StockWood, BayonetHit |

The first take uses the clip root. Takes two and three add 2 and 3. The existing cutlass cut, dry step, initial chain cast and plank landing remain. The trace currently reports a blade on a guarded melee contact. A firearm hit follows its actual surface and cannot invent a bullet parry. Patrol rounds use an impact-only report with the server's reserved shooter ID. Damage, guard and sail rules are unchanged. Use the same revision on all crew clients.

Run the normal deck audio test to check repair interruption, a wet step and a full grapple. For a controlled recording add `-impactCheck` to `-solo -deckAudioTest -classicPatrol -mooredDrill -deckSounds` and run in an empty test directory. This automated check uses the Unity listener at 30 frames per second, the World bus at full gain and quiet crew. It records a full round per effect to a PG-Test-Impacts float file, verifies the next round and exits. It does not save mixer preferences. Use an ordinary voyage to judge relative levels, direction and distance.

Codex edited 21 original OpenAI Sound sessions for Pirate Game. Each had three separate performances. Processing included trims, fades, filtering, level and pitch changes and layering details from those same sessions. The reviewed 48 kHz stereo WAVs are tracked in Git LFS. Project and applicable OpenAI terms apply. No outside samples, private continuation files or separate redistribution licence are included.

## Navigation and handling

The director approved all 27 navigation previews for the local sound playtest. Each listener cycles through all three takes before reusing one, including during long spells of wind and shore surf. A new shuffle excludes the last take from the first draw. All nine groups use World. This continues the earlier battle, boarding and repair mix.

| Review IDs | Where to listen | DeckAudio clip roots |
| --- | --- | --- |
| KG, WN, BW, SH | Keel contact, wind through the rigging, bow spray and island surf | KeelGrind, RigWind, BowSlap, ShoreBreak |
| GU, GX, GL | Raise a spyglass, reach full zoom, lower it | GlassRaise, GlassStop, GlassLower |
| CO, CF | Open and fold the solo chart | ChartOpen, ChartFold |

Choose **1** on foot and hold right click. Release before the lens locks, raise again and wait for the brass click. Change tools halfway through the next lift. Hold **M** on a solo voyage. The chart stays quiet until release. Walk downstairs to judge how much wind carries into the hold.

At the wheel use **E** and tap **W** three times. On the original solo heading the ship approaches San Telmo. Listen for a bow slap on rising water, surf in the direction of land and a single scrape if the keel touches. The ship must clear the shoal before another scrape. The 320 m surf range, wind levels, minimum 3.8 s between bow hits and 1.6 s crossfades are first listening choices. Grounding and surf follow the solo map. No sailing, collision or network rules changed.

Run the existing deck audio drill with `-solo -deckAudioTest -navigationCheck -classicPatrol -mooredDrill -deckSounds` from an empty test directory. The graphical player exercises chart input, spyglass reversal and interruption, wind and surf crossfades, pause, an island approach, grounding, withdrawal and a second contact. It then records one full round at a common comparison gain to a PG-Test-Navigation float file and checks the following shuffle. Use an ordinary voyage to judge the balance.

Codex edited 13 original OpenAI Sound sessions for Pirate Game. Edits included trims, filtering, layering, timing, pitch, level and loop crossfades. The approved stereo 48 kHz WAVs use Git LFS. Project and applicable OpenAI terms apply. No outside samples, separate redistribution licence or private continuation data are included.

## PG-Test · Upper deck footsteps

The four dry deck steps now share one shuffle for each listener across players, crew and defenders. You hear all four before the next round. The shuffle protects the last two across rounds. Distance, pause and busy sources skip a request without advancing it. Stride and pitch still follow each sailor. The hold, gangway and wet layer keep their own sounds.

Listen while a group runs past during boarding. The existing `-deckAudioTest` drill now checks the shared sequence as it plays, including the boundary between rounds. Use `-deckSounds` to see the order and distances in the log.

## PG-Test · Batch 1 variations

The nine original effects and both approved alternatives for each are in the local mix. Each listener hears all three once per shuffle, including the original. A new round cannot open with the last take of the old round. Each row has its own shuffle. The four dry upper deck steps and the three wet splash layers retain their existing rotations.

| Audit | Review IDs | First take | Try it |
| --- | --- | --- | --- |
| 08 | HW1–3 | Wood | Stay on deck for several timber creaks. |
| 09 | RC1–3 | Rope | Sail on a steady heading with canvas up. |
| 10 | LT1–3 | Taut | Raise and reduce sail several times. |
| 11 | WH1–3 | Wheel | Turn the helm in either direction. |
| 19 | HD1–3 | Hollow | Walk below deck and through rising water. |
| 20 | GP1–3 | Plank | Cross the gangway during boarding. |
| 61 | TM1–3 | Tamp | Stay at the gun for two reloads and listen for both knocks. |
| 81 | MK1–3 | Mallet | Hold E on a breach or seat a reinforcing board. |
| 82 | BS1–3 | Bucket | Hold Q to bail while water remains. |

Both cannon beats and all carriages share the same bank. The dedicated tamp source, pitch and timing are unchanged. The two new cannon hits get 5.7 dB of gain to match the original. The repair kit keeps synthesizing the first mallet and bucket sounds. The alternates are shared across cuts and the bucket only advances when water falls.

The existing solo deck audio check covers the normal and fast two-beat reloads, including withdrawal, pause and interruption. Run it with `-solo -deckAudioTest -classicPatrol -deckSounds`. Add `-impactCheck -mooredDrill` from an empty test directory for two shuffled rounds of 30 effects including the earlier 21. The check interleaves skipped requests, records the first round through the listener and logs each take. Play a normal voyage to judge the balance.

The 18 additions are original OpenAI Sound effects for Pirate Game, selected after a listening review. Edits include trimming, EQ, pitch, layering, dynamics, fades and level matching. The 48 kHz review WAVs use Git LFS and import as mono without peak normalization for consistency with the originals. Project and applicable OpenAI terms apply. No external samples or separate redistribution licence are included.

## PG-Test · Batch 2 melee

The six approved melee takes now play alongside their three originals. All sailors heard by a listener share a shuffle for each action, including player and crew events. Each round uses all three recordings once and the next round starts with a different take.

| Audit | Review | In this build |
| --- | --- | --- |
| 27 | CS1–3 | Cutlass swing through air, including the lower pitch on a backhand |
| 28 | BY1–3 | Bayonet thrust through air |
| 29 | CH1–3 | Cutlass hit on a sailor |

The original audit predates the separate BayonetHit recordings. Those still handle bayonet contact. The musket, pistol, cannon, projectile and other previous sounds are unchanged. Original levels and pitches are retained. The new swings, thrusts and hits have playback gain adjustments of +2.2, +1.1 and +3.5 dB to match the levels of the three in-game originals.

Start a solo voyage with `-classicPatrol -bayonetDrill`. Face open space and make six swings with **5** and left click, then six thrusts with **4** and left click without aiming. Face a practice opponent to hear a hit. Use the boarding drill to hear crew attacks between your own.

The existing `-solo -deckAudioTest -impactCheck -classicPatrol -mooredDrill -deckSounds` drill now checks 33 groups. It also alternates player and crew attacks and interleaves out-of-range attacks for all three new rotations. The ordinary deck and melee drills count the alternatives together.

The additions are original OpenAI Sound performances edited for Pirate Game with trimming, EQ, pitch, fades and level matching. The same approved 48 kHz WAVs are stored in Git LFS. Unity imports them in mono without peak normalization. Project and applicable OpenAI terms apply. No external samples or separate redistribution licence are included.
