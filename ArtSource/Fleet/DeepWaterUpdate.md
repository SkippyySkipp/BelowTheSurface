# Deep water playtest notes

## What the diver should notice

First the school scatters. As the guardian gets close, the background sound recedes, distance becomes difficult to judge and the image darkens. The jaws draw back before a strike. A diver can break line of sight, swim clear or dart into the blue kelp. Someone hiding can hear breath from the direction of the animal while it searches the last place it saw them.

* [Unknown Worlds on Subnautica](https://blog.playstation.com/2018/11/20/terror-in-the-deep-sea-of-subnautica/) describes the value of uncertainty in the ocean. Keep the first view of the Meg below the bright starting shelf. Let the fish give away its presence before the silhouette resolves.
* [Frictional’s horror design retrospective](https://frictionalgames.com/2019-10-9-years-9-lessons-on-horror/) discusses pacing and the cost of too many scares. Reserve the strongest camera impulse for a nearby committed strike. The player can disable the shake in Reduced motion.
* [The SOMA sound team](https://frictionalgames.com/2015-09-soma-behind-the-sound/) describes how sound can convey the physical space. Listen for the changing water ambience, directional impact and breath when hiding. Check with headphones and speakers.
* [Jaroslav Švelch’s study of player expectations in Alien: Isolation](https://www.gamestudies.org/2002/articles/jaroslav_svelch/index.html) informed the escape rules. The pursuer investigates the diver’s last visible position. Entering cover cancels damage even during the warning, and a teammate cannot inherit the strike.
* [Black Salt Games on Dredge](https://www.gamedeveloper.com/design/trawling-in-the-deep-how-black-salt-games-made-spooky-fishing-rpg-i-dredge-i-) describes the risk of staying out after dark. A Blood Moon is a reason to stay out voluntarily. The premium stays on the individual catch after dawn.

## Tuning and checks

| System | Starting point | What to check in play |
|---|---|---|
| Guardian hunts | CoopSession.Legends, GuardianPatrol, LegendArt | Try a direct approach, a lateral dodge, and a last-second retreat to kelp. Hide for 1.25 seconds to lose pursuit. Check the 0.8 second grace on exit. |
| Sirens | CoopSession.StormHunts | A lone diver below 135 m can hear a siren even in calm seas. Avoid competing with guardian hunts and preserve storm mimic priority. |
| Night vision | UnderwaterEnvironment | Both optics retain close detail. Compare the silhouettes at 5, 10 and 20 m. A dry occupied cabin should stay free of the guardian vignette. |
| Abyss gardens | abyss_garden.py, AbyssGarden, MarineSculpt, MarineEnamel | Check the bed and the water column beyond the Dark Lands. The 1.2 MB catalogue stores 2,000 forms per family across 25 families. The renderer constructs at most one new mesh per frame and retains at most 64. |
| Storm and moon | PelagicClimate, StormVeins, FishSchool, InventorySlot | Check the red orbits across the snout, both flanks and the tail. Ordinary storms keep their lightning cracks. Exposed divers draw passes from fish within 6.5 m. One pass in three can land a nip on contact. The host caps damage at 4 HP every 18 seconds per diver across the whole school and stops at the injury threshold. Check that hiding, stunning the fish and breaking line of sight prevent contact. FishSchool defaults to 1.65 m darts and an 8% increase in hunt rate. Compare the same species at the same size and depth. Lunar catches sell at 1.85× base, or 2.4× during a gale. Check mixed stacks after saving. |
| Blood Moon scares | CoopSession.BloodMoon, DeepPredatorVisual, echoes.py | Dive at least 3 m in open water after the tutorial. Listen for taps behind you and turn to provoke an early answering breath. A false alarm or a spectral rush follows. The apparition deals no damage. Check that reaching safety ends the scare and that reduced motion suppresses the rush and camera shake. |
| Seasons | OceanRenderer season length, PelagicClimate | Each voyage starts in summer with five fog-free solar minutes. Afterward, fog can ease in over 22 seconds. At 810 solar seconds per season, the first snow arrives about 20–25 minutes after launch. A late joiner shares the host’s season. Ice stays intact ahead of the bow. Each boat leaves a trail that closes inward over 32 seconds by default. Check the chips at the bow and the thaw on the mountains. Test both clear and foggy Blood Moons. |
| Shipping and gulls | PassingFleet, Kittiwake, FishSchool gull delay | Background vessels are scenery. Try recovering a dropped fish before contact. Compare an exposed deck, a roof, a submerged catch and a death drop. |
| Competitive | SteamDiveLobby, CoopSession.Crews, SteamWorld | Use matching protocol 43 clients. Test six separate boats and two teams of three. Check individual standings, ownership, rescue and reconnect on a real multi-machine session. |

Regenerate the specimen catalogue with `python ArtSource/Fleet/abyss_garden.py` from the Unity project root. Preserve family order and the 24-byte record layout to keep world placement stable. The recorded parameters control actual geometry, including proportions, fluting, twist and branching. They share five construction methods. A parameter count does not measure perceived variety.

The isolated editor harness in `Tests/FleetCheck.cs` covers the geometry catalogue, seasonal clocks, storage price flags, bird transfer, six-player simulation and guardian attacks. Use `Tests/LaunchCheck.cs` for entry paths. Keep both harnesses in an isolated test project with separate player preferences and saves.

