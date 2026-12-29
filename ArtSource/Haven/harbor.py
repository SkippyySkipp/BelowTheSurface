"""Blender 5.3. Run Discoveries/patina.py --haven first. X east, +Y inland."""
import os
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Discoveries'))
sys.argv.insert(1,'--haven')
sys.dont_write_bytecode=True
if '--horizon' in sys.argv:
    sys.path.insert(0,str(Path(__file__).resolve().parent))
    from horizon import build_horizon
    build_horizon()
    sys.exit(0)
from nacre import *
sys.path.insert(0,str(Path(__file__).resolve().parent))
from lodge import lodge
from veranda import waterfront,lanterns,lantern,binding
random.seed(85711)
mat.name='Harbor'
def ring(i,n):return X*cos(i*tau/n)+Y*sin(i*tau/n)
def band(p,r,h,c,n=16):
    tube([p+Z*z*h for z in (0,.15,.86,1)],[r*a for a in (.94,1,1,.94)],c,n)
def palm(p,h):
    path=[p+Z*t*h+X*h*(.24*t*t-.14*t) for t in [i/10 for i in range(11)]]
    for i in range(10):
        r=h*(.057-i*.003)
        tube([path[i],path[i+1],path[i+1]+Z*.03],[r*.82,r,r*.73],0 if i%2 else 1,8)
    p=path[-1]
    for k in range(12):
        d=ring(k*5,12)
        u=Z.cross(d)
        rings=[]
        for i in range(10):
            t=i/9
            a=p+h*(d*(t*.57)+Z*(.22*sin(pi*t*.84)-t*t*(.26-.025*k)))
            w=h*(.004+.082*sin(t*pi)**.6)*(1 if i%2 else .79)
            rings.append([a-u*w,a+Z*w*.32,a+u*w,a-Z*w*.04])
        sweep(rings,8 if k%3 else 6,False,True)
    for i in range(4):orb(p+ring(i,4)*.14-Z*.14,(.1,.11,.14),9,6)
def reefwall():
    # Explicit horizontal sections. Scaling this unit-depth shelf to the local
    # seabed must never scale the radial profile vertically.
    for i in range(18):
        p=ring(i,18)*8.48
        r=R(1.82,2.48)
        sweep([[p*(.95+.42*z)+ring(j,9)*r*k*R(.92,1.08)-Z*z for j in range(9)]
            for z,k in [(0,.87),(.11,1.08),(.39,1.11),(.82,1.29),(1.14,1.46)]],4,True,True)
    sweep([[ring(j,26)*radius-Z*z for j in range(26)] for radius,z in [(8.92,0),(13,1.2)]],5,True,True)
def sprig(p,h,f):
    for j in range(4):
        d=ring(j,4)*R(.14,.29)
        t=Z.cross(d).normalized()
        path=[]
        for k in range(8):
            u=k/7
            w=.008+.102*sin(u*pi)**.62
            q=p+d*u+Z*h*u+t*.064*sin(7*u+f)
            path.append([q+t*w,q+d*w,q-t*w,q-d*w*.24])
        sweep(path,8 if f%4 else 6,False,True)
    if f%3==0:
        for j in range(4):
            d=ring(j,4)*.24
            tube([p,p+Z*.31,p+d+Z*.51,p+d+Z*.64],[.039,.057,.032,.062],9,7)
            orb(p+d+Z*.64,.048,15,6)
def iceberg():
    # Scalloped ice vault with a swimmable channel beneath the frozen arch
    for s in (-1,1):
        p=X*4.15*s
        for j in range(7):
            q=p+Y*(j-3)*1.34
            rock(q-Z*3.4,R(1.14,2.17),R(3.52,5.72),13)
            tube([q-Z*.81,q-Z*3.4,q-Z*7.32],[1.84,1.59,.31],13,7,True,.15)
            tube([q+Z*.46,q+Z*1.13,q+Z*R(1.21,2.09)],[1.68,1.31,.91],10,7,False,.1)
    for j in range(5):
        p=Y*(j-2)*1.32
        beam(p-X*4,p+X*4,1.93,1.47,13,True,.11)
        for k in range(6):
            q=p+X*R(-3,3)
            tube([q,q-Z*.81,q-Z*R(1.13,2.13)],[.51,.3,.027],13,7,False)
        rock(p+X*R(-.8,.8)+Z*.51,1.66,R(.46,1.56),10,False)
