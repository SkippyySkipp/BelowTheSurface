# Regional ocean events

Edit `Assets/BelowTheSurface/Resources/Tides/Events.json` to add combinations of the existing effects. Give each entry a unique stable ID and use exact titles from Seafloor/Biomes.asset. Keep the same catalog on each peer. Crew members must use matching game versions because the Steam world packet now includes the active event.

The host checks a randomly chosen eligible diver every 22 seconds after 42 seconds of play. It draws a random starting index, then rolls each compatible entry once until one succeeds. Probability describes that roll, not the overall fraction of sessions. No system clock, online calendar or daily login is involved. One event owns the region at a time. Ordinary colossi finish their routes first. Gale conditions prevent new events from starting. There is a 52-second pause after an event, plus its own cooldown. Shared finds and cooldowns belong to that session. Earnings and discoveries use the normal save paths.

## Content settings

- `level` is the minimum diver level. `biomes` limits placement. `duration`, `cooldown`, `first`, `interval` and `rest` use game seconds. `radius` uses metres. Placement is relative to the chosen diver and the generated seabed.
- `fish` enables up to 24 additional catchable fish with normal measurement, XP and storage rules. `rare` sets the chance of the highest local variant. `glow` controls plant and fish fluorescence. A blooming school always includes one high variant.
- `flow` controls horizontal drift, particle streaks, swaying vegetation and the push on active swimmers. Do not use flow on grounded mineral deposits.
- `supplies` keeps the drift off swimmers. The host rolls once per opened crate. Half are empty and the other half split evenly between a basic med kit, 35% tank refill and the local cash payout. A full pouch or tank converts that reward to cash.
- `nodes` places up to 12 finds using `models` in sequence. Use mesh names from Relics.fbx. Nodes with zero coins are scenery. The server consumes a find before crediting the collector. The current payout is (coins + perBand × zero-based biome index) × reward. The multiplier also scales event fish prices and first-time colossal discovery rewards. No participation payment is granted.
- `giant` selects an eligible existing migration. The duration caps eligible routes and the encounter ends when its actual route ends. Existing rarity cooldowns, concealed approaches, observation requirements and one-time journal checks still apply.
- `notify` controls the arrival message and directional readout. `audio` names an existing DiveSounds clip. `tint` is a six-digit RGB colour. Plankton use a single GPU draw and the materials do not create point lights.

## Art and verification

Run Blender 4.5 in background mode with `--factory-startup --python-exit-code 1 -P ArtSource/Tides/relics.py`. The script exports five finds and their lighter `Far` variants at bed height before arranging the Blender scene for the contact sheet. Each uses one draw, with UVs in the shared Discoveries atlas (Pigment, Relief and Surface), vertex RGB for gradients and baked contact shading, and alpha for selective emission. TideVisual switches to the smaller meshes past 14 metres. Rebuild with the script to exclude the studio plane and layout transforms from Unity.

FleetCheck exercises the scheduler, biome and level gates, event exclusion, school counts, catch values, shared claims, expiration and cleanup. NetworkCheck verifies late joins, fragment reassembly and malformed packet rejection. Run these in an isolated Editor project. The tests do not contact Steam.
