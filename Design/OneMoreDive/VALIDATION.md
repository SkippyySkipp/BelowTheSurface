# Local validation on 27–28 December 2026

## The outer atlas · follow-up to 5ad1a95

**Internal Windows playtest, Unity 6000.7.0f1.** The [coverage index](../../ArtSource/Haven/LocalCoverage.tsv) matched **1,263 named observations for 179 active IDs in 18 categories**. The index combines fresh results below with earlier passing logs for unaffected suites. The totals overlap. A passing observation describes the local scenario named in its row. Full release review is open across the list.

### What changed during testing

- The first version of Drift allowed a passenger stop to block the requested stop. Twelve sampled train layouts forced the wrong job first with the gate shut. The generator now reserves connected approaches to both jobs and both working sites. After the fix all 1,000 sampled star requests succeeded under the real movement and interaction rules.
- The first save regression run reported 103 failed assertions. Several independent test careers used the same mock profile. A fresh test case was trying to replace a later saved revision. The fixture now clears only that mock campaign and its backup before each independent case. Permanent notes and designs stay intact. Separate cases confirm that the live save path rejects loss of district marks, choices, crossings and stars.
- A large roof hid the cart on the approach to the Clock Market. Stalls and bell houses now line the road. The camera tests the front edge of large roofs. Water no longer breaks through the middle of unmarked tissue folds. The outer gallery includes submerged paving, gilded mosaic, ballast, shallows around the islands and different light colors for the probe, airship, aquarium and rail routes.

### Checks on this revision

| Area | Evidence |
|---|---|
| Campaigns | 569 checks in the encounter suite. The broader run included all 27 designs in each six-stop campaign. The harbor launch, lost calf, storm lamps, last ferry, nursery, convoy, joint tours, crane sling, silver cut and night mail were exercised through local commands. |
| Choices and Drift | 1,260 complete crossings, including the 1,000 seeded requests. The suite logged 1,140 charts, checked both outcomes at 30 sites, reverse routes, restarts, withdrawals, denied visitor actions and campaign recovery. Longest serialized checkpoint measured 1,879 characters against a 4,096 character limit. The separate topology check reached every required point with gates shut, treating wave squares as open on a valid beat. |
| Player views | 207 inner and 243 outer checks. Compared 60 district views, inspected 10 Drift crossings and 12 encounter captures, and checked the close, pause and return paths. A missed atlas update rebuilds the visitor's terrain. |
| Gameplay and recovery | 12,671 checks in the main voyage run and 78 after reopening. The isolated Windows player loaded the same pier record on a second launch, checked 21 collision meshes, 24 sites and two display cases. No collision cooking errors appeared in those runs. |
| Models | Unity loaded 797 assets and 1,718 meshes. The audit found no missing normals, UVs, tangents or material bindings. The marine subset included 440 assets and 880 meshes. Direct3D 11 covered 15 shader passes. The separate fog run passed 214 checks and covered 49 lamps on 11 hulls. |
| Art comparison | Compared 1,594 model frames. Against the preceding pass 108 models crossed a 0.1% changed-pixel threshold. Reviewed the flagged pairs, including moving surface light on rock and coral. A separate low-contrast flag on the Inkwash wing was a visible dark teal silhouette in both views. The 2,017 specimens produced 4,034 unique views with no short normals, empty frames, clipped edges or error-color flags. One Oath rings view narrowly exceeded the comparison threshold. Isolated captures cannot establish placement, lighting and motion in every world. |
| Multiplayer | 390 checks on a local host and five successive visitor launches. Checks included the signal room, a disconnect, returning cargo and a regatta. The wire check passed and the observed berth coordinates matched. A peak host frame of 109.3 ms during the arch run still warrants profiling. Remote Steam sessions and a sustained six-person crew remain untested. |
| Builds | Strict Windows client, Windows campaign study and Linux dedicated server builds passed. The source snapshot had 5,427 inputs including 1,473 LFS files. The isolated company label was the sole intentional settings change. Unity changed the scratch copy's top-level Unity Connect flag during editor startup. The tracked project settings stayed unchanged. Both Windows builds reported deprecation warnings for two TextMeshPro surface shaders. |
| Packaged access | The Windows study opened all ten six-stop campaigns and ten short trials through the title controls. Checked compiled assemblies to confirm the study provider was absent from the ordinary client and server. The regular client initialized Direct3D 11 and stayed up for the 32-second boot check. The harness then ended it. Linux was built only. |
| Story | 489 playback checks passed. The Windows resources include the same 35 generated Dad lines. The recording queue still needs 34 Dad and 10 Son takes. No new audio or human approvals were added. |

### Reproduce the private campaign player

Run [Run-UnchartedChecks.ps1](../../ArtSource/Haven/Run-UnchartedChecks.ps1) from PowerShell on the Unity workstation with the installed editor path and `-Suite CampaignStudy`. The script builds in a fresh sibling project under `UnchartedPlayerQA` and probes the title controls. In that copy use `Build/Builds/CampaignStudy/BelowTheSurface.exe` and keep its data directory beside it. Only that player receives the study define. There is no store transaction or account grant. Use matching builds for network tests and separate backups for test saves.

The **Gameplay** suite includes **Journeys**, **Reaches** and **Outer**. The coverage checker requires their exact numbered observations. **Visuals** produces the model and specimen benches. **Pair** runs the local host and visitors. **Standalone** builds the ordinary Windows and Linux players.

### Selected Unity captures

The playtest harness sets up these moments inside Unity. The screenshots show the test shelf, including its simulated access state. The packaged study identifies its local profile at the top of the screen.

| During the voyage | After the voyage |
|---|---|
| [A calf follows the adult out of the ledges](Review/FarEscort.png) | [The airship crosses Tin Roof Tarn](Review/FarTarn.png) |
| [The probe lines up with the nursery opening](Review/FarNursery.png) | [The diving cage moves through the Tide Garden](Review/FarGallery.png) |
| [The crane sling hangs over its cradle](Review/FarSling.png) | [The probe crosses Heartwater](Review/FarPulse.png) |
| [Meet the recipient in the sleeping car](Review/FarMail.png) | [The train rolls into the dining hall of the Sunken Hotel](Review/FarPlatform.png) |

## The lantern regatta and night watch · follow-up to eda4efa

**Private playtest on Unity 6000.7.0f1.** The [coverage index](../../ArtSource/Haven/LocalCoverage.tsv) matched **986 named observations for 179 active IDs in 18 categories**. It draws on the latest applicable run for each suite, including earlier evidence for unchanged routes. The counts below overlap. They describe local tests, often with controlled positions, clocks or equipment. Full release review is still open for every ID.

| Area | What we observed |
|---|---|
| Loft and veranda | [Three lights](Review/RegattaRail.png) follow the local waves. The [compass](Review/RegattaCompass.png), moon and sun appeared at the turn. The 27 patterns were sampled at 161 steps each. Minimum spacing between neighboring centers was 0.933 m. The nearest lane boundary after launch was 0.875 m away. Recovery and withdrawing a design cleared the reflection. In a [gale](Review/RegattaGale.png), all 27 patterns followed the waves for all four residences. Tested three float positions at 21 points per pattern per residence. No residence collider obstructed the sampled lane. |
| [Night watch](Review/NightWatchKey.png) | 216 checks. A playback of the original retirement measurements left part of 11 hulls above sea level, up to 9.65 m. After fitting the descent to the rigging, the highest of the 18 hulls ended 1.19 m below sea level. The inverted lamp followed the hull through a roll. The watch left no active light or reflection on exit. |
| Expedition shelf | 207 district checks, 30 rendered crossings across ten local campaigns and 82 title checks. Compared the ten trial views with their earlier layouts. Changed pixels outside the viewport and updated turn label stayed under 0.1% with an eight-level channel tolerance. [Lantern Keepers](Review/KeepersShoals.png) and [Above the Storm](Review/CopperRain.png) show the new shoreline and terrain work. |
| Two local players | 389 checks in one host and five successive visitor launches over loopback. A connected visitor saw the same berth position, seat, nursery count and compass pattern 23. The rejoining visitor offshore saw the public selection with no private unlocks or lingering reflection. Both players also crossed the spring and worked the reef. An earlier attempt ran out of setup time while compiling shaders. The retry allowed extra time for project startup. |
| Gameplay | 12,125 voyage checks, 78 cold restore, 6,295 fleet, 3,422 crew, 10 reconnect and 597 dialogue checks passed. The network format, harbor and reef checks passed. The final return to the shop covered 23 hulls, 69 moving examples and eight shop pages. The terrain, menus, neighboring lodges and annex runs passed 252, 170, 105 and 44 checks respectively. |
| Model imports | Blender source inspection covered 85 files, 440 models and 593 images. Unity loaded 440 models and 880 meshes through Foundry. Both checks reported zero issues. Checked eight Saltglass texture bindings including normal orientation and color space. The [source manifest](../../ArtSource/Haven/PETREL.md) lists the generators for the two rebuilt lights, SwallowFloat and NightwatchWick. |
| Whole collection | Checked 797 imported assets with 1,718 meshes, 17,735,416 vertices and 14,741,002 triangles. No missing UVs, normals, tangents, material bindings or short normals were reported. Compared 1,594 Unity views against the earlier captures. Reviewed the 110 assets with changes above the 0.1% threshold in 219 views. Only the two rebuilt lamps changed bounds. This leaves moving views and art direction in context to review. |
| Wildlife and water | 2,017 specimen entries produced 4,034 distinct portraits. No weak normals, empty frames or detected edge clipping. Compared both sides to the earlier run. Only the seven guardian relics changed pixels. Reviewed those 14 views. The seabed run recorded five approaches at each of three quality settings. Mist passed 214 checks, including 49 switched lamps across 11 hulls. |
| Standalone physics | The first clean builds flagged disabled collision baking on 24 discovery meshes. Enabled baking on those 24 importers with their GUIDs and CPU access unchanged. The new Windows player test hit cooked triangles on all 24 rotated sites, checked 21 other collision fixtures and verified the two lantern assemblies. No collision warning in the rebuilt players. |
| Restart | In a separate instrumented Windows player a test keyboard confirmed input. The test collected all 27 patterns, rejected an invalid one and saved under a fresh private key. A second process loaded the same key, verified owner and visitor state and removed it. Both processes exited 0. This uses a test record. The regular voyage save has a separate restore run. |
| Builds | Matched the isolated project against 5,425 Git inputs including 1,473 LFS objects. No missing or extra files. Only the company name was changed to separate playtest storage. Both strict builds succeeded. Checked the Windows and Linux server launchers, libraries, assemblies and credits. All 35 generated Dad audio tags were present in the client resources. The uninstrumented Windows client initialized input, D3D11 and PhysX. We ended that hidden batch process after the boot check. The Linux server was built only. |

