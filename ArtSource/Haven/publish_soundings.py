"""Run Blender in background with --factory-startup --python-exit-code 1 -P this_file -- [ids].
Use --export <id> to export an edited .blend without reauthoring it.
All mark transforms stay in Unity. Only evaluated local-space geometry is published.
"""
from pathlib import Path
import sys, struct, zlib
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
import numpy as np
from soundings_tools import *
from mathutils.bvhtree import BVHTree

SOURCES=here/'Soundings'
OUT=here.parents[1]/'Assets/BelowTheSurface/Resources/Haven/Soundings'
names=['FirstLight','SunWindow','GreenPassage','BrokenHold','TwinPeaks','JellyDrift',
       'SulfurChimneys','FallenRing','LastSignal','KestrelChannel','Hemlock','Spruce','Juniper',
       'Schist','Gneiss','Granite','Marram','Eelgrass','SeaAster','Shingle','ReefRoots','Cascade','KeeperPoint']+['Divide'+str(i) for i in range(6)]
names+=['WestWood','GullArch','LanternArch','HighFalls','Seracs','IceWall','TarnPass']
names+=['Skerry'+str(i) for i in range(12)]
names+=['IceSaddle','DrownedBell','EmberWell','LastWatch']
# Keep the six Divide vistas for the original menu. A fixed island can
# share a chart shape with a glacial one while using a different skyline.
mountains=['Folded0','Folded1','Folded3','Folded4','Folded5','Crown1','Crown2','Crown3']
names+=mountains
for folder in (SOURCES,OUT): folder.mkdir(exist_ok=True,parents=True)

def shore(i):
    if i==20:
        for x,z,rx,rz in ((-24,5,7.18,7.19),(0,5.68,6.49,3.03)):
            verts=[];colors=[];faces=[]
            for j in range(13):
                for k in range(64):
                    a=tau*k/64
                    step=j/12
                    wave=.028*sin(7*a+.25*j)+.038*sin(a*16+step)+.031*cos(5*a-2*step)
                    r=.93+wave+.09*step**2+.033*sin(1.56*j)
                    verts.append((x+r*rx*cos(a),-.96-step,z+r*rz*sin(a)))
                    colors.append(tint('657578',.97-.39*step+.12*sin(7*a+.58*j)))
                    q=(k+1)%64+64*j
                    p=k+64*j
                    if j: faces.append((p-64,q-64,q,p))
            mesh('Stratified roots',verts,faces,colors,1)
    elif i<13: fir(names[i],(0,0,0),1,i*100+3)
    elif i<16: stone(names[i],(0,0,0),(1,1,1),seed=291*i)
    elif i<18: tuft(names[i],(0,0,0),1,71,i==17)
    elif i==18:
        for j in range(3):
            stem=V(cos(j*tau/3)*.21,1-j*.13,sin(j*tau/3)*.21)
            tube('Aster | bowed stem',[(0,-.06,0),stem*.47+V(-.04,0,0),stem],[.017,.012,.008],'697a27',sides=6)
            for k in range(7):
                a=k*tau/7
                orb('Aster | petal',stem+V(cos(a),.28,sin(a))*.074,(.059,.019,.031),'ffb733' if j!=1 else 'e98f72',rot=(0,-degrees(a),15),rings=4,sides=6)
            orb('Aster | pollen',stem+V(0,.036,0),(.048,.03,.048),'ac6630',rings=4,sides=7)
    else: orb('Water worn quartz',(0,0,0),(1,1,1),'eeece3',sides=9,rings=5)

