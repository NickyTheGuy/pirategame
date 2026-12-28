# Boarding

Everyone starts on the T1 Red Jackal. Boarding unlocks at T2, in solo and [shared voyages](shared-voyages.md). Choose the Black Kite in **B → Ships**, then hire four hands in **B → Crew**. With three hands you can work the fourth rack yourself.

To practise, launch with `-solo -boardingDrill -moraleBars`. The drill selects the T2 and supplies four hands beside a target. Use `-solo -pairedBoardingDrill -moraleBars` for three hires and a captain at a rack. The old `-soloBoardingDrill` shortcut runs the paired drill.

## Give the order

Come alongside with the ships roughly parallel in either direction. Align the waists until the hooks glow. Press **G**. The crew casts the hooks, hauls the ships together and lays the planks. Each [plank](fleet-dock.md#arm-and-crew-your-ship) needs two carriers. With one fewer hire, release the wheel and stand beside the facing rack before giving the order. Losing a carrier during the lift interrupts the attempt.

Defenders spread along both gun lanes as the hooks fly. They drop to one knee and cover the two chains. The first pirate stepping onto the crossing triggers a staggered volley. The defenders commit to their aim just before firing, so a moving pirate can dodge. The [enemy watch](enemy-watch.md) draws role-specific blades and axes at close range. Riflemen keep the bayonet on their muskets. The second fighter looks for a flank. Surplus defenders hold back, riflemen look for a clear line and the captain commits when the line thins or the fight reaches them. If the boarding party retreats, they hold the entry.

## Morale

- Both sides start at 100. Only a casualty costs morale. A captain counts twice. For this playtest each side breaks at 60% of its initial standing party, rounded up. The pirate party includes human players and hired boarders. A rescued sailor can fall again. Use `-moraleBars` on the player for two test gauges during the crossing.
- When the enemy breaks, surviving defenders stow their weapons, raise both open hands and settle onto both knees. A shooter already on one knee draws the front boot back without standing up. Fallen sailors stay down. Hired boarders start collecting [prizes](cargo.md) four seconds after victory. The same victory follows if all defenders fall. Press **G** to recall the crew. Walk back while they finish carrying their loads.
- [Rum rescues](red-jackal.md#rum-revival) work until your side breaks. Then the surviving hires run home. If you are down or still across when the last surviving hire returns, the crew trades its loot for your return. Each player who died respawns aboard. If you make it back, you keep your remaining health.
- Every boarding loss forfeits loot, including on a successful escape. This affects the crew's packs, reserve hires, sea chest and secured prizes. Weapons, wearable kit, ammunition, planks and linen survive. An interrupted lift costs no loot.

## PG-Test morale checks

The director asked for a visible surrender on both knees with both hands up. The first pass uses the existing watch rig, a half-second hand raise and a 0.9 second descent. The stance lasts while the ship remains surrendered. It changes no morale, damage or loot rules.

Run `-solo -moraleTest -patrolBoard S2` for a Spanish ship and `-solo -moraleTest -classicPatrol` for the British practice brig. Watch for the transition from a raised musket and from standing. The graphical test measures both knees, wrists and fingers on the visible models and saves the player's view and a close view. The corresponding calls require the fleet voice work on `codex/fleet-calls`.

Start with `-solo -moraleTest -classicPatrol -moraleBars`. This stages casualties and checks surrender, unarmed survivors, cheering and the start of looting. Add one of `-escape`, `-leftBehind` or `-downed` to test a loss and the mixed-crate exemptions. For two players, replace `-solo` with the [server and client options](shared-voyages.md#repeatable-checks) and use the same scenario flags on all three processes. Single-plank regression fixtures below isolate the original geometry. Player orders to board on a T1 are always rejected.

Historical single-plank stills · [Steps and stowed plank](boarding-steps.png) · [Captain and hire](boarding-pair.png) · [Crossing under fire](boarding-crossing.png)

## Melee feedback

Run `-solo -boardingDrill`. Press **G** to board. Draw the cutlass with **5** or the musket with **4**. Left click to cut or thrust. Try a cut just out of reach, then step in. Tap right click with the cutlass to parry or keep holding to guard. Listen for the sweep through air, the ring against a guard and the thud on an exposed side.

Open **Settings** before sailing or **Adjust** while paused. **Display** includes camera kick. **Melee** controls hitstop, directional reactions, knockback and input buffering. **Effects** includes block and parry sparks, blade trails and blood. **Melee sounds** controls flesh, blade and miss separately. All start on each launch. In co-op, start the server with `-noMeleeKnockback` to disable movement from hits for everyone. Other switches are personal. Use matching builds.

The moving tip leaves a silver trail for 110 ms during cuts and bayonet thrusts, including misses. A confirmed block throws gold sparks for 170 ms. A timed parry gives a stronger 230 ms burst. Simply holding a guard produces no sparks. Both effects follow the crew and their opponents, and work independently of hitstop and sound.

**Blood and cuts** controls the melee spray and the wounds on enemy sailors. Cutlasses open angled cuts and bayonets leave smaller punctures. Blood runs down the cloth, then darkens. A guarded blow makes no new wound. Bleeding is cosmetic and does no extra damage. **Directional reactions** makes the defender bend toward the side you hit, with a deeper stagger for low blows. Knockback moves their feet independently.

Use matching protocol 46 builds for co-op. The server shares anchor state and three four-byte blade marks per enemy. A stock blow has its own stagger and shove. It leaves no cut and triggers no blade trail. Run `-boardingTest -meleeTest` on a server and two clients to check that the cuts remain on fallen defenders on both screens.

The director requested 50–100 ms of hitstop and a 150 ms buffer. First tuning holds the weapon at contact for 75 ms on flesh or 55 ms on steel. The sailing clock, aim, damage and attack timings keep running. A surviving target can move up to 24 cm over 140 ms, limited by obstacles. The last valid cut, thrust or parry pressed during the final 150 ms of recovery starts when ready. Changing weapons or opening a menu clears the queue. Aimed shots and reloads never queue.

Try an early second click while stepping after the first cut. Judge whether the pause makes contact easier to see and whether there is enough room to follow up. Compare with hitstop and knockback off one at a time.

## Tactical boarding

For a guard practice run use `-solo -boardingDrill`. Draw the service musket with **4**. Hold right click to aim, fire once with left click and keep holding right click to guard with the empty musket. **R** lowers the guard to reload. Draw the cutlass with **5** and hold right click to stay in guard after a single parry attempt.

![First-person musket-butt strike as a hired sailor attacks with a cutlass beside the rail](boarding-stock.jpg)

In this PG-Test run, the defender guarded the blow and went from 30 HP to 19 HP. The capture uses the gameplay camera with scripted player input.

With two hires, follow the first wave. While you stay aboard, the hires guard the entry and engage threats nearby. When any player reaches the far deck, they advance with that player. They favour different opponents, help a threatened ally, and try to leave a lane in front of a drawn, loaded firearm. At 35 health or less a hire looks for a position behind a nearby ally, but can still strike when cornered. A successful cut trains the existing Sailor skill, which shortens the wait between guards. No new orders are needed.

A drawn cutlass can deflect one frontal thrust or musket-butt strike. The first timing allows 0.06 seconds to raise the blade and 0.32 seconds of protection. A miss takes 0.78 seconds to recover from the start of the move. A successful parry lets you swing again after 0.1 seconds, while the defender recoils. You can also sidestep after the thrust begins. A parry cannot stop a musket ball.

Watch a hire and a defender trade blows. Hires mix a diagonal cut, a rising backhand and an overhead chop. Defenders use a high thrust or a quicker low jab. Both sides can step off the attack line, face the opponent while circling and step back in after a miss. A sailor penned against a cannon may have no room to dodge. A step only saves them if the weapon actually misses.

After the first volley some defenders charge with fixed bayonets while others break away to load. A defender needs 12 seconds clear to finish a cartridge. Close in before the rammer goes home to make them switch back to melee. If you hang back, watch for the musket coming up again. A crewmate in the line of fire makes the shooter hold the shot.

The director chose 25% less damage from frontal melee hits during held guard, with full damage from flanks, behind and gunfire. The same rule covers hires and watchmen. The first tuning uses the parry's 60° half-angle and rounds to whole HP. A 35-point thrust deals 26. Guard drops during attacks, reloads and station work. A loaded musket can aim. An empty one can guard.

Fighters still circle a raised guard, but they pause between steps and can hold their position after a swing. Defenders prefer about 1.83 m for the bayonet. Crowd them and watch the barrel turn sideways as they bring the butt forward. The first tuning switches at 1.42 m for both players and defenders. A defender takes 0.44 seconds to deliver the blow. You can still step clear after the windup starts.

The director chose a nonlethal 15 damage with a minimum of 1 HP, separation on contact and a short stagger. In open space the attacker steps back 19 cm and the target moves back 34 cm over 0.28 seconds. A frontal guard reduces this to 11 damage, 14 cm and 0.18 seconds for the target. A timed cutlass parry stops all three effects. Rails, guns and other sailors can limit the movement. Try a close hit and a follow-up thrust with **4** in the guard drill, then use **5** to try parrying the stock.

The cutlass posture adapts the [Royal Navy training manual's first guard, p. 304](https://mail.whalesite.org/anthology/1870_Boys_Manual_Pages.htm#:~:text=the%20cutting%20practice). The stock and hands draw on the [1764 British manual exercise, p. 9](https://cdn.muzzleloadingforum.com/attach/299/299589-DrillManualOf1764-2167044R.pdf#page=9) and [McClellan's middle guard, plate V](https://49thohio.com/wp-content/uploads/2014/07/McClellanBayonetExercise.pdf#page=22). These later drills are references for the animation. The shorter steps, mirrored sword hand on the hires and clearance around guns are adaptations for this deck.

## Handoff

The director chose a tactical landing, a wounded hire withdrawing behind an ally, one hand for a minor leak, both for serious flooding and a timed right-click cutlass parry. The 35 HP retreat threshold, flooding thresholds, guard timing and engagement distances are first-pass tuning. The crossing needs a clear lane. A player standing across the entire passage can still stop traffic. Try stopping on one edge of the plank, stepping onto the far deck, then dodging or parrying the first bayonet. Judge whether the crew leaves you enough room to join the fight.

Windows solo checks covered traffic, delayed orders, three watch sizes, a paired crossing, parry timing and three fights with normal damage. Two local clients agreed on both boarding routes and saw the cutlass guard on a headless Windows player. A late order used to leave the captain behind a gunner. The captain now chooses a side on the open stern. Use matching builds on all participants. Native server builds and internet latency are untested.

The director set a minimum of one living hire. The one-hire order uses the same rack interaction and automatic guidance as the earlier captain-only version. The server records the captain's chosen rack so observers see the same assignments on both chains and both sides of the plank. Use matching protocol 46 clients and server. Regular voyages still start without hires. The weather deck opens when the plank lands. Victory opens the stairs to the [cargo hold](cargo.md). Players can then carry loot without help.

The first deck view put the plank behind the shrouds. Moving the racks forward cleared the crossing. The director wanted a wider zone of fire and a pause to kneel and aim before the countercharge. The first volley can begin 0.55 seconds after the crossing starts. The first defenders start standing at 2.26 seconds and take 0.57 seconds to rise. The stagger and the bayonet wind-up give the captain a chance to follow the first sailor. The director can judge that window in the drill. These timings, the reach limit and using **G** again for recall are initial tuning choices.

The director approved the quicker two-sailor carry for either pair. Both chains fly in a single 2.08-second cast. The lift, carry and push take 2.96 seconds. The single 2.53 m plank lies across the deck, tilts 52° to pass the mast and follows the slope to the enemy deck on landing. The steps at both rails are permanent. The narrower stairs lead down to the hold.

## Repeatable checks

Use `-solo -meleeTest -mute -deckSounds` in a graphical player to check the buffer boundary, interruption, directional strikes, guard contact, knockback, sound routing, sparks, trails and recovery. Run `-cutlassTest -meleeTest` on a server and two clients for a buffered return cut, shared guard checks and trails on both players' screens. Repeat with `-musketTest -meleeTest` for the spent musket guard and bayonet trail.

Living crew give each other room when approaching the racks, carrying the plank, fighting and delivering cargo. The two porters keep opposite lanes on the bridge and stairs. Sailors look ahead and steer around occupied routes. Idle hires step aside for an approaching player. Hires can change sides on the plank and keep that offset if called back midway. Leave a gap if you block the whole width. The server checks body positions and movement between ticks. A musket, hand or coat can still touch another character during an animation.

Run `-solo -trafficTest -spacingTest` to check a stationary player in the way, an approaching captain, a guard passing a crewmate and a blocked plank in both directions. It also checks split targets, the landing, retreat, a parried thrust, a dodge, an unguarded hit and both levels of flooding response.

The same check exercises a dodge by each side, breaking off a reload, restarting it, a blocked barrel and firing one round. Run `-solo -wardrobeStudy -handStudy` to check the wrists through each attack and the handoff from loading to a bayonet charge.

Run `-solo -tacticsTest -spacingTest` for a fight without staged kills. Add `-heavy` or `-brigantine` for the two larger crews. The automated captain follows the hires, closes and cuts without parrying. Both victory and defeat count as completed fights. Check the outcome and remaining health in the player log.

Add `-spacingTest` to a solo drill or the local server to check the distance between living sailors each simulation tick. Run it with `-boardingTest`, `-grappleTest`, `-lootTest` or `-salvageTest`. The check uses the gunner’s position beside the barrel while reloading. It reports the closest approaches in metres and fails if the 0.64 m spacing falls short by more than 1 cm.

- Run `-solo -grappleTest` to check the hatch opening, both sets of steps, the shared plank footprint, carrier and plank clearance, rack reach, the minimum crew requirement, a paired crossing, a sinking target, the helm order with two hires, a leak and return to duty, cannon access and the three moving ship sizes.
- Run `-solo -boardingTest` for the starboard and port sequences. Also run `-boardingTest` on a fresh server and two clients. The test stages the ships, uses the live combat rules, then stages the last casualties to test both results, ransom and cast-off. It checks the perimeter, musket fire, rise and charge. The graphical client checks that the same plank returns to the deck and deploys to port. It saves gameplay views under Builds.
- Run `-solo -pairedBoardingTest` for the captain and one hire. Run `-pairedBoardingTest` on a fresh server and two clients for the captain and observer. The tests verify one synchronized cast, assignment to opposite handles, four visible hand positions, and control on landing. Set `-forwardRack` or `-portBoarding` on all participants to change the starting rack or side. The old `-soloBoardingTest` flag also runs the paired test. Add `-boardingClip` to either offline test for a 24 fps recording with a raw audio mix in its working directory.

Both boarding drills passed in Windows singleplayer and with two graphical clients on a local headless Windows player. The co-op run caught a delay between the observer's view of the captain and the carried plank. The captain and plank now use the same position sample throughout the lift. The port interruption, moving targets, flooding, crew, cutlass and gun watch checks passed. The paired drill starts at the aft starboard rack. Either rack works in a voyage. Native dedicated builds, other platforms and internet latency remain untested.

## Assets

The racks, chain links, grapples, footrests, board and handhold are original runtime geometry. The crew and weapons reuse the project's rigs, muskets and cutlasses. The player mesh stays readable so the game can extract the first-person arms from the same model and keep the sleeves and finger poses. Chain, plank and wordless cheer effects were generated for Pirate Game with OpenAI Sound and converted to mono 24 kHz WAV. No third-party recordings were incorporated. These game assets follow the project's distribution terms.
