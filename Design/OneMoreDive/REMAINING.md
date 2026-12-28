# What remains for Uncharted Depths

This is the internal playtest list for Austin and Jimmy. It contains spoilers. The 179 rows below cover 178 local prototypes and one extension to the aquarium. Player trading was removed at Austin’s request, so the numbering skips 61. Local test counts measure assertions. No feature has passed the complete release review.

## Work shared by all phases

- **Visual review.** Check each prop, creature, building, interaction, menu and terrain family from the player’s camera. Compare the same shot before and after. Check switched lamps and running lights on passing ships, from a second deck and after surfacing in rain, mist and snow. Correct awkward silhouettes, floating pieces, obvious repeats, clearance, material scale, bevels, normals, contact shadows, fog and light spill. Exercise different seeds, graphics settings, distances, day, night and storms. Review moving parts in motion.
- **Player experience.** Complete the feature from ordinary progression. Check discovery, requirements, controls, prompts, success, failure, cancellation, replay and return. Include solo, host, visitor and observer when supported. Review HUD scales, keyboard and controller focus, subtitles, reduced effects, directional audio and horror settings. Record gaps against the original brief.
- **Saves.** Compare a fresh Story slot, an upgraded old save copy, Cooperative, Competitive and supported older modes. Check crash recovery, migration, duplicate claims, ownership transfers and a cold restart. Keep slot deletion separate from permanent collections. Check backup and restore on a different PC.
- **Multiplayer.** Test on two computers and separate Steam accounts. Repeat important routes with the roles reversed, six divers and independent boats. Check invitations, delayed packets, jitter, loss, simultaneous actions, late joins, players leaving during a claim or rescue, reconnect and server compatibility. Local loopback covers part of this work.
- **Endless mode.** Combine weather, locations, constraints and consequences across several voyages. Check solvability with the available air, equipment and players. Confirm rerolls, exact replay, saved edits, quiet play and repeating a favorite after a restart. Observe whether players choose another trip without a bonus reward. Revise activities that feel repetitive.
- **Paint shop.** Inspect all 25 motifs, four seals and ten palettes in motion on all 23 hulls. All 23,000 bindings, static previews and two sampled poses per moving preview passed automated checks. Representative shots cover every hull in three lights. Most combinations still need visual review on the water. Check UV seams, trim, sails, lighting, distance changes and guest appearance. Balance Keelmark drops, duplicate handling, prices, odds and time to earn by playing ordinary quests.
- **Permanent purchases.** The seven proposed packs remain disabled. Complete the authorized platform setup, trusted grant verification and cross-device restoration before live sales. Test cancellations, retries, refunds, invalid receipts, missing connectivity, restoring after deletion and separating accounts. Recheck the displayed odds, prices and spending controls before release.
- **Expansion access.** The ten local careers each have six stops and three district maps. Their separate three-stop trials include a temporary first-district practice crossing on the title screen. Extend the playable regions and encounters to the scale in the brief. Verify real base game and expansion IDs, purchases, owner hosting, guest participation, campaign starts, saves, offline fallback, loss of access and restoration. The previews use local tests. No live sale or release is authorized by this list.
- **Community objectives.** Keep the crew board working offline. A global service is optional and requires a configured trusted backend for contributions and reward claims. Check online and offline labels and recovery when a service drops out.
- **Story audio.** 35 reviewed generated Dad clips are playable. The [pickup queue](../../ArtSource/LastSignal/Session/Missing.md) has 34 Dad lines and ten Son lines with captions only. The original human-performance requirement remains open for all 79 lines. Check casting, rights and production suitability with the team. Test the mix with independent chat and low-volume hardware, both players' caption preferences, a real join mid-line and a dropped connection. The recording desk and Unity booth keep human approval separate from generated clips.
- **Performance.** Measure CPU, GPU, memory, allocations, streaming, shader compilation, physics, network use, audio and frame times on target PCs and server. Repeat a busy harbor, ice storm, migration, wreck, cave, submarine, crowded menu and remote observer. Check occlusion from moving cameras, low quality, screen edges and photo mode. Inspect repeated entry and exit for leaks.
- **Release evidence.** Finish the end-to-end test runner, rerun affected suites, audit imports and logs, and capture a working player journey for each ID. Record exact failures, fixes and limits. Reconcile the controls, art manifest, recording tracker, progression notes and spoiler-safe release notes with the tested build. Keep local tests and live sign-off separate.

## Feature work and tests

