# Boarding from the Red Jackal

Try `-solo -boardingDrill` to start beside the patrol brig with two hired hands. Press **G**. The crew casts both hooks, hauls the Jackal alongside, drops the plank and charges. Draw the service cutlass with **3**, walk up the steps between the racks and swing with left click. Weapons in **4** and **5** are pistols. A regular voyage keeps the usual [sea chest loadout](cutlasses.md).

Try `-solo -soloBoardingDrill` to start at the starboard rack without hires. Press **G** once and watch the captain work in first person. When the plank lands, walk forward to board.

Gameplay stills · [Steps and stowed plank](boarding-steps.png) · [Crossing under fire](boarding-crossing.png)

## Give the order

Come alongside in either direction. Hold a roughly parallel course and bring the two ships' waists level. The first tuning allows up to 13 m of reach at each hook, about 44° of heading difference and 8 m of fore-and-aft offset. Each rail has two chain racks forward of the shrouds. The steps between them are permanent. One solid boarding plank lies across the center of the deck just aft of the mast. It serves either rail.

- With living hires, press **G** from the helm or on foot. The nearest eligible ship is selected. One hire throws the hooks in turn. Two can throw together.
- Without hired hands, stand by a rack on the facing side and press **G**. The captain throws both grapples in turn and hauls the ships together. The camera follows the captain around the mast to the short end of the plank opposite the enemy. Both hands grip the iron bar, tip the plank upright to pass the rigging, then lower it and push it across. Movement, aim and weapons return when the plank lands.
- You can climb either set of steps before grappling. Two hired carriers lift from opposite long edges and sidestep together toward the target. They raise the outboard end to clear the mast, level the plank above the steps and push it straight across. A lone hire uses the forward handle. Wait for the plank to land before crossing. It returns to the center of the deck on cast-off.
- The wheel and guns release. Both boarding ships stop firing cannons, including queued broadsides. Existing shot stays in flight. A moving patrol holds its spacing while one of its ships is tied. The other ships can still fire.
- Hires put their usual orders aside. Active flooding takes priority. They return to patch and bail, then rejoin the assault. Players keep control while hires handle the gear.
- Defenders spread along both gun lanes as the hooks fly. They drop to one knee and cover the two chains. The first pirate stepping onto the crossing triggers a staggered volley. The defenders commit to their aim just before firing, so a moving pirate can dodge. They then stand and charge with bayonets. If the boarding party retreats, they hold the entry.
- Players and hires stay down during the fight. The surviving side cheers. After a win the ships stay together until the captain who gave the order presses **G** again. If that player has disconnected, another player can release the lines. Cast-off brings anyone still across back to the Jackal. A defeat releases the ships after the cheer. Ordinary respawns then resume. Sinking breaks the grapple.

## Handoff

The director chose two sets of chains per side, a single grapple order, crew-led boarding, flooding priority, a mutual cannon lockout and cheers on either result. The follow-up choices were **G**, the solo rack interaction, suspended respawns and manual release after winning. The same simulation runs locally or on a protocol 28 server. No equipment or crew is added to a normal voyage. The accessible area is the enemy weather deck around the entry and gun lanes. The hold and loot remain separate work.

The first deck view put the plank behind the shrouds. Moving the racks forward cleared the crossing. The director wanted a wider zone of fire and a pause to kneel and aim before the countercharge. The first volley can begin 0.55 seconds after the crossing starts. The first defenders start standing at 2.26 seconds and take 0.57 seconds to rise. The stagger and the bayonet wind-up give the captain a chance to follow the first sailor. The director can judge that window in the drill. These timings, the reach limit and using **G** again for release are initial tuning choices.

The director wanted permanent stairs, visible stowage and automatic movement and camera guidance for the solo captain. Each cast takes 2.08 seconds including flight. The director approved the quicker two-sailor carry and asked the captain to lift from the narrow end with both hands. The crew still takes 2.96 seconds. The solo lift is tuned to 3.62 seconds to allow the captain to walk behind the end and look past the upright timber.

The director chose a single shared plank, already facing across the ship, after seeing the quarter-turn in flight. The 2.53 m plank tilts 52° for the hired crew and 82° for the captain between the mast and shrouds. Either end can lead without spinning. The top follows the slope to the other ship on landing. The director also chose a narrower stairway to the hold. The steps at the rails keep their original width.

## Repeatable checks

- Run `-solo -grappleTest` to check the hatch opening, both sets of steps, the shared plank footprint, carrier and plank clearance, rack reach, a solo crossing and finishing cutlass strike, a sinking target, the helm order, both hooks with one hire, a leak and return to duty, cannon access and the three moving ship sizes.
- Run `-solo -boardingTest` for the starboard and port sequences. Also run `-boardingTest` on a fresh server and two clients. The test stages the ships, uses the live boarding and combat rules, then stages the last casualties to test both results, delayed respawns and cast-off. It checks the perimeter, musket fire, rise and charge. The graphical client checks that the same plank returns to the deck and deploys to port. It saves gameplay views under Builds.
- Run `-solo -soloBoardingTest` to check the unassisted order, both throws and the return to player control. Run `-soloBoardingTest` on a fresh server and two clients to check both the operator and observer. Add `-portBoarding` to all participants to mirror the solo drill. The graphical tests check each palm against its own finger recess and the observer saves the pickup and carry views. Add `-boardingClip` to either offline test to capture the first-person or crew sequence at 24 fps under Builds/Film with a raw floating-point audio mix in the working directory. Use separate working directories for the two recordings.

Both boarding drills passed in Windows singleplayer and with two graphical clients on a local headless Windows player. The co-op run caught a delay between the observer's view of the captain and the carried plank. The captain and plank now use the same position sample throughout the lift. The port interruption, moving targets, flooding, crew, cutlass and gun watch checks passed. The solo drill starts at the aft starboard rack. Either rack works in a voyage. Native dedicated builds, other platforms and internet latency remain untested.

## Assets

The racks, chain links, grapples, footrests, board and handhold are original runtime geometry. The crew and weapons reuse the project's rigs, muskets and cutlasses. The player mesh stays readable so the game can extract the first-person arms from the same model and keep the sleeves and finger poses. Chain, plank and wordless cheer effects were generated for Pirate Game with OpenAI Sound and converted to mono 24 kHz WAV. No third-party recordings were incorporated. These game assets follow the project's distribution terms.
