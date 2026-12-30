# Below the Surface · Overnight playability report

**30 December 2026 · Original overnight baseline `1f6bc2a` · Follow-up includes `2f92376`**

**Follow-up.** Both terrain limits now pass with the complete original geometry. See [terrain and performance verification](TERRAIN_PERFORMANCE.md) for the new timings, visual checks, memory cost and remaining limits. The results below describe the overnight baseline. Existing Play Mode sessions keep their loaded code until restarted.

## What should feel different

- **Keep the find while spotted.** Stay within 2.15 m for 0.48 s with an unobstructed path. A guardian can spot you, pursue you or start a strike during the hold. Attack damage, forced capture, death, menu locks, ownership and ordinary item restrictions still apply. The hunt and trial instructions now tell you how to finish that last half-second.
- **Jump from the pier.** The moored deck and ramp use shore movement. The controller previously erased jump presses near a hull whenever it did not consider the player aboard. It now honors grounded presses and the existing grace time. A late midair press cannot trigger a second launch. Jump force, hull colliders, ladder range and the disabled anchor setting are unchanged.
- **Keep what you earn.** A trained claw could reach a pearl outside the 8 m helper radius and consume it without paying the diver. The claimant now receives one confirmed grant before removal. Eligible nearby helpers keep their bonus.
- **Trust the marker.** The old forward-only signal could reach 7,884 m, past the 7,488 m edge. Five chapters now use fixed chart locations and keep their bearing after you sail past. Manual steering ignores stale automatic legs without erasing their saved state. The Monk and Leviathan patrols were moved off a shoal and an island. Existing unlock IDs and reward bits stay the same.
- **Recover stalled discoveries.** The shaft keeps the original 66 candidates, then tests 48 more with full clearance. A cove that used to repeat a failed 154-point spiral every 12 seconds can search both flanks. The metal detector and digging now aim at the same point. A separate camera move in the test also needed correcting.
- **Know what the next purchase does.** First Dive shows the cash still needed for a pack and explains space versus air. Deep Exceptional fish no longer promise a single scoop at full net power. Closed-circuit suits distinguish unlimited pressure from the depth at which air stops draining.

## Exact priority results

| Scenario | Before | Final evidence · VERIFIED IN PLAY |
|---|---|---|
| Dock approach and second jump | BeforeDeck saw 0 successful takeoffs in 72 attempts. Walking back and climbing already worked. | BoardFinal passed 289/289 boarding assertions. All 18 hulls completed 54 dock crossings, 54 repeat jumps and 54 walks back across the seam at 30, 60 and 120 simulated Hz. Straight and offset approaches, lift 1.03–1.12 m. |
| Water, deck and control | The same input filter also affected a jump after walking onto a moored deck. | All 18 passed dockside water return, departure, stationary reboarding, a controlled moving climb and jump, docking and control release. Maximum measured sideways drift in the controlled steps was 0.002 m. A separate sailing test measured 0.018 m. Interrupted climbs, respawn and hold reload were repeated on Tidefin, Minnow and Solstice. |
| Pursuit and loot | BeforeLoot lost partial progress on detection. BeforePearl reproduced the unpaid long reach. | LootFinal passed 33/33. Idle, already spotted, detection mid-hold, windup, five trial seals, a visiting watch, lethal damage before award, damage after award, competing simulated seats, a solid wall, distance, a full pack and retry, coffer, 8.25 m pearl, duplicate claims and reload. A personal relic needs no bag slot. Each diver has one active watch. |
| Risk and escape | A direct ascent left the shark in pursuit. | With tier 2 equipment staged in the first hunt, the diver failed at 2.49 m, earned one tooth at 0.68 m during pursuit, hid in blue kelp, ascended and climbed in 13 simulated seconds. The ledger still had one tooth after reload. A separate Minnow test acquired the ladder during pursuit, then cleared the chase to isolate climbing. Fleet recorded 37 exposed hits at 50 damage. |

The hull set was Tidefin, Crownfin, Minnow, Sunskip, Bluebell, Verdigris, Marigold, Spindrift, Petrel, Sounder, Starveil, Redshift, Iceblink, Brasswake, Koiwind, Manta, Hadal and Solstice. The controller test drove the movement API, plus one virtual keyboard W and held Space crossing through prediction. Frame rates were controlled steps. The boat was moved and tilted deliberately. This does not cover every rail angle, a docking command midair, physical input hardware or open-water co-op under live packet loss.

## Coverage and evidence

Unity 6000.7.0f1 compiled the isolated project. No C# compile errors, shader errors or unhandled exception lines were found in the final runs. **VERIFIED IN PLAY** below means an automated fixture exercised the running game in Editor Play Mode. The checks use staged positions, input and clocks. They cannot measure how enjoyable this feels. [Feature audit](FEATURE_AUDIT.md) maps the systems to their scripts and remaining risks.