Each row names the next specific gap or test. The shared work above applies to every relevant row. Some entries need more gameplay and some already have working mechanics that still need a live run. The full scope is in the implementation brief.

### A · Diving and discovery (6)

- **1 · Underwater Air Pockets** — Two local editors crossed opposite sides of the live air pocket, including pressure and recovery. Repeat across independent Steam accounts with delay and jitter.
- **5 · Shipwreck Safes** — The local visitor can work the safe while the host keeps a separate plan. Check Steam transport, delayed dial inputs and other wreck layouts.
- **8 · Secret Cave Entrances** — The visitor followed the entrance lamp and swam the arch in both directions on loopback. Repeat after slow streaming and loss on a different PC.
- **37 · Diving Computer** — A covered route, a short exit lip, a blocked return, past cross-current and tether tension passed locally. Compare the displayed time and reserve to full loaded return swims on multiple rigs and in changing current.
- **38 · Blueprint Discoveries** — The visitor kept the chart and gauge on rejoin and the captain traced and fitted their own. Repeat with independent Steam profiles, exchanging host roles.
- **45 · Midnight Migration** — Both editors observed one natural midnight event with the same origin and start. Check off-device cold joining and more hulls.

### B · Tools and salvage (9)

- **2 · Metal Detector** — Both sides of the 17 m sweep and the exhausted mark were checked locally. Listen with headphones and compare two clients.
- **3 · Abandoned Underwater Mines** — Two local controller paths exercised the brake, cart, both mine exits and one delivery credit. Repeat with independent divers, disconnect and rejoin under load.
- **4 · Sea Glass Collection** — All four home levels and both case layouts were exercised locally. Check reflections and text on low graphics from a second PC.
- **6 · Underwater Hot Springs** — Six seeds, a moved vent, shielding, warning, six healing pulses and scald damage passed locally. Repeat a saved site during a storm and compare guest sightlines.
- **7 · Ancient Fossils** — Check the six original views against different earned trophies and a second Steam account. Both local visitor and owner can inspect a display without taking originals.
- **33 · Underwater Propulsion Scooter** — Test the scooter guard, depletion, turns, stairs and propeller animation at real network delay on both screens.
- **34 · Portable Oxygen Cache** — Valve reach, settled sand, tilt, pressure, a bell edge and duplicate withdrawals were checked locally. Exercise a moving obstruction on two PCs.
- **35 · Emergency Flotation Vest** — Local hull and ice checks stop the lift. Repeat while the boat is turning and a visitor is below it, with both cameras recording.
- **36 · Underwater Material Salvage** — An interrupted guest hold, rejected save, simultaneous ledger and part recovery and disk reread passed locally. Check a physical disconnect at the moment of delivery.

### C · Homes and harbor (10)

- **25 · Personal Museum** — Eight local gallery placements cover four house sizes, trophies, glass, casts, moving and packing. Verify live guest inspection after host reconstruction.
- **26 · Functional Refrigerator** — The two-cook test changes stock and swaps tray models at equal revision numbers. Verify visibility and owner isolation on separate computers.
- **27 · Outdoor Fishing Pond** — Local upgrades retained the pond fish and cleared posts on four plans. Check guest movement past the garden during a house rebuild.
- **28 · House Pets** — Enter and Escape worked in the focused pet field. Repeat with a remote keyboard, guest and alternate input device and check the saved name at the next harbor.
- **29 · Harbor Restaurant** — Repeat the local two-cook service through live Steam. Compare expiration, the confirmation price, the two remaining specimens and the payout after reconnect.
- **30 · Harbor Restoration** — All three stages of both restoration sites were checked in four homes, including stale tickets and blocked writes. Verify a live guest sees completion across a dock transition.
- **31 · Personal Diving Locker** — Local camera and visitor checks cover all four homes, locker doors, optic previews and walking away. The 18 legacy fish survived the upgrade and both side paths stayed clear. Repeat on two PCs.
- **32 · Weather Station** — Fog, winter override, midnight, a held sun during a storm, pack ice and returning to the natural schedule passed locally. Compare remote clocks after a delayed weather update.
- **73 · Aquarium Fish Breeding** — The local test rejected a previous keeper, wrong seat and busy save, then confirmed one persisted hatch after reconnects. Repeat across two Steam accounts.
- **74 · Dynamic Fish Economy** — Duplicate fish, old saves without specimen IDs, a backwards clock and stale price confirmations have local tests. Repeat a live two-account sale and verify quotas after reconnect.