# A square bay of the work pier. Leave the lanterns and bollards separate so
# only plank spans change when fitting the last board to the vessel.
def wharf():
    for j in range(10):
        y=-1.665+.37*j
        box((0,y,.011),(3.694,.362,.19),1 if j%4 else 0)
        for s in (-1,1):
            post((s*1.64,y,.103),.026,.01,11,False,6)
    for s in (-1,1):
        x=1.56*s
        beam((x,-1.85,-.22),(x,1.85,-.22),.23,.29,0,False)
        y=1.72*s
        box((0,y,-.159),(3.698,.212,.22),3,False)
        box((0,1.825*s,-.13),(3.696,.041,.064),7,False)
        for k in (-1,1):
            beam((k*1.64,y,-1.18),(k*.61,y,-.245),.138,.15,0,False)
            post((k*1.6,y,-3.9),.15,3.84,0,False,9)
            for h in (-1.44,-.47):band(V((k*1.6,y,h)),.169,.088,11,9)
def wharf_post(light):
    post((0,0,-3.8),.155,4.51,0,True,10)
    for z,c in [(-1.64,2),(-.43,11),(.18,7),(.625,11 if light else 7)]:
        band(Z*z,.169,.076,c,10)
    if light:
        binding(Z*.438,.166,3,.026)
        lantern(Z*(.71+.301*1.03),1.03)
    else:
        binding(Z*.34,.166,4,.026)
        band(Z*.694,.18,.064,3,10)
        band(Z*.755,.155,.041,7,10)
        band(Z*.795,.094,.022,2,10)
def wharf_rail():
    path=[X*((j/12-.5)*3.7)+Z*(.46-.16*sin(j*pi/12)) for j in range(13)]
    tube(path,.041,12,8,True)
    # Woven seizings at the ends.
    for j,s in [(0,1),(-1,-1)]:
        p=path[j]+X*s*.20-Z*.024
        tube([p-X*.046,p+X*.046],.056,12,8)
def cove():
    # Littoral shelf with a broken basalt skirt and a pale tide line
    for z,r,h,c in [(-4.8,13,4.4,4),(-.51,12.8,.36,5),(-.21,12.47,.21,12)]:
        tube([Z*z,Z*(z+h*.48),Z*(z+h)],[r,r*.99,r*.96],c,52,True,.018)
    for i in range(55):
        d=ring(i,55)
        if d.y<-.94:continue
        p=d*R(12.55,13.23)-Z*2.38
        rock(p,R(.68,1.45),R(1.98,3.15),4 if i%3 else 5,False)
        if i%4==0 and d.y>0:
            for a in range(4):
                q=d*R(10.72,11.65)+X*R(-.52,.52)
                rock(q,R(.33,.77),R(.26,1.23),6 if a%2 else 8,False)
    # Pull the beach under the porch and expose the apron pilings to the water.
    for part in (kit.body,kit.detail):
        for p in part.v:
            if p.y<0:
                p.y*=.736
                if p.y< -6.22 and abs(p.x)<7.61:p.z=min(p.z,.015)
    waterfront()
def house():
    lodge()
    box((0,7.2,2.24),(10.23,.24,4.28),11)
    for j in range(16): box((-4.82+j*.64,7.04,2.15),(.62,.16,4.1),2,False)
    for z in [.31,3.93]:
        box((0,5.38,z),(9.68,3.29,.21),0)
        box((0,5.38,z+.106),(9.75,3.36,.054),7,False)
    box((0,5.38,.49),(9.41,3.04,.14),12,False)
    for x in [-4.68,4.68]:
        for y in [3.82,6.92]:post((x,y,.32),.097,3.66,7)
    for i in range(33):
        p=V((R(-4.35,4.35),R(5.9,6.68),.56))
        rock(p,R(.18,.53),R(.21,.72),4,False)
        sprig(p,R(.45,1.09),i)
def tower():
    tube([Z*z for z in (-1,.42,1,6,6.8)],[1.65,1.57,1.25,.91,1.42],10,18,True)
    for z,r,c,h in [(.24,1.62,4,.57),(1.9,1.22,9,.62),(4.46,1.058,9,.62),(6.62,1.64,2,.3),(6.97,1.11,7,.14),(7.1,.85,15,1.1),(8.21,1.28,7,.18)]:band(Z*z,r,h,c,18)
    for i in range(12):
        p=ring(i,12)
        post(p*1.52+Z*6.91,.034,.72,7,False)
        post(p*.88+Z*7,.057,1.3,11,False)
    hoop(Z*7.62,X*1.52,Y*1.52,.047,7,32)
    tube([Z*8.37,Z*8.66,Z*9.42],[1.32,1.01,.085],2,18)
    orb(Z*9.51,.16,7)
def garden():
    for i in range(6):palm(ring(i,6)*1.23,R(1.4,2.56))
    rock(V(),.81,.78,5,True)
    for i in range(8):
        p=ring(i,8)*.77+Z*.36
        for j in range(6):orb(p+ring(j,6)*.12,(.107,.11,.12),9 if i%2 else 10,6)
        orb(p+Z*.08,.092,15,6)
