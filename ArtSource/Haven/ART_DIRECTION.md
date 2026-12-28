# Below the Surface · Art direction in play

Use the room or the biome as the reference. Take a player-height screenshot before changing the asset. Save the world seed, camera position, direction, field of view, clock and quality setting. Repeat the shot with the same settings after the change. Keep captures out of the shipping Resources tree.

## Foldwater from the air and the lodge at eye level

In the [Foldwater flight](../../Design/OneMoreDive/Review/Foldwater.png), start at the opening between two lakes. The broken cliff line should lead into the landing, with a broad shoulder facing the weather and a quiet stretch of water below it. Inspect the ridge from a low pass as well. Keep exposed basalt faces broad, leave gaps between fans of columns and let rock fragments taper into the water. Check the feet of the grove, the foam line, the dark wet band and the transition to lichen. Compare [the mesh generator](caldera.py), [the editable Blender scene](Caldera.blend) and [the wet stone response](../../Assets/BelowTheSurface/Shaders/Petrel.hlsl).

For a repeatable export, work from a scratch copy of the art source and its relative dependencies. Run Blender 5.3 in background mode with factory startup and Python errors set to exit. Pass the copy of [harbor.py](harbor.py) with `-- --caldera`. Set `BTS_VAULT_OUT` to an empty staging directory first. The generator writes the FBXs there and saves Caldera.blend beside caldera.py. Check three UV layers and the Cove color attribute. Compare the ten outputs individually. This pass replaced only MarineCalderaRim.fbx in the game, with its original importer and GUID. Unity read 20,756 trim triangles and 6,396 solid triangles.

For the [locker](../../Assets/BelowTheSurface/Runtime/Multiplayer/CoopSession.Locker.cs), stand between the desk and the seating. A post should read as a separate timber behind the case. Open the doors and check the hinge edge against the post, the deck, nearby plants and the walking line. Test the Dock Lodge, Pavilion, Manor and Estate. The Pavilion post needs its own clearance. The small lodge keeps its single rear lagoon. The old side tanks stay out of the seating area.

Run the **All** suite to include the eight locker views, district cameras and moving Shipwright previews in the offline gallery. When the art, voyage and paint runs live in separate isolated copies, pass the last two roots with `--voyage` and `--paint`. An independent fish run can be selected with `--animals`. Files with equal dimensions and byte counts can have different pixels. The comparison uses the full files.

## Reproduce the reef, reserve and fish

| Piece | Editable inputs | Game files and checks |
|---|---|---|
| 67 near reef shapes | [growth.py](../Biomes/growth.py) loads `Biomes/Pelagic.blend`, `Shoals/Shoals.blend` and `Abyss/Below.blend` under ArtSource | Existing named FBXs in Resources/Seafloor, Shoals and Abyss. Keep their metadata. The three new `Midwater.fbx` libraries hold the matching intermediate forms. `Outer.fbx` still supplies the distance silhouettes. |
| Air reserve | [reserve.py](../Equipment/reserve.py) and the shared [tool atlas workflow](../Equipment/build.py) | `Models/FieldGear/AirReserve.fbx` and the 512 px `UI/Inv/OxygenTank.png`. Preserve the item GUID, grip and DiveTools material with DiveNormal. |
| Offshore and coastal fish | [Pelagic workflow](../Pelagic/README.md) and the runtime sculptor | Two journal atlases, six meshes in `Models/CoastalSchool` and their inventory icons. Never regenerate IDs. |
| Kestrel effects | [kestrel_foley.py](kestrel_foley.py) uses a fixed seed, NumPy and SciPy | Wind loop and tensioned wire in `Resources/DiveSounds`. Climbing uses the rung positions. Compare the cabin and submerged mix before changing gain. |

Game paths in the table start under `Assets/BelowTheSurface`. For each Blender script set **BTS_STAGE** to its own empty export folder. Run Blender 5.3 in background mode with factory startup, a nonzero Python error exit code and the script path. Compare the outputs before copying into the game. Growth preserves the original extents, UV islands, sway channel and pigments. Check the split lighting where leaves touch a branching stalk. A middle mesh has the same curved shape and baked occlusion. Look for a jump at the boundary from the garden to the old distant silhouette.