### D · Living ocean (8)

- **14 · The Red Tide** — Four seasonal routes, placement, target selection, a net catch and persistence of the 40% bonus passed locally. Follow a spontaneous event to a guest sale on two PCs. Compare both wallets and confirm an ordinary fish keeps its normal value.
- **41 · Permanent Ocean Changes** — A guest held the fracture until clear. After profile reload a controller traversed the arch both ways. Repeat across a cold host restart with an independently controlled visitor.
- **42 · Seasonal Ecosystems** — Encoded late-join snapshots and live seasonal changes passed including rail ice and thaw. Check storm return and a delayed clock on a remote connection.
- **43 · Living Coral Reefs** — A full normal-speed cycle produced four catchable species. Check ordinary sightings and performance across several seeds and graphics levels. Measure frame cost on target hardware without editor captures.
- **44 · Ocean Cleanup** — Verified all eight saved delivery combinations and guest departure with a net in the loopback game. Repeat an interrupted delivery, an invitation and a host restart over Steam.
- **46 · Underwater Whirlpools** — A local driver change, anchored and drifting states, launch steering, rescue and outward swim passed. Repeat with live remote helms, latency and independently moving divers.
- **47 · Frozen Ocean Regions** — Automatic sheet placement, late join, ascent under solid ice, surfacing through a marked hole and thaw passed at selected clock positions. Check a whole winter with a crew.
- **48 · Blood Moon** — Tested entry, storm interruption, dawn cutoff and normal predators at daybreak. Observe one spontaneous event from dusk to dawn without adjusting the clock.

### E · Horror and mysteries (15)

- **9 · The Deep Knock** — Check stereo direction, caption timing, comfort and quiet-mode suppression with headphones.
- **10 · The Following Shadow** — Verify at different vessel speeds.
- **11 · The Lure** — Observe natural encounters and check that menus, inspections and sonar distinguish the lure from quest objects.
- **12 · The Empty Suit** — Review the passage from both ends and check movement interpolation with two independent observers.
- **13 · Parasitic Creatures** — Inspect glove contact in Steam.
- **15 · Sudden Silence** — Verify in-headset loudness with live crew.
- **16 · False Lighthouse** — Confirm the misleading light and water reflection remain legible from every hull.
- **49 · The Extra Diver** — Verify triggers and mounting across the fleet.
- **50 · Something Attached** — Test grip, access and sound on larger hulls.
- **51 · The Breathing Cave** — Verify with multiple live bodies and low air.
- **52 · Helmet Hallucinations** — Play a real low-air episode through recovery. Check headset levels and confirm effects stop when safe.
- **53 · The Doppelgänger Boat** — Check the remaining hull silhouettes with a live crew in fog and changing light.
- **54 · The Collector** — Watch a natural pickup and nest return with a guest. Check the recovery timer when the original owner leaves.
- **55 · The Watching Reef** — Check the fourth pupil at different screen sizes and lighting settings.
- **56 · The Last Photograph** — Have two Steam players recover Gannet 08, Petrel 12 and Morrow 17 in different orders. Check personal saves, legibility and the final reveal after rejoining.

### F · Crew activities (15)

- **17 · Diver Basketball** — Play a round with a live guest. Compare the fish trajectory, basket, scoring and results on both displays.
- **18 · Buddy Swimming** — Verify under packet loss.
- **19 · Rock Paper Scissors** — Check animated scissor pose on both clients.
- **20 · Underwater Racing** — Check the custom routes with two swimmers under latency.
- **21 · Shared Oxygen** — Test passing into pressure chambers.
- **22 · Crew Portraits** — Check permission changes, the shutter, desk and postcard images with two players looking at separate screens.
- **23 · Diving Competitions** — Confirm ties with live players on each dock size.
- **24 · Team Fishing Streaks** — Exercise live net and real account saves.
- **57 · Diving Buddies** — Follow the buddy across boat and transport changes. Check separation, rejoin and latency.
- **58 · Shared Cargo Recovery** — Recover the same load with separate boats. Disconnect one diver during a contested handoff and check who retains the item.
- **59 · Crew Roles** — Take, release and change duties on independent clients. Verify their effects after reconnect.
- **60 · Rescue Compensation** — Test complete carry and winch rescues on independent clients.
- **62 · Underwater Hide-And-Seek** — Recheck late joins, HUD and all weather.
- **63 · Crew Expedition Voting** — Test a rejoining voter and a second boat with a different vote. Keep each crew’s choice separate.
- **64 · Emergency Lifeboat** — Verify controls in two actual clients and rough weather.

