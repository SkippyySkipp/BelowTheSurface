"""Run in Blender after exporting hulls. Read the actual glass in the editable models.
The reserved strip excludes cabin glazing, nav signals and crystal emitters.
Usage from repo root: blender -b --factory-startup --python ArtSource/Fleet/deck_lamps.py -- output.json
"""
import bpy,json,sys
from pathlib import Path
from mathutils import Vector

art=Path(__file__).resolve().parents[1]
target=Path(sys.argv[sys.argv.index('--')+1])
files=[art/k/(k+'.blend') for k in ['Tidefin','Crownfin']]+sorted((art/'Fleet').glob('*.blend'))
ships=[]
for source in files:
    bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=False,use_scripts=False)
    levels=[]
    for obj in bpy.data.objects:
        if obj.type!='MESH' or 'Lantern glass' not in obj.name:continue
        m=obj.data
        corners=m.uv_layers['Trim'].data
        ids=sorted({l.vertex_index for l in m.loops if .124<corners[l.index].uv.x<.376 and .829<corners[l.index].uv.y<.951})
        assert len(ids)%16==0,(source.stem,len(ids))
        lamps=[]
        for j in range(0,len(ids),16):
            points=[m.vertices[i].co for i in ids[j:j+16]]
            lo=sum(points[:8],Vector())/8
            hi=sum(points[8:],Vector())/8
            size=(hi.z-lo.z)/.315
            assert .25<size<2 and abs(lo.x-hi.x)+abs(lo.y-hi.y)<1e-4
            assert all(abs((v-lo).length-.143*size)<.0001 for v in points[:8])
            x,y,z=lo.lerp(hi,.169/.315)
            lamps.append(dict(zip('xyzw',[round(v,4) for v in (-x,z,-y,size)])))
        if lamps:
            # Where available, keep one bow lamp and the first paired cabin
            # lights at the head of the list for the physical bounce lights.
            if len(lamps)>3:
                bow=max(range(len(lamps)),key=lambda idx:lamps[idx]['z'])
                lamps.insert(0,lamps.pop(bow))
            levels.append(lamps)
    if levels:
        assert len(levels)==3 and levels[0]==levels[1]==levels[2],source.stem
        print('LAMP TABLE',source.stem,len(levels[0]),flush=True)
        ships.append(dict(name=source.stem,lamps=levels[0]))
target.write_text(json.dumps(dict(boats=ships),indent=2)+'\n',encoding='utf8')
