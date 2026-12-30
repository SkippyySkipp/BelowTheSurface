"""Read-only solo progression checks and scenario estimates. Python 3.10+, PyYAML.

Run python -B ArtSource/Haven/check_diving_economy.py from the project root.
No Unity, player saves, output files, network access or real-time clock required.
"""

from collections import Counter
from dataclasses import dataclass
from functools import lru_cache
from itertools import accumulate
from math import dist, inf
from pathlib import Path
from random import Random
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Equipment"))
import economy as e  # Shared YAML, scene, fleet, stats and float32 price reader.


def runtime(path):
    return (e.root / "Runtime" / path).read_text(encoding="utf-8-sig")


def number(path, pattern):
    return float(re.search(pattern, runtime(path))[1])


GRACE = e.number(e.scene, "underwaterGraceSeconds")
RESPAWN = e.number(e.scene, "respawnDelay")
RECOVERY = e.number(e.scene, "surfaceRecoveryPerSecond")
SAIL = number("Boats/BoatController.cs", r"passageSpeed\s*=\s*([\d.]+)")
DRAG = number("Inventory/FishingProfile.Deep.cs", r"maximumCatchDrag\s*=\s*([\d.]+)")
PREMIUM = number("Inventory/ItemDefinition.cs", r"depthMetres-500,0,3000\)\*([\d.]+)")
MARKS = {name: (int(x), int(z), int(depth), int(index))
         for name, index, x, z, depth in re.findall(
             r'new\("([^"]+)","[^"]+",(\d+),(-?\d+),(-?\d+),(\d+),', runtime("Ocean/Soundings.cs"))}
HUNTS = {int(tier): (int(count), int(depth)) for tier, count, depth in re.findall(
    r'new\(Legend\.\w+,"[^"]+","[^"]+",(\d+),(\d+),(\d+),', runtime("Ocean/LegendGrounds.cs"))}
CORE = (e.TANK, e.PACK, e.FINS, e.NET, e.DRIVE)
TRIALS = 256


@dataclass(frozen=True)
class Profile:
    name: str
    sweep: float          # seconds per aimed scoop including finding the next target
    efficiency: float     # fraction of straight-line travel speed
    reserve: float        # oxygen fraction left on returning
    loss: float           # stress assumption for unrecovered cargo
    deck: int             # seconds boarding, selling and shopping
    relic: int            # assumed seconds per required relic


PROFILES = (Profile("Novice", 10, .85, .25, .10, 30, 45),
            Profile("Typical", 7, .95, .15, .04, 22, 30),
            Profile("Practiced", 5, 1, .10, .01, 15, 18))


def limit(suit):
    return inf if suit["pressureBalanced"] else min(suit["permittedDepth"], suit["resistance"] * 10)


def verify():
    """Check authored gate consistency, independently of timing and price experiments."""
    assert len(e.suits) == 38 and len(e.ships) + 2 == 18 and len(MARKS) == 13 and len(HUNTS) == 7
    assert len(set(s["id"] for s in e.suits)) == len(e.suits)
    assert sorted(v.get("saveId") or i for i, v in enumerate(e.ships, 3)) == list(range(3, 19))
    assert min(e.hull_prices[2:]) > 0
    for index, suit in enumerate(e.suits):
        assert suit["tier"] == index + 1 and suit["safeDepth"] < limit(suit)
        assert 1 <= suit["requiredBoatTier"] < len(e.hull_prices)
        if not index:
            continue
        prev = e.suits[index-1]
        assert suit["price"] > 0 and suit["requiredLevel"] >= prev["requiredLevel"]
        assert limit(suit) > limit(prev) or (
            limit(suit) == limit(prev) == inf and suit["safeDepth"] <= prev["safeDepth"]
            and suit["oxygenEfficiency"] > prev["oxygenEfficiency"]), suit["id"]
    for name, (_, _, depth, index) in MARKS.items():
        assert depth < limit(e.suits[index]), name
    for tier, (count, depth) in HUNTS.items():
        assert 0 < count <= 5 and depth < limit(e.suits[tier-2]), tier
    for track in e.tracks.values():
        prior = track["starter"]
        for t in track["tiers"]:
            assert 1 <= t["suit"] <= len(e.suits) and 1 <= t["hull"] < len(e.hull_prices)
            assert t["value"] > prior and e.price(t) > 0, t["label"]
            prior = t["value"]
    print("PASS catalog checks", len(e.suits), "suits,", len(e.hull_prices)-1, "hulls,",
          sum(len(t["tiers"]) for t in e.tracks.values()), "gear ranks,",
          len(MARKS), "mark depths,", sum(c for c, _ in HUNTS.values()), "required relics")


