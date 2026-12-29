"""Re-export the existing editable flotilla without the retired dynamo.

The source scenes have three named collections, and the second collection
holds two successive builds with Blender's numeric suffixes.  Preserve all
artist edits, UVs, baked corner occlusion, materials and LOD names.
"""
import bpy, json, sys, shutil
from pathlib import Path
from importlib.util import spec_from_file_location, module_from_spec

here=Path(__file__).resolve().parent
root=here.parents[1]
out=root/'Assets/BelowTheSurface/Resources/Fleet'
sys.dont_write_bytecode=True
spec=spec_from_file_location('loft',here.parent/'Tidefin/build.py')
b=module_from_spec(spec)
for part in ('Color','Normal'):
    tex='Tidefin_'+part+'.png'
    (root/'Library/Tidefin').mkdir(exist_ok=True,parents=True)
    shutil.copyfile(root/'Assets/BelowTheSurface/Models/Boats/Tidefin'/tex,root/'Library/Tidefin'/tex)
spec.loader.exec_module(b)
for ship in json.loads((out/'Flotilla.json').read_text(encoding='utf-8-sig'))['ships']:
    name=ship['name']
    bpy.ops.wm.open_mainfile(filepath=str(here/(name+'.blend')),load_ui=False)
    b.scene=bpy.context.scene
    b.ship=name
    b.lamp=bpy.data.materials['FleetGlass']
    near,far,studio,seal=sorted(bpy.data.collections,key=lambda c:c.name)
    near.hide_viewport=far.hide_viewport=seal.hide_viewport=False
    levels=[list(near.objects)]
    for j in (1,2):
        levels.append([ob for ob in far.objects if ob.name.endswith('.%03d'%j)])
    assert sum(map(len,levels))==len(near.objects)+len(far.objects),[ob.name for ob in far.objects]
    for objects in levels:
        retired=[ob for ob in objects if 'Dynamo' in ob.name]
        assert len(retired)<=1
        if retired:objects.remove(retired[0])
        assert len(objects)>6 and any(ob.active_material==b.lamp for ob in objects)
    b.export(levels,seal.objects[0])
    shutil.copy2(b.tmp/(name+'.fbx'),out/(name+'.fbx'))
    print('REFIT',name,flush=True)
