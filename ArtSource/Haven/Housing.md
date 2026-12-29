# Harbor homes

Visit the [Marine lab](Marine.md) for sponsorships, habitats, the nursery and predator care. **Upgrade boat** opens the hull shop inside the lodge when your boat is docked. Solo and Cooperative sessions have one physical house. Competitive players each have their own house.

As you enter, turn left and approach the [Harbor desk](Review/House1UpgradeSpot.png). Press **E** and choose **Add fish** or **Upgrade house**. The [house upgrade screen](Review/House2Plans.png) shows the next house, cost, tank space and balance together. Review the purchase before you **Confirm**. Use **Previous** and **Next** to compare plans. You can also press **K** anywhere inside your own house. Only the owner can buy upgrades, including in [Competitive](README.md#competitive-houses).

| House | Purchase | Aquariums | Spaces | Main tank width × height × depth | Main tank length limit |
| --- | ---: | --- | ---: | --- | ---: |
| Dock Lodge | Owned | Lagoon, optional filtration | 6 or 18 | 9.37 × 3.22 × 3.13 m | 1.20 m |
| Harbor Pavilion | $5,000 | Panorama 15, West reef 10 | 25 | 10.01 × 4.04 × 3.94 m | 2.30 m |
| Captain’s Manor | $25,000 | Panorama 24, West reef 14, Rare gallery 12 | 50 | 12.25 × 5.07 × 5.19 m | 3.60 m |
| Grand Harbor Estate | $100,000 | Panorama 32, West reef 18, Rare gallery 18, Abyss 16, Sunlit coast 16 | 100 | 15.11 × 6.39 × 6.77 m | 5.40 m |

Choose **Keep** or **Keep All** at the market. Press **E** at the [fish book](Review/House1Book.png) or choose **Add fish** at the desk for all tanks. Press **E** at the glass for one aquarium or open **K → Fish collection** on your deck or at home. Choose **Add all** to fill the available slots. **Take back** puts a real catch back in your pack. See the [collection guide](README.md#building-a-collection) for journal displays and individual fish. The main tank has the most room for large fish. The collection checks length before placing the fish. An oversized catch from an older save stays available in **In tanks** until there is room to display it. Take it back at any time or upgrade to a larger gallery. Stored length, price, markings, weather, depth and catch identity survive the move. Exhibited fish are outside the sale inventory. Selling, collecting XP and pack capacity keep their usual rules.

Smaller catches leave room for a school. Every fish must fit in one tank. Tank selection, **Add all**, journal copies and crew contributions all use the same limits.

| Catch length | Spaces needed |
| --- | ---: |
| Up to 1.20 m | 1 |
| Over 1.20 m through 2.30 m | 2 |
| Over 2.30 m through 3.60 m | 4 |
| Over 3.60 m through 4.20 m | 8 |
| Over 4.20 m through 5.40 m | 16 |

### Tank decor

Open **Fish collection → Tank decor** and select the aquarium. The price uses ordinary fishing earnings. Each purchase unlocks the piece throughout that captain’s voyage, including after upgrading the house. Place a piece in several tanks or remove it for free. Each tank holds one scene. It uses no fish spaces.

| Pearl garden | Lantern reef | The lost cutter | Sunken colonnade |
| --- | --- | --- | --- |
| ![Pearl in a shell](../../Assets/BelowTheSurface/Resources/Haven/LagoonPearlView.png) | ![Light and landing](../../Assets/BelowTheSurface/Resources/Haven/LagoonLightView.png) | ![Sailing ship](../../Assets/BelowTheSurface/Resources/Haven/LagoonCutterView.png) | ![Drowned portico](../../Assets/BelowTheSurface/Resources/Haven/LagoonRuinsView.png) |
| $650 | $1,450 | $2,600 | $3,800 |

### Sharing a home

Crew members can open the same desk, collection book and tank controls. Select **Crew tank** to display a copy from your held fish, kept catches or journal. You keep the original. The copy is saved at the lodge. The contributor and the lodge owner can take it down. Guest decorations can be lent to an empty tank for the session. The contributor keeps the unlock when they leave. The lodge owner can clear a loan or put their own decoration in its place. Housing upgrades stay with the owner.

The shore crab lives in the raised cabinet to the right of the settees in the Dock Lodge. In the larger houses look by the starboard study door. Aim at the sand to visit the crab. Indoor rooms shelter occupants from lightning, including visitors. The pier is exposed.

## What changes

The Pavilion has a compass atrium, curved couches, west reef and east lounge, captain’s office, chart study, six cabins, galley, workshop, storerooms, mess and equipment area. The Manor expands the footprint, adds a rare exhibit to the east wing and introduces spring cascades. The Estate has two working staircases, furnished upstairs reading rooms and saloons, front balconies and two additional galleries. Bedrooms and service rooms are set back from the pier to reconcile the single exterior perspective with the wider plan. Room dimensions, waterfront rock placement and unseen elevations are interpretations. The two Estate illustrations describe one upgrade.

## Source and integration

[lagoon.py](lagoon.py) builds the cabinet, counter bracket and four aquarium pieces with the same surface, grain and lamp data as the lodge. Run Blender 5.3 in background mode with `--factory-startup --python ArtSource/Haven/harbor.py -- --lagoon`. Set `BTS_VAULT_OUT` to a scratch folder for review exports. The isolated `-lagoonCrew` fixture renders the four shop cards in order as `House1ReefCard1.png` through `House1ReefCard4.png`.

- The editable Blender library is [Residences.blend](Residences.blend). The generators are [residences.py](residences.py), [finery.py](finery.py) and the shared export and material helpers in [harbor.py](harbor.py). Coordinates are metres from the same pier centre as Level 1. Local Blender Y points inland. Exports reuse fleet wood, fittings and cordage, Saltglass relief, per-corner ambient occlusion and a baked lamp channel.
- Under `Assets/BelowTheSurface/Resources/Haven`, Pavilion, Manor and Estate are Unity FBX model prefabs. Each is paired with its Plan JSON and View PNG. Mesh, collision, lights, dry volume, stairs and display coordinates are assembled at the original island anchor. There is no scene setup. Edit prices and slots in the generator to keep them through a rebuild. The plan indices keep Panorama, West reef and Rare gallery stable as floors are added.
- `Inventory/HousePlan.cs` loads the data. `FishingProfile.Harbor.cs` owns purchases, migration, exhibit identity and transfer. The starter's original Gallery and Cove meshes are unchanged. The island points the pier toward the original sailing position. Rear cladding, a round compass and planted rock clusters are separate models shared by all tiers. Rebuild these pieces with the same Blender command using `--shore` in place of `--housing`. Original annex purchases now unlock 18 slots in the rear lagoon. Legacy side-tank fish return to the same collection with their IDs intact. Only the Dock Lodge offers lagoon filtration.
- `Multiplayer/CoopSession.Housing.cs` stages a replacement before payment. `CoopSession.Harbor.cs` checks the requesting owner, location, next tier and balance. The server decides which specimen moves. Guests receive compressed large harbor cards. `CoopSession.HarborMenu.cs` handles the preview, confirmation and tank filters. `CoopSession.HarborArt.cs` reuses the active models, gives each bank independent swim paths and updates distant swimmers less frequently. Weather uses the nearest harbor's tier in `GreenGale.shader`.

## Rebuild and review

Run this command from the game root. Append 2, 3 or 4 for an individual model and plan. Only the full build refreshes the combined Blender library.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Haven/harbor.py -- --housing
```

Replace `--housing` with `--desk` to export the separate [writing desk](desk.py) to `HarborDesk.fbx`. Its origin is on the floor. The local +Y axis in Blender faces the reader. Each home places it at its desk anchor facing diagonally into the room. The desk uses a single rotated collider and the same fleet materials as the house. Its tank preview, `CollectionView.png`, comes from the housing test frame `House2CollectionCard.png`.

Use `--lectern` to build `FishLectern.fbx` from the same source. The stand, collision, white label and all-tanks interaction share an anchor beside the main tank. The outdoor owner plates keep their colored trim. `Haven/Log.uxml` uses the Boat Stations sheet for all nine sections, the desk and both aquarium entry points. The listing area creates only the visible page of rows and thumbnails.

Copy `HarborCheck.cs`, `HousingCheck.cs`, `HarborGalleryCheck.cs` and `CompetitiveCheck.cs` into Assets of a disposable Unity 6000.7.0f1 project copy. The tests enter play mode and select a separate test save slot. Run Unity with a GPU and `-batchmode -projectPath <copy> -diveStudy -executeMethod HousingCheck.Run`. Run `HarborCheck.Run` separately. Use `HousingCheck.Run` with `-menus` for navigation, paging, purchases, collection actions and screenshots. To regenerate the item previews with the active game materials, pass `-catalog` instead. Copy the resulting `Catalog.png` into `Resources/Haven`, keeping its import settings. To test the market and aquarium flow on a separate save, run `HousingCheck.Run` with `-collection`. Run the same entry point with `-neighbors` for a six-player Competitive session using simulated peers and real character controllers. Use `-houseTour` with the housing test to capture RGB24 frames. The optional `python ArtSource/Haven/encode_tour.py <copy>` step encodes and decodes each H.264 video for verification. The game has no Python dependency.

Review the produced House2, House3 and House4 PNGs in the copy's root. The preview cameras move the moored skiff out of frame and hide the first-person arms for the architecture views. The skiff remains at the pier in gameplay. The test populates every tank, including a deliberately oversized specimen. Time per swim step covers CPU animation only. Two physical clients and a full GPU benchmark are separate checks.


## Unity review

Run `HousingCheck.Run -settleEditor -rafters -snowCrew` in the disposable project with all the `*CrewCheck.cs` fixtures. The **RaftersAndSnow** check captures each entry and pendant row, both upstairs gallery views and the Estate exterior. It checks that a gull approaching the eaves from either side clears the roof even when the house is rotated. The snow sequence covers water contact, submerged and dry objects, trails, recovery, the underwater sky transition, a turned hull and reversing. Both checks can also run separately.

The ceiling hangers in `residences.py` stop against the soffit, 368 mm below the upper walking surface. Their brass mounts lap into the backing timber. The export checks the trim vertices above both rows of pendants. To review a rebuild without changing the live project, set `BTS_VAULT_OUT` to a separate directory for the FBXs and plans and `BTS_HAVEN_SOURCE` to a separate directory for `Residences.blend`. Compare the exported plan files with the originals before replacing the three FBXs. Keep the Unity metadata files in place.

Inspect `House4PierBelow.png`, `House4PierSeat.png` and `House4ShoreBelow.png` for gaps under the steps, breaks in the bracing and silhouettes showing through rocks. `PierFootings` builds one bank per landing from its width, rear wall and local seabed samples. Its stones and seaweed share the reef material and leave the existing collision and swim surfaces intact. Keep the Garden shader’s leaf cutout and vertex motion shared across its colour, depth and normal passes so underwater light stops at the same surface in each view.

[Curved seating](Review/House1Sofa.png) · [Compass inlay](Review/House1Compass.png) · [Equipment rack](Review/House2Rack.png) · [Pavilion upgrade](Review/House2Plans.png) · [Manor upgrade](Review/House3Plans.png) · [Estate upgrade](Review/House4Plans.png)

| Exterior | Approach | Atrium | Main tank | Bedroom | Captain’s office | Station | Purchase screen | Walkthrough |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| [Harbor Pavilion](Review/House2Hero.png) | [Pier](Review/House2Quay.png) | [Hall](Review/House2Hall.png) | [Aquarium](Review/House2Panorama.png) | [Cabin](Review/House2Cabin.png) | [Office](Review/House2Office.png) | [Desk](Review/House2Desk.png) | [Upgrade](Review/House2Plans.png) | [Watch](Review/House2.mp4) |
| [Captain’s Manor](Review/House3Hero.png) | [Pier](Review/House3Quay.png) | [Hall](Review/House3Hall.png) | [Aquarium](Review/House3Panorama.png) | [Cabin](Review/House3Cabin.png) | [Office](Review/House3Office.png) | [Desk](Review/House3Desk.png) | [Upgrade](Review/House3Plans.png) | [Watch](Review/House3.mp4) |
| [Grand Harbor Estate](Review/House4Hero.png) | [Pier](Review/House4Quay.png) | [Hall](Review/House4Hall.png) | [Aquarium](Review/House4Panorama.png) | [Cabin](Review/House4Cabin.png) | [Office](Review/House4Office.png) | [Desk](Review/House4Desk.png) | [Upgrade](Review/House4Plans.png) | [Watch](Review/House4.mp4) |

The Grand Harbor Estate also has [twin staircases](Review/House4Stair.png), [upper galleries](Review/House4Upper.png) and [balconies](Review/House4Balcony.png). The three walkthroughs use a scripted camera in Unity. All three silent H.264 videos passed a full decode at 1152 × 648 and 24 frames per second.

### Harbor menu

[Desk shortcuts](Review/HouseDeskOptions.png) · [House upgrades](Review/House2Plans.png) · [Decor](Review/HouseMenuDecor.png) · [Visit homes](Review/HouseMenuVisits.png) · [Fleet](Review/HouseMenuFleet.png)

[First catch](Review/HouseMenuEmpty.png) · [Fish listings](Review/HouseMenuFish.png) · [Choosing a tank](Review/HouseMenuMulti.png) · [Tagging](Review/HouseMenuTagging.png)

[Uncharted Waters](Review/HouseMenuCharts.png) · [Guardian trials](Review/HouseMenuTrials.png) · [Ocean events](Review/HouseMenuEvents.png) · [Harbor Cup](Review/HouseMenuCup.png) · [Titles](Review/HouseMenuTitles.png)

### Approach and fish collection

Each house has an illuminated field guide at the right end of the main glass. Walk over and press **E** for the whole collection. The desk and the book have white lettering with a thin outline. Press **E** at the glass to start with that tank selected.

[Open book](Review/House1Book.png) · [Dock Lodge](Review/House1Aquarium.png) · [Harbor Pavilion](Review/House2Aquarium.png) · [Captain’s Manor](Review/House3Aquarium.png) · [Grand Harbor Estate](Review/House4Aquarium.png)

[View from the sailing route](Review/House1Sailing.png) · [Lodge rear](Review/House1Back.png) · [Pavilion rear](Review/House2Rear.png) · [Manor rear](Review/House3Rear.png) · [Estate rear](Review/House4Rear.png)

[Entrance](Review/House1EntryDesk.png) · [Lodge desk](Review/House1UpgradeSpot.png) · [Desk choices](Review/HouseDeskOptions.png) · [Fish collection sign](Review/House1Wayfinding.png) · [Fish market](Review/HouseMarket.png) · [Keep All across pages](Review/HouseKeepAll.png) · [Kept fish](Review/HouseKept.png) · [Unlocked species](Review/HouseUnlocked.png) · [Stocked tank](Review/HouseOnDisplay.png)

[Competitive homes](Review/House1Row.png) · [The approach from the bridge](Review/House1PierView.png) · [Looking back](Review/House1Reverse.png)

The host records the island bearing when it places the lodge. The hull, gangway, mooring lines, weather shelter, markers and room interactions all share that bearing. The rear uses a [timber screen, separate compass and planted outcrops](seaward.py). The roof rises over the back of each upgraded hall.

`FishingProfile.Collection.cs` handles the market transfer. A single operation stages the catches in market order and removes them from the inventory and boat in reverse index order. The host checks the inventory and cargo versions. The market never pays out on a transfer. Kept fish and displays share saved exhibit IDs. Only a real specimen can return to the pack. A journal display records the species and personal best length without a sale price. In Competitive, players can manage their own fish at home or on their own deck. The host checks the player’s location and the collection revision.

### Results

The five Unity play-mode runs passed 855 checks. They included 227 housing checks, 106 menu checks, 61 market and collection checks, 388 harbor checks and 73 Competitive checks. The harbor tests covered the boarding marker, skipping the tutorial, tapping K for the menu, canceling a hold and holding K for a single trip home. They also checked that the harbor disappears at sea while guests ashore can still walk on the pier. The Competitive test walks across all five spans in both directions, checks each name and house, upgrades with a visitor inside and exercises owner departure and rejoining. It compares channel layouts before and after a roster change, replays the transmitted layout seed and checks the rendered props against the boat and bridge clearances. The test uses six local actors without a live Steam connection.

The upgrade screen was exercised at 1024 × 768, 1536 × 864 and 2560 × 1080. The menu checks used the actual UI Toolkit controls at 1536 × 864. They covered all nine sections, fixed navigation, paging after moving the last catch on a page, returning to a preview without leaving a pending purchase, buying a lighthouse and filling one side tank without changing the main tank. The character walked from the center aisle to the collection stand in each of the four houses. Desk checks covered approaching all four desks, both menu choices, buying each upgrade through the confirmation button and returning to a full collection. Market tests used the live UI buttons and covered multiple pages, vacuum storage, full collections, repeated clicks and outdated requests. Other coverage included starter saves with the original filtration entitlement, upgrade prices and repeat requests, missing models, full tanks and packs, transfers and retrieval, saving and reloading, guest permissions, room access, both staircases, weather shelter and sailing. The Estate showed all 100 fish across the five tanks. A 5.14 m fish fit the main tank at full size.

On the test PC, one swim update averaged 0.014 ms for 25 fish, 0.024 ms for 50 and 0.049 ms for 100 over 300 steps. Rendering the stocked Estate at 1536 × 864 and reading back a pixel took a median 6.64 ms and a 95th percentile of 7.80 ms over 25 samples after four warmups in the Unity Editor on a GeForce RTX 5070. Full gameplay includes other work beyond that camera pass.

Tests exercised local guest synchronization and failed house placement. They did not cover a live two-device Steam session or an operating system disk failure. Unity Editor logged an existing search-index exception during startup. All five suites finished with no failed checks or compiler or shader errors.
