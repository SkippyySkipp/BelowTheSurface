# Storms and field gear

Buy personal tools and supplies at **Upgrades → Field kit**. The first page stocks the two-slot medical pouch. The second page sells permanent equipment. An older look in **Suits** keeps your best suit's depth and air stats. The rotation preview shows the selected look.

| Input | Action |
|---|---|
| H | Use the smallest kit that covers the injury, or the strongest available kit |
| K / V | Draw or stow knife / spear |
| Left click | Strike underwater |
| Right click | Throw the equipped spear |
| V near a lodged spear | Retrieve it within 2.8 m, unless automatic recall already started |
| Tap E | Escape a grab |
| Space | Swim up to break a Rattlejaw latch |
| E with net | Aim at the creature to free a teammate |
| Settings → Tutorial | Reduce siren spin |

Weather weights are on OceanRenderer. The host chooses one front per cycle. The default 300 seconds of calm and 90 seconds of weather include gradual entry and exit. Only fish caught during the active middle of a storm earn the 75% premium. A surviving direct strike can add 35% once to a fish already in the backpack. Sale prices round up to whole currency.

| Weather | Relative weight | Fish outline | Hazards |
|---|---:|---|---|
| Green Gale | 42 | Green | Moderate waves |
| Arctic Surge | 26 | Cyan | Reduced visibility |
| Thunderstorm | 17 | Yellow | Heavy rain and lightning |
| Crimson Tempest | 10 | Red | Lightning, violent waves, shorter hunt intervals |
| Abyssal Eclipse | 5 | Violet | Lightning, darkness, more siren activity |

## Integration notes

- Steam lobby protocol 42 requires matching game versions. LAN uses 40 and dedicated sessions use 33. Peer identities come from authenticated Steam channels. Legacy Steam host progress migrates on the first host login in each world generation.
- The host owns the current hunt, equipment, weather, drops, pressure and health. Impersonation only changes a local nameplate. The encounter scheduler postpones due encounters during other hunts, in solid terrain, on deck or when a diver is unavailable. Four or more divers use the twelve-storm deadline. Repeated entries in one storm count once.
- The existing Rattlejaw used a movement reduction. Its latch now allows at least 84% mobility, an upward escape and two taps to escape. The separate ascent hunter still rewards stopping or dodging sideways.
- Combat and encounter tuning is on the runtime CoopSession component. Adjust serialized defaults in the partial scripts for persistent changes. Personal field gear prices are in FishingProfile.Field.cs. See [pacing estimates](STORM_PACING.md).
- To regenerate the original siren artwork, run `python ArtSource/Abyss/siren_surface.py`, then run Blender 4.5 in background mode with `-P ArtSource/Abyss/siren.py`. The high-density sculpt and game meshes use the same UV relief source. Surface gradients and local occlusion are baked analytically. The Unity shader reads the relief texture as linear data. `python ArtSource/Abyss/squall.py` regenerates the field icons and audio.

## Steam packet checks

NetworkCheck uses synthetic snapshots with fixed populations, independent of live relay conditions. Values are bytes per complete public snapshot before transport overhead.

| Divers | Fish | Habitat | Before | After |
|---:|---:|---|---:|---:|
| 2 | 45 | No | 1,496 | 1,448 |
| 4 | 90 | No | 2,717 | 2,619 |
| 4 | 90 | Yes | 2,789 | 2,691 |
| 4 | 380 | Yes | 7,429 | 7,331 |
| 6 | 150 | Yes | 4,139 | 3,991 |

Ranks use bytes, movement booleans share one byte, and the encoder reuses its staging buffer. Active spears add 24 bytes each, Mimic identity adds 4 and a recent lightning strike adds 20 for a short loss-tolerant window. Clients play each strike once. LAN and dedicated JSON snapshots still include the extra fields. Existing steering prediction, adaptive playback, boat interpolation, voice and F4 counters remain in place.

For a live check, verify six distinct Steam accounts on one cooperative boat and on six competitive boats, simultaneous shop purchases, reconnect during recall, cabin safety, shared rope release, and private Mimic names. Compare F4 measurements at the same population and graphics settings. Synthetic packet results cannot establish live latency, visual comfort or frame time.
