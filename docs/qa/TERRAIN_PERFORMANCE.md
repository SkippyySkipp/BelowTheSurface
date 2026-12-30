# Terrain and performance verification

30 December 2026 · Unity 6000.7.0f1 · Windows · Direct3D 11

> **Historical measurements.** The earlier player copy used different shader stripping settings, the batch camera did not render the title panel, and the launch timer checked the wrong object name. The old “playable harbor” figures describe the first sampled ocean frame and can miss work behind the launch panel. See the [controlled rerun and corrected launch measurements](VOYAGE_PERFORMANCE.md) for the current results.

The overnight report recorded two mesh failures, a long initial render and a slow cavern visit. This follow-up preserves the approved geometry and measures the cost of reaching a playable harbor separately from starting the renderer.

## Terrain

The Soundings importer groups nearby triangles in the horizontal plane and gives each draw its own vertex and index buffers. It keeps the original mesh for landing geometry and cinematics. The ocean tests each piece against the camera frustum transformed into local space before drawing. The curved title skyline skips that extra test because its shader displaces the vertices.

| Check | Observed result |
|---|---|
| TarnPass, below 4,000 indices per draw | Largest draw 3,999. Original mesh 16,848. |
| Coast, maximum 12,000 vertices and 48,000 indices per draw | Largest observed counts 12,000 and 48,000. |
| Exact geometry comparison | 109 models, 464 render pieces, 5,655,801 matching triangles. Each triangle kept its winding, repetitions, positions, normals, vertex colors including occlusion, and both UV channels. |
| Blender source and exported data | 86 exports, 3,727,144 vertices and 5,195,482 triangles passed the source checker. This covers the passage library, a subset of the Unity check. |

The real-time captures from separate play sessions include animated waves, caustics, particles and changing light. Nine unmasked comparisons exceeded the 0.1% pixel threshold across those sessions. To isolate the geometry, the editor drew the complete original mesh and the runtime submissions through separate cameras in the same frame, with identical transforms, shader, lighting and projection. All 218 pairs passed at 640 × 360. At most one pixel per pair differed by more than eight levels on any RGB channel. The four saved pairs for Cay50, Crown1, Folded0 and TarnPass showed no pixels above that threshold in the independent Nova image checker. Visual inspection also covered the lodge beach, sand lip, cavern mouth, suit and mine cart.

The caps apply to the meshes sent to the renderer. All original triangles are still present. A visible model can cost several submissions. The separate render and collision data also costs memory. In the matched editor runs the second port visit used 1,656 MiB versus 1,590 MiB before the change. The two visits after the change both had 258 renderers and 1,263 meshes. The second visit used 4 MiB more than the first. A longer soak is needed to assess growth.

## Frame measurements

All editor runs used the same seed `-1499002291`, 1600 × 900 render target and six job workers. The baseline includes the four intervening main-branch commits through `2f92376`. The comparison covers 20 test views with 70 arrival frames and 128 settled frames per position. Launch tests started on the actual title screen under an offline test account.

| Elapsed time in milliseconds | Before | After |
|---|---:|---:|
| Start voyage to playable harbor, shader cache populated | 2,561 | 2,007–2,090 |
| Slowest frame up to ocean scene activation | 1,597 | 891–920 |
| First ocean camera draw after title | 108 | 86–94 |
| Direct ocean scene, first render including renderer startup | 713 | 707 |
| Cavern arrival peak | 135.77 | 54.00 |
| Cavern p95 including arrival, 198 frames | 12.84 | 10.26 |
| Cavern p95 after arrival, 128 frames | 12.61 | 10.26 |
| Cavern worst settled frame | 13.99 | 12.52 |
| Harbor p95 after arrival | 8.24 | 9.37 |

A first editor run before the shader cache was populated spent 20.74 seconds drawing the ocean. That outlier and the roughly 0.7-second startup when entering the ocean directly are separate from the normal title path. The opening transition and a forced jump straight to the cavern can still hitch. Percentiles cannot describe the worst frame. The comparison uses the measured times including the first frame and reports settled times separately. Draw and per-frame allocation counters were unavailable in the batch editor.

The title now queues the suit, equipment, tackle and discovery catalogs. During the loading screen the game requests common seabed resources, fixed home coasts and marine mammal assets, and primes the existing interaction font. Save slots and world state are still read by their usual owners.

The Morrow bank and the nearby Halcyon mail field are prepared in small batches under inactive roots. Collision cooking uses the original geometry on a worker. The job must finish before activation or destruction. Sudden arrivals at interaction range and server-side simulation finish immediately. Original visibility distances, lighting, materials, detail levels and water settings are unchanged.

## Repeat tests and Windows player

A second editor run moved the diver and camera along a 72.3 m approach to Morrow Cut in 482 steps of up to 15 cm. It measured 7.35 ms median, 9.65 ms p95 and a 31.23 ms peak. On arrival the next 70 frames peaked at 10.8 ms. The 128 settled frames measured 9.83 ms p95 and 13.10 ms peak. Run `PassageBench.Run -nearPetrel -deck -passageTimes -glideMorrow` to repeat. This is a controlled path, not a timed player swim. A separate instant jump in the final editor run peaked at 71.3 ms before settling to 9.44 ms p95. A further title launch reached the harbor in 2,137 ms with an 887 ms maximum before scene activation and a 141 ms first camera draw.

