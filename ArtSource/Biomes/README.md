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
- Each expedition gets a persistent seed. Deleting and recreating a slot generates a new one. The host and peers need the same catalogs and protocol. The world snapshot already carries the seed. Fish and pearls are host-controlled and replicated. Existing profile saves keep the catch journal and suit ownership. Scenery regenerates from coordinates and seed. No per-tile save growth.

## Art source

Pelagic.blend contains 36 low meshes and 36 dense, hidden Sculpt_ objects. Unhide one at a time to inspect. The Blender 4.5 build script uses custom cross sections and procedural displacement sculpting, then projects from dense surfaces to the control meshes. The manually parameterized unwrap uses padded cells and separate end caps. Pigment.png stores enamel gradients, cavities, curvature and occlusion. Relief.png stores tangent-space detail in linear RGB. Both atlases are 4096 square. Outer.fbx holds the simplified distance meshes. Garden.shader uses instancing, current motion, caustics, surface accents and selective emission.

Run Blender in background with --factory-startup --python ArtSource/Biomes/build.py to regenerate source, FBXs and maps. Back up manual edits first. Keep model and object names stable so Unity retains bindings. Run sound.py with NumPy to regenerate the three seamless ambient loops.

## Close rock surfaces

After regenerating the source libraries, run the near export with Blender 5.3. The editable control meshes are in **Pelagic.blend** and **../Abyss/Below.blend**. Run this in PowerShell from the repository root with Blender available on the path.

~~~powershell
$env:BTS_STONE_OUT=Join-Path $env:TEMP ("BTS-Stone-"+[Guid]::NewGuid())
blender --background --factory-startup --python-exit-code 1 --python ArtSource/Biomes/stone.py
~~~

Check the 12 files in Seafloor and the five in Abyss against the matching FBXs in Assets/BelowTheSurface/Resources. Retain the original file names and .meta files. The tool keeps the far library, painted UVs, attached arch plants and model bounds. It rounds the rock shells, cuts mineral seams and bakes exposed surfaces and crevices. The boulder groups also have slivers of shale below the sand and small encrusting cups seated on the actual surface. Both are part of the same mesh.

In the second UV channel, X is 2 for stone, 3 for chips and 4 for cups. Y controls exposure. The original vertex colors and tangent-space relief remain on the stone. The extra pieces use their own pigment, UVs and shader relief. The unmarked arch plants keep their normal material response. See **ArtSource/Haven/FoundryCheck.cs** for the Unity import check and **Design/OneMoreDive/VALIDATION.md** for the camera study.

## Runtime and limits

OceanRenderer and Seafloor maintain one 7 by 7 grid of 24 m tiles, with up to three tile replacements per frame. Each local camera streams its own window. The host evaluates the same triangular height function for all observers without building remote scenery. GPU instancing batches visible patches, with simplified meshes beyond 14 m. Each tile reuses a small texture for contact shadows and emitted light. The height field provides floor collision. Decorative rocks, vaults and wrecks are nonblocking. Caves are open arch and tunnel assemblies over the floor. Horizontal and vertical streaming is bounded by Unity floating-point precision.

KelpForest and KelpHabitat share stalk eligibility. LanternJellies uses the habitat chance and world seed. UnderwaterEnvironment, StylizedOcean.shader, Plankton.shader and DiveAudio blend submerged conditions while keeping surface weather and the day cycle. FishingHUD, FishingProfile and CoopSession.Encounters handle equipment access, recommendations, rewards and hazards. The previous runtime seabed assets were removed. The original authoring tools remain under ArtSource/Seafloor for historical use.
