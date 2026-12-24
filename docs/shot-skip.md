# One skip for grazing round shot

The director approved one real skip for a fast, shallow shot. The shot can then hit a ship or sink. The server and solo simulation use the moving wave under the ball. A low fan marks the skip, and the final hit or splash has its own effect. Only the terminal collision may cause damage. Leaving the gun and reloading do not interrupt the flight.

The initial thresholds are 20 m/s relative to the surface and up to 8° from the local tangent. A skip retains 76% of tangential speed and returns 68% of normal speed, with a small minimum lift. These are gameplay tuning choices for the director to judge. The simulation keeps the existing damage rules, authority and reload.

## Try it

Take a cannon with **E**, aim just above the water and left click as a wave falls away. Look for a short fan before the second splash or a hit on the far hull. Try a steep miss, leave during reload and take the cannon again. Roll and spread make the grazing angle intermittent.

- In Unity, run **Pirate Game → Checks → Gunnery**. The checks include cold starts below water, slow and steep misses, two arcs, a post-skip hit within one tick, multiple time steps, reload and reuse.
- Launch a fresh player with `-solo -skipTest`. The test searches across the spread cone and fires normally. The graphical run saves `Builds/SkipFan.png` and `Builds/SkipLanding.png`. A narrow firing window can require several reloads.
- For co-op, run a fresh dedicated server and two clients with `-connect 127.0.0.1 -skipTest`. Compare both logs for the same shot, times, positions and final hit. For the separate `-cannonTest` regression, start a new server with `-mooredDrill` as described in [the ship checks](red-jackal.md).

## Review

Branch `codex/shot-skip` starts at `04ae923` and works independently of `codex/living-ocean`. With both, the contact uses the new wind waves. The original protocol 11 carried the intermediate contact through the final hit. The [Phase 3 build](first-battle.md#phase-3) uses matching protocol 14 server and client builds. After a skip, the ball can still travel up to 4 m underwater when it next enters the sea.

Unity 6000.7.1f1 on Apple silicon passed the gunnery checks. Combined local tests covered splash and wood after one skip, normal cannon use, a broadside and clients agreeing on impact order. The director owns final feel. No placeholder assets or new controls. Windows and high-latency multiplayer remain unverified.
