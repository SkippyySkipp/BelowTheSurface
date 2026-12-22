# Expedition equipment

The upgrade station sells gear per diver. The crew shares its hull and its upgrades. Each diver keeps their own hold contents and purchased cargo space. The [economy worksheet](EXPEDITION_ECONOMY.md) lists prices, tier effects and projected time between purchases.

## In the shop

| Location | What changes |
|---|---|
| Suits | Eight permanent pressure suits. The last two have a closed circuit at depth. |
| Dive gear 1 | Packs add both fish capacity and slots. Tanks add usable oxygen. Fins increase swimming speed in all directions. The vacuum remains available. |
| Dive gear 2 | Equip a net and press E to catch nearby fish with a single sweep. Each tier adds one potential catch. Weights and silent fins still have separate upgrades. |
| Dive gear 3 | Sonar reports the distance and bearing to an unclaimed cache. The drive assists forward swimming. Aim at a visible chest or pearl and press E to use the claw. The cargo chest upgrades personal storage from Crownfin onward. |
| Dive gear 4–5 | The starter headlamp is free. Purchase five longer-range lamps in order. F toggles the equipped lamp. The first descent past 65 m powers it automatically. |
| Dive gear 6 | Equip night vision instead of a lamp and use N to toggle it. |
| Boat upgrades | Browse the 18 hulls, buy the next crew boat or expand your personal cargo chest. Minnow and each later purchase add 10 slots per diver. |

Sonar checks the deterministic discovery map every two seconds without instantiating distant structures. A return alternates with rift guidance. Pressure warnings take priority. The host checks depth, line of sight, distance and survey receipts when claiming a cache. Sonar grants no reward on its own.

## Balancing and adding generations

1. Select **Assets/BelowTheSurface/Resources/ExpeditionGear.asset**. The Inspector shows prices below the track list. Each generation has a model, icon, label, stat, suit, hull, player level and catch budget. Use whole numbers for pack, tank, net and hold. Use decimal fractions for fins and drive. Light, sonar and claw use metres.
2. Append entries to **Tiers** in purchase order. The position is the saved rank, so keep existing ranks in place. The first tier is the first purchase. Net, lamp and pack have starter equipment. Keep tank and pack starting values aligned with PlayerVitals and PlayerInventory in OceanTest.
3. The price is the tier's catch budget multiplied by the most valuable eligible biome's base fish price and the global price scale, rounded to five gold. An individual player's progress never reprices a previous generation. Tune fish values in **Resources/Seafloor/Biomes.asset** and suit prices, ratings and level gates in **Resources/Pressure/Suits.asset**.
4. Sonar, drive and claw can train after the last tier and the mastery suit requirement. Each extra rank costs a linear number of additional catches. The added stat approaches **Mastery Gain** using `gain × ranks / (ranks + 5)`. Five ranks grant half the possible improvement. Additional generations preserve earned mastery.
5. Run `python ArtSource/Equipment/economy.py` for the worksheet and `python ArtSource/Equipment/pacing.py` for the [route simulations](PASSAGE_PACING.md). It uses the bundled tier definitions, suit costs, boat price, biome values and scene settings. Update the scenario assumptions when measured dive timings are available.

Player profiles retain the existing pack, tank, fin, net, optic, cargo and suit fields. The new expedition record starts at zero on older saves. Co-op peers must all use the same build. Purchases go through the host's profile and inventory revision checks.

## Art source

The editable lineup is in **ArtSource/Equipment/Expedition.blend**. The source scripts use millimetres, export metres and preserve the grip and foot origins. The net shaft uses Unity +Y. The fin blade extends along +Z. Lamp, drive and dial faces point toward −Z in model space.

Run `python ArtSource/Equipment/atlas.py` with NumPy and Pillow installed, then `blender -b --factory-startup --python-exit-code 1 -P ArtSource/Equipment/build.py` using Blender 5.2. The scripts regenerate the Blender file, textures, FBX files and transparent 256 px inventory renders. Pass a writable directory after `--` to render a lineup. Keep the Unity metadata and references when rebuilding. The three earlier net purchases still use the FieldGear kit.

The kit uses a shared UV trim sheet and procedural relief sculpting in height space. The bake converts hammered, stitched and enamel relief to tangent-space normals. The Unity material uses the base color, normal and emission maps. New models should use the same material remap and sprite import settings as a sibling generation.

## Regression checks

- With a fresh profile, confirm a free 12 m light, five fish capacity and one fish per scoop. Compare the shop icon and cost against the next tier. Deny purchases with inadequate gold, level, suit or hull.
- Fill an upgraded pack with different species, scroll to its last slot, sell and reconnect. Verify the selected lamp, net, suit, air capacity, cash and mastery.
- Compare forward speed with left and right strafing. Check both fin attachments during swimming and their removal on boarding. Test sonar against an unclaimed site, then survey and revisit. Confirm a blocked chest and one beyond the suit limit cannot be taken.
- With two matching builds, verify personal cargo after a shared hull upgrade. Have a guest purchase while the host watches their equipped gear. Check that a stale purchase cannot charge twice.