### G · Destinations and vehicles (8)

- **65 · Floating Civilization** — Check heavy waves, docking and crowds.
- **66 · Black Market Submarine** — Validate true last-item contention and approach/departure in a live crew.
- **67 · Abandoned Oil Rig** — Compare the cable and wind on headphones during simultaneous climbs with a live crew.
- **68 · Underwater Train System** — Join a moving trip late. Check exits, fog and lighting on low graphics settings.
- **69 · Personal Submarine** — Check tight navigation, damage recovery and Steam.
- **70 · Sunken Airport** — Inspect approaches on more seeds and measure performance on lower-end hardware.
- **71 · Ancient Underwater Civilization** — Test old Siren saves and guest chart sync.
- **72 · The Bottomless Pit** — Check rescue under lag and fog at other quality levels.

### H · Endgame and progression (8)

- **39 · Equipment Specializations** — Check full equipment combinations.
- **40 · Deep Current Headquarters** — Check visitors in networked play.
- **75 · Player Reputation** — Test visiting a promoted Steam host.
- **76 · Expedition Insurance** — Check disconnect close to deadline.
- **77 · Legendary Equipment** — Review shelf and remote rig.
- **78 · Extraction Expeditions** — Check concurrent crews and clock skew.
- **79 · Community Expeditions** — Verify contributions and single payouts on live crew accounts. Global progress depends on an optional trusted service.
- **80 · The Ocean Has A Secret** — Review the Story screening, skip, replay and final performances. Confirm other modes stay separate.

### 11 · Charts and voyages (10)

- **81 · Dad’s Half Of The Map** — Verify that each visited site and chosen route changes the note on the next trip. Check the non-Story byline.
- **82 · Through The Ring** — Check with actual boat controls and a second account.
- **83 · Claim The Fourth Stop** — Place and change stations and reserves on different terrain. Confirm guest visibility and retained buildings.
- **84 · A Map With Two Futures** — Follow both ferry directions in a storm. Rejoin with cargo still aboard and compare signatures on two machines.
- **85 · Find The Place From Memory** — Check additional FOVs.
- **86 · A Voyage In A Matchbox** — Verify timing of all six sequences for a guest and confirm the intended scene after reloading.
- **87 · The Thing We Left Behind** — Check additional seabeds.
- **88 · Survey The Blank Between Dives** — Confirm clearance in additional worlds.
- **89 · Follow The Same Storm Home** — Verify natural weather transitions and latency.
- **90 · A Sea Worth Naming** — Verify remote visitor reporting.

### 12 · Building and engineering (10)

- **91 · Sink Your Own Shipwreck** — Compare visitor and server position across every roll and gap after flooding. Check the floating phase and recovery if another diver occupies a bay.
- **92 · The Current Workshop** — Verify at low graphics settings.
- **93 · The Underwater Cable Railway** — Test sustained play and network delay.
- **94 · Machines That Work Both Ways** — Test the clutch, loaded wheel and shutter under live latency. Review how reversing the current affects the mechanism.
- **95 · Build With Light** — Check visitors aboard.
- **96 · A Reef You Can Walk Through** — Walk and swim through rotated arches, stairs and a mature tunnel on varied beds. Check headroom on both machines.
- **97 · The Floating Dry Dock** — Check the gauges with a controller.
- **98 · A Living Circuit Board** — Compare visitor latency.
- **99 · The Glass Mile** — Check exits with a second player.
- **100 · Bottle An Entire Build** — Exchange plans on different devices and inspect placement, editing rights and access after a restart.

### 13 · Fishing (10)

- **101 · The Perfect Scoop** — Test sweep timing, net sound and ordinary catches on a guest, including a full pack.
- **102 · Herd The Silver Wall** — Compare school movement and the shade-sail fork on two screens, including diver pressure and photography.
- **103 · Tie A Lure From The Dive** — Check all hull cameras in motion.
- **104 · The Fish That Remembers You** — Check that another player can read the recognition behavior without acquiring the first diver’s history.
- **105 · The Underwater Tracking Hunt** — Confirm a visiting diver can follow both fresh and false trails through to the actual emergence.
- **106 · Thread The Cast** — Check hand control on slow machines.
- **107 · The Hitchhiker** — Play through shell transfer and host tracking with different net weaves and a guest.
- **108 · The Shell Game** — Check latency and photo timing.
- **109 · Wake Fishing** — Check guest helm movement at sea.
- **110 · Bring Home The Set** — Build complete exhibits from ordinary catches. Verify missing shapes, eligibility and visitor views after reload.

