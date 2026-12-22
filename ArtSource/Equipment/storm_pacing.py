"""Check the incremental cost of field gear using the passage simulation."""
import pacing as p
import numpy as np
# Personal prices, by current suit. Buy recall III after Crownfin.
field = [0, 150, 600+250+350+350, 900+600+750, 1400+850, 1900+1100+1400, 0]
assert sum(field)==10600
supplies = [0, 150, 450, 600, 650, 650, 650]
full = list(map(sum,zip(field,supplies)))
rows = ["# Storm and field kit pacing","",
        "Run `python ArtSource/Equipment/storm_pacing.py`. Each route samples 4,096 saves with the same seed and catch, travel and failure rules as [Passage pacing](PASSAGE_PACING.md).",
        "", "Active minutes to each suit. The final column is the 10th–90th percentile range for Breakwater.",
        "", "| Route | Sovereign | Eclipse | Oracle | Furnace | Prism | Hadal | Breakwater | Range |",
        "|---|---:|---:|---:|---:|---:|---:|---:|---:|"]
for label,options in [
    ('Core, no weather bonus',{}),('Core, storm bonus',dict(weather=True)),
    ('All weapon ranks, no bonus',dict(field=field)),
    ('Weapon ranks and six kits, no bonus',dict(field=full)),
    ('Weapon ranks and six kits',dict(field=full,weather=True)),
    ('Four divers, same kit, hull buyer',dict(field=full,crew=4,weather=True)),
    ('Fast sweeps, same kit',dict(field=full,search=5,weather=True)),
    ('Slow sweeps, same kit',dict(field=full,search=10,weather=True))]:
    times=p.simulate(**options)[0]
    lo,hi=np.percentile(times[-1],[10,90])
    rows.append('| '+label+' | '+' | '.join(f'{v:.1f}' for v in np.median(times,axis=1))+f' | {lo:.1f}–{hi:.1f} |')
rows += ["", "The full route budgets $10,600 for all weapon ranks and $3,150 for six medical kits consumed over the route. It buys the knife after Sovereign, adds the spear after Eclipse and finishes recall after Crownfin. No field purchase gates an existing suit or hull.",
         "", "Storm rows approximate capture at each outing’s midpoint within a 390-second cycle, with a 75% premium for the central 75 seconds. They exclude lightning windfalls, time spent fighting, extra deaths, bonuses from discoveries and waiting for crew. These are planning estimates, not recorded player sessions or total completion times for the optional fleet."]
print('\n'.join(rows))
(p.e.root/'Documentation/STORM_PACING.md').write_text('\n'.join(rows)+'\n',encoding='utf-8')
