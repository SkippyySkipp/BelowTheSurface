# The Petrel

## Source and runtime

All measurements use metres. +Y in Blender is forward after the Haven instance rotation. The Unity scripts set the pivots for each moving group. Keep the two imported children named Solid and Trim. Only the main collision pieces on fixed structures need mesh colliders.

| Editable source | Generator | Resources/Haven FBX, each prefixed with Marine |
|---|---|---|
| Tidevault.blend | tidevault.py | VaultGrotto, VaultRibs, VaultDrum, VaultHatch, VaultWheel, VaultLock, VaultTally, VaultStud, VaultDial, VaultScroll |
| Soundings.blend | soundings.py and propulsion.py | SoundingCoil, SoundingNeedle, SoundingValve, SoundingCylinder, SoundingCable, SoundingSpring, SoundingReserve, SoundingPod, SoundingRotor, SoundingVest, SoundingBladder |
| Curios.blend | curios.py and vitrine.py | CurioMount, CurioBezel, CurioStands, CurioJaw, CurioRibs, CurioFan, CurioFern, CurioMilk, CurioAmber, CurioVitrine, CurioPane, CurioSpindle |
| Gannet.blend | gannet.py | GannetGallery, GannetCrossing, GannetRubble, GannetDaymark, GannetClaim, GannetCart |
| Galley.blend | galley.py | GalleyChest, GalleyHatch, GalleyStove, GalleyPan, GalleyLid |
| Tidepool.blend | tidepool.py | TidepoolStone, TidepoolDebris, TidepoolFrame, TidepoolReeds |
| Windwatch.blend | windwatch.py | WindwatchBase, WindwatchPole, WindwatchClock, WindwatchHand, WindwatchCups |
| Drifter.blend | drifter.py | DrifterHermit, DrifterFiddler, DrifterClaw, DrifterLeg, DrifterBed |
| Wardrobe.blend | wardrobe.py | WardrobeCasing, WardrobeLeaf, WardrobeStand |
| Harp.blend | harp.py | HarpShelf, HarpFan, HarpFlutes, HarpFlask, HarpSnag, HarpBasket, HarpSpan, HarpSeal, HarpStone |
| Morrow.blend | morrow.py | MorrowSuit, MorrowHood, MorrowHose, MorrowCut, MorrowRib, MorrowLung, MorrowCamera, MorrowEye, MorrowSocket |
| Nightwatch.blend | nightwatch.py | NightwatchCounter, NightwatchHand, NightwatchPearl, NightwatchMantle, NightwatchTendril, NightwatchWick |
| Moult.blend | moult.py | MoultLouse, MoultLimpet, MoultMason, MoultLeg, MoultPincer, MoultNest |
| Lifeline.blend | lifeline.py | LifelineSocket, LifelineSnap |
| Davit.blend | davit.py | DavitFrame, DavitSaddle |
| Sprat.blend | sprat.py | SpratPractice, SpratTrap, SpratGate, SpratBell, SpratBlind, SpratMark, SpratPlummet, SpratStay |
| Folio.blend | folio.py | FolioStand |
| Wren.blend | wren.py | WrenHull, WrenMotor, WrenCradle |
| Stillwater.blend | stillwater.py | StillwaterPontoon, StillwaterSpan, StillwaterSail, StillwaterKeeper, StillwaterHelmet, StillwaterTower |
| Foxglove.blend | foxglove.py | FoxgloveHull, FoxgloveHatch |
| Kestrel.blend | kestrel.py | KestrelLeg, KestrelTruss, KestrelDeck, KestrelMast, KestrelPump, KestrelLadder, KestrelCab, KestrelGauge |
| Brine.blend | brine.py | BrineCoach, BrineBore, BrineTrack, BrinePlatform, BrineTwo, BrineSeven, BrineClock, BrineGate |
| Pelican.blend | pelican.py | PelicanShell, PelicanHatch, PelicanGlass, PelicanPlane, PelicanScrew, PelicanChair, PelicanHelm, PelicanNeedle, PelicanLever, PelicanPane |
| Halcyon.blend | halcyon.py | HalcyonCabin, HalcyonSeating, HalcyonWing, HalcyonEngine, HalcyonTail, HalcyonCase, HalcyonTower, HalcyonTerminal, HalcyonRunway, HalcyonPier |
| Oriel.blend | oriel.py | OrielArch, OrielMosaic, OrielCrown, OrielMoon, OrielWave, OrielFlame, OrielLoom |
| Chime.blend | chime.py | ChimeRim, ChimeSleeve, ChimeLedge, ChimeGlass, ChimeRibbon |
| Service.blend | service.py | ServiceRose, ServiceGrapnel, ServicePearl |
| Chartroom.blend | chartroom.py | ChartroomDeck, ChartroomRotunda, ChartroomTable, ChartroomSphere, ChartroomShelf |
| Starling.blend | starling.py | StarlingMeter, StarlingWing, StarlingIndex |
| Regatta.blend | regatta.py | RegattaRuby, RegattaTeal, RegattaPond, RegattaCradle |
| Plover.blend | plover.py | PloverKeel, PloverMain, PloverUpper, PloverRibs, PloverBilge, PloverBelt, PloverRail, PloverPost, PloverLens, PloverStand, PloverValve, PloverSun |
| Skate.blend | skate.py | SkateBody, SkateRoot, SkateTip |
| Flask.blend | flask.py | FlaskBottle, FlaskLetter, FlaskLift, FlaskMark0, FlaskMark1, FlaskMark2, FlaskMark3, FlaskMark4, FlaskMark5 |
| Cutwater.blend | cutwater.py | CutwaterProw, CutwaterStern, CutwaterIris |
| Demitasse.blend | demitasse.py | DemitasseCup, DemitasseHead, DemitasseArm, DemitasseEye |
| Vellum.blend | vellum.py | VellumFrame, VellumSeal, VellumFloat |
| Parallax.blend | parallax.py | ParallaxRing, ParallaxNeedle, ParallaxFork, ParallaxSpit, ParallaxSpire |
| Oystercatcher.blend | oystercatcher.py | OystercatcherPacket, OystercatcherWheel |
| Matchbook.blend | matchbook.py | MatchbookTray, MatchbookTooth, MatchbookLens, MatchbookBell |
| Inkwash.blend | inkwash.py | InkwashBody, InkwashJaw, InkwashWing |
| Sluice.blend | sluice.py | SluiceBed, SluiceBaffle, SluiceWheel, SluiceHoist, SluiceReel, SluiceBasket, SluiceConsole |
| Semaphore.blend | semaphore.py | SemaphoreBridge, SemaphoreGate, SemaphoreBell, SemaphoreWeight, SemaphoreCord |
| Lacewing.blend | lacewing.py | LacewingArch, LacewingRose, LacewingGold, LacewingFlight, LacewingSail |
| Fulmar.blend | fulmar.py | FulmarCrag, FulmarTower, FulmarRunner, FulmarFragile, FulmarFlag |
| Kingfisher.blend | kingfisher.py | KingfisherRib, KingfisherBed, KingfisherBrace, KingfisherLock |
| Tern.blend | tern.py | TernGuide, TernFloat, TernJack, TernRoller, TernValve |
| Saffron.blend | saffron.py | SaffronShrimp, SaffronDish, SaffronHost |
| Nacre.blend | nacre_reef.py | NacreTunnel, NacreBank, NacreFan |
| Bunting.blend | bunting.py | BuntingShade, BuntingCrib, BuntingTether |
| Sepia.blend | sepia.py | SepiaMantle, SepiaArm, SepiaFeeler, SepiaSlate, SepiaTrail |
| Thimble.blend | thimble.py | ThimbleDrum, ThimbleLid, ThimbleTab, ThimbleJade, ThimbleSpool, ThimbleCockle |
| Cormorant.blend | cormorant.py | CormorantConch, CormorantWing, CormorantPearl, CormorantThread, CormorantWeed, CormorantFuse, CormorantSinker, CormorantKelp |
| Pipit.blend | pipit.py | PipitBrush, PipitAcorn, PipitCoir, PipitSponge, PipitCrown |
| Stormbird.blend | stormbird.py | StormbirdWing, StormbirdSpine, StormbirdCard, StormbirdFloat |
| Guillemot.blend | guillemot.py | GuillemotRack, GuillemotJar, GuillemotBench, GuillemotWinch, GuillemotSled |
| Osprey.blend | osprey.py | OspreyTube, OspreyMark, OspreyStack, OspreyBarge, OspreyGlass, OspreyMast |
| Cinch.blend | cinch.py | CinchShoe, CinchBasket, CinchWall, CinchLock |
| Vesper.blend | vesper.py | VesperDerrick, VesperArch, VesperPort, VesperPlumb, VesperTile |
| Optics.blend | optics.py | OpticalScale |
| Supper.blend | supper.py | SupperChowder, SupperSmoke, SupperCrab, SupperBook, SupperKey, SupperFluke, SupperBottle |
| Leadline.blend | leadline.py | LeadCage, LeadPlate, LeadChalk, LeadVent, LeadYoke |
| Swallow.blend | swallow.py | SwallowBasin, SwallowWheel, SwallowBird, SwallowFloat, SwallowDome, SwallowPress |
| Redstart.blend | redstart.py | RedstartBoard, RedstartBlind, RedstartPin, RedstartGauge |
| Wayfarer.blend | wayfarer.py | WayfarerSkiff, WayfarerIsland, WayfarerSail |
| Draft.blend | draft.py | DraftKeel, DraftBrake, DraftPaddle |
| Trestle.blend | trestle.py | TrestleCrown, TrestleThigh, TrestleRam, TrestleFoot, TrestleStall, TrestleCover, TrestlePilot, TrestleLeaf, TrestleBinnacle, TrestleHand, TrestleBellhouse |
| Cirrus.blend | cirrus.py | CirrusEnvelope, CirrusTower, CirrusHome, CirrusCoach, CirrusTube, CirrusPulse |
| Marten.blend | marten.py | MartenBridge, MartenLiner, MartenCabins, MartenRotunda, MartenLens |
| Horizon.blend | horizon.py | HorizonQuay, HorizonRig, HorizonVisitor |
| Chorus.blend | chorus.py | ChorusScuttle, ChorusShoal, ChorusClam, ChorusRipple, ChorusStrand |
| Caldera.blend | caldera.py | CalderaRim, CalderaBothy, CalderaFunnel, CalderaFlask, CalderaPulley, CalderaStove, CalderaHawser, CalderaFold, CalderaNeedle, CalderaGrove |
| Dovecote.blend | dovecote.py | DovecoteQuay, DovecoteArch, DovecoteGrille, DovecoteChart, DovecoteSeeds, DovecoteKey |
| Whorl.blend | whorl.py | WhorlFringe, WhorlPlume, WhorlCoil, WhorlProbe, WhorlSensor |
| Shrike.blend | shrike.py | ShrikeShoal, ShrikeTower, ShrikeFresnel, ShrikeColony |
| Volute.blend | volute.py | VoluteAwning, VoluteFloor, VoluteLift, VoluteFrame |
| Curlew.blend | curlew.py | CurlewRib, CurlewLamp, CurlewWheel, CurlewStrop |
| Shear.blend | shear.py | ShearHouse, ShearSeat, ShearTrack, ShearDolly |
| Puffin.blend | puffin.py | PuffinEngine, PuffinCabin, PuffinBed, PuffinDining, PuffinCase |
| Whimbrel.blend | whimbrel.py | WhimbrelAisle, WhimbrelJoin, WhimbrelPunch, WhimbrelTicket |
| Siskin.blend | siskin.py | SiskinGuide, SiskinCook, SiskinDiver |
| Linnet.blend | linnet.py | LinnetBoard, LinnetPip |
| Lark.blend | lark.py | LarkPlanes, LarkGlass, LarkEngine, LarkScrew, LarkGondola |
| Smew.blend | smew.py | SmewGallery, SmewCoach, SmewRegister |
| Dunlin.blend | dunlin.py | DunlinPulse |
| Auk.blend | auk.py | AukIce, AukRiver, AukLantern, AukBridle, AukFloat, AukGallery, AukCap |

