# Bow entry and deck spray

The director approved the hull weight in the first turn, then asked for a clearer split at the bow, more spray and water landing on deck. The updated effects leave the approved motion unchanged.

[See the bow at the waterline](bow-entry.png) · [See the wash from the deck](deck-spray.png)

See [Caribbean fleet](caribbean-fleet.md) for the current hull profiles, dry interiors, bow pressure and contact foam.

## Try it

Take the wheel of the Jackal, raise full sail and orbit to see the forward quarter. Turn across several crests. Each shoulder throws a different amount of water as it enters the wave. Furl and coast to see the foam die back. Walk forward near the hatch and look between the forward guns. On a deep entry, spray clears the bulwark, falls onto the planks and drains away. Repeat under a different heading.

## What is shared

The authority integrates buoyancy over nine sections of the player hull. Separate vertical, pitch and roll responses account for hull length, speed, turning and flooding. Patrol ships use six samples and a delayed response reconstructed from the replicated course so gun sights can query a future position. These are approximations of displacement and inertia.

Players stay in ship coordinates. Each client draws the split, foam, droplets and wash from the shared motion and sea time. Water crossing the rail is cosmetic. It cannot open a hole, fill the bilge, move a player or change a gun's aim. Spray over the planks is limited to the crew's ship. Nearby patrols show the exterior split and spray.

## How far does a wake last?

The director asked for broken white water from the point of contact, a softer falloff and a predominantly V-shaped wake. The trailing arms start at the shoulders. Where the two streams converge behind the stern, the texture settles to a narrow glassy ribbon with small eddies and light froth. See [three aerial sailing references](living-ocean.md#sailing-wake-references) for the shape and breakup at different viewing distances. Compare [three sail settings and a turn](wake-track.png), then coast to rest in play. Old arms keep spreading and decay at their original rate. A new speed only affects newly disturbed water.

### Measurements and limits

- A 13 m vessel travelling at 3.25 m/s produced an acoustic wake about 10 m wide two to three hull lengths astern. This gives a sampling range of 26–39 m, about 8–12 seconds after passage. The measurement was below the surface and did not establish where visible foam ended. [Marmorino and Trump, 1996](https://journals.ametsoc.org/view/journals/atot/13/2/1520-0426_1996_013_0507_pssama_2_0_co_2.xml)
- Measurements of natural breaking waves gave area-weighted foam decay times of 1.4–4.8 seconds across four observation periods. We borrow this range for bubbles at the surface. A ship can keep making new bubbles as the older ones disperse. [Callaghan and colleagues, 2012](https://agupubs.onlinelibrary.wiley.com/doi/10.1029/2012JC008147)
- Width, draft and speed squared enter a published ship force estimate. The field study found no significant general relationship between that estimate and wake duration. Wind, hull form and sea conditions matter. [Chalmers study, methods](https://research.chalmers.se/publication/536825/file/536825_Fulltext.pdf#page=40) and [limitations](https://research.chalmers.se/publication/536825/file/536825_Fulltext.pdf#page=56)

The studies above give no measured sailboat table for visible foam lifetime by hull and speed. The following curve is a game estimate. The photo guides the look and supplies no distance calibration.

### Curve in SurfaceWaves.Decay

Use speed through the game sea V in m/s, beam B and hull length L in metres. The Jackal uses its raked waterline. Fitted hulls use their listed dimensions. The normalized square root of the force estimate uses length as a proxy for draft. The constants 1.2 and 1.8 are visual tuning choices.

```text
load = (V / 9) × sqrt((B / 5.7) × (L / 18))
foam seconds = 1.4 + 3.4 × (1 − exp(−1.2 × load))
trace seconds = 1.8 × foam seconds
fraction left = exp(−age / seconds)
```

The table gives the time and distance to about 5% remaining at constant speed, before spreading. It uses the distance sailed in three decay times for each layer. The crest itself also travels outward and forward. These are scales for the diminishing signal. Lighting, spreading and background waves change how far a player actually sees it.

| Example | L × B (m) | m/s | knots | Foam (s) | Foam (m) | Faint trace (m) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 13 m example | 13.00 × 4.35 | 3.25 | 6.3 | 7.0 | 23 | 41 |
| Jackal | 17.81 × 5.70 | 2.25 | 4.4 | 6.8 | 15 | 28 |
| Jackal | 17.81 × 5.70 | 4.50 | 8.7 | 8.8 | 40 | 71 |
| Jackal | 17.81 × 5.70 | 7.20 | 14.0 | 10.5 | 75 | 136 |
| Jackal | 17.81 × 5.70 | 9.00 | 17.5 | 11.3 | 102 | 183 |
| Jackal | 17.81 × 5.70 | 10.35 | 20.1 | 11.8 | 122 | 220 |
| Tier 2 | 21.00 × 6.06 | 10.80 | 21.0 | 12.3 | 133 | 240 |
| Tier 6 | 34.80 × 10.24 | 7.00 | 13.6 | 12.6 | 88 | 159 |
| Tier 9 | 52.40 × 13.04 | 6.50 | 12.6 | 13.3 | 87 | 156 |

The arms start close to the Kelvin half-angle of 19.47°. The apparent angle narrows in the high-speed regime, following the trend observed by [Rabaud and Moisy](https://arxiv.org/abs/1304.2653). For a gentle transition, the game blends 55% toward the high-speed approximation once the length Froude number exceeds 0.51. Each arm travels normal to its crest at V times the sine of that angle. The centre track is shed at the stern and stays behind as the ship turns.

The near field resolves interacting waves every 25 cm at 30 Hz. A second 768 m square field follows all seven ships' tracks in sea coordinates at 8 Hz. Each sample carries the decay rates it was born with. Crest momentum travels with its density. At crossings, arriving crests mix and a newly emitted crest can replace a weaker one. The centre track spreads more slowly. There is no new stern trail below 0.25 m/s. Above that, brightness builds smoothly with V / sqrt(9.81 × L) and levels off by 0.42. The far trail is cosmetic and fades out before the edge of the field. It does not extend collision, buoyancy or the multiplayer snapshot.

## Checks and limits

`-solo -helmTest -classicPatrol` exercises steering, hull entry, time-step convergence and the original rudders. Try `-anchorTest` with the same options, and `-helmTest` on two clients with a dedicated server to check crew handoff. The regular patrol fixture also fails its centred rudder contact on ship 3 on unchanged main. The cause remains open for the patrol team. The classic helm and anchor checks, broadside drill and local two-client helm handoff passed. Halving the physics step changed heave by at most 0.017 m in the twelve-second run. The classic patrol test also checks that increasing speed or hull size increases foam lifetime and that the residual trace outlasts the foam.

The wind controls are an independent change. With both branches present, run `-solo -windTest -wakeStudy` to capture the Jackal from the bow, astern and overhead at full, half and quarter sail, then after steering into a turn. The combined Mac preview uses both. Use `-solo -windTest -windFilm -windDeck` for the eight-second helm and deck clips. Inspect the hatch, planks and cannon beds as a crest crosses the hull. These visual checks use the Jackal. In rough seas, crests inside the hull used to leave black patches across the deck on Metal. The water shader now discards those pixels before shading. Across 192 deck frames the maximum count of near-black pixels in a frame dropped from 327,606 to two. The 192 helm frames contained none. The scan counts pixels with all three 8-bit colour channels below four. Other fitted ships use their own rail width and forecastle height and still need a visual pass under heavy spray. No placeholder assets or outstanding decisions.