def table():
    for z,r,c,h in [(0,.55,0,.12),(.12,.25,1,.49),(.49,.34,7,.16),(.64,.99,0,.12),(.76,1.01,7,.04),(.796,.952,1,.038)]:
        post(Z*z,r,h,c,True,24)
    for k in range(8):
        p=ring(k,8)*.78
        beam(p+Z*.85,p*.23+Z*.85,.044,.016,7,False)
    hoop(Z*.85,X*.81,Y*.81,.018,7,36)
    for s in (-1,1):
        box((1.53*s,0,.47),(.48,1.57,.15),1)
        for y in (-.56,.56):post((1.53*s,y,.01),.129,.42,0)
def legacy_cap(p):
    for z,r,c,h in [(0,.14,11,.11),(.09,.13,15,.31),(.38,.17,7,.08),(.455,.083,2,.095)]:
        band(p+Z*z,r,h,c,8)
    for i in range(4): post(p+ring(i,4)*.125,.015,.42,0,False,5)
def annex():
    for z,c in [(0,0),(.23,1),(2.87,2),(3.11,7)]:
        box((0,0,z),(6.54,2.54,.24),c)
        box((0,0,z+.09),(6.68,2.67,.063),7,False)
    for s in [-1,1]:
        for t in [-1,1]:
            p=X*(3.16*s)+Y*(1.16*t)
            post(p,.114,3.17,0)
            for z in (.37,2.7):band(p+Z*z,.15,.14,7)
            legacy_cap(p+Z*3.23)
    for i in range(21):
        p=V((R(-2.94,2.94),R(-.91,.91),.27))
        rock(p,R(.086,.27),R(.12,.54),4,False)
        sprig(p,R(.4,.72),i)
def badge():
    for z,r,c in [(0,.39,11),(.09,.353,7),(.164,.33,2)]:post(Z*z,r,.088,c,True,16)
    shell((0,0,.25),.73,14)
    hoop((0,0,.55),X*.46,Z*.46,.041,7,32)
from collector import ship
import surface_grain
grain_samples=surface_grain.read()
# Reuse the exact Tidefin strips, material codes, split normals and corner AO.
# Separate the planted and mineral surfaces, which use their own Nacre relief.
import ast
sys.path.insert(0,str(root.parent/'Fleet'))
from finish import finish
source=root.parent/'Tidefin'/'build.py'
tree_def=ast.parse(source.read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[node for node in tree_def.body
    if (isinstance(node,ast.FunctionDef) and node.name=='atlas') or
       (isinstance(node,ast.Assign) and getattr(node.targets[0],'id',None)=='woods')],type_ignores=[]),str(source),'exec'))
lacquer=bpy.data.materials.new('FleetLacquer')
lacquer.use_nodes=True
nt=lacquer.node_tree
coat=nt.nodes.get('Principled BSDF')
for key in ['Color','Normal']:
    node=nt.nodes.new('ShaderNodeTexImage')
    node.image=bpy.data.images.load(str(root.parents[1]/'Assets/BelowTheSurface/Models/Boats/Tidefin'/('Tidefin_'+key+'.png')))
    node.image.pack()
    if key=='Color':nt.links.new(node.outputs[0],coat.inputs['Base Color'])
    else:
        node.image.colorspace_settings.name='Non-Color'
        nm=nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(node.outputs[0],nm.inputs[1])
        nt.links.new(nm.outputs[0],coat.inputs['Normal'])
