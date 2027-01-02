# Boarding

Everyone starts on the T1 Red Jackal. Boarding unlocks at T2, in solo and [shared voyages](shared-voyages.md). Choose the Black Kite in **B → Ships**, then hire four hands in **B → Crew**. With three hands you can work the fourth rack yourself.

To practise, launch with `-solo -boardingDrill -moraleBars`. The drill selects the T2 and supplies four hands beside a target. Use `-solo -pairedBoardingDrill -moraleBars` for three hires and a captain at a rack. The old `-soloBoardingDrill` shortcut runs the paired drill.

## Give the order

From T2 onward, you can board up to one tier above your own, your own tier or any lower tier. Check the actual ship tier in either navy.

Shoot down every working sail. British T1–T3 have four each. The furled bundle on the brigantine does not count. Every fitted sail has its own health. Four direct hits on a mast bring down all sails hanging from it. A single sail with even one hit left prevents the order. Both boarding drills start with the opposing sails already destroyed.

Each destroyed sail starts its own three-minute wait. After that, the enemy watch can mend one sail at a time, oldest loss first. A mend takes four seconds of work. If the first sail comes back while you are still shooting the others, you have to bring it down again. An accepted grapple pauses repairs until cast-off. The waiting clocks keep running. The player's mast repairs are unchanged.

If you have a full complement of carriers and stand squarely between two closely spaced guns, giving the order can include one short step inboard. This leaves room for the crew to pass on both sides of the rack. Moving cancels the step immediately. Your view stays under mouse control. When you take a handle yourself you stay on the lift.