| Area | Verification | Log and result |
|---|---|---|
| New player and return | VERIFIED IN PLAY | NightTrip and NightReload passed 95 and 41 checks. Three catch, climb, sell and upgrade loops, followed by a new Unity process, exact specimen ID restore and a fourth haul. Travel and pooled fish were staged. Full bag and stale sell or buy attempts preserved state. |
| World progression | VERIFIED IN PLAY | CoveVault passed 12,677 checks on floor seed 204576388. VaultRestore passed 78 checks in another process, including the same hatch, album, survey, mine, aquarium and timed activities. These are isolated test worlds. |
| Inventory, purchases and reconnect | AUTOMATED CHECK PASSED | BaselineCargo passed 33 checks covering capacity, kits, interrupted receipts, guest purchases and overflow. SaveRecovery passed 25 checks on synthetic old and damaged saves. CrewRecovery checked lobby, driver, progression and finish recovery. Network tested segmented LAN input, paused snapshots and 50–200 ms simulated round trips with 1–5% loss. BasinFleet ran a local host and guest driver. |
| Pressure, gear, fishing and progression | AUTOMATED CHECK PASSED | StageGates passed 63 checks. Six suits rejected deeper targets, showed pressure warnings and recovered on ascent at 15, 40, 150, 230, 330 and 450 m. The other 32 permitted a 3,000 m target and improved air efficiency. A staged Exceptional fish exercised 17.9 vs 18 m, the three-second retry, training and vacuum exemptions. The test equipped each suit directly. |
| Story, hunts and chart | AUTOMATED CHECK PASSED | 80 floor seeds, 400 story sites, 800 clues and 80 shafts. Sample site depths were 90, 349, 802, 1,516 and 2,526 m. Seven hunt habitats were checked over 80 seeds. SoundingsFinal passed 403 checks including 50 landings, 144 courses, 494 suit/mark pairs, 3,200 mountain rays and 86 imported bakes. |
| Menus and HUD | VERIFIED IN PLAY | Title passed 144 checks from 1024 to 2560 px wide. MenusFinal passed 170. Reviewed title, desk, trials, shipyard, map and helm captures. Repeated screen changes released preview targets. |
| Late suit description | IMPLEMENTED, NOT PLAYTESTED | Verify the new equipped-suit line on the smallest supported display. The pressure and air behavior itself was exercised. |
| Physical input and full narrative pacing | INSPECTED ONLY | Keyboard was simulated. Controller, touch, focus loss, camera comfort, uninterrupted cutscenes, every pause transition and the full campaign from a new save still need hands-on testing. |
| Live Steam, real account, cloud and purchase flows | BLOCKED | One PC and no second independent signed-in player. No real cloud, storefront, payment or personal save was used. Existing-save coverage used test saves and generated legacy archives. |
| New content, trading, standalone stamina | OUTSIDE SCOPE | Kept the existing mechanics, content, starter interface, art and save format. No standalone stamina loop was found. |

### Balance decisions

The pack remains **$35**, tank **$45** and Tidebound Net **$50**. In the measured run, five fish earned $62. The pack doubled capacity from 5 to 10. Two more sales left $227. After reload, the staged specimen and a ten-fish haul were sold. Buying the tank once increased maximum oxygen and left $312. Combat damage, hold length, jump force, catch prices and drop rates were preserved.

The model used 2,304 runs across three play styles and three price assumptions. With actual prices the estimated first-purchase medians were 2.79, 2.40 and 1.87 minutes for cautious, typical and practiced play. A $35 tank did not shorten the cautious median. The model favors some middle depths over very long deep trips on catch revenue alone. Check whether the objectives make the extra travel worthwhile. [Balance notes](BALANCE_CHANGES.md) include observed payouts, changes, inputs and sensitivity limits.

## Findings at the end of the overnight run

1. **BasinFleet finished with 6,301 of 6,303 checks passing and exited with failure.** The existing TarnPass has 16,848 indices against a menu cap below 4,000. The coastal set reaches 267,817 vertices and 132,076 triangles against caps of 12,000 vertices and 48,000 indices per mesh. These are asset counts, not simultaneous on-screen cost. Both assertions remain enabled. No simplification was applied to the approved artwork.
2. **Performance needs a build comparison.** ProfileFinal measured 20 views of 128 frames at 1600 × 900 in the D3D11 batch editor. Shore warm-up peaked at 701 ms. The cavern’s measured 95th percentile was 27.54 ms and peak 47.44 ms. Two later port visits returned to 257 renderers and 1,166 meshes, with 95th percentiles of 7.92 and 8.61 ms. Allocated memory rose from 1,604 to 1,608 MiB between visits. Draw-call and per-frame allocation counters were unavailable. These samples neither establish a leak nor identify the island meshes as the cause. Repeat the camera route in a development build before changing art.
3. **Coverage gaps.** No packaged build, soak test, live second Steam account, physical controller or complete human progression run. The risky return exercised staged combat, shelter and climbing. An entire guardian chase across all hulls and every docking interruption remain open. A real player still needs to assess readability, fun, sea motion and time to first reward.