lens=bpy.data.materials.new('FleetGlass')
lens.use_nodes=True
bulb=lens.node_tree.nodes.get('Principled BSDF')
bulb.inputs['Emission Color'].default_value=(1,.55,.19,1)
bulb.inputs['Emission Strength'].default_value=2
def dress(objects):
    for ob in objects:
        m=ob.data
        m.materials.append(lacquer)
        m.materials.append(lens)
        layer=m.uv_layers.active.data
        model=ob.name.removesuffix('Solid').removesuffix('Trim')
        residence=model in ('Pavilion','Manor','Estate')
        architecture=residence or model.startswith(('Marine','Lagoon')) or model in ('WharfLight','WharfDeck','WharfPost','WharfRail','SkiffGangway','WorkGangway','Cove','Gallery','Seaward','Windrose','Outcrop','HarborDesk','FishLectern','TideKey','SeaPalm','OldLight','Breakwater')
        if architecture:
            fabrics=getattr(kit.detail,'fabrics',{}) if ob.name.endswith('Trim') else {}
            # Additional two channels identify a surface and a per-piece tonal
            # variation. Splitting per component prevents colour jumps at bevels.
            grains=surface_grain.layout(m,grain_samples)
            m.uv_layers.new(name="Surface",do_init=False)
            layer=m.uv_layers[0].data
            surface=m.uv_layers[1].data
        mineral=model in ('Skirt','Floes')
        roles={0:'cedar',1:'honey',2:6,3:'dark',7:3,9:5,10:4,11:14,12:'rope',13:13,14:6,15:8}
        if model.startswith('Wharf'):roles.update({0:'oak',1:'deck',10:'rope'})
        if model=='Annex':roles.pop(12)
        if model=='Corsair':roles[10]=4
        if model=='Beacon':roles[10]=12
        if model=='Icebow':roles[4]=1
        for f in m.polygons:
            u,v=layer[f.loop_start].uv
            index=int(u*4)+4*int(v*4)
            role=roles.get(index)
            if architecture:
                seed=grains[f.vertices[0]]
                # Keep the fleet oak, cedar, deck, bronze and cordage strips.
                role={0:'oak',1:'deck' if f.center.z<.24 or residence else 'honey',2:'blue',3:'dark',
                    7:3,9:2,10:4,11:0,12:'rope',15:8}.get(index)
                code=fabrics.get(f.vertices[0],index)
                for k in f.loop_indices:surface[k].uv=(code,seed)
            if mineral or role is None:continue
            if model in ('Annex','Grove') and index in (6,8,9):continue
            if model=='Annex' and index==7 and f.center.z>3:role='cedar'
            f.material_index=2 if index==15 else 1
            for k in f.loop_indices:
                x,y=layer[k].uv
                u=(4*x-index%4-.018)/.964
                v=(4*y-index//4-.018)/.964
                if isinstance(role,str):
                    if architecture:
                        u=.05+.24*seed+.66*u if role!='rope' else .38+.24*u
                    else:u=.16+.68*u if role!='rope' else .38+.24*u
                layer[k].uv=atlas(role,u,v)
        m.uv_layers.active_index=0
    finish(objects,1 if residence else 0)
    if architecture:
        from bake_lodge import bounce
        bounce(objects,lanterns)

oldmake=Part.make
def ledges(mesh):
    # Thin stone beds follow the actual outside facets, even when the shelf
    # stretches down to a deeper seabed. Only the old solid cooks collision.
    from mathutils.bvhtree import BVHTree
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    rng=random.Random(8321)
    beds=0
    for face in mesh.polygons:
        pts=[mesh.vertices[v].co.copy() for v in face.vertices]
        top=max(v.z for v in pts)
        if top<-.43 or top>-.09 or face.normal.z<.24:continue
        side=V((face.normal.x,face.normal.y,0))
        if side.length<.08:continue
        side.normalize()
        if side.dot(face.center)<8.9:continue
        pts.sort(key=lambda p:p.z)
        if abs(pts[1].z-pts[0].z)<1e-5:pts.reverse()
        a,b,c=pts
        if abs(b.z-c.z)>.0001 or abs(a.z-b.z)<.15:continue
        if rng.random()<.43:continue
        u=rng.uniform(.51,.78)
        left,right=a.lerp(b,u),a.lerp(c,u)
        if (right-left).length<.69:continue
        # Bury the back of the ledge in the face. Skip facets already buried
        # under another basalt column at the same point.
        center=left.lerp(right,.5)
        if tree.ray_cast(center+side*7,-side)[2]!=face.index:continue
        half=rng.uniform(.033,.066)
        reach=rng.uniform(.062,.117)
        rings=[]
        for t,width in [(.08,.24),(.23,.81),(.57,1),(.81,.72),(.94,.18)]:
            chord=b.lerp(c,t)
            k=u+(t-.45)*.038
            p=a.lerp(chord,k)
            down=(chord-a)*half*width
            nose=side*reach*width
            root=p-side*.061
            rings.append([root-down,p-down,p+nose*.94-down*.36,
                          p+nose+down*.31,p+nose*.56+down,root+down])
        sweep(rings,4 if beds%4 else 5,False,True)
        beds+=1
    assert beds>=16,beds
    print('BASALT',beds,'inset ledges')

def audit(self,name):
    if name=='SkirtTrim' and not self.v:ledges(bpy.data.objects['SkirtSolid'].data)
    ob=oldmake(self,name)
    mesh=ob.data
    assert all(p.area>0 for p in mesh.polygons)
    uv=mesh.uv_layers.active.data
    for f in mesh.polygons:
        a,b,c=[uv[i].uv for i in f.loop_indices]
        assert abs((b-a).cross(c-a))>1e-11
        assert len({(int(u.x*4),int(u.y*4)) for u in (a,b,c)})==1
    if name.endswith("Trim"):
        dress([bpy.data.objects[name[:-4]+"Solid"],ob])
    return ob
if '--housing' in sys.argv:
    from residences import build
    build(dress)
    sys.exit(0)
Part.make=audit
# Load the production texture inputs first. A review build can then write
# the selected FBXs to an isolated folder without touching their GUIDs.
if os.getenv('BTS_VAULT_OUT') and any(flag in sys.argv for flag in
        ('--key','--skirt','--lamps','--draft','--leadline','--optical-scale','--supper','--collectors','--wardrobe')):
    kit.out=Path(os.environ['BTS_VAULT_OUT']).resolve()
    kit.out.mkdir(exist_ok=True,parents=True)
if '--tidepool' in sys.argv:
    from tidepool import build_tidepool
    build_tidepool()
    sys.exit(0)
if '--windwatch' in sys.argv:
    from windwatch import build_windwatch
    build_windwatch()
    sys.exit(0)
if '--gangways' in sys.argv:
    from gangway import build_gangways
    if os.getenv('BTS_VAULT_OUT'):
        kit.out=Path(os.environ['BTS_VAULT_OUT']).resolve()
        kit.out.mkdir(parents=True,exist_ok=True)
    build_gangways()
    random.seed(18491)
    lanterns.clear()
    for key,make in [('WharfDeck',wharf),('WharfPost',lambda:wharf_post(False)),('WharfRail',wharf_rail)]:
        export(key,make,0)
    sys.exit(0)
if '--lagoon' in sys.argv:
    from lagoon import build_lagoon
    build_lagoon()
    sys.exit(0)
if '--drifter' in sys.argv:
    from drifter import build_drifter
    build_drifter()
    sys.exit(0)
if '--wardrobe' in sys.argv:
    from wardrobe import build_wardrobe
    build_wardrobe()
    sys.exit(0)
if '--harp' in sys.argv:
    from harp import build_harp
    build_harp()
    sys.exit(0)
if '--morrow' in sys.argv:
    from morrow import build_morrow
    build_morrow()
    sys.exit(0)
if '--nightwatch' in sys.argv:
    from nightwatch import build_nightwatch
    build_nightwatch()
    sys.exit(0)
if '--moult' in sys.argv:
    from moult import build_moult
    build_moult()
    sys.exit(0)
if '--lifeline' in sys.argv:
    from lifeline import build_lifeline
    build_lifeline()
    sys.exit(0)
if '--davit' in sys.argv:
    from davit import build_davit
    build_davit()
    sys.exit(0)
if '--sprat' in sys.argv:
    from sprat import build_sprat
    build_sprat()
    sys.exit(0)
if '--folio' in sys.argv:
    from folio import build_folio
    build_folio()
    sys.exit(0)
if '--wren' in sys.argv:
    from wren import build_wren
    build_wren()
    sys.exit(0)
if '--stillwater' in sys.argv:
    from stillwater import build_stillwater
    build_stillwater()
    sys.exit(0)
if '--foxglove' in sys.argv:
    from foxglove import build_foxglove
    build_foxglove()
    sys.exit(0)
if '--kestrel' in sys.argv:
    from kestrel import build_kestrel
    build_kestrel()
    sys.exit(0)
if '--brine' in sys.argv:
    from brine import build_brine
    build_brine()
    sys.exit(0)
if '--pelican' in sys.argv:
    from pelican import build_pelican
    build_pelican()
    sys.exit(0)
if '--halcyon' in sys.argv:
    from halcyon import build_halcyon
    build_halcyon()
    sys.exit(0)
if '--oriel' in sys.argv:
    from oriel import build_oriel
    build_oriel()
    sys.exit(0)
if '--chime' in sys.argv:
    from chime import build_chime
    build_chime()
    sys.exit(0)
if '--service' in sys.argv:
    from service import build_service
    build_service()
    sys.exit(0)
if '--chartroom' in sys.argv:
    from chartroom import build_chartroom
    build_chartroom()
    sys.exit(0)
if '--starling' in sys.argv:
    from starling import build_starling
    build_starling()
    sys.exit(0)
if '--regatta' in sys.argv:
    from regatta import build_regatta
    build_regatta()
    sys.exit(0)
if '--plover' in sys.argv:
    from plover import build_plover
    build_plover()
    sys.exit(0)
if '--skate' in sys.argv:
    from skate import build_skate
    build_skate()
    sys.exit(0)
if '--flask' in sys.argv:
    from flask import build_flask
    build_flask()
    sys.exit(0)
if '--cutwater' in sys.argv:
    from cutwater import build_cutwater
    build_cutwater()
    sys.exit(0)
if '--demitasse' in sys.argv:
    from demitasse import build_demitasse
    build_demitasse()
    sys.exit(0)
if '--vellum' in sys.argv:
    from vellum import build_vellum
    build_vellum()
    sys.exit(0)
if '--parallax' in sys.argv:
    from parallax import build_parallax
    build_parallax()
    sys.exit(0)
if '--oystercatcher' in sys.argv:
    from oystercatcher import build_oystercatcher
    build_oystercatcher()
    sys.exit(0)
if '--matchbook' in sys.argv:
    from matchbook import build_matchbook
    build_matchbook()
    sys.exit(0)
if '--inkwash' in sys.argv:
    from inkwash import build_inkwash
    build_inkwash()
    sys.exit(0)
if '--sluice' in sys.argv:
    from sluice import build_sluice
    build_sluice()
    sys.exit(0)
if '--semaphore' in sys.argv:
    from semaphore import build_semaphore
    build_semaphore()
    sys.exit(0)
if '--lacewing' in sys.argv:
    from lacewing import build_lacewing
    build_lacewing()
    sys.exit(0)
if '--fulmar' in sys.argv:
    from fulmar import build_fulmar
    build_fulmar()
    sys.exit(0)
if '--kingfisher' in sys.argv:
    from kingfisher import build_kingfisher
    build_kingfisher()
    sys.exit(0)
if '--tern' in sys.argv:
    from tern import build_tern
    build_tern()
    sys.exit(0)
if '--saffron' in sys.argv:
    from saffron import build_saffron
    build_saffron()
    sys.exit(0)
if '--nacre' in sys.argv:
    from nacre_reef import build_nacre
    build_nacre()
    sys.exit(0)
if '--bunting' in sys.argv:
    from bunting import build_bunting
    build_bunting()
    sys.exit(0)
if '--sepia' in sys.argv:
    from sepia import build_sepia
    build_sepia()
    sys.exit(0)
if '--thimble' in sys.argv:
    from thimble import build_thimble
    build_thimble()
    sys.exit(0)
if '--cormorant' in sys.argv:
    from cormorant import build_cormorant
    build_cormorant()
    sys.exit(0)
if '--pipit' in sys.argv:
    from pipit import build_pipit
    build_pipit()
    sys.exit(0)
if '--stormbird' in sys.argv:
    from stormbird import build_stormbird
    build_stormbird()
    sys.exit(0)
if '--guillemot' in sys.argv:
    from guillemot import build_guillemot
    build_guillemot()
    sys.exit(0)
if '--osprey' in sys.argv:
    from osprey import build_osprey
    build_osprey()
    sys.exit(0)
if '--cinch' in sys.argv:
    from cinch import build_cinch
    build_cinch()
    sys.exit(0)
if '--draft' in sys.argv:
    from draft import build_draft
    build_draft()
    sys.exit(0)
if '--supper' in sys.argv:
    from supper import build_supper
    build_supper()
    sys.exit(0)
if '--optical-scale' in sys.argv:
    from optics import build_optics
    build_optics()
    sys.exit(0)
if '--leadline' in sys.argv:
    from leadline import build_leadline
    build_leadline()
    sys.exit(0)
if '--vesper' in sys.argv:
    from vesper import build_vesper
    build_vesper()
    sys.exit(0)
if '--swallow' in sys.argv:
    from swallow import build_swallow
    build_swallow()
    sys.exit(0)
if '--redstart' in sys.argv:
    from redstart import build_redstart
    build_redstart()
    sys.exit(0)
if '--wayfarer' in sys.argv:
    from wayfarer import build_wayfarer
    build_wayfarer()
    sys.exit(0)
if '--auk' in sys.argv:
    from auk import build_auk
    build_auk()
    sys.exit(0)
if '--dunlin' in sys.argv:
    from dunlin import build_dunlin
    build_dunlin()
    sys.exit(0)
if '--smew' in sys.argv:
    from smew import build_smew
    build_smew()
    sys.exit(0)
if '--lark' in sys.argv:
    from lark import build_lark
    build_lark()
    sys.exit(0)
if '--linnet' in sys.argv:
    from linnet import build_linnet
    build_linnet()
    sys.exit(0)
if '--siskin' in sys.argv:
    from siskin import build_siskin
    build_siskin()
    sys.exit(0)
if '--whimbrel' in sys.argv:
    from whimbrel import build_whimbrel
    build_whimbrel()
    sys.exit(0)
if '--puffin' in sys.argv:
    from puffin import build_puffin
    build_puffin()
    sys.exit(0)
if '--shear' in sys.argv:
    from shear import build_shear
    build_shear()
    sys.exit(0)
if '--curlew' in sys.argv:
    from curlew import build_curlew
    build_curlew()
    sys.exit(0)
if '--volute' in sys.argv:
    from volute import build_volute
    build_volute()
    sys.exit(0)
if '--shrike' in sys.argv:
    from shrike import build_shrike
    build_shrike()
    sys.exit(0)
if '--whorl' in sys.argv:
    from whorl import build_whorl
    build_whorl()
    sys.exit(0)
if '--dovecote' in sys.argv:
    from dovecote import build_dovecote
    build_dovecote()
    sys.exit(0)
if '--caldera' in sys.argv:
    from caldera import build_caldera
    build_caldera()
    sys.exit(0)
if '--chorus' in sys.argv:
    from chorus import build_chorus
    build_chorus()
    sys.exit(0)
if '--trestle' in sys.argv:
    from trestle import build_trestle
    build_trestle()
    sys.exit(0)
if '--cirrus' in sys.argv:
    from cirrus import build_cirrus
    build_cirrus()
    sys.exit(0)
if '--marten' in sys.argv:
    from marten import build_marten
    build_marten()
    sys.exit(0)
if '--galley' in sys.argv:
    from galley import build_galley
    build_galley()
    sys.exit(0)
if '--gannet' in sys.argv:
    from gannet import build_gannet
    build_gannet()
    sys.exit(0)
if '--curios' in sys.argv:
    from curios import build_curios
    build_curios()
    sys.exit(0)
if '--soundings' in sys.argv:
    from soundings import build_soundings
    build_soundings()
    sys.exit(0)
if '--vault' in sys.argv:
    from tidevault import build_vault
    build_vault()
    sys.exit(0)
if '--optics' in sys.argv:
    from marine import optics,specimens
    export('MarineScope',optics,0)
    export('MarineVials',specimens,0)
    sys.exit(0)
if '--honors' in sys.argv:
    from marine import distinction
    for i in range(3):export('MarineHonor'+str(i),lambda:distinction(i),0)
    sys.exit(0)
if '--habitats' in sys.argv:
    from marine import sanctuary,garden_kit
    export('MarineSanctuary',sanctuary,0)
    for i in range(4):
        export('MarineGarden'+str(i),lambda:garden_kit(i),0)
    sys.exit(0)
if '--capture' in sys.argv:
    from marine import harness
    export('MarineHarness',harness,0)
    sys.exit(0)
if '--rescue' in sys.argv:
    from marine import ghost_lobe,salvage
    export('MarinePort',lambda:ghost_lobe(-1),0)
    export('MarineStarboard',lambda:ghost_lobe(1),0)
    export('MarineRoll',salvage,0)
    sys.exit(0)
if '--marine' in sys.argv:
    from marine import wall_chart
    export('MarineStudy',wall_chart,0)
    sys.exit(0)
if '--key' in sys.argv:
    from headlands import key
    kit.index=0
    lanterns.clear()
    random.seed(9301)
    export('TideKey',key,0)
    sys.exit(0)
if '--crossing' in sys.argv:
    from headlands import key, palm, light, wreck
    for j,(name,build_prop) in enumerate([('TideKey',key),('SeaPalm',palm),('OldLight',light),('Breakwater',wreck)]):
        kit.index=j
        lanterns.clear()
        random.seed(9301+j)
        export(name,build_prop,0)
    sys.exit(0)
if '--lectern' in sys.argv:
    from desk import lectern
    export('FishLectern',lectern,0)
    sys.exit(0)
if '--desk' in sys.argv:
    from desk import desk
    export('HarborDesk',desk,0)
    sys.exit(0)
if '--shore' in sys.argv:
    from seaward import loggia,compass,outcrop
    kit.index=0
    export("Seaward",loggia,0)
    lanterns.clear()
    export("Windrose",compass,0)
    export("Outcrop",outcrop,0)
    sys.exit(0)
pier_parts=[('WharfDeck',wharf),('WharfLight',lambda:wharf_post(True)),('WharfPost',lambda:wharf_post(False)),('WharfRail',wharf_rail)]
models=[('Cove',cove),('Gallery',house),('Beacon',tower),('Grove',garden),('Cup',badge),('Skirt',reefwall),('Floes',iceberg),('Table',table),('Annex',annex)]+[(k,lambda i=i:ship(i)) for i,k in enumerate(['Clipper','Corsair','Survey','Icebow','Nautilus'])]
if '--collectors' in sys.argv:
    for j,(key,fn) in enumerate(models[9:]):
        random.seed(8795+j)
        kit.index=j
        export(key,fn,0)
    # Keep the existing spaced display transforms. Collections and materials
    # are editor-only and must not change the launch origin in any FBX.
    for key,fn in models[9:]:
        group=bpy.data.collections.new(key)
        bpy.context.scene.collection.children.link(group)
        for suffix in ('Solid','Trim'):
            ob=bpy.data.objects[key+suffix]
            for link in list(ob.users_collection):
                link.objects.unlink(ob)
            group.objects.link(ob)
    source=Path(__file__).resolve().with_name('CollectorFleet.blend')
    for image in bpy.data.images:
        if image.packed_file:
            file=Path(bpy.path.abspath(image.filepath))
            if not file.is_file():continue
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(file,source.parent).replace(chr(92),'/')
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',source.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/source.name),compress=True,relative_remap=False)
    sys.exit(0)
def fit_lamps():
    # Keep unrelated meshes, custom data, transforms and packed images.
    import tempfile
    target=Path(os.environ['BTS_HAVEN_SOURCE']).resolve()
    source=Path(__file__).resolve().with_name('Harbor.blend')
    assert target!=source.parent and kit.out!=out,"Review in a separate output folder"
    kit.index=len(models)+1
    random.seed(18491)
    kit.body,kit.detail=Part(),Part()
    wharf()
    lanterns.clear()
    export('WharfLight',lambda:wharf_post(True),0)
    assert len(lanterns)==1
    names=['WharfLightSolid','WharfLightTrim']
    with tempfile.TemporaryDirectory() as folder:
        library=str(Path(folder)/'Lamps.blend')
        bpy.data.libraries.write(library,{bpy.data.objects[n].data for n in names})
        bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=False,use_scripts=False)
        with bpy.data.libraries.load(library) as (data,items):
            assert set(names)<=set(data.meshes)
            items.meshes=names[:]
        for name,mesh in zip(names,items.meshes):
            ob=bpy.data.objects[name]
            old=ob.data
            assert old.users==1 and len(mesh.materials)==len(old.materials)
            for i,material in enumerate(old.materials):mesh.materials[i]=material
            ob.data=mesh
            bpy.data.meshes.remove(old)
            mesh.name=name
        bpy.ops.outliner.orphans_purge(do_recursive=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(target/source.name),compress=True)
