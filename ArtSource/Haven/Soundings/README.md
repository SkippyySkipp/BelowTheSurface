# Soundings art sources

The Unity build uses meshes imported from `.soundings` files. The editable Blender scenes live here, outside Unity's asset database. Pull Git LFS content before opening the scenes. The working versions for this pass were Blender 5.2.2 LTS and Unity 6000.7.0f1.

## Edit and publish

Open the corresponding scene, edit the mesh, and save it. Keep its origin relative to the dive site or shoreline. Units are metres. Use Solid shading with vertex colors to inspect the painted panels. Unity adds the water, weather, wet surfaces, contact shading and local lighting.

Run from the repository root. This example publishes the saved shipwreck scene.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $blender --background --factory-startup --python-exit-code 1 --python ArtSource/Haven/publish_soundings.py -- --export 3
```

**Keep `--export` for edited scenes.** Omitting it rebuilds the selected Blender sources from the Python scripts and overwrites those scenes before publishing. With no numbers the command processes every scene. Space-separated IDs select a subset.

| ID | Scene |
| --- | --- |
| 0–2 | FirstLight, SunWindow, GreenPassage |
| 3–5 | BrokenHold, TwinPeaks, JellyDrift |
| 6–8 | SulfurChimneys, FallenRing, LastSignal |
| 9 | KestrelChannel |
| 10–12 | Hemlock, Spruce, Juniper |
| 13–15 | Schist, Gneiss, Granite |
| 16–20 | Marram, Eelgrass, SeaAster, Shingle, ReefRoots |
| 21–22 | Cascade, KeeperPoint |
| 23–28 | Divide0 through Divide5 |
| 29–32 | WestWood, GullArch, LanternArch, HighFalls |
| 33–35 | Seracs, IceWall, TarnPass |
| 36–47 | Skerry0 through Skerry11 |
| 48–51 | IceSaddle, DrownedBell, EmberWell, LastWatch |
| 52–56 | Folded0, Folded1, Folded3, Folded4, Folded5 |
| 57–59 | Crown1, Crown2, Crown3 |

The five Folded scenes form the green island ranges. The three Crown scenes form Northwind. The suffix is the chart model number minus eight. The menu still uses the original Divide scenes. Publish the summit first, then rebuild its affected shore groups with `passages.py` so the beach contact bake uses the new surface. Group 0 is Mariana, 1 Northwind, 2 Bell Deep, 4 Southreach and 5 Home Waters. Run `check_passages.py` in Blender to verify the assignment and exported meshes.

The publisher reads evaluated mesh objects visible to the renderer. Preserve each object's `surface` property and its point attributes `Pigment` and `Relief`. The `seat` property sets the local grounding sample at First Light. The `horizon` property selects the mountain material. Hard edges retain split normals. The exporter computes grain coordinates and bakes short-range occlusion into vertex alpha.

The separate `soundings_relief.py` script rebuilds both the Cycles node scene `Estuary.blend` and its seamless, non-color texture. Red carries broad surface variation, green measures distance to a fracture, and blue holds fine grain. Keep both files together when updating the bake.

## Review in Unity

Publish the edited scene and its corresponding file under `Assets/BelowTheSurface/Resources/Haven/Soundings` together. Keep existing Unity GUIDs. Check critical silhouettes near the surface and from the helm. If moving an opening, revise the associated clearance in `Soundings.Slide` or `RigChannel`. The 128 waterline samples on each skerry follow `OffshoreBank.Radius`.

The following checks run with the Haven fixtures in an isolated graphics-enabled Unity copy with disposable player data.

- `-executeMethod HousingCheck.Run -settleEditor -diveStudy -quayRoute -soundings` captures the home, chart, dives and mine. It checks the shoreline, suit limits, chart tracking, optics and swim clearances.
- `-executeMethod HazeCrewCheck.Profiles -quit -hazeFolder ShoreProof` captures the eight headlands and twelve navigable banks on a common lighting rig.
- `-executeMethod HousingCheck.Run -settleEditor -diveStudy -vault -terrainStudy` checks the procedural routes and terrain clearances.