@lru_cache(None)
def fish(depth, rank):
    """Mean ordinary pelagic catch, integrating both editions and 64 lengths.

    Apply AdultLength before ItemDefinition.Price. Discard impossible targets
    for this net. Count the time spent finding them separately.
    """
    index = max(i for i, zone in enumerate(e.bands) if zone["minDepth"] <= depth)
    zone = e.bands[index]
    lo, hi = zone["minDepth"], zone["maxDepth"] or zone["minDepth"] + 300
    size = zone["fish"][0]["length"]
    good = value = drag = second = 0
    weights = Counter()
    for variant in range(25):
        chance = ((variant+1)/25)**(1/1.75) - (variant/25)**(1/1.75)
        score = variant + index*3
        rarity = 2.2 if score >= 36 else 1.65 if score >= 24 else 1.25 if score >= 12 else 1
        quality = min(1, ((8+score*2)*rarity-6)/179)
        for edition in (0, 1):
            power = index + (2 if variant >= 23 else 0) if edition and index and variant >= 17 else 0
            if power > rank + 2:
                continue
            good += chance/2
            if power > rank or (score >= 36 and depth >= 18):
                second += chance/2
            for i in range(64):
                roll = size["x"] + (size["y"]-size["x"])*(i+.5)/64
                length = min(1.2+.14*index, max(.32, roll*(1.24+.075*index)))
                if power:
                    length = min(5.4, 1.25 + power*.38 + length*.31)
                if (6 <= depth < 15 and length >= .62) or (depth >= 15 and score >= 24):
                    drag += (min(.13, max(.045, length*.09))+.04)*chance/128
                fraction = min(1, max(0, (length-size["x"])/(size["y"]-size["x"])))
                factor = .8+.2*fraction+.16*quality+.04*min(1, (depth-lo)/(hi-lo))
                premium = 1+min(3000, max(0, depth-500))*PREMIUM
                price = round(zone["catchValue"]*factor*premium)
                weights[price] += chance/128
                value += price*chance/128
    return value/good, drag/good, good, second/good, tuple(weights), tuple(accumulate(weights.values()))


@lru_cache(None)
def outing(p, tier, depth, ranks):
    """Model a loaded ascent. Budget closed-circuit time separately from elapsed time."""
    suit = e.suits[tier-1]
    assert depth < limit(suit)
    pack, tank, fins, net, _, _, drive, _, _ = e.values(ranks)
    price, weight, eligible, twice, _, _ = fish(depth, ranks[e.NET])
    speed = e.swim * (1+fins) * p.efficiency
    across = e.horizontal / (speed*(1+drive))
    plunge = wet_leg = 0
    for metre in range(depth):
        thrust = min(2, (tier-1)*.5)*min(1, max(0, (metre+.5-35)/100))
        seconds = 1 / (speed*(1+thrust))
        plunge += seconds
        if not suit["pressureBalanced"] or metre < suit["safeDepth"]:
            wet_leg += seconds
    multiple = sum((e.extra_fish_chance*eligible*(1-twice))**i for i in range(int(net)))
    per_fish = (max(p.sweep, e.cooldown)/eligible + twice*1.2) / multiple
    closed = suit["pressureBalanced"] and depth >= suit["safeDepth"]
    for count in range(int(pack)+e.starter_pack, 0, -1):
        legs = 1+1/(1-min(DRAG, count*weight))
        search = per_fish*count
        air_time = max(0, wet_leg*legs + (0 if closed else across+search) - GRACE)
        spent = air_time*e.drain/suit["oxygenEfficiency"]
        if spent <= max(e.starter_air, tank)*(1-p.reserve):
            deck = max(p.deck, spent/RECOVERY)
            return count, price*count, plunge*legs+across, search, deck
    raise AssertionError(f"No ordinary catch within air reserve at {depth} m, {tier=}, {p.name}")


def location(tier):
    """Fishing depth above charted sand. Oracle samples midwater in the basin."""
    name = ("Coastal Shallows", "Coral Gardens", "Shipwreck Graveyard", "Midnight Basin",
            "Midnight Basin", "Volcanic Fields", "The Abyss", "The Mariana Rift")[min(7, tier-1)]
    x, z, floor, _ = MARKS[name]
    return (x, z), e.suits[tier-1]["safeDepth"] if tier == 4 else floor-2