if '--skirt' in sys.argv:
    # Refit the same solid used in the game. Rebuilding every model before
    # it would also advance the old procedural layout's random stream.
    target=Path(os.environ['BTS_HAVEN_SOURCE']).resolve()
    source=Path(__file__).resolve().with_name('Harbor.blend')
    assert target!=source.parent and kit.out!=out,"Review in a separate output folder"
    bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=False,use_scripts=False)
    a,b=[bpy.data.objects['Skirt'+part] for part in ('Solid','Trim')]
    kit.mat=a.data.materials[0]
    kit.detail=Part()
    ledges(a.data)
    temp=oldmake(kit.detail,'NewLedges')
    for slot in list(a.data.materials)[1:]:temp.data.materials.append(slot)
    finish([temp],0)
    old,b.data=b.data,temp.data
    bpy.data.objects.remove(temp,do_unlink=True)
    assert old.users==0
    bpy.data.meshes.remove(old)
    b.data.name='SkirtTrim'
    bpy.ops.object.select_all(action='DESELECT')
    at=a.location.copy()
    assert at==b.location
    for ob in (a,b):
        ob.location=(0,0,0)
        ob.select_set(True)
    bpy.context.view_layer.objects.active=a
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(kit.out/'Skirt.fbx'),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
        use_triangles=True,mesh_smooth_type='OFF')
    for ob in (a,b):ob.location=at
    bpy.ops.wm.save_as_mainfile(filepath=str(target/source.name),compress=True,relative_remap=False)
    sys.exit(0)