The Windows development build ran under a disposable company name with Steam disabled, GPU occlusion culling on, the same seed and view settings, and the route harness compiled only in the test copy. Each pair launched from the title, moved the diver by 0.70 m using simulated input, saved a unique test balance, exited, then launched a second process that verified the balance. All three updated pairs passed the Nova packaged smoke check. No live save or real purchase was used.

For an independent comparison the same harness also ran twice in a separate player built with the production assets from `2f92376`. Both versions ran at quality index 0 under Direct3D 11. This comparison includes the other overnight changes. The editor comparison above isolates the follow-up work. The table compares the first two runs of each version, in run order.

| Windows development player | Main at 2f92376 | Updated |
|---|---:|---:|
| Start voyage to playable harbor | 1,710 / 1,667 ms | 1,309 / 1,180 ms |
| Same check after reopening the slot | 1,836 / 1,826 ms | 1,481 / 1,369 ms |
| Largest frame before ocean activation on fresh slot | 1,320 / 1,280 ms | 642 / 615 ms |
| First ocean draw on fresh slot | 31 / 29 ms | 32 / 29 ms |
| Instant jump to cavern, arrival peak | 99.9 / 109.5 ms | 52.5 / 49.8 ms |
| Cavern p95 after arrival | 6.03 / 6.34 ms | 8.14 / 6.69 ms |
| Cavern peak after arrival | 10.86 / 12.24 ms | 12.28 / 11.65 ms |
| Second port visit | 395 / 395 MiB | 404 / 404 MiB |

The Windows player spent about half as long on the largest loading and cavern arrival frames. Its settled cavern p95 was slightly higher in those two runs and it used about 9 MiB more on the second port visit. A third updated run after the baseline tests reached the harbor in 1,263 ms on a fresh slot and 1,424 ms on restart. It peaked at 661 ms before scene activation and 49.2 ms on cavern arrival. Its settled cavern p95 was 5.88 ms. The second port visit used 403 MiB. Both versions reported two `BatchRendererGroup` constant buffer warnings at startup on every launch, referring to a possible missing `DOTS_INSTANCING_ON` variant. The log did not identify a shader. GPU occlusion culling stayed enabled.

The first run recorded one 327 ms frame after departure at sample 18. Its explicit camera render took 3.18 ms. The same segment's highest frames on repeat were 76.6 and 77.4 ms at sample 0. Opening the ledger for the first time took 163–177 ms in this test. These are still visible stalls. The available data does not identify the cause of the isolated 327 ms frame.

## Regression coverage

* Fleet passed 6,322 checks across all 18 boats. Rejoining passed all 10 checks. Boarding, guardian loot, the staged journey, reload and progression gates passed. The vault and restored vault runs logged 12,689 and 78 successful assertions.
* The soundings, menus, housing tour, cargo, network protocol and crew recovery runs passed. Save recovery passed 25 checks. The title passed 199 checks at four resolutions including remapped keyboard controls. The economy script completed its catalog checks and 2,304 simulated runs.
* Some fixtures needed updates after integration. The obstruction test uses the current shoreline, the menu test opens the current display tab on re-entry, the UI fixtures create the expected menu root, and the synthetic keyboard updates its state before reading remapped bindings. The coast limits stayed unchanged.
* The build succeeded without C# compilation errors. Unity still flags the older `PreventDefault()` call in `LanternWatchMenu.cs` as obsolete. Live two-account Steam play, physical controller input, a full human campaign and a long memory soak remain unverified.

## Reproduction

Use the isolated projects and command arguments in [the overnight test matrix](OVERNIGHT_REPORT.md). Add `ArtSource/Haven/CoastTileCheck.cs` to the scratch project's Assets folder. Preserve the production project's company name and save slots by only running game fixtures in the disposable test project.

* Run `CoastTileCheck.Run -quit` and `FleetCheck.Run -marigold`. In Blender run `--background --factory-startup --disable-autoexec --python-exit-code 1 --python ArtSource/Haven/check_passages.py`.
* In the separate `UnchartedGuestQA` copy, install `CoastRenderCheck.cs` alongside `CoastTileCheck.cs` and run `CoastRenderCheck.Run`. Use the same Direct3D 11 flags. The test records two comparisons per model and saves example pairs and any failures in the project root.
* Run `TitleCheck.Run -launchRoute` twice. Record title cost, scene activation, first ocean draw and time to playable harbor. Use a fresh disposable slot on each run.
* Run `PassageBench.Run -nearPetrel -deck -passageTimes`. Compare the `TIMES` lines at matching positions with the Nova frame-time checker. The cavern p95 passed the 16.67 ms target including the arrival frame. The 54 ms maximum exceeds one frame at 60 Hz.
* For diagnostic captures, record the same route with the Unity Profiler. Inspect the main thread's scene activation, scripts, mesh cooking and rendering. Diagnostic captures add overhead. Use clean runs for comparisons. The tools used for this diagnosis follow the Unity skill references `analyze-profiler-captures.md`, `unity-cli.md` and `pipeline-backend.md`.
