# Steering, streaming and Windows rendering

30 December 2026 · Unity 6000.7.0f1 · Windows · Direct3D 11

## Handling

Each of the 18 expedition boats now takes time to reach full rudder. In open water the maximum rate depends on the hull length and the current fraction of cruising speed. The helm integrates the ramp within each physics tick. Releasing the wheel or losing the driver clears the turn. A reversal starts from neutral. Opposing oars and propeller wash allow slower maneuvering at the pier. Rated forward speed is unchanged.

| Boat | First second of full steering at cruise | Full-lock rate at cruise |
|---|---:|---:|
| Tidefin | 27.88° | 34.00°/s |
| Crownfin | 26.24° | 32.00°/s |
| Minnow | 16.56° | 21.68°/s |
| Sunskip | 15.87° | 20.90°/s |
| Bluebell | 15.66° | 20.66°/s |
| Verdigris | 14.82° | 19.70°/s |
| Marigold | 14.59° | 19.44°/s |
| Spindrift | 13.94° | 18.71°/s |
| Petrel | 14.14° | 18.94°/s |
| Sounder | 13.67° | 18.41°/s |
| Starveil | 13.17° | 17.85°/s |
| Redshift | 12.76° | 17.38°/s |
| Iceblink | 9.08° | 13.32°/s |
| Brasswake | 8.19° | 12.36°/s |
| Koiwind | 7.32° | 11.44°/s |
| Manta | 6.64° | 10.72°/s |
| Hadal | 6.03° | 10.08°/s |
| Solstice | 5.39° | 9.42°/s |

The table shows measurements at 60 simulation steps per second. For each hull the first-second angle matched to two decimal places across all three step rates. These are playability targets based on the hulls in this game. They have not been validated against sea trials. Assisted docking accounts for the peak speed of its easing curve. Wren and the free-sailing collector launches use the progressive helm too. Timed challenge courses retain their own maneuvering rules.

## Rendering

Two constant buffer warnings appeared on the first title and ocean draws in an older Windows test copy. Isolating renderers pointed to Universal Render Pipeline Lit. The player copy had a different BatchRendererGroup variant stripping setting from the game project. Its compiled Lit forward pass had zero DOTS variants. With the repository's Keep All setting, the compile audit found 16 vertex and 512 fragment DOTS variants per graphics API for that pass. A Windows player build check now stops a build with the incompatible setting. Dedicated servers do not use the check.

## Frame time

The seafloor now indexes distant meshes once. The title queues shared assets before activation. The launch screen covers the first shelter detailing, fittings, diver visuals, wildlife and harbor menu layout. The ledger compiles chapter logic on demand. Deep-water specimen sculpting uses one worker per garden with the same recipe data and vertex math. Unity still creates and submits the meshes on the main thread.

A second probe caught 29.29 ms of work on the first Megalodon breach during the swim. A background ship was causing the delay. The fleet now builds the Megalodon and Kraken vertex data on a single worker and uploads each completed mesh on the main thread. When joining an attack already in progress, the game still finishes the required animal immediately. The fleet test compares positions, normals, colors, indices, bounds and all three UV channels between the synchronous and worker paths. Full-detail ship hulls are also queued during launch.

Petrel, Gannet, Harp Reef and Morrow prepare geometry under inactive roots. Collider cooking jobs finish before activation or teardown. A direct arrival or nearby crew member can require the full cost immediately to guarantee a solid floor. Visibility distances, collision detail, textures, lighting and quality settings are preserved.

## Measurement method

The baseline uses the previous QA commit `12079f7`. Both Windows players used the same repository graphics settings, 1600 × 900 camera, quality index 0, world seed `-1499002291` and test driver. The test driver now renders the title UI to a surface in batch mode so that opening the ledger does not bear the first UI Toolkit render for the entire application. It checks `DiveDisplay.IsLoading` for readiness. The earlier [terrain report](TERRAIN_PERFORMANCE.md) used a different timer and panel setup.

Each version ran five new worlds and five restarts. The first three pairs ran in groups by version. Two more pairs ran in alternating order, baseline first and then updated first. Each new-world route sampled 20 views, with 70 arrival frames and 128 settled frames at each. That gives 19,800 measured frames per version, outside the loading screen. A p95 of 8 ms means that 95% of the frames took at most 8 ms.

Each version also ran a separate 72.3 m swim to Morrow in 482 increments and a restart. The swim tests loading on approach. The direct jump tests recovery when no approach time is available. The swim is a single paired observation, separate from the five-run comparison.

### Windows results

The table gives the median of five runs in milliseconds. For a peak, each run contributes its slowest frame in the specified interval. Lower times are better.