### 14 · Wildlife and aquariums (10)

- **111 · The Family That Came Back** — Verify distant approaches with a second observer.
- **112 · A Giant With A Name** — Check longer routes beyond the reserve.
- **113 · Borrow A Cleaner’s Job** — Check timing in poor visibility and with another observer.
- **114 · Build A Migration Corridor** — Watch the school choose both forks through natural growth and a predator crossing. Compare counts with a guest.
- **115 · The Octopus Next Door** — Test different octopus preferences, puzzle memory and a return visit. Keep player trading excluded.
- **116 · The Two-Reef Experiment** — Compare both players’ predictions, interventions and observed visits at the two reefs.
- **117 · The Night Shift In Your Tank** — Walk around the occupied tank at each home tier. Compare the visitor’s normal light with the keeper’s moonlight. Try different-sized sleepers.
- **118 · A Food Chain In Motion** — Check surface effects and the timing of each food-chain stage from a second boat.
- **119 · Carry A Garden On A Shell** — Test the full voyage loop and camera on each shore.
- **120 · The Rewilding Rehearsal** — Check every species on a real release.

### 15 · Boats and piloting (10)

- **121 · Glide The Thermocline** — Check a complete wreck run and guest prediction.
- **122 · A Different Deck For Every Job** — Check the work decks and guest use across the fleet.
- **123 · Dead Reckoning** — Check the instruments on a rolling deck with a second crew.
- **124 · Ride The Breaker** — Check a full unpowered chain against moving waves.
- **125 · The Impossible Tow** — Check second launch access and loaded handling.
- **126 · Pocket Pilot** — Verify hand steering and low-speed stop with a guest.
- **127 · The Harbor Pilot’s Book** — Sail the buoy route on different actual hulls. Verify deep and overhead clearance and delivery controls.
- **128 · Dive Bell Pendulum** — Test actual bell docking.
- **129 · Find The River In The Sea** — Repeat the drifter and field cast with different crews, currents and biomes. Test late arrival at the capsule.
- **130 · The Fleet Relay** — Playtest clarity in storms.

### 16 · Mysteries (10)

- **131 · The Wreck In The Wrong Order** — Check visibility in low water settings.
- **132 · The Tide Pool That Shows Tomorrow** — Visit the nursery in each outcome from ordinary progression. Reload with another crew member and compare the case records.
- **133 · The Light That Learns** — Test automatic lamp overrides and network timing in water.
- **134 · The Anchor That Won’T Touch Bottom** — Check operation at the darkest depth on other displays.
- **135 · A Room That Listens To Weight** — Swim under both sides while a teammate changes the weights. Test reset under latency and check footing and prompts at different tides.
- **136 · Wreck Investigators** — Test the shared chart.
- **137 · The Vanishing Color** — Have a player solve the ribs and tilts without color in reduced effects mode and poor visibility.
- **138 · Something Borrowed Your Route** — Follow a saved trace across sessions. Check marker order, withdrawal and deletion.
- **139 · The Cathedral Of Silt** — Review the approach from multiple viewing heights.
- **140 · Choose What Stays Unexplained** — Verify both aftermaths, evidence and reopening the case on a later visit.

### 17 · Harbor activities (10)

- **141 · The Harbor Newspaper** — Print a new issue with a real album picture. Compare the next visitor’s courier and repeated deliveries in remote play.
- **142 · Open Your Own Chandlery** — Verify the visitor readout at an occupied counter.
- **143 · The Glassblower’s Bench** — Test against different resolutions and graphics settings.
- **144 · A Dinner With A Story** — Review visitor reactions and timing with another player.
- **145 · Build A Working Scale Harbor** — Test further with a second account.
- **146 · The Traveling Exhibition** — Visit all three piers in rough weather with a remote spectator. Check the stored souvenir display after a cold restart.
- **147 · Paint With A Living Palette** — Testing on a second account remains.
- **148 · The Island Regatta Of Lanterns** — Check reflections from the balcony later.
- **149 · A Home For The Crew** — Tested archive, reconnect with real guests pending.
- **150 · The Cabinet Of Impossible Repairs** — Check storm and late-join views.

### 18 · Crew games (10)

