# Beyond Twilight Gardens

Use the OceanTest scene in Unity 6000.7.0f1. The starting boat is near the origin. A rift runs through X 48, Z 0. At 6 m and below, a Hadal or better suit adds a bearing and distance to the habitat label. Inside the central 8 m, swim directly down or up. The heading is relative to the diver's body. Steer away from the centre at a shelf to explore it.

## Balance sheet

| Region | Depth in metres | Required equipment | Mean normal catch | Next purchase | Catches at mean |
| --- | --- | --- | ---: | --- | ---: |
| Sunlit Reef | 0–15 | Skiff | $11.07 | Breakwater $300 | 28 |
| Kelp Kingdom | 15–40 | Breakwater | $30.02 | Hadal $1,500 | 50 |
| Twilight Gardens | 40–80 | Hadal | $74.96 | Same suit to 150 m | |
| Ship Graveyard | 80–150 | Hadal | $158.21 | Prism $10,500 | 67 |
| Crystal Abyss | 150–230 | Prism | $244.34 | Crownfin $12,000 and Furnace $17,000 | 119 |
| Volcanic Rift | 230–330 | Furnace | $372.56 | Oracle $32,000 | 86 |
| Forgotten Civilization | 330–450 | Oracle | $559.94 | Eclipse $51,000 | 92 |
| Dark Lands | 450 onward | Eclipse | $847.19 | Open-ended exploration | |

Means use the configured population counts and 100 equally spaced length samples per species at the band midpoint, using 600 m for the last band. Counts round up from zero savings. Existing Crownfin owners need about 70 Crystal catches for Furnace alone. The estimates exclude storm premiums, pearls, bonus fish, downtime, cargo limits and other spending. They are starting values for playtesting.

* Resources/Seafloor/Biomes.asset and Ocean/BiomeCatalog define habitat thresholds, atmosphere, generation and catchValue. Inventory/ItemDefinition bounds normal prices to 80–120% of that value before integer rounding. Size, rarity, species and location contribute. The depth bonus saturates 300 m into the last region. Existing gale catches still receive their 1.75 multiplier. Inventory and boat cargo retain the sale price recorded at capture.
* Resources/Pressure/Suits.asset, Inventory/SuitCatalog, FishingProfile and FishingHUD control progression. The four Hadal upgrades share the rig and preview icon, with separate material finishes. The final three and attractor upgrades four and five require hull tier 2 at purchase. Owned gear remains available on another boat. Extend BoatPrefab.HullTier and HullName when adding new hulls. Set requiredBoatTier for each suit and attractorHullTiers on FishingProfile. Host and local purchases share the checks.
* Player/BoatTestPlayer adds vertical thrust at depth. PlayerVitals suspends oxygen drain below the Eclipse closed-circuit threshold. Pressure damage and the recovery window still apply to lower tiers. Carry enough oxygen to return through the upper 450 m.

## Generation and art

Ocean/Seafloor samples the upper surface and then a succession of ledges 36 m apart from 112 m. The same seeded cell openings and triangle interpolation drive host and rendered surfaces. Each rift has an uninterrupted core. Ledges support descent and permit escape from underneath. They are not enclosed solid caves. Props are decorative and nonblocking. Each camera reuses up to 124 tiles with three rebuilds per frame. As with horizontal travel, Unity float precision limits extreme coordinates.

Below 522 m, the Dark Lands vary mineral tint, growth density and occasional relics from earlier regions in seeded groups of chambers. FishSchool recycles shoals through deep bands and shares them across occupied depths. CoopSession.Encounters repeats the last pearl opportunity while retaining one shared cooldown. Match gameplay protocol 16 and Steam lobby 18 across builds.

Below.blend retains 40 modular game meshes and dense hidden Sculpt_ sources. The build.py script authors cross sections and UV islands, carves the subdivided versions by displacement, bakes cavity shading, pigment, curvature and tangent-space relief into two shared 4096 maps, then exports FBXs and reduced meshes in Outer.fbx. The runtime kit is in Resources/Abyss. Seafloor/Garden.shader handles movement, contact shadows, colored light spill and volcanic fractures. Abyss/Wisps.shader draws drifting lights on shared quads. The existing habitat audio mixer crossfades five original loops.

Rebuild with Blender 4.5 in background using --factory-startup --python ArtSource/Abyss/build.py and Python 3 with ArtSource/Abyss/sound.py. Back up manual edits first. Keep FBX names, mesh names and Unity metadata stable. Leave Relief in linear space. Both textures use a 4096 import limit.

## Playtest checklist

1. Visit each boundary from both sides. Check the camera and the host agree on the openings. Overstress a lower tier, attempt a catch, ascend and check the cracks clear.
2. Buy Prism on Tidefin. Verify Furnace and the fourth attractor stay locked until Crownfin. Reload after each purchase and check currency and ownership. Check the final preview reads Unlimited.
3. Sell one fish from each habitat. Compare the credited balance to its inventory value. Repeat with cargo and storm fish.
4. Dive the clear shaft past 1 km, return and revisit the same coordinates. In co-op, separate by several chambers, then rejoin and compare nearby landmarks. Check the Unity Profiler for bounded mesh and texture counts.
