# Pressure progression

Open Assets/BelowTheSurface/Resources/Pressure/Suits.asset in the Inspector. Keep the starter first, keep save IDs stable and append tiers in order. The profile stores the highest owned suit and equips it automatically. Unknown or missing keys fall back to Skiff.

| Suit | Diver level | Cost | Safe / maximum metres | Gauge bar | Oxygen efficiency |
| --- | ---: | ---: | ---: | ---: | ---: |
| Skiff | 1 | Free | 11 / 15 | 1.5 | 1 |
| Breakwater | 3 | 300 | 32 / 40 | 4 | 1.12 |
| Hadal | 7 | 1500 | 120 / 150 | 15 | 1.35 |

## Balancing

The shallower of permitted depth and 10 metres per bar controls access. Match this limit to the next locked FishSchool zone's startsAt value in OceanTest. Keep safe depth below that limit. The motor measures from mean sea level to the player's root and reserves 1 cm at the boundary. This keeps wave motion out of the movement check. The oxygen HUD still measures submersion at the head. Hadal opens both Twilight slope and Midnight waters.

The initial price targets are about six to seven five-fish loads in the previous region. In OceanTest, sample ItemDefinition.Price at 100 evenly spaced length midpoints for each species at the zone's midpoint depth, weighted by population count. This yields 9.99 per catch in Sunlit shallows and 46.62 in Reef shelf. At those means, 300 takes about 30 catches and 1500 about 32 more. Levels 3 and 7 require 20 and 60 cumulative catches. Actual earnings depend on fish selection, depths, other purchases and trip duration. Revisit price and requiredLevel after timed playtests.

## Files and integration

- Inventory/SuitCatalog, FishingProfile and FishingHUD define the catalog, validate purchases at the upgrade crate, persist the ID and show the Suits tab.
- Player/BoatTestPlayer controls descent and corrects displacement. PlayerVitals, PlayerVitalsHUD, FirstPersonBodyVisuals and DiveAudio apply oxygen, warnings, camera movement, armor and DiveSounds/Strain.wav.
- Ocean/FishSchool, Player/DiveInteraction and Multiplayer/CoopSession.Encounters validate targets. CoopMessages and CoopSession with its Client and Server partials replicate equipment and check purchases on the host. Use matching builds with gameplay protocol 13 and Steam lobby protocol 15.
- Pressure.blend contains the three rigid attachment sets. build.py regenerates the Blender source, FBX meshes and color atlases from the base Brassfin model in Blender 4.5. Back up hand edits before regenerating. Mesh names end in a hyphen followed by the exact joint name. Assign the imported model, URP material and portrait in the catalog. The local camera omits the helmet.
