# Ocean and Boat Test Guide

## Open the test scene

1. Open `Assets/BelowTheSurface/Scenes/OceanTest.unity`.
2. Enter Play Mode.
3. Click the Game view to capture the mouse.

Controls: **WASD** moves, **Mouse** looks, **Space** jumps, and **Esc** releases the cursor.

A fresh crew starts on Tidefin. Verify all 18 pages under Boat upgrades. In solo, buy Crownfin for $8,000, then Minnow for $12,000. Check later prices against [Passage pacing](PASSAGE_PACING.md). Each following hull adds another 10 slots per diver. Try skipping a hull, reloading a purchase and joining as a second client with the same build. Check that owned Windward and Undertow saves load as Minnow and Sunskip respectively. Early prototype numbers without ownership should load as Crownfin.

Swim to either gunwale on the first two skiffs or to either side step on tiers 3–18. Hold **Space** to surface, then tap **E** once to board. Release **E** immediately and check that the climb finishes without swinging the net. Walk down the center from the cabin to the bow. Start with the anchor down. Aim at the port drum and hold **E** to raise it. With everyone aboard, try jumping and walking off each side while sailing. Release and hold **E** again to stop and lower the anchor. Check both boarding steps after mooring. On Iceblink and tiers 14–18, walk around the cabin on both sides. On Hadal and Solstice, check the stern supports and make sure the external blades and sails leave both swim steps clear. Check the opposite rescue reel, the four spawn points, and both boarding openings during a gale. Check the weather receiver and single bow light switch on Crownfin. On Minnow and up, press **E** on each generator lever independently. Verify the amber deck lamps and the cyan underwater lights, including their saved state.

**Space** swims upward and **Shift** or **C** swims downward. Health and oxygen appear at the bottom right. Depth appears beside the navigation hint at the top center. Press **I** for inventory, **1–8** to select, and **G** to use the selected item. With the first-aid kit equipped, left-click during gameplay to heal. Holding the button or clicking in a menu should never consume another kit. Wait through several wave cycles and verify the character remains grounded while the boat rocks. Horizontal position and yaw are intentionally locked in this prototype; buoyancy still controls vertical motion, pitch, and roll.

## Useful assets

- Ocean region: `Settings/Ocean/CoastalShelf.asset`
- Ocean material: `Materials/Ocean/StylizedOcean.mat`
- The shared boat prefab is `Prefabs/Boats/Tidefin.prefab`.
- Both FBX models are in `Models/Boats/`.
- The Blender exporter lives at `ArtSource/Fleet/build.py` in the repository.

Edit the Coastal Shelf asset while the scene is running to tune wave height, frequency, speed, water colors, opacity, foam, reflection strength, or underwater fog. `WaterHeightSampler.Sample(worldPosition)` returns synchronized CPU-side height, normal, and vertical velocity for later swimming and vehicle physics.

## Regenerate content

Use the [boat export instructions](../../../ArtSource/Fleet/README.md). Unity reimports the models when their files change. The editor's Build Ocean and Boats command replaces the test scene and uses the existing Tidefin prefab.

## Performance target

OceanTest uses one camera-following grid (193×193 vertices or 321×321 on High), up to eight waves and one transparent surface pass. The mesh follows the camera in snapped increments without rebuilding each frame. During a gale, up to 32 active breakers share one additional draw. Check the GTX 1650 / 1080p frame budget in Unity's Profiler during a full gale and in calm weather.

Watch a crest from the side. The lip should lift, separate into spray and leave a broken foam trail. Watch the boat from the bow and broadside to check that the hull rises and rolls with the passing waves. Switch graphics quality during a gale and verify that the near-water motion stays continuous. Dive below the surface, resurface, then let the storm clear. Rain and detached spray should disappear underwater and after the storm.
