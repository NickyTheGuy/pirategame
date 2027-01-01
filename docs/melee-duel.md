# Red Jackal duel

Try one service cutlass against a British regular with a fixed bayonet. The duel starts between the two aft guns on the Jackal. The ship still rolls. The captain can retreat to the stern steps or press the regular as far as the mast.

## Play PG-Test

Launch the Windows player with `-solo -duelDrill`. Click inside the window to capture the mouse. Face the regular and press **F** to watch the first thrust. Moving or using a combat action also starts the bout. Press **R** to stage the same opening again, even after a defeat.

| Control | Action |
| --- | --- |
| Mouse and WASD | Aim and move. Walking in any direction or sprinting sideways preserves the cut or return. |
| Shift + W or S + left mouse | Attack during a forward or backward sprint to thrust. Diagonals count. Sprinting alone never attacks. Changing direction after pressing attack keeps the chosen technique. |
| Left click | Tap to cut. Hold for 0.25 seconds to prepare a heavy strike and release to swing. Full charge takes 0.60 seconds. Aim high for a chop. |
| Right click | Tap to parry. Hold for guard. After a parry, close the gap and tap attack for a riposte. |
| Left Alt with WASD | Step in the chosen direction. Without a direction the upper body dips. A blocked step can still take a hit. |
| Left Ctrl and Shift | Hold Ctrl to crouch or Shift to sprint. |
| Esc | Open the menu. Settings includes the bindings and feedback controls. Solo pauses. The server keeps running in co-op. |

Guard or evade during wind-up to abandon an attack. Once acceleration starts the weapon follows through. There are no offensive feints. A fresh press is required to attack again. A narrow turquoise bar shows spent stamina recovering. A warning appears when posture is low. The regular shows his condition through movement and wounds.

**Try three resets.** Hold guard early. Then try tapping guard as the point starts forward. On the third try, step aside and close before the regular can turn the stock. Compare a step beside the gun with a step in the open. For an offline timing comparison, add `-duelParryMs 140` to shorten the normal 180 ms parry. Values are clamped to 100–300 ms. The emergency cancel remains 100 ms.

## Two players

Use `-duelDrill` on the server and both clients. The server assigns the first player the cutlass. The second views the exchange from out of the way and can look around. The active player presses **R** to swap roles and reset. If that player leaves, the remaining player gets a fresh bout. A replacement observes the current round.

The server owns movement, timing, the regular, damage and reset. Solo uses the same simulation. Use drill revision 4202 on every peer. The standard voyage uses protocol 58. The drill has fixed equipment and no station, inventory, firing, hiring, grapple or reward actions. Close the player and restart without the drill flags for ordinary boarding. Start a matching ordinary server for regular co-op.

## Close quarters

Try holding forward, then repeat while crouched. The stock still cannot kill. The regular aims at your stance when he starts the blow, steps back or angles around an obstacle, and shortens his next jab if you follow. You can still duck a committed high attack. After a wound he may brace at the height you attacked. A cut that bounces off the musket gives him time to answer.

A parry briefly shows when to move inside cutlass range. Try an ordinary strafe and then an Alt step late in the same thrust. The step escapes faster but costs stamina. Changing to guard or stepping during preparation still cancels the attack. An exhausted hold needs fresh input to force a swing.

In co-op, the server adds up to 100 ms to the regular's wind-up for round trips above 75 ms. The server samples the captain's connection before committing. Both players see the same attack. Contact time never moves after the attack begins. The normal and emergency parry windows remain 180 and 100 ms.

## Repeated attacks

Watch the preparation and recovery on successive blows. Both fighters cycle through a regular, compact and wider motion. The target's flinch varies with the attack. The observer and the duelist use the same blow count. During the active strike, the weapon follows the original contact path. Reach, timing, damage, stamina and knockback stay the same. Resetting the duel restores the same first attack for timing practice.

## Verification

| Launch options | Check |
| --- | --- |
| `-solo -duelTest` | Exercise cut and thrust selection, timing, stale inputs, charge cost, posture, stock, obstacles and resets. Then run guard, parry and victory, sidestep and defeat. |
| `-solo -duelTest -duelClip` | Use a graphical player with audio. Capture the second exchange at 25 fps in Builds/Film and the listener mix in the working directory. |
| `-duelTest` | Supply the flag on a fresh server and two clients. Check both clients report the same sequence, health and role swaps. The observer saves camera views when graphics are enabled. |
| `-duelTest -duelReconnect` | Start two clients on a fresh server. Once the first client exits on charge, connect a third. Check both remaining clients report the same captain and health. |

Run [cutlass](cutlasses.md), [musket](muskets.md), [boarding](boarding.md) and [crouch](red-jackal.md) checks separately with all duel flags removed. Use a fresh process for each case.

## Review boundary

The director chose a cutlass versus bayonet duel with defensive cancellation and no feints. The trial uses a shared grip path, simple body regions, deck obstacle approximations, and one regular who can brace and give ground. Timing, reach, stamina, damage and the length of that opening are provisional. The combat director should judge the first thrust and counter before wider boarding work. Additional weapons, groups, locks, executions, progression and replacement of regular boarding are outside this drill.
