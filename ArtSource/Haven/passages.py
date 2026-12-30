"""Blender 5.2 --background --factory-startup --python-exit-code 1 -P passages.py -- 0 1 2 3 4 5 6
Author a separate scene for each group. Keep the summit assets linked by their
Soundings identifiers. The shared chart uses the same tidal contour as the sculpt.
"""
from pathlib import Path
import sys,struct,zlib,uuid
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from publish_soundings import chunk,OUT,SOURCES
from soundings_tools import *
from passage_layout import RINGS, entries
from mathutils.bvhtree import BVHTree
from soundings_coast import ring_body, windbreak
import numpy as np

names=['Mariana','Northwind','BellDeep','Blackwater','Southreach','HomeWaters','Outcrops']
def shore(i,a):
    if i>=62:
        j=i-62
        return (14+j%4*1.45)*(1+.135*sin(3*a+j)+.091*cos(2*a-j)+.063*sin(7*a+j*.65))+4.4
    phase=i*2.399963
    return 1+.093*sin(3*a+phase)+.071*cos(2*a-phase)+.049*sin(7*a+.7*phase)+.018*cos(13*a+phase)

def headwall(group,i,A,B,point):
    # Tilt a run of weathered columns together along a single bedding plane.
    # The high shoulder tapers into a beach on the lee side. The middle of
    # either face stays free of rocks for a safe approach and a view inland.
    rng=random.Random(i*8333+552)
    ridge=8<=entries[i][-1]<14
    cold=group==1
    ochre=group==3
    high=rng.choice((-1,1))
    scale=rng.uniform(.65,1.18)
    palette=('9d7648','c39259','9a6444') if ochre else (
        ('516379','627284','6b8690') if cold else ('586270','79766e','665e54'))
    for side in (-1,1):
        phase=rng.uniform(.17,.72)
        arc=phase if side==1 else pi-phase
        tilt=(rng.uniform(-.45,-.18) if ridge else rng.uniform(-.24,-.09))*side
        peak=(.58 if cold else .43)*scale*B*(1 if side==high else .59)
        for k in range(8):
            a=arc+side*(k-3.5)*.122
            reach=B*(.21+.055*sin(k+i))
            base=point(a,-reach)
            w=B*(rng.uniform(.09,.152) if ridge else rng.uniform(.081,.139))
            h=max(3,peak*(1-.14*abs(k-3.4))*rng.uniform(.76,1.29))
            # Low eroded spurs at the foot of a mountain. Keep the tall
            # stacks on the islands where they are the main landmark.
            if ridge:h=min(h*.46,w*(1.45+.68*sin(a*5.79+i)**2))
            elif k==3:h*=1.68
            tone=rng.choice(palette)
            rows=[]
            wind=rng.random()*tau
            for j,(v,r,light) in enumerate(((-2.3/h,1.23,.43),(.04,1.15,.62),(.26,1,.77),(.43,.91,.85),
                       (.47,.84,.61),(.51,.9,.83),(.73,.71,.94),(.91,.64,.76),(.99,.54,1.07),(1,.43,1.12))):
                row=[]
                for l in range(17):
                    u=l*tau/17
                    dent=.11*sin(u*4+wind)+.064*sin(u*7+wind)+.04*sin(2.65*j+u*3)
                    rad=w*r*(1+dent)
                    if ridge:
                        rad*=.93+.29*(1-v)
                        height=h*(v+.185*cos(u+.69)*v+.076*dent)
                        depth=.93*sin(u)*rad+.218*height
                    else:
                        height=h*(v+.08*cos(u+.69)*v+.027*dent)
                        depth=.86*sin(u)*rad+.135*height
                    p=base+V(cos(u)*rad+tilt*height,height,depth)
                    crown=cold and j>=8
                    color='d9effa' if crown else '799047' if j>=8 and not ochre else tone
                    row.append((p,tint(color,light*(.91+.11*cos(u-.74)+.7*dent)),v))
                rows.append(row)
            ring_body('Split cape',rows,1,True)
            if not cold and (not ochre or k==2) and k%2==0:
                cap=sum((p[0] for p in rows[-1]),V(0,0,0))/17
                windbreak(cap,rng.uniform(4.6,9.9),i*69+k*51+side)
        # Fans of wind-bent trees rooted on the upper sand, away from the water.
        if cold or ochre:continue
        for j in range(5):
            p=point(arc+side*(.14*j-.32),-.096*B)
            windbreak(p,rng.uniform(3.6,8.9),i*783+j)

