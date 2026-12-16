# Ocean and Boat Test Guide

## Open the test scene

1. Open `Assets/BelowTheSurface/Scenes/OceanTest.unity`.
2. Enter Play Mode.
3. Click the Game view to capture the mouse.

Controls: **WASD** moves, **Mouse** looks, **Space** jumps, and **Esc** releases the cursor.

The player begins on the aft working deck of the Research & Diving Boat. Walk through the lower rooms, use the internal stairs and upper deck, and step from the stern diving platform to test swimming. **Space** swims upward; **Left Ctrl** or **C** swims downward. Health, oxygen, and depth appear at the top right. Press **I** for inventory, **1–8** to select, and **F** to use an oxygen tank or first-aid kit. Wait through several wave cycles and verify the character remains grounded while the boat rocks. Horizontal position and yaw are intentionally locked in this prototype; buoyancy still controls vertical motion, pitch, and roll.

## Useful assets

- Ocean region: `Settings/Ocean/CoastalShelf.asset`
- Ocean material: `Materials/Ocean/StylizedOcean.mat`
- Boat prefabs: `Prefabs/Boats/`
- Editable Blender sources and FBX exports: `Models/Boats/`
- Blender regeneration script: `Blender/generate_boats.py`

Edit the Coastal Shelf asset while the scene is running to tune wave height, frequency, speed, water colors, opacity, foam, reflection strength, or underwater fog. `WaterHeightSampler.Sample(worldPosition)` returns synchronized CPU-side height, normal, and vertical velocity for later swimming and vehicle physics.

## Regenerate content

With Blender 4.3 or newer available on the command line, run:

```powershell
& "C:\Program Files\Blender Foundation\Blender 4.3\blender.exe" --background --python "D:\BelowTheSurface\Assets\BelowTheSurface\Blender\generate_boats.py"
```

Then allow Unity to reimport and choose **Below The Surface → Build Ocean and Boats**. The builder is idempotent and recreates materials, profiles, prefabs, and the OceanTest scene without touching the existing SampleScene or main-menu work.

## Performance target

The ocean uses one 129×129 non-linear grid (about 33k triangles), four vertex waves, one transparent forward pass, and no per-frame mesh rebuild. It follows the camera in snapped increments, concentrating geometry nearby while extending beyond the 1800 m camera range. Boat colliders are compound boxes rather than mesh colliders. This is intended as the GTX 1650 / 1080p baseline; confirm the final frame budget with Unity's Profiler on the target machine once gameplay art and post-processing are present.
