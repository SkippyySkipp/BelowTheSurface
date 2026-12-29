# Navigation, exploration and progression

## Sailing with your crew

Walk down the ramp and onto the deck. Use **E** at the oars or wheel to take control, or start from the boarding point at the end of the pier. The boat stays alongside while the crew boards. Walking across the planks leaves your feet where you put them.

| Control | Action |
| --- | --- |
| E at the helm | Take control or let go. Letting go cuts thrust and leaves the anchor alone. A second diver can take over. |
| W / S | Go ahead or reverse. |
| A / D | Turn. Sail back along your own route to get home. |
| Space at the helm | Raise or drop the anchor. If someone stopped cranking partway, Space completes that stroke. |
| R at the home approach | Bring the boat alongside and align the ramp. Follow the docking prompt. |
| E at another captain’s pier in Competitive | Return to your own landing while your boat is moored. Both ships stay tied up. You can also walk back across the bridge. |
| K while off the helm | Open the harbor menu, including the Shipwright. Sailing home is now a physical trip. |
| E at a light control | Toggle the selected lights. The skiffs use a bow switch. Larger hulls have separate controls. |
| Q with bait selected underwater | Release a portion. The most recent bait replaces the previous effect. |

Tidefin and Crownfin use animated oars. Their wider decks appear at three crew members and shrink back at two. The switch is free and keeps the same boat, cargo, equipment and progression. The other sixteen playable hulls have working wheels. A co-op household shares one vessel. Rival crews keep their own boats.

Both routes cast off in about 0.7 seconds. If you start from the deck away from the controls, the boat waits for someone to take the helm. While steering, you see only the driving controls. Press **Esc** for the menu or **E** to stand up. Release **E** before using the winch. Walk up to it and hold **E** again to operate it by hand. The safety anchor still engages if the pilot disconnects or becomes incapacitated.

The collector fleet also responds to steering and throttle changes immediately. Timed trials keep their course-specific handling.

Passengers can open a shop while the hull turns or rolls. The deck continues to carry you. Return to dry footing on your boat or at home to recover **5 HP per second**. Swimming and submerged cabins give no passive recovery. Healing items still work.

## First dive and standalone voyages

The pilot can see the physical buoys while steering. Stop the boat with **Space**, let go of the helm with **E**, then face the rescue rope and press **T**. If you jump in too soon, swim to the side marked **Climb here**. A fish that resists the first scoop needs a second swing within three seconds. Let the first swing finish before you tap **E** again.

On the title screen, **Esc** goes back one page or cancels a deletion. During a standalone voyage, press **1–6** to use the corresponding available action. **Esc** closes field notes or pauses the voyage. Press it again to resume. Returning to the shelf ends a trial. A saved campaign can continue from its last checkpoint.

## Exploring

* Follow the new signs in Exploration, Lab, Bosses and Leaderboard. Preview any of the 38 suits without replacing your current one. Earlier suits still gate purchases.
* The Drowned Bells hunt for Umibōzu now targets 144 m at suit tier 7. Terrain can shift the actual depth. The early shark and Kraken hunts keep their relics clear of sealed palaces.
* Look for partially buried treasure near wrecks, bones and geodes. Ordinary site placement rolls are 25% less frequent. The introductory site and royal courts keep their original placement rules. A Starfall clasp pays double and a Crown of tides clasp pays quadruple on the lead cache. The grade roll gives 8% Starfall and 2% Crown on eligible sites. Recording the same discovery again gives no additional payout.
* Finish Story to fly the **Wayfinder** pennant. The skipper's bow shows it to the crew. The local cosmetic flag survives deleting a voyage on that installation. A verified existing Story completion also qualifies. The flag changes no gameplay stats and grants no paid currency.
* The [Keelmark shop](../../Design/OneMoreDive/KEELMARKS.md) remains under **K → Shipwright → Paint shop**. The Steam purchase path and its inventory checks are preserved. Money in the tables below means fishing earnings.

## Prices and pacing

| Change | Previous | Now |
| --- | --- | --- |
| Base catch value in the first four bands | $12 / $32 / $78 / $155 | $10 / $26 / $65 / $136 |
| Suit tiers 2 and 3 | $140 / $1,150 | $120 / $980 |
| Bait canister capacity | 3 | 6 for $350, 9 for $2,400, 12 for $12,000 |

| New bait | Suit | Price | Radius | Duration | Attraction speed |
| --- | ---: | ---: | ---: | ---: | ---: |
| Lantern krill mix | 3 | $180 | 13 m | 12 s | 2.75× |
| Premium squid chum | 5 | $650 | 16 m | 15 s | 3× |
| Abyss expedition bait | 8 | $2,000 | 20 m | 18 s | 3.5× |

All food shares the same canister. A full canister rejects the sale before spending any money. Saved balances, purchased upgrades and previously valued catches keep their values.

Two ordinary shallow catches alone did not reproduce a $300 sale. Depth, catch size, special fish, event bonuses and the contents of a bulk sale matter. Storm fissures add 75% and Blood Moon adds 85%. Together they pay 2.4×. The cracked appearance adds no further multiplier.

