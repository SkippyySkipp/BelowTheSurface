# Saltglass Harbor

[The lodge from the work pier](Review/HarborSaltglass.png) · [Evening with the starter boat](Review/HarborVerandaNight.png) · [Looking out in snow](Review/HarborSnowWindow.png) · [Looking out in rain](Review/HarborRainWindow.png)

Two curved settees wrap around the compass in the middle of the lodge. Walk between them to reach the main fish gallery. The small coral aquarium sits against the left wall as you enter. It is decorative and does not consume a catch slot. The captain’s table fits beside the rod rack. Both window bays stay clear, even with a full rear aquarium.

[Starter lodge](Review/HarborStarter.png) · [Curved seating](Review/HarborSeating.png) · [Left wall](Review/HarborCabinet.png) · [Fully upgraded](Review/HarborSalon.png)

The house shelters players and their catches from lightning. The exposed pier still receives weather when viewed from the lodge.

The pier [faces the sailing route](Review/House1Sailing.png). The [back of the lodge](Review/House1Back.png) has arched windows, a compass and a planted shoreline. Each session starts outside the lodge facing the water. Walk across the gangway to explore the boat, or stop on the last two metres of pier. You can walk back to shore freely. To **Set Sail** from either spot, press **E** or use the travel button in the **K** menu. The host checks your footing. The voyage resumes at the previous ocean position with the anchor down. Normal suit and anchor rules apply. The brass crew counter sits aft on the port side. The anchor handle stays clear at the bow.

The first two **First Dive** cards point to the boarding zone and explain **E** at the boat. Once you set sail, the harbor disappears from your view. Friends ashore can still walk around the lodge. In Competitive, they can cross the bridges to other houses. Returning restores the same homes, fish, decor and piers.

[At the pier](Review/HarborBeforeSail.png) · [At sea](Review/HarborAfterSail.png) · [Back at the pier](Review/HarborReturned.png)

On your own boat, **hold K** until the progress bar fills to return home. The screen fades while the host docks you. Tap **K** for [Go to House](Review/HousePassage.png), **Harbor menu** or **Stay at sea**. Releasing partway through the hold cancels the return. If you are swimming, board first. Raise any deployed diving bell before returning. The actual fishing hull returns to the pier with its current upgrades and fittings. The radio-controlled collectible has a separate berth on the side of the island.

Every hull ties up across the open end of the pier. On Tidefin and Crownfin the gangway folds over the rail just forward of the oar. Larger boats have a T-shaped platform with a gangway through the port opening. Hull length determines the platform width, and beam determines how far it extends into the water. Clear the gangway and deck before a teammate refits the boat.

[First work deck](Review/HarborWharf3.png) · [Icebreaker](Review/HarborWharf13.png) · [Largest berth](Review/HarborWharf18.png) · [View from shore](Review/HarborApproach18.png)

Each sailor decides when to leave. If a teammate sets sail while you’re on deck, you stay at the pier with a walkable version of the same hull. Use **Join Crew** from the pier or deck to join the one active voyage. The crew shares one hold and one route. The live boat ties up again when the last sailor returns. Solo and Cooperative have one house. Only Competitive spawns individual lodges and bridges. In Cooperative, a remaining crewmate takes over hosting the shared pier when the owner leaves.

To check boarding in the disposable project with the fixtures from `Run-UnchartedChecks.ps1`, run Unity with `-executeMethod HousingCheck.Run -settleEditor -mooringCrew`. The test crosses every hull’s gangway in both directions using the player controller, exercises a split crew and writes three `House1*Gangway.png` views and two `House1*Threshold.png` closeups at the project root. The gangways and work pier share the main dock’s silvered oak, rope, hardware and normal maps. Rebuild the five pieces with Blender 5.3 using `--background --factory-startup --python ArtSource/Haven/harbor.py -- --gangways`.

[Starting view](Review/HarborSpawn.png) · [Moored boat](Review/HarborPier.png) · [Night mooring](Review/HarborPierNight.png) · [From the pier](Review/HarborWalk.png) · [Travel menu](Review/HarborLog.png) · [Daylight](Review/HarborRoom.png) · [After dark](Review/HarborRoomNight.png) · [From the water](Review/HarborCoast.png) · [Lounge](Review/HarborLounge.png) · [Pier](Review/HarborLanding.png) · [Radio helm](Review/HarborHelm.png)

The starting view shows the first-person camera on a fresh save without the HUD overlay. The other Unity captures use a test save with upgrades, trophies and sample fish already unlocked. The detached gallery cameras hide the first-person arms.

## Marine lab and boat upgrades

Open the desk inside the house. Choose **Upgrade boat** while the boat is docked to open the hull and storage shop. The [Marine lab](Marine.md) manages exhibits, studies, requests, predator captures and rewards. Use **House upgrades** for more tanks.

