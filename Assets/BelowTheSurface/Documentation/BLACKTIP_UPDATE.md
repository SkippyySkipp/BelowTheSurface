# BelowTheSurface | The Blacktip Update

**Spoilers below.** For a blind first dive, close this file, take your net, and swim below the boat. Bring a friend if you like.

## What changed

- **Room to swim.** The forest has roughly half as many stalks. Watch for layered canopies, leaves that part as you pass, and faint light along deeper fronds.
- **Two habitats.** OceanTest has 94 fish slots. Half favor the edges of kelp and half favor clearings. Fish may use open water if no nearby plant reaches their depth. Feeding and fleeing can temporarily pull them away from home.
- **Tide pearls.** Look for a trail of sparks rising from a scalloped shell. Approach, aim at its pearl and press **E**. You and living, submerged teammates within 8 m each receive the full payout and up to 18 oxygen. The reward is immediate and takes no bag space. A shell can only be claimed once, even when two divers reach it together.
- **Lantern jellies.** Look for small groups of drifting lights below 28 m. These animals are harmless. Their pulse follows the ocean clock.

| Water | Approximate shell depth | Coins per nearby diver |
| --- | ---: | ---: |
| Sunlit shallows | 8 m | $35 |
| Reef shelf | 26 m | $70 |
| Twilight slope | 51 m | $140 |
| Midnight waters | 91 m | $280 |

One shell can appear per depth band. New shells become available after 75 seconds if somebody explores nearby. Watch the return trip. A pearl helps with oxygen, but it won't refill an empty tank.

## When the fish scatter

From 18 m down, a blacktip can investigate the crew. Carrying more fish makes you more likely to draw its attention. A distant call, scattering fish and a heartbeat warn of an approach.

- **Distract it.** Select fish food and press **Q** nearby before the rush. This spends a serving.
- **Help each other.** Equip the net, turn toward the shark, and press **E** when the prompt appears. Another diver can drive it away too.
- **Dodge.** When it commits, swim across its path. It cannot turn mid-rush. A bite costs 18 health and the shark retreats. The shallows give you a way out.

A Green Gale shortens the time between encounters. No purchase is needed to defend yourself.

## Developer notes

In OceanTest, select **Ocean populations → Fish School** to tune Kelp Share, Shark Depth, Bite Damage, Shark Interval, Pearl Respawn, Pearl Base Value and Pearl Oxygen. Adjust **KelpAtlas** under Models/Environment/Kelp for blade lift, sway and glow.

Use the same updated project on both computers. The host decides hits, loot, oxygen and encounter positions. Steam lobby protocol 12 and game protocol 10 exclude older clients. No deploy is needed for Steam player hosting.

### Playtest checklist

1. In solo, collect the first pearl and check the balance and oxygen. Approach again before the cooldown ends.
2. At 18–30 m, try a net defense, a food distraction and a dodge on separate approaches. Check that a missed defense takes health only once.
3. With a friend, claim one shell together. Both nearby players should receive one payout. Try defending the other diver and disconnecting during a chase.
4. Check the kelp and jellyfish in daylight, at night and in a gale. Compare frame times on Low and High.
