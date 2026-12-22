# Ocean encounters

The host runs encounters that can hurt players. Each diver runs a separate sequence of harmless sights and sounds. Landmarks use the floor seed, so crew members can guide one another back to the same place. Nothing here adds a save field, quest, achievement or journal entry.

| Hull | New possibilities |
| --- | --- |
| 1–4 | Light scatters nearby fish. Repeated vacuum use increases detection. Long silhouettes can cross deep water after the first dive guide. |
| 5–8 | Three knocks under a moored hull can return inside a helmet. Look for a false lamp, unfamiliar keel, deserted suit, moving arch or returning watcher. Listen in the dry bell. |
| 9–12 | A hunter can follow a sustained ascent. Listen for transmissions and watch for moving rock. |
| 13–16 | An eye can open below you. In multiplayer an extra diver can mirror a swimmer, then linger below the surface. |
| 17+ | Below 290 m the rarest encounter shows only fragments. Its angle, shape, drift and duration vary. |

## Tuning

- In `CoopSession.Ascent`, the default hunt roll is 32% after 1.6 seconds of climbing from 32 m or deeper, when the predator slot is available. Stop for over 0.8 seconds or move more than four metres sideways. Breaking line of sight, entering shelter and reaching the surface also work. A successful pass removes 36% of maximum health once.
- `CoopSession.Atmosphere` schedules the personal sequence. A normal rest lasts about 60–130 seconds after a sighting. Active hunts and giant migrations take priority. A repeated watcher remembers the next dive in the same session.
- Existing sonar provides motion and oversized returns. Night vision reveals hidden shapes. Advanced lamps catch watching eyes. The sound system plays radio interference locally. Real depth, oxygen, voice chat and pressure warnings remain available.
- `CoopSession.Anomalies` places one of each landmark per group of four shelves starting at shelf index six in each 144 m lane. Swim near the shelf centre. Sonar can flag a stationary return within 36 m. The Void dims and muffles the local environment within 10 m.
- `echoes.py` regenerates the six mono clips using NumPy. The runtime reads them from `Resources/DiveSounds`. `AbyssFigure` builds temporary meshes with the Penumbra shader. They have no physics or interaction scripts.

## Verification

Run the FleetCheck and NetworkCheck editor fixtures from ArtSource/Fleet/Tests in a separate QA copy. FleetCheck renders isolated examples into Logs/Encounter*.png and exercises the host hunt. NetworkCheck verifies hunter and phase encoding. For a live check use matching host and guest versions. Compare the same seeded landmark together, then check that a personal sighting has no remote avatar, interaction or health effect.
