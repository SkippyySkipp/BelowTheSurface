# Below the Surface · Art direction in play

Use the room or the biome as the reference. Take a player-height screenshot before changing the asset. Save the world seed, camera position, direction, field of view, clock and quality setting. Repeat the shot with the same settings after the change. Keep captures out of the shipping Resources tree.

## In Saltglass

Look first at the harbor desk, couch and woven compass rug in the starter lodge. Use the desk's honey-colored edges and the darker timber of the beams to separate a door from its frame. Repeat the upholstery's teal in small recessed panels. Reserve the brightest gold for a handle, latch or compass point the diver should notice. A dry indoor fitting needs much less verdigris than an object raised from the wreck. Check the grain direction on each board, brass response from a grazing view, rolled edges, bevel width and light in the joints.

Find a structural reason for each piece of furniture to stand where it does. Check the sill, nearest post, baseboard and floor. A locker should rest against a backing, leave clearance to turn at the desk, and open without trapping the player. Repeat after installing the west tank and after moving into a larger home. Inspect the floor shadow, the open cabinet and the view back toward the front door.

## At sea

For a new landmark, swim toward it from outside the interaction distance. Check its skyline against the closest native ridge. View it from above, along both flanks, inside the mouth and from the far exit. A rectangular foundation, a bright unbroken seam, a hovering boulder, evenly spaced clones and a flat ring of scatter are reasons to revise the geometry or placement.

Use the sampled seabed under the whole footprint. Let sediment gather at the foot of the wall and in protected pockets. Keep the current-facing side more exposed. Echo the silhouette and bedding direction of the surrounding rock at several scales. Match local sediment and mineral color. Break repetition with a few uneven shelves, small stones and habitat-appropriate growth. Keep open approaches clear. Confirm the same geometry in a new seed, a restored save and a guest view. Test both physical clearance and the camera sightline to each clue.

Keep the inner approach to the Petrel open. Use the lamp on the left as the focal point, with irregular groupings of young kelp below mature blades. The cross section carries a raised rib through the changing curl. The leaf shader uses the original sweep coordinates for the finer veins. Rebuild **Tidevault.blend** with **--vault**. Set both output paths described below. The spring should sit out in open sediment with space for the recovery ring. Recheck negative tile corners, fresh surveys and saved locations when changing these sites.

### Amber spring and nearby rocks

Keep the central vent under the active plume. The other throats should have dark interiors. Let the outer shelf fracture along the bed. A plant needs a visible attachment, a dark foot and room for the small gill fans. Aim for groups at different heights with open sand between them. Avoid a ring of equally spaced luminous tips. Rebuild **Soundings.blend** with **--soundings** using the two output variables below. The linked texture paths are relative to the source directory.

On the blocked shelf test seed, inspect the boulders at (-21.09, -7.43, 38.92) from (-17.65, -6.33, 35.42) at 52 degrees vertical FOV. From the spring, also look from each quarter turn at an elevation of 3.2 m and a distance of 6.5 m. A clear route should remain between the spring and nearby arches. The [biome source notes](../Biomes/README.md) explain the near-rock exports for all eight habitats.

## Light and motion

Match the scene first without changing exposure. Turn from light to shade and inspect the darkest face. Test midday, sunset, night, storm, lamp on and off, clear water, depth fog and a close grazing angle. Highlights should follow real lights. Glow belongs to a visible source, such as a wick, a powered lens or a living organ. Verify the relief normals at the distance where the player handles the object. Inspect the transition at each model detail change.

Reject a pass when the silhouette, placement, shading or motion still draws attention for the wrong reason. A successful import, a high triangle count or a passing screenshot script cannot decide that. Correct the cause and recapture the same view.

## Rebuilding the reviewed models

Use Blender 5.3 in background mode with `harbor.py`. Use **--collectors**, **--wardrobe**, **--draft**, **--leadline**, **--optical-scale** or **--supper**. The original **--optics** command still exports the laboratory scope and vials. Choose a separate output folder for each review. Set **BTS_VAULT_OUT** for FBX staging and **BTS_HAVEN_SOURCE** for copies of these six Blender files. Their linked images use paths relative to ArtSource/Haven. Check the links from there before accepting a new source file.

Each connected part uses one wood grain offset. Blender can enumerate edges in a different order when thread counts change. The [grain map](SurfaceGrain.json) retains the chosen offset for the reviewed pieces while [surface_grain.py](surface_grain.py) uses the lowest vertex to identify a component. Bake a replacement table only after reviewing a deliberate change to the sample layout in all six Marine sources. The five collection hulls use the fleet material and are arranged in individual collections in CollectorFleet.blend.

## Repeatable views

In a disposable project prepared by [Run-UnchartedChecks.ps1](Run-UnchartedChecks.ps1), use HousingCheck.Run with **-diveStudy -settleEditor -vault -harborStudy** for room views. The **-prior** flag names a comparison set. Use **-inlayStudy** in place of **-harborStudy** for the fleet and **-blockedShelf** for the gameplay route and underwater sites. Keep the matching receipt between the gameplay run and its restore. [PETREL.md](PETREL.md) maps model names to editable sources.