if '--lamps' in sys.argv:
    fit_lamps()
    sys.exit(0)
for j,(key,fn) in enumerate(models+pier_parts):
    if '--pier' in sys.argv and j<len(models):continue
    if j==2:
        import json
        (out/'Lanterns.json').write_text(json.dumps(dict(lamps=[dict(x=round(x,3),y=round(z,3),z=round(y,3),size=round(w,3))
            for x,y,z,w in lanterns]),indent=2))
        if '--lodge' in sys.argv:break
        random.seed(71259)
        if '--scene' in sys.argv:
            # Rebuild the complete .blend without churning unrelated game FBXs.
            import tempfile
            scratch=tempfile.TemporaryDirectory()
            kit.out=Path(scratch.name)
    if j==len(models): random.seed(18491)
    if key=='WharfLight':lanterns.clear()
    kit.index=j
    export(key,fn,0)
    for ob in bpy.context.selected_objects:
        uv=ob.data.uv_layers.active.data
        for f in ob.data.polygons:
            a,b,c=[uv[i].uv for i in f.loop_indices]
            assert abs((b-a).cross(c-a))>1e-12
            assert all(0<u.x<1 and 0<u.y<1 for u in (a,b,c))
if '--pier' not in sys.argv and '--lodge' not in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('Harbor.blend')),compress=True)