def summit(i):
    # Bake contact from the actual summit Unity will instance, in the same
    # local reference frame. Keep it out of the terrace draw and collider.
    if i>=62:
        name='Skerry'+str(i-62)
        scale=(1,1,1)
    else:
        _,x,z,A,B,angle,k=entries[i]
        if k<8:
            name=['KeeperPoint','WestWood','Cascade','GullArch','LanternArch',
                  'HighFalls','Seracs','IceWall'][k]
            u=A/[115,139,198,139,139,161,139,139][k]
            v=B/[72,77,89,51,54,98,99,99][k]
            scale=(u,min(u,v)*(.89 if k==2 else 1),v)
        elif k<14:
            name=('Crown' if 10<=i<20 else 'Folded')+str(k-8)
            scale=(A*.33,B*.79,B*.47)
        else:
            name='Skerry'+str(k-14)
            scale=(A/26,B/17,B/26)
    blob=zlib.decompress((OUT/(name+'.soundings')).read_bytes(),-15)
    tag,n,idx=struct.unpack_from('<4sii',blob)
    assert tag==b'SND1'
    points=np.frombuffer(blob,'<f4',n*16,12).reshape(-1,16)[:,:3]*scale
    faces=np.frombuffer(blob,'<i4',idx,12+64*n).reshape(-1,3)
    return points,faces,name,scale

def contact(i,col,v,t,objects,sources):
    peaks,faces,name,scale=summit(i)
    col['Summit']=name
    col['SummitScale']=list(scale)
    tree=BVHTree.FromPolygons(np.vstack((v[:,:3],peaks)).tolist(),
                              np.vstack((t,faces+len(v))).tolist(),all_triangles=True)
    # Fibonacci directions over the sphere, bent into the normal hemisphere.
    dirs=[]
    for j in range(12):
        y=(2*j+1)/12-1
        r=sqrt(1-y*y)
        dirs.append(V(r*cos(j*2.399963),y,r*sin(j*2.399963)))
    for j,(p,n) in enumerate(zip(v[:,:3].tolist(),v[:,3:6].tolist())):
        n=Vector(n)
        p=Vector(p)+n*.016
        dark=0
        for d in dirs:
            ray=(d+n).normalized()
            dist=tree.ray_cast(p,ray,5.4)[3]
            if dist is not None:dark+=(1-dist/5.4)*.068
        v[j,9]=max(.32,1-dark)
    # Retain the point-domain bake in the editable file. Unity gets the
    # split-normal version stored in the alpha of its mesh colour stream.
    offset=0
    for obj,ids in zip(objects,sources):
        g=obj.data
        if len(ids) and ids.max()<len(g.vertices):
            ao=np.ones(len(g.vertices),dtype='f')
            np.minimum.at(ao,ids,v[offset:offset+len(ids),9])
            g.attributes.new(name='Sky visibility',type='FLOAT',domain='POINT').data.foreach_set('value',ao)
        offset+=len(ids)
    assert offset==len(v) and v[:,9].min()<.99 and v[:,9].max()>.95
    print('Occlusion',i,len(v),round(float(v[:,9].mean()),4),flush=True)

