# Expedition economy

Run `python ArtSource/Equipment/economy.py` with PyYAML installed to rebuild this worksheet from the Unity assets. These are scenario estimates for a solo player. No playtime telemetry is assumed.

## Trip averages and suit milestones

The sample route buys available pack, oxygen, fins, net and propulsion upgrades before the next suit. The first Crownfin requirement adds the whole hull price to that stage. Carry forward spare gold and XP. One expedition is a dive from the deck through sale. Equipment intervals exclude suits and the hull.

| Suit | Fishing ground | Gold per dive | Min per dive | Gold/min | Gear buys | Min per buy | Gear + hull | Next suit | Dives to suit | Min to suit |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | Sunlit Reef | 87 | 1.36 | 64 | 4 | 2.72 | 385 | 300 | 8 | 10.9 |
| 2 | Kelp Kingdom | 430 | 1.69 | 255 | 4 | 2.95 | 1,380 | 1,500 | 7 | 11.8 |
| 3 | Ship Graveyard | 2,904 | 2.31 | 1,257 | 5 | 3.70 | 10,075 | 10,500 | 8 | 18.5 |
| 4 | Crystal Abyss | 4,698 | 2.44 | 1,924 | 2 | 9.77 | 18,960 | 17,000 | 8 | 19.5 |
| 5 | Volcanic Rift | 9,045 | 2.76 | 3,275 | 4 | 4.14 | 24,090 | 32,000 | 6 | 16.6 |
| 6 | Forgotten Civilization | 14,354 | 3.02 | 4,748 | 2 | 7.56 | 19,800 | 51,000 | 5 | 15.1 |
| 7 | Dark Lands | 26,668 | 3.70 | 7,199 | 3 | 6.17 | 49,800 | 84,000 | 5 | 18.5 |

Across 47 dives the route averages **6,891 gold per dive**, **2.36 minutes per dive** and **2,920 gold/min**. That is 24 gear purchases, one per 2.0 dives or 4.6 minutes on average. The final suit arrives at 110.9 minutes.

- At 5 seconds per aimed catch, this route takes 95.1 minutes.
- At 10 seconds per aimed catch, this route takes 137.2 minutes.

## Local catch values and fully equipped dives

At each zone's earliest suit, equip all tiers available there, including optional lights. The same suit unlocks both Twilight Gardens and Ship Graveyard.

| Zone | Depth | Suit | Mean fish sale | Fish | Gold | Min | Gold/min |
|---|---:|---:|---:|---:|---:|---:|---:|
| Sunlit Reef | 7.5 m | 1 | 11.28 | 10 | 113 | 1.30 | 87 |
| Kelp Kingdom | 27.5 m | 2 | 30.38 | 15 | 456 | 1.63 | 280 |
| Twilight Gardens | 60 m | 3 | 74.70 | 20 | 1,494 | 2.01 | 743 |
| Ship Graveyard | 115 m | 3 | 149.88 | 20 | 2,998 | 2.07 | 1,448 |
| Crystal Abyss | 190 m | 4 | 234.92 | 20 | 4,698 | 2.22 | 2,115 |
| Volcanic Rift | 280 m | 5 | 361.78 | 26 | 9,406 | 2.51 | 3,749 |
| Forgotten Civilization | 390 m | 6 | 552.07 | 26 | 14,354 | 2.73 | 5,249 |
| Dark Lands | 600 m | 7 | 843.91 | 33 | 27,849 | 3.36 | 8,278 |

## What each purchase changes

Compare the previous rank with the offered rank, holding other tracks at the highest rank allowed by that suit. Use the deepest unlocked zone. Sonar and claw rates cover cache hunting only. Hold rates include market runs. A zero delta means another constraint limits fish turnover, such as a full pack or closed-circuit air. Additional oxygen still increases the time available for exploration.

