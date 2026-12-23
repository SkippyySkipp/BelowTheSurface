# Deep soundings

## Playing the encounter

After the tutorial, press **Z** below 12 m. The teal wave traces visible rock and reef contours. Rare and exceptional fish return gold. The base range is 13 m. The sonar upgrades extend the active range and retain their passive cache scan. A ping takes 12 seconds to recharge.

Look for a pulsing gold flank about a metre inside the current suit limit. The fish circles in the same stratum as the diver, so it still requires an appropriate net, stun or pump. The best specimen from a local family earns a 35% bonus on capture. A diver in the last pressure-balanced suit without a finite limit searches the next 36 m band instead.

| Tell | Response |
| --- | --- |
| A rising series of clicks and a low answering call | A listener heard the ping or distress cry. Turn the lamp off and stop moving for 2.35 seconds. Its search uses the last audible position. |
| Blue tendrils move toward the beam | Turn away or switch off the lamp. Direct illumination for 1.55 seconds trips an EMP that disables optics, sonar and gauges for 4.2 seconds. |
| A silent spined shape follows from behind | Keep the headlamp trained on it for just over three seconds. If it commits to a rush, dodge sideways. |
| A gold fish splits open on capture | The first bite does 9 damage. Sidestep the jaw as it backs up to lunge. No duplicate sale item is awarded. |
| A heavy catch screams | It can draw a nearby hunter. For a faster ascent, select a fish and use **Q**. Weight applies only to upward swimming and caps at 38%. Boat storage carries no personal penalty. |
| Rumbling glass and a muffled triple alarm | Ascend immediately. The leak accelerates through the existing visor fracture stages, including on closed-circuit rigs. |
| A voice at the edge of hearing or an implausible closing return | Pressure, pursuit, darkness and corrupted fish affect perception. Ascend, find light, or discard the corrupted catch. Apparitions have no hitbox. |

## Tuning and verification

* `FishSchool` controls lure odds and the shared shelf respawn. A moving lure can roll at 30 m or deeper. Existing tutorial, shelter, guardian, gear, range and line-of-sight checks still apply. The host reserves one swimming slot per stratum, and uses the existing world snapshot.
* `CoopSession` owns the active hunter, ping cooldown, charge time, quiet escape interval, EMP and stalking chance. Only one shared hunt runs at once. A ping during an existing hunt, recovery interval or protected period does not guarantee a new attacker.
* `FishingProfile` owns pack drag and local panic. Corruption is saved per specimen. Missing flags in earlier saves default to false. Panic and pursuit are temporary. `PlayerVitals` owns the leak rate.
* The **Reduced motion** option suppresses the new peripheral distortion, pulse ring, startle kicks and visor lamp flicker. It retains audio warnings, the gauges outage and game rules.
* `ArtSource/Abyss/echoes.py` generates the original effects. The deep habitat loops fade between 11 and 27 m. The remaining warning and breathing sounds follow the effects setting.
* `Tests/FleetCheck.cs` exercises the host transitions, inventory, saved specimen and recovery. Its camera also checks that teal contours and gold returns appear together. For a live crew test, have a guest ping, keep the host dark, verify that only the guest is hunted, and confirm that an EMP leaves the host's gauges online.

## Design references

The [Iron Lung description](https://store.steampowered.com/app/1846170/Iron_Lung/) informed the limited navigation information. [Frictional Games on sound](https://frictionalgames.com/2015-09-soma-behind-the-sound/) informed the choice to announce a hunter before revealing it. The [light-sensitive predator guide](https://twinfinite.net/guides/subnautica-how-to-deal-with-crabsquid-easily/) and [Dredge threat guide](https://steamcommunity.com/sharedfiles/filedetails/?id=2956903241) inspired opposing responses to light. The [Barotrauma abyss](https://barotraumagame.com/wiki/Abyss) informed the placement of high-value rewards close to pressure hazards.
