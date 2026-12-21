# Seafloor

Open OceanTest and enter Play Mode. The initial shelf is about 13 m below sea level at the origin. Follow the slope toward negative X to reach deep water. With seed 7619, sample bottom locations in world X/Z meters are (26, -16), (-2, -64), (98, -72) and (-114, 20).

## Authoring

- Edit CoastalShelf.asset through OceanSettings.cs to tune the seed, basin spacing, trench depth, density, sediment gradient and garden mix. Restart Play Mode after tuning. Garden entries follow the order and depth thresholds in FishSchool on Ocean populations. A five-meter transition on each side mixes adjacent bands.
- Garden.blend contains Strata, Rose, Flute and Beacon with close (0) and distant (1) geometry. The shared Glaze.png atlas stores growth bands and highlights in RGB and emission in alpha. Garden.shader animates the colonies, caustics and deep-water light. Colony.mat enables instancing.
- Running Blender 4.5 with `--background --factory-startup --python ArtSource/Seafloor/build.py` regenerates the source scene, atlas and FBX files under Assets/BelowTheSurface/Resources/Seafloor. Preserve manual Blender edits before regenerating.

## Runtime

OceanRenderer installs Seafloor.cs in OceanTest. A 7 by 7 pool of 24 m tiles rebuilds up to four tiles per frame in distance order. World coordinates determine all vertex positions. BoatTestPlayer samples the same triangle surface for swimming and rescue. Decorative colonies do not block swimmers. FishSchool, LanternJellies, KelpForest and CoopSession.Encounters use the floor to constrain spawning or movement.

CoopMessages, CoopSession.Server and CoopSession.Client carry the host seed in world snapshots. Use the same terrain settings and game version on all peers. The layout regenerates from the configured seed on load. No per-tile data needs saving. The horizontal world streams continuously within Unity's floating-point precision limits. Depth is finite and varies by basin.
