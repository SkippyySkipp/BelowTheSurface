# BelowTheSurface · Lights, storms and rescues

Begin in LoadingScreen for a hosted save or open OceanTest for a direct test. Use the same revision on every computer.

## Controls and prices

- Open **Upgrades → Dive gear**. The existing net, weights and Silent Fins remain on page 2. Page 3 covers sonar, propulsion, salvage and cargo. Pages 4 and 5 cover headlamps. Page 6 covers goggles. Buy tiers in order within each category. Buying an optic mounts it with power off. Use Equip or Unequip to swap anything you own. The helmet has one mount.
- **F** toggles a mounted lamp. **N** toggles goggles. **G** uses the selected item. With the first-aid kit equipped, you can also left-click during gameplay to heal.
- **E** operates a switch while looking at it from the deck. Tidefin and Crownfin have one switch at the bow lantern post. From Minnow onward, find the generator aft of the port steps. The amber lever controls deck lighting and the cyan lever controls the underwater beams.
- **Tap E** during a grab. The prompt counts accepted presses. A teammate can equip a fishing net, aim at the blacktip within 4.5 m and press **E** to free the diver. Manual and automatic winch retrieval take priority over a grab.
- **Q** drops a selected fish. Predators can break off a pursuit to eat it. Selected fish food retains its existing scatter action.

| Dive gear | Cost for this tier | Reach or effect | Active detection penalty |
|---|---:|---|---:|
| Basic headlamp | Free | Warm, narrow 12 m beam | +20% |
| Harbor | $140 | Wider 25 m beam | +35% |
| Ember | $850 | 40 m headlamp and close shoulder wash | +50% |
| Glacier | $1,585 | 50 m and shoulder wash | +50% |
| Royal | $4,540 | 60 m and shoulder wash | +50% |
| Eclipse | $8,215 | 72 m and shoulder wash | +50% |
| Green Night Vision | $1,100 | Green tint, grain and vignette | None |
| Natural Color Night Vision | $6,000 | Clear color and increased visibility | None |

In first person, held tools and suit pieces receive sunlight and a soft fill while the lamp is on. A close obstruction reduces the beam intensity until the path clears.

Lights use the existing Silent Fins multiplier. Gear switched off adds no detection penalty. The diver keeps purchased equipment, mounted selection and power preference in the personal profile. Death turns power off while retaining the mount and ownership.

| Crownfin and above · Boat gear page 2 | Cost for this tier | Total bonus on stored fish |
|---|---:|---:|
| Refrigeration 1 | $750 | 5% |
| Refrigeration 2 | $1,800 | 10% |
| Refrigeration 3 | $3,500 | 15% |

The buyer pays for shared refrigeration. Each diver retains their own catch. Sell All adds the displayed percentage once to that diver's storage subtotal, rounded down to whole dollars. A $200 stored gale catch pays $230 at level 3. Backpack sales remain unchanged. Storage, transfer and withdrawal leave the original fish data intact.

## What changed

- Sunlight falls off smoothly through the depth bands. The seabed and kelp respond to nearby beams. Crystal light, lava, luminous creatures and biome colors remain. Green Gale reduces sky, deck and underwater light using the existing storm clock. Wave physics, green rain, outlines and storm sale values are unchanged.
- The deck circuit powers Tidefin's hanging lantern and both additional Crownfin stern lanterns. Three downward-facing lamps unlock on Minnow. From Crownfin onward the weather receiver flashes and beeps once nearby during the last 30 seconds of natural calm. Forcing a gale skips the countdown. Ending it starts a fresh calm period.
- The blacktip has an articulated jaw and a timed rolling tow with bubbles, struggling arms, a bite sound and restrained camera motion. Rattlejaw clicks and pursues faster, then briefly restricts movement. The angler retains its illuminated lure, stalking, dodge window, committed charge and victim-only impact.
- Manual and death drops reuse the existing inventory and flopping visuals. Host feeding tracks the original drop ID and consumes one specimen per feeding. Players can recover remaining fish. Nets, upgrades and stored fish stay protected.
- Unlock All Gear and Reset Personal Upgrades include both lighting categories. Austin and Jimy can press **F3** during a dive while signed into their authorized Steam accounts. For a Steam guest, the host must also have the updated permissions. **Diver** controls God Mode, air, health, travel and swim speed. **Progress** changes saved money, level and gear. **World** controls shared weather, time (24-hour HH:mm), the day cycle and fish spawning.
- The host checks Steam identity on each command. Remote access requires a Steam relay session. LAN guests and dedicated gateway clients have no verified Steam identity. Closing the panel locks commands. God Mode remains active until toggled off or the session ends.

## Inspector tuning in OceanTest

