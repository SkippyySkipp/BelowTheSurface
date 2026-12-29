# Nautilus field test

Open OceanTest with a disposable hosted save. The base Tidefin prefab owns BoatPrefab for the full fleet. The existing Crownfin ownership check includes later hulls. Keep all peers on the same build.

## Play route

1. Verify Boat Gear page 2 is locked on Tidefin. Upgrade to Crownfin and buy Nautilus for $6,000. Pages 3–5 include lift and depth upgrades, lighting and repair stock. Propellers are on the last Boat Gear page.
2. Follow the next-drop bearing to the 38 m shelf for at least 18 m of clear water. Fully lower the anchor. At the display over the upgrades crate, press E to lower the cabin to 12 m. Press E during travel to stop. Down selects a deeper target and Up selects a shallower one. Press E to confirm or R to return home once stopped. The gear shop can also start or stop the lift. Wait for 12 m or deeper and a stopped winch.
3. Swim to the orange arch. Hold E for about 1.03 seconds to open the zipper, swim to the center of the vestibule and hold E to seal it. Allow five seconds for equalization. Release and hold E to open the other seal. Walk through until it reseals. Return through the inner seal to flood and exit. An empty chamber left at the wrong pressure prepares itself when E is held at the door.
4. Check oxygen recovery, walking, and visor pressure in the dry room. The orange terminal is the fish market, the blue terminal sells gear and the gold locker opens personal storage. E at the medical berth restores 50 HP and oxygen. R at deck storage provides 20 HP. Both use a personal 45 second cooldown.
5. Face the brass switchboard at the back. E toggles the cabin lights and U toggles upgraded underglow. With the final lighting upgrade, B selects a searchlight, P cycles off, wide and spot, and the arrows aim the selected light. Only lamp state and aim are sent to peers.
6. Use E on the blue-green socket beside the entrance with a purchased vacuum. The orange socket takes a personal lifeline. E disconnects either. To use automatic chamber retrieval, cycle Emergency rescue under Boat Gear to Chamber and attach to that socket. Clear both lines before moving the habitat.
7. Below 30 HP a living diver can be carried. A healthy teammate aims at them and holds E. R releases. At the outside zipper release E and hold it again to send the patient through a free airlock. The rescuer stays outside. Use a medical kit below the surface. On a dry deck or at home, living divers recover 5 HP per second automatically.
8. A predator that sees its target cross the open exterior seal can make a single pass at a front window. Check the glass rating at the deck lift or inspect the damaged pane. Hold E facing damaged glass for repairs. At zero integrity, occupants in the main room face lethal damage. The flooded habitat locks. Bring a panel from deck controls, approach the outside of the damaged port, hold E to fit glass, seal, repair pressure equipment, restore power and start drainage. Missing materials permit slower emergency work. Stand clear of the seals until pressure returns.

## Data and art

BoatPrefab on Assets/BelowTheSurface/Prefabs/Boats/Tidefin.prefab holds the shared price tables, lift rates, cycle times, damage, lights and repair timing. PlayerHealth holds the injury, treatment and movement tuning. BoatTestPlayer holds rescue speeds and safety margin. Personal rescue choice lives in FishingProfile. Shared gear and the PressureHull record use the hosted boat hold. Intact deployments reset to the folded cradle on reload. A wreck is restored only when the current location has enough vertical clearance. Otherwise use the deck panel to service it.

### Habitat upgrades

Stow the bell before fitting a wider pressure hull. This keeps the chamber, crew and lift clearance stable throughout each dive. The saved pressure level controls the footprint, while the existing motor and light levels can advance independently.

| Pressure level | Rated depth | Diameter at the equator | Added fittings |
| --- | --- | --- | --- |
| I | 100 m | 9.00 m | Brass ports, blue oak cabin, compass deck |
| II | 150 m | 9.81 m | Reinforcing belts and collars |
| III | 200 m | 10.62 m | Paired ballast tanks |
| IV | 250 m | 11.43 m | Crown plates and impact guards |

Lowering upgrades add pumps under the hull. Retrieval upgrades add drums to the hoist. Lighting upgrades install keel rings and then four steerable lamps. The instrument lamps follow each beam mode. The ceiling, airlock and external lights run on separate circuits.

### Model and lighting

Run `build.py` in Blender 5.2 background mode to regenerate the editable `Nautilus.blend`, the three studio previews and `Resources/DiveBell/Nautilus.fbx`. Keep the named GEO meshes and linear corner colours on export. Blender bakes short-range ambient occlusion into the pigments. Runtime materials share the boat's 2K colour and normal maps, including the individual deck board and marine paint strips. The mesh UVs follow the layout in `ArtSource/Tidefin/build.py`. The Blender previews show the full set of modules at their authoring scale. Play Mode shows the installed width and equipment.

Unity builds a separate collision mesh at runtime, including all four sealed windows. The two airlock seals allow one diver at a time. The pressure shader handles gathering the flaps, folding the hull, glass damage and wet surfaces. The dry viewing pocket keeps the surrounding biome's fog, water colour and depth lighting active through the glass. Searchlights and keel wash use the same DiveBeam budget as the fleet.

The diver rig uses procedural hand IK. Run sound.py with Python to regenerate the three original mono effects in Resources/DiveSounds. All other effects reuse the game's own library.

## Validation

ArtSource/Fleet/Tests/FleetCheck.cs runs in a separate disposable copy as Assets/FleetCheck.cs using Unity Editor batch Play Mode and FleetCheck.Run. Do not install the harness in the live game. The two-diver tests simulate a second character inside one host process.

Keep physical multiplayer validation separate. Test two machines with mixed equipment, both user roles, a simultaneous purchase, simultaneous lock requests, emergency queue order, a disconnect on each side of the seals, death during transfer, control contention and late joining during a breach. Test real headset audio, first-person reach at extreme angles, difficult rescue paths, interrupted saves, and GPU performance at 1080p on the target hardware.

## Animation authoring

InnerRunner.anim and OuterRunner.anim trace the two waterproof sliders. Cradle.anim cinches the deployment sleeve. Select the clips under Assets/BelowTheSurface/Resources/DiveBell in Unity to inspect the tracks. The lock and winch sample normalized progress in either direction. Pressure.shader handles fabric deformation and roll-up. To rebake the clips, copy BakeMotion.cs to Assets in the disposable Unity project and run the editor method BakeMotion.Run. Copy the three .anim assets back while retaining their existing metadata.

The integration run checked the slider end positions and rotation at the arch, and both the stowed and partly deployed sleeve. The camera shots in PlayMode are staged captures. The reusable model is the imported Nautilus FBX prefab. Its runtime assembly adds the physical boundaries and interactive systems. The cabin returns to a folded state on a normal reload. Confirm the behavior under your intended save and recovery conditions before release.