For the slip, the root of the layered rock continues below the local bed. Aim the book by the light, clear the fallen sail and leave the calf room to turn. Both chapel aisles must have a clear view to a reader at the end. The weight, cable, flanged supports and frame belong together. At the School wharf, keep all three souvenirs ahead of the timber counter. At Breaker quay, face the flywheel toward the visitor and keep its axle seated in the hatch.

## The seabed in the expansion viewer

[Cirrus](../../Assets/BelowTheSurface/Runtime/Multiplayer/CoopSession.Cirrus.cs) shapes a single bed beneath the migration, oceanarium, film and rail sets. Keep the swim lane low. Vary the scale at the edges and sample the sand height again at each stone. Leave room for the lens and the animal to pass. [Shear](../../Assets/BelowTheSurface/Runtime/Multiplayer/CoopSession.Shear.cs) uses the same surface for each film location. Check a wide shot from both sides of the dolly.

The mesh supplies geometric normals, tangents, local occlusion and a separate dark lamp channel. Finish 60 in [Petrel](../../Assets/BelowTheSurface/Shaders/Petrel.hlsl) adds ripples, grains and bands of shell grit. Keep this surface off the furniture sheet in [Saltglass](../../Assets/BelowTheSurface/Resources/Haven/Saltglass.shader). Check for strips of timber, a white horizon or a dark line crossing the sand as the camera moves between shadow cascades. Compare the [guest suit](../../Design/OneMoreDive/Review/GuestDouble.png) with the [train platform](../../Design/OneMoreDive/Review/PressureJunction.png). Light on the sand must leave the whale, guest and carriage windows readable.

## Offline model gallery

Run **Visuals** in the [isolated suite](Run-UnchartedChecks.ps1). From the checkout root, use the following with the results directory printed by the runner.

```powershell
python ArtSource/Haven/StudioGallery.py "$results/Captain" "$results/Visitor" "$results/Gallery"
```

Open `Gallery/index.html`. The two isolated views use a studio camera. Some sets are spread apart for legibility. World photos come from the play-mode routes, with additional lodge, ferry, case and ship shots when those routes have run. To enable comparisons specify **--prior** and **--fish** with the earlier Studio and Fauna folders. The importer inventory includes mesh parts and colliders. The animal gallery adds the generated fish, six coastal meshes, two levels for each cetacean and seven guardian relics. These views cannot establish every placement, weather transition, character animation or draw cost on another GPU.

## Inspect every Shipwright finish

Choose **Gameplay** or **All** and add **-AllFinishes** to the isolated runner. This adds about 430 MB of PNG sheets in the Captain project. Use Python 3.10 or later with NumPy and Pillow. Set `$results` to the directory printed by the runner.

```powershell
python ArtSource/Haven/FleetAtlas.py "$results/Captain/Library/Shipwright/AllHulls" "$results/Shipwright"
```

Open `Shipwright/index.html` locally. Pick a case, a motif and a seal. Use **Compare hulls** to pin the current boat, then switch between small and large hulls. The address remembers the selected boat and finish. The page only reads the exported sheets. Keep the entire Shipwright folder together when sharing it. The extra copy takes another 430 MB.

Each native 768 × 384 preview is sampled to 384 × 192. The 100 tiles on a sheet represent one boat and case. The script checks sequence, coverage, edge clearance, identical images, changes in the silhouette and unexpected magenta. The CSV gives the bounds for each boat. Small visual differences can still pass these tests. Look for misplaced emblems, stretching around the bow, discontinuities near seams and reflections that obscure the hull while moving.

## In Saltglass

Look first at the harbor desk, couch and woven compass rug in the starter lodge. Use the desk's honey-colored edges and the darker timber of the beams to separate a door from its frame. Repeat the upholstery's teal in small recessed panels. Reserve the brightest gold for a handle, latch or compass point the diver should notice. A dry indoor fitting needs much less verdigris than an object raised from the wreck. Check the grain direction on each board, brass response from a grazing view, rolled edges, bevel width and light in the joints.

