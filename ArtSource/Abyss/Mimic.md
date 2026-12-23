# Belljaw

The false prize at the pressure limit uses the ordinary swimming fish until the host confirms a grab. During the reveal, `OceanSign.Lure` renders this animal. The storm's diver impersonator is a separate encounter.

## Asset layout

* `Mimic.blend` contains the game mesh and hidden displaced sculpt. The 180 parametric charts on both versions share a UV layout. The Blender material reads the exported texture files relative to the source.
* `Resources/Abyss/Mimic.fbx` contains one triangulated mesh facing local +Z, with imported smooth normals. Atlas UVs are in channel 0. Channel 1 holds signed jaw and membrane weights. Generating lightmap UVs for this mesh would overwrite the animation data.
* `MimicPaint` is 4096 × 4096 sRGB pigment. `MimicNormal` is a 4096 × 4096 positive-Y tangent normal map. The sculpt and the normal bake use the same physical displacement function. The baker uses the chart derivatives to account for both stretch and shear, so it doesn't have to cast projection rays between interlocking teeth.
* `MimicSurface` is a linear 2048 × 2048 texture. Red combines 32-sample Cycles ambient occlusion on the assembled game mesh with fine cavity shading. Green is roughness. Blue is the pulsing emission mask. The skin, iris, gums, enamel and fins have different roughness responses. All surfaces are dielectric.
* `Mimic.shader` uses the existing diver light and underwater fog. The jaw rotates with the attack phase. Only visual vertices move. Damage, contact position, the disguised fish and loot remain under the existing host rules.

## Reproduce the assets

Run these commands from the project root with Python, NumPy, SciPy, OpenCV and Blender 4.5. This regenerates the assets and replaces the Blender source file. Keep the Unity metadata so normal import, compression and GUIDs survive.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 4.5/blender.exe'
python ArtSource/Abyss/mimic.py game
& $blender --background --factory-startup --python-exit-code 1 --python ArtSource/Abyss/mimic_blender.py
python ArtSource/Abyss/mimic.py bake
& $blender --background --factory-startup --python-exit-code 1 --python ArtSource/Abyss/mimic_blender.py -- source
```

Intermediate files stay under `Library/MimicBake`. Run the FleetCheck Play Mode suite in an isolated copy to check the mesh, imported attributes, maps, rendered colors, lure capture, and Steam snapshot decoding. Compare the EncounterBelljaw, EncounterLure, EncounterFangs and EncounterLurking views in its Logs folder.