## Upgrading the house

Turn left just inside the front door. Walk up to the [desk with the open book and miniature lodge](Review/House1UpgradeSpot.png) and press **E**. Choose [Upgrade house](Review/HouseDeskOptions.png), review the price and tank capacity, then select **Confirm**. The desk stays in the same corner in all [four houses](Housing.md). Press **K** inside your house for the [same plans](Review/House2Plans.png). Use **Previous** and **Next** to compare house levels. The preview, price, tank capacity and purchase button all fit on one screen.

The [desk](Review/HouseDeskOptions.png), **K** and the aquariums all open the same menu. Choose a section at the top to see its listings below. Your house level and money stay in view. **Previous** and **Next** appear when there is more than one page. Switching sections keeps your house preview and cancels any pending purchase confirmation. If you started at the desk, **Back to desk** returns to its two shortcuts.

## Building a collection

1. At the fish market, choose **Keep** for one fish or **Keep All** for the backpack and boat, including vacuum catches on later pages. This sends the actual catches home and pays no money. **Sell All** skips kept and displayed fish. Up to 100 fish can wait in the collection outside the tanks. Any overflow stays aboard.
2. Stand by the [open book](Review/House1Book.png) at the [right end of the main aquarium](Review/House1Aquarium.png) and press **E** to manage **All tanks**. You can also choose **Add fish** at the harbor desk. Choose a particular tank with the tank selector, or press **E** beside that aquarium. **K → Fish collection** also opens the collection. **Add all** fills open slots with kept catches first, then one journal display for each missing species. When every tank is full, choose **Manage fish** at the desk to free a slot. The starter tank holds six small fish up to 1.20 m. Lagoon filtration adds twelve spaces. Upgrade the house for longer catches. Earlier catches keep their identity and value. See [tank limits, crew displays and decorations](Housing.md#tank-decor).
3. **Kept** lists real catches. Use **Add to tank** or **Take back** to return a fish to your pack. Equip a fish to display it directly. **Unlocked** lists species in your journal, even those you have already sold. Their display copies cannot be sold or taken into inventory.
4. **In tanks** shows the collection by aquarium. **Take back** returns a real catch to your pack when you have space. **Remove** clears a journal display and keeps the species unlocked.

- **Fish collection → Tagging** shows discovered markings and the active transmitter. Wild catches can be albino, melanistic, golden, bioluminescent, crystal, spectral or celestial. The game records weather and markings separately. Displaying, retrieving and releasing fish preserve these traits.
- **Tag & release** — Equip a fish underwater. Use **Fish collection → Kept** to release it with your one transmitter. Dive elsewhere after at least three minutes, over 25 m from where you released it. A tagged fish can resurface near you or a crewmate. Elapsed time determines growth and possible scarring. There is no background simulation while everyone is away.
- [**Visits & decor**](Review/HouseMenuDecor.png) — Buy a lighthouse, garden, pier lighting, lagoon filtration and a captain’s table. These are separate from house levels. The filtration upgrade is for the Dock Lodge only. The gallery displays the guardian crests, shell trophies and cup you earn.
- [**Shipwright**](Review/HouseMenuFleet.png) — Choose a hull finish and figurehead. Collect the Clipper, Corsair, Survey, Icebow and Nautilus. Launch the selected model by radio from your island. Use WASD to maneuver within 108 m of home, Ctrl to dive and Space to rise in the Nautilus, and K to recall. Your diver stays on shore.

## Returning after the story

- **Uncharted Waters** opens after story completion or the last suit. Draw a chart on deck and follow bearings to three caches at existing ocean landmarks placed along a new route. Swim within 2.8 m and look at each chest. Collect seven transmissions to reveal a fourth stop.
- **Guardian trials** unlock through each guardian’s relic hunt. Start within 55 m of the lair, then recover five seals in 180 seconds. A clean run earns flawless credit. Permanent relic progress stays separate.
- **Ocean events** rotate with time and weather. Read the live task in the log. Certain signals also lead to a chest. A first completion earns a bounty and trophy.
- **Harbor Cup** runs for 10 minutes, or 30 for earnings. The host starts a round for the divers currently present. Weekly picks and win counts rotate. Tied leaders with a positive score share the win.
- **Titles** track discoveries, catches, charts, flawless runs and cups. Equip an earned title to display it on the island list and scoreboard.

Harbor progress uses voyage saves. Active charts, trials, visits, radio controls and cups run in the current session. Other people can visit while the host is playing. There is no persistent public world or global leaderboard. Competitive keeps harbor trials, bounties and collector vessels separate from the race.

## Competitive houses

Everyone has a [named home and a private boat](Review/House1Neighbors.png). From the front door, walk toward your boat and turn onto the [bridge](Review/House1PierView.png) at the opening between the posts. Walk through any connected lodge to see its furniture, trophies and fish. **K → Visits & decor** lists each owner, house level and fish count. Choose **Go home** to return to your own house or walk back. Set sail from your own pier.

The host picks a new layout each time a Competitive session starts. Look for [a lighthouse on a rocky island](Review/House1OldLight.png), leaning palms and a [half-sunken hull](Review/House1Breakwater.png) on the way across. The same channel can look [like this](Review/House1Crossing.png) or [like this](Review/House1Alternate.png) on different voyages. Joining mid-session preserves the host’s layout.

Each player spends their own voyage money on home upgrades and decor. Only the owner can use the desk or edit displays. An upgrade brings people inside to the new entrance. If an owner leaves, their visitors return home and the remaining piers connect across the gap. No extra server is needed.

## Art and verification

From the project root, rebuild the auxiliary 2048 px atlas and then the Blender scene and exports.

```powershell
python ArtSource/Discoveries/patina.py --haven
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Haven/harbor.py
```

Use `-- --lectern` to export the illustrated fish book, oak pedestal and lamp. See [Harbor homes](Housing.md#source-and-integration) for the desk, preview atlas, in-game menu checks and model workflow.

Use `-- --crossing` to rebuild the [channel models](headlands.py) and their baked lighting. The runtime uses `CoopSession.HarborLinks.cs` for the bridge decks, rope gates, owner labels and scenery. The host includes the layout seed in each harbor card. Each gap uses its physical position in the row, keeping the same scenery across disconnects. The channel models share the Saltglass material, fleet UV atlas and island relief textures.

Use `-- --lodge` to export just the waterfront, lodge and lamp positions. Use `-- --scene` to update those game assets and rebuild the full Blender file while keeping unrelated game exports untouched. The Blender scene is an asset library. Unity places the pieces, applies the game shaders, adds lights and glass, and animates displayed fish.

Add `-- --pier` to the Blender command to rebuild only the four work pier modules. The full build also includes them in the Blender file. The host shares deck dimensions with guests. The deck collision surface, rail positions, lamps, boat and boarding zone all use that footprint.

The Cove and Gallery meshes use the Saltglass shader with the fleet’s Tidefin color and normal maps, the additional harbor pigment and relief maps, and the fleet corner occlusion pass. Keep the fleet assets available. UV0 carries atlas coordinates, UV1 carries the surface index and variation, and UV2 carries the lantern bounce from `bake_lodge.py`. The upholstery in `salon.py` uses UV1 surface codes 16 through 19. Keep the left window cabinet in `lodge.py` aligned with CoralCentre in `CoopSession.HarborArt.cs`. Leave automatic lightmap UV generation off. The lantern centres in `Lanterns.json` drive a single depth-tested glow mesh per island. Other harbor pieces retain their existing fleet materials. Aquarium panes use the Glazing shader.

The roof profiles in `roof.py` and sail spans in `veranda.py` correspond to the shelter function in `GreenGale.shader`. Keep them aligned when editing dimensions. The ocean camera supplies the nearest island position to the two precipitation materials. This leaves boat spray and underwater plankton unchanged.

The [entrance comparison](Review/validation/front_overlay_reference.png) uses hand-traced coordinates from the supplied perspective and a Unity capture. It measures the central portico outline, compass and porch lamps. The chandelier follows the seating area and the aquarium sits at the left wall, so the comparison excludes those two furnishings. The roof sides, animated sea, vessel, weather, lighting and surrounding islands vary with the view and save.


For play mode verification, use a disposable Unity project copy with a GPU. Copy `HarborCheck.cs` and `../Fleet/Tests/ReefCheck.cs` into that copy’s Assets folder. Run Unity in batch mode with `-diveStudy -executeMethod HarborCheck.Run` and then separately with `-diveStudy -executeMethod ReefCheck.Run`. The test scripts manage editor exit. Inspect the logs for `HARBOR PASS` and `REEF PASS`. The harbor run writes PNGs at the project root. It walks the diver to the end of the pier, checks rejection away from the boat, simulates returning and joining a crew, and exercises mooring, cargo saves, route checkpoints and departure across the fleet. Each work-deck upgrade also checks the replicated dimensions, both platform wings, rejection at the original pier end and the walk to the new boarding zone. The harbor run also walks between the two couches to the fully furnished gallery and back, checks both side aisles and samples all 18 swim paths in the rear lagoon. It checks roof coverage with upward rays and probes actual rain and snow material pixels at covered and exposed points. These tests simulate session state and network packet round trips locally. A live two-device Steam session remains a separate check.
