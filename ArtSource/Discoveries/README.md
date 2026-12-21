# Below the Surface · Discoveries

## Play

In OceanTest, explore the seabed and approach a glowing survey chest. Look at it from within 3 m and press **E**. The suit must cover the site and chest, with a clear line of sight. Press **J** and select **Discoveries** to see the journal. Uncharted entries show biome and depth clues. Charted entries show the number of visits to distinct sites, the latest depth and the latest find.

The default seed 7619 has a fishing boat near world X −14, Z 15 at 9 m and a ruined gateway near X 9, Z −15 at 9 m. Other seeds may differ.

## Extend the catalog

Edit `Assets/BelowTheSurface/Resources/Discoveries/Atlas.asset` in the Inspector. The game loads the catalog automatically. Add an entry with a unique permanent ID, title, exact biome titles, minimum depth in metres, relative weight, spacing, footprint radius, prefab variations, local chest offsets, loot, first survey bonus, journal text and sprite. Keep the surrounding floor inside the 9.5 m radius budget. Use Y up, one unit per metre and a seabed pivot at the origin. Test every variation with the same offsets. Each offset is an alternate access point to one shared claim.

- Use a static collider that follows the walkable hull, rock or wall sections. Keep swimming passages clear. A direct child renderer ending in `Trim` can carry optional nonblocking details.
- A positive density enables placements. Higher relative weight increases selection among eligible entries. Changing the order, weights or terrain can move existing sites. Keep the catalog identical across peers.
- Site identity combines world seed, grid X, shelf, grid Z and entry ID. A profile can survey each instance once. Save keys belong to the existing expedition/profile namespace. The host pays each diver separately, including guests. The journal stores per-type counts and latest finds. The saved receipt ledger grows by one key per surveyed site.
- Loot auto-sells in local catch units. The defaults give a 24% chance of a log worth zero, 61% for a common artifact worth 0.81 catches and 15% for a rare artifact worth 1.85 catches. The first survey of each type adds 0.45 catches. These are tunable starting values.

## Runtime integration

- `Ocean/DiscoveryCatalog.cs` defines the Inspector data. `Ocean/Seafloor.Discoveries.cs` caches seeded candidates on the existing 24 m grid. Neighbor priority resolves spacing independently of exploration order. Slope, shelf edges and overhead clearance constrain placement.
- `Ocean/OceanRenderer.cs`, `Ocean/Seafloor.cs` and `Ocean/KelpHabitat.cs` share the map, blend terrain to foundations, add contact shadows and reserve footprints against existing props.
- `Multiplayer/CoopSession.Discoveries.cs` pools and streams sites. Low, medium and high show structures within 31, 45 and 62 m. Trim renders within 20, 33 and 62 m respectively. The host also loads collision within 26 m of remote divers.
- `CoopSession.cs`, its Encounters, Client and Server partials, `CoopMessages.cs` and `SteamDiveLobby.cs` connect the dive action, validation, inventory snapshots and returning guest receipts. Update both sides together.
- `Inventory/FishingProfile.cs` and `Inventory/FishingHUD.cs` handle saves, sales, hints and both journal tabs.

## Source art and regeneration

`Soundings.blend` holds the editable 25-model kit with packed pigment. Each structure has solid and decorative geometry. `build.py` constructs the shaped meshes, damaged edges, relief and UVs. `patina.py` generates 16 shared relief tiles at twice the output resolution and bakes normal, curvature shading, occlusion, painted color, metal and emissive detail into four 2048 px sheets. The surface bake uses procedural height fields. Meshes and textures share a URP Lit material.

The imported FBXs, prefabs, maps, material, chart thumbnails and catalog are already present. Regeneration overwrites authored content. Run in a disposable copy and preserve any edits and Unity metadata before replacing assets.

1. Run `python ArtSource/Discoveries/patina.py` with NumPy, SciPy and Pillow.
2. Run `blender --background --factory-startup --python-exit-code 2 --python ArtSource/Discoveries/build.py` using Blender 5.3. This also rebuilds the editable scene and FBXs.
3. Import into Unity 6000.7.0f1. For a fresh prefab and catalog build only, copy `DiscoveryAuthor.cs` into the disposable project's Assets folder. Run Unity with `-batchmode -projectPath <copy> -executeMethod DiscoveryAuthor.Run -quit`. Reapply Inspector tuning and check all references before transferring assets.

## Repeatable checks

In an isolated project copy place `ReefProbe.cs` directly under Assets so it compiles with the runtime code. Run Unity with `-batchmode -projectPath <copy> -executeMethod ReefProbe.Run -logFile <log>` using a graphics device. The probe enters Play Mode, uses a temporary profile, then exits itself. Look for `POI failures 0`. Screenshots go under Logs.

The probe checks the default catalog, placement on 16 shelves, collision routes, prompts, duplicate claims, save/load, serialized journal and guest receipts, seed changes, graphics ranges and generation at 1,450 m. It uses a controlled camera and simulated diver inputs. Live multiplayer, a packaged player and frame times on target hardware need separate testing.
