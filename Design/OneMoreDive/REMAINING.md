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
- **16 · False Lighthouse** — On 18 playable hulls the false beacon had a pulse, lingering reflection and a clear descent. Repeat at sea during a storm and compare a guest’s view from the stern.
- **49 · The Extra Diver** — The false count appeared and recovered on all 18 playable hulls. Repeat with people joining and leaving while the counter changes.
- **50 · Something Attached** — The shell stayed on the starboard mounting during the roll test on all 18 playable hulls. Check glove reach and sound with another player on a moving deck.
- **51 · The Breathing Cave** — Verify with multiple live bodies and low air.
- **52 · Helmet Hallucinations** — Play a real low-air episode through recovery. Check headset levels and confirm effects stop when safe.
- **53 · The Doppelgänger Boat** — Eleven hulls used to leave rigging above water. All 18 now submerge in the refit test. Try the encounter in live fog from two vessels with different liveries.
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
- **57 · Diving Buddies** — Local checks cover steering under tension and breaking the line before pressure transfer. Retest while a partner disconnects in strong current.
- **58 · Shared Cargo Recovery** — Recover the same load with separate boats. Disconnect one diver during a contested handoff and check who retains the item.
- **59 · Crew Roles** — Take, release and change duties on independent clients. Verify their effects after reconnect.
- **60 · Rescue Compensation** — A late rescue tick now rejects a replacement helper on the same seat. Repeat a genuine rescue under packet loss.
- **62 · Underwater Hide-And-Seek** — Recheck late joins, HUD and all weather.
- **63 · Crew Expedition Voting** — Test a rejoining voter and a second boat with a different vote. Keep each crew’s choice separate.
- **64 · Emergency Lifeboat** — The skiff rejects delayed relaunches and a replacement helm locally. Repeat a lifeboat transfer in a live crew.

### G · Destinations and vehicles (8)

- **65 · Floating Civilization** — Check heavy waves, docking and crowds.
- **66 · Black Market Submarine** — Simultaneous last-unit purchases and a departed merchant on a clock rollback passed locally. Recheck with independent buyers on separate machines.
- **67 · Abandoned Oil Rig** — Four supports reach the bed on a deep local shelf. Visit more seabeds and review the rig at a distance and from below.
- **68 · Underwater Train System** — A two-punch register can reopen the flooded grille after an interrupted save without another reward. Check the clock, return route and lighting with a late visitor on low settings.
- **69 · Personal Submarine** — A new diver receives the cradle state. Local checks release a distant passenger on lost signal and reject an earlier pose after docking. Repeat with real connection loss.
- **70 · Sunken Airport** — The pinned route enters the broken rear of the cabin. Check cabin and cockpit access with another diver on several seeds.
- **71 · Ancient Underwater Civilization** — Local checks cover borrowed rubbings, old charts, guardian eligibility and reopened chests. Verify that crew clearance stays personal after a live reconnect.
- **72 · The Bottomless Pit** — Low-air guidance now respects the suit limit. Check the route at the pressure boundary during a real rescue.

### H · Endgame and progression (8)

- **39 · Equipment Specializations** — Interrupted specialty writes restored the original profile and receipt in the local test. Check full equipment combinations.
- **40 · Deep Current Headquarters** — Check visitors in networked play.
- **75 · Player Reputation** — Local tests paid a rank once after two failed writes. Test the promotion screen with both crew members present.
- **76 · Expedition Insurance** — The isolated save test covers premiums, duplicate seals, an interrupted recovery and a single insured loss. Test process termination during settlement and reload on another PC.
- **77 · Legendary Equipment** — The Starling fitting survived interrupted local saves. Try every coil on a moving boat in poor visibility.
- **78 · Extraction Expeditions** — Check concurrent crews and clock skew.
- **79 · Community Expeditions** — A retry pays the stipend and research together. Recheck the objective with a new captain and one crew member rejoining.
- **80 · The Ocean Has A Secret** — Review the Story screening, skip, replay and final performances. Confirm other modes stay separate.

