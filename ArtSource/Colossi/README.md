# Giants of BelowTheSurface

## Finding a migration

Open OceanTest on a fresh test profile and open J → Giants. Try the reef at 6–7 m, the Ship Graveyard around 131 m and Crystal Abyss near 168 m with suitable protection. Stay in open water and listen for a low call, a glassy rising chord or the distant rumble of a much larger animal. Turn around slowly. Each course begins out of sight or well beyond the approach range. Available space above the floor and below overhead shelves matters.

| Animal | Depth and habitat | Distance for credit | First observation |
| --- | --- | ---: | ---: |
| Ancient Reef Turtle | 3–35 m in Sunlit Reef or Kelp Kingdom | 16 m | $450 |
| Luminous Giant Jellyfish | 16–230 m in Kelp Kingdom, Twilight Gardens, Ship Graveyard or Crystal Abyss | 17 m | $900 |
| Abyssal Leviathan | 150 m and deeper in Crystal Abyss, Volcanic Rift, Forgotten Civilization or Dark Lands | 22 m | $1,800 |

1. In an isolated test copy, set the target's Probability to 1 and the others to 0 in Assets/BelowTheSurface/Resources/Colossi/Migrations.asset. Restore production values after testing. The host first checks at 32 seconds and then at 24 second intervals. An obstructed pass can still be rejected.
2. Swim alongside the animal. Keep the center of its body in view for about 1.5 seconds. Check the journal portrait, note and credit increase. Look again, rejoin and confirm no second payout. The trigger is nonblocking. None of the giants can attack, be netted or damage the habitat.
3. Look just off the turtle’s shell for three rare fish. Use the normal net and check the regular fish journal. A captured escort stays gone for that pass.
4. Have another diver join halfway through. Compare heading and location, then look away while the other diver earns their own discovery. Try a second save. Check that a distant spectator cannot earn a reward.
5. Check the close and distant models around 24 m for Reef and Veil, 37 m for Trench. Inspect stroke timing, twilight transparency, gear lighting, positional calls, approach, turn and fade. Profile a full school and four players with cameras and the habitat active.

## Assets and extension

Run surface.py with Python, NumPy and Pillow for the 2048² pigment atlases and original mono sounds. Run sculpt.py in Blender 5.2 background mode with factory startup. Optional arguments after -- select Reef, Veil or Trench. The editable .blend files have packed paint, cameras, both detail levels and a shared skeleton. The Blender previews sit beside them. PlayMode contains staged Unity captures using the actual water grade.

The surface generator bakes painted ridge shading and crevice color into UV tiles. The geometry generator builds contour rings, layered control surfaces, quads, secondary details and a separate lower-density cage from the same proportions. Skin weights follow articulated chains. This is a procedural modeling workflow without a separate high-poly sculpt or normal-map transfer. The runtime animates joints directly from course time. The encounter includes a slower glide, a turning bank and individual head, flipper, mantle or spine movement. It uses no Animator controller or streamed bone data.

| Asset | Close triangles | Distant triangles | Deforming joints including base |
| --- | ---: | ---: | ---: |
| Reef | 56,836 | 9,646 | 10 |
| Veil | 36,052 | 7,944 | 34 |
| Trench | 48,532 | 11,166 | 16 |

Use a permanent unique id in the catalog. Match it to the FBX, PNG and WAV filenames and append Portrait for the transparent icon. Keep the model facing +Z and use the _Close and _Distant skinned mesh suffixes. Follow the joint naming for Row, Pulse or Undulate in ColossusVisual. Add a motion family there for new anatomy. The bell submesh precedes the core for Pulse. A course is one curved pass with a configurable run, bend, vertical excursion, duration, dimensions and clearance. Configure exact biome titles, min/max depth, per-check probability, cooldown, reward, trigger and viewing distance in the catalog. The turtle school reserves three additional network slots after all existing species.

Only one migration runs per session at a time. The host sends the course with world snapshots and saves sightings in each personal ledger. Cooldowns and active passes are session-local. The host checks diver state, sight line, angle and distance at four samples per second. Local rendering fades late arrivals, culls beyond 75 m and uses a single unshadowed jellyfish light within 19 m. Dedicated servers skip the visual model.

## Validation scope

FleetCheck exercises course fitting, hidden entry, packet serialization, independent one-time rewards, journal rows, save reload, rare fish poses, trigger, audio assignment, skinned mesh deformation, LOD changes and despawn. It forces courses for deterministic coverage. Live Steam sessions, long-run encounter frequency, every possible terrain seed, listening balance and GPU frame cost on target hardware remain manual checks.