Use Blender 5.3 in background with factory startup. From the repository root, run `blender -b --factory-startup --python-exit-code 1 --python ArtSource/Haven/harbor.py -- --vault`. Repeat separately with `--soundings`, `--curios`, `--gannet`, `--galley`, `--tidepool`, `--windwatch`, `--drifter`, `--wardrobe`, `--harp`, `--morrow`, `--nightwatch`, `--moult`, `--lifeline`, `--davit`, `--sprat`, `--folio`, `--wren`, `--stillwater`, `--foxglove`, `--kestrel`, `--brine`, `--pelican`, `--halcyon`, `--oriel`, `--chime`, `--service`, `--chartroom`, `--starling`, `--regatta`, `--plover`, `--skate`, `--flask`, `--cutwater`, `--demitasse`, `--vellum`, `--parallax`, `--oystercatcher`, `--matchbook`, `--inkwash`, `--sluice`, `--semaphore`, `--lacewing`, `--fulmar`, `--kingfisher`, `--tern`, `--saffron`, `--nacre`, `--bunting`, `--sepia`, `--thimble`, `--cormorant`, `--pipit`, `--stormbird`, `--guillemot`, `--osprey`, `--cinch`, `--vesper`, `--swallow`, `--redstart`, `--wayfarer`, `--trestle`, `--cirrus`, `--marten`, `--horizon`, `--chorus`, `--caldera`, `--dovecote`, `--whorl`, `--shrike`, `--volute`, `--curlew`, `--shear`, `--puffin`, `--whimbrel`, `--siskin`, `--linnet`, `--lark`, `--smew`, `--dunlin`, `--auk`, `--draft`, `--leadline`, `--optical-scale` and `--supper`. The generators rebuild the corresponding source blend, so preserve any manual edits before running. Set the environment variable `BTS_VAULT_OUT` to an empty staging directory for FBX review. Retain existing GUIDs and the established Haven import preset.