The first shader check found a reserved identifier even though the gameplay script had reached its success marker. The revised check also reads the Unity log. The last two build logs contained no C# or shader compilation errors. The headless editor also logged licensing handshake failures at startup and an unsupported internal chart rasterizer. Neither prevented a build. Removing the first hull’s observation in a negative test correctly failed coverage even when hull 11 was present.

The [test runner](../../ArtSource/Haven/Run-UnchartedChecks.ps1) supports separate gameplay, visual, paired and standalone suites. This review combined targeted runs. It did not repeat every earlier paint sweep. Keep the [open tests](REMAINING.md) separate from the playtest. The ten expansions still need full campaign work. Two PCs, independent Steam accounts, more players, long sessions, ordinary progression, production audio and target hardware remain open. Live sales are disabled.

## Living ocean · follow-up to 4564758

The [coverage index](../../ArtSource/Haven/LocalCoverage.tsv) matched **600 observations for 179 IDs across 18 categories** using the latest relevant run for each suite, including prior evidence. This pass covered the eight IDs in Living ocean. Together with the three previous lists, 33 IDs have had a deeper local pass. Fourteen lists remain. Every ID still needs release review.

| Test in Unity 6000.7.0f1 | What happened |
|---|---|
| Reef cleanup and regrowth | 44 checks. Tried all eight pot contents, contested pickups, a disconnect, a chart change, 441 trawl approaches, an open-water rescue and the route of drifting supplies. [Both beds](Review/HarpArrival.png) reached maturity without tending. The tremor preceded the [open passage](Review/HarpRecovery.png). Four native fish returned. |
| Timing | The pictured recovery took 163.73 s over 27,554 frames. A repeat run with the final shader took 163.79 s over 17,506 frames. Both produced four native fish. The slowest measured frames were 66.5 and 118.7 ms respectively, excluding setup and PNG readback. Both editor runs used normal game speed, a fixed view and replenished air on one machine. The second overlapped shader compilation. These timings do not establish a frame budget or measure an unaided dive. |
| Coral, seasons and whirlpools | 25, 28 and 19 observations respectively, including the starting lodge checks. Covered selective care, a catch from a mature bed, a cast in a Rust shoal, swimming through the restored arch both ways, a winter visitor, ice and thaw, predator cutoffs, diver escape and a rescue. Some cases explicitly set the world clock and player positions. |
| Local co-op | 385 checks in one captain process and five successive visitor sessions. Both clients saw the same crest after a late join. The arch opened after 6.10 s for the host and 6.20 s for the guest. An undelivered net returned to its bed on disconnect without credit. This used local networking. |
| Fleet | A Kraken could wind up without ever reaching an exposed diver. The original run did not record its seed. A separate reproducible case at seed 1404509632 put its old path inside Mermaid Court. With clearance restored it struck after 6 s for 50 damage. Two final fleet runs passed 6,292 and 6,301 checks. Crew and reconnect runs passed 3,420 and 10 checks. |
| Wider regression | 11,973 voyage observations and 78 cold restore checks passed. The earlier scratch test used an obsolete Unity lookup overload, since removed. Reef and mist tests passed 232 and 214 checks, including light coverage across 11 hulls. The network format check passed. |
| Rendering | Automated Direct3D 11 inspection returned zero issues on 440 models and 880 meshes. The [pot](Review/HarpPot.png), [fan](Review/HarpFan.png) and two arch frames are in-game captures. The fan close-up uses a staged mature bed. An individual camera and lighting review of every asset is still open. |
| Build verification | Strict Windows and Linux dedicated builds succeeded in a separate player copy. The 23 modified runtime inputs matched the checkout after normalizing line endings and trailing spaces. The Windows player contains all 35 Dad cue names. Explicit outputs removed Saltglass warnings on Direct3D 11 and 12. All 49 material expressions and their selection conditions were unchanged. Rendering fields are excluded on the server. Unity still flags two legacy TextMesh Pro surface shaders for deprecation. The Linux server was compiled only. |

These figures span development runs. The last route changes were exercised in the normal-speed reef and fleet runs. See [remaining tests](REMAINING.md) for two-PC Steam play, target performance, production audio, account and store checks.

## Dad’s voice and the shared lodge · follow-up to ea8fafd

**All 179 active IDs have local evidence. Full release approval is still open for all 179.** The [index](../../ArtSource/Haven/LocalCoverage.tsv) matched 494 observations across 18 categories. This pass focused on the 25 IDs in **Diving and discovery**, **Tools and salvage** and **Homes and harbor**, plus the separate Story system. The other 15 lists still need the same depth of follow-up. Shipwright evidence includes the earlier 23,000-design test on 23 hulls. The tests use controlled profiles, inputs, time and access. A pass here covers the tested behavior only.

| Area | Local result on Unity 6000.7.0f1 |
|---|---|
| Story audio | 35 generated English edits for Dad totaling 126.94 seconds. The 21 film lines, 3 radio calls and 11 log entries use a single voice. The remaining 34 Dad and 10 Son cues have text. All 79 still lack human recordings. No voice-chat audio was used. |
| Audio review | Auditioned the edits. Checked all 35 mono 48 kHz, 24-bit WAVs against their digests and cue windows. Highest sample peak −1.57 dBFS. Loudest sample within 1 ms of a cut −83.67 dBFS. These measurements cannot judge a performance. Five on-camera edits have hand-adjusted mouth timing. |
| Playback and acting | The dialogue suite passed 597 checks on each of two isolated copies. Play mode passed 489 playback checks. The booth passed 307 checks and rendered all 7 chapters. Sampled 22 acting frames. The 223 screening checks include pauses, seeks, retuning, replay, silent modes and cleanup across seven scenes and five calls with the online service disabled. [Opening](Review/MeridianReply.png) · [Reunion spoiler](Review/MeridianHatch.png) |
| Controls and recording | 82 title and audio checks across 1280×720, 1024×768, 1920×1080 and 2560×1080. The recording and offline rehearsal tools passed 15 tests, including browser playback and safeguards against passing a generated track off as a human recording. The recording manifest and rehearsal page matched the source. |
| Voyage and equipment | 11,973 scenario checks followed by 78 after a new editor launch. 24 return-air checks and 63 salvage checks include return routing, the mine, detector, air cache, vest and propeller. The fleet suites passed 6,296 fleet, 3,422 crew and 10 rejoin checks. The simulated network suite passed. |
| Lodge and wildlife | 318 exhibit checks across four homes and eight placements, including 18 legacy fish, retired side bays and visitor permissions. 46 kitchen, 52 porch, 262 housing, 91 marine, 6 marine restart, 84 collection and 232 reef checks. The small decorative coral cabinet remains at the desk. [Fitting](Review/LodgeFitting.png) · [Case](Review/LanternPikeCase.png) · [Counter](Review/GalleyCounter.png) |
| Local multiplayer | One host and five successive guest launches passed 224 + 22 + 15 + 22 + 58 + 40 checks, 381 total. They used two isolated Unity projects over loopback. The shared chart, sealed choice, disconnect and clean rejoin exercised five Signal room checkpoints. The guest observed the same migration crest 12.8 seconds into the 84-second event with the editor preloaded. Host and guest surfaced in 6.13 and 6.25 seconds respectively and both recovered air. The host’s slowest frame in this sample took 125.4 ms. This measures one local run, with no six-player or frame-rate guarantee. |
| Art and fog | Foundry checked 440 models, 880 meshes, 4,537,223 vertices and 5,230,824 triangles. It requested 96 passes across 15 shaders on Direct3D 11 and checked rock assemblies in eight habitats. No issues reported. The fog suite passed 214 checks, including 49 switched lamps on 11 hulls. These checks leave in-world composition and lighting review open. |
| Builds | Strict Windows client and Linux dedicated server builds succeeded in the separate player copy. Compared 113 changed Unity inputs with the checkout after normalizing text line endings and trailing spaces. All 35 voice resource names are present in the Windows build. The player uses an isolated company name for saves. The dedicated server has only been compiled in this pass. |

Use the [playtest route](PLAYTEST.md) and [open checks by ID](REMAINING.md) for follow-up. The remaining work includes full progression, save upgrades across machines, production voice review, all-asset visual review in context, longer sessions, separate Steam accounts, entitlement restoration and live service tests. Paid packs remain disabled. No purchase or live deployment was attempted.

## The field guide, Long voyage and expedition districts · follow-up to 0c6ae37

**179 active IDs across 18 categories have local evidence.** The [index of 411 observations](../../ArtSource/Haven/LocalCoverage.tsv) links each ID to named assertions. Matching the index requires successful Voyage, Restore, Marine, Collection, Reef and Shipwright logs. The checker rejected three altered copies with a missing catch, an explicit failure and a missing completion line. The original logs stayed intact. Test steps use controlled data, time changes, simulated input and QA access. They cover only portions of each specification. See [open checks for every ID](REMAINING.md).

| Area | Local result on Unity 6000.7.0f1 |
|---|---|
| Main scenario and persistence | 11,944 checks passed, then 78 in a new editor process after saving. Checks include route planning, air and retracing, access restrictions, borrowing, crossing records, retry and replay. |
| Expansion districts | 30 districts and 120 routes across ten campaigns. 157 checks in an additional focused run, including entering and withdrawing from practice through the title controls in all ten trials. |
| Crew | A local host and five successive visitor launches passed 199, 14, 12, 21, 57 and 39 checks, 342 in total. The Signal room run includes five explicit checkpoints for the shared chart, sealed choice, departure and clean rejoin. The harness binds the disposable copies to loopback, skips discovery and restores the source afterward. |
| Fleet and networking | Fleet 6,283, crews 3,414 and rejoin 10 checks passed. The simulated network suite passed. Live Steam transport, ownership and different computers remain open. |
| Lodge and lab | Housing 262, menus 170, locker views 44, collection 84, lab 91 and lab restart 6 passed. The housing test follows specimen IDs through redistribution. The Pavilion locker clears the turned post. Signs now update from the actual capture point before each locker shot. |
| Other checks | Title 70, dialogue 276, mist 214, lamp coverage 49 on 11 hulls, terrain 252. Reef, garden, harbor and neighbors passed. A separate standalone collision player passed all 21 fixtures, including the Gannet gallery and cart and the Morrow cut. |
| Models and scenes | The import survey covered 797 assets, 1,718 meshes and 14,741,938 triangles. No missing normals, tangents or UVs in the survey. The Foundry subset covers 440 models and 880 meshes. The specimen run produced 2,017 entries with zero weak normals. The local gallery holds 131 game views and two angles for each model and specimen, with 123 earlier comparisons. |
| Paint shop | 23 hulls, 69 moving examples and eight pages passed. The moving sweep produced 46,000 sampled images for 23,000 hull and design combinations. Within each hull and pose, all 1,000 image hashes were distinct. Each hull used one of the three light settings in that sweep. The three-light examples are a separate sample. Art review across every angle and light remains open. |
| Build | Strict Windows client and Linux server builds succeeded. The executables, managed assemblies and credits were checked. The client logged zero C# warnings. Linux logged three CS0414 warnings for rendering fields on KelpForest. Windows reported six possible uninitialized PetrelFinish warnings across DX11 and DX12 and two TextMeshPro surface shader deprecations. No shader compilation errors in the passing runs. |
| Story and services | No new recorded performances. The human queue has 69 Dad and 10 Son lines. Caption fallback remains available. Live checkout, entitlements, refunds, account restoration and two-PC compatibility remain unverified. |

