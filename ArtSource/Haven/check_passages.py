"""Run with Blender --background --factory-startup --python-exit-code 1.
Inspect the saved sources and the exact deflated streams imported by Unity.
"""
from pathlib import Path
import struct, zlib, sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from passage_layout import entries
import bpy
import numpy as np

root=Path(__file__).resolve().parent
library=root/'Soundings'
runtime=root.parents[1]/'Assets/BelowTheSurface/Resources/Haven/Soundings'
landmarks=['IceSaddle','DrownedBell','EmberWell','LastWatch']
ridges={f'Cay{i:02}':('Crown' if 10<=i<20 else 'Folded')+str(k-8)
        for i,_,_,_,_,_,k in entries if 8<=k<14}
assert len(ridges)==10 and len(set(ridges.values()))==8
landmarks+=sorted(set(ridges.values()))
names=['Cay%02d'%i for i in range(74)]+landmarks
seen=set()
for path in sorted(library.glob('Shores-*.blend'))+[library/(n+'.blend') for n in landmarks+['PassageRelief']]:
    bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False)
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert meshes and all(len(o.data.polygons)>0 for o in meshes),path
    if path.name.startswith('Shores-'):
        for col in bpy.data.collections:
            if not col.name.startswith('Cay'):continue
            assert col.name not in seen and col.get('Summit') and len(col.objects)>1
            if col.name in ridges:assert col['Summit']==ridges[col.name],col.name
            seen.add(col.name)
            assert (runtime/(col['Summit']+'.soundings')).is_file()
            assert all('Sky visibility' in ob.data.attributes for ob in col.objects),col.name
    elif path.stem=='PassageRelief':
        for name in ('FoldedSlate','LittoralSand'):
            img=bpy.data.images[name]
            assert img.packed_file and tuple(img.size)==(2048,2048)
            assert img.colorspace_settings.name=='Non-Color'
            assert (runtime/(name+'.png')).read_bytes()==bytes(img.packed_file.data)
            assert (runtime/(name+'.png.meta')).exists()
        assert sum(len(m.data.polygons) for m in meshes)>1000000
    else:seen.add(path.stem)
    print('SOURCE',path.name,len(meshes),'meshes',sum(len(m.data.polygons) for m in meshes),'faces',flush=True)
assert set(names)==seen
triangles=0
vertices=0
guids=set()
for name in names:
    path=runtime/(name+'.soundings')
    meta=(runtime/(name+'.soundings.meta')).read_text().splitlines()
    guid=next(row[6:] for row in meta if row.startswith('guid: '))
    assert guid not in guids and len(guid)==32
    guids.add(guid)
    data=zlib.decompress(path.read_bytes(),-15)
    magic,n,count=struct.unpack_from('<4sii',data)
    assert magic==b'SND1' and len(data)==12+64*n+4*count and count%3==0
    v=np.frombuffer(data,'<f4',16*n,12).reshape(-1,16)
    t=np.frombuffer(data,'<i4',count,12+64*n).reshape(-1,3)
    assert np.isfinite(v).all() and t.min()>=0 and t.max()<n,name
    assert np.max(np.abs(np.linalg.norm(v[:,3:6],axis=1)-1))<.002,name
    assert 0<v[:,9].min()<.92 and .96<v[:,9].max()<1.001,name
    q=v[t,:3]
    area=np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1)
    assert area.min()>1.e-10,name
    if name.startswith('Cay'):
        surface=v[v[:,10]==11]
        assert len(surface)>0 and len(surface[np.abs(surface[:,1])<.0001])>=144,name
        assert np.mean(surface[:,4])>.90,name
        # Every open terrain edge belongs to the buried ring. Work on
        # positions rather than indices because the publisher splits normals.
        indices=t[np.all(v[t,10]==11,axis=1)]
        pts,welded=np.unique(v[indices.reshape(-1),:3],axis=0,return_inverse=True)
        faces=welded.reshape(-1,3)
        edges=np.sort(np.concatenate([faces[:,[0,1]],faces[:,[1,2]],faces[:,[2,0]]]),axis=1)
        pairs,counts=np.unique(edges,axis=0,return_counts=True)
        assert counts.max()==2 and (counts==1).sum()==(144 if int(name[3:])>=62 else 224),name
        rim=pts[pairs[counts==1]]
        assert rim[:,:,1].max()<-2.3 and rim[:,:,1].min()>-3.4,name
    triangles+=len(t)
    vertices+=n
print('PASS',len(names),'exports',vertices,'vertices',triangles,'triangles',flush=True)