Find a structural reason for each piece of furniture to stand where it does. Check the sill, nearest post, baseboard and floor. A locker should rest against a backing, leave clearance to turn at the desk, and open without trapping the player. Repeat after installing lagoon filtration and after moving into a larger home. Inspect the floor shadow, the open cabinet and the view back toward the front door.

## At sea

For a new landmark, swim toward it from outside the interaction distance. Check its skyline against the closest native ridge. View it from above, along both flanks, inside the mouth and from the far exit. A rectangular foundation, a bright unbroken seam, a hovering boulder, evenly spaced clones and a flat ring of scatter are reasons to revise the geometry or placement.

Use the sampled seabed under the whole footprint. Let sediment gather at the foot of the wall and in protected pockets. Keep the current-facing side more exposed. Echo the silhouette and bedding direction of the surrounding rock at several scales. Match local sediment and mineral color. Break repetition with a few uneven shelves, small stones and habitat-appropriate growth. Keep open approaches clear. Confirm the same geometry in a new seed, a restored save and a guest view. Test both physical clearance and the camera sightline to each clue.

Keep the inner approach to the Petrel open. Use the lamp on the left as the focal point, with irregular groupings of young kelp below mature blades. The cross section carries a raised rib through the changing curl. The leaf shader uses the original sweep coordinates for the finer veins. Rebuild **Tidevault.blend** with **--vault**. Set both output paths described below. The spring should sit out in open sediment with space for the recovery ring. Recheck negative tile corners, fresh surveys and saved locations when changing these sites.

### Amber spring and nearby rocks

Keep the central vent under the active plume. The other throats should have dark interiors. Let the outer shelf fracture along the bed. A plant needs a visible attachment, a dark foot and room for the small gill fans. Aim for groups at different heights with open sand between them. Avoid a ring of equally spaced luminous tips. Rebuild **Soundings.blend** with **--soundings** using the two output variables below. The linked texture paths are relative to the source directory.

On the blocked shelf test seed, inspect the boulders at (-21.09, -7.43, 38.92) from (-17.65, -6.33, 35.42) at 52 degrees vertical FOV. From the spring, also look from each quarter turn at an elevation of 3.2 m and a distance of 6.5 m. A clear route should remain between the spring and nearby arches. The [biome source notes](../Biomes/README.md) explain the near-rock exports for all eight habitats.

## The window bays and the light on the pier

Keep the two long window bays in the Dock Lodge clear. The coral cabinet beside the desk is a separate detail. The rear lagoon carries the extra swimmers after the filtration upgrade. Leave room to walk around the settee and look over the water from both sides. Use the same lens from behind the seat to inspect both walls.

Use **saltglass_lamp.py** for warm lanterns. The foot touches the timber. The six stays meet the rolled rims, the lifting eye meets the hanger and the glass widens toward the cap. The work pier keeps the coiled rope around each post. Rebuild the post with **harbor.py -- --lamps** in Blender with both **BTS_VAULT_OUT** and **BTS_HAVEN_SOURCE** set to the review folder. Compare the single edited model and the preserved Harbor source before promoting them. Preserve separate running lights and readable puzzle signals.

**Tidefin/build.py** maps the wick to a reserved strip of the glass mesh, with pane height along U and the eight faces along V. The turned glass and the shader use the same profile as the lodge. Run **ArtSource/Fleet/deck_lamps.py -- DeckLamps.json** in Blender after exporting the hulls. It reads the actual pane centres in the editable models, checks all three distances, and converts to hull space. Review that table before copying it into **Resources/Fleet**. Test with the deck switch in both states. A full set of glows uses a single draw per active rig.

Swim underneath the landing before accepting the lodge. At local (4.3, −5.4, −19.7), aim toward (1.4, −5.28, −12.3) with 66 degrees of vertical field of view. Follow the piles to the ground. Their splices should meet the old timber, and the nearest stone should carry the same weathering as the seabed. Use the lamp review folders with **harbor.py -- --skirt**. The editable rock in Harbor.blend has been aligned to the shipped collider. Compare all 1,648 triangles before replacing the FBX. The outer ledges are a separate visible mesh. Keep the original solid intact.