### 11 · Charts and voyages (10)

- **81 · Dad’s Half Of The Map** — Verify that each visited site and chosen route changes the note on the next trip. Check the non-Story byline.
- **82 · Through The Ring** — Check with actual boat controls and a second account.
- **83 · Claim The Fourth Stop** — Place and change stations and reserves on different terrain. Confirm guest visibility and retained buildings.
- **84 · A Map With Two Futures** — The ferry retained its crossing and unsigned load on a new clock. Test arrival and signing over a delayed link.
- **85 · Find The Place From Memory** — Check additional FOVs.
- **86 · A Voyage In A Matchbox** — Verify timing of all six sequences for a guest and confirm the intended scene after reloading.
- **87 · The Thing We Left Behind** — Check additional seabeds.
- **88 · Survey The Blank Between Dives** — Confirm clearance in additional worlds.
- **89 · Follow The Same Storm Home** — A matching serial from another world no longer qualifies. Follow the same storm through a live shared return.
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
- **99 · The Glass Mile** — Two local controllers crossed both switchbacks and left from opposite ends. Repeat on separate machines at different frame rates.
- **100 · Bottle An Entire Build** — Exchange plans on different devices and inspect placement, editing rights and access after a restart.

### 13 · Fishing (10)

- **101 · The Perfect Scoop** — Test sweep timing, net sound and ordinary catches on a guest, including a full pack.
- **102 · Herd The Silver Wall** — Compare school movement and the shade-sail fork on two screens, including diver pressure and photography.
- **103 · Tie A Lure From The Dive** — Check all hull cameras in motion.
- **104 · The Fish That Remembers You** — The local check distinguishes another diver’s near miss. Have both divers try the same fish again after leaving the area.
- **105 · The Underwater Tracking Hunt** — Confirm a visiting diver can follow both fresh and false trails through to the actual emergence.
- **106 · Thread The Cast** — Check hand control on slow machines.
- **107 · The Hitchhiker** — A stale passenger can be replaced locally. Verify handoff on a moving rim with a second diver.
- **108 · The Shell Game** — Check latency and photo timing.
- **109 · Wake Fishing** — Check guest helm movement at sea.
- **110 · Bring Home The Set** — Only displayed fish count toward gallery eligibility. Compare an older overfilled collection on two accounts after moving a fish.

### 14 · Wildlife and aquariums (10)

- **111 · The Family That Came Back** — An interrupted founder release restores the individual and its nursery. Check a new family through a live season change.
- **112 · A Giant With A Name** — Check longer routes beyond the reserve.
- **113 · Borrow A Cleaner’s Job** — Check timing in poor visibility and with another observer.
- **114 · Build A Migration Corridor** — Watch the school choose both forks through natural growth and a predator crossing. Compare counts with a guest.
- **115 · The Octopus Next Door** — Test different octopus preferences, puzzle memory and a return visit. Keep player trading excluded.
- **116 · The Two-Reef Experiment** — The visitor’s early left or right prediction survives a snapshot. Test the first 4.8 seconds together and let a second visitor arrive late.
- **117 · The Night Shift In Your Tank** — Walk around the occupied tank at each home tier. Compare the visitor’s normal light with the keeper’s moonlight. Try different-sized sleepers.
- **118 · A Food Chain In Motion** — Check surface effects and the timing of each food-chain stage from a second boat.
- **119 · Carry A Garden On A Shell** — Test the full voyage loop and camera on each shore.
- **120 · The Rewilding Rehearsal** — A live rehearsal keeps the animal and plan intact. Check the eventual release and return visit in another crew’s world.

### 15 · Boats and piloting (10)