| Object and component | Settings |
|---|---|
| Player · FirstPersonBodyVisuals | Beam angle, tint, reference intensity and reference range |
| Resources/ExpeditionGear | Actual range and pricing for the [equipment tracks](EXPEDITION_GEAR.md) |
| Ocean Environment · UnderwaterEnvironment | Natural Light curve in metres, Lit Fog Limit, day length and start hour |
| Ocean · OceanRenderer | Calm and gale seconds. Developer controls still adjust storm strength, solar time and clock freezing |
| Boat · BoatPrefab | Minnow and larger hulls' floodlight range, angle, brightness and tint |
| Ocean populations · FishSchool | Shark and eel detection, damage multipliers, hold time, escape presses, tow speed, net rescue reach, latch duration, mobility, drop attraction, feeding time, distraction chance, encounter intervals and angler settings |

The default blacktip hold ends after 8 accepted presses or 8 seconds. The eel releases after 3 presses or 2 seconds. Escape input has a short host cooldown. Low graphics keeps the hardware visible, skips beam mist and shoulder wash, uses one hull spotlight and up to two deck lights, and culls distant sources sooner. Added lighting uses no real-time shadows.

## Networking and saves

Steam lobby protocol **25**, player-hosted game protocol **23** and legacy protocol **18** require matching builds. No deployments were made. The host computes prices, ownership, detection, fish consumption, grabs, damage, rescue and payouts. Equipment appearance travels in the normal pose snapshots with the existing view angles. Personal ownership travels with private inventory. Shared hull flags travel with the boat revision. The existing weather clock drives the warning without extra network ticks.

| Multiplayer file | Change |
|---|---|
| `CoopMessages.cs` | Public appearance and private equipment data |
| `CoopSession.cs` | Player-host protocol, fixture setup and cleanup |
| `CoopSession.Server.cs` | Validated actions, retrieval priority, removal and snapshot fields |
| `CoopSession.Client.cs` | Local and remote appearance, predicted contact and private ownership |
| `CoopSession.Encounters.cs` | Target selection, bite and feeding transitions, prompts and presentation |
| `CoopSession.Contact.cs` | Timed holds, net assistance, dropped prey and struggle effects |
| `SteamDiveLobby.cs` | Lobby compatibility version |

## Validation record

Unity 6000.7.0f1 compiled the project and ran OceanTest in an isolated project copy. The final scripted Play Mode run finished with zero failed assertions, zero missing scene scripts and no broken serialized references on the inspected player, boat, school, camera environment, interaction, session and HUD components. The tested shaders reported no compile errors. Unity Editor still logged an existing `UnityEditor.Search.SearchDatabase` out-of-range exception during startup. Existing obsolete API and static lifecycle warnings also remain.

Checks included the following.

- Loaded a legacy-shaped profile and hold with the new fields absent. Tested purchases in order, rejection of skipped tiers, duplicate purchases, insufficient funds and remote interaction. Reopened temporary personal and shared saves. Checked old net, weight, Silent Fins, rescue preference, level offset and reel progression. Exercised all Dive gear and Boat gear pages, developer unlock and personal reset.
- Verified the 0.75, 0.50 and 1.50 detection factors. At the same test position with a seeded sequence of 80 encounter attempts, the host acquired the diver 53 times unlit and 80 with full suit lights. These counts describe a single controlled scene and seed.
- Exercised the blacktip bite, movement against player input, repeated escape, automatic retrieval with the rope still hooked, eel timeout and God Mode release. In-process tests with a simulated diver covered a valid net rescue, rejection without a net or from outside reach, death, respawn, disconnect, forged light activation and snapshot serialization.
- Tested Q drops, a death-drop stack, friend recovery before consumption, consumption before recovery, original specimen information, protected nets and duplicate rejection. Checked that the refrigeration payout occurred only once.
- Inspected rendered deep water, both goggles, a lamp beam, remote mounted equipment, both hulls, the three flood fixtures and storm lighting. Checked scheduled warning state and developer storm reset. Low graphics kept three hull fixtures with one running floodlight. The test also confirmed culling at distance and near-black natural light below 450 m.

## Remaining checks

1. **Interactive Play Mode.** Try F, N and G on a keyboard. Check switch targeting on a rocking boat, readability in the final HUD, transitions between suit models, struggle comfort and volume of the spatial radio, jaws and eel. Use the existing developer controls to test frozen time, night and storm strength. Confirm warning audio over a natural cycle.
2. **Two separate Steam accounts.** Host a private lobby, invite a friend, join mid-hunt and reconnect after switching gear. Check ownership isolation, beam direction while swimming, private goggles, separate storage sales and shared switches on both computers. Repeat a net rescue during poor connectivity, trigger emergency retrieval and race a predator to the same dropped catch. Verify voice and invitations. Only the local simulation and serialization were exercised here.
3. **Target hardware.** Profile a four-diver storm at 1080p on a GTX 1650 with the full lighting load and again on Low. No target frame rate was measured.
