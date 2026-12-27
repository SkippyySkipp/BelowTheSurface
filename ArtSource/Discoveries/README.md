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

## Mermaid courts and reef gathering

The first variation of Tidecourt and Temple of the Ebb can host a 41.8 m wide, three-storey fortress. The level foundation follows the curtain walls and round corner towers. Sand blends into the natural slope by 35.5 m. Large scenery keeps a 27.5 m clearance from the centre. Placement requires at least 31 m of water and checks the perimeter slope. Shallower or rougher sites and the second variation retain a smaller original ruin. The host tracks living guards for the session. A diver’s claim, herb receipts, active chart and potion charges are personal and use the existing world profile. All peers need matching game versions.

- Wear a suit rated for the castle’s depth and habitat. Aim at each of the five shell altars outside the walls and press E within 3 m. The fifth Siren Pearl opens all four gates for that diver. Pearl receipts persist per diver and castle. Previously surveyed castles stay open.
- Defeat two sentries per level with a knife or spear. Enter the gate court, swim up through the side shafts to the middle galleries, then use the front or rear shaft to enter the flooded upper vault. Press E near the chest beneath the dome. The first eligible court supplies a chart when a reachable site is found. Later courts use a 42% roll. One chart can be held at a time.
- Open the Journal with J and choose Map. The gold route is a bearing, not a collision-free path. The chest sits 35.5–55.5 m from the court on level ground. It pays three times the local catch value and two of each herb. The first five mapped chests grant permanent personal treasures in order. Further chests still grant currency and herbs.
- Gather glowing plants with E near landmarks. In boat storage, choose Brew. Two air leaves make Second wind, which restores 32% of tank capacity at or below 30% oxygen. Two shade buds make Ink veil, which breaks one blacktip rush. Each dose activates automatically.
- Choose Craft in boat storage. Two air leaves and two shade buds make a Shadethorn knife (+6 slash damage). Once you have any knife, four air leaves and three shade buds make an Airleaf spear (+6 m range, +10 thrown damage). Crafting supplies the first rank or improves the existing weapon in its current slot. Sharpening, launch and recall ranks remain intact. A finished recipe cannot be paid for twice.
- The Treasures tab lists automatic bonuses. Pearl whetstone adds 10% weapon damage, Harvest ring gives one extra herb per gathered plant, Tide shard raises spear launch speed by 20%, Veil scale reduces predator detection range by 15%, and Diver’s bell increases Second wind to 50% air. Old saves get credit for previously opened mapped chests.
- Valuable catches attract blacktips in eligible water. Use kelp, natural arches and roofed ruins. Moving fast, using suction or leaving a light on risks discovery. After First Dive, exceptional fish from 18 m down require two net strikes within three seconds unless already stunned. Vacuum power requirements still apply.

### Nacre art

Run `python ArtSource/Discoveries/patina.py --court` then `blender --background --factory-startup --python-exit-code 2 --python ArtSource/Discoveries/nacre.py` in a disposable copy. The script uses the existing discovery mesh tools. It writes a packed Nacre.blend, checks geometry and stages models, front and back renders, icons and four 2048 px texture sheets outside Assets. Review both angles before copying approved herbs, chest, icons and map PNGs to Resources/Nacre. The old Court FBX in this staging directory is superseded by Palace. Preserve the existing Unity metadata and shared Patina material. Surface stores metal, occlusion, roughness and smoothness in RGBA. Relief is the tangent normal map. The bakes are generated from procedural relief fields.

### Palace art and testing

Run `python ArtSource/Discoveries/patina.py --palace` then `blender --background --factory-startup --python-exit-code 2 --python ArtSource/Discoveries/palace.py`. Review Courtfront, Courtback, Courthall and Courtshaft in the Palace staging folder. Palace.blend includes the packed material. Import the approved Court.fbx over Resources/Nacre/Court.fbx keeping its GUID. Copy the three colour, relief and surface sheets with a Palace prefix. The Palace material uses the shared Nacre/Light emission mask. Siren Pearls use the Siren Lustre shader. The solid mesh provides collision, the crown preserves tower and dome detail at range, and the trim mesh adds nearby coral gardens, seaweed and carvings.

Run "blender --background --factory-startup --python-exit-code 2 --python ArtSource/Discoveries/siren.py" after the palace texture bake. Import CourtReef, TideGate, SirenShell and SirenPearl from the Palace staging folder into Resources/Nacre. The court pools these meshes and places each altar on the sampled seabed.

Steam protocol 61 requires matching castle movement rules. The host synchronizes all six health values and the active attack. Only the collecting diver receives the pearl receipt. Crafted weapon finishes use two spare bits of the existing tool byte. Recipes and inventory changes are validated by the host. Patrol movement follows the shared ocean clock. All crew members need the update.

FleetCheck.Run exercises the castle, claims, maps, shelter and brewing in Play Mode and stages DescentCourt.png and DescentVault.png under Logs. FleetCheck.RunCrews captures the Journal chart and tests crew behavior. CourtInWater.png and TreasuryInWater.png are staged Unity camera captures with one guard posed for each shot.