def route(p, run, first_tank):
    """Sequential purchases with cash and catch XP carried through every gate."""
    rng = Random(36217+run)
    prices = Random(8249+run)
    cash = catches = elapsed = 0
    hull = 1
    ranks = [0]*len(e.tracks)
    pos = (0, 0)
    times = {}
    for tier, target in enumerate(e.suits[1:], 1):
        new, depth = location(tier)
        if new != pos:
            elapsed += dist(pos, new)/(SAIL*p.efficiency)+11
            pos = new
        if tier+1 in HUNTS:
            elapsed += HUNTS[tier+1][0]*p.relic
        for _ in range(500):
            level = 1 + catches//e.xp_step
            for kind in CORE:
                items = e.tracks[kind]["tiers"]
                if ranks[kind] == len(items):
                    continue
                item = items[ranks[kind]]
                if item["suit"] > tier or item["level"] > level or item["hull"] > hull:
                    continue
                price = first_tank if kind == e.TANK and not ranks[kind] else e.price(item)
                if cash < price:
                    break
                cash -= price
                ranks[kind] += 1
                times.setdefault("first", elapsed)
            else:
                while hull < target["requiredBoatTier"] and cash >= e.hull_prices[hull+1]:
                    hull += 1
                    cash -= e.hull_prices[hull]
                    times.setdefault("Crownfin", elapsed)
                if level >= target["requiredLevel"] and hull >= target["requiredBoatTier"] and cash >= target["price"]:
                    cash -= target["price"]
                    times[tier+1] = elapsed
                    break
            count, _, swim, search, deck = outing(p, tier, depth, tuple(ranks))
            landed = max(1, round(count*rng.uniform(.78, 1)))
            elapsed += swim + search*landed/count + deck
            catches += landed
            if rng.random() < p.loss:
                elapsed += RESPAWN
            else:
                values, weights = fish(depth, ranks[e.NET])[-2:]
                cash += sum(prices.choices(values, cum_weights=weights, k=landed))
        else:
            raise AssertionError(f"No progress at {tier=}")
    return times


def report():
    verify()
    first = e.tracks[e.TANK]["tiers"][0]
    old, lower, test = [e.price(dict(first, catches=n)) for n in (8, 6, 5)]
    print(f"First tank in project ${e.price(first)}. Sensitivity only ${old} vs ${lower} vs ${test}.")
    price = fish(6, 0)[0]
    for oxygen, cargo, success in ((60, 2, .96), (20, 4, .65)):
        delta = price*(success-(1-success)*cargo)
        print(f"Assumed {success:.0%} safe return, {oxygen} oxygen, {cargo} fish. One more fish EV ${delta:+.2f}.")
    for p in PROFILES:
        print(f"\n{p.name} | kit, depth, fish, gross, travel s, search s, deck s, retained/min")
        for kit, tier, depth, loadout in [("base", 1, 6, ()), ("tank", 1, 6, (e.TANK,)),
                                           ("pack", 1, 6, (e.PACK,)), ("core", 4, 210, CORE),
                                           ("core", 5, 258, CORE), ("core", 38, 475, CORE),
                                           ("core", 38, 2398, CORE)]:
            suit = e.suits[tier-1]
            ranks = tuple(sum(item["suit"] <= tier and item["hull"] <= suit["requiredBoatTier"]
                              and item["level"] <= suit["requiredLevel"] for item in e.tracks[k]["tiers"])
                          if k in loadout else 0 for k in range(len(e.tracks)))
            n, sale, swim, search, deck = outing(p, tier, depth, ranks)
            net = 60*sale*(1-p.loss)/(swim+search+deck+p.loss*RESPAWN)
            print(f"{kit} {depth:4} {n:2} {sale:8.1f} {swim:5.1f} {search:5.1f} {deck:5.1f} {net:8.1f}")
        print(f"Air first, {TRIALS} runs | median minutes for first purchase, suits 2, 3, 4, Crownfin, 5, 8, 38 (P10-P90)")
        for price in dict.fromkeys((old, lower, test, e.price(first))):
            routes = [route(p, i, price) for i in range(TRIALS)]
            def minutes(key, quantile=.5):
                return sorted(r[key] for r in routes)[round((TRIALS-1)*quantile)]/60
            print(f"${price}", *(f"{minutes(k):.2f}" for k in ("first", 2, 3, 4, "Crownfin", 5, 8, 38)),
                  f"({minutes(38, .1):.2f}-{minutes(38, .9):.2f})")


if __name__ == "__main__":
    report()
