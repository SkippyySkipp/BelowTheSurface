# Marine discovery

## Harbor controls

Competitive players keep their own named islands. Other modes use one lodge for the crew. The established plot stays in place until the owner leaves. Fish, upgrades and wallets are still owned by the character who saved them. Visiting a lodge never grants the owner's purchase or retrieval permissions. Tap K on deck for **Go to House** or hold K for the direct route. Open **Upgrade boat** at the desk or inside the house when your fishing boat is moored. It opens the normal hull preview. The host validates the berth, player position, price and current hull.

## Phase 1 · Housing and aquariums

The starter lodge, Pavilion, Manor and Estate use the existing house models, aquarium layouts and boat materials. There are 6 slots in the starter tank, 18 with the annexes, then 25, 50 and 100. Existing market transfers and tank retrieval retain the actual catch. InventorySlot, BoatPrefab and FishingProfile.Harbor add a persistent specimen ID and migrate earlier exhibit records. CoopSession.HarborArt varies swim effort and tail cadence inside the existing swimming lanes. No new prefabs, texture sheets, character rigs or house meshes were required. The movement loop stays linear in the number of visible fish.

HarborCheck, CompetitiveCheck, HousingCheck and MarineCheck exercise shared arrivals, late joins, independent Competitive plots, disconnection, deposits, sales, UI buttons, old IDs and repeat refit requests. These use local actors. A dedicated server with a remote Steam client still needs a live session check.

## Phase 2 · Sponsorship and research

[Research desk](Review/House2Laboratory.png) · [Marine Lab](Review/HouseMarine.png) · [Upgrade preview](Review/HouseDeskPlan.png)

Open **Marine lab** from the desk. Only live exhibits earn sponsorships. The lab shows the leading exhibit, the cash available, the bank limit, the estimated time to fill it and the points earned per hour. Collect at home, study each real specimen once and spend RP on the research tree. Neither journal replicas nor fish waiting in storage contribute. The host settles elapsed time in batches. A rate ceiling, offline cap and bank limit control passive earnings. The balance tables are in [MarineRules.json](../../Assets/BelowTheSurface/Resources/Haven/MarineRules.json). The hourly ceiling is independent of the bank limit. For example, a full offline interval with the starter lodge can add at most $75. The Pavilion costs $5,000.

| House | Upgrade price | Display slots | Hourly ceiling | Bank limit | Offline limit | Predator tanks | Nursery slots |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Dock Lodge | Starter | 6 or 18 | $75 | $125 | 1 h | 0 | 0 |
| Harbor Pavilion | $5,000 | 25 | $190 | $420 | 2 h | 0 | 0 |
| Captain’s Manor | $25,000 | 50 | $400 | $1,100 | 3 h | 1 | 1 |
| Grand Harbor Estate | $100,000 | 100 | $740 | $2,400 | 4 h | 2 | 2 |

FishingProfile.Marine, CoopSession.Harbor, CoopSession.HarborMenu, Log.uxml and Log.uss drive the saved laboratory and menu. PlayerVitals, BoatTestPlayer, DiveInteraction and CoopSession.GuardianAttack apply bonuses. The desk in levels 2–4 uses MarineStudy.fbx, built with Blender from marine.py and harbor.py. The brass magnifier, chart, specimen cards and vials reuse the existing Saltglass shaders and UV atlases. This is static dressing with no new animation or separate prefab. MarineCheck covered duplicate payouts, replicas, time rollback, offline and storage limits, prerequisites, research caps, suit depth and upgrade preservation. Settlement runs at 30-second intervals and on affected transactions. Offline time relies on the hosting machine's clock.

## Phase 3 · Abandoned nets and recovery

[Trapped specimen](Review/House2Ghost.png) · [After cutting](Review/House2Escape.png) · [Equipment roll](Review/House2Mesh.png)

CoopSession.GhostNets and CoopSession.Tools add one active encounter to the host's dive snapshot. Approach with the knife and use the normal slash twice. A rescued fish swims away unless scooped. The other site carries a limited-use roll. Successful scoops use the existing FishSchool sweep and still require available space, species eligibility and physical fish. The inventory and first-person visuals show the boost while active. Condition affects value and healing in the tank. The restored fish keeps its ID.

The Blender generator produces MarinePort, MarineStarboard, MarineRoll and four fitted MarineBraid accessories. These reuse the wood, rope and net atlases. StormVeins.hlsl and CatchAppearance add discolored scales and fin changes. The trawl uses scripted slack, a tail struggle, escape movement and the existing knife action. The short Sever effect comes from cut_sound.py. There are no per-strand rigid bodies or separate prefabs. MarineCheck verified two cuts, repeat requests, rescue credit, equipment recovery, durability and condition recovery. The render checks use a fixed underwater camera in Play Mode. Net deformation is animated by section.

## Phase 4 · Captures

[Transport line](Review/House2Harness.png) · [Restraint supply](Review/HouseMenuMarinePredators.png)