- **121 · Glide The Thermocline** — Check a complete wreck run and guest prediction.
- **122 · A Different Deck For Every Job** — Check the work decks and guest use across the fleet.
- **123 · Dead Reckoning** — Check the instruments on a rolling deck with a second crew.
- **124 · Ride The Breaker** — Braking cancels the stored push and releasing the brake leaves it cancelled. Try rapid inputs with network delay.
- **125 · The Impossible Tow** — A stale or distant tender cannot help the tow. Repeat with two live hulls at the limits of the assist radius.
- **126 · Pocket Pilot** — The radio model and control state clear on disconnect in the local test. Verify the steering response with a controller and delayed packets.
- **127 · The Harbor Pilot’s Book** — Sail the buoy route on different actual hulls. Verify deep and overhead clearance and delivery controls.
- **128 · Dive Bell Pendulum** — Test actual bell docking.
- **129 · Find The River In The Sea** — Dry-head readouts, a raft and a late capsule pickup passed locally. Try other currents, equipment and biomes.
- **130 · The Fleet Relay** — Playtest clarity in storms.

### 16 · Mysteries (10)

- **131 · The Wreck In The Wrong Order** — Check visibility in low water settings.
- **132 · The Tide Pool That Shows Tomorrow** — Visit the nursery in each outcome from ordinary progression. Reload with another crew member and compare the case records.
- **133 · The Light That Learns** — All eight rhythms survived a reload. Check sound direction and the repeat window on headphones with another diver.
- **134 · The Anchor That Won’T Touch Bottom** — Check operation at the darkest depth on other displays.
- **135 · A Room That Listens To Weight** — Swim under both sides while a teammate changes the weights. Test reset under latency and check footing and prompts at different tides.
- **136 · Wreck Investigators** — Test the shared chart.
- **137 · The Vanishing Color** — Have a player solve the ribs and tilts without color in reduced effects mode and poor visibility.
- **138 · Something Borrowed Your Route** — The local test followed the same markers after a saved turn and erased the trail on withdrawal. Check privacy from another account.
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
- **148 · The Island Regatta Of Lanterns** — Tested 27 patterns at all four lodge tiers in a gale. A local visitor saw the compass and kept a separate collection. Check the full launch, recovery and reflections in a storm on two machines with delayed packets.
- **149 · A Home For The Crew** — Tested archive, reconnect with real guests pending.
- **150 · The Cabinet Of Impossible Repairs** — Check storm and late-join views.

### 18 · Crew games (10)

- **151 · A Course In A Bottle** — Run the delivered course with clocks out of sync. Confirm the stamps, finish order and results.
- **152 · Borrow My Wreck** — Test a real visitor changing seats and declining a recording.
- **153 · The Two Ends Of The Periscope** — Verify real guest perspective.
- **154 · Practical Hauntings** — Test consent, opting out and the optional fourth diver from two machines on a qualifying seed. Check reduced horror controls.
- **155 · The Long Exposure** — Withdrawing consent clears a timed portrait. Test revocation and seat reuse with live guests while the exposure is running.
- **156 · Deck Under Pressure** — Run the seven leaks with a live crew. Compare tilt, tools, deadlines and supply counts during handoffs.
- **157 · The Silent Salvage Auction** — Tie priority rotated through three lots in the local test. Check concurrent offers during a delayed auction.
- **158 · Pass The Expedition** — Verify timing with people joining mid-round.
- **159 · One Captain, Six Plans** — A practice chart cannot erase the captain’s course or records. Verify the six sealed choices after a live captain change.
- **160 · The Great Escape Hatch** — Verify guest handoff during the countdown.

### 19 · Endless mode (10)

