# Abyssal angler

## Encounter

In OceanTest, the angler can hunt at 40 m and deeper. A diver needs to be submerged, alive and out of God Mode. Other species can take the next encounter. Silent Fins affect detection. Scatter fish food during the approach or warning to divert the fish. When it commits to a charge, swim across its path.

Adjust **Dive encounters** and **Abyssal angler** on FishSchool. Angler Shake and Angler Darkness each accept zero. The default charge has a 0.6 second direction lock before forward motion. Damage scales the current biome's bite damage. The existing predator interval still governs the cooldown.

## Editing

- `Runtime/Multiplayer/CoopSession.Encounters.cs` controls the host's stalk, warning, locked dash and retreat. The existing dive snapshot includes a hit flag that stays set through retreat for clients that miss an update. Both sides should run the same revision.
- `Runtime/Ocean/AnglerScare.cs` darkens the hunted diver's view and offsets the camera during rendering. Aim is restored at the end of the camera pass. `CoopSession.cs` removes this component on teardown.
- `Runtime/Ocean/AnglerMesh.cs` is the editable procedural model. `DeepPredatorVisual.cs` supplies the existing eel and angler rig. The mouth is at the origin, with the tail along negative Z. The lower jaw hinges 0.94 m behind the bite plane. Skin weights use at most two joints per vertex.
- `Resources/Abyss/Angler.shader` uses the rest positions in UV1 for skin detail. UV0 selects the tissue and intensity. `AnglerWater.shader` draws a depth-tested lure halo and a separate camera overlay. Only high quality uses the short-range shadowless light.
- Run `python ArtSource/Abyss/angler_sounds.py` with NumPy and SciPy to rebuild the four mono cues in `Assets/BelowTheSurface/Resources/DiveSounds`. Preserve the Unity metadata.

## Verification

An isolated Unity 6000.7.0f1 OceanTest run forced a hunt at 48 m, measured 29 damage on contact and no additional damage on a sideways dodge, diverted an approach with bait and switched back to the eel. The camera checks covered aim restoration, the non-target effect path and zero shake. The mesh has 13,407 triangles. Live network play and GPU performance on target hardware still need testing.