The first fleet run exposed winter shading hiding the Blood Moon marks. Rechecked the surface and underwater combinations after preserving the markings. Separate passes caught a water shader compile error, a locker touching the Pavilion post, a stale menu path and a growth test that assumed three orders always shared the same second. The new test measures time spent at each light level. The ship gallery now times its setup and first frames separately. A cold compile on the development machine previously took over 30 seconds. The timeout allows that startup and the Saltglass shader now splits its finish families. A warm rerun cannot establish cold startup cost for players.

### Repeatable timing sample

These are **editor frame intervals in milliseconds** on the same machine. Direct3D 11, 1600 × 900, quality index 0, seed −1499002291. Each run sampled 128 frames in each of 20 views using PassageBench.Run with `-nearPetrel -deck -glide`. The figures include a camera render and an editor frame. The first two rows summarize the 20 individual view statistics.

| Measurement | Before | After A | After B |
|---|---:|---:|---:|
| Median of view medians | 6.08 | 5.95 | 6.22 |
| Median of view p95s | 7.65 | 7.55 | 8.30 |
| Stations p95 | 14.84 | 13.42 | 16.81 |
| Night p95 | 8.95 | 10.50 | 9.31 |
| Port p95 | 8.15 | 12.29 | 7.53 |
| Peak in any measured view | 18.42 | 18.70 | 29.29 |
| Glide peak after first six frames | 13.51 | 13.23 | 12.51 |
| Highest allocated memory sample in MiB | 1,415 | 1,400 | 1,398 |

The port spike did not repeat. The second pass had an isolated 29.29 ms ledger frame. Night had one collection in each repeat. Managed bytes per frame were unavailable because the allocation probe failed its control. The samples show variation and leave station, night and menu profiling open in the standalone client. No general frame-rate improvement is claimed.

### Repeat the local checks

Use [Run-UnchartedChecks.ps1](../../ArtSource/Haven/Run-UnchartedChecks.ps1) with `-Suite All -AllFinishes` and the installed Unity executable. The additional home, marine, restart and menu fixtures now run as part of All. A successful run writes Coverage.tsv. To check saved results again, pass their directory to [Confirm-UnchartedCoverage.ps1](../../ArtSource/Haven/Confirm-UnchartedCoverage.ps1) with `-Results`. For split runs, supply a `-LogPaths` hashtable keyed by suite. This report combines individual isolated runs and targeted reruns. Some unchanged areas were tested before the last Pavilion placement adjustment. Use the [art guide](../../ArtSource/Haven/ART_DIRECTION.md) to reproduce the gallery.

## Guest performances and pressure routes · follow-up to f460837

[Guest cue in the edit](Review/GuestDouble.png) · [Unbalanced carriages](Review/PressureJunction.png) · [Glass works bypass](Review/PressureDoor.png) · [Controls](PLAYTEST.md) · [Open checks](REMAINING.md)

| Check | Local outcome |
|---|---|
| Unity 6000.7.0f1 | 10,808 gameplay checks passed in an isolated project, then 78 restore checks in a second process. The harness uses scripted choices and accelerated clocks. It exercises both success and rejection paths. |
| Routes | Linked wildlife discoveries, camp forecasts, lake rigs, the response duet, survivor routes, conservation records, protected cuts, cast cues and carriage pressure. Covered permissions, trial resets, repeat claims and compatibility with earlier campaign records. |
| Standalone C# sweeps | One campaign sweep covered 221,909 actions across ten campaigns and 83,027 additional rescue-route actions. Separate migration and flight tests covered 33,846 career actions. The oceanarium and salvage suite passed 676 checks. These scripted runs are separate from the Unity results. |
| Host and visitors | One host passed 191 checks. Five guest launches passed 14, 12, 21, 50 and 38. Total 326. Used the normal framed transport on localhost with a stable test identity and discovery disabled. The visitor joined and withdrew mid-screening with a stale request. The guest could operate the valves. Only the conductor could latch the new line. |
| Rendering | Inspected matching Direct3D 11 views. Replaced repeated rock tiles and a suspended fan with sand and seated outcrops. The first sand pass showed furniture patterns. Isolated the material and supplied a separate lamp channel. A dark seam at the edge of a shadow cascade disappeared after selecting the cascade at each shaded point. Tested normals, tangents, material selection and outcrop contact in four scenes. |
| Story and transport | 276 Story checks and simulated delivery for up to six divers with 50–200 ms round trips and 1%, 3% and 5% loss. No new human recordings. |
| Strict builds | Windows client and Linux dedicated server completed without compiler errors. Windows had no C# warnings. Linux retained three CS0414 warnings for the unused KelpForest drawing ranges. Checked the launchers and credits in both output directories. |

Early runs caught an error taking the ordinary train departure, a test still expecting the old controls and a conflicting local variable in a fixture. A rewind could also leave the workshop bell evaluating a swing before the previous strike. The inactive bell now rests upright. The test runners reject Unity assertions and uncaught exceptions, including a bare Exception. The final checks above ran after the corrections.

Match both builds for these tests. Live cues exist only on the current berth. Leaving the cast clears them, even when the director has changed the cut. The visitor supplies a preset action for an in-game suit. The game does not record video, voice, movement or a likeness for the part. A regular departure remains available without solving the air puzzle.