The [route simulation](../../Assets/BelowTheSurface/Documentation/PASSAGE_PACING.md) uses 4,096 runs per scenario. The solo model reaches the first pack in about 1.2 minutes and the second suit in 7.6 minutes. These are modeled estimates. Actual routes and catches vary. See [equipment costs](../../Assets/BelowTheSurface/Documentation/EXPEDITION_ECONOMY.md) and [storm pacing](../../Assets/BelowTheSurface/Documentation/STORM_PACING.md).

## Art and verification

The upper gallery has a clear walking surface, timber bracing under the roof and repositioned light fittings. The eaves and windows exclude low-flying birds. At the pier, underwater timber braces meet the pilings and rock shelves meet the sand. Sand, rock and swaying vegetation write depth and normals for underwater light. Small contacts leave short-lived marks on snow. Distant vessels and lights follow the surrounding atmosphere.

| Unity view | Earlier | Current |
| --- | --- | --- |
| Estate | ![Stem in the walkway and loose beam](../../Design/OneMoreDive/Review/Navigation/GalleryBefore.png) | ![Clear floor and braced roof](../../Design/OneMoreDive/Review/Navigation/GalleryAfter.png) |
| Under the pier | ![Exposed piling ends](../../Design/OneMoreDive/Review/Navigation/PierBefore.png) | ![Braced pilings, stone and sea grass](../../Design/OneMoreDive/Review/Navigation/PierAfter.png) |

| Clear weather | Dense fog | Snow contact |
| --- | --- | --- |
| ![View of passing boat, rock and rig](../../Design/OneMoreDive/Review/Navigation/Clear.png) | ![Same view with dense fog](../../Design/OneMoreDive/Review/Navigation/Fog.png) | ![Snow closing over wake](../../Design/OneMoreDive/Review/Navigation/SnowTrack.png) |

| Expanded Crownfin | Bluebell | Marigold |
| --- | --- | --- |
| ![Oars](../../Design/OneMoreDive/Review/Navigation/CrownfinCrew.png) | ![Wheel and mount](../../Design/OneMoreDive/Review/Navigation/BluebellWheel.png) | ![Driver's view](../../Design/OneMoreDive/Review/Navigation/MarigoldTurn.png) |

See the [Story pennant](../../Design/OneMoreDive/Review/Navigation/Wayfinder.png) and [bait shop](../../Design/OneMoreDive/Review/Navigation/Bait.png). The previews use test profiles.

The editable models and export steps live in [Fleet](../Fleet/README.md), [Haven](Housing.md) and [Dive Bell](../DiveBell/README.md). Run `wayfinder.py` with Blender from the repository root for the pennant and treasure fittings. Use [Run-UnchartedChecks.ps1](Run-UnchartedChecks.ps1) with disposable projects. The host and visitor checks require separate test identities. Avoid pointing these tests at a player's save.

### Local verification on 28 December 2026

Unity 6000.7.0f1 built the Windows client and Linux dedicated server. Two deprecated TextMesh Pro Surface shaders remain referenced by the example materials. The Linux binary was compiled only.

| Test | Observed result |
| --- | --- |
| Fleet and Reef | 6,296 Fleet checks, 3,422 crew checks, ten reconnect checks and the Reef run passed. Counts vary with the seed. |
| Guest on a second Unity process | 404 checks passed over a host and five visits using loopback. The guest steered, docked, shared a fish, lent decor and returned it through the menu. |
| Manual navigation | 197 checks passed with simulated crews of one through six. The full-speed turning purchase with storm motion and a 235 ms hitch measured 0.00001 m of relative drift and 0.001° of relative yaw. |
| Save and reload | 12,671 voyage assertions and 78 reload assertions passed on disposable saves. The packaged physics test also restored the pier and aquarium in a second player process. |
| Physics and audio | All 24 discovery meshes and 21 structure checks passed in the standalone player. Rays hit both sides of every Halcyon wing box in both versions. The pump wind loaded once and the missing-clip test added no empty channels. |
| Art | 811 imported models and 1,799 meshes had complete normals, tangents, UVs and material bindings. The 20 helm configurations passed the grip and equipment checks. Shipwright covered 23 hull previews, 69 moving exposures and eight shop pages. |
| Seabed culling | The existing visibility test skipped 6,925 of 116,649 colony submissions and 1,823,042 triangles across 96 fixed views. These totals measure skipped work. No frame-rate gain was measured. |

### Helm and anchor retest

[The mooring run](MooringCrewCheck.cs) passed 503 checks in OceanTest. It covered all 18 playable hulls at 30, 60 and 120 simulation steps per second, both departure routes, key release, a second winch press, powered lifts, pilot loss and passenger access. The starter skiff reached its 6.2 m/s rating in 0.95 seconds and turned 90.6° in the first second at full speed at 120 Hz. The largest vessel took 1.575 seconds to reach its rating and turned 50.4° under the same conditions. The speed ratings and upgrade prices stayed the same.

[The two-process run](PassagePair.cs) passed 408 checks across the host and five visits. The visitor took control, let go with the anchor up, regained the normal HUD, took control again and docked. The host remained a passenger throughout the maneuver.

Live Steam and PlayFab, partner checkout, six separate machines and performance on target hardware still require external testing. The lighting review used controlled model views and selected gameplay cameras. Procedural placements and weather combinations vary by voyage.