## Pelican cockpit

For 69 the Helm supplies a five-dial binnacle. Five depth numerals run along a 270 degree arc. Each dial has a curved crystal and an open pointer. One needle mesh is used at five pivots. Two copies of the Lever mesh move on their own bearings. The host supplies the measured speed, descent, rate of turn, depth, remaining battery and hull condition. No extra packets are needed for cockpit motion.

## Distant platforms

For 40 and 65–67, generate the horizon assemblies last. They reuse the color and three UV layers from Stillwater.blend, Chartroom.blend, Foxglove.blend and Kestrel.blend. The visitor keeps its own pivot and follows the market ship schedule. Only the original close sets carry collision. Check that the transfer is complete before boarding and that diving at the legs still reveals the correct seabed depth.

## Galley

Galley.blend is generated with the same workflow using `--galley`. galley.py uses the shared rolled corner profile from vitrine.py. MarineGalleyChest, MarineGalleyHatch, MarineGalleyStove, MarineGalleyPan and MarineGalleyLid keep the hinge and cookware independent. The four stored fish use existing catch models at runtime.

## Harp Reef and the surface

Harp Reef uses the same two-part export, static colliders only on the arch and blockage, separate moving fragments and a silt setting on VaultFoam. Petrel.hlsl modes 10 and 11 are the two coral colonies, 12 is the arch and 13 sets the blue light on the salvage pot. Local triplanar relief, a shallow vertex sway, and the two authored growth profiles distinguish the colonies. The fluted corals take longer to return. The cut and the arch use the same placement exclusions in the seabed dressing pass.