Dodge a blacktip, eel or angler's rush. Move within four metres of the exhausted predator, select a net and use E. Stay nearby until the line tightens. A second crew member can help. One restraint is supplied initially. Buy replacements at the desk. Board your own boat and go to Marine lab → Predators to choose sale or release. A house with a sanctuary can also take the landed animal for research.

CoopSession.Encounters and CoopSession.Capture extend the existing host state machine and use the game's skinned animals. The Blender MarineHarness uses the Saltglass atlas and a dynamic RescueLine. The new states change breathing, approach speed and restraint movement. No extra skeletons, animation clips or prefabs were imported. MarineCheck exercised a failed window, a solo capture, duplicate releases, cooperative restraint, helper disconnect, payment once and rejection before landing. The checks inject the encounter state and use the actual capture logic. They do not measure human dodge difficulty.

## Phase 5 · Facilities and habitats

[Habitat selection](Review/HouseMenuMarineHabitat.png) · [Advanced research table](Review/House4Microscope.png) · [Predator sanctuary](Review/HouseSanctuary.png)

The Pavilion adds a chart and habitat controls. The Manor opens the office workstation, one sanctuary and one nursery. The Estate adds a second slot for each and a rack of specimens. Use **E** at the microscope or enter **Marine lab → Habitat → View**. Guests at an upgraded house can view the resident’s sanctuary. Swapping habitats changes the backdrop and applies a 25% sponsor bonus to fish caught in that depth band. All fish can still be stored. The setting applies to the whole house. The observatory is a live 3D viewport, accessed through the lab. It occupies no walking space and uses one camera only while open.

CoopSession.Housing, CoopSession.HarborArt, CoopSession.Sanctuary and Saltglass.shader use the existing house layouts and glazing. Blender assets include MarineSanctuary, MarineGarden0–3, MarineScope and MarineVials. The game builds the curved pane, animates the resident and renders a 1280 × 560 view on demand. A visitor cannot move the owner’s specimens. No new house prefabs or baked animation clips. Tests covered the office interaction, occupancy limits, keeping a tow when full, unlocking the second tank and serializing both predators. This pass reuses the previously built Pavilion, Manor and Estate and the established material library. It does not add a separate walk-in annex.

## Phase 6 · Collections and breeding

[Parents in the nursery](Review/HouseNursery.png) · [Survey book](Review/HouseSurveys.png)

**Surveys** tracks four depth ranges, mutations, predators and conservation independently of current displays. Each completed survey pays once. The sponsor bonus stops at 15%. **Requests** offers replaceable goals without deadlines. The Manor and Estate can pair two different healthy or perfect wild specimens of the same eligible species in their preferred habitat. Exceptional and higher rarities are excluded. Parents cannot earn, be withdrawn or be used in another pair while in the nursery. They return to their displays after collection. Each can parent only once. Young fish can inherit a mutation or develop a new one. They cannot reproduce and are worth one fifth of the cheaper parent’s base value before condition modifiers. If the reserve is full, the young fish waits safely.

FishingProfile.Nursery, FishingProfile.Marine, CoopSession.HarborMenu and CoopSession.Sanctuary share the same saved specimens. Existing species meshes use patterned and emissive shader variations plus changes to fin shape in CatchAppearance. Two animated parents reuse the same chamber and a single viewing camera. No separate hatchling prefabs, texture sets or new skeletons. MarineCheck tested self-pairing, duplicate submissions, premature collection, parent locking, timed recovery, saved incubation, a single offspring, repeat breeding, survey payouts and request progression. Tests advance the host clock in the isolated game. Long-term income and mutation rarity still need player feedback.

## Phase 7 · Display and visiting

[An earned pearl at the desk](Review/House4Honor.png) · [Trophy requirements](Review/HouseMenuMarineTrophies.png) · [Six competitive houses](Review/House1Row.png) · [The bridge](Review/House1Crossing.png)

Choose **Marine lab → Trophies** to display a shell for a rescue or release, a tooth for capturing a predator, or a navigator’s star for a completed survey or request. Change or store the ornament at home. Earlier guardian relics, event prizes and decor purchases are preserved. Competitive visits use the existing labeled houses and bridges during the hosted voyage. Cooperative visitors share the planted lodge. At the shared writing desk, crew can buy a replacement line, collect their own research income or refit the moored boat. Individual studies and balances stay personal.

MarineHonor0–2 are static Blender meshes with turned bases, brass detailing and a shell, tooth or star. No animation clips or prefabs. CoopSession.Harbor, CoopSession.Housing, CoopSession.HarborArt and CoopSession.HarborMenu keep the selected ornament on the owner’s saved card. The art refreshes when the selection changes. MarineCheck tested placement, save, removal and invalid choices. CompetitiveCheck and HarborCheck used local divers to exercise the six-plot layout, one shared plot, visits, owner checks and returning after sailing. There is no always-on service.

