# Pressure progression

Open Assets/BelowTheSurface/Resources/Pressure/Suits.asset in the Inspector. Keep the starter first, keep save IDs stable and append tiers in order. The profile stores the highest owned suit and equips it automatically. Unknown or missing keys fall back to Skiff.

| Suit | Diver level | Cost | Safe / maximum metres | Gauge bar | Oxygen efficiency |
| --- | ---: | ---: | ---: | ---: | ---: |
| Skiff | 1 | Free | 11 / 15 | 1.5 | 1 |
| Breakwater | 3 | 300 | 32 / 40 | 4 | 1.12 |
| Hadal | 7 | 1500 | 120 / 150 | 15 | 1.35 |
| Prism | 14 | 10500 | 210 / 230 | 23 | 2.2 |
| Furnace | 24 | 17000 | 310 / 330 | 33 | 2.8 |
| Oracle | 33 | 32000 | 430 / 450 | 45 | 3.6 |
| Eclipse | 43 | 51000 | closed circuit from 450 / unlimited | self-balancing | 4.2 |

## Balancing

For finite suits, the shallower of permitted depth and 10 metres per bar controls access. A biome requiring a higher tier can reduce the effective limit further. Align each suit with the next boundary in Resources/Seafloor/Biomes.asset. Keep safe depth below that limit. Pressure uses the player's root relative to mean sea level. Swimming beyond the rating immediately locks catches, pickups and pearl rewards. Visor cracks grow over 20 seconds with a soft red tint confined to the corners. The first 5 seconds (crackSeconds) are damage-free. Damage then ramps from half to 1.5 times the average rate over 15 seconds (lethalSeconds). Ascending back within the rating clears the cracks and stops pressure damage without healing lost health. Both timings are editable on the catalog. The oxygen HUD still measures submersion at the head. Hadal opens both Twilight Gardens and Ship Graveyard. The final pressure-balanced suit has no depth ceiling.

See [the abyss kit](../Abyss/README.md) for current earnings, hull gates and purchase pacing. Diver levels use ten cumulative catches per level.

## Files and integration

- Inventory/SuitCatalog, FishingProfile and FishingHUD define the catalog, validate purchases at the upgrade crate, persist the ID and show the Suits tab.
- Player/BoatTestPlayer slows descent. Inventory/FishingProfile tracks exposure and applies damage through PlayerHealth. Player/VisorFracture draws the cracks. PlayerVitals, PlayerVitalsHUD, FirstPersonBodyVisuals and DiveAudio apply oxygen, warnings, camera movement, armor and DiveSounds/Strain.wav.
- Ocean/FishSchool, Player/DiveInteraction and Multiplayer/CoopSession.Encounters validate targets. CoopMessages and CoopSession with its Client and Server partials replicate equipment and check purchases on the host. Use matching builds with gameplay protocol 16 and Steam lobby protocol 18.
- Pressure.blend contains the three rigid attachment sets. build.py regenerates the Blender source, FBX meshes and color atlases from the base Brassfin model in Blender 4.5. Back up hand edits before regenerating. Mesh names end in a hyphen followed by the exact joint name. Assign the imported model, URP material and portrait in the catalog. The local camera omits the helmet.
