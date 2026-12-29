# Below the Surface fleet

Open [Gallery.html](Gallery.html) locally for Unity captures, the in-game shop portraits, and a closer look at the electrical and rescue equipment. The original Tidefin prefab carries all 18 hulls. A purchase refits its three renderers, deck colliders and existing equipment on the same rigidbody. Enter Play Mode to see a purchased hull.

## Shipwright finishes

Use **K → Shipwright → Paint shop** at the pier or aboard a moored boat. [Keelmarks](../../Design/OneMoreDive/KEELMARKS.md) describes the ten cases, the preview controls, the local save and the inactive Steam adapter.

Run `python ArtSource/Fleet/inlays.py` from the project root with NumPy and OpenCV to rebuild the 100 tileable 1024 × 512 plates. The four linear channels carry two paint masks and two signed tangent components. Retain mipmaps, alpha and the importer settings. [FleetInlay.hlsl](../../Assets/BelowTheSurface/Shaders/FleetInlay.hlsl) combines each plate with ten paint and metal palettes. The projection uses hull coordinates so a single finish can move from a skiff to a tall ship. The relief and grain of the original hull remain visible.

The five collection hulls have their own editable [CollectorFleet.blend](../Haven/CollectorFleet.blend) and [generator](../Haven/collector.py). Use Blender 5.3 with `blender -b --factory-startup --python-exit-code 1 --python ArtSource/Haven/harbor.py -- --collectors`. Preserve existing FBX metadata and review the bows, rail joints, stern and waterline at the pier. Use the Shipwright test in [validation](../../Design/OneMoreDive/VALIDATION.md) to compare the 18 progression vessels and five collection vessels.

## Rebuild Tidefin and Crownfin

Run Blender 5.2 from the project root. The script loads the base models from the Tidefin and Crownfin generators, adds scrollwork, trim and lights, bakes ambient occlusion into the mesh colors, then exports three levels of detail, a water mask and a portrait per boat.

```powershell
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/build.py
```

Append `-- 1` for Tidefin or `-- 2` for Crownfin. Keep the Unity metadata for the existing material and texture bindings. Both hulls use the Marine Lacquer shader and their own relief atlases.

## Steering gear and expanded skiffs

Run from the repository root in Blender 5.3. Keep the existing .meta files so Unity retains the atlas bindings and mesh references.

```powershell
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/tooling.py
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/helm.py
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/build.py -- 1 --model-only
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/build.py -- --expanded
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/refit.py
```

- [HelmRig.blend](HelmRig.blend) lays out the independent moving parts. The FBX stores each part at its mechanical pivot. Pilot has turned timber spokes, Sounding has pressed steel webs and Comet has paired curved vanes. Three LODs share the existing FleetLacquer material, wood colour and tangent relief. [tooling.py](tooling.py) bakes an additional linear sheet with metalness in red, roughness in green and two tangent normal components in blue and alpha. [finish.py](finish.py) bakes contact occlusion into the Cove corner colours.
- [TidefinExpanded.blend](TidefinExpanded.blend) and [CrownfinExpanded.blend](CrownfinExpanded.blend) preserve the original centre canopy, re-loft the shell, add nineteen floorboards and move the crates outside the awning braces. The hold, saves and propulsion stay on one vessel. At three crew members the hull switches to the wider stations. Returning to two restores the original stations.
- [refit.py](refit.py) exports the existing sixteen source scenes while excluding their legacy dynamo groups from all three LODs. This preserves the historical source scenes. New builds through [flotilla.py](flotilla.py) omit that group automatically.
- [BoatPrefab.Helm.cs](../../Assets/BelowTheSurface/Runtime/Boats/BoatPrefab.Helm.cs) fits the parts, rowlocks, grip targets and collision stations. Keep the wheel to port of the main walkway. The grip lengths are 0.715 and 1.361 prefab units. Blade paths and both gloves share a single stroke phase.
- The port fairlead follows the curve in AnchorRope.cs. Position the capstan bearing at the original drum pivot and keep its crank side open. Both skiffs need the curved knees on the rail. Larger ships have worktables under the bearings.
- In the isolated `UnchartedIsolatedQA` graphics project, copy [Tests/HelmArtCheck.cs](Tests/HelmArtCheck.cs) into Assets and launch Unity with `-batchmode -force-d3d11 -diveStudy -executeMethod HelmArtCheck.Run`. It enters Play Mode and exits automatically. Review the HelmArt folder for each helm, diver pose and switch. The log records the maximum distance from each glove to the moving grip during a stroke.
- Add `-helmLoops` for one first-person motion cycle on Tidefin, Minnow and Solstice. Each sequence has 36 frames at 30 frames per second. The two modes use distinct output files.

## Rebuild tiers 3–18

The Blender exporter and Unity read [Flotilla.json](../../Assets/BelowTheSurface/Resources/Fleet/Flotilla.json). Keep entries in progression order. A saveId overrides the shop index for existing saves and Blender design selection. Starveil and Redshift precede Iceblink, the first large hull at tier 13.

Run a single build from the project root with Blender 5.2. Replace 6 with the required tier. The second command is for inspection only.