## Phase 8 · Play Mode verification

[Go to House](Review/HousePassage.png) · [Desk and boat upgrades](Review/HouseMenuDesk.png) · [Hull shop](Review/HouseRefit.png) · [Research upgrades](Review/HouseMenuMarineResearch.png)

The controllers reuse Log.uxml, Log.uss and the existing boat shop. The twelve item portraits in [MarineCatalog](../../Assets/BelowTheSurface/Resources/Haven/MarineCatalog.png) were rendered from the game meshes with the catalog camera. To rebuild them run the gallery with both `-catalog` and `-labIcons`, then copy MarineCatalog.png to the Haven resources folder. FirstDive explains both return controls. FishingHUD, FishingProfile and FishingProfile.Equipment restrict home purchases to hulls and compatible hold expansions. Press K while ashore for the usual harbor controls. At sea the return prompt leaves the voyage active until the host accepts the request. The quick hold, bell, boarding, death and deck checks still apply.

The last art pass adjusts the exhausted predator’s roll, varies aquarium plant silhouettes, fits the desk marker above the trophy and keeps the refit button clear of the page controls. The salvage roll has higher odds around wrecks, deep water, active predators and storms. A host cooldown and the single live site bound the number of nets. The three grades last 15, 10 and 5 successful scoops, raising the normal catch limit by factors of 1.5, 2 and 3 respectively. The higher grades start at 20 m and 55 m. The lookup uses the existing discovery grid only when placing an encounter.

### Reproduction

Use an isolated project copy with a different company name and a scratch save. Copy the *Check.cs files here into its Assets directory. Open the project in Unity 6000.7.0f1 with graphics enabled. Run one batch process at a time with `-batchmode -diveStudy -executeMethod HousingCheck.Run`. Use no extra flag for housing, then one of `-neighbors`, `-collection`, `-menus` or `-marine`. Run `-restoreMarine` in a fresh process after `-marine` using the same copy. The receipt in Library identifies the temporary voyage. The harbor and tutorial suite uses `-executeMethod HarborCheck.Run`. The test scripts exit the Editor themselves. Use the Blender source in this folder with harbor.py, passing one build selector after `--` at a time. Selectors are `--marine`, `--optics`, `--habitats`, `--capture`, `--rescue` and `--honors`. Rebuild the four net accessories with ArtSource/Nets/build.py and `--salvage`.

The images are Unity Play Mode captures using seeded test profiles, positioned cameras and directed encounters. The UI captures use a panel render target. The tests model network ownership and disconnection using local actors and serialized messages. A separate Steam client, high latency, a dedicated server and a manual complete campaign were outside this test environment. The authored pieces are in-game meshes using the existing art library. No new high-poly sculpts, custom texture bakes for each piece or new motion-captured animation sets were produced.

### Latest results

992 Play Mode assertions passed across seven runs. The separate icon render is excluded from the count. Each test ran against the isolated OceanTest scene.

| Suite | Passed | Scope |
| --- | ---: | --- |
| HarborCheck | 390 | Travel, shared house, mooring and First Dive |
| HousingCheck | 233 | Upgrade gates, tours of all four levels, UI bounds, aquarium movement and migration |
| HousingCheck -neighbors | 73 | Six Competitive houses, names, bridges and owner permissions |
| HousingCheck -menus | 152 | Nine lab sections, navigation, confirmations and boat shop |
| HousingCheck -collection | 61 | Keep, market, retrieving real catches, capacity and journal displays |
| HousingCheck -marine | 78 | Earnings, research, rescues, physical scoops, capture, assistance, habitat, nursery and awards |
| HousingCheck -restoreMarine | 5 | Second Unity process reading the same voyage from disk |

The test copy used Unity 6000.7.0f1 and an RTX 5070. Swim animation averaged 0.015 ms for 25, 0.033 ms for 50 and 0.058 ms for 100 visible specimens. A stocked Estate camera pass with readback at 1536 × 864 took 6.79 ms median and 8.03 ms at the 95th percentile. The full housing card compressed from 39,994 to 8,529 characters in the test. This measures one animation update, one render pass and one test packet. Whole-game performance on lower-end hardware and six remote peers remains unmeasured.

[1536 × 864 upgrade](Review/House2Plans.png) · [1024 × 768 upgrade](Review/House3Plans.png) · [2560 × 1080 upgrade](Review/House4Plans.png)

The Editor logged an existing UnityEditor.Search.SearchDatabase index exception during startup. The isolated suites then ran to completion with no game-script or shader compiler errors. The gallery waits for the font atlas before routing the menus into a render texture. The earlier offscreen captures with missing glyphs have been excluded.

Further playtesting should cover latency, reconnects during a live hunt, the timing of unaided dodges, the rate of rare discoveries and the longer-term balance between sales and passive income. The host time cap limits offline credit. It cannot guarantee that the machine’s clock is accurate.