| Upgrade | Suit / level / hull | Gold | Stat before → after | Gold/min before → after | Change |
|---|---|---:|---|---:|---:|
| Harbor dive pack | 1 / 1 / 1 | 70 | 0 → 5 pack bonus | 61.3 → 87.0 | +41.9% |
| Ember dive pack | 2 / 3 / 1 | 290 | 5 → 10 pack bonus | 231.4 → 279.9 | +21.0% |
| Glacier dive pack | 3 / 7 / 1 | 1,860 | 10 → 15 pack bonus | 1,226.9 → 1,447.5 | +18.0% |
| Royal dive pack | 5 / 24 / 2 | 5,110 | 15 → 21 pack bonus | 3,229.7 → 3,749.0 | +16.1% |
| Eclipse dive pack | 7 / 43 / 2 | 14,110 | 21 → 28 pack bonus | 7,165.9 → 8,277.8 | +15.5% |
| Harbor oxygen tank | 1 / 1 / 1 | 95 | 100 → 150 air | 83.2 → 87.0 | +4.7% |
| Ember oxygen tank | 2 / 3 / 1 | 320 | 150 → 220 air | 279.9 → 279.9 | +0.0% |
| Glacier oxygen tank | 3 / 7 / 1 | 1,860 | 220 → 300 air | 1,447.5 → 1,447.5 | +0.0% |
| Royal oxygen tank | 4 / 14 / 1 | 3,600 | 300 → 395 air | 2,114.7 → 2,114.7 | +0.0% |
| Eclipse oxygen tank | 6 / 33 / 2 | 9,900 | 395 → 500 air | 5,249.2 → 5,249.2 | +0.0% |
| Harbor swim fins | 1 / 1 / 1 | 110 | 0 → 0.15 swim bonus | 85.3 → 87.0 | +2.0% |
| Ember swim fins | 2 / 3 / 1 | 385 | 0.15 → 0.3 swim bonus | 273.0 → 279.9 | +2.5% |
| Glacier swim fins | 3 / 7 / 1 | 2,170 | 0.3 → 0.45 swim bonus | 1,389.4 → 1,447.5 | +4.2% |
| Royal swim fins | 5 / 24 / 2 | 6,205 | 0.45 → 0.57 swim bonus | 3,631.8 → 3,749.0 | +3.2% |
| Eclipse swim fins | 7 / 43 / 2 | 16,600 | 0.57 → 0.68 swim bonus | 8,015.3 → 8,277.8 | +3.3% |
| Tidebound Net | 1 / 1 / 1 | 110 | 1 → 2 scoop limit | 63.7 → 87.0 | +36.6% |
| Frostfin Net | 2 / 3 / 1 | 385 | 2 → 3 scoop limit | 251.4 → 279.9 | +11.3% |
| Abyssal Net | 3 / 7 / 1 | 2,325 | 3 → 4 scoop limit | 1,390.1 → 1,447.5 | +4.1% |
| Corsair Net | 5 / 24 / 2 | 6,935 | 4 → 5 scoop limit | 3,671.7 → 3,749.0 | +2.1% |
| Eclipse Net | 7 / 43 / 2 | 19,090 | 5 → 6 scoop limit | 8,195.0 → 8,277.8 | +1.0% |
| Harbor dive light | 2 / 3 / 1 | 255 | 12 → 25 beam m | 279.9 → 279.9 | +0.0% |
| Ember dive light | 3 / 7 / 1 | 1,550 | 25 → 40 beam m | 1,412.1 → 1,447.5 | +2.5% |
| Glacier dive light | 4 / 14 / 1 | 2,880 | 40 → 50 beam m | 2,098.3 → 2,114.7 | +0.8% |
| Royal dive light | 6 / 33 / 2 | 8,250 | 50 → 60 beam m | 5,221.8 → 5,249.2 | +0.5% |
| Eclipse dive light | 8 / 53 / 2 | 14,940 | 60 → 72 beam m | 8,284.1 → 8,320.8 | +0.4% |
| Harbor wreck sonar | 2 / 3 / 1 | 290 | 0 → 18 scan m | 24.2 → 32.5 | +34.4% |
| Ember wreck sonar | 3 / 7 / 1 | 1,860 | 18 → 28 scan m | 158.8 → 180.2 | +13.5% |
| Glacier wreck sonar | 4 / 14 / 1 | 3,360 | 28 → 40 scan m | 281.0 → 319.7 | +13.8% |
| Royal wreck sonar | 6 / 33 / 2 | 8,800 | 40 → 55 scan m | 747.2 → 856.9 | +14.7% |
| Eclipse wreck sonar | 8 / 53 / 2 | 15,770 | 55 → 72 scan m | 1,322.4 → 1,509.2 | +14.1% |
| Harbor dive drive | 3 / 7 / 1 | 1,860 | 0 → 0.12 forward bonus | 1,441.1 → 1,447.5 | +0.4% |
| Ember dive drive | 4 / 14 / 1 | 3,360 | 0.12 → 0.22 forward bonus | 2,108.7 → 2,114.7 | +0.3% |
| Glacier dive drive | 5 / 24 / 2 | 5,840 | 0.22 → 0.31 forward bonus | 3,742.3 → 3,749.0 | +0.2% |
| Royal dive drive | 6 / 33 / 2 | 9,900 | 0.31 → 0.39 forward bonus | 5,242.5 → 5,249.2 | +0.1% |
| Eclipse dive drive | 8 / 53 / 2 | 18,260 | 0.39 → 0.46 forward bonus | 8,314.5 → 8,320.8 | +0.1% |
| Harbor salvage claw | 1 / 1 / 1 | 70 | 3 → 4 reach m | 9.0 → 9.0 | +0.9% |
| Ember salvage claw | 2 / 3 / 1 | 255 | 4 → 5 reach m | 32.1 → 32.5 | +1.1% |
| Glacier salvage claw | 4 / 14 / 1 | 2,640 | 5 → 6 reach m | 315.8 → 319.7 | +1.2% |
| Royal salvage claw | 5 / 24 / 2 | 4,745 | 6 → 7 reach m | 490.0 → 495.7 | +1.2% |
| Eclipse salvage claw | 7 / 43 / 2 | 13,280 | 7 → 8.5 reach m | 1,297.5 → 1,322.4 | +1.9% |
| Harbor cargo chest | 4 / 14 / 2 | 3,360 | 40 → 75 hold slots | 1,726.2 → 1,888.0 | +9.4% |
| Ember cargo chest | 5 / 24 / 2 | 6,205 | 75 → 100 hold slots | 3,293.9 → 3,397.0 | +3.1% |
| Glacier cargo chest | 6 / 33 / 2 | 10,450 | 100 → 125 hold slots | 4,793.5 → 4,878.2 | +1.8% |
| Royal cargo chest | 7 / 43 / 2 | 18,260 | 125 → 150 hold slots | 7,675.5 → 7,769.7 | +1.2% |
| Eclipse cargo chest | 8 / 53 / 2 | 20,750 | 150 → 180 hold slots | 7,807.6 → 7,888.7 | +1.0% |

