# Dive economy and progression

**AUTOMATED CHECK PASSED** — `python -B ArtSource/Haven/check_diving_economy.py` (Python 3.10+, PyYAML). The read-only check loaded the project catalogs, verified 38 suit tiers, 18 hulls including save IDs, 65 gear ranks and 13 recommended landing depths, and checked 28 required relics across seven hunts against the previous suit's depth limit. These checks cover authored data. They cannot establish physical reachability, UI behavior, save migration or player experience.

**INSPECTED ONLY** — No economy values changed. Keep the first pack at $35, air tank at $45, Tidebound Net at $50 and global equipment price scale at 0.55. A novice who returns before filling the pack benefits from more air. A practiced diver who fills it benefits from more slots. Even a $35 tank failed to advance the modeled novice's first purchase. Shorter shopping times for other profiles alone do not justify changing the whole price curve.

## Applied changes and observed outcomes

| Area | Before | Now and why | Evidence |
|---|---|---|---|
| Dock and deck | A jump press near a moored hull was discarded, even on solid ground. | Preserve a supported jump and the existing grace window. Clear a late airborne press to avoid a bounce on landing. Same impulse and reach. | VERIFIED IN PLAY · BeforeDeck had 0/72 takeoffs. KeyboardDeck recorded 1.03–1.12 m of lift under controlled steps. |
| Guardian finds | Detection reset an otherwise valid pickup. | Keep the 0.48 s proximity hold through pursuit and windup. Taking a risk still exposes the diver to damage. | VERIFIED IN PLAY · ClawLoot and KeyboardDeck. Fleet pursuit trials still dealt 50 damage. |
| Pearl claw | A diver could take a pearl at 8.25 m but receive nothing because the crew bonus stopped at 8 m. | Pay a valid claimant once at their actual reach, then consume the pearl. Keep the helper radius at 8 m. | VERIFIED IN PLAY · BeforePearl failed. ClawLoot passed long reach, duplicate and crew checks. |
| First Dive | Suggested a pack after one ordinary fish worth about $10. | Show the shortfall against the live price, then offer pack or air when the player can afford both. | AUTOMATED CHECK PASSED · NightTrip checked the $35 shortfall and the choice with enough cash. |
| Fishing | A locked Exceptional fish could promise a one-scoop catch after an upgrade. | The hint uses the two-scoop capture rule for Exceptional fish at 18 m or deeper outside training. The deadline remains 3 s. The gear card says “Up to”. | AUTOMATED CHECK PASSED · StageGates checked a catalog Exceptional at 17.9 and 18 m, including both strokes, expiry, the training exemption and blocked text. Other rarities were not exhaustively sampled. |
| Manual helm | An automatic passage could hide current orders after a suit purchase. | Ignore that destination while steering manually. Preserve the automatic route and saved flags. | AUTOMATED CHECK PASSED · NightTrip and NightReload checked both modes. |
| Equipped suit | The card gave a finite depth limit for a pressure-balanced suit. | Show unlimited depth separately from the depth where air stops draining. Keep the active suit’s powers when changing looks. | IMPLEMENTED, NOT PLAYTESTED · Check text fit on the narrowest display. |

### Measured test journeys

In the isolated Unity runs, Journey2 sold three hauls for $50, $100 and $120. NightTrip sold 5, 10 and 10 fish for $62, $100 and $100. Buying the pack once for $35 raised capacity from 5 to 10 and left $227 after the third sale. NightReload restored the exact extra specimen staged to test persistence. It sold that fish, completed a $120 haul and raised maximum oxygen with one $45 tank purchase, ending at $312. The hauls used pooled Goldfin moved into net range and accelerated travel between stations. The payouts depend on the generated specimens. These runs measure transactions and capacity. They cannot predict a beginner’s pace.

## Modeled outcomes

All figures below are estimates for solo play, with no player telemetry. The first table isolates a dive from the deck through sale. Each row uses the same eligible gear for all three profiles. Earnings per minute include failed attempts. Sales are gross on a successful full planned haul.

| Situation | Fish | Sale | Typical swim + search + deck, seconds | Novice $/min | Typical $/min | Practiced $/min |
|---|---:|---:|---:|---:|---:|---:|
| 6 m, starter | 3–5 | $30–49 | 12 + 35 + 22 | 22 | 41 | 57 |
| 6 m, first tank only | 5 | $49 | 12 + 35 + 22 | 28 | 41 | 57 |
| 6 m, first pack only | 3–8 | $30–79 | 12 + 35 + 22 | 22 | 41 | 70 |
| 210 m, Oracle | 20 | $5,111 | 79 + 79 + 22 | 1,195 | 1,634 | 2,067 |
| 258 m, Furnace | 26 | $10,092 | 76 + 103 + 22 | 2,085 | 2,893 | 3,720 |
| 475 m, Stormlord | 33 | $29,896 | 89 + 142 + 22 | 4,885 | 6,794 | 8,746 |
| 2,398 m, Stormlord | 33 | $43,799 | 363 + 142 + 22 | 3,719 | 4,789 | 5,623 |