- **161 · The Dive You Almost Made** — Gather natural low-air returns. Replay the alternative route and verify that ordinary inventory and records stay intact.
- **162 · Shipwreck Start** — The local test built the beacon before launching and compared the skiff and shore record. Review the route with a first-time player.
- **163 · The Captain’s Draft** — Balance the sailing draft across long runs. Verify the rescue and retries on each controller layout.
- **164 · A World With One Strange Law** — Test a saved law across voyages and independent visitors, including Kelp arch studies and wake fishing. Try the permit instrument, school, wreck and field cast together. Continue testing possible uses outside those activities.
- **165 · Retire A Boat Into Legend** — Visit a Steam host’s retired boat. Complete the training run and check that the replica gives no duplicate ownership.
- **166 · The Shallow-Water Endgame** — Check visibility across water quality settings.
- **167 · The Hand You Deal Yourself** — Check rule combinations against late-game hulls and remote crews, including a failed gate and a completed rescue.
- **168 · A New World From An Old Photograph** — An ordinary lap preserves the last postcard bay. Revisit a long-lived save across different devices.
- **169 · The Unfinished Atlas** — Complete the joined survey with visitors. Bind the volume, reopen it after a restart and compare each chart.
- **170 · A Challenge That Answers Your Solution** — The last crossing and favorite both recovered after a failed write. Compare replay difficulty with a second player.

### 20 · Expansion campaigns (10)

- **171 · The Walking Harbor · $19.99** — Take the three leg frames through varied terrain, verify town editing and the guest winch on a live crew. Review passenger variety and the scale of town stops. Row for a rival, recall halfway and compare the next crossing after each of the six rescues.
- **172 · Wild Hearts Of The Deep · $14.99** — Verify the linked migration on two computers and review the illustrated pages at different display sizes. Test the sea garden shortcut after a cold restart. Compare the six ledge and escort paths. Check the return migration after reconnecting.
- **173 · Above The Storm · $17.99** — Compare the dawn forecast with the flying conditions on an independent visitor. Check all nine rig recoveries, storm returns and the amount of unique flying space in the region. Read all three lights in the rain at low brightness. Verify dusk departures, signals and cutting free.
- **174 · The City At Two Tides · $19.99** — Review both periods of the city, resident routes and all timeline branches on a remote crew. Check owner replacement and visitor proposals with independent saves. Check which pilot survives a rewind, a branch switch and an interruption at the last bell.
- **175 · The Leviathan Within · $14.99** — Try each animal’s response sequence and all three probe fittings with a visitor. Check the new exit during a dive, a failed escort and a resumed save. Review the scale and variety of the interiors. Check the starred escort ring with each host species and compare safe return with abandoning the route.
- **176 · Lantern Keepers · $12.99** — Repeat survivor reconstructions across all stations. Verify aid recall, diver handoff and signal timing over the network. Review the variety of the human encounters. Verify the convoy order on a remote deck in fog, with color cues disabled where available.
- **177 · Saltglass Grand Oceanarium · $19.99** — Walk the child-height care routes with a guest. Test permissions, saved layouts and visibility in all nine wings. Review how well the wings connect and the size of the public space. Compare the upper lift and child-height views in all nine wings. Check both interventions on a visitor connection.
- **178 · The Breaker’s Yard · $14.99** — Test the protected seam and buyer premium with separate crew members. Check queued cuts, crane use, sculpture delivery and the scale of the retired liners. Test release, lowering and clamping with a second crane operator across all nine buyer and liner cases.
- **179 · Deep Current Pictures · $12.99** — Review screening timing over Steam. Try the live suit while moving the camera, leave mid-cut, unplug a visitor and return to the production from a second computer. Review caption timing, shot order and silhouette contrast on an independent screening client.
- **180 · The Midnight Express · $17.99** — Test bypasses, gangway navigation and incidents with different crew sizes. Review the travel experience, support car fit and overnight routes across the network. Test both mail handoffs on the late run and reconnect with the parcel in transit.

[Progress and local results](../../UNCHARTED_DEPTHS_PROGRESS.md) · [Full brief](BelowTheSurface_180_Features.txt) · [Controls](PLAYTEST.md) · [Validation](VALIDATION.md)
