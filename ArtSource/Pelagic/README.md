# Pelagic fish

The game builds 80 families with 25 variants apiece in two editions. The six original fish retain their item IDs and spawn tables. They use six shared meshes and prefabs in `Models/CoastalSchool` with the same animated Pelagic skin as the offshore families. The catalog uses stable IDs from `sea0000` through `sea1999`. Never reorder a published family or change the variant stride. Saved catches, cargo, journal records and co-op poses depend on the ordering.

## Art and spawning

- `PelagicCatalog.cs` defines the body ratios, traits, names and rarity ranks. Every group of five families maps to a depth zone. The exclamation mark enables the toothed jaw, approach behavior and startle response.
- `form.json` records nominal dimensions for a 45 cm catch. `PelagicBody.cs` builds one indexed mesh per live model, with reusable construction buffers. `Pelagic.shader` animates the fins, tail and jaw, patterns the skin, and lights the luminous organs.
- Set **Roaming Per Zone**, **Startle Strength** and **Startle Interval** on FishSchool. The host rolls variants on relocation or respawn. The catch price follows the biome's normal size, quality and depth curve.
- The dive journal lists newest finds first. Hold Shift while clicking a page arrow to skip ten pages. A close scare requires a visible horror fish within 2.9 m. The global cooldown defaults to 19 seconds. God mode suppresses it.
- Use the same game revision on hosts and guests. The world snapshots now carry species numbers and the private inventory uses a compact journal. The local profile still stores the original discovery fields.

## Regenerate the art

1. Run `python ArtSource/Pelagic/dread.py` with NumPy installed to synthesize the five mono calls in Resources/DiveSounds.
2. In a disposable project copy, put `PelagicPortraitBake.cs` directly in Assets, outside Editor folders. Start the project's Unity editor with `-batchmode -projectPath "<copy>" -executeMethod PelagicPortraitBake.Run -logFile "<log>"`. Use a graphics device. The bake enters Play Mode and exits on its own.
3. Confirm the log reports 2,000 unique fish, 875 horror fish and a peak below 3,600 triangles. Copy `Logs/PelagicPortraits.png` and `Logs/PelagicVoyages.png` to `Assets/BelowTheSurface/Resources`. Keep the importer settings and GUIDs. Each atlas uses 32 columns and 32 rows of 128 × 96 transparent cells indexed from the bottom left. The last 24 cells on each page stay clear.
4. Run [AnimalProof](../Haven/AnimalProof.cs) in an isolated QA copy. Inspect the two sides of the Pennant and Widow Ray. Each fluted row must join the previous row before either filament is added. Check that no unused vertices or short normals remain.

## Regenerate the six original fish

1. In a disposable project copy, put `ArtSource/Pelagic/OriginalFishBake.cs` directly in `Assets` so its partial classes compile alongside `PelagicBody`. Leave the existing CoastalSchool assets and metadata in place.
2. Run Unity with a graphics device and `-batchmode -projectPath "<copy>" -executeMethod BelowTheSurface.Ocean.OriginalFishBake.Run -logFile "<log>"`. The bake creates meshes and prefabs, enters Play Mode, renders transparent portraits and logs `COAST DONE`.
3. Check the six models and portraits, then copy the updated meshes and prefabs from `Assets/BelowTheSurface/Models/CoastalSchool` back. Copy the six matching PNGs from `Logs` to `Assets/BelowTheSurface/UI/Inv`. Preserve the existing metadata, prefab root IDs and item references.
