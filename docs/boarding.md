# Boarding from the Red Jackal

Try `-solo -boardingDrill` to start beside the patrol brig with two hired hands. Press **G**. The crew casts both hooks, hauls the Jackal alongside, drops the plank and charges. Draw the service cutlass with **3**, walk up the steps between the racks and swing with left click. Weapons in **4** and **5** are pistols. A regular voyage keeps the usual [sea chest loadout](cutlasses.md).

Gameplay stills · [Steps and stowed plank](boarding-steps.png) · [Crossing under fire](boarding-crossing.png)

## Give the order

Come alongside in either direction. Hold a roughly parallel course and bring the two ships' waists level. The first tuning allows up to 13 m of reach at each hook, about 44° of heading difference and 8 m of fore-and-aft offset. Each rail has two chain racks forward of the shrouds. The steps between them are permanent. A boarding plank lies flat on the deck just aft of each set of steps.

- With living hires, press **G** from the helm or on foot. The nearest eligible ship is selected. One hire throws the hooks in turn. Two can throw together.
- Without hired hands, stand by a rack on the facing side and press **G**. This starts the whole sequence. You can move and fight as soon as you give the order.
- You can climb either set of steps before grappling. Once the ships are alongside, the crew lifts the plank on that side, carries it forward and swings it out over the rail. Wait for the plank to land before crossing. It slides back into place on cast-off.
- The wheel and guns release. Both boarding ships stop firing cannons, including queued broadsides. Existing shot stays in flight. A moving patrol holds its spacing while one of its ships is tied. The other ships can still fire.
- Pirates put their usual orders aside. Active flooding takes priority. They return to patch and bail, then rejoin the assault. Players keep control.
- Defenders spread along both gun lanes as the hooks fly. They drop to one knee and cover the two chains. The first pirate stepping onto the crossing triggers a staggered volley. The defenders commit to their aim just before firing, so a moving pirate can dodge. They then stand and charge with bayonets. If the boarding party retreats, they hold the entry.
- After victory, carry crates and chests below deck to the Jackal’s [prize rack](cargo.md). Hires start after cheering. The captain who ordered the grapple can press **G** to call everyone home. If the captain disconnects, another player can give that order.
- Players and hires stay down during the fight. The surviving side cheers. On recall, hires turn back immediately with what they are carrying. New trips stop. Walk back if you are still across. The plank stays down until the last player and hire is clear of the steps. The lines then release automatically. A defeat releases the ships after the cheer. Ordinary respawns then resume. Sinking breaks the grapple.

## Handoff

The director chose two sets of chains per side, a single grapple order, crew-led boarding, flooding priority, a mutual cannon lockout and cheers on either result. The follow-up choices were **G**, the solo rack interaction, suspended respawns and manual release after winning. The same simulation runs locally or on a protocol 31 server. No equipment or crew is added to a normal voyage. The weather deck and gun lanes open when the plank lands. Victory opens the after stairs to the [cargo rack](cargo.md).

The first deck view put the plank behind the shrouds. Moving the racks forward cleared the crossing. The director wanted a wider zone of fire and a pause to kneel and aim before the countercharge. The first volley can begin 0.55 seconds after the crossing starts. The first defenders start standing at 2.26 seconds and take 0.57 seconds to rise. The stagger and the bayonet wind-up give the captain a chance to follow the first sailor. The director can judge that window in the drill. These timings, the reach limit and using **G** again for release are initial tuning choices.

The director asked to keep the stairs on the ship and show where the plank comes from. Each side has its own plank to keep the route clear of the mast and open hatch. Allow 3.25 seconds for the lift, turn and throw once the hands reach it. This is the first timing for the new motion. The solo captain still gets the whole sequence with one order.

## Repeatable checks

- Run `-solo -grappleTest` to check both stairs and stowed planks, rack reach, a solo crossing and finishing cutlass strike, a sinking target, the helm order, both hooks with one hire, a leak and return to duty, cannon access and the three moving ship sizes.
- Run `-solo -boardingTest` for the starboard and port sequences. Also run `-boardingTest` on a fresh server and two clients. The test stages the ships, uses the live boarding and combat rules, then stages the last casualties to test both results, delayed respawns and cast-off. It checks the perimeter, musket fire, rise and charge. The graphical client checks that the fittings remain visible through both encounters and the first plank returns to the deck. It saves gameplay views under Builds.
- Add `-boardingClip` to the graphical solo test to capture the drill at 24 fps under Builds/Film with a raw floating-point audio mix in the working directory. The playable `-boardingDrill` leaves both outcomes to the player.

The Windows checks passed in solo and with two graphical clients on a local headless server. All 4, 8 and 15 defenders on the three moving targets took a knee before the crossing. Crew, health, cutlass, rifleman, volley and gunnery checks passed. The network check used the Windows player in server mode. Testing across the internet and on other platforms remains open.

## Assets

The racks, chain links, grapples, footrests and board are original runtime geometry. The crew and weapons reuse the project's rigs, muskets and cutlasses. Chain, plank and wordless cheer effects were generated for Pirate Game with OpenAI Sound and converted to mono 24 kHz WAV. No third-party recordings were incorporated. These game assets follow the project's distribution terms.
