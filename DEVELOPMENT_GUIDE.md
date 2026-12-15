# Below The Surface Development Guide

This project keeps game-specific content under `Assets/BelowTheSurface/`. The test scene is `Assets/BelowTheSurface/Scenes/OceanTest.unity`. Use **Below The Surface → Build Ocean and Boats** after regenerating boat FBX files or when you intentionally want to rebuild the generated profiles, prefabs, and test scene.

## Modify the ocean

Open `Assets/BelowTheSurface/Settings/Ocean/CoastalShelf.asset` in the Inspector.

- **Wave Height/Frequency/Speed Multiplier** adjusts the entire region.
- Each **Wave** controls direction, amplitude, wavelength, speed, and steepness independently.
- **Shallow/Deep/Foam Color**, opacity, smoothness, reflection strength, foam distance, and crest settings control the surface.
- **Detail Normal Strength/Scale/Speed** controls inexpensive close-range ripples. Keep the strength subtle for the intended stylized look.
- The Underwater section controls fog colors, surface density, density added per metre, full-depth distance, and ambient light.

`OceanRenderer` builds one camera-following non-linear grid. Resolution, extent, geometry falloff, and follow snap are exposed on the Ocean object. Higher resolution improves nearby silhouettes but raises vertex cost. `WaterHeightSampler.Sample(position)` provides the synchronized CPU water height, normal, and vertical velocity used by boats and future swimming/vehicle systems.

The surface shader is `Assets/BelowTheSurface/Shaders/StylizedOcean.shader`. Keep expensive fragment work modest because the ocean can cover most of the screen.

## Edit and import boats from Blender

Boat dimensions use metres. The focused Research Vessel is approximately 18.5 m long and 5.4 m wide. Its editable source is:

`Assets/BelowTheSurface/Models/Boats/ResearchVessel.blend`

The generator is `Assets/BelowTheSurface/Blender/generate_boats.py`. To regenerate only the research vessel:

```powershell
& "C:\Program Files\Blender Foundation\Blender 4.3\blender.exe" --background --python "D:\BelowTheSurface\Assets\BelowTheSurface\Blender\generate_boats.py" -- --boat ResearchVessel
```

FBX exports use `-Z Forward`, `Y Up`, metres, applied modifiers, and no embedded textures. Save the `.blend`, export the matching `.fbx` beside it, let Unity import, then run the content builder menu command.

The Research Vessel room/deck objects use naming prefixes that the builder recognizes:

- `Walkable_`, `UpperDeck_`, `DivePlatform_Walkable`, or `Stair_`: receives a fitted deck collider and the high-friction deck material.
- `RoomWall_`: receives a fitted wall collider.

Keep doorways as actual gaps between wall objects. Avoid a single solid cabin cube if a room should be accessible. Inspect the generated prefab after import and confirm deck height, door clearance, stairs, player spawns, and buoyancy-point positions.

## Tune boat buoyancy

Select a Boat Profile in `Assets/BelowTheSurface/Settings/Ocean/`.

- **Mass** is kilograms.
- **Center Of Mass** should usually be below the waterline.
- **Buoyancy Multiplier 1** supports the configured mass at the target submersion.
- **Target Submersion** is the intended depth of each buoyancy point.
- **Vertical Damping** near 1 prevents bobbing without making waves feel disconnected.
- **Wave Normal Influence** and **Angular Stability** control rocking and self-righting.
- **Buoyancy Points** should form a broad rectangle around the hull and sit `Target Submersion` metres below the intended waterline.

The test boats lock horizontal movement and yaw so buoyancy can be evaluated without drift. Disable `Lock Horizontal Movement` on `BoatController` when driving is implemented.

## Create items and equipment

Boat prefabs contain typed `BoatAttachmentPoint` objects for engine, navigation, cargo, upgrades, and port/starboard equipment. New equipment should be a prefab with its functional component at the root. Snap it to an attachment transform rather than hard-coding a position on a particular boat.

For data-driven items, create a small `ScriptableObject` definition containing display name, icon, mass, stack size, prefab, and compatible attachment type. Keep inventory data separate from the scene prefab. Runtime equipment should communicate through focused interfaces such as power consumer, interactable, or boat upgrade rather than directly depending on the research-vessel hierarchy.

## Add animations

`SwimAnimationController` currently supplies simple first-person strokes and can also drive an optional Animator. For an imported character:

1. Import the rig and animation clips, using a Humanoid Avatar when appropriate.
2. Create an Animator Controller with a `Swimming` bool and `MoveSpeed` float, or change the parameter names in the Inspector.
3. Assign the Animator to `SwimAnimationController`.
4. Use a blend tree for idle swim and moving swim, then add dive/surface transitions as needed.

Movement code only sends state and speed; animation timing should stay inside the Animator or animation component.

## Modify player movement

Select the Player in `OceanTest`. `BoatTestPlayer` exposes walking speed, ground/air acceleration, gravity, jump height, coyote time, jump buffering, swimming speed, vertical speed, drag, water-entry thresholds, mouse sensitivity, and pitch limits.

Controls are:

- WASD: walk or swim.
- Space: jump or swim upward.
- Left Ctrl or C: swim downward.
- Escape: release cursor.
- Left click in the Game view: recapture cursor.

Moving-platform compensation is only active while walking. Swimming uses the same CharacterController but no boat parenting, which avoids inheriting unstable platform motion in water.

`PlayerVitals` independently exposes maximum oxygen, drain/recovery rates, grace time, current depth, and an `Oxygen Depleted` UnityEvent. Connect damage, blackout, or respawn behaviour to that event later without changing movement.

## Create a new ocean region

1. Duplicate `CoastalShelf.asset` and rename it for the region.
2. Adjust waves, colors, fog, and lighting values.
3. Assign the new asset to both `OceanRenderer` and `UnderwaterEnvironment` in the region scene.
4. If regions change at runtime, make one region manager responsible for swapping both references together so rendering, swimming, and buoyancy continue using the same settings.

Do not duplicate the ocean mesh or sampler per region. Stream region data and keep one active ocean renderer unless a specific transition design requires overlap.

## Future expansion

- Driving: remove prototype position/yaw constraints and feed `BoatController.SetDriveInput` from a helm component.
- Equipment/upgrades: consume typed attachment points and Boat Profile upgrade slots.
- Diving: connect oxygen depletion to health, add pressure effects, and add equipment modifiers to drain rate and safe depth.
- Animation: replace procedural arms with a full-body controller while preserving movement state APIs.
- Cooperative play: keep gameplay state authoritative and network movement, boat input, equipment, and spawn selection later. Networking is intentionally absent now.
- Saving: persist item IDs, upgrade levels, region IDs, and vessel state rather than scene-object references.

Before committing changes, open `OceanTest`, enter Play Mode, walk both decks and rooms, jump, step from the diving platform, swim above and below the surface, verify oxygen recovery, and check the Console and Profiler.
