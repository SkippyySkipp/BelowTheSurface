"""Recalculate the expedition balance worksheet. Python 3.10+ and PyYAML."""
from pathlib import Path
import math
import json
import re
from ctypes import c_float
import yaml

root = Path(__file__).resolve().parents[2] / "Assets/BelowTheSurface"


def asset(name):
    text = (root/"Resources"/(name+".asset")).read_text(encoding="utf-8-sig")
    return yaml.safe_load(text[text.index("MonoBehaviour:"):])["MonoBehaviour"]


def number(path, key):
    text = (root/path).read_text(encoding="utf-8-sig")
    return float(re.search(r"^  " + key + r": ([0-9.]+)$", text, re.M)[1])


bands = asset("Seafloor/Biomes")["levels"]
suits = asset("Pressure/Suits")["suits"]
db = asset("ExpeditionGear")
atlas = asset("Discoveries/Atlas")
tracks = {track["kind"]: track for track in db["tracks"]}
PACK, TANK, FINS, NET, LAMP, SONAR, DRIVE, CLAW, HOLD = range(9)
scene = "Scenes/OceanTest.unity"
swim = number(scene, "swimSpeed")
drain = number(scene, "underwaterDrainPerSecond")
starter_pack = int(number(scene, "startingFishCapacity"))
starter_air = number(scene, "maximumOxygen")
cooldown = number(scene, "catchInterval")
hull = int(number("Prefabs/Boats/Tidefin.prefab", "crownfinPrice"))
ships = json.loads((root/"Resources/Fleet/Flotilla.json").read_text(encoding="utf-8-sig"))["ships"]
hull_prices = [0, 0, hull] + [v["price"] for v in ships]
xp_step = int(re.search(r"const int XpPerLevel = (\d+)", (root/"Runtime/Inventory/FishingProfile.cs").read_text(encoding="utf-8-sig"))[1])

# Scenario assumptions, in seconds and metres. Change these for sensitivity tests.
deck_time, sweep_search, reserve, horizontal = 22, 7, .15, 24
extra_fish_chance = .55
# Marginal storage analysis uses a boat trip between markets.
market_time, cache_search, cache_offset = 60, 55, 12


def fish_gold(band):
    # Integrate PelagicCatalog.Roll over its exact variant probabilities and
    # ItemDefinition.Price over uniform lengths at the midpoint of this zone.
    expectation = 0
    base = bands[band]["catchValue"]
    for v in range(25):
        chance = ((v+1)/25)**(1/1.75) - (v/25)**(1/1.75)
        score = v + 3*band
        multiplier = 2.2 if score >= 36 else 1.65 if score >= 24 else 1.25 if score >= 12 else 1
        quality = min(1, max(0, ((8+score*2)*multiplier-6)/179))
        expectation += chance*sum(round(base*(.82+.20*(i+.5)/256+.16*quality)) for i in range(256))/256
    return expectation


gold = list(map(fish_gold, range(len(bands))))


def depth(band):
    zone = bands[band]
    return (zone["minDepth"]+(zone["maxDepth"] or zone["minDepth"]+300))/2


def zone_for(suit):
    return max(i for i, area in enumerate(bands) if area["requiredTier"] <= suit)


def price(tier, scale=None):
    unit = max(b["catchValue"] for b in bands if b["requiredTier"] <= tier["suit"])
    # Match the order of single-precision operations in EquipmentCatalog.Cost,
    # including the midpoint ties rounded to even by Mathf.RoundToInt.
    scale = c_float(db["priceScale"] if scale is None else scale).value
    budget = c_float(scale * tier["catches"]).value
    subtotal = c_float(budget * unit).value
    return 5*max(1, round(c_float(subtotal/5).value))


def values(ranks):
    return [tracks[k]["tiers"][ranks[k]-1]["value"] if ranks[k] else tracks[k]["starter"] for k in range(9)]