| Interval | Previous | Updated |
|---|---:|---:|
| Largest frame before ocean activation | 667.15 | 481.05 |
| Largest of the first 120 ocean frames | 277.57 | 263.49 |
| Time to scene activation | 983.33 | 831.15 |
| Time to playable harbor on a new slot | 1,257.87 | 1,398.53 |
| Time to playable harbor after restart | 1,392.01 | 1,502.11 |
| First ledger opening, peak | 23.0 | 14.2 |
| Boat stations, peak | 32.6 | 13.4 |
| Departure, peak | 81.7 | 46.8 |
| Direct jump to the Petrel, peak | 47.7 | 52.4 |
| Direct jump to Morrow, peak | 49.8 | 22.9 |
| Settled cavern, p95 | 6.42 | 6.03 |

On the gradual swim the slowest frame went from 31.78 to 14.31 ms. The p95 went from 6.18 to 6.00 ms. All 482 frames on the updated approach were below 16.67 ms. An abrupt relocation to Morrow still peaked at 24.6 ms in the worst run.

Across 19,800 gameplay frames the worst frame fell from 86.6 to 53.3 ms. Frames longer than 50 ms fell from 19 to 4. The number above 16.67 ms increased from 68 to 77, including two settled frames up to 21.6 ms. Departure alone accounted for 40 of the 77. Summing the time above 16.67 ms across these frames gives 849 ms on the updated version and 1,538 ms on the baseline.

The Nova frame-time check measured a pooled p95 of 7.46 ms against 7.14 ms before. All 20 views met the 16.67 ms p95 target. Eleven exceeded the 5% relative growth check. Departure rose from 10.44 to 13.75 ms as construction spread over more frames. The other flags were shore, stations, helm, mines, reef, port, rotunda, both far views and the second near view. The median Petrel jump regressed by 4.7 ms.

The launch screen covers more work. The median time to control increased by 141 ms on a new slot and 110 ms on restart. The second return to port used a median 417 MiB on the updated build and 421 MiB on the baseline.

All 12 launches of the updated Windows player had GPU occlusion culling enabled and zero constant buffer warnings. The comparison build with the same corrected graphics settings also logged zero such warnings.

## Regression checks

* Twenty isolated editor runs passed. The fleet suite passed 6,330 checks. The 11,400 helm checks covered all 18 tiers at 30, 60 and 120 simulation steps per second, both helm roles, idle pivots, reverse, release, docking, currents and crew handoff. The 307 moving-deck checks measured at most 2.0 mm of planted drift and 1.5 mm of landing error.
* The vault and new-process recovery tests passed 12,690 and 78 assertions. A comparison of separate animated captures flagged differences at all eight underwater viewpoints. A follow-up probe rendered the old and new sites in the same frame, with an identical camera on separate layers. Petrel, Gannet, Harp and Morrow matched on all 255 sampled renderer and collider records. Each pair of 1536 × 864 images was byte-for-byte identical. The image check covers the isolated sites.
* The title passed 199 checks and save recovery passed 25. Rejoining, cargo, network impairment, guardian loot, the staged journey, progression gates, crew recovery, menus, housing and soundings also passed. The economy pass included 2,304 simulated runs.
* The terrain audit found 109 models, 464 pieces and 5,655,801 triangles. All 218 same-frame coastline pairs passed, with at most one changed pixel per pair. Blender checked 86 exports, 3,727,144 vertices and 5,195,482 triangles.
* The Windows dev player used a disposable company name, fresh test slots and Steam disabled. Each pair launched from the title, exercised movement, saved a unique balance, exited and verified that balance in a new process. All 468 game scripts matched the working tree. The harness was compiled into the test copy only.
* The two-player fixtures run locally. Live Steam play between separate accounts, hardware controller feel, long sessions and a full human campaign remain unverified. Unity reported a pre-existing obsolete `PreventDefault()` call in `LanternWatchMenu.cs`.

## Repeating the checks

Use a disposable Unity project with the test company name and Steam disabled. Follow the [terrain test setup](TERRAIN_PERFORMANCE.md) to include the editor harnesses from `ArtSource` only in that copy. Sync `ProjectSettings/GraphicsSettings.asset` as well as the game files. Run each case in a separate process. Leave other benchmarks idle during frame capture.

| Editor entry point | Additional flags | What to inspect |
|---|---|---|
| `TitleCheck.Run` | `-launchRoute` | Scene activation, first draw, time to control |
| `PassageBench.Run` | `-nearPetrel -deck -passageTimes` | Arrival and settled frame times for each camera |
| `PassageBench.Run` | `-nearPetrel -deck -passageTimes -glideMorrow` | Peak and p95 on the continuous approach |
| `HousingCheck.Run` | `-mooringCrew -settleEditor` | Progressive helm, reversals, handoffs and docking |
| `HousingCheck.Run` | `-quayRoute -boardingCrew -boardingMotion -settleEditor` | Planted feet and landings on moving decks |
| `FleetCheck.Run` | `-marigold` | Fleet regression and surface encounter mesh equality |

The Windows figures use the player version of the test driver. Editor timings include editor overhead and should be compared only to other editor runs. For a live two-account check, have the passenger walk the deck while the captain alternates between taps, sustained turns and reversing. Swap controls at the pier and repeat with a small skiff and a long workboat.
