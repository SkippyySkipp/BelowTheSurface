# Boat gear and cabin controls

## Player controls

- Equip the vacuum, enter the water and hold **E** while aiming. The pump takes the next eligible fish nearest the crosshair. Release E to stop. The range is measured from the connected outlet. Equipping a fishing net switches to single scoops.
- Select a fish and tap **Q** to drop one. Hold Q to continue through the pack in slot order at one fish every 0.2 seconds. This skips non-fish items. In rescue selection Q changes the rescue target. Fish food is a separate single press.
- For Nautilus, stop over deep water and drop anchor completely. Face the dial above Upgrades and press **E** for the initial 12 m descent. E stops the moving lift. **Down** selects a deeper target, **Up** a shallower one. Press E to go to the selected depth. With no different target, E brings the cabin home. **R** returns a stopped lift home regardless of target.
- At the rear switchboard use **E** for cabin lights and **U** for upgraded underglow. With searchlights installed, press **B** to select a corner, **P** for off, wide or spot and the arrows to aim.
- The first shop visit explains gear ranks. Each purchase advances one track independently of diver level. Restart Tutorial in Escape settings to replay it. Turning off contextual tips or disabling the tutorial suppresses the lesson.
- Both Display menus have a field of view slider from 60° to 120°. Reset returns to 85°. This is a local preference. It is never included in the shared save or network snapshots.

## Propellers

Use **Upgrades → Boat gear → Propellers**. Raise the anchor with the cabin stowed and all divers aboard. Powered travel accelerates forward automatically. The existing passive drift and anchor rules still apply.

| Installation | Base price | Cruise speed | First compatible hull |
| --- | ---: | ---: | --- |
| None | — | 6.2 m/s | Tidefin |
| 1 | $500 | 7.0 m/s | Tidefin |
| 2 | $1,500 | 7.8 m/s | Crownfin |
| 3 | $3,500 | 8.6 m/s | Minnow |
| 4 | $6,500 | 9.4 m/s | Sunskip |
| 5 | $10,000 | 10.2 m/s | Bluebell |
| 6 | $15,000 | 11.0 m/s | Iceblink |

Tiers 5–12 have five slots and tiers 13–18 have six. Each additional player adds 15% of the base price using the existing shared pricing rule. The purchasing diver pays once. The installation belongs to that crew's boat for the hosted save. The host checks the player count, boat revision, station, funds, slot and capacity. Legacy holds start with zero propellers.

The Tidefin prefab's BoatPrefab component owns the capacity array in shop order, prices, bonus speed, speed cap, RPM and zipper duration. BoatController owns base cruise speed and acceleration rates. DiveInteraction owns catch and drop intervals. Run ArtSource/Fleet/propeller.py with Blender from the Unity project root to regenerate Propeller.blend, the Unity FBX and the looping motor audio.

## Regression notes

| Symptom | Cause and change |
| --- | --- |
| One action per press | The input path only sampled the key-down edge. Holds now start in the eligible context, stop on release or a context change, and respect the host's cooldown. Suction requests cannot turn into pickups or net scoops. |
| Fish through windows and hulls | Fish paths and interpolated replica poses lacked moving boat and cabin bounds. Both crews' transforms now guide wild swimmers around the hull, shell and vestibule. Drops remain on a separate path. |
| Fins sticking out of the hose | The transfer visual could exceed the sleeve diameter. Sizing uses model-space bounds and narrows the fish before the hose. The visual shrinks away at the receiving end. |
| Impassable windows | The collision export closed the observation openings, and furniture occupied several approaches. The new shell leaves four passages and the fittings have been moved clear. Zippers still gate the separate airlock. |
| Windows GEO-Collision error | Runtime mesh cooking used the non-readable art import. Only ShellPhysics.fbx requires CPU Read/Write. The art FBX remains non-readable. |
| Rain inside | The weather system treated dry underwater air as open sky. The local eye now suppresses and clears rain in the cabin and airlock. Exterior sound is attenuated locally. |
| Confusing lift | Docked depth and requested depth both started at 5 m. Without a target, the first descent could go to the local limit. The initial target is now 12 m. The prompt follows the current action and blockers. |
| Unclear rank gates | Optics used a numeric prerequisite without identifying the previous purchase. The shop resolves the preceding item by name and lists the actual missing hull, suit and diver level for the next upgrade. |

Security cameras, video shading and camera upgrades have been removed. Older camera fields are ignored. Light settings and aim remain synchronized. Use the same protocol revision on every peer.

## Release checks still needed

Use a Windows development player to check collision cooking and frame timing with the final graphics settings. Use separate Steam accounts to test relay latency, late joins, a guest purchasing while another changes boats, both crews running at speed, and live voice. Check keyboard holds under real input and latency, low and high FOV during a climb, and the sound mix inside the cabin during a storm. The Editor fixture exercises gameplay paths and simulated peers. It cannot measure those live conditions.