def dive(band, suit, equipment, search=sweep_search, floor=None):
    pack, tank, fins, net, lamp, _, drive, _, _ = equipment
    rig = suits[suit-1]
    speed = swim*(1+fins)
    # Vertical strokes use ballast. Horizontal legs use forward thrust.
    d = depth(band) if floor is None else floor
    travel = horizontal/(speed*(1+drive))
    dry = 0
    for metre in range(math.ceil(d)):
        boost = min(2, (suit-1)*.5)*max(0, min(1, (metre+.5-35)/100))
        seconds = 2*min(1, d-metre)/(speed*(1+boost))
        travel += seconds
        if rig["pressureBalanced"] and metre >= rig["safeDepth"]:
            dry += seconds
    air = max(starter_air,tank)*rig["oxygenEfficiency"]*(1-reserve)/drain
    spare = air - (travel-dry)
    # The first target is aimed. Each additional catch needs a fish within the sweep.
    group = sum(extra_fish_chance**i for i in range(net))
    visibility = 1 if d < 65 else 1-.25*(1-min(1,12/lamp))
    per_fish = max(cooldown,search*visibility)/group
    allowed = pack + starter_pack
    if not (rig["pressureBalanced"] and d >= rig["safeDepth"] and spare >= 0):
        allowed = min(allowed, max(0,math.floor(spare/per_fish)))
    return allowed, deck_time+travel+allowed*per_fish, allowed*gold[band]


def cache_gold(band):
    weight = total = 0
    area = bands[band]
    for site in atlas["entries"]:
        if area["title"] not in site["biomes"] or site["minimumDepth"] > depth(band):
            continue
        loot = site["loot"]
        # The grade and loot use the same roll. Integrate their joint intervals.
        # The first variation of these two ruins is a court with its own rules.
        court = 1/len(site["variations"]) if site["id"] in ("portico", "sanctum") else 0
        norm = sum(i["weight"] for i in loot)
        expected = lower = 0
        for item in loot:
            upper = lower + item["weight"]/norm
            rate = item["saleMultiplier"]
            expected += court*(upper-lower)*round(rate*area["catchValue"])
            for a,b,multiple in ((0,.90,1),(.90,.98,2),(.98,1,4)):
                share = max(0, min(upper,b)-max(lower,a))
                expected += (1-court)*share*round(max(.7,rate)*multiple*area["catchValue"])
            lower = upper
        total += site["weight"]*expected
        weight += site["weight"]
    return total/weight if weight else 0


def rate(band, suit, gear, kind):
    if kind in (SONAR, CLAW):
        # Search time falls with scan radius. No first-survey bonus or repeated sites.
        seconds = (cache_search/.75)/(1+gear[SONAR]/45)+2*max(0,cache_offset-gear[CLAW])/(swim*(1+gear[FINS]))+3
        return 60*cache_gold(band)/seconds
    count, seconds, proceeds = dive(band,suit,gear)
    if kind == HOLD:
        seconds += market_time*count/gear[HOLD]
    return 60*proceeds/seconds


def route(search=sweep_search):
    # Keep unspent earnings and lifetime XP. Purchase on returning to deck.
    cash = xp = 0
    boat = 1
    ranks = [0]*9
    stages = []
    for s, target in enumerate(suits[1:],1):
        band = zone_for(s)
        total = elapsed = trips = buys = outlay = 0
        while True:
            level = 1+xp//xp_step
            for k in (PACK,TANK,FINS,NET,DRIVE):
                for item in tracks[k]["tiers"][ranks[k]:]:
                    cost = price(item)
                    if item["suit"]>s or item["hull"]>boat or item["level"]>level or cash<cost:
                        break
                    ranks[k] += 1
                    cash -= cost
                    outlay += cost
                    buys += 1
            while boat < target["requiredBoatTier"] and cash >= hull_prices[boat+1]:
                boat += 1
                cash -= hull_prices[boat]
                outlay += hull_prices[boat]
            if cash >= target["price"] and boat >= target["requiredBoatTier"] and level>=target["requiredLevel"]:
                cash -= target["price"]
                break
            count, seconds, proceeds = dive(band,s,values(ranks),search)
            assert count and trips<1000, f"Unreachable route at suit {s}. Check gates and oxygen."
            cash += proceeds
            total += proceeds
            elapsed += seconds
            xp += count
            trips += 1
        stages.append((trips,total,elapsed,buys,outlay))
    return stages