def wrack(i,group,A,B,point,verts,faces):
    # Set every stone against the actual triangulated slope. Use a separate
    # stream of randomness so the other sculpted features don't move.
    rng=random.Random(81713+i*9781)
    bvh=BVHTree.FromPolygons(verts,faces)
    def ground(a,d):
        q=point(a,d)
        hit,_,_,_=bvh.ray_cast(V(q.x,10,q.z),V(0,-1,0),20)
        return q if hit is None else hit
    chips=[];tri=[];pigment=[]
    def pebble(p,r,c,a):
        h=r*rng.uniform(.29,.56)
        w=r*rng.uniform(.54,.81)
        def worn(u,y):
            theta=u+.08*y
            s=cos(y*pi*.5)*(.96+.046*sin(u*3+a)+.032*sin(4*theta+3*y))
            x=s*r*cos(theta)
            z=s*w*sin(theta)
            pigment.append(tint(c,.72+.27*y+.11*cos(theta-a)))
            return p+V(x*cos(a)-z*sin(a),h*(sin(y*pi*.5)+.11*s*cos(u)-.08),
                       z*cos(a)+x*sin(a))
        data,polys=sphere_grid(12 if r>.1 else 9,7 if r>.1 else 5,worn)
        n=len(chips)
        tri.extend(tuple(n+k for k in face) for face in polys)
        chips.extend(data)
    count=7 if i>=62 else 23
    for j in range(count):
        a=tau*(j+rng.uniform(.05,.94))/count
        depth=rng.uniform(.92,2.34) if i>=62 else rng.uniform(.56,4.61)
        scale=rng.uniform(.098,.227)
        palette=('658295','b8cdda','517691','e1e7df') if group==1 else (
            ('a07041','b49568','eaac6b','694f38') if group==3 else
            ('747472','968570','6b6a65','d1bba0','b9a47d'))
        for k in range(7):
            at=a+rng.uniform(-.9,1.5)/A
            p=ground(at,-depth+rng.uniform(-.53,.49))
            pebble(p,scale*rng.uniform(.66,1.19)*(.82**k),rng.choice(palette),at+rng.uniform(-.6,.6))
        if group!=1 and i<62 and j%2==0:
            d=rng.uniform(5.3,7.75)
            for k in range(2):
                p=ground(a+.42*k/A,-d+.12*k)
                tuft('Wind-bent marram',p-V(0,.041,0),rng.uniform(.23,.61),i*911+j*41+k)
    mesh('Storm shingle',chips,tri,pigment,1)

