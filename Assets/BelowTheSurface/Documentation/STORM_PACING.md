# Storm and field kit pacing

Run `python ArtSource/Equipment/storm_pacing.py`. Each route samples 4,096 saves with the same seed and catch, travel and failure rules as [Passage pacing](PASSAGE_PACING.md).

Active minutes to each suit. The final column is the 10th–90th percentile range for Breakwater.

| Route | Sovereign | Eclipse | Oracle | Furnace | Prism | Hadal | Breakwater | Range |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Core, no weather bonus | 7.5 | 17.6 | 34.1 | 53.3 | 71.0 | 89.1 | 109.5 | 104.4–116.3 |
| Core, storm bonus | 7.4 | 16.4 | 31.8 | 48.3 | 64.4 | 79.9 | 98.6 | 91.9–105.8 |
| All weapon ranks, no bonus | 7.5 | 18.4 | 36.8 | 56.9 | 75.7 | 95.6 | 115.9 | 110.8–122.3 |
| Weapon ranks and six kits, no bonus | 7.5 | 18.7 | 37.3 | 58.1 | 76.7 | 96.9 | 117.3 | 112.0–123.8 |
| Weapon ranks and six kits | 7.4 | 17.5 | 34.1 | 52.7 | 69.0 | 85.9 | 104.9 | 98.0–112.2 |
| Four divers, same kit, hull buyer | 7.4 | 17.5 | 34.1 | 54.3 | 71.5 | 88.5 | 106.5 | 100.1–114.4 |
| Fast sweeps, same kit | 6.2 | 14.0 | 28.9 | 45.2 | 59.2 | 74.2 | 90.4 | 85.1–96.9 |
| Slow sweeps, same kit | 10.1 | 22.8 | 43.3 | 65.6 | 85.4 | 106.0 | 128.3 | 119.6–138.0 |

The full route budgets $10,600 for all weapon ranks and $3,150 for six medical kits consumed over the route. It buys the knife after Sovereign, adds the spear after Eclipse and finishes recall after Crownfin. No field purchase gates an existing suit or hull.

Storm rows approximate capture at each outing’s midpoint within a 390-second cycle, with a 75% premium for the central 75 seconds. They exclude lightning windfalls, time spent fighting, extra deaths, bonuses from discoveries and waiting for crew. These are planning estimates, not recorded player sessions or total completion times for the optional fleet.
