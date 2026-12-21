# Pressure progression

Open Assets/BelowTheSurface/Resources/Pressure/Suits.asset in the Inspector. Keep the starter first, keep save IDs stable and append tiers in order. The saved IDs encode progression slots and may differ from the displayed suit names. The profile stores the highest owned suit and equips it automatically. Unknown or missing keys fall back to Skiff.

| Suit | Diver level | Cost | Safe / maximum metres | Gauge bar | Oxygen efficiency |
| --- | ---: | ---: | ---: | ---: | ---: |
| Skiff | 1 | Free | 11 / 15 | 1.5 | 1 |
| Sovereign | 3 | 300 | 32 / 40 | 4 | 1.12 |
| Eclipse | 7 | 1500 | 120 / 150 | 15 | 1.35 |
| Oracle | 14 | 10500 | 210 / 230 | 23 | 2.2 |
| Furnace | 24 | 17000 | 310 / 330 | 33 | 2.8 |
| Prism | 33 | 32000 | 430 / 450 | 45 | 3.6 |
| Hadal | 43 | 51000 | closed circuit from 450 / unlimited | self-balancing | 4.2 |
| Breakwater | 53 | 84000 | closed circuit from 450 / unlimited | self-balancing | 5 |

## Balancing

For finite suits, the shallower of permitted depth and 10 metres per bar controls access. A biome requiring a higher tier can reduce the effective limit further. Align each suit with the next boundary in Resources/Seafloor/Biomes.asset. Keep safe depth below that limit. Pressure uses the player's root relative to mean sea level. Swimming beyond the rating immediately locks catches, pickups and pearl rewards. Visor cracks grow over 20 seconds with a soft red tint confined to the corners. The first 5 seconds (crackSeconds) are damage-free. Damage then ramps from half to 1.5 times the average rate over 15 seconds (lethalSeconds). Ascending back within the rating clears the cracks and stops pressure damage without healing lost health. Both timings are editable on the catalog. The oxygen HUD still measures submersion at the head. Eclipse opens both Twilight Gardens and Ship Graveyard. Hadal and Breakwater have no depth ceiling. At unlimited depth, ValidUpgrade accepts a higher oxygen efficiency with an equal or earlier closed-circuit threshold. Breakwater costs about 100 normal Dark Lands catches at $847.19, or ten levels of catches. Existing tier 7 owners retain access to all depths.

See [the abyss kit](../Abyss/README.md) for current earnings, hull gates and purchase pacing. Diver levels use ten cumulative catches per level.

## Files and integration

- Inventory/SuitCatalog, FishingProfile and FishingHUD define the catalog, validate purchases at the upgrade crate, persist the ID and show the Suits tab.
- Player/BoatTestPlayer slows descent. Inventory/FishingProfile tracks exposure and applies damage through PlayerHealth. Player/VisorFracture draws the cracks. PlayerVitals, PlayerVitalsHUD, FirstPersonBodyVisuals and DiveAudio apply oxygen, warnings, camera movement, armor and DiveSounds/Strain.wav.
- Ocean/FishSchool, Player/DiveInteraction and Multiplayer/CoopSession.Encounters validate targets. CoopMessages and CoopSession with its Client and Server partials replicate equipment and check purchases on the host. Use matching builds with gameplay protocol 16 and Steam lobby protocol 18.
- Pressure.blend links the eight editable suits from this directory in ascending order. Each contains 14 game meshes, packed maps and a hidden high-resolution sculpt. Keep the files together and preserve joint pivots. Mesh names end in a hyphen followed by the Brassfin joint name. All entries use `replacesBody`. The local helmet casts shadows and other players see the complete suit.

## Visual progression

| Tier | Suit | Details | Game triangles |
| --- | --- | --- | ---: |
| 1 | Skiff | Original brass helmet, canvas, wrist dial | 22,118 |
| 2 | Sovereign | Amber lamp, navy canvas, blue reservoirs | 24,940 |
| 3 | Eclipse | Sea-glass visor, short pennant, gold kneecaps | 27,512 |
| 4 | Oracle | Cyan studs, diamond greaves, wave embroidery | 30,532 |
| 5 | Furnace | Violet mantle, hanging chains, twin tanks | 31,100 |
| 6 | Prism | Amethyst crown, pointed shoulders, triple tanks | 34,838 |
| 7 | Hadal | Violet wings, gold pendant, split tails | 36,198 |
| 8 | Breakwater | Crimson forked fins, triple tanks, trident | 36,466 |

Each suit uses one URP Lit material across all joints. The 2048 px maps are base color, Normal (tangent-space), Surface (linear, red metallic, green occlusion, alpha smoothness) and Light (sRGB emission). Open the catalog finish material to adjust HDR Emission. The seven upgrades start at 12 per channel. Prism, Furnace, Oracle and Eclipse retain their existing materials in Resources/Abyss. The others live in Resources/Pressure.

UnderwaterEnvironment applies a 1.5 bloom threshold to strong underwater highlights on medium and high graphics. This includes other bright HDR scenery. Low graphics keeps the emissive maps without the extra bloom pass. Surface color adjustments remain above water.

## Diver motion and grips

The eight suits share joint pivots. Keep the names and origins of the harness, hood, sleeves, forearms, gloves, thighs, shins and boots when exporting replacements. Leave **Read/Write Enabled** on the suit FBX imports. Each player bends a private copy of the glove mesh, using the knuckle positions from Skiff. A new glove shape needs a check against the palm and finger pivots in `FirstPersonBodyVisuals.Hands.cs`.

`FirstPersonBodyVisuals.Motion.cs` blends the motor's velocity, fall speed, swim state and boarding phase. The motor still controls the capsule. The animated glove follows the rendered windlass knob each frame. If the crank changes, update the local grip in `CoopSession` where the windlass is bound. Keep the hand sockets aligned with the net shaft and first aid handle when replacing those models.

In OceanTest, compare standing, walking with Shift, full speed, jumping and swimming. Use E underwater with the net, F with a selected first aid kit after taking damage, and hold Space beside a gunwale to climb. Hold E through both directions of anchor travel. With a second player clipped to the safety rope in the water, check the alternating pull at the rescue station. Watch the same actions from another player's view, including using the last kit and changing suits while holding a tool.

## Rebuilding the models

Use Blender 5.3 and Python with NumPy, SciPy and Pillow. From the project root, stage a new build away from Assets. The default generates tiers 2–8. Add `--tiers 3 5` to select a subset, or `--tiers 1` for Skiff alone.

```powershell
$output = Join-Path $env:TEMP ("Suits-" + [guid]::NewGuid())
python ArtSource/Pressure/build.py --blender "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --output $output
```

skiff.py creates the fitted base, unrolls the UV charts and adds the chosen regalia.py components. Cycles bakes assembled occlusion and projects displaced sculpt details onto separated game pieces. skiff_finish.py paints the surfaces and packs the masks. regalia_paint.py adds the wave patterns, reservoir gradients and colored light masks. The final Blender pass packs textures, exports the FBX and renders the portrait and inspection views.

Review each numbered folder before copying. Back up hand edits, then copy only the named suit .blend to ArtSource/Pressure and its matching FBX, four texture maps and Icon.png to Assets/BelowTheSurface/Resources/Pressure. Preserve .meta files and materials. Keep the intermediate sculpt, layout, arrays and inspection renders outside Assets. Check the local arms, co-op helmet, gear purchases and loaded save in OceanTest.