def build(group,i,A,B):
    small=i>=62
    rng=random.Random(7267+823*i)
    name=f'Cay{i:02}'
    col=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    start=set(bpy.context.scene.objects)
    salt=group==1
    sand=('e3c88a','b4c7ce','f4da9e','e1ab66','edcd8d','dac18b','dbbd86')[group]
    grass=('909453','b2cacc','7d9548','bc8f57','8b9c54','80884d','99864c')[group]
    n=144 if small else 224
    def point(a,d):
        r=max(.045,shore(i,a)+d/B)
        u=A*r*cos(a)
        v=B*r*sin(a)
        # The seabed starts .23 m beneath the waterline and slopes .30 m/m.
        # Roll the wet sand into that surface, then bury the open boundary
        # before the six-metre drop on even the smallest salvage banks.
        scour=.135+.025*sin(5*a+i)+.014*cos(9*a-i)
        h=-.30*d-scour*max(0,d-.73)**2 if d>0 else min(1.28,-.15*d)
        if d<0:
            wind=.33*sin(3*a+i)+.21*cos(7*a+i)+.32*sin(u*.118+v*.15+i)+.08*sin(.85*u+.41*v)
            h+=min(1,-d/9)*wind
        return V(u,h,v)
    verts=[(0,.91,0)];faces=[];colors=[grass];detail=[1]
    radii=[-.8*B,-.65*B,-.51*B,-.4*B,-.32*B,-.26*B,-.21*B,-.164*B,-.132*B,-.092*B,-.06*B,-.04*B,-.024*B,-.013*B,0]
    if small:radii=[-9,-5,-3.7,-2.6,-1.75,-.88,0]
    radii.extend((.65,1.37,2.1,3.05,4.15))
    for j,d in enumerate(radii):
        for k in range(n):
            a=tau*k/n
            p=point(a,d)
            # The lip is continuous all the way around. The wet bank rolls
            # into shell sand and a windward band of marram dunes.
            blend=max(0,min(1,(-d-5+1.7*sin(6*a+i)+2.2*sin(13*a-i))*.22))
            shade=1+.044*sin(p.x*1.8+.6*p.z)+.034*cos(p.z*2.91)+rng.uniform(-.032,.03)
            tone=tuple(u+(v-u)*blend for u,v in zip(rgb(sand),rgb(grass)))
            colors.append(tint(tone,shade*(.73+.27*min(1,max(0,p.y+.43)))))
            detail.append(blend)
            verts.append(p)
            l=1+j*n+k
            r=1+j*n+(k+1)%n
            faces.append((l-n,r-n,r,l) if j else (0,r,l))
    ob=mesh('Tidal terrace',verts,faces,colors,0,detail=detail)
    ob['horizon']=11
    wrack(i,group,A,B,point,verts,faces)
    # Broken strata flank the coves. Bury each first slab in the sand, then
    # taper the cluster to pebbles. Leave two broad, opposing landing beaches.
    for j in range(3 if small else 12):
        a=2.4*j+.593*i
        if abs(cos(a))<.45:continue
        d=-rng.uniform(1.6,3.9) if small else -rng.uniform(5.2,14.5)
        base=point(a,d)
        stoneColor=rng.choice(('687582','8a939d','526378') if salt else
            ('a77348','b68952','d19c64') if group==3 else ('746c60','606b6a','8b8982'))
        pscale=rng.uniform(.23,.56) if small else rng.uniform(1.05,3.53)
        for t in range(4):
            s=pscale*(.65**t)
            p=point(a+t*pscale/A,d+.62*pscale*t)
            stone('Tilted bed',p+V(0,.24*s,0),(s,s*rng.uniform(.52,1.53),s*.72),stoneColor,
                  (14,-degrees(a)+17,15),i*433+j*12+t)
        if not salt and not small:
            for t in range(3):tuft('Salt grass',point(a-.018*t,d-1.6),rng.uniform(.55,1.15),i*512+j*9+t)
    if not small:headwall(group,i,A,B,point)
    objects=[o for o in bpy.context.scene.objects if o not in start]
    for o in objects:
        bpy.context.scene.collection.objects.unlink(o)
        col.objects.link(o)
    bpy.context.view_layer.update()
    dg=bpy.context.evaluated_depsgraph_get()
    data=[];indexes=[];offset=0;sources=[]
    for o in objects:
        v,t=chunk(o,dg,sources)
        data.append(v);indexes.append(t+offset);offset+=len(v)
    v=np.vstack(data);t=np.vstack(indexes)
    assert np.isfinite(v).all() and np.min(t)>=0 and np.max(t)<len(v)
    tri=v[t,:3]
    t=t[np.linalg.norm(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]),axis=1)>1.e-8]
    contact(i,col,v,t,objects,sources)
    payload=struct.pack('<4sii',b'SND1',len(v),len(t)*3)+v.tobytes()+t.tobytes()
    path=OUT/(name+'.soundings')
    path.write_bytes(zlib.compress(payload,6,wbits=-15))
    meta=Path(str(path)+'.meta')
    if not meta.exists():
        template=(OUT/'Skerry0.soundings.meta').read_text().splitlines()
        template[1]='guid: '+uuid.uuid5(uuid.NAMESPACE_URL,'BelowTheSurface/Cay/'+name).hex
        meta.write_text(chr(10).join(template)+chr(10))
    print(name,len(v),len(t),flush=True)
    # A spaced-out contact sheet in the source file. Game coordinates reside
    # exclusively in the chart, so they do not introduce precision loss here.
    for o in objects:
        o.location+=V((i%5)*810,((i//5)%3)*790,0)

for arg in sys.argv[sys.argv.index('--')+1:]:
    group=int(arg)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.scene.unit_settings.system='METRIC'
    if group==6:
        for i in range(62,74):build(group,i,1,1)
    else:
        for j,(x,z,A,B,angle,model) in enumerate(RINGS[group]):
            build(group,group*10+j,A,B)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES/('Shores-'+names[group]+'.blend')),compress=True)