def shallows():
    rng=random.Random(871)
    def station(x,z):
        for ob in bpy.context.scene.objects:
            if 'seat' not in ob: ob['seat']=[x,z]
    for j,(x,z,s) in enumerate(((.85,-.34,1.05),(-1.43,.42,.83))):
        p=V(x,0,z)
        for k in range(5):
            a=j+.37+k*tau/5
            ray=V(cos(a),0,sin(a))
            branch=[p+s*(ray*.052*i+V(.02*sin(a*i),.024+.032*sin(.64*i),0)) for i in range(7)]
            tube('Ochre star | ray',branch,[s*t for t in (.078,.073,.068,.051,.036,.023,.008)],'df5923',sides=14)
            for i in range(1,5):
                orb('Ochre star | spine',branch[i]+V(0,(.089-.012*i)*s,0),(.011,.009,.011),'ffd387',sides=8,rings=4)
        orb('Ochre star | disc',p+V(0,.04,0),(.11*s,.069*s,.11*s),'ec7733')
        station(x,z)
    for sign in (-1,1):
        for j in range(12):
            x,z=rng.uniform(3.98,6.65)*sign,rng.uniform(-3.4,5.7)
            s=rng.uniform(.56,1.45)
            for level in (0,1):
                stone('Wave cut shelf',(x,s*level*.43,z),(s*(1.41-.19*level),s*(.61-.32*level),s*1.17),rot=(6,14,sign*9))
            if j%3==0:
                for n in range(7):
                    o=V(x+s*.08*(n-3),s*.51,z+s*.11*sin(n))
                    tube('Tube sponge',[o,o+V(0,.12,.04),o+V(.023*n,.13+.18*sin(n)**2,.11)],[.054,.041,.036],'d27d55' if n%2 else 'c55543')
            station(x,z)
            x-=sign*s*1.43
            tuft('Ribbon bed',(x,-.055,z),rng.uniform(.4,1.33),15+j,True)
            station(x,z)
        for j in range(43):
            x,z=sign*rng.uniform(.61,3.75),rng.uniform(-2.3,4.71)
            s=rng.uniform(.03,.18)
            orb('Pebble',(x,0,z),(s,.48*s,.78*s),rng.choice(['dacfaf','515762','968679','665c53']),rot=(7,j*77,-6),sides=10,rings=6)
            station(x,z)

def array(data,attr,dims,dtype='f'):
    out=np.empty(len(data)*dims,dtype)
    data.foreach_get(attr,out)
    return out.reshape(-1,dims)

def chunk(o,dg,source=None):
    obj=o.evaluated_get(dg)
    g=obj.data
    g.calc_loop_triangles()
    ix=array(g.loops,'vertex_index',1,'i')[:,0]
    tri=array(g.loop_triangles,'loops',3,'i')
    pos=array(g.vertices,'co',3)
    n=array(g.corner_normals,'vector',3)
    m=np.array(obj.matrix_world,dtype='f')
    pos=pos@m[:3,:3].T+m[:3,3]
    n=n@np.linalg.inv(m[:3,:3])
    n/=np.maximum(1.e-7,np.linalg.norm(n,axis=1,keepdims=True))
    if np.linalg.det(m[:3,:3])<0: tri=tri[:,::-1]
    # Shared smooth vertices stay shared. Split hard edges, chamfers and caps.
    pairs=np.column_stack((ix,np.rint(n*5000).astype('i')))
    unique,rev=np.unique(pairs,axis=0,return_index=False,return_inverse=True)
    tri=rev.reshape(-1)[tri]
    ids=unique[:,0]
    if source is not None: source.append(ids)
    norm=unique[:,1:]*.0002
    idx=np.array([0,2,1])
    sign=np.array([1,1,-1])
    v=pos[ids][:,idx]*sign
    norm=norm[:,idx]*sign
    col=array(g.color_attributes['Pigment'].data,'color',4)[ids]
    det=array(g.attributes['Relief'].data,'value',1)[ids]
    kind=o.get('horizon',o['surface'])
    if kind==8:
        # Timber runs parallel to the longest axis of each individual stave.
        axes=np.linalg.eigh(np.cov(v.T))[1]
        grain=(v-v.mean(axis=0))@axes
        uv=np.column_stack((grain[:,2],grain[:,1]+grain[:,0]))
    else: uv=np.column_stack((v[:,0]+v[:,1]*.67,v[:,2]-v[:,1]*.79))
    detail=np.column_stack((np.full(len(ids),kind),det,uv,np.tile(o.get('seat',[0,0]),(len(ids),1))))
    return np.column_stack((v,norm,col,detail)).astype('<f4'),tri.astype('<i4')

