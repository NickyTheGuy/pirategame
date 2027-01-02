# Masts and sails

## Bring down a mast

Aim a cannon at exposed timber above the rail. Four direct hits on the same mast take it down. Each round leaves a pocket and torn fibres where it strikes. The first hit also starts a thin crack at the breaking point. On the second hit that crack branches along the grain. The third opens a deep split with raised splinters. High and low hits count equally. On the fourth hit, the mast always snaps 2.35 metres above its own deck. Marks below the break stay on the stump. Higher marks travel with the falling wood. The upper section carries its yards and remaining canvas over the side. Watch for the splash along the spar as it enters the waves.

Every mast and every sail has independent health. A cannonball striking cloth tears only that sail. A ball hitting the mast damages its support. Shots can pass above the break immediately. The splintered stump stays on deck and still stops shots. The falling timber cannot injure sailors or open a leak.

Enemy masts stay down until the ship is replaced. The other masts keep drawing. Once every working sail is out, the usual [boarding requirements](boarding.md) apply. A dismasted enemy can still fire while the escorts sail on.

## Rebuild at the stump

Hold **Tab** to check the masts and their sails. After one, two and three hits a player mast leans and supplies 80%, 60% and 40% of its normal drive. Each sail loses a quarter of its own power per hit. When all fitted sails are out, use the helm and sail setting for a slow crawl at 10% drive.

Stand on deck within 2.5 metres of the damaged mast and hold **R**. The crew draws supplies from the ship's stores.

| Work | Time | Cost |
| --- | --- | --- |
| Straighten a standing mast | 4 seconds | 1 plank |
| Rebuild at the stump | 3 stages of 6 seconds | 2 planks per stage |
| Restore one sail | 4 seconds | 1 linen |

Leaving saves each completed stage. An unfinished stage costs nothing and starts over next time. Multiple crewmates share the same job. Once the third stage is finished the new mast stands bare, with each of its sails at zero health. Keep holding **R** to restore them one at a time. Move to the next mast to mend its sails.

## PG-Test

Use matching voyage protocol 62 builds. The server stores the height and side of up to four hits on each mast. Those positions travel with the ship snapshot, so arrivals during a fight see the same damage. The separate duel is unchanged.

* `-solo -fleetTest` checks four impacts, interrupted work, supply shortages, bare rig drive, individual sails, escort movement and replacement. The graphical run captures the same view at each hit, then the fall, splash, stump and rebuild.
* Run a private server and two clients with `-fleetTest` to check shared damage, rebuild stages and costs.
* `-solo -warshipTest` checks the fitted naval rigs. `-solo -fleetService` checks the larger player ships.
