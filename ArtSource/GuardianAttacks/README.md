# Guardian attack review

The seven PNGs are Unity contact sheets from a fixed side camera during a controlled attack, read left to right and top to bottom. The camera follows the diver. Lighting and background are isolated for checking contact. These are animation samples, not first-person gameplay captures.

## Tuning

Select the corresponding asset under `Assets/BelowTheSurface/Resources/GuardianAttacks`. Keep the filename matched to the Legend enum. Twins is the Scylla encounter with Charybdis as its current. Monk is Umibozu and Dreamer is the final guardian.

- Reach starts the warning. Contact is the allowed miss distance from the committed point at the end of the lunge. Tune them independently. All seven Guardians anticipate a swimmer for the first 0.98 seconds of the 1.5 second warning. A visible diver directly ahead and inside reach triggers pursuit within 0.35 seconds when the Guardian is ready. Max Lead caps that prediction in metres. The last half-second of the warning and the entire lunge stay committed. Miss Cooldown only changes the retry delay after a failed attempt. A negative value uses the regular cooldown.
- Socket is in sculpt space with forward along positive Z. Body Follow splits the stroke between root translation and the weighted mesh deformation in Legends.shader. Use the same socket for the host and the rendered creature.
- The host owns phase boundaries. The end of Thrash opens the grip, starts Throw, applies the health event once and sets both timers. Throw is the released diver's drag-limited tumble. Swim Blend starts when that tumble ends.
- The host moves the existing controller in short steps. No hierarchy, gravity or collision mode changes are required. The diver's animated joints, hands, camera and sound cues use the replicated phase. Reduced motion is available under Reduced motion · Horror effects.
- Keep game versions and attack assets matched across peers. The state packet contains the phase, progress, victim and grip.

## Regression checks

The FleetCheck harness under ArtSource/Fleet/Tests exercises each Guardian at five relic positions, the telegraph and release clock, a lateral dodge, an interruption, a second attempted capture, the shield, cooldown, a lethal hit and movement limits. Cases for every Guardian include a steady swimmer, a late dodge and a guest sending movement updates at 18 Hz to a 144 Hz host. Run it in a disposable Unity project copy with the harness copied into Assets.

For live multiplayer review use matching clients. Watch a teammate get caught, defeat the Guardian during the grip, then repeat with a complete throw. Verify that no stale owner pose pulls the diver back, the camera levels out, controls return, and health agrees on both peers. Also compare reduced motion on and off. Exit Play Mode to pick up edited scripts.
