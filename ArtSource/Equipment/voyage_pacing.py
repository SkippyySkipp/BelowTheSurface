"""Voyage progression from deck to Stormlord. Run from the game repository."""
import numpy as np
import pacing as base
import economy as e


def simulate(crew, search, weather):
    rng = np.random.default_rng(527)
    milestones, _, _, catches, cash = base.simulate(crew=crew, search=search, weather=weather)
    now = milestones[-1]*60
    previous = now.copy()
    ranks = [sum(row["suit"] < 8 for row in e.tracks[k]["tiers"]) if k in base.core else 0 for k in range(9)]
    hull = 2
    rows = []
    for tier, target in enumerate(e.suits[8:], 8):
        rig = e.suits[tier-1]
        depth = 500 + (tier-7)*96
        purchases = []
        for kind in base.core:
            for item in e.tracks[kind]["tiers"][ranks[kind]:]:
                if item["suit"]>tier or item["level"]>rig["requiredLevel"] or item["hull"]>hull:
                    break
                purchases.append((e.price(item),kind))
        cost = target["price"]
        while hull < target["requiredBoatTier"]:
            cost += (base.fleet[hull-2]["price"]*(100+15*(crew-1))+99)//100
            hull += 1
        # Innate growth moves the mean catch up within the bounded size term.
        price = e.gold[7]*(1+min(depth-500,3000)*.00022)
        now += 216/6.2+11
        waiting = np.zeros(base.runs)
        for needed, kind in purchases+[(cost, None)]:
            count, seconds, _ = e.dive(7,tier,e.values(ranks),search,depth)
            assert count > 0
            for _ in range(128):
                short = cash < needed
                locked = catches < (target["requiredLevel"]-1)*e.xp_step if kind is None else False
                active = np.flatnonzero(short | locked)
                if not len(active):
                    break
                haul = np.rint(count*rng.uniform(.78,1,len(active)))
                duration = seconds*rng.uniform(.92,1.19,len(active))
                failed = rng.random(len(active)) < .04
                now[active] += duration+failed*30
                waiting[active] += duration*(~short[active])
                catches[active] += haul
                phase = (now[active]-duration*.5)%390
                rate = 1+.75*((phase>=307.5)&(phase<382.5)) if weather else 1
                cash[active] += np.rint(haul*price*rate*rng.uniform(.94,1.06,len(active)))*(~failed)
            else:
                raise ValueError(target["id"])
            cash -= needed
            if kind is not None:
                ranks[kind] += 1
        rows.append((target["displayName"],cost+sum(v for v,_ in purchases),np.median(catches),
                     np.median(now-previous)/60,np.median(now)/60,np.percentile(waiting,90)/60))
        previous=now.copy()
    return np.percentile(now/3600,[10,50,90]), rows


if __name__=="__main__":
    print("# Voyage progression forecast\n")
    print("Run `python ArtSource/Equipment/voyage_pacing.py` to reproduce. Each route uses 4,096 seeded simulations. "
          "The opening uses the existing passage worksheet through Breakwater. Later legs use the same dive, risk and catch assumptions at 96 m deeper per shelf. "
          "The route buys required hulls, suits and eligible pack, tank, fin, net and drive upgrades. The crew case assigns the entire hull cost to one player. "
          "Prices use the expected deep-band sale and depth premium. Actual results depend on play, including stun attempts, optional gear, group coordination, search time, loot and deaths. These are estimates.\n")
    print("| Route | Hours P10 | Median | P90 |\n|---|---:|---:|---:|")
    for name,crew,search,weather in [("Solo",1,7,True),("Fast",1,5,True),("Slow",1,10,True),("No gale sales",1,7,False),("Four divers",4,7,True)]:
        times,rows=simulate(crew,search,weather)
        if name=="Solo":
            route=rows
        print("| "+name+" | "+" | ".join(f"{x:.2f}" for x in times)+" |")
    print("\n| Suit | Leg spend | Cumulative fish | Leg minutes | Total minutes | Level-only wait P90 (min) |\n|---|---:|---:|---:|---:|---:|")
    for name,spend,xp,leg,clock,wait in route:
        print(f"| {name} | ${spend:,} | {xp:,.0f} | {leg:.1f} | {clock:.1f} | {wait:.1f} |")