The baseline Fleet runner also had obsolete assumptions about the old map and a removed mesh field. It stopped before completing. Current checks target fixed chart sites, the volcanic basin floor, reachable depth and actual lazy mesh slots. A locked court is staged only for the Kraken collision regression. Its original fixture location is now occupied by another landmark. The temporary crystal rejection trace was removed from the disposable project. No gameplay shortcut was added.

## Your 10–15 minute playtest

Use a spare local slot. For the final hunt segment use a separate, already eligible save if available. A fresh player may need longer to reach the first hunt.

1. **0–2 minutes.** After saving and leaving any current voyage, start a fresh run. Walk toward the boat and jump from solid boards onto the deck. Jump again, walk back across the seam, then try the approach at an angle. Tap jump once while falling and check that you land without bouncing.
2. **2–4 minutes.** Walk aboard, take the wheel, release it and take it again. Check the chart and gold destination. Sail into safe shallows, leave the helm, step into the water and use the displayed boarding control. Walk around the deck immediately.
3. **4–7 minutes.** Dive, catch a fish and return. Sell one fish and read the shortfall cue. Fill the pack on the next trip and try one more fish. Check that it stays in the water. Return and sell.
4. **7–10 minutes.** Buy the $35 pack once when you can afford it. Check that it holds ten. Stow or keep one catch, return to the menu and reopen the slot. Check cash, bag and gear. Dock, step off and jump back on.
5. **10–15 minutes.** With a tier 2 suit and an unclaimed tooth, approach the first Megalodon hunt. Let it spot you. Stay close to the tooth for half a second, dodge sideways and hide in blue kelp. Surface, climb aboard and reload. Expect one tooth. If you lack that save, use this time for another air-limited trip and judge the $45 tank instead.

## Local handoff and repeat instructions

- Working copy `E:/GameProject-Unity/BelowTheSurface`. The 50 incoming files are backed up in `Baseline`. Only the existing `BoatTestPlayer.cs` also needed an overnight edit, confined to the jump filter. LoadingScreen, the font, terrain edits and their metadata were retained. Leave the local changes uncommitted until the repository’s hands-on deck, room, water and profiler checks are done. Do not push without Austin’s go-ahead.
- Evidence root `C:/Users/austi/.codex/visualizations/2026/12/27/01a2b674-6da4-7cc1-a011-710a36362df6/Overnight`. Open `Results/<run name>.log` for the named checks. Screenshots are in the corresponding run folders where captured. `Checkpoints` holds three groups with file hashes. The local `Overnight.patch` is relative to the starting working tree and excludes incoming edits. It is already applied in this project.
- To repeat, use the idle **disposable** copy `E:/GameProject-Unity/BTS-Uncharted-QA-d492e91-1798359265180` with company `UnchartedIsolatedQA`. The test scripts from `ArtSource/Haven` and `ArtSource/Fleet/Tests` are installed only in that copy’s Assets folder. Keep test scripts outside production Assets. Use Unity 6000.7.0f1 in batch mode with `-diveStudy -force-d3d11 -screen-width 1600 -screen-height 900 -job-worker-count 6` and a fresh `-logFile` for each run. Set `-projectPath` to the copy and run one `-executeMethod` below at a time. Each Play Mode method exits on its own.

| Run | Method and additional arguments |
|---|---|
| BoardFinal | `HousingCheck.Run -quayRoute -boardingCrew -boardingMotion -settleEditor` |
| LootFinal | `GuardianLootCheck.Run` |
| NightTrip → NightReload | `OvernightCheck.Run` then `OvernightCheck.Run -nightReload` in a new process |
| StageGates | `OvernightCheck.Run -nightGates` |
| BasinFleet | `FleetCheck.Run -marigold` · both original limits now pass |
| CoveVault → VaultRestore | `HousingCheck.Run -vault -settleEditor -coveShelf` then `HousingCheck.Run -restoreVault -settleEditor` |
| SoundingsFinal, MenusFinal, Title | `HousingCheck.Run -quayRoute -soundings -settleEditor`, `HousingCheck.Run -menus -settleEditor`, `TitleCheck.Run` |
| ProfileFinal | `PassageBench.Run -nearPetrel -deck` |
| BaselineCargo, SaveRecovery, CrewRecovery, Network | `CargoRepairCheck.Run`, `SaveRecoveryCrewCheck.Run -quit`, `RecoveryCrewCheck.Run -quit`, `NetworkCheck.Run -quit` |
| EconomyFinal | From the repository root, `python -B ArtSource/Haven/check_diving_economy.py` |

**Next useful step.** Run the short route with physical controls. Capture the cold harbor entry and cavern in a development player with the Unity Profiler. Check actual draw cost and residency before deciding on a lower-detail distant mesh. Repeat the loot and boarding route on two independent Steam clients when available.