StylizedOcean.shader draws the surface stain, foam arms, lunar reflection and the thick plate. WinterLead.Edge on the host and client must match iceDistance in the shader. Thin slush elsewhere remains passable. Tides/Events.json uses the existing pelagic and Tides/Relics families. TideVisual adds three plankton layers in the rust patch and six small drifting fragments in the spiral.

## Eight-shell hatch engraving

Run `blender -b --factory-startup -t 6 --python-exit-code 1 --python ArtSource/Haven/rose.py -- <empty-output-folder>`. Blender 5.3 builds a 0.96 m die with 1,048,576 faces and a two-triangle UV projection surface. Cycles projects a positive-Y tangent normal and AO with 12 samples and 9 mm extrusion. The script is the editable high source. Keep the 1024 px PetrelRose normal in linear mode and PetrelRoseWear in linear RGB for AO, roughness and raised metal. Each has mipmaps. Preserve the two existing metadata files when replacing only the PNGs in Resources/Haven.

Saltglass uses mode 1.25 on the Petrel hatch. Local projection follows the hinge. Only the dark backing plate receives the shell pattern. The rim, compass points, handle, lugs and internal door use the shared materials. The normal and wear bake adds no runtime polygons. See the [closed](../../Design/OneMoreDive/Review/VaultDetail.png) and [open](../../Design/OneMoreDive/Review/VaultOpen.png) views.