At 6 m the first tank changes the novice haul from three to five fish. The pack changes the practiced haul from five to eight. Starting from zero at Oracle with its core gear already owned, the $8,000 Crownfin needs about 1.63 typical attempts by expected earnings, or two successful full hauls. The separate progression checker ran 200 such routes per profile. Median additional minutes were 7.70, 6.00 and 4.90.

The same late kit earns 47% more per load at the Mariana landing than at 475 m, but the typical round trip pays 30% less per minute. The difference is travel. The deeper route still beats early fishing by a wide margin. Test encounter loot and actual spawn density before considering a premium change.

### Cumulative route estimates

Median active minutes across 256 seeded routes per profile, from sailing toward First Light. The route buys air, pack, fins, net and dive drive when available, then each required hull and suit. It carries unspent cash and lifetime catch XP forward. The route intentionally revisits the Mariana landing from suit 8 onwards. Tier 38 requires hull 17. The optional 18th hull and mastery are outside these times.

| Profile | First tank | Sovereign | Crownfin | Furnace | Breakwater | Stormlord | Stormlord P10–P90 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Cautious novice | 2.79 | 11.29 | 83.07 | 95.61 | 187.95 | 990.53 | 947–1,039 |
| Typical | 2.40 | 6.79 | 58.71 | 68.27 | 136.57 | 763.47 | 745–787 |
| Practiced | 1.87 | 5.12 | 44.80 | 52.21 | 106.93 | 645.51 | 638–657 |

Sensitivity test only. Using the same seeds, changing the first tank catch budget from 8 to 6 ($35) gave first-purchase medians of 2.79, 1.36 and 1.10 minutes. A budget of 5 ($30) gave 2.63, 1.36 and 1.10. Neither alternative changed median Stormlord time by even one minute. The script applies these prices in memory.

### Inputs and limits

- The source reader in `ArtSource/Equipment/economy.py` uses `OceanTest.unity`, `Tidefin.prefab`, `Biomes.asset`, `ExpeditionGear.asset`, `Suits.asset` and `Flotilla.json`. The new check reads `Soundings.cs` and `LegendGrounds.cs` for the chart and relic requirements. It models `PelagicCatalog.Roll`, `FishSchool.AdultLength`, `RequiredNet`, `Resistance`, `FishCatch.Drag` and `ItemDefinition.Price` over both editions, 25 variants and 64 length samples. Unobtainable fish cost search time.
- In novice, typical and practiced order, allow 10/7/5 seconds per aimed sweep, 85/95/100% travel efficiency, 25/15/10% air reserve, 30/22/15 seconds on deck and 45/30/18 seconds per relic. Assume 24 m horizontal swim, 55% conditional chance for an extra eligible fish, 1.2 seconds for a second scoop, average loaded ascent drag, powered ballast, 1.25 seconds of oxygen grace, free air at the closed-circuit threshold, and enough surface time to refill. The route adds straight-line sailing at 6.2 m/s before efficiency and 11 seconds per move, then varies hauls from 78–100% rounded to whole catches. No consumable purchases.
- Stress assumptions use 10/4/1% unrecovered trips, a full attempt plus three seconds of respawn time and zero proceeds on loss. Catch XP and prior earnings remain. In the game `PlayerDeathController` drops eligible carried stacks through `FishSchool.DropCarried`. Players can recover them, overflow stays in the pack, and the dive order resets. The model gives no credit for recovery.
- The risk checker compared returning now with risking a $9.84 extra catch. With two fish and 60 oxygen, assuming 96% safe return gives +$8.66. With four fish and 20 oxygen, assuming 65% gives −$7.38. These probabilities are illustrative and assume a safe immediate return.
- No weather premiums, mutations, buyer bonuses, reef orders, research, vacuum, shared purchases, salvage revenue, detours, hunt sailing, or waiting on crew. Level 4 costs 30 catch XP before bonuses. A catch earns one XP at capture. The first ordinary order can add $25 once unlocked. Long-run figures describe a deliberately narrow fishing route and should not be treated as campaign completion times.
