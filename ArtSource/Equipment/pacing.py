"""Seeded progression stress test. Run with Python 3.10+, numpy and PyYAML."""
from functools import lru_cache
import json
import numpy as np
import economy as e

runs = 4096
core = [e.PACK, e.TANK, e.FINS, e.NET, e.DRIVE]
# Planned course in metres. Two stops are available on the third suit.
centres = [0,108.5,305.5,600,780,980,1193,1409]
depths = [8.4,19,61,112,184,275,381,500]
fleet = json.loads((e.root/"Resources/Fleet/Flotilla.json").read_text(encoding="utf-8-sig"))["ships"]


@lru_cache(None)
def outing(band, suit, ranks, search):
    # Use the actual floor of a forward shelf instead of the biome midpoint.
    return e.dive(band, suit, e.values(ranks), search, depths[band])[:2]


def simulate(search=7, crew=1, gear=core, old=False, twilight=False, field=None, weather=False):
    rng = np.random.default_rng(721)
    cash, xp, clock = np.zeros((3,runs))
    milestones, blocked = [], []
    ranks = [0]*9
    factor = 100+15*(crew-1)
    first = np.zeros(runs)
    for s,target in enumerate(e.suits[1:8],1):  # Launch campaign through Breakwater.
        # A single diver pays for the crew's hull. Personal gear stays personal.
        costs = []
        loadouts = [tuple(ranks)]
        for k in gear:
            for item in e.tracks[k]["tiers"]:
                if item["suit"] != s:
                    continue
                assert item["level"] <= e.suits[s-1]["requiredLevel"]
                assert item["hull"] <= e.suits[s-1]["requiredBoatTier"]
                costs.append(e.price(item,1 if old else None))
                ranks[k] += 1
                loadouts.append(tuple(ranks))
        if target["requiredBoatTier"]>e.suits[s-1]["requiredBoatTier"]:
            costs.append(((12000 if old else e.hull)*factor+99)//100)
            loadouts.append(tuple(ranks))
        if field and field[s-1]:
            costs.append(field[s-1])
            loadouts.append(tuple(ranks))
        costs = np.cumsum([0]+costs)
        price = [300,1500,10500,17000,32000,51000,84000][s-1] if old else target["price"]
        level = [3,7,14,24,33,43,53][s-1] if old else target["requiredLevel"]
        band = e.zone_for(s)
        fare = (centres[s-1]-centres[max(0,s-2)])/6.2 + 11 if s>1 else 0
        clock += fare
        waiting = np.zeros(runs)
        for lap in range(150):
            ready = cash >= price+costs[-1]
            locked = xp < (level-1)*e.xp_step
            active = np.flatnonzero(~ready | locked)
            if not len(active):
                break
            # Visit the Gardens before the Graveyard, or remain in the Gardens.
            b = 2 if s==3 and (twilight or lap<2) else band
            if s==3 and not twilight and lap==2:
                clock[active] += (445-305.5)/6.2+11
            rank = np.searchsorted(costs,cash[active],side="right")-1
            count,time = np.array([outing(b,s,g,search) for g in loadouts]).T[:,rank]
            assert count.min()>0, (s,b,"air constraint")
            # Partial hauls, variation in sale quality and handling, occasional loss.
            catch = np.clip(np.rint(count*rng.uniform(.78,1,len(active))),1,count)
            lost = rng.random(len(active)) < .04
            seconds = time*rng.uniform(.92,1.19,len(active))+lost*30
            clock[active] += seconds
            waiting[active] += seconds*ready[active]
            xp[active] += catch
            # Midpoint of the dive approximates capture time. 300 s calm, 90 s front, 15 s ramps.
            bonus = 1
            if weather:
                phase = (clock[active] - seconds*.5) % 390
                bonus = 1 + .75*((phase >= 307.5) & (phase < 382.5))
            cash[active] += np.rint(catch*e.gold[b]*rng.uniform(.94,1.06,len(active))*bonus)*(~lost)
            if s==1:
                new = (first==0)&(cash>=costs[1])
                first[new] = clock[new]
        else:
            raise ValueError(f"Unreachable suit {s+1}")
        cash -= price+costs[-1]
        milestones.append(clock.copy()/60)
        blocked.append(waiting/60)
    return np.array(milestones), np.array(blocked), first/60, xp, cash


def report():
    rows = ["# Passage pacing", "", "Rebuild with `python ArtSource/Equipment/pacing.py`. Each row uses "
            f"{runs:,} seeded routes. Times are estimated active minutes from launch, including sales and travel.",
            "", "| Route | First pack | Sovereign | Eclipse | Oracle | Furnace | Prism | Hadal | Breakwater | Finish P10–P90 | Level-only wait P90 |",
            "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for label,args in [
        ("Previous prices",dict(old=True)), ("Solo",{}), ("Fast sweeps",dict(search=5)),
        ("Slow sweeps",dict(search=10)), ("Stay at Gardens",dict(twilight=True)),
        ("Three players",dict(crew=3)), ("Six players",dict(crew=6)),
        ("Essentials",dict(gear=core[:3])), ("All personal tools",dict(gear=core+[e.LAMP,e.SONAR,e.CLAW]))]:
        times,wait,first,xp,cash = simulate(**args)
        lo,hi = np.percentile(times[-1],[10,90])
        row = [label]+[f"{np.median(v):.1f}" for v in [first,*times]]+[f"{lo:.1f}–{hi:.1f}",f"{np.percentile(wait.sum(axis=0),90):.1f}"]
        rows.append("| "+" | ".join(row)+" |")
    rows += ["","The first pack is the first purchase. Core route buys pack, tank, fins, net and drive as offered, then Crownfin before Furnace. "
             "Essentials buys only pack, tank and fins. Crew rows model the buyer paying the whole shared premium, with identical individual catch rates. "
             "The previous-price row uses the same new sailing rules to isolate economy changes.",
             "", "Use the expedition worksheet's air, rarity, speed and reserve assumptions at the forward shelf depths. "
             "Allow 11 seconds per passage for the winch and acceleration, then cruise at 6.2 m/s. Fish twice at Twilight Gardens before moving to the Graveyard. "
             "Model 5, 7 or 10 seconds per sweep, 78–100% of catch capacity capped by rounding to whole catches, ±6% sale variation, "
             "92–119% dive duration and 4% chance of losing proceeds plus 30 seconds. Level-only wait counts dives after gold is sufficient. "
             "This excludes side trips, bonus discoveries, passive income and time spent waiting on friends.", "",
             "## Optional fleet after Crownfin","", "Estimated additional fishing time at 500 m with complete core equipment. No starting savings. "
             "Includes the mean duration, haul and loss adjustments above. Shared prices are rounded up per purchase.", "",
             "| Hull | Solo cost | Minutes | Cumulative | Six-player buyer cumulative |","|---|---:|---:|---:|---:|"]
    ranks = tuple(sum(t["suit"]<=8 for t in e.tracks[k]["tiers"]) if k in core else 0 for k in range(9))
    count,time = outing(7,8,ranks,7)
    rate = 60*count*.89*e.gold[7]*.96/(1.055*time+.04*30)
    total = shared = 0
    for ship in fleet:
        cost = ship["price"]
        total += cost
        shared += (175*cost+99)//100
        rows.append(f"| {ship['name']} | {cost:,} | {cost/rate:.1f} | {total/rate:.1f} | {shared/rate:.1f} |")
    print("\n".join(rows[6:15]+rows[-1:]))
    (e.root/"Documentation/PASSAGE_PACING.md").write_text("\n".join(rows)+"\n",encoding="utf-8")


def compare():
    """Coarse price search with common random numbers before fine tuning."""
    target = np.array([7,18,34,52,70,90,112])
    candidates = []
    for scale in (.55,.60,.625,.65,.70,.75):
        e.db["priceScale"] = scale
        for hull in (6500,8000,9500):
            e.hull = hull
            for i in range(7):
                costs = [120+i*20,900+i*100,5600+i*750,11000+i*1500,
                         20000+i*2500,36000+i*4000,65000+i*5000]
                for suit,cost in zip(e.suits[1:],costs):
                    suit["price"] = cost
                times,wait,first,_,_ = simulate()
                medians = np.median(times,axis=1)
                error = np.sum((medians-target)**2/target)
                error += .3*np.percentile(wait.sum(axis=0),90)+2*(np.median(first)-1.35)**2
                candidates.append((float(error),scale,hull,costs,medians.round(1).tolist()))
    print("Weighted error, scale, Crownfin, suit costs, median unlock minutes")
    for candidate in sorted(candidates)[:6]:
        print(candidate)


if __name__ == "__main__":
    import sys
    if "--compare" in sys.argv:
        runs = 512
        compare()
    else:
        report()
