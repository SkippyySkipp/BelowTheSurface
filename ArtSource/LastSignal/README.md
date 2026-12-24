# The Meridian expedition

Open Meridian.blend in Blender 4.5. Father is visible by default. Toggle the other parent objects in the Outliner to isolate individual props. Use Material Preview for packed textures. The original diver and album hand are archived source models. The film uses the player’s level 1 Skiff instead. The captain has matching sleeves in Blender. Unity mirrors the exported sleeve before binding the two arms. The performance lives in the Unity stage. The Blender file contains the source models and materials.

## Authoring

Run from the project root. The Blender export regenerates the blend and the Unity mesh file from Python, so save manual edits in a separate copy.

- python ArtSource/LastSignal/surfaces.py "<path to the original story docx>" generates Script.json and the 1024 px surface pairs. Requires NumPy, Pillow, SciPy and Windows Georgia Bold.
- python ArtSource/LastSignal/surfaces.py --textures-only regenerates the surface pairs without changing the screenplay.
- python ArtSource/LastSignal/score.py generates Return.wav.
- blender -b --factory-startup --python-exit-code 1 -P ArtSource/LastSignal/sets.py builds the sets, portrait and diver and packs the Blender materials. The binary stores each named mesh as a UTF-8 group|paint line, little-endian vertex and index counts, interleaved xyz/normal/uv floats and 32-bit indices.
- blender -b --factory-startup --python-exit-code 1 -P ArtSource/LastSignal/departure.py stows the two oars in an isolated copy of the production Tidefin. Keep Departure.fbx.meta for the gameplay atlas, lantern and water seal bindings. If the production mesh changes, review the oar island checks in the exporter.
- Unity loads Assets/BelowTheSurface/Resources/LastSignal. Detail textures must import with sRGB off. RG encode tangent perturbation, B is relief occlusion and A is roughness. These maps are generated from procedural relief, not high-to-low geometry bakes. Signal.shader handles material response, moving caustics and ray wing motion. SignalDrift.shader handles suspended particles and local halos.

## Playback

CoopSession.Cinema.cs checks the Story host on an anchored deck. The suffix .mission.signal stores pending and completed IDs and storyComplete in the slot and ExpeditionArchive. Upgrading or returning aboard provides another opportunity. An interrupted scene stays pending. Space, gamepad south or touch held for 1.25 s skips. Esc or Start pauses. The audio level follows Effects.

| ID | Suit | Seconds |
|---|---:|---:|
| intro | 1 | 150 |
| signal | 4 | 90 |
| wreckage | 8 | 120 |
| beyond_science | 12 | 105 |
| truth | 16 | 120 |
| finale | 20 | 195 |

MeridianStage.cs loads only the batches used by the current chapter. A temporary 1080p camera on layer 30 renders an isolated set. MeridianStage.Coast.cs samples the Coastal Shelf wave settings and shares OceanRenderer's grid and shader bindings. Harbor.asset supplies the ocean material, settings and expedition hull. Changes in the film do not move the playable boat or change weather. The wake, engine, rudder angle and hand positions are calculated from film time.

MeridianStage.Actors.cs poses the captain and builds the player character with the same PreviewRig used for equipment previews. It selects tier 1 from the live suit catalog even in later chapters, including the glove and forearm in the album shot. Swim strokes and kicks use the player’s joint hierarchy. The wheel and reunion shots solve arm reach from the targets each frame. The player's equipped suit, upgrades and shared materials stay unchanged. MeridianStage.Shots.cs controls the edit, prop movements, lighting cues and camera. Dialogue is subtitled and mouth movements are timed to the scene. There is no recorded dialogue or phoneme track. The rope lesson is viewed from the child's perspective. The film is local to the Story host. It does not change guest playback or reward rules.

MeridianOverlay.cs lays out the title, subtitles and hints within the visible image and device safe area. Move the mouse or use a key or stick to bring the controls back. The First Dive guide shares the outlined lettering and amber trim through VoyageOverlay.cs.

The contact sheet shows raw Unity frames from all six chapters. Departure.mp4 is a silent selection of camera takes before the UI, transitions and sound mix.

## Remaining QA

Play through a fresh Story and an existing upgraded save, test skip and pause on all devices, interrupt by moving the boat, verify pending state after a reload and confirm that the finale never duplicates rewards. Check HUD stacking, controller focus and performance on target PCs.