- **151 · A Course In A Bottle** — Run the delivered course with clocks out of sync. Confirm the stamps, finish order and results.
- **152 · Borrow My Wreck** — Test a real visitor changing seats and declining a recording.
- **153 · The Two Ends Of The Periscope** — Verify real guest perspective.
- **154 · Practical Hauntings** — Test consent, opting out and the optional fourth diver from two machines on a qualifying seed. Check reduced horror controls.
- **155 · The Long Exposure** — Verify real guest withdrawal.
- **156 · Deck Under Pressure** — Run the seven leaks with a live crew. Compare tilt, tools, deadlines and supply counts during handoffs.
- **157 · The Silent Salvage Auction** — Test hidden bids and building from the winning parts with a live crew. Check reset and keep the tokens temporary.
- **158 · Pass The Expedition** — Verify timing with people joining mid-round.
- **159 · One Captain, Six Plans** — Test secret submissions, guest selection and sailing the result with two Steam accounts.
- **160 · The Great Escape Hatch** — Verify guest handoff during the countdown.

### 19 · Endless mode (10)

- **161 · The Dive You Almost Made** — Gather natural low-air returns. Replay the alternative route and verify that ordinary inventory and records stay intact.
- **162 · Shipwreck Start** — Review camera and navigation with new players.
- **163 · The Captain’s Draft** — Balance the sailing draft across long runs. Verify the rescue and retries on each controller layout.
- **164 · A World With One Strange Law** — Test a saved law across voyages and independent visitors, including Kelp arch studies and wake fishing. Try the permit instrument, school, wreck and field cast together. Continue testing possible uses outside those activities.
- **165 · Retire A Boat Into Legend** — Visit a Steam host’s retired boat. Complete the training run and check that the replica gives no duplicate ownership.
- **166 · The Shallow-Water Endgame** — Check visibility across water quality settings.
- **167 · The Hand You Deal Yourself** — Check rule combinations against late-game hulls and remote crews, including a failed gate and a completed rescue.
- **168 · A New World From An Old Photograph** — Create a new world from a real account postcard. Test lobby creation, cancellation, missing images and slot protection.
- **169 · The Unfinished Atlas** — Complete the joined survey with visitors. Bind the volume, reopen it after a restart and compare each chart.
- **170 · A Challenge That Answers Your Solution** — Revisit a saved course with another diver after changing law. Review difficulty of each lift, escort and kelp variant.

### 20 · Expansion campaigns (10)

- **171 · The Walking Harbor · $19.99** — Take the three leg frames through varied terrain, verify town editing and the guest winch on a live crew. Review passenger variety and the scale of town stops.
- **172 · Wild Hearts Of The Deep · $14.99** — Verify the linked migration on two computers and review the illustrated pages at different display sizes. Test the sea garden shortcut after a cold restart.
- **173 · Above The Storm · $17.99** — Compare the dawn forecast with the flying conditions on an independent visitor. Check all nine rig recoveries, storm returns and the amount of unique flying space in the region.
- **174 · The City At Two Tides · $19.99** — Review both periods of the city, resident routes and all timeline branches on a remote crew. Check owner replacement and visitor proposals with independent saves.
- **175 · The Leviathan Within · $14.99** — Try each animal’s response sequence and all three probe fittings with a visitor. Check the new exit during a dive, a failed escort and a resumed save. Review the scale and variety of the interiors.
- **176 · Lantern Keepers · $12.99** — Repeat survivor reconstructions across all stations. Verify aid recall, diver handoff and signal timing over the network. Review the variety of the human encounters.
- **177 · Saltglass Grand Oceanarium · $19.99** — Walk the child-height care routes with a guest. Test permissions, saved layouts and visibility in all nine wings. Review how well the wings connect and the size of the public space.
- **178 · The Breaker’s Yard · $14.99** — Test the protected seam and buyer premium with separate crew members. Check queued cuts, crane use, sculpture delivery and the scale of the retired liners.
- **179 · Deep Current Pictures · $12.99** — Review screening timing over Steam. Try the live suit while moving the camera, leave mid-cut, unplug a visitor and return to the production from a second computer.
- **180 · The Midnight Express · $17.99** — Test bypasses, gangway navigation and incidents with different crew sizes. Review the travel experience, support car fit and overnight routes across the network.

[Progress and local results](../../UNCHARTED_DEPTHS_PROGRESS.md) · [Full brief](BelowTheSurface_180_Features.txt) · [Controls](PLAYTEST.md) · [Validation](VALIDATION.md)