## What the next suit unlocks

Keep gear fixed at the previous suit's available ranks. Compare fishing at the deepest eligible band before and after changing suits. Air time below assumes a full cylinder with no safety reserve while above the closed-circuit threshold.

| New suit | Fishing ground | Tank endurance in seconds | Gold/min before → after | Change |
|---|---|---:|---:|---:|
| Sovereign | Kelp Kingdom | 91 → 102 | 87.0 → 205.6 | +136.3% |
| Eclipse | Ship Graveyard | 149 → 180 | 279.9 → 1,104.2 | +294.5% |
| Oracle | Crystal Abyss | 245 → 400 | 1,447.5 → 2,092.4 | +44.5% |
| Furnace | Volcanic Rift | 527 → 670 | 2,114.7 → 3,057.2 | +44.6% |
| Prism | Forgotten Civilization | 670 → 862 | 3,749.0 → 5,215.1 | +39.1% |
| Hadal | Dark Lands | 1091 → 1273 | 5,249.2 → 6,859.2 | +30.7% |
| Breakwater | Dark Lands | 1273 → 1515 | 8,277.8 → 8,277.8 | +0.0% |

## Mastery beyond the last generation

Compare stock final gear with five extra ranks on a single track. The drive uses the fishing route. The claw and sonar use the cache route.

| Equipment | First rank | Five ranks total | Stat before → after | Gold/min before → after |
|---|---:|---:|---:|---:|
| Wreck sonar | 19,920 | 124,500 | 72 → 84.5 | 1,509.2 → 1,640.9 |
| Dive drive | 19,920 | 124,500 | 0.46 → 0.55 | 8,320.8 → 8,328.2 |
| Salvage claw | 19,920 | 124,500 | 8.5 → 9.75 | 1,509.2 → 1,537.3 |

## Inputs and limits

- One catch awards one XP. Level up every 10 catches. The Crownfin costs 12,000. Suit costs and gates come from Suits.asset. Equipment uses the best base catch value unlocked by the required suit times the tier catch budget and global price scale, rounded to the nearest five.
- The net targets pelagic fish in calm water. Integrate the 25 rarity rolls per family and uniform lengths using the game's sale formula at the midpoint of each band. Ignore storms, lures, refrigeration, legacy species, first visits and deaths.
- Allow 22 s on deck, a 24 m horizontal round trip, 3.2 m/s swimming and straight vertical travel with depth thrust. Budget 15% spare oxygen at 1.65 units/s before suit efficiency. Stop charging air below a closed-circuit suit's threshold. Ignore acceleration, grace time, obstructions and pressure slowdown.
- Assume 7 s per aimed sweep and a 55% conditional chance per additional fish inside the net radius. In darkness, assume longer beams save up to a quarter of search time. Fog, water clarity and terrain can reduce the benefit.
- For cache runs assume 55 s search divided by (1 + scan radius / 45), a 12 m approach each way minus claw reach, and 3 s interaction. Weight eligible structures and loot by Atlas.asset. For storage amortize a 60 s market stop across a full Crownfin hold. Selling directly after every dive removes this benefit.
- Suit 8 improves air efficiency on the way to the Dark Lands and unlocks the last tools and mastery. Suit 7 already permits unlimited depth. Reinforcement changes gear performance without raising fish sale prices.