```powershell
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/flotilla.py -- 6
blender -b --factory-startup --python-exit-code 1 --python ArtSource/Fleet/flotilla.py -- 6 --quick --inspect
```

A full build replaces the named editable Blender file here and its FBX and shop PNG in Resources/Fleet. Keep the matching Unity .meta files. They bind both submeshes to FleetLacquer and FleetGlass. The vessels share Tidefin’s color and normal atlases. The exporter checks mesh faces, UV data and material counts, then writes three levels of detail. The quick command leaves game files intact and writes trial, deck and instrument renders under Library/Fleet. The shared winches in the studio collection are for preview only. The game supplies working equipment at runtime.

## Layout and lighting

- Blender uses −Y for the bow and +X for port. Unity uses +Z for the bow and −X for port. Beam in the catalog is the half-width. Dimensions are in prefab units, each 1.3 m at the scene scale.
- The walking plane is 0.06 and the calm waterline is −0.26, for about 42 cm of freeboard. The two openings span 2.18 m each. Keep the stair treads, deck edges, ocean cutout and landing points aligned when editing the hull. The player taps E once to board.
- Keep the anchor drum forward on the port rail and the rescue drum aft on starboard. The game measures the original pivots because OceanTest overrides the starter winch positions. Hold E at the port drum for either anchor stroke.
- Tidefin and Crownfin use the bow switch. Minnow and up have separate amber deck and cyan flood controls beneath the weather receiver. BoatLighting mounts the Blender switch housings, pivots each rocker around its spindle and lights each lens from the replicated circuit state.
- Each upgrade from Minnow onward adds 10 cargo slots per diver. The crew pays $18,000 for Minnow, then $6,000 more for each successive tier. Windward and Undertow ownership flags migrate to tiers 3 and 4. Earlier saves with only a retired prototype number retain Crownfin. Use matching host and guest builds.

## Vacuum dock

On each boat the hose clips to the illuminated socket beside Storage. Buy the fish vacuum from Upgrades under Dive gear, aim at the socket and press E to take it or return it. The pressure dial and sight tube are decorative. The outlined sign and interaction prompt show the available action.

VacuumDock builds one mesh around the existing pipe at the player’s hose outlet. Its paint, trim and illuminated rings follow the current vessel. Keep the fitting aligned with the hose anchor when editing the deck. The two [gallery close-ups](Gallery.html#details) show Iceblink and Solstice.

## Iceblink · Tier 13

The main hull measures 23.66 m by 7.75 m in OceanTest, excluding trim, steps and crane overhang. The height of the original mesh and the elevation of the swim steps are unchanged. The optional sideDeck and aftDeck distances in the catalog define the wheelhouse footprint in the exporter and the walkable space around it in Unity. They are in local units. Keep the crane pedestals and stern guard aligned with BuildDeck when changing these offsets. The two hatch covers are decorative, with continuous walking surfaces.

The [Iceblink comparison](Gallery.html#iceblink) uses the same camera relative to each hull. IceblinkOriginal.png is a reference from the previous mesh. The remaining views come from the current test run.

## Larger ships · Tiers 14–18

[Compare all five with Iceblink](Gallery.html#expedition) in Same scale view. The camera is fixed relative to each ship. Length and width describe the main hull in OceanTest, excluding steps, spars, wings and other overhangs. Each new deck retains the 42 cm boarding height.

| Tier | Ship | Hull | Distinguishing features |
|---|---|---|---|
| 14 | Brasswake | 26.5 × 8.7 m | Paddle wheels and twin funnels |
| 15 | Koiwind | 29.8 × 9.5 m | Battened sails and a lantern gallery |
| 16 | Manta | 32.9 × 10.2 m | Swept foils and twin outboard jets |
| 17 | Hadal | 36.1 × 11.4 m | Crimson dorsal blades and a split ring |
| 18 | Solstice | 40.0 × 12.4 m | Violet sails and an armillary sphere |

[greatships.py](greatships.py) builds the superstructures and external fittings. The catalog's style field selects the design and finish. Keep the ring center and radius in the alien models aligned with the _Reactor property in BoatPrefab.Fleet.cs. The ornamental machinery, wings and cores are visual features. The winch, wheel and breaker panel use the shared gameplay rig.

## Unity regression test

Use a disposable project copy with Assets, Packages and ProjectSettings. Copy [FleetCheck.cs](Tests/FleetCheck.cs) to the copy’s Assets folder. The test runs OceanTest, temporarily changes gameplay state and exits the editor. Run the following in the disposable copy with Unity 6000.7.0f1 and graphics enabled.

```powershell
Unity.exe -batchmode -projectPath "$PWD" -executeMethod FleetCheck.Run -logFile "$PWD/FleetCheck.log"
```

The result is the FLEET DONE line in the log. The test writes the captured views to Logs. The [recorded results](Tests/PlayMode.txt) include the clearance in metres between the simulated surface and the center of each boarding opening, sampled on both sides. The test covers the shop, save restoration, model and material references, walking, spawns, both boarding openings, interaction reach, simulated winch input and lighting. It also runs timed gale climbs on Iceblink, Redshift and the five new ships. It checks both routes around each walkable cabin. Two separate clients and player-build performance require separate testing.