## Morrow Cut

Modes 14 and 15 in Petrel.hlsl shade the dive gear and living wall. The fixed shell provides collision. Moving ribs have none. Frame 17 in Resources/Haven/Morrow17.png is the VaultPlate shot from TideVaultCheck on the blocked shelf with the suit in its original position. Use the full frame, no HUD. The player photo album is separate.

contact.py synthesizes the short visor impact in Resources/DiveSounds/RimTap.wav, mono at 48 kHz. The paired pattern is local and uses no speech or Story code.

## Night watch

The existing Keel apparition geometry, OldLight tower and equipped fleet mesh are reused for IDs 10, 16 and 53. Nightwatch adds the inverted light and the mechanical dial for ID 49. The float for ID 11 has eight articulated shutter leaves and eight independently timed arms with suction cups. Mode 16 shades the mantle arms. Mode 17 adds mottled chitin to three species with individual shells and common segmented legs. The mason carries an original survey model into the shell nest. No physics or navigation components are copied from the real boat.

## Material details

- The meshes use the family atlas, finish index, lamp bounce and the Cove vertex color attribute. Keep the relative image paths from the blends intact. Use Saltglass, VaultWater, VaultFoam and the shading functions in Petrel.hlsl to review in Unity.
- For the train and cinema upholstery use `foundry.py -- <output-folder> --twill`. This bakes a 12.7 cm herringbone repeat with a woven high surface, a separate plane and padding around the sample. Cycles uses eight samples per texel. `PetrelTwill` is a positive-Y tangent normal and `PetrelYarn` stores occlusion, roughness and warp coverage. Both are 512 square, linear and mipmapped. Mode 51 through 53 on the Saltglass shader use these tiles. Keep the fine weave on upholstery separate from the brass relief.
- The extra brass wear comes from a shared selected-to-active Cycles bake of a periodic 22 cm relief surface onto a two-triangle receiver. The high mesh extends 18 cells past each side of a 512-cell tile. Eight samples, 12 px margin, 1.6 mm cage extrusion and a 3.2 mm ray limit. Generate using `blender -b --factory-startup --python-exit-code 1 --python ArtSource/Haven/foundry.py -- path/to/staging`.
- PetrelRelief is a tangent normal map with positive Y. PetrelSurface stores micro-occlusion, roughness and metal coverage in RGB. Both use linear sampling, mipmaps and repeat. Local triplanar projection holds the wear on moving surfaces. The larger forms still use the family maps and sculpted geometry. Individual unique high resolution bakes for each object remain open.
- Review waterline blending, silhouette and grip alignment in motion, distant geometry and GPU cost on target hardware. The staged views in [the review folder](../../Design/OneMoreDive/Review) are direct Unity camera captures. They do not establish frame rate or player camera clearance.

## Test setup

Use a disposable copy of Assets, Packages and ProjectSettings, changing the copy's company name to **UnchartedIsolatedQA** before launch. Copy HousingCheck.cs, TideVaultCheck.cs and ../LastSignal/DialogueCheck.cs into the scratch Assets folder only. The play tests create a negative slot. Do not point these tests at a user's save or active editor.

Run the matching Unity 6000.7.0f1 editor with `-batchmode -projectPath <scratch> -executeMethod HousingCheck.Run -vault -logFile <file>`. Keep graphics enabled. The harness exits itself. Run `-restoreVault` instead of `-vault` in a second process with the same Library and company name. The equivalent Marine Lab modes are `-marine` and `-restoreMarine`. The recording validator uses `-executeMethod DialogueCheck.Run -quit`. Review the individual checks, engine errors, exit status and captured views.
