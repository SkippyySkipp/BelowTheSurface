# Open water

Open `OpenWater.blend` to inspect the humpback and bottlenose dolphin at game scale. The Gape shape key previews jaw travel. The swimming, turning, breathing and breach cycles run in Unity. `Humpback.png` and `Bottlenose.png` are Blender studies. `Surface.png` and `Pod.png` are captures from the Unity ocean test scene at selected times.

## Regenerating the assets

Run from the project root with Python, NumPy, OpenCV and Blender 5.2. These commands replace the generated assets, including the Blender scene. Save any manual edits separately first.

```powershell
python ArtSource/Cetaceans/skin.py
blender -b --factory-startup -t 8 -P ArtSource/Cetaceans/sculpt.py
```

The sculpt script samples anatomical profiles and builds the jaw, mouth lining, eyes, blowholes, flippers and flukes. The skin script bakes a procedural height field to tangent normals and local cavity occlusion. The finish map stores scars in red, roughness in green and occlusion in blue. Only the skin color uses sRGB. The body UV runs from nose to tail and wraps around the belly. Each fin has a dedicated strip, with separate surfaces for the flippers and flukes. The second UV carries jaw and flipper weights.

Unity loads near and distant versions of both meshes from `Resources/Cetaceans`. Each file starts with two little-endian 32-bit counts for vertices and indices, then ten floats per vertex for position, normal, UV and weights, followed by triangle indices. The runtime recalculates tangents once per mesh. Beyond five body lengths, the renderer selects a lighter mesh sampled from the same sculpt profiles. Both versions use the same textures and animation shader.

## Reviewing motion

Watch a boat over water deeper than 25 m outside winter. Humpbacks alternate between close and distant passes. Look for two breaths per pass. Swim within 38 m of your boat in the upper 14 m to see a pod approach during its social phase. On approach and departure, watch for two dolphins breaching abreast with slightly different timing and heights. Look for a solo jump on one pass and a delayed follower on the other. The rest of the pod stays underwater. The voyage clock seeds each boat separately. The animals are cosmetic and do not consume catch or predator slots.

## Observation references

- [NOAA Fisheries, humpback whale](https://www.fisheries.noaa.gov/species/humpback-whale)
- [Stellwagen Bank, whale surface behaviors](https://stellwagen.noaa.gov/visit/whalewatching/whale-behaviors.html)
- [NOAA Fisheries, common bottlenose dolphin](https://www.fisheries.noaa.gov/species/common-bottlenose-dolphin)
