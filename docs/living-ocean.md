# Water from the helm

The director chose turquoise crests, dark troughs, broken white foam and two curling wake edges that grow with speed. After reviewing the darker water, the director asked for a little more tropical colour. Sunlit wave faces and churn now lean greener while the troughs stay deep blue.

The first passes looked icy, reflected too much of the ships and lined up in rows. Five independently seeded Perlin layers bend the wind waves. Simplex noise shapes the cross chop and eddies, and cellular noise opens holes in the foam. A highlight on the lit face replaces the paired silver contours that blurred together in the first turn capture. Fast local currents pull threads of foam out of the wake.

![Full sail during the helm turn, showing glints, the hull shadow and the two wake edges](living-ocean.png)

## Sailing wake references

These three aerial photographs guide the silhouette and texture of a sailing wake. The creator credits and Getty Images links come from the supplied JPEG metadata. The project links to the photographs for study. No license to redistribute the images was supplied.

| Photograph | What to look for in play |
| --- | --- |
| [Grant V. Faint · Solo yacht from altitude · a0052-000593](https://www.gettyimages.com/detail/a0052-000593) | Two bright lines remain legible for several hull lengths. They thin into disconnected threads until individual flecks are hard to distinguish from sun glints. |
| [vuk8691 · Two classic Mediterranean sailboats · 2180623172](https://www.gettyimages.com/detail/2180623172) | Each boat leaves its own narrow V. The foam starts along the shoulders and trails either side of a dark, comparatively smooth track. Look for gaps between the clusters even close to the stern. |
| [vuk8691 · Classic Mediterranean sailboat · 2184401029](https://www.gettyimages.com/detail/2184401029) | The near shoulder piles up white water while the opposite edge is thinner. The strip directly astern remains mostly clear. Let one rail throw more water as the boat heels. |

The photos have no recorded speed or scale here. See [hull contact and wake persistence](hull-entry.md) for the measurements behind the estimates and the test captures.

## Try the turn

In Singleplayer, take the wheel with **E**, tap **W** once and orbit toward the stern. Add sail one step at a time and hold **A** or **D** through a turn. Furl with **S** and coast. Watch the old track spread and fade as new foam dies away. Sail past a channel marker or cross the patrol's track. Leave with **E** and fire near the surface to see the splash disturb the water.

The graphical player accepts `-solo -helmTest -wakeSpeeds` for quarter, half and full sail captures. Use `-solo -helmTest -wakeClip` for 192 frames of the turn at 24 frames per second in `Builds/Wake`. Use separate local run folders for captures.

For frame times, run `-solo -frameTest` on deck and at the cannon, then `-solo -helmTest -waterFrames` for a broadside view and a steep look at the wake during a full-sail turn. Each view warms up for three seconds and logs eight seconds of frames, camera dimensions and render scale. The helm test saves `Builds/WakeNative.png` after timing ends.

## What affects play

The crew ship samples both sides of nine sections across the moving sea. Four swells and five layers of wind waves shape the visible surface and shared shot contacts. Run matching code on the server and clients. The 128 m square around the crew ship simulates overlapping wakes, buoy deflection and shot ripples on the GPU. A second, wider field carries the arms of the V and the narrower track behind the rudder. Foam, eddies, spray and small displacements stay local. They cannot steer a ship or change damage. At distance the mesh drops short waves. On hardware without the required compute support the local wake field is unavailable. The reflective sea and spray still render.

The original water and shot changes were reviewed separately on `codex/living-ocean` and `codex/shot-skip`. For the newer bow entry and wake work, see the [hull playtest notes](hull-entry.md). Windows and a non-compute device remain untested.

## Original water checks and reference material

Unity 6000.7.1f1 on Apple silicon passed the gunnery checks on this branch and with the skip changes. The combined player passed the speed and turn captures, coasting, cannon drill and the local server tests with two clients for a broadside and a helm disconnect.

The M4 Pro averaged 119.7 fps broadside and 120.0 fps looking down at the wake at the default 3456×2168 fullscreen resolution. With the camera explicitly set to 3456×2234, the player averaged 120.0 fps on deck, 118.6 at the cannon, 119.9 broadside and 120.0 looking into the wake. Both runs used 100% render scale, vertical sync and a 3456×2168 Metal presentation surface.

At 3456×2234 the wake view previously averaged 111 fps. Its 95th percentile frame time dropped from 16.71 to 8.99 ms after moving broad currents onto nearby mesh vertices and skipping bubble calculations outside visible foam. Short waves and glints still run per pixel. These are short local measurements on one Mac.

The team wrote the shaders and simulation here. The gameplay capture comes from this project. External examples were downloaded for study only. No reference code, images or packages are distributed here.

- [Crest by Wave Harmonic and contributors](https://github.com/wave-harmonic/crest/tree/03cad6837584918bfcc9c8cb54b8888b987178cc/crest/Assets/Crest/Crest/Shaders) informed the damped wake field and foam transport. Its MIT license requires keeping the copyright and permission notices with redistributed code.
- [FFT Ocean by Ivan Pensionerov](https://github.com/gasgiant/FFT-Ocean/tree/ac3ea95448376eb61265ff7a4c71a5d7d82d6a83/Assets/ComputeShaders) informed the separation of wave scales, slopes and crest compression. The same MIT notice requirement applies.
- [Boat Attack by Unity Technologies](https://github.com/Unity-Technologies/BoatAttack/tree/6acf5f773a440030489cb5e2b3c009fb5fe1e8ce/Packages/com.verasl.water-system) informed the reflection camera and water lighting. Its Unity Companion License covers Unity-dependent projects.
