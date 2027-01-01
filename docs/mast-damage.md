# Damageable masts

## Take down a mast

At the port practice target, aim for exposed wood above the rail and below the canvas. Hit the same upright twice. The first hit splits it. The second carries that mast, its yards and its remaining sails overboard. Watch the other mast keep drawing. The ship can still shoot and a mast hit alone cannot sink it.

Try a shot through the empty space. The crew cannot raise a destroyed mast at sea. A replacement ship arrives fully rigged. Ordinary torn sails on surviving masts keep their existing repair timers. The director chose to have escorts sail past a fully dismasted ship and keep fighting, even while the crew boards it. The disabled ship can still fire if you cross its guns.

For boarding, disable the other working sails or take down their masts too. The usual [crew, tier and approach requirements](boarding.md) still apply. Some large vessels share a damage group between main and mizzen. Losing just one of those masts leaves the other working.

## Save your own rig

On pirate ships every mast stays attached. Its contribution to sail drive falls to 70% on the first hit and 40% on the second. Further strikes cannot tear it free. Existing damage to the cloth still reduces drive separately. Hold **Tab** to inspect the damaged rig.

Hold **R** on deck within 2.5 m of the cracked mast for four continuous seconds. One plank from the sea chest straightens it. Stepping away interrupts the repair. Two sailors working together use one plank. Keep holding to mend torn sails with linen. Damage stays aboard when switching ships.

## Decisions and checks

The director chose friendly masts that lean and keep drawing until repaired, and enemy masts that break after two hits and stay down until replacement. The angles, residual drive and cost of a brace are first-pass tuning. The director can judge whether one player has time to brace the mast and still get back to a gun.

Use matching voyage protocol 58 builds. The simulation owns the hits, propulsion and repairs. The falling wood is visual. It clears the shot path at the second impact and does not damage sailors. The separate duel is unchanged.

* `-solo -fleetTest` checks the classic rigs, interrupted repairs, loss of drive, passage through lost masts the boarding sail check and escorts passing a disabled flagship or middle ship. The graphical run captures the split, fall, remaining rig and friendly lean.
* Run a loopback server and two clients with `-fleetTest` for shared damage and a contested repair with linen and planks.
* `-solo -warshipTest` and `-solo -fleetService` cover the larger enemy and player rigs respectively.
