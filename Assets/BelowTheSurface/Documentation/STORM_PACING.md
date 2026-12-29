# Storm and field kit pacing

Run `python ArtSource/Equipment/storm_pacing.py`. Each route samples 4,096 saves with the same seed and catch, travel and failure rules as [Passage pacing](PASSAGE_PACING.md).

Active minutes to each suit. The final column is the 10th–90th percentile range for Breakwater.

| Route | Sovereign | Eclipse | Oracle | Furnace | Prism | Hadal | Breakwater | Range |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Core, no weather bonus | 7.6 | 18.1 | 36.2 | 55.2 | 72.8 | 91.0 | 111.5 | 106.3–118.4 |
| Core, storm bonus | 7.4 | 16.6 | 32.8 | 50.0 | 65.7 | 82.0 | 99.6 | 93.5–107.6 |
| All weapon ranks, no bonus | 7.6 | 18.7 | 38.2 | 58.6 | 77.2 | 97.0 | 117.3 | 111.9–124.4 |
| Weapon ranks and six kits, no bonus | 7.6 | 19.6 | 39.8 | 60.4 | 79.1 | 99.2 | 119.6 | 114.4–126.4 |
| Weapon ranks and six kits | 7.4 | 18.2 | 36.3 | 54.3 | 71.4 | 88.3 | 106.2 | 99.5–114.7 |
| Four divers, same kit, hull buyer | 7.4 | 18.2 | 36.3 | 56.6 | 72.8 | 90.7 | 108.9 | 102.3–117.1 |
| Fast sweeps, same kit | 6.2 | 14.9 | 30.6 | 46.6 | 60.7 | 76.0 | 91.9 | 85.6–98.6 |
| Slow sweeps, same kit | 10.1 | 23.2 | 45.9 | 66.8 | 87.8 | 108.6 | 130.9 | 122.0–139.8 |

The full route budgets $10,600 for all weapon ranks and $3,150 for six medical kits consumed over the route. It buys the knife after Sovereign, adds the spear after Eclipse and finishes recall after Crownfin. No field purchase gates an existing suit or hull.

Storm rows approximate capture at each outing’s midpoint within a 390-second cycle, with a 75% premium for the central 75 seconds. They exclude lightning windfalls, time spent fighting, extra deaths, bonuses from discoveries and waiting for crew. These are planning estimates, not recorded player sessions or total completion times for the optional fleet.
