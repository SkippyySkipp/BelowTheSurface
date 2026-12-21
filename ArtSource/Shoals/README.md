# Seabed brushwork and ground cover

The 22 small models in Shoals.blend fill spaces between the primary formations. Each has a hidden dense Sculpt_ counterpart. The Unity meshes and maps live under Assets/BelowTheSurface/Resources/Shoals.

## Art direction

Tidefin and Crownfin use dark cuts, raised warm lips, scuffed paint and long brush strokes. Garden.shader borrows those marks for rock strata, shell inclusions and streaks in the sand. The streaks run along leaves and stay attached when they sway. For the actual timbers on the wrecks and barrels, Colony.mat references Tidefin_Color directly. Its first two rows are oak and cedar. Keep those rows or update the trim coordinates in Garden.shader.

The three linear Brushwork channels carry cuts with bright lips, broad washes and small shell fragments. Terrain samples them at two scales in world space for continuity between tiles. Pigment is sRGB color with occlusion and edge wear. Relief is linear tangent-space RGB read directly in the shader.

## Tuning

Edit groundDensity and groundCover per region in Resources/Seafloor/Biomes.asset. Restart Play Mode after changing a table. Weights control relative frequency, radius reserves space and sways enables current motion. Keep the ground cover small. The generator picks loose drifts from an independent seeded stream and preserves the primary colonies. Ground cover is decorative and uses no colliders, pickup behavior or network messages.

The existing graphics dropdown controls local scenery generation and visibility. Low builds the seabed first, adds larger colonies within 27 m of each tile, and fills in ground cover within 19 m. It reveals individual models from their planted bases at 55% of their authored distance, capped at 22 m. They reach full size after crossing the outer 16% of that range. Medium uses each patch's authored distance and prepares ground cover within 38 m. High prepares all detail layers across the streamed window and draws scenery up to 72 m, with natural fog and distant meshes. Low and High also adjust kelp, wisps and decorative jellyfish. The setting has no effect on terrain collision, catches, hazards or progression.

Seafloor.cs prioritizes nearby tiles when the camera moves or settings change. A decrease in quality immediately limits rendering and lets existing tiles recycle normally. An increase adds missing detail over successive frames while keeping already generated terrain visible. The existing ring buffers, per-frame tile budget, contact maps and instanced draw path are shared with the main habitats. The lower-detail meshes in Outer.fbx use the source name with a _Far suffix.

## Rebuild

Back up hand edits. In Blender 4.5 background mode run build.py with factory startup to regenerate the source, FBXs, and the two 2048 Cycles bakes. Run brush.py the same way for the seamless 1024 mask. Preserve the Unity metadata, filenames and mesh names when rebuilding. Use repeat wrapping, trilinear filtering, and linear import for Brushwork and Relief.
