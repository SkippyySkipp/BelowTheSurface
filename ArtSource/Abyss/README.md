# Beyond Twilight Gardens

Use the OceanTest scene in Unity 6000.7.0f1. Both launch points are on the nursery shelf. The bow faces the next drop along world +Z. Follow the HUD bearing and distance to the next shelf. Swim forward over each edge and surface anywhere. Both boats start anchored. Raise the anchor with everybody aboard to accelerate to 6.2 m/s. Lowering the anchor starts braking. Finish the stroke to leave the deck.

## Balance sheet

| Region | Depth in metres | Required equipment | Mean normal catch | Next purchase | Catches at mean |
| --- | --- | --- | ---: | --- | ---: |
| Sunlit Reef | 0–15 | Skiff | $11.07 | Sovereign $140 | 13 |
| Kelp Kingdom | 15–40 | Sovereign | $30.02 | Eclipse $1,150 | 39 |
| Twilight Gardens | 40–80 | Eclipse | $74.96 | Same suit to 150 m | |
| Ship Graveyard | 80–150 | Eclipse | $158.21 | Oracle $7,200 | 46 |
| Crystal Abyss | 150–230 | Oracle | $244.34 | Crownfin $8,000 and Furnace $15,500 | 97 |
| Volcanic Rift | 230–330 | Furnace | $372.56 | Prism $30,000 | 81 |
| Forgotten Civilization | 330–450 | Prism | $559.94 | Hadal $55,000 | 99 |
| Dark Lands | 450 onward | Hadal | $847.19 | Breakwater $90,000 (optional) | 107 |

Means use the configured population counts and 100 equally spaced length samples per species at the band midpoint, using 600 m for the last band. Counts round up from zero savings and only cover the listed prices. See [Passage pacing](../../Assets/BelowTheSurface/Documentation/PASSAGE_PACING.md) for the effects of level gates, tools, sailing and crew size. Existing Crownfin owners need about 64 Crystal catches for Furnace alone. The estimates exclude storm premiums, pearls, bonus fish, downtime, cargo limits and other spending. They are starting values for playtesting.

* Resources/Seafloor/Biomes.asset and Ocean/BiomeCatalog define habitat thresholds, atmosphere, generation and catchValue. Inventory/ItemDefinition bounds normal prices to 80–120% of that value before integer rounding. Size, rarity, species and location contribute. The depth bonus saturates 300 m into the last region. Existing gale catches still receive their 1.75 multiplier. Inventory and boat cargo retain the sale price recorded at capture.
* Resources/Pressure/Suits.asset, Inventory/SuitCatalog, FishingProfile and FishingHUD control progression. Each suit has an individual model, portrait and material on the Brassfin rig. Furnace and later suits and attractor upgrades four and five require hull tier 2 at purchase. Owned gear remains available on another boat. Extend BoatPrefab.HullTier and HullName when adding new hulls. Set requiredBoatTier for each suit and attractorHullTiers on FishingProfile. Host and local purchases share the checks.
* Player/BoatTestPlayer adds vertical thrust at depth. PlayerVitals suspends oxygen drain below the 450 m closed-circuit threshold for Hadal and Breakwater. Pressure damage and the recovery window still apply to lower tiers. Carry enough oxygen to return through the upper 450 m.

## Generation and art

Seafloor.Shelves defines the forward route. Nominal floor depths are 8.4, 19, 38, 61, 112, 184, 275, 381 and 500 m. Beyond the last biome, another ledge appears about every 216 m. The seed varies curved edges, escarpment width, sediment, floor relief and landmark placement. The host and guests sample the same triangular floor. Each camera reuses up to 49 tiles with up to three rebuilds per frame. Unity float precision limits extreme coordinates.

After the 500 m shelf, the Dark Lands vary mineral tint, growth density and occasional relics from earlier regions across seeded shelves. FishSchool recycles shoals through deep bands and shares them across occupied depths. CoopSession.Encounters repeats the last pearl opportunity while retaining one shared cooldown. Use matching clients and servers. See [network notes](../Fleet/Tests/NetworkReport.md).

Below.blend retains 40 modular game meshes and dense hidden Sculpt_ sources. The build.py script authors cross sections and UV islands, carves the subdivided versions by displacement, bakes cavity shading, pigment, curvature and tangent-space relief into two shared 4096 maps, then exports FBXs and reduced meshes in Outer.fbx. The runtime kit is in Resources/Abyss. Seafloor/Garden.shader handles movement, contact shadows, colored light spill and volcanic fractures. Abyss/Wisps.shader draws drifting lights on shared quads. The existing habitat audio mixer crossfades five original loops.

Rebuild with Blender 4.5 in background using --factory-startup --python ArtSource/Abyss/build.py and Python 3 with ArtSource/Abyss/sound.py. Back up manual edits first. Keep FBX names, mesh names and Unity metadata stable. Leave Relief in linear space. Both textures use a 4096 import limit.

## Playtest checklist

1. Visit each boundary from both sides. Check the camera and the host agree on the shelf edges. Overstress a lower tier, attempt a catch, ascend and check the cracks clear.
2. Buy Oracle on Tidefin. Verify Furnace and the fourth attractor stay locked until Crownfin. Reload after each purchase and check currency and ownership. Check the final preview reads Unlimited.
3. Sell one fish from each habitat. Compare the credited balance to its inventory value. Repeat with cargo and storm fish.
4. Follow the shelf edges to depths past 1 km, return and revisit the same coordinates. In co-op, separate by several shelves, then rejoin and compare nearby landmarks. Check the Unity Profiler for bounded mesh and texture counts.
