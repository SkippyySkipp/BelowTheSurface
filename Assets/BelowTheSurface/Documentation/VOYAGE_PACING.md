# Voyage progression forecast

Run `python ArtSource/Equipment/voyage_pacing.py` to reproduce. Each route uses 4,096 seeded simulations. The opening uses the existing passage worksheet through Breakwater. Later legs use the same dive, risk and catch assumptions at 96 m deeper per shelf. The route buys required hulls, suits and eligible pack, tank, fin, net and drive upgrades. The crew case assigns the entire hull cost to one player. Prices use the expected deep-band sale and depth premium. Actual results depend on play, including stun attempts, optional gear, group coordination, search time, loot and deaths. These are estimates.

| Route | Hours P10 | Median | P90 |
|---|---:|---:|---:|
| Solo | 9.36 | 9.78 | 10.24 |
| Fast | 8.54 | 8.96 | 9.37 |
| Slow | 10.56 | 11.07 | 11.57 |
| No gale sales | 10.78 | 11.08 | 11.45 |
| Four divers | 10.33 | 10.78 | 11.26 |

| Suit | Leg spend | Cumulative fish | Leg minutes | Total minutes | Level-only wait P90 (min) |
|---|---:|---:|---:|---:|---:|
| Reefguard | $70,415 | 745 | 9.4 | 109.4 | 0.0 |
| Tempest | $37,850 | 782 | 5.1 | 115.6 | 0.0 |
| Selkie | $55,200 | 839 | 9.2 | 124.6 | 0.0 |
| Moonstone | $54,250 | 893 | 9.5 | 133.1 | 0.0 |
| Sundiver | $61,900 | 955 | 10.1 | 144.0 | 0.0 |
| Kestrel | $43,250 | 996 | 6.1 | 151.3 | 0.0 |
| Borealis | $84,120 | 1,074 | 15.1 | 165.0 | 0.0 |
| Quicksilver | $45,950 | 1,117 | 6.5 | 173.7 | 0.0 |
| Ghostlight | $75,300 | 1,184 | 11.9 | 186.6 | 0.0 |
| Eclipsewing | $66,000 | 1,241 | 11.7 | 197.8 | 0.0 |
| Thunderhead | $83,000 | 1,311 | 12.7 | 212.4 | 0.0 |
| Siren | $51,350 | 1,353 | 7.2 | 222.4 | 0.0 |
| Songbird | $109,870 | 1,446 | 18.9 | 242.0 | 0.0 |
| Dreadnought | $54,050 | 1,489 | 7.7 | 251.1 | 0.0 |
| Heatwave | $98,400 | 1,572 | 19.5 | 270.2 | 0.0 |
| Riptide | $77,750 | 1,636 | 14.0 | 285.4 | 0.0 |
| Leviathan | $107,100 | 1,727 | 20.9 | 307.1 | 0.0 |
| Starforge | $59,450 | 1,775 | 13.8 | 319.2 | 0.0 |
| Halcyon | $138,620 | 1,883 | 27.9 | 345.7 | 0.0 |
| Lightspear | $62,150 | 1,930 | 14.1 | 357.7 | 0.0 |
| Aftershock | $125,500 | 2,025 | 23.4 | 382.3 | 0.0 |
| Blackout | $89,500 | 2,092 | 16.1 | 399.9 | 0.0 |
| Hellfire | $135,200 | 2,190 | 24.4 | 426.0 | 0.0 |
| Frostbite | $67,550 | 2,239 | 15.5 | 440.1 | 0.0 |
| Darkstar | $171,380 | 2,359 | 32.6 | 472.9 | 0.0 |
| Redshift | $70,250 | 2,410 | 16.2 | 487.7 | 0.0 |
| Supernova | $155,600 | 2,514 | 31.8 | 517.8 | 0.0 |
| Singularity | $101,250 | 2,584 | 18.0 | 538.1 | 0.0 |
| Nightfall | $167,300 | 2,695 | 33.9 | 571.4 | 0.0 |
| Stormlord | $75,650 | 2,747 | 17.4 | 587.0 | 0.0 |