Come alongside with the ships roughly parallel in either direction. Align the waists until the hooks glow. Press **G**. The crew casts the hooks, hauls the ships together and lays the planks. Each [plank](fleet-dock.md#arm-and-crew-your-ship) needs two carriers. With one fewer hire, release the wheel and stand beside the facing rack before giving the order. Losing a carrier during the lift interrupts the attempt.

Use four carriers for T2 to T4, six for T5 to T7 and eight for T8 to T9. The captain can fill one position. Both ships suspend cannon fire during boarding. Shot already in flight can still hit. Other patrol ships can fire. Assigned damage control hands keep working until the hold is dry. A carrier needed for repairs can delay the lift.

Defenders spread along both gun lanes as the hooks fly. They drop to one knee and cover the two chains. The first pirate stepping onto the crossing triggers a staggered volley. The defenders commit to their aim just before firing, so a moving pirate can dodge. The [enemy watch](enemy-watch.md) draws role-specific blades and axes at close range. Riflemen keep the bayonet on their muskets. The second fighter looks for a flank. Surplus defenders hold back, riflemen look for a clear line and the captain commits when the line thins or the fight reaches them. If the boarding party retreats, they hold the entry.

## Morale

- Both sides start at 100. Only a casualty costs morale. A captain counts twice. For this playtest each side breaks at 60% of its initial standing party, rounded up. The pirate party includes human players and hired boarders. A rescued sailor can fall again. Use `-moraleBars` on the player for two test gauges during the crossing.
- When the enemy breaks, surviving defenders stow their weapons, raise both open hands and settle onto both knees. A shooter already on one knee draws the front boot back without standing up. Fallen sailors stay down. Hired boarders start collecting [prizes](cargo.md) four seconds after victory. That victory can also come from [controlling the main deck](fleet-dock.md) or defeating the entire watch. Press **G** to recall the crew. Walk back while they finish carrying their loads.
- [Rum rescues](red-jackal.md#rum-revival) work until your side breaks. Then the surviving hires run home. If you are down or still across when the last surviving hire returns, the crew trades its loot for your return. Each player who died respawns aboard. If you make it back, you keep your remaining health.
- Every boarding loss forfeits loot, including on a successful escape. This affects the crew's packs, reserve hires, sea chest and secured prizes. Weapons, wearable kit, ammunition, planks and linen survive. An interrupted lift costs no loot.

## PG-Test morale checks

The director asked for a visible surrender on both knees with both hands up. The first pass uses the existing watch rig, a half-second hand raise and a 0.9 second descent. The stance lasts while the ship remains surrendered. It changes no morale, damage or loot rules.

Run `-solo -moraleTest -patrolBoard S2` for a Spanish ship and `-solo -moraleTest -classicPatrol` for the British practice brig. Watch for the transition from a raised musket and from standing. The graphical test measures both knees, wrists and fingers on the visible models and saves the player's view and a close view.

Start with `-solo -moraleTest -classicPatrol -moraleBars`. This stages casualties and checks surrender, unarmed survivors, cheering and the start of looting. Add one of `-escape`, `-leftBehind` or `-downed` to test a loss and the mixed-crate exemptions. For two players, replace `-solo` with the [server and client options](shared-voyages.md#repeatable-checks) and use the same scenario flags on all three processes. Single-plank regression fixtures below isolate the original geometry. Player orders to board on a T1 are always rejected.

Historical single-plank stills · [Steps and stowed plank](boarding-steps.png) · [Captain and hire](boarding-pair.png) · [Crossing under fire](boarding-crossing.png)

## Melee feedback

Run `-solo -boardingDrill`. Press **G** to board. Draw the cutlass with **5** or the musket with **4**. Left click to cut or thrust. Try a cut just out of reach, then step in. Tap right click with the cutlass to parry or keep holding to guard. Listen for the sweep through air, the ring against a guard and the thud on an exposed side.

Open **Settings** before sailing or while paused for camera kick, blade trails and blood. During a voyage, **Shift+D** opens [Developer Options](wind-and-sea.md). **Combat** controls the cannon guide, hitstop, knockback, directional reactions and sparks. **Sound** controls flesh hits, blade clashes and misses separately. **Performance** toggles the 150 ms melee buffer and the local FPS counter. The guide and counter start off. Feedback and input buffering start on. In co-op, start the server with `-noMeleeKnockback` to disable movement from hits for everyone. Other combat, sound and input switches are personal. Use matching builds.

Players, hires and the opposing watch use the [rehearsal](combat-moves.md) cuts, catches and two-handed motions on the boarding clock. The server chooses among three takes for the wind-up and return. Running or strafing keeps the same cut. The four player strokes, contact times, reach and damage are unchanged. The rehearsal's other moves remain in the browser.

The moving edge leaves a silver trail for 155 ms during cuts and bayonet thrusts, including misses. A confirmed block throws gold sparks for 170 ms. A timed parry gives a stronger 230 ms burst. Simply holding a guard produces no sparks. Both effects follow the crew and their opponents and work independently of hitstop and sound.

**Blood and cuts** controls the melee spray and visible wounds. Cutlasses open angled cuts and bayonets leave smaller punctures. A guarded blow or stock strike makes no new wound. Bleeding is cosmetic. Marks on hires and fellow players start with the confirmed hit and clear on return to full health. Late joiners see earlier wounds on the watch only. **Directional reactions** varies the lean toward the struck side. Knockback moves the feet independently.

Use matching protocol 60 builds for co-op. The server shares anchor state and three four-byte blade marks per enemy. A stock blow has its own stagger and shove. It leaves no cut and triggers no blade trail. Run `-boardingTest -meleeTest` on a server and two clients to check that the cuts remain on fallen defenders on both screens.

The director requested 50–100 ms of hitstop and a 150 ms buffer. First tuning holds the weapon at contact for 75 ms on flesh or 55 ms on steel. The sailing clock, aim, damage and attack timings keep running. A surviving target can move up to 24 cm over 140 ms, limited by obstacles. The last valid cut, thrust or parry pressed during the final 150 ms of recovery starts when ready. Changing weapons or opening a menu clears the queue. Aimed shots and reloads never queue.

Try an early second click while stepping after the first cut. Judge whether the pause makes contact easier to see and whether there is enough room to follow up. Compare with hitstop and knockback off one at a time.

## Tactical boarding

Try `-solo -patrolBoard B2` for a British heavy brig. Press **G**, draw with **5** and follow your hires. Watch the farther defenders when you break through. For the smallest Spanish ship, try `-solo -patrolBoard S1`.

The director chose aggressive pirate melee, British covering fire and a captain's guard in both navies. Healthy hires close to cutlass range, look for exposed loaders and cut as soon as they recover instead of finishing a circling step. They check the flanks while waiting for a player to cross. Wounded hires can still fall back. Spare hands on larger pirate ships watch the rails between treatment and repair jobs.

To climb to the quarterdeck, face the inside edge, move toward it and tap **Space** within about a stride. Use the same move from the upper side to vault down. Aim for clear planks beside the steps. A sailor who takes your landing during the jump forces you back. The outer rails still keep you aboard. The three original brigs also have centre steps. The T9 crew ship has a second rise to the command deck. Use the stairs when carrying cargo.

The captain draws a blade and guards the quarterdeck, or the stern on a flat deck. Two riflemen protect the captain. Each four-person watch uses its one rifleman and a swordsman, leaving the shipwright to meet the plank. The escorts shoot at exposed pirates and reload at their posts. They intercept pirates approaching the captain and return if the threat withdraws. Casualties can leave a post empty. Look up before crossing the waist. Sentries above can shoot down through gaps in the rail, and you can shoot back. Masts, barrels, crates and the rail itself can stop a round.

For a guard practice run use `-solo -boardingDrill`. Draw the service musket with **4**. Hold right click to aim, fire once with left click and keep holding right click to guard with the empty musket. **R** lowers the guard to reload. Draw the cutlass with **5** and hold right click to stay in guard after a single parry attempt.

![First-person musket-butt strike as a hired sailor attacks with a cutlass beside the rail](boarding-stock.jpg)

In this PG-Test run, the defender guarded the blow and went from 30 HP to 19 HP. The capture uses the gameplay camera with scripted player input.

With two hires, follow the first wave. While you stay aboard, the hires guard the entry and engage threats nearby. When any player reaches the far deck, they advance with that player. They favour different opponents, help a threatened ally, and try to leave a lane in front of a drawn, loaded firearm. At 35 health or less a hire looks for a position behind a nearby ally, but can still strike when cornered. A successful cut trains the existing Sailor skill, which shortens the wait between guards. No new orders are needed.

A drawn cutlass can deflect one frontal thrust or musket-butt strike. The first timing allows 0.06 seconds to raise the blade and 0.32 seconds of protection. A miss takes 0.78 seconds to recover from the start of the move. A successful parry lets you swing again after 0.1 seconds, while the defender recoils. You can also sidestep after the thrust begins. A parry cannot stop a musket ball.

Watch a hire and a defender trade blows. Hires mix a diagonal cut, a rising backhand and an overhead chop. Defenders use a high thrust or a quicker low jab. Both sides can step off the attack line, face the opponent while circling and step back in after a miss. A sailor penned against a cannon may have no room to dodge. A step only saves them if the weapon actually misses.

After the opening volley, the nearest British defenders engage each pirate. The others reload if there is room. A musket takes 12 seconds and a pistol takes 15. Charge a loader or take down the fighter covering them and the loader abandons the cartridge to fight. A clear shot lets a prepared defender fire again. A crewmate across the muzzle forces the shooter to hold fire and look for another angle. Spanish escorts use the same protection near their captain. The rest of the Spanish watch keeps its own rush and flank behavior.

First tuning starts a reload beyond 3.15 m, interrupts it at 2.65 m and brings the escorts into the fight within 5.5 m of the captain's post. The director can judge whether the reload gives an opening and whether the guard leaves enough room to reach the captain.

The director chose 25% less damage from frontal melee hits during held guard, with full damage from flanks, behind and gunfire. The same rule covers hires and watchmen. The first tuning uses the parry's 60° half-angle and rounds to whole HP. A 35-point thrust deals 26. Guard drops during attacks, reloads and station work. A loaded musket can aim. An empty one can guard.

Fighters still circle a raised guard, but they pause between steps and can hold their position after a swing. Defenders prefer about 1.83 m for the bayonet. Crowd them and watch the barrel turn sideways as they bring the butt forward. The first tuning switches at 1.42 m for both players and defenders. A defender takes 0.44 seconds to deliver the blow. You can still step clear after the windup starts.

The director chose a nonlethal 15 damage with a minimum of 1 HP, separation on contact and a short stagger. In open space the attacker steps back 19 cm and the target moves back 34 cm over 0.28 seconds. A frontal guard reduces this to 11 damage, 14 cm and 0.18 seconds for the target. A timed cutlass parry stops all three effects. Rails, guns and other sailors can limit the movement. Try a close hit and a follow-up thrust with **4** in the guard drill, then use **5** to try parrying the stock.

The cutlass posture adapts the [Royal Navy training manual's first guard, p. 304](https://mail.whalesite.org/anthology/1870_Boys_Manual_Pages.htm#:~:text=the%20cutting%20practice). The stock and hands draw on the [1764 British manual exercise, p. 9](https://cdn.muzzleloadingforum.com/attach/299/299589-DrillManualOf1764-2167044R.pdf#page=9) and [McClellan's middle guard, plate V](https://49thohio.com/wp-content/uploads/2014/07/McClellanBayonetExercise.pdf#page=22). These later drills are references for the animation. The shorter steps, mirrored sword hand on the hires and clearance around guns are adaptations for this deck.

## Handoff

The director chose a tactical landing, a wounded hire withdrawing behind an ally, one hand for a minor leak, both for serious flooding and a timed right-click cutlass parry. The 35 HP retreat threshold, flooding thresholds, guard timing and engagement distances are first-pass tuning. The crossing needs a clear lane. A player standing across the entire passage can still stop traffic. Try stopping on one edge of the plank, stepping onto the far deck, then dodging or parrying the first bayonet. Judge whether the crew leaves you enough room to join the fight.

Windows solo checks covered traffic, delayed orders, three watch sizes, a paired crossing, parry timing and three fights with normal damage. Two local clients agreed on both boarding routes and saw the cutlass guard on a headless Windows player. A late order used to leave the captain behind a gunner. The captain now chooses a side on the open stern. Use matching builds on all participants. Native server builds and internet latency are untested.

The original single-plank test uses one living hire and the captain. In a voyage the Black Kite needs three hires and the captain, or four hires. The server records the captain's chosen rack so observers see the same assignments on both chains and both sides of the plank. Use matching protocol 60 clients and server. Regular voyages still start without hires. The weather deck opens when the plank lands. Victory opens the stairs to the [cargo hold](cargo.md). Players can then carry loot without help.

The first deck view put the plank behind the shrouds. Moving the racks forward cleared the crossing. The director wanted a wider zone of fire and a pause to kneel and aim before the countercharge. The first volley can begin 0.55 seconds after the crossing starts. The first defenders start standing at 2.26 seconds and take 0.57 seconds to rise. The stagger and the bayonet wind-up give the captain a chance to follow the first sailor. The director can judge that window in the drill. These timings, the reach limit and using **G** again for recall are initial tuning choices.

The director approved the quicker two-sailor carry for either pair. Both chains fly in a single 2.08-second cast. The lift, carry and push take 2.96 seconds. The single 2.53 m plank lies across the deck, tilts 52° to pass the mast and follows the slope to the enemy deck on landing. The steps at both rails are permanent. The narrower stairs lead down to the hold.

## Repeatable checks

Run `-solo -boardingTest -bladeTest` in a graphical player or use `-boardingTest -bladeTest` on a server and two graphical clients. After the plank lands the test stages exchanges in the gun lanes. It checks the three player takes, crew and watch damage, the distance between each posed edge and the contact, sparks on steel, wound counts and a blunt stock strike. Add `-boardingClip` in solo for a 30 fps recording. Run plain `-boardingTest` separately for autonomous opponents, victory, retreat and defeat.

Use `-solo -meleeTest -mute -deckSounds` in a graphical player to check the buffer boundary, interruption, directional strikes, guard contact, knockback, sound routing, sparks, trails and recovery. Run `-cutlassTest -meleeTest` on a server and two clients for a buffered return cut, shared guard checks and trails on both players' screens. Repeat with `-musketTest -meleeTest` for the spent musket guard and bayonet trail.

Living crew give each other room when approaching the racks, carrying the plank, fighting and delivering cargo. The two porters keep opposite lanes on the bridge and stairs. Sailors look ahead and steer around occupied routes. Idle hires step aside for an approaching player. Hires can change sides on the plank and keep that offset if called back midway. Leave a gap if you block the whole width. The server checks body positions and movement between ticks. A musket, hand or coat can still touch another character during an animation.

Run `-solo -trafficTest -spacingTest` to check a stationary player in the way, an approaching captain, a guard passing a crewmate and a blocked plank in both directions. It also checks split targets, the landing, retreat, a parried thrust, a dodge, an unguarded hit and both levels of flooding response.

The same check exercises a dodge by each side, breaking off a reload, restarting it, a blocked barrel and firing one round. Run `-solo -wardrobeStudy -handStudy` to check the wrists through each attack and the handoff from loading to a bayonet charge.

Run `-solo -classicPatrol -tacticsTest -spacingTest` for a fight without staged kills. Add `-heavy` or `-brigantine` for the two larger crews. The automated captain follows the hires, closes and cuts without parrying. Both victory and defeat count as completed fights. Check the outcome and remaining health in the player log.

Run `-solo -classicPatrol -tacticsTest -lineTest` for the wheel steps and a controlled charge, interrupted reload, full restart, follow-up shot and loss of the front fighter. Repeat with `-heavy` and `-brigantine`. Run `-solo -tacticsTest -escortTest` for both guards and opening fire on all 18 ships. It checks clear shots in both directions, a crewmate blocking fire, reloads, moving quarterdecks, occupied landings, stair continuity and rail containment. Run `-boardingTest` on the dedicated server and both clients to watch the second player vault up and down during the victory drill.

Add `-spacingTest` to a solo drill or the local server to check the distance between living sailors each simulation tick. Run it with `-boardingTest`, `-grappleTest`, `-lootTest` or `-salvageTest`. The check uses the gunner’s position beside the barrel while reloading. It reports the closest approaches in metres and fails if the 0.64 m spacing falls short by more than 1 cm.

- Run `-solo -grappleTest` for the independent repair clocks and 16 approaches across both rails, including opposite headings and turns through north. It also checks the hatch, steps, plank clearance, minimum crew, paired crossing, sinking, helm order, flooding, cannon access and three moving ships. The Jackal must reject T3 before the drill switches to the Black Kite.
- Run `-solo -boardingTest -boardingClip -alignmentView` to record a continuous overhead view of the first approach with game audio. The first brig starts 18° off parallel.
- Run `-solo -classicPatrol -grappleTest` to check the hatch opening, both sets of steps, the shared plank footprint, carrier and plank clearance, rack reach, the minimum crew requirement, a paired crossing, a forced loss of the target, the helm order with two hires, a leak and return to duty, cannon access and the three moving ship sizes.
- Add `-boardingFlood` to `-boardingTest` in solo or on the server and both clients. Start with 57.5 litres and no open leak on the Jackal. Check the crew pumps to zero, the target holds its level through battle and recall, another hull keeps flooding and the target takes water again after release. Repeat separately with `-solo -boardingTest -repairPreview` for two hires sharing the hold while patching a live leak. The graphical `-solo -fleetBoard` check also covers a partial stroke at muster, a shipwright turning back on the plank and a spare hand pumping during combat.
- Run `-solo -boardingTest` for the starboard and port sequences. Also run `-boardingTest` on a fresh server and two clients. The test stages the ships, uses the live boarding and combat rules, then stages the last casualties to test both results, persistent casualties and cast-off. It checks the perimeter, musket fire, rise and charge. The graphical client checks that the same plank returns to the deck and deploys to port. It saves gameplay views under Builds.
- Run `-solo -pairedBoardingTest` for the captain and one hire. Run `-pairedBoardingTest` on a fresh server and two clients for the captain and observer. The tests verify one synchronized cast, assignment to opposite handles, four visible hand positions, and control on landing. Set `-forwardRack` or `-portBoarding` on all participants to change the starting rack or side. The old `-soloBoardingTest` flag also runs the paired test. Add `-boardingClip` to either offline test for a 24 fps recording with a raw audio mix in its working directory.

Add `-boardingSync` to both graphical clients in the paired test. Give each process its own working directory. Each client writes `PG-Test-boarding.csv` with a UTC timestamp, the received and displayed phase clocks, the plank position and the worst hand gap per frame. It skips the synchronous screenshots during this measurement. On the same computer, compare the two recordings at the same time and check the grip, carry and release. The test also checks that the displayed clock never runs backwards or passes the server, and that the plank follows the shared lift.

The server publishes the latest voyage state after physics. It sends the boarded patrol first, then the other patrols. Beyond 130 m, where the crew is hidden, it rotates through the watch while still sending each hull every update. On both clients the captain, hired hands, grapple and plank share a single animation sample. Only the server advances the order, including any pause to let someone step out of the way.

Until the plank lands, inputs include a four-byte timestamp. Crew updates echo one timestamp per sailor after accounting for time spent waiting on the server. Both fields are optional at the end of the existing messages. Clients use their own echo to shorten the smoothing delay by up to 40 ms, shown as `transitMs` in the trace. They never run past the server’s latest sample.

The clients send inputs even when standing still. If a client goes silent for 350 ms, the server limits that player's crew, fleet and gun snapshots to one refresh per second until inputs resume. Reliable orders and the other player's updates continue. To check recovery, run the paired drill with `-boardingSync -boardingStall`. The observer pauses for 3.3 seconds during the cast. Check for `slow=True` and then `slow=False` for client 2 on the server and a successful carry on both clients.

Both boarding drills passed in Windows singleplayer and with two graphical clients on a local headless Windows player. The co-op run caught a delay between the observer's view of the captain and the carried plank. The captain and plank now use the same position sample throughout the lift. The port interruption, moving targets, flooding, crew, cutlass and gun watch checks passed. The paired drill starts at the aft starboard rack. Either rack works in a voyage. Native dedicated builds, other platforms and internet latency remain untested.

## PG-Test cutlass crew

The director chose shoulder warning B and the existing 0.38 s contact. British and Spanish watch gunners with an actual cutlass and hired hands with a cutlass on the opposing deck share that guard and slash. The review copy carries three Generic clips in `PG-Test.gunner` beside the executable. Without this local asset the usual animation runs. No crew assets or motion downloads are included in Git. Animation generated with Uthana (uthana.com).

Try `-solo -patrolBoard B6 -matchBoard` and press G to grapple. The simulation still chooses travel, facing, hits and interruptions. The gunner's last two steps and right turn depend on the path taken. Hires retain their running gait and keep the sword in their right hand through other strokes. Blocks, parries, wounds, falls, other weapons and the player keep their usual motion systems.

For a repeatable crowded deck, run `-solo -boardingTest -bladeTest -crewCutTest -patrolBoard B6 -matchBoard`. After the plank lands, eight pairs trade cuts, then miss or check an attack. This stages the positions and orders. The ordinary strike resolvers determine damage. The test writes `PG-Test-crew.csv` and logs grip, planted ankle and edge errors for the sixteen fighters. Use the recording and baseline options below. The loopback tests use the single gunner or blade fixture.

For the automated comparison run `-solo -boardingTest -bladeTest -gunnerTest` from an empty results folder. The normal plank lands before the test positions the fighters. The existing strike test resolves the hit and miss. A cancelled wind-up, two different braking steps and a return to patrol follow. Add `-gunnerBaseline` to measure the existing playback. Use separate working directories for a loopback server and two clients with the same test flags and no `-solo`. Set `PG_TEST_REVISION` to the build revision for the CSV. For offscreen solo recording only, supply a local FFmpeg executable through `PG_TEST_FFMPEG` and add `-boardingClip`. The resulting silent review uses the gameplay camera.

## Assets

The racks, chain links, grapples, footrests, board and handhold are original runtime geometry. The crew and weapons reuse the project's rigs, muskets and cutlasses. The player mesh stays readable so the game can extract the first-person arms from the same model and keep the sleeves and finger poses. Chain and plank effects were generated for Pirate Game with OpenAI Sound and converted to mono 24 kHz WAV. The [crew voices](deck-audio.md#crew-voices) include separate pirate and British victory cheers. These game assets follow the project's distribution terms.

## Following below deck

Hired boarders follow the captain down open companionways. Give the leading sailor room at the lip. Nearby defenders can interrupt the descent. The [Voyage playtest notes](voyage-animation.md) cover steering, clearance and combat checks.