The test scope excludes production ownership, checkout, external services and two signed-in Steam users on separate computers. Individual tests do not certify the 179 full feature specifications. The [earlier measurements](#reef-rendering-cost) cover the in-world reef batches only.

## Ferry and reef · follow-up to 0670182

The working copy of **main** was clean at 0670182 before this pass. Unity 6000.7.0f1 ran in disposable projects with separate company names. Graphics checks used Direct3D 11. Test voyages used isolated profiles. No production license, storefront, release or save was used.

[Rear tank](Review/VaultNacreNight.png) · [Oystercatcher](Review/VaultFerryTransit.png) · [Nursery slip](Review/VaultSlip3.png) · [Register aisle](Review/VaultPassage2.png) · [School counter](Review/VaultInvitation0.png) · [Salvage pier](Review/VaultLanding1.png) · [Reef](Review/CoralGarden.png)

| Check | Local outcome |
|---|---|
| Gameplay and restart | 9,967 assertions and 78 more in a new process. Includes the trial and campaign rules, timing, changing schools, ferry, cove codes, visitor restrictions, lodge lighting, optional inspector and chapter solutions. Fixtures use direct commands and accelerated clocks for many situations. |
| Quay and terrain | 40 quay checks, including three actual berths, the visitor-facing axle and the clear side aisles. 252 terrain assertions across 24 worlds. |
| Shipwright | 222 checks with five shop panels, plus an offline scan of 23,000 turntable captures. Each of the 23 hulls had 1,000 distinct images and a constant silhouette. No edge clipping or missing-shader colors flagged. Sampled the result visually. Filter, comparison, navigation and reload passed at 1380 × 940 and 390 × 844 in Chromium. No purchase. |
| Network and menu | Title 70, Story 276, predator phase validation, simulation with up to six divers, delayed delivery with 512 paused snapshots and simulated round trips of 50–200 ms with 1%, 3% and 5% loss. |
| Actual local connections | Run-PassagePair used localhost. One host passed 187 checks. Five visitor launches passed 14, 12, 21, 47 and 38. Guest rejoin, navigation, flight, keeper and crane roles, nursery, shared cache and rescue controls were exercised. The harness restores its temporary transport changes afterward. No public lobby or live Steam test. |
| Art | 797 imported files containing 1,718 meshes. 17,760,565 vertices and 14,780,090 triangles across those files. No missing UVs, tangents, normals, empty meshes, nonfinite data or unbound material slots reported. The Haven subset passed 440 model and 880 mesh checks. Verified 98 distant and 67 intermediate shapes and the air reserve item, icon and normal map. |
| Wildlife | Rendered two views of 2,000 offshore variants, six inshore models, four cetacean meshes and seven relics. The first sweep caught 2,250 weak normals on 750 tails. The final sweep reported zero and checked for orphaned vertices. The journal bake had 2,000 unique names and IDs, 875 horror variants and a peak of 3,576 triangles. Sampled alpha coverage in all 2,048 atlas cells. Each page held exactly 1,000 occupied and 24 spare cells. |
| Fog and collision | 214 fog checks including 49 lamps on 11 hulls. A separate Windows player passed 21 collision checks including Gannet gallery, cart and rubble, Morrow cut, Harp and Nacre. No inaccessible mesh errors in that run. |
| Regression tests | Reef 232, harbor 390, fleet 6,266, crews 3,413, rejoin 10, and competitive islands 105 with six local actors. An older test in the isolated copy still expected side tanks. After refreshing the test from the checkout, the harbor suite verified 18 fish in the rear lagoon. |
| Builds | Both strict builds passed. Windows client compile was clean. The Linux dedicated server retained three CS0414 warnings for the pre-existing KelpForest drawing ranges. No compiler errors. |

### Reef rendering cost

GardenSurvey used seed **−1499002291**, five fixed cameras at 1280 × 720 and eight samples per camera after warmup. The figures are mean submitted triangles per view for the plant and rock instance batches after culling. They exclude the seabed, characters, effects and other passes. They are neither GPU times nor a frame-rate estimate. The initial prototype bypassed a fresh draw and gave identical counts at all qualities. Those figures were discarded. The corrected fixture calls DrawFor explicitly and checks the actual quality. The same results repeated on the final reef run.

| Setting | Original | New close shapes alone | With intermediate shapes | Change from original |
|---|---:|---:|---:|---:|
| Low | 53,325 | 133,822 | 51,023 | −4.3% |
| Medium | 177,034 | 454,214 | 180,332 | +1.9% |
| High | 828,970 | 1,444,458 | 849,173 | +2.4% |

The **Visuals** option on Run-UnchartedChecks produces model, wildlife and reef evidence in new isolated copies. The tests above ran individually in existing isolated copies. The preparation step for **All** also created three fresh projects. The new Captain project compiled, imported assets and passed 70 title checks. The full sequence was not repeated in that copy. For the [offline paint catalog](../../ArtSource/Haven/ART_DIRECTION.md#inspect-every-shipwright-finish) use **Gameplay -AllFinishes**. Keep the capture folders outside the checkout.

### What still needs people and hardware

Compare an actual fresh journey with an older profile on both PCs. Swap host and visitor, verify remote weather and lamp transitions, check accessibility from the controller, inspect busy areas on the intended GPU, and test two signed-in Steam accounts. A trial cannot confer ownership. The local chart and dock checks do not validate real checkout, refunds, platform entitlements or cloud restoration. The [recording list](../../ArtSource/LastSignal/Session/Missing.md) still has 69 Dad and 10 Son cues pending. The two new effects contain no dialogue. See [remaining work by ID](REMAINING.md) for the individual gaps.

## Previous shared build

Unity 6000.7.0f1 and Direct3D 11 in graphics-enabled batch mode. The starting checkout at d492e91 already had local Marine Lab work. These results include that work. Test setups run on copies. A pass is an assertion count for that particular fixture. Many repeated runs cover the same behavior.

## Lodge, lost film and visibility at sea

Run in the isolated copies described below. Use the normal graphics device for these tests. The lodge and boat fixtures start the OceanTest scene, enter play mode and exit on their own. Do not use **-quit** for either one.

- **Side windows.** Run HousingCheck.Run with **-diveStudy -settleEditor -vault -quayStudy**. Inspect VaultSideAfter, VaultSideRight and VaultSchool. The camera behind the couch should see the harbor, a locker against the sill and the rear Lagoon. A full old save should display all 18 residents there after upgrading. The test checks both old banks, the guest snapshot, two loads, both aisles and a 48-sample swim. It also checks the pier lights, gale, dive and return to clear air.
- **Lost film.** Run the gameplay and restore pair before changing slots. Test Gannet frame 08, Petrel frame 12 and Morrow frame 17 in the journal. The two-process run also visits the Petrel camera. A guest recovering 12 should leave the captain's copy available. Repeating the request must leave the guest with a single frame.
- **Fog and light.** Include [MistCheck.cs](../../ArtSource/Haven/MistCheck.cs) in the scratch Assets folder. Use **-executeMethod MistCheck.Run -quit**. Compare at a fixed camera angle and apparent size. The logged score is the average absolute RGB difference from the background, summed over color channels per pixel. The test changes field of view to hold the silhouette size constant. Compare clear, gale and dense at 150 m with the 15 m view. Use the pier shots for ordinary gameplay framing. The fixture checks all three mesh detail levels for each lamp, then samples the same panes with the burner off and on. Use **-inlayStudy** in place of **-quayStudy** to check the equipped boats.
- **Model inspection.** Include [ModelAudit.cs](../../ArtSource/Haven/ModelAudit.cs) and use **-executeMethod ModelAudit.Run -quit**. Open ModelAudit.tsv in the scratch project root. The audit reads geometry even on meshes that disable CPU access in the player. It counts missing channels and short normals, and checks bounds, positions, normal values and assigned shaders. Check any flags against how the material is used in game. An import audit cannot judge placement or artistic fit.

## Fitted terrain and the Shipwright

Run the gameplay suite to exercise the shelf, new profiles, relay and cold restore before the separate Shipwright study. The study checks the 1,000 IDs, loads the 100 linear relief plates, draws the 23 supported hulls and five shop pages, opens earned cases and tests a damaged file and slot deletion. It deliberately keeps the Steam adapter disabled. The postcard checks compare the silhouettes used by the ocean renderer on 24 newly chosen seabeds, both sides of each launch. They also cover occupied and wrong-mode slots. The title fixture runs with Steam disabled, so an actual account postcard and live lobby creation still need separate testing.

For collision regression, use a separate scratch copy named **UnchartedGuestQA** in company settings. Include ArtSource/Haven/PlayerCollisionCheck.cs only there. Run the editor with **-batchmode -quit -executeMethod PlayerCollisionCheck.Build** and launch the resulting **Builds/Collision/Check.exe -batchmode -logFile Physical.log** from that project. Look for **COLLISION PASS 21** and no unreadable mesh warnings. This loads the packaged meshes and casts against their actual geometry outside the editor.

See [the art direction checks](../../ArtSource/Haven/ART_DIRECTION.md) for the fixed camera views and [Keelmarks](KEELMARKS.md) for the split between local rolls and Steam. These checks use synthetic test accounts and cannot verify a real license or sale.

## How to repeat

From the repository root, run the following in PowerShell. Set the editor path to the version in ProjectSettings/ProjectVersion.txt.

~~~powershell
$editor='C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Unity.exe'
& .\ArtSource\Haven\Run-UnchartedChecks.ps1 -Unity $editor -Suite Gameplay
~~~

Use **Preview** for the title at four sizes, **Gameplay** for dialogue, art, network, voyage and restart, **Pair** for two local editors, **Standalone** for the strict Windows client and Linux server builds or **All** to include the older Reef, Fleet and Harbor checks. **-PrepareOnly** copies the inputs without launching Unity. The script creates new sibling directories, uses isolated QA company names and writes logs and a timing sheet there. Run one suite at a time. Review the first failure before continuing. The setup path, parser and recognition of all three fleet log formats have been exercised. The end-to-end wrapper still needs a full run. The individual commands below are also available for focused checks.

Use a new disposable copy of Assets, Packages and ProjectSettings. Close the copy's editor. Set its company name to **UnchartedIsolatedQA** before first launch. Do this only on the copy. The fixtures generate their own slot IDs. Keep the same Library and preferences when running a cold restore. Use the matching runtime and art from the same revision for every peer.

Place the following test sources in the root of the scratch Assets folder.

- From ArtSource/Haven use HousingCheck.cs, HarborCheck.cs, CompetitiveCheck.cs, HarborGalleryCheck.cs, MarineCheck.cs, TideVaultCheck.cs, OwnershipCheck.cs, PaintCheck.cs, all files matching *CrewCheck.cs, TitleCheck.cs, PassageBench.cs, PassagePair.cs, FleetPair.cs and FoundryCheck.cs. Copy ArtSource/Haven/PETREL.md to Library/PetrelManifest.md in the scratch project for the model audit.
- From ArtSource/LastSignal use DialogueCheck.cs.
- From ArtSource/Fleet/Tests use FleetCheck.cs, ReefCheck.cs and NetworkCheck.cs.

NetworkCheck also needs an earlier codec for its size comparison. Run this in the repository root with `$scratch` set to the disposable project. This writes one comparison class in the copy.

```powershell
$compare = (git show c702a53:Assets/BelowTheSurface/Runtime/Multiplayer/SteamWorld.cs | Out-String).Replace('class SteamWorld','class JimmyWorld').Replace('Encode(CoopState s)','Encode(WorldState s)')
if ($compare -notmatch 'class JimmyWorld') { throw 'Missing codec fixture' }
Set-Content -LiteralPath "$scratch/Assets/JimmyWorld.cs" -Value $compare -Encoding UTF8
```

The invocation for each row uses the installed Unity editor. Substitute the method, flags and log name. Launch one editor process per row and wait for its exit. Leave off the flags for an empty cell. A batch fixture ending in Play Mode exits itself.

```text
Unity.exe -projectPath <scratch> -batchmode -force-d3d11 -screen-width 1600 -screen-height 900 -logFile <log> -diveStudy -executeMethod <method> <flags>
```

| Log | Method | Flags | Observed |
|---|---|---|---|
| wire129 | NetworkCheck.Run | -quit | Seven payload sizes and simulated delay and loss. WIRE OK |
| reef127 | ReefCheck.Run | | 232 passed |
| fleet127 | FleetCheck.Run | | 6,279 passed |
| fleetcrews127 | FleetCheck.RunCrews | | 3,427 passed |
| fleetrejoin126 | FleetCheck.RunRejoin | | 10 passed, including 542.75 m route restored on departure |
| harbor126 | HarborCheck.Run | | 390 passed |
| voice127 | DialogueCheck.Run | -quit | 276 passed, no approved voice clips |
| marine127 | HousingCheck.Run | -marine | 90 passed |
| restoreMarine127 | HousingCheck.Run | -restoreMarine | 6 passed |
| housing128 | HousingCheck.Run | | 262 passed |
| collection128 | HousingCheck.Run | -collection | 73 passed |
| neighbors128 | HousingCheck.Run | -neighbors | 73 passed, six local actors on independent islands |
| menus129 | HousingCheck.Run | -menus | 168 passed |
| title130 | TitleCheck.Run | | 58 passed, 12 visits at four sizes, offline |
| tideQA129 | HousingCheck.Run | -vault -blockedShelf | 1,142 passed |
| tideRestore129 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA130 | HousingCheck.Run | -vault | 1,153 passed |
| tideRestore130 | HousingCheck.Run | -restoreVault | 61 passed |
| foundry141 | FoundryCheck.Run | -quit | 347 models, 694 meshes, 3,252,164 vertices, 3,725,000 triangles, no reported issues |
| tideQA141 | HousingCheck.Run | -vault -blockedShelf | 1,225 passed |
| tideRestore141 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA144 | HousingCheck.Run | -vault -blockedShelf | 1,226 passed |
| tideRestore144 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA146 | HousingCheck.Run | -vault -blockedShelf | 1,233 passed, including a controlled descent to 48 m |
| tideRestore146 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA148 | HousingCheck.Run | -vault -blockedShelf | 1,271 passed, including town refits and six crossings |
| tideRestore148 | HousingCheck.Run | -restoreVault | 61 passed |
| title149 | TitleCheck.Run | | 62 passed, includes station controls |
| menus149 | HousingCheck.Run | -menus | 168 passed |
| foundry149 | FoundryCheck.Run | -quit | 351 models, 702 meshes, 3,323,355 vertices, 3,806,260 triangles |
| tideQA150 | HousingCheck.Run | -vault -blockedShelf | 1,280 passed, includes real shelf, six foot contacts, stride and anchor recovery |
| tideRestore150 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA155 | HousingCheck.Run | -vault -blockedShelf | 1,312 passed |
| tideRestore155 | HousingCheck.Run | -restoreVault | 61 passed |
| title157 | TitleCheck.Run | | 66 passed, including three wildlife stages and independent page turns |
| tideQA157 | HousingCheck.Run | -vault | 1,312 passed |
| tideRestore157 | HousingCheck.Run | -restoreVault | 61 passed |
| foundry157 | FoundryCheck.Run | -quit | 356 models, 712 meshes, 3,391,209 vertices, 3,880,600 triangles. Zero reported issues. |
| deck157 | PassageBench.Run | -nearPetrel -glide -deck | Completed on the fixed shelf |
| deck165 | PassageBench.Run | -nearPetrel -glide -deck | Fixed shelf. Camera alignment 0.999, sighting earned. Partial canopy obstruction. |
| title165 | TitleCheck.Run | | 66 passed |
| tideQA165 | HousingCheck.Run | -vault -blockedShelf | 1,341 passed |
| tideRestore165 | HousingCheck.Run | -restoreVault | 61 passed |
| deck167 | PassageBench.Run | -nearPetrel -glide -deck -rail | Attached at rail. Exclude detached bow and level market shot. |
| tideQA167 | HousingCheck.Run | -vault | 1,345 passed |
| tideRestore167 | HousingCheck.Run | -restoreVault | 61 passed |
| tideQA171 and tideRestore171 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,361 passed then 61 after restart |
| title171 | TitleCheck.Run | | 70 checks |
| voice171 | DialogueCheck.Run | -quit | 276 passed, no approved recordings |
| wire171 | NetworkCheck.Run | -quit | WIRE OK |
| deck172 | PassageBench.Run | -nearPetrel -glide -deck -rail -firstLight | Measured separate light, camera, swim and sighting intervals |
| foundry173 | FoundryCheck.Run | -quit | 361 models, 722 meshes, 3,504,827 vertices, 4,015,852 triangles. Zero reported issues. |
| tideQA174 and tideRestore174 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,389 passed then 62 after restart |
| title174 | TitleCheck.Run | | 70 passed |
| tideQA175 and tideQA177 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,397 passed and 62 cold in each run |
| foundry177 | FoundryCheck.Run | -quit | 366 models, 732 meshes, 3,568,076 vertices, 4,084,154 triangles, zero issues |
| deck176 and deck177 | PassageBench.Run | -nearPetrel -glide -deck -rail -firstLight -slices | Traced the turn delay to the UI canvas |
| deck178 | PassageBench.Run | Same plus -deferPrompt | 101.89 ms when enabling the prompt with a stationary camera |
| deck179 | PassageBench.Run | Same as deck177 with temporary glyph timing | 101.43 ms at font load. 1.55 ms between canvas callbacks. Turn peak 9.9 ms |
| tideQA180 and tideRestore180 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,459 passed then 62 after restart |
| deck180 | PassageBench.Run | -nearPetrel -glide -deck -rail -firstLight -slices | 1.38 ms between canvas callbacks. First turn peak 8.0 ms. Repeat turn peak 8.9 ms. |
| foundry180 | FoundryCheck.Run | -quit | 372 models, 744 meshes, 3,625,533 vertices, 4,151,918 triangles. No issues. |
| tideQA181 and tideRestore181 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,465 passed then 62 after restart |
| title181 | TitleCheck.Run | | 70 passed |
| tideQA182 and tideRestore182 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,502 passed and 63 after restart |
| foundry182 | FoundryCheck.Run | -quit | 377 models, 754 meshes, 3,701,558 vertices and 4,265,290 triangles. No issues. |
| tideQA183 and tideRestore183 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,565 passed and 64 after restart |
| foundry183 | FoundryCheck.Run | -quit | 381 models, 762 meshes, 3,764,086 vertices and 4,339,376 triangles. No issues. |
| tideQA184 | HousingCheck.Run | -vault -blockedShelf | One incorrect price assertion. Changed the comparison to check both the original price and the recorded depth. |
| tideQA185 | HousingCheck.Run | -vault -blockedShelf | CS0136 on a local in the pump gallery. Renamed it. |
| tideQA186 and tideRestore186 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,583 passed and 65 after restart |
| foundry186 and title186 | FoundryCheck.Run and TitleCheck.Run | -quit for Foundry only | 389 exports and 778 meshes. 70 title checks passed. |
| tideQA187 and tideRestore187 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,587 passed and 65 after restart. Includes edited films. |
| foundry187 | FoundryCheck.Run | -quit | 393 exports, 786 meshes, 4,507,452 triangles. No issues. |
| tideQA188 and tideRestore188 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,594 passed and 65 after restart. Includes all ten trials, 270 six-leg simulations, a late cinema clock and saved rail cases. |
| foundry188 | FoundryCheck.Run | -quit | 398 exports, 796 meshes, 3,962,674 vertices and 4,582,642 triangles. No issues. |
| title188 | TitleCheck.Run | no extra options | Failed on two Rotate buttons at 2560. Renamed the car-order control Lead car. |
| wire193 | NetworkCheck.Run | -quit | Seven payloads, delay, loss and 256 split UTF-8 messages over TCP. |
| title193 | TitleCheck.Run | no extra options | All 70 passed including the car-order control. |
| foundry193 | FoundryCheck.Run | -quit | 398 models, 796 meshes and 4,582,642 triangles. |
| tideQA193 and tideRestore193 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,600 and 65 passed. Includes filtered visitor packets and ice navigation. |
| fleet193 | FleetCheck.Run | no extra options | 6,283 checks passed. Includes draining airlocks, sealed hatches and rising water. |
| tideQA197 and tideRestore197 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,655 and 65 passed. Includes all 5,040 bottle reroutes, six favorites, setting permutations and walking the three cars. |
| foundry197 | FoundryCheck.Run | -quit | 402 models, 804 meshes, 3,986,149 vertices and 4,609,624 triangles. |
| title197 | TitleCheck.Run | no extra options | 70 passed. |
| tideQA198 and tideRestore198 | HousingCheck.Run | -vault -blockedShelf then -restoreVault | 1,659 and 65 passed. Mine junction, two exits and no-route warning. |
| tideQA200 | HousingCheck.Run | -vault -blockedShelf | 1,669 passed. Direct carriage hit a tower. Increased the run-in to clear both capsules. Both gallery crossings passed. |
| tideQA202 and tideRestore202 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | Four failed on the low broken rim and one dependent restore check. Lowered the solid collider to match the unrepaired wall. Both rail grades within 2 mm. |
| foundry202 | FoundryCheck.Run | -quit | 408 models, 816 meshes, 4,087,103 vertices and 4,712,036 triangles. Blender verified 77 sources and 537 image references. |
| title202 | TitleCheck.Run | no extra options | 70 passed. |
| tideQA203 and tideRestore203 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,680 and 67 passed. Includes the rim fix, spring receipt, sealed bulkhead, medal views, full cable paths and both gallery crossings. |
| tideQA205 and tideRestore205 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,703 and 67 passed. Inspected a flight refit, cancelled, saved at camp and restored all three designs. Visual review caught a reversed propeller mount. |
| foundry205 | FoundryCheck.Run | -quit | 412 models, 824 meshes, 4,149,062 vertices and 4,771,658 triangles. Blender checked 78 source files with 544 image references. |
| title205 | TitleCheck.Run | no extra options | 70 passed. |
| tideQA207 and tideRestore207 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,716 and 67 passed. Exclusive helm, expiry, disconnect, real crossing, overview guard, and 1,097 vertices within the alignment tolerance on each propeller guard. |
| tideQA210, tideRestore210 and title210 | HousingCheck.Run and TitleCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault. Run title separately | 1,723, 68 and 70 passed. |
| tideQA211 and tideRestore211 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,725 and 68 passed. Swam both ways, checked the desk, thirty ordered vessel pairs, all eight seams and persistence. |
| foundry211 | FoundryCheck.Run | -quit | 416 models, 832 objects, 4,214,200 imported vertices and 4,837,428 triangles. Separate Blender inspection covered 79 sources and 551 image references. |
| tideQA213 and tideRestore213 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,725 and 68 passed again. |
| tideQA216 and tideRestore216 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 1,843 and 68 passed. Chamber routes, twelve atlas entries, six patients, bad input and in-progress saves. Run 217 subsequently caught a skipped final chamber on fast runs. |
| tideQA219, tideRestore219 and title219 | HousingCheck.Run and TitleCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault. Run title separately | 1,886, 68 and 70 passed. Hidden hall creation, cancellation and reuse, full calf routes, three hulls, deck reach, interlocks and gear restore. |
| foundry219 | FoundryCheck.Run | -quit | 424 models, 848 imported meshes, 4,407,334 vertices and 5,083,874 triangles. Blender source audit checked 81 files and 565 image references. No reported issues. |
| tideQA221, tideRestore221 and title221 | HousingCheck.Run and TitleCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault. Run title separately | 3,032, 68 and 70 passed on the earlier revision. |
| WindowsClient220 | BelowTheSurface.Editor.CoopBuild.WindowsClient | -quit -nographics | Build input predates the shader repair. Lost Fleet failed at line 15 on DX11 and DX12. |
| pair222 | PassagePair.Run | Run-PassagePair.ps1 | Visits 1–3 passed. The fourth visitor disconnected during nursery inspection. Replaced a misleading follow-on flight failure with a connection check. |
| foundry223, tideQA223 and tideRestore223 | FoundryCheck.Run and HousingCheck.Run | As above | Unity data store still in use after the paired run. Import and new save did not run. Restore on the earlier receipt passed 66 and missed two expedition checks. Repeat in a clean sequence. |
| title223 | TitleCheck.Run | no extra options | Unity could not open its data store. The next title check was on 225. |
| foundry224 | FoundryCheck.Run | -quit | 424 models, 848 meshes, 4,407,334 vertices and 5,083,874 triangles. Fourteen shaders with 47 requested passes on Direct3D 11. Zero reported issues. |
| tideQA224 and tideRestore224 | HousingCheck.Run | -settleEditor -vault -blockedShelf then -settleEditor -restoreVault | 3,374 and 68 passed. The earlier two restart misses cleared after a fresh voyage. Adjusted the overhead camera in the two-tide city. |
| tideQA225, tideRestore225 and title225 | HousingCheck.Run and TitleCheck.Run | As above, then title separately | 3,478, 68 and 70 passed. Includes the new spillway room, loaded refit logic, wreck copy, reconstruction, rewilding and alternate oxygen replay. |
| pair226 | PassagePair.Run | Run-PassagePair.ps1 | Host 177, then 12, 10, 19, 39 and 34 on separate guest launches. A visitor observed both parents and failed to collect a ready fry. The host collected the same fish once. The fixture advanced the brood timer. The reason for the earlier disconnect remains unconfirmed. |
| WindowsClient220 and LinuxServer220 | BelowTheSurface.Editor.CoopBuild | WindowsClient or LinuxServer with -batchmode -nographics -quit | Windows failed on both shader backends. Linux server succeeded. |
| WindowsClient225 and LinuxServer225 | Same strict builds in the player copy | No test scripts in Assets. Same runtime and assets as 225. | Both exited zero and reported success. Verified executables, engine libraries and credits. No Steam session or deployment. |
| tideQA227, tideRestore227 and title227 | HousingCheck.Run and TitleCheck.Run | -settleEditor for play mode | 3,608 gameplay passes and two misses with low oxygen in the test. 69 restore and 70 title checks passed. |
| housing227, marine227 and restoreMarine227 | HousingCheck.Run | -settleEditor, with -marine or -restoreMarine for the last two | 262 housing, 90 Marine Lab and six lab restart checks passed. |
| wire227 and voice227 | NetworkCheck.Run and DialogueCheck.Run | -quit | WIRE OK and 276 dialogue checks passed. |
| foundry228 and tideQA228 | FoundryCheck.Run and HousingCheck.Run | -quit for assets, -settleEditor -vault -blockedShelf for gameplay | 424 models and 47 D3D11 shader passes clean. One gameplay assertion expected the first page bit even on later pages. Corrected the test to use the selected page. |
| tideQA229, tideRestore229 and title229 | HousingCheck.Run and TitleCheck.Run | -settleEditor -vault -blockedShelf, then -settleEditor -restoreVault and separate title run | 3,646 gameplay, 69 cold restore and 70 title checks passed. |
| WindowsClient229 and LinuxServer229 | CoopBuild.WindowsClient and CoopBuild.LinuxServer | Strict builds in a clean player copy without test scripts | Both builds reported success and exited zero. No deployment or live Steam session. |
| pair230 | PassagePair.Run | Run-PassagePair.ps1 with two isolated editors on loopback | 297 checks passed. Host 180, then 12, 10, 19, 42 and 34 on five guest launches. Checked guest optic selection and isolation, nursery permissions and separate ring courses. |

For the recording session, run `python -B ArtSource/LastSignal/dialogue.py --check` from the game root. Follow the [recording handoff](../../ArtSource/LastSignal/Session/README.md). Keep private masters, permissions and performer details outside Git.

## Terrain and Shipwright results

| Check | Local result |
| --- | --- |
| Standalone 298 | Strict Windows client and Linux dedicated server builds succeeded with 4ac4702 included. No compiler errors. Linux still reports CS0414 for KelpForest.deepestRange, detailedRange and nearSurfaceRange. |
| Integration 298 | Fast-forwarded to 4ac4702 after work on the harbor. Verified the incoming panel, font and multiplayer changes in all three isolated projects. All 70 title checks passed at 1280 × 720, 1024 × 768, 1920 × 1080 and 2560 × 1080. The incoming PredatorPacketCheck retained all 13 hunt phases with zero and 200 pearls, then rejected 255. The editor used its offline setup. No live lobby, beta stamp, player backup or upload was made. |
| Harbor 295–297 | The 34 checks covered both retired banks, 18 fish in the Lagoon, a replica, both side aisles, storm recovery, four home tiers, the work pier, bridge, underwater supports and the reef beneath the keel. Reviewed the view from the settee, both windows, the full school, the pier, the stern drive, the submerged piles and the bridge wreck. |
| Competitive 294–297 | Runs 294 and 295 each passed 73 checks. A new layout in 296 exposed two submerged rock bases inside the ship clearance margin. Fitted the rotated reef bounds to the channel. Run 297 passed all 105 checks with six local actors, including five actual gaps and 32 extra layout seeds. All 37 kept the original limits of more than 25 m to the hull lanes and more than 1.86 m to the walkway axis. Verified plot assignment, gaps, rebuilt bridge spans, walking between homes, visiting, ownership, upgrades, departure, return, hiding the row for the sailor and leaving collision active for visitors. |
| Model survey 297 | Checked all 794 imported models after adding KeelReef. Unity read 1,651 meshes with 17,686,332 vertices and 14,567,740 triangles across detail levels. No empty assets, missing normals, missing UV0, missing tangents, short normals, nonfinite positions, unbound material slots or shader errors on the four assigned import shaders. Separately read the 28 meshes in Brassfin.blend and Pelagic.blend with Blender. Unity ignores their Source~ folder. These counts are an inventory, not the frame cost. |
| Voyage 287 | 3,891 gameplay assertions and 77 on cold restore. Covered all three film locations, aim, obstruction, invalid and duplicate claims, the private roll, progression and journal images. |
| Crew 287 and 298 | Both runs passed 319 checks across one host (187) and five successive visitors (14, 12, 21, 47, 38) over loopback. The visitor recovered the Petrel frame and received the updated roll while the host kept an unclaimed camera. |
| Weather 288 | Passed 214 checks on five passing vessels and 49 deck lanterns on 11 hulls. Bluebell at 150 m scored 24.224 in clear weather, 0.012 in a gale and 0.000 in dense mist. In the same dense mist at 15 m it scored 21.312. This is a controlled silhouette comparison, separate from the fixed pier camera. |
| Shipwright 291 | Passed 221 checks. Rendered 23 hulls and five shop pages. Tested the light switch through 18 refits, then a twin drive with opposing rotors, fixed housings, machining UVs and the player shader. Over 96 views the runtime tested 110,512 scenery candidates, rejected 11,233 and skipped 2,707,184 triangles in total. View-dependent counts vary with the shelf. They do not measure frame rate. |
| Import 287 and 291 | The Haven audit passed 440 models with 880 meshes, 4,562,010 vertices and 5,268,976 triangles. The first wider scan found an empty island trim mesh and two drive parts without UVs. Replaced the empty mesh with 84 ledges, restored the source to the shipped solid and unwrapped the rotor and housing. Compared all 1,648 original collision triangles in the exported FBXs. The packaged Windows test passed all 21 collision probes. |
| Crew 272 | 315 checks across one host (185) and five guest launches (14, 12, 21, 47, 36) on loopback. Verified the guest's spring allowance with the revised vent and the sealed chart vote. Two separate Steam accounts still need a live test. |
| Voyage 272 | 3,860 gameplay checks and 70 on cold restore. The Shipwright study added 192, including plate bindings, all 23 hull renders and five shop pages. The near and far counters read the surviving batches after occlusion. |
| Terrain 270 and 272 | Each passed 252 assertions, including 24 fresh spring surveys, 48 mine and arch sites, 1,440 clear lane probes and 1,920 roof probes. Widened shelter clearance to the outer edge of the actual 3.8 m healing band. Sampled 32 directions per spring just inside the boundary. Retained existing survey coordinates. |
| Standalone 272 | Strict Windows client and Linux server builds succeeded. The Linux build reports the same three unused KelpForest fields. The packaged Windows collision probe passed all 21 meshes including the rebuilt spring. |
| Art 272 | Unity loaded the 17 revised stone meshes from the eight habitat definitions. Their GUIDs, mesh IDs and bounds matched the originals at six decimal places. The 11 crags and six arches contain 67,824 near triangles in total. Tested normals, tangent data, paint, exposure, sheltered and open surfaces. The separate Haven audit passed 440 models and 880 meshes with 4,552,880 vertices and 5,257,576 triangles. |
| Soundings 269 and 272 | The first Blender rebuild changed the material samples on unrelated gear. Restored their original component samples. Only SpringSolid and SpringTrim changed in a comparison of 110 position, UV and color arrays across 22 source meshes. Reviewed the remodeled spring, the near rock and four wider views on the fixed shelf. |
| Shipwright 272 | The two 96-view runs exercised different scenery. The revised run tested 112,671 candidates, culled 17,560 and skipped 3,830,582 triangles. All 23 hulls and five pages rendered. See the matched mesh calculation below. |
| Petrel 266 | Foundry inspected 440 models, 880 meshes, 4,565,378 vertices and 5,266,502 triangles. Zero audit issues. Reviewed the new grotto at the lamp, the spring approach and the course in Unity. |
| Terrain 264 and 267 | Each run passed 228 checks. All 24 fresh surveys kept the tested 2.6 m spring footprint clear of arch shelters. The 48 tested mine and arch sites passed all 1,440 swim lane and 1,920 roof probes. At a negative tile corner, four separate contact maps survived unloading, cell reuse and reactivation without leaving a shadow from the wrong site. |
| Voyage 265–267 | Run 265 caught a fixture that supplied a completed chart with no turns played. It now plays all six legs, checks that the visitor sees only the latest sounding and verifies that the full chart appears at docking. Runs 266 and 267 each passed 3,860 checks and 70 on cold restore. The chart tests include 2,187 forecasts, 27 steering routes, three solo mates and a saved fuel comparison. |
| Crew 267 | 185 host checks plus 14, 12, 21, 47 and 36 across five guest launches. All 315 passed in two editors on one machine. The guest submitted a sealed route. Both editors agreed on the winner and forecast, and the visitor kept a separate log. Separate Steam accounts still need a live test. |
| Standalone 267 | Strict Windows client and Linux dedicated server builds succeeded. The server still reports the three unused KelpForest fields. |
| Packaged collision 267 | The Windows collision player hit all 21 meshes. No CollisionMeshData errors appeared. |
| Foundry 254 | 440 imported models, 880 meshes, 4,546,261 vertices and 5,240,062 triangles across the export set. 15 Haven shaders, 48 requested passes. Zero audit issues. These are asset totals, not a frame budget. |
| Standalone collision 243 | The Windows player hit all 21 exports including MarineGannetGallerySolid, MarineGannetCartSolid and MarineMorrowCutSolid. |
| Dialogue and title 255 | 276 dialogue checks with text fallback and 70 title checks at four resolutions. Zero new voice clips. |
| Voyage 257 | 3,834 gameplay assertions and 69 on cold restore. Includes the eight-point support test, postcard metadata and the relay. |
| Shipwright 257 | 192 assertions including 1,000 finish IDs against 23 hull bindings, a render per hull, five shop pages, restore and saved-world deletion. Each binding was checked in code. Only selected designs were visually inspected. |
| Occlusion 257 | 96 camera views tested 108,370 scenery instances, culled 5,703 submissions and skipped 1,315,612 triangles in total. Counts depend on world, camera path and level of detail. Frame rate on target PCs remains unmeasured. |
| Network 258 | Completed split TCP frames, a held writer and latency and loss simulation. One current world and four ordered commands survived 512 queued snapshots. Excess reliable traffic still trips the original 128-message limit. |
| Crew 258 | 181 host checks plus 14, 12, 21, 44 and 36 across five guest visits. Total 308. Two separate Unity processes used loopback on one computer. |
| Terrain 260 | 194 checks over 24 surveyed worlds. All 24 Gannet mines and 24 Morrow arches shared their visible and collision geometry. 1,440 lane rays cleared both approaches and 1,920 roof rays found cover. All sampled peaks were underwater. |
| Reef and Harbor 258 | 232 reef and 390 harbor checks. |
| Fleet 258 | 6,288 fleet, 3,425 crew and 10 rejoin checks. The suite script now expects CREWS and REJOIN for their respective methods. |
| Blender 5.3 review | All six generators rebuilt into isolated folders. Compared mesh positions, UVs and vertex colors in the editable sources and checked external texture paths. The grain table stabilizes connected part variation across different Blender worker counts. |
| Standalone 258 | Both the strict Windows client and Linux dedicated build succeeded. The server reports the three existing unused KelpForest distance fields. No release or deployment. |

For a separate terrain pass use **HousingCheck.Run -diveStudy -settleEditor -vault -terrainStudy** in the isolated editor. Run 259 returned the first child renderer, which belonged to the vegetation. Run 260 resolves the renderer on the actual mesh collider. Ray checks and seeds stayed the same. These checks cover the bank collider only. Use the controller route in the gameplay suite to exercise rails and equipment as well.

Run 257 disconnected the fourth visitor during nursery inspection. The host's LAN queue hit its limit. World updates now use the existing compact world format. An unsent sample can be superseded. In-flight data, receipts and action order are preserved. The repeat passed through parent inspection, denial of the visitor’s collection and a single hatch for the owner. Match Steam lobby 63, gameplay 56, LAN 50 and dedicated 44 on both ends.

## Two local players

Copy PassagePair.cs and FleetPair.cs from ArtSource/Haven into the root of Assets in two separate, already imported and closed test projects. Set the host company to **UnchartedIsolatedQA** and the guest company to **UnchartedGuestQA** before the initial imports. Use matching project code. With the Unity executable and both paths assigned, run from the repository root.

```powershell
& .\ArtSource\Haven\Run-PassagePair.ps1 -Unity $editor -HostProject $hostCopy -GuestProject $guestCopy
```

Boat anchors are temporarily disabled by `BoatPrefab.AnchorsEnabled`. Keep the authored rig, saved upgrade levels and network fields intact. The pilot releases the controls to let the hull coast to a stop.

For the two-player boat test, add `-Fleet` to that command. Each editor must finish all 18 hulls in order. The host refits and places both sailors at the start of the gangway. They walk aboard, the host walks back to launch from the pier, both take turns steering and releasing the helm, and the guest docks. Pressing Space at the helm must leave the pilot in control with no winch activity or anchor prompt. The runner temporarily allows keyboard input in the two unfocused test editors and logs the corresponding world snapshots. Use `HousingCheck.Run -settleEditor -mooringCrew` for the opposite launch order, clear bow and rescue rig checks, and a manual winch request that must be ignored.

During each scripted turn keep the mouse still. `FLEET VIEW` records the change in rendered hull and eye headings after the first-person animation pass. Count a freeze when the hull turns more than 0.05° and the view changes less than 0.005° in the same frame. Each pilot needs a moving sample, zero freezes, less than 0.1° peak disagreement and less than 0.1° camera roll. Compare the two `FLEET SITE` coordinates after the first turn near the pier.

Run the same command with `-FirstDive` for a shorter two-player route on Tidefin. Both players walk on, the host launches from the pier and steers toward the marked site, and both clients must see the same coordinates. At the buoy the pilot presses E to let go of the oars. Both players must be on deck, inside the marked area and looking at the rescue rope objective.

#### Steering and drift

`FLEET MOTION` measures the rendered deck independently of the camera. Each player needs 36 records, one as pilot and one as passenger on each hull. Align the start to the first visible turn above 12°/s. Sample 0.14–0.48 s after that point to exclude the rudder ramp and key release. Require at least four frames, no rotation below 0.1°/s, no spike above 120°/s and no eye-to-deck error above 0.1° in a frame. The fastest skiff normally turns at 96°/s. During the first pilot's `-Tidal` leg, sample 1.34–1.70 s after that same visible turn. Require at least four frames with horizontal movement on every one. An unattended boat should stay still once it has coasted to a stop.

In the mooring check, watch for both directions of `continuous cast off beside timber`. This exercises the stern when pulling out and the bow when reversing. Each physics step must turn in the commanded direction, remain clear of the rotated face and keep the sideways assist bounded. Keep the existing checks for solid rocks and narrow channels.

For Steam sign-off use two distinct accounts, invite the guest to a private Cooperative voyage and verify both players enter through the title screen. Take turns steering each hull alongside the pier and in open water. Check the view from the wheel and from a stationary position on deck through a sustained turn and a current return, then swap pilots. Check for a clear port bow, try Space at the helm and dock from both roles. Capture both screens and note ping, loss and time of any pause. A private host smoke test, a local socket test and the LAN runner cannot verify remote Steam admission or relay behavior.

#### Offshore sailing

Run `Run-PassagePair.ps1` with `-Tidal` on the two isolated copies for the full fleet route with a current. In these copies the runner lets the fixture sample the outer tide on the first pilot's leg, after the normal steering check. The sampling coordinate moves offshore for 0.62 s. The boat and crew stay in the harbor with live input and collisions. Require a measured inward displacement, both sailors aboard, both pilots releasing the controls without lowering an anchor, and a successful guest docking on all 18 boats. Match each `FLEET BANK` record across the two editors, including the wreck cell, variation and loot roll. Check the snapshots as in the ordinary fleet test.

Run `HousingCheck.Run -settleEditor -mooringCrew` in the isolated host project. For every hull, the fixture drives the actual movement calculation at full power toward all four edges and all four corners at 30, 60 or 120 steps per second. The ship must keep moving, turn back inside the tide line, stay within the chart, and hold its position when stopped. Check a rotated pier impact, a glancing scrape, grounding, backing off and crossing the starter suit's former stop. Watch for `TIDAL` samples and require zero misses.

Add `-outerRevisit` to the housing command to check the outer chart. The fixture checks wrecks in 112 sectors, visits a second bank and returns after clearing the terrain cache. The saved find must stay claimed and a second survey must leave the player's balance unchanged. It also checks merchant clearance and the warning sound import. Coordinates are supplied by the fixture. Its arrival and clearance times are simulated voyage times.

For a visual check sail offshore beyond the original passage. Look for paired flashes on the red reef buoys and a gold light over the wreck. Approach slowly, listen for a single horn and use the depth shown at the helm to decide whether to dive. Reverse into deeper water after grounding. On the chart perimeter, watch for the outer line of warning buoys. Turning back must remain possible with the throttle held and the hull must stay still in the tide after the pilot lets go and the hull slows to a stop.

For a manual First Dive check, leave the pier on a fresh voyage. Look straight out from the house along the centre of the pier. One buoy should mark the shallow edge of the first drop. Follow the turn cue from the broadside berth and head for its gold light. Stopping at the pier must leave the buoy objective active. Inside the marked area, press the displayed interact key (E by default) to let go of the helm. Wait for the boat to stop and follow the rescue rope prompt. If the boat stops outside the marked area, take the helm and try again. Verify the rope step survives a reload and older saves with rope progress continue their next lesson.

The runner checks project identities and temporarily restricts the test listener to loopback. It bypasses network discovery, keeps a stable standalone identity across guest launches and restores those two source files in the test copies in a finally block. The game exchanges real framed LAN messages. The fixture supplies some player positions, dial settings and certification. The fixture explicitly initializes the display controller after the initial guest return failed to load in batch mode.

Runs 189 and 190 stopped around a slow arrival and rescue. The client now allows time after the actual join request. The reader rechecks available data after polling a socket. The fourth guest now signals receipt of the late craft snapshot. Run 194 stalled at the winch on visit three. The harness can retry the original unacknowledged request up to three times without advancing its revision. Run 196 passed on its first winch request. It had 127 host and 12, 10, 19, 22 and 11 guest checks. Attempted a forbidden installation, repeated an authorized packet, operated the crane, tried a forbidden sale, synced a timed premiere, resolved the first train case and rejoined with the detector. This exercises the LAN path over loopback. Hardware, Steam and sustained play remain open.

Run 199 stalled at a guest checkpoint with a misaligned movement heading. In 201 both copies point the motor as well as the camera at the next mark. The host completed a sealed route while the guest carried a different floating letter. The guest also walked and stamped a rear ticket independently of the conductor. Run 201 passed 138 host and 12, 10, 19, 23 and 20 guest checks.

Run 204 stopped while the guest waited for the increased oxygen after its draw. In 206 the empty receipt arrived with an older diver pose still showing 53.66, while the host had already credited the guest to 73.65. Test the revision immediately and wait up to 2.5 seconds for the independently transmitted air reading. No gameplay timing was changed. Run 206 passed 148 host and 12, 10, 19, 23 and 28 guest checks including the hot spring, both competing draws, a vest pull and a vent.

Run 212 passed 168 host and 12, 10, 19, 31 and 34 guest checks. A guest completed the board, collected a rank and the personal grant in the lodge and chose Conservator. The host refused stale requests and a second payout. The next guest launch recovered the selection and the receipt.

Run 208 passed 162 host and 12, 10, 19, 26 and 33 guest checks. The independent guest steered a shared airship across the lodge chart. The host refused an early mooring and could not take the helm mid-flight. The guest reached the correct lake and relinquished control. In the water, the guest saw a single hose and rising air, cancelled, offered a tether, rejected a stale release and detached it. No Editor Search startup exception appeared in these six logs.

Run 143 passed 61 checks in the host and 11, 9, 14 and 10 on four guest launches. The guest sent stale and duplicate turns, disconnected while the hatch opened, returned to copy a personal plan and saw it after restarting. The host still had to claim a separate copy. The guest boarded the Pelican in navigation, took the helm and descended over 268 frames. The largest measured single frame displacement was 0.029 m. After the guest disconnected underwater the host took over. The returning guest saw an occupied boat without automatically regaining a seat. The host depleted the battery in the fixture. Both processes observed recovery. Still pending are two computers, Steam transport, noisy links and ordinary manual input.

Run 153 passed 65 host checks and 11, 9, 18 and 10 on the guest. Run 151 had stalled waiting for the Walking Harbor to disappear. JsonUtility deserialized an empty pack with version zero. The guest now removes that record. The repeated winch command only changed the canvas once. The guest saw the town cross the shelf over 432 frames with a largest step of 0.00989 m, then saw the town removed. The trip continued to the sub. The guest piloted it over 290 frames with a peak step of 0.032 m.

The five-launch test first failed at the handoff in run 158. Elapsed host time was a poor check that the guest had received its seat. Run 162 used a mark from the navigator before handing off. This passed 84 host checks, then 12, 10, 19, 14 and 11 guest checks. The pilot moved over 272 frames, peak step 0.027 m. Guest four witnessed the battery recovery, returned to the shared pier, failed to fit outside, fitted inside and retried. The fifth launch retained the guest's own computer and equipped its detector. Only the visitor got a gauge. The fixture provides the positions for the critical approach and the lodge interior. This does not exclude every possible cause of the earlier timing failure.

Run 217 stopped during the fourth guest launch. A fast lane could skip the final sighting when two chambers remained. The route now stops at the mouth. In 218 the host passed 173 checks and the five guest launches passed 12, 10, 19, 35 and 34. The fourth guest used the receiver and a sheltered fold, replayed the crossing packet without duplicating a note, guided the calf into open water and read the atlas. The captain remained the only player able to sign off on the case.

## Approach and memory

Run PassageBench.Run with the batch invocation above on a copy of d492e91 and a copy of the current project. Install the identical PassageBench.cs in both. Use -nearPetrel on the current copy to add dive sites. Add -glide to sample a 237-frame path starting 128 m from Stillwater and closing 0.5 m per frame. This deliberately accelerated camera path measures streaming. The control has no local Marine Lab changes. The candidate includes that pre-existing work. Do not assign the whole difference to any one update.

The camera renders to a 1600 by 900 target on quality level 0 with the same seed and initial position. The command line size alone was unreliable. Each stop has 70 warm-up frames followed by 128 timed frames. Values below are median and 95th percentile elapsed frame time in milliseconds, followed by Unity total allocated MiB. Draw and managed allocation counters were unavailable. These measurements include editor overhead and do not establish standalone frame rates or VRAM use.

| Stop | Control 138 | Candidate 144 |
|---|---|---|
| Shore | 6.44 / 8.18 / 1213 | 6.15 / 7.57 / 1266 |
| Open ledger | 6.12 / 7.53 / 1218 | 7.64 / 10.52 / 1276 |
| Anchored | 6.01 / 7.94 / 1232 | 6.04 / 7.49 / 1324 |
| Cold gale | 5.86 / 7.45 / 1233 | 6.17 / 8.19 / 1324 |
| Late night | 6.02 / 7.36 / 1233 | 5.87 / 7.18 / 1325 |
| Petrel | — | 5.07 / 6.56 / 1327 |
| Cavern | — | 4.91 / 6.87 / 1340 |
| Reef | — | 6.26 / 8.26 / 1365 |
| Stillwater | — | 6.63 / 8.83 / 1388 |
| Rotunda | — | 7.01 / 9.52 / 1392 |

Runs 131 and 132 reversed the order of testing. The earlier candidate 132 had 391 active renderers, 143 visible and 1,348 MiB allocated while anchored. With separate distant hulls, run 138 had 258 active, 107 visible and 1,324 MiB. A temporary trace in the test copy showed the wreck, mine, survey, reef and chart loading together. Run 144 spaced out distant work, read models in advance and generated blank chart paper in rows. No player marks enter the blank cache. The sample peak during departure fell from 220.1 to 123.6 ms, versus 56.8 ms on the control. Direct arrival at Stillwater fell from 155.5 to 109.8 ms. The two near returns went from 31.4 and 29.3 ms to 13.9 and 14.8 ms. Run glide144 peaked at 60.70 ms near 26 m. The initial shore load still spiked to 673.7 ms in candidate144. Recheck these hitches, crowded menus, the sub interior, migration, remote views and long-term memory on target hardware.

Run 157 added the night school, the market at anchor, a staffed station and the Pelican helm on the fixed shelf. Median / 95th percentile ms were 6.41 / 8.69, 6.65 / 7.94, 10.95 / 12.76 and 6.00 / 7.16 respectively. The initial night school frame took 111.4 ms. Before drawing conclusions from the seat views, check the actual camera direction and separate the first render from the sighting save. A full approach peaked at 27.35 ms, and initial harbor load still had a 629.4 ms frame.

Run 165 logged 1.74 ms in the sighting check, 3.86 ms to submit the first migration render and 114.08 ms until the next frame. It also compiled a changed ocean shader. The first shore render took 2,074.70 ms. Run 167 confirmed the one-frame migration delay at 112.8 ms, of which 108.4 ms was after submission. The later view from the rail had a median of 5.19 ms and a 95th percentile of 6.52 ms. The [rail capture](Review/HouseSeatrail.png) shows the glow. The control spawn looks across a canopy and needs a step to the rail. The second test warp lost platform contact. Test a physical walk to the bow and profile the cold path before making performance claims.

Run 172 verified the [rail](Review/HouseSeatrail.png) and [bow](Review/HouseSeatbow.png) with the capsule still attached. The measured peak while switching light was 7.3 ms. The turn toward the stern reached 111.2 ms. The surface and migration intervals were 7.8 ms and 9.2 ms. A sighting took 2.04 ms. This separates the operations without identifying the cause of the long frame.

Runs 176–180 isolated the first turn by timing individual player-loop stages. The 102 ms interval appeared during the canvas rebuild for the first Upgrade shop prompt. With the text component disabled, the stall moved to the moment the component was enabled again. Requesting the bold LegacyRuntime characters during loading moved about 101 ms of work out of the first interaction in this editor. Run 180 measured 6.18 ms median and 7.46 ms at the 95th percentile over 128 later frames looking toward the station. At migration the same figures were 6.76 ms and 8.40 ms. These include the manual camera render. Recheck in a player build and test other HUD scales. The first load still pays the font cost.

Runs 213–216 tracked a recurring delay 16.5 m south of the quay. With the phase timer active, 21.18 ms of the 26.07 ms frame was in script updates. A temporary trace in the isolated test copy found 18.19 ms in OuterBanks. The submerged Brine End railway was 95.64 m away and entered its full 96 m range. Run 216 read a single railway asset at a time starting 144 m away. The same frame took 14.49 ms. The peak moved to 73.5 m where the detailed quay arrived in a 24.50 ms frame. These are manual camera timings in the Editor, with no frame rate guarantee.

Run 219 built the chart room separately on the way into port and kept it hidden until the first diver reached 74 m. On the same 237-frame approach with the timer active, the maximum was 13.00 ms at 16.5 m. The staffed station median was 10.45 ms and 95th percentile 13.02 ms. Petrel was 5.93 / 8.22 ms and the port 6.42 / 8.55 ms. Check other seeds and simultaneous approaches before generalizing.

## Measuring the cost of the rock pass

In the Shipwright study, collect the 96 views and record the total visible scenery triangles and the number of near draws for each rock model. For each draw list, hold every transform and visible instance fixed. Replace only the triangles for each rock with its triangle count in the earlier FBX. The two columns therefore measure the same selection within each row. Every original count was cross-checked against the corresponding Unity total. The totals cover the garden batches only. The terrain mesh, spring, characters, boats and water are separate.

| 96-view selection | Near rock instances | Using previous meshes | Using new meshes | Increase |
| --- | ---: | ---: | ---: | ---: |
| PaintBefore272 | 1,018 | 76,609,660 | 78,865,612 | 2.94% |
| Paint272 | 1,246 | 72,610,858 | 75,279,922 | 3.68% |

The average extra geometry was about 23,500 and 27,803 triangles per view respectively. Occlusion was active in both selections. These figures do not establish any change in GPU time or frame rate. Recheck moving cameras, low quality and the switch to distant meshes on target hardware.

## What the checks cover

- The actual LoadingScreen and OceanTest scenes are used separately. TitleCheck binds an inactive Steam component before the menu loads. It clicks registered UI callbacks, checks controls fit the panel, opens trials and checks camera and target release at 1280×720, 1024×768, 1920×1080 and 2560×1080. It never hosts a lobby or opens the friends list.
- The first title test counted pooled targets by dimensions. The test now checks the named camera target. The wide display exposed a real problem with Restore access and then Settings. The title uses a minimum reference area of 1280×720.
- The reef and fleet suites exposed the missing weather premium, a half-health strike rounded to zero and several expectations from before the harbor and caption updates. Fleet checks the attack timing, actual hit, single damage event, cooldown, shield and recovery. The reef fixture uses ordinary prices to isolate the weather premium. Housing checks the changing buyer, stale receipts and quota separately.
- The challenge shelf is seed -1499002291. The Petrel checks include collision and movement through the arch, opposite diver states, two simultaneous open attempts, tracing a spare from a valid chart, independent plans and safe returns. Other cases supply positions, events and gear directly. These runs cannot establish every natural progression path.
- The shelf tests use a test-only license reader. They exercise all 27 presets per expansion, three-stop trials, six-stop rules, plan codes, a disposable world erase, owner change, lost license, temporary outage, reactivation and retained local films. No Steam license was issued. Access to the release campaigns stays disabled until configured.
- NetworkCheck simulates 50, 100, 150 and 200 ms with 1%, 3% and 5% loss. In the six-diver 3,900-fish stress case it measured 84,740 encoded bytes, 110,694 with the comparison codec and 654,603 as JSON. This covers the tested world message only. It excludes harbor updates and the cost of full save synchronization.
- The Unity Search indexing exception also appeared in the starting Marine Lab check before this update. Review the individual logs for new runtime errors independently of editor startup diagnostics. The optional -settleEditor flag lets two startup callback passes complete before the scene is opened. The exception did not appear in the vault or restart logs of runs 202 and 203. Inspect other launches separately.

## Before release

1. Use matching builds and disposable slots on two separate accounts. Run the [first dive](PLAYTEST.md) with one diver in the air bell and another outside. Change the dial together. Disconnect when the door moves, rejoin and compare the chart, hatch and both personal plans. Fit each plan and try the return route at low air.
2. In Story, test subtitle speed, audio level, missing take, pause, skip, clue replay and scene exit. Switch modes and check all Story speech is silent. Record and approve both parts before claiming performances.
3. With a guest, move catches between pack, icebox, collection, nursery and pond. Race the last eligible market sale, repeat a stale receipt and reload. Verify the saved IDs and cash. Check both the shared lodge and separate Competitive islands.
4. Return to a cave while linked. Interrupt rescue and leave during an encounter. Check normal visibility, air, movement, camera and HUD. Repeat on a vehicle handoff, pilot loss, rejoin, depleted battery and dock. Reconnect during a changed route and repeat the same claim.
5. Check full-size pack worlds, licensed host loss, reinstallation and offline Steam verification when those features and services are available. Use assigned test entitlements when available. No real charge is needed.
6. Review each pending item in the [progress table](../../UNCHARTED_DEPTHS_PROGRESS.md). Verify independent guests, hardware and platform behavior before considering release. LaunchCheck is a separate live Steam launcher and was intentionally left out of this isolated test matrix.