The trial pier uses timber and iron from the fleet sheet. Piles meet the existing posts in veranda.py and residences.py, with narrow sleeves at the join. Changing the post spacing in Blender also requires checking **PierFootings.cs**. Inspect each landing from the water and below. If a rail upright sits beside a deck upright, one ferrule should cover both. Under the bridge, use the diver's view to check the rock supports under the tower, broken keel and low islets. The reef under the stern follows the ship's heading. Its highest spurs catch the keel and its stepped flanks widen below the broken ribs. Use **shoal.py -- review-folder** in Blender for the editable KeelReef source and FBX. Coordinates run from zero at the keel to below −1 at the toe. The game samples the depth under the crest and eight shoulder points. The same stone, scaled to the individual footprints, carries the tower key and low outcrops. These supports add no invisible collision.

Use **harbor.py -- --key** with the same staging directory for the lighthouse island. Compare all TideKey vertices above −0.37 m to keep the upper ledge, ferns and tower seat unchanged. Below that plane the basalt narrows around the reef. In each competitive channel check the full rotated footprint of the underwater model against the hull lane and bridge. Apply any scale correction below the waterline so that the deck, mast, islet crown and actual shore seed are preserved.

At the stern, check separately that the housing stays still and the two shafts turn opposite ways. **Fleet/propeller.py** wraps independent grain coordinates around the pitched blades, shaft, duct and struts. Follow the pitch across the return seam. Check at full speed for shimmer and inspect the hubs in the shadow below the hull.

Use **harbor.py -- --morrow** for the three cracked cameras. Recheck the strap against its seat and the lens against the body on the cart and by the safe. Use **-printNegatives** only on an isolated housing test copy. The images are staged in the game with an authored diver pose. The journal never reads a player's personal photo album.

## Light and motion

Match the scene first without changing exposure. Turn from light to shade and inspect the darkest face. Test midday, sunset, night, storm, lamp on and off, clear water, depth fog and a close grazing angle. Highlights should follow real lights. Glow belongs to a visible source, such as a wick, a powered lens or a living organ. Verify the relief normals at the distance where the player handles the object. Inspect the transition at each model detail change.

Reject a pass when the silhouette, placement, shading or motion still draws attention for the wrong reason. A successful import, a high triangle count or a passing screenshot script cannot decide that. Correct the cause and recapture the same view.

## Rebuilding the reviewed models

Use Blender 5.3 in background mode with `harbor.py`. Use **--collectors**, **--wardrobe**, **--draft**, **--leadline**, **--optical-scale** or **--supper**. The original **--optics** command still exports the laboratory scope and vials. Choose a separate output folder for each review. Set **BTS_VAULT_OUT** for FBX staging and **BTS_HAVEN_SOURCE** for copies of these six Blender files. Their linked images use paths relative to ArtSource/Haven. Check the links from there before accepting a new source file.

Each connected part uses one wood grain offset. Blender can enumerate edges in a different order when thread counts change. The [grain map](SurfaceGrain.json) retains the chosen offset for the reviewed pieces while [surface_grain.py](surface_grain.py) uses the lowest vertex to identify a component. Bake a replacement table only after reviewing a deliberate change to the sample layout in all six Marine sources. The five collection hulls use the fleet material and are arranged in individual collections in CollectorFleet.blend.

## Repeatable views

In a disposable project prepared by [Run-UnchartedChecks.ps1](Run-UnchartedChecks.ps1), use HousingCheck.Run with **-diveStudy -settleEditor -vault -harborStudy** for room views. The **-prior** flag names a comparison set. Use **-inlayStudy** in place of **-harborStudy** for the fleet and **-blockedShelf** for the gameplay route and underwater sites. Keep the matching receipt between the gameplay run and its restore. [PETREL.md](PETREL.md) maps model names to editable sources.
