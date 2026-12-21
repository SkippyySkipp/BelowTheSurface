# Ocean biome kit

Open OceanTest in Unity 6000.7.0f1. In the Project window, select Assets/BelowTheSurface/Resources/Seafloor/Biomes.asset. Restart Play Mode after changing generation settings.

| Habitat | Depth | Equipment | Landmarks |
| --- | --- | --- | --- |
| Sunlit Reef | 0–15 m | Skiff | Sandstone arches, shell fans, reef plates, turquoise spires |
| Kelp Kingdom | 15–40 m | Breakwater | Tangled hull ribs, draped tunnels, kelp and sponge groves |
| Twilight Gardens | 40–80 m | Hadal to 150 m | Luminous hanging gardens, lantern jellies and crystal outcrops |

See [the abyss kit](../Abyss/README.md) for the five deeper habitats. The Ship Graveyard now starts at 80 m. Only surface-relative depth and equipment govern pressure and collection. Crossing a rating leaves the swimmer free to escape and immediately locks rewards.

## Authoring

- BiomeCatalog.cs owns the ordered definitions. Edit a band's maximum to move the following minimum. The last maximum of zero is open-ended. The transition value sets the blend distance on either side. For another band, append a level, adjust the preceding maximum, set a tier and assign its content. Keep transitions shorter than half of the narrower band.
- Each FishSchool.Zone contains species, population counts, size range, respawn and a pearl spawn with a relative depth, payout and cooldown. Use increasing startsAt values within a level. The first follows minDepth. Keep existing species IDs for saved journal entries. Set pearlValue to zero to disable the spawn. Shark eligibility and bite damage are per habitat.
- Each patch table uses weighted mesh choices, scale range, footprint radius in metres, draw distance, movement and light spill. The kit uses local +Y in Unity, a floor origin, and +X for the span of an arch. Large landmarks with a footprint over 2.6 m at runtime use two support checks. The near and far forms share vertex pigment, UVs and the Colony material. Additional meshes without a matching Outer child use their original mesh.
- OceanSettings sets seed, basin spacing, trench depth and extra rift depth. Host and peers should use identical catalog/settings and gameplay protocol 16, Steam lobby 18. The world snapshot already carries the seed. Fish and pearls are host-controlled and replicated. Existing profile saves keep the catch journal and suit ownership. Scenery regenerates from coordinates and seed. No per-tile save growth.

## Art source

Pelagic.blend contains 36 low meshes and 36 dense, hidden Sculpt_ objects. Unhide one at a time to inspect. The Blender 4.5 build script uses custom cross sections and procedural displacement sculpting, then projects from dense surfaces to the control meshes. The manually parameterized unwrap uses padded cells and separate end caps. Pigment.png stores enamel gradients, cavities, curvature and occlusion. Relief.png stores tangent-space detail in linear RGB. Both atlases are 4096 square. Outer.fbx holds the simplified distance meshes. Garden.shader uses instancing, current motion, caustics, surface accents and selective emission.

Run Blender in background with --factory-startup --python ArtSource/Biomes/build.py to regenerate source, FBXs and maps. Back up manual edits first. Keep model and object names stable so Unity retains bindings. Run sound.py with NumPy to regenerate the three seamless ambient loops.

## Runtime and limits

OceanRenderer and Seafloor maintain a 7 by 7 surface ring of 24 m tiles and three 5 by 5 deep rings, with up to three tile replacements per frame. Each local camera streams its own window. The host evaluates the same triangular height function for all observers without building remote scenery. GPU instancing batches visible patches, with simplified meshes beyond 14 m. Each tile reuses a small texture for contact shadows and emitted light. The height field provides floor collision. Decorative rocks, vaults and wrecks are nonblocking. Caves are open arch and tunnel assemblies over the floor. Horizontal and vertical streaming is bounded by Unity floating-point precision.

KelpForest and KelpHabitat share stalk eligibility. LanternJellies uses the habitat chance and world seed. UnderwaterEnvironment, StylizedOcean.shader, Plankton.shader and DiveAudio blend submerged conditions while keeping surface weather and the day cycle. FishingHUD, FishingProfile and CoopSession.Encounters handle equipment access, recommendations, rewards and hazards. The previous runtime seabed assets were removed. The original authoring tools remain under ArtSource/Seafloor for historical use.