def publish(i):
    dg=bpy.context.evaluated_depsgraph_get()
    vertices=[];indices=[];base=0
    for o in bpy.context.scene.objects:
        if o.type!='MESH' or o.hide_render: continue
        v,t=chunk(o,dg)
        vertices.append(v)
        indices.append(t+base)
        base+=len(v)
    v=np.vstack(vertices); t=np.vstack(indices)
    tri=v[t,:3]
    area=np.linalg.norm(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]),axis=1)
    t=t[area>1.e-10]
    assert len(t) and np.isfinite(v).all() and np.min(t)>=0 and np.max(t)<len(v)
    # Bake short-range contact against neighboring parts in the evaluated scene.
    tree=BVHTree.FromPolygons(v[:,:3].tolist(),t.tolist(),all_triangles=True)
    directions=[Vector(d).normalized() for d in ((.55,.69,.45),(-.68,.42,-.60),(.49,.41,-.77),(-.36,.78,.5),(.05,1,-.11))]
    for j,(p,n) in enumerate(zip(v[:,:3].tolist(),v[:,3:6].tolist())):
        pt=Vector(p); normal=Vector(n)
        origin=pt+.008*normal
        cover=0
        for direction in directions:
            ray=(direction+normal*.72).normalized()
            if ray.dot(normal)<.08:continue
            dist=tree.ray_cast(origin,ray,1.45)[3]
            if dist is not None: cover+=.145*(1-dist/1.45)
        v[j,9]=max(.38,1-cover)
    if 23<=i<=28 or i==35 or names[i] in mountains:
        scale=np.array((213,161,400))
        v[:,:3]/=scale
        v[:,3:6]*=scale
        v[:,3:6]/=np.maximum(.00001,np.linalg.norm(v[:,3:6],axis=1,keepdims=True))
    payload=struct.pack('<4sii',b'SND1',len(v),len(t)*3)+v.tobytes()+t.tobytes()
    (OUT/(names[i]+'.soundings')).write_bytes(zlib.compress(payload,5,wbits=-15))
    print('SOUNDINGS',i,names[i],len(v),'vertices',len(t),'triangles',flush=True)

def generate(i,edited=False):
    file=str(SOURCES/(names[i]+'.blend'))
    if edited: bpy.ops.wm.open_mainfile(filepath=file)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.preferences.filepaths.save_version=0
        bpy.context.scene.name=names[i]
        bpy.context.scene.unit_settings.system='METRIC'
        random.seed(83019+i)
        fields.seed_set(83019+i)
        if i==0: shallows()
        elif names[i] in mountains:
            import soundings_summits
            soundings_summits.build(names[i])
        elif i>=48:
            import passage_relics
            passage_relics.build(i)
        elif i>=29:
            import soundings_coast
            soundings_coast.build(i)
        elif i>=21:
            distant=__import__('soundings_'+('falls' if i==21 else 'keeper' if i==22 else 'ranges'))
            distant.build(i)
        elif i>=10: shore(i)
        else:
            author=__import__('soundings_'+('relics' if i in (3,7,8) else 'isle' if i==9 else 'gardens'))
            author.build(i)
            if i==9:
                dock_lantern(V(-26.47,3.59,-.05))
        bpy.context.view_layer.update()
        for area in bpy.context.screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.shading.color_type='VERTEX'
                space.shading.show_cavity=True
                if names[i] in mountains:
                    space.clip_end=5000
                    space.region_3d.view_distance=1850
                else:
                    space.region_3d.view_distance=18 if i<10 or i>=48 else 3
        bpy.ops.wm.save_as_mainfile(filepath=file,compress=True)
    publish(i)

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for index in ([int(a) for a in args if a!='--export'] or range(len(names))):
        generate(index,'--export' in args)