if __name__ == '__main__':
    rows = []
    def line(text=""):
        rows.append(text)


    line("# Expedition economy")
    line()
    line("Run `python ArtSource/Equipment/economy.py` with PyYAML installed to rebuild this worksheet from the Unity assets. "
         "These are scenario estimates for a solo player. No playtime telemetry is assumed.")
    line()
    line("## Trip averages and suit milestones")
    line()
    line("The sample route buys available pack, oxygen, fins, net and propulsion upgrades before the next suit. "
         "Buy the required hulls in order. Carry forward spare gold and XP. Timings exclude relic hunts, sailing and optional quests. "
         "One expedition is a dive from the deck through sale. Equipment intervals exclude suits and the hull.")
    line()
    line("| Suit | Fishing ground | Gold per dive | Min per dive | Gold/min | Gear buys | Min per buy | Gear + hull | Next suit | Dives to suit | Min to suit |")
    line("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    stages = route()
    for s,(trips,amount,seconds,buys,outlay) in enumerate(stages,1):
        stats = f"{amount/trips:,.0f} | {seconds/60/trips:.2f} | {amount*60/seconds:,.0f}" if trips else "— | — | —"
        cadence = f"{seconds/60/buys:.2f}" if buys else "—"
        line(f"| {s} | {bands[zone_for(s)]['title']} | {stats} | "
             f"{buys} | {cadence} | {outlay:,} | {suits[s]['price']:,} | {trips} | {seconds/60:.1f} |")
    trips,amount,seconds,buys,outlay=map(sum,zip(*stages))
    line()
    line(f"Across {trips} dives the route averages **{amount/trips:,.0f} gold per dive**, **{seconds/trips/60:.2f} minutes per dive** "
         f"and **{amount*60/seconds:,.0f} gold/min**. That is {buys} gear purchases, one per {trips/buys:.1f} dives "
         f"or {seconds/60/buys:.1f} minutes on average. The final suit arrives at {seconds/60:.1f} minutes.")
    line()
    for pace in (5,10):
        line(f"- At {pace} seconds per aimed catch, this route takes {sum(s[2] for s in route(pace))/60:.1f} minutes.")
    line()
    line("## Local catch values and fully equipped dives")
    line()
    line("At each zone's earliest suit, equip all tiers available there, including optional lights. "
         "The same suit unlocks both Twilight Gardens and Ship Graveyard.")
    line()
    line("| Zone | Depth | Suit | Mean fish sale | Fish | Gold | Min | Gold/min |")
    line("|---|---:|---:|---:|---:|---:|---:|---:|")
    def eligible(s):
        return [sum(t["suit"]<=s for t in tracks[k]["tiers"]) for k in range(9)]
    for b,area in enumerate(bands):
        s = area["requiredTier"]
        fish,time,earn = dive(b,s,values(eligible(s)))
        line(f"| {area['title']} | {depth(b):g} m | {s} | {gold[b]:.2f} | {fish} | {earn:,.0f} | {time/60:.2f} | {60*earn/time:,.0f} |")
    line()
    line("## What each purchase changes")
    line()
    line("Compare the previous rank with the offered rank, holding other tracks at the highest rank allowed by that suit. "
         "Use the deepest unlocked zone. Sonar and claw rates cover cache hunting only. Hold rates include market runs. "
         "A zero delta means another constraint limits fish turnover, such as a full pack or closed-circuit air. "
         "Additional oxygen still increases the time available for exploration.")
    line()
    line("| Upgrade | Suit / level / hull | Gold | Stat before → after | Gold/min before → after | Change |")
    line("|---|---|---:|---|---:|---:|")
    units=["pack bonus","air","swim bonus","scoop limit","beam m","scan m","forward bonus","reach m","hold slots"]
    for k in range(9):
        track = tracks[k]
        for j,t in enumerate(track["tiers"]):
            s=t["suit"]
            b=zone_for(s)
            ranks=eligible(s)
            ranks[k]=j
            gear=values(ranks)
            before=rate(b,s,gear,k)
            stat=gear[k]
            gear[k]=t["value"]
            after=rate(b,s,gear,k)
            delta=f"{after/before-1:+.1%}" if before else "new route"
            line(f"| {t['label']} | {s} / {t['level']} / {t['hull']} | {price(t):,} | {stat} → {t['value']} {units[k]} | "
                 f"{before:,.1f} → {after:,.1f} | {delta} |")
    line()
    line("## What the next suit unlocks")
    line()
    line("Keep gear fixed at the previous suit's available ranks. Compare fishing at the deepest eligible band before and after changing suits. "
         "Air time below assumes a full cylinder with no safety reserve while above the closed-circuit threshold.")
    line()
    line("| New suit | Fishing ground | Tank endurance in seconds | Gold/min before → after | Change |")
    line("|---|---|---:|---:|---:|")
    for i in range(1,len(suits)):
        gear=values(eligible(i))
        previous=zone_for(i)
        new=zone_for(i+1)
        before=rate(previous,i,gear,NET)
        after=rate(new,i+1,gear,NET)
        old_air, new_air=[max(gear[TANK],starter_air)*s["oxygenEfficiency"]/drain for s in suits[i-1:i+1]]
        line(f"| {suits[i]['displayName']} | {bands[new]['title']} | {old_air:.0f} → {new_air:.0f} | {before:,.1f} → {after:,.1f} | {after/before-1:+.1%} |")
    line()
    line("## Mastery beyond the last generation")
    line()
    line("Compare stock final gear with five extra ranks on a single track. "
         "The drive uses the fishing route. The claw and sonar use the cache route.")
    line()
    line("| Equipment | First rank | Five ranks total | Stat before → after | Gold/min before → after |")
    line("|---|---:|---:|---:|---:|")
    for kind in (SONAR,DRIVE,CLAW):
        t=tracks[kind]
        if not t["masteryGain"]:
            continue
        s=max(t["tiers"][-1]["suit"], db["masterySuit"])
        b=zone_for(s)
        gear=values(eligible(s))
        start=gear[kind]
        before=rate(b,s,gear,kind)
        gear[kind]+=t["masteryGain"]*.5
        after=rate(b,s,gear,kind)
        prices=[price({"suit":s,"catches":db["masteryCatches"]+r*db["extraCatchesPerRank"]}) for r in range(5)]
        line(f"| {t['title']} | {prices[0]:,} | {sum(prices):,} | {start} → {gear[kind]:g} | {before:,.1f} → {after:,.1f} |")
    line()
    line("## Inputs and limits")
    line()
    line(f"- One catch awards one XP. Level up every {xp_step} catches. The Crownfin costs {hull:,}. "
         "Suit costs and gates come from Suits.asset. Equipment uses the best base catch value unlocked by the required suit "
         "times the tier catch budget and global price scale, rounded to the nearest five.")
    line(f"- The net targets pelagic fish in calm water. Integrate the 25 rarity rolls per family and uniform lengths using "
         "the game's sale formula at the midpoint of each band. Ignore storms, lures, refrigeration, legacy species, first visits and deaths.")
    line(f"- Allow {deck_time} s on deck, a {horizontal} m horizontal round trip, {swim:g} m/s swimming and straight vertical travel with depth thrust. "
         f"Budget {reserve:.0%} spare oxygen at {drain:g} units/s before suit efficiency. Stop charging air below a closed-circuit suit's threshold. "
         "Ignore acceleration, grace time, obstructions and pressure slowdown.")
    line(f"- Assume {sweep_search} s per aimed sweep and a {extra_fish_chance:.0%} conditional chance per additional fish inside the net radius. "
         "In darkness, assume longer beams save up to a quarter of search time. Fog, water clarity and terrain can reduce the benefit.")
    line(f"- For cache runs assume {cache_search} s base search divided by 0.75 for lower density and by (1 + scan radius / 45), a {cache_offset} m approach each way minus claw reach, "
         "and 3 s interaction. Weight eligible structures and loot by Atlas.asset. For storage amortize a "
         f"{market_time} s market stop across a full Crownfin hold. Selling directly after every dive removes this benefit.")
    line("- Suit 8 improves air efficiency on the way to the Dark Lands and unlocks the last tools and mastery. "
         "Suit 7 already permits unlimited depth. Reinforcement changes gear performance without raising fish sale prices.")
    (root/"Documentation/EXPEDITION_ECONOMY.md").write_text("\n".join(rows)+"\n",encoding="utf-8")

