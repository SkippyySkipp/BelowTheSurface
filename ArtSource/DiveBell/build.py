"""Nautilus 03. Run with Blender 5.2 --background --factory-startup --python build.py
Design coordinates are Unity metres, Y up and +Z towards the entrance.
"""
import bpy as b
from math import *
from mathutils import Vector as V
from pathlib import Path
from collections import defaultdict
root=Path(__file__).resolve().parent
res=root.parents[1]/'Assets/BelowTheSurface/Resources/DiveBell'
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
def xyz(p):x,y,z=p;return V((-x,-z,y))
X,Y,Z=map(V,[(1,0,0),(0,1,0),(0,0,1)])
ivory,seam,rubber,steel,gold,orange,ink,glow,mint,red,glass,deck,blue=range(13)
palette=['F4F4E9','C2CCC9','192737','708294','FFBD39','FA5A22','0B1824','FFF2BA','42FFEC','F43536','174B61','345368','21748D']
mats=[]
for i,c in enumerate(palette):
    m=b.data.materials.new(('Glow' if i in (7,8,9) else 'Weave' if i in (0,1) else 'Glass' if i==10 else 'Gear')+'_'+c)
    m.diffuse_color=tuple((v/255)**2.2 for v in bytes.fromhex(c))+(1,)
    m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color
    bs.inputs['Roughness'].default_value=.79 if i in (0,1) else .26 if i==10 else .49
    if i in (7,8,9):
        bs.inputs['Emission Color'].default_value=m.diffuse_color
        bs.inputs['Emission Strength'].default_value=3
    mats.append(m)
parts=defaultdict(lambda:([],[],[]))
part='Envelope'
def grid(rows,m,loop=False,reverse=False):
    verts,faces,ids=parts[part];start=len(verts);w=len(rows[0])
    for row in rows:verts.extend(xyz(p) for p in row)
    for j in range(len(rows)-1):
        for i in range(w if loop else w-1):
            a=start+j*w+i;c=start+j*w+(i+1)%w
            face=(a,c,c+w,a+w)
            faces.append(face[::-1] if reverse else face);ids.append(m)
def steps(n):return [i/n for i in range(n+1)]
def unit(a):return X*sin(a)+Z*cos(a)
def disk(p,d,r,h,m,n=16):
    d=d.normalized();u=d.cross(X if abs(d.x)<.8 else Y).normalized();v=d.cross(u)
    ring=[u*cos(tau*i/n)+v*sin(tau*i/n) for i in range(n)]
    grid([[p+y*h*d+r*k*a for a in ring] for y,k in [(-.5,.002),(-.5,.92),(-.34,1),(.34,1),(.5,.92),(.5,.002)]],m,True)
def tube(points,r,m,n=7):
    rows=[];v=None
    for i,p in enumerate(points):
        d=(points[min(len(points)-1,i+1)]-points[max(i-1,0)]).normalized()
        u=d.cross(v if v is not None else X if abs(d.x)<.84 else Y).normalized()
        v=u.cross(d)
        rows.append([p+r*(u*cos(tau*j/n)+v*sin(tau*j/n)) for j in range(n)])
    grid(rows,m,True)
def box(p,w,h,l,m,a=0):
    u=unit(a+pi/2)*w*.5;v=unit(a)*l*.5
    corners=[-u-v,-u+v,u+v,u-v]
    grid([[p+Y*h*y+c*k for c in corners] for y,k in [(-.5,.001),(-.5,.93),(-.43,1),(.43,1),(.5,.93),(.5,.001)]],m,True)
def arc(radius,y,start=0,end=tau,n=64):return [unit(start+(end-start)*t)*radius+Y*y for t in steps(n)]
# Sixteen inflated gores, eight load paths, four recessed observation ports.
R=4.5; floor=-1.3; lo=asin(floor/R);hi=asin(1.32/R);pitch=tau/16
ports=(3,6,10,13)
def skin(a,t,offset=0,soft=True):
    f=cos(a*8)**2
    bulge=(.115*f+.009*sin(43*t+5*sin(6*a))*f)*cos(t)**2 if soft else 0
    return (unit(a)*cos(t)+Y*sin(t))*(R+offset+bulge)
for i in range(16):
    a=i*pitch;L=a-pitch*.5;H=L+pitch
    for j,(bot,top,n) in enumerate([(-pi/2+.002,lo,10),(lo,hi,6),(hi,pi/2-.002,15)]):
        opening=j==1 and (i==0 or i in ports)
        for offset in [0,-.108]:
            if opening:continue
            grid([[skin(L+pitch*u,bot+(top-bot)*v,offset) for u in steps(8)] for v in steps(n)],ivory,False,offset<0)
        if not opening:
            part='Collision'
            for rev in [True,False]:
                grid([[skin(L+pitch*u,bot+(top-bot)*v,-.065,False) for u in steps(2)] for v in steps(3)],ink,False,rev)
            part='Envelope'
    for off in (.024,-.15):
        strap=i%2==0
        width=.017 if strap else .008
        grid([[skin(L+s*width,t,off) for s in (-1,0,1)] for t in [-1.48+2.96*v for v in steps(36)]],rubber if strap else seam)
        if off>0:
            for k in range(23):
                t=-1.18+k*.108
                grid([[skin(L+s*width*.3,t+v,off+.008) for s in (-1,1)] for v in (0,.047)],gold if strap else ivory)
    if i in ports:
        # Curved panel and chamfered, overlapping rubber surround.
        part='Window'+str(ports.index(i))
        grid([[skin(L+pitch*u,lo+(hi-lo)*v,-.015,False) for u in steps(10)] for v in steps(10)],glass)
        part='Envelope'
        for off in (.046,-.158):
            for y in (lo,hi):
                tube([skin(L+pitch*u,y,off) for u in steps(16)],.105,rubber)
            for x in (L,H):
                tube([skin(x,lo+(hi-lo)*u,off) for u in steps(14)],.104,rubber)
            def surround(f):
                return [skin(a+pitch*.49*f*copysign(abs(cos(tau*t))**.42,cos(tau*t)),.298*f*copysign(abs(sin(tau*t))**.42,sin(tau*t)),off,False) for t in steps(48)]
            tube(surround(.96),.103,rubber,10)
            tube(surround(.87),.03,gold)
            for p in surround(.97)[::6]:disk(p+unit(a)*(.101 if off>0 else -.101),unit(a),.026,.021,steel,6)
    if i:
        for bot,top,c in [(lo-.068,lo-.039,orange),(hi+.038,hi+.051,gold)]:
            grid([[skin(L+pitch*u,t,.018) for u in steps(8)] for t in (bot,top)],c)
    if i%2==0:
        p=skin(L,.78,.082)
        disk(p,unit(L)+Y,.19,.12,rubber)
        disk(p+unit(L)*.065+Y*.065,unit(L)+Y,.124,.1,orange)
        part='Rig'
        tube([p,Y*7.55+unit(L)*.117],.033,rubber,8)
        for t in (.03,.94):disk(p.lerp(Y*7.55,t),Y*7.55-p,.059,.21,gold)
        part='Envelope'
    if i%2==1:
        p=skin(a,-.81,.065);d=unit(a)-Y
        disk(p,d,.29,.15,rubber);disk(p+d*.06,d,.21,.063,steel)
        disk(p+d*.09,d,.152,.038,glow)
    if i%2:
        p=skin(a,.54,-.24)
        disk(p,-unit(a),.209,.088,ink);disk(p-unit(a)*.06,unit(a),.158,.05,glow)
for y,r,h,m in [(4.49,.46,.2,rubber),(4.6,.31,.12,orange),(-4.48,.36,.16,rubber),(-4.56,.24,.09,gold)]:
    disk(Y*y,Y,r,h,m,32)
part='Rig'
for y,r,h,m in [(7.45,.32,.16,rubber),(7.58,.257,.21,orange),(7.75,.139,.19,steel),(7.88,.17,.09,rubber)]:disk(Y*y,Y,r,h,m)
part='Interior'
disk(Y*(floor-.08),Y,4.31,.16,deck,80)
for r in (1.33,2.84,3.88):tube(arc(r,floor+.001),.014,gold)
for i in range(24):
    a=i*tau/24
    tube([Y*floor+unit(a)*r for r in (1.35,3.85)],.012,rubber,5)
disk(Y*3.83,Y,1.96,.18,seam,48)
for r,c in [(1.7,glow),(1.53,rubber),(.68,orange),(.54,glow)]:tube(arc(r,3.713),.067,c)
for i in range(12):
    p=unit(i*pi/6)
    tube([Y*3.8+p*1.85,Y*2.94+p*3.07,Y*1.62+p*4.02],.057,seam)
    disk(Y*1.62+p*4.055,p,.122,.129,rubber)
    disk(Y*1.62+p*3.986,p,.061,.036,gold,6)
# Vestibule, lined arch and a double-ended zip.
part='Vestibule'
def arch(z,r):
    return [V((-r,floor+1.47*t,z)) for t in steps(12)[:-1]]+[V((-cos(a)*r,.17+r*sin(a),z)) for a in [pi*t for t in steps(32)]]+[V((r,.17-1.47*t,z)) for t in steps(12)[1:]]
for h in [1.28,1.14]:
    grid([arch(4.12+3.19*t,h+.041*sin(5*pi*t)**2) for t in steps(40)],ivory)
for t in steps(5):
    z=4.17+t*3.1
    tube(arch(z,1.297),.065,rubber if t in (0,1,.4) else seam)
    tube(arch(z,1.126),.029,orange if t in (0,1) else seam)
box(V((0,floor-.08,5.65)),2.5,.16,3.42,deck)
for side in [-1,1]:
    for k in range(13):
        box(V((.89*side,floor+.004,4.56+.19*k)),.265,.015,.062,rubber)
    for k in range(8):
        box(V((side*1.116,-1.09+.246*k,5.81)),.04,.154,.095,gold if k<6 else orange)
    for z in [4.88,6.69]:
        tube([V((side*x,y,z)) for x,y in [(1.139,-.65),(.992,-.59),(.992,-.081),(1.139,-.02)]],.039,orange)
        for y in [-1.08,-.935]:disk(V((side*1.119,y,z)),X,.071,.067,steel,10)
    box(V((side*1.113,-.355,5.38)),.092,.58,.46,ink)
    for j in range(3):disk(V((side*1.054,-.48,5.23+.141*j)),X,.047,.047,[red,gold,mint][j])
    disk(V((side*1.05,-.234,5.38)),X,.131,.035,ivory)
    tube([V((side*1.025,-.234,5.38)),V((side*1.025,-.164,5.322))],.012,red)
for side,z in [('Inner',4.25),('Outer',7.24)]:
    grid([arch(z,r) for r in [.84,1.34]],orange)
    tube(arch(z,.886),.077,rubber)
    tube(arch(z,1.255),.09,rubber)
    for dz in [-.077,.077]:
        tube(arch(z+dz,.876),.018,steel)
        for j,p in enumerate(arch(z+dz,.896)):
            box(p,.044,.045,.028,gold if j%4==0 else ivory)
        box(V((0,1.265,z+dz)),.58,.144,.098,ink)
        box(V((0,1.267,z+dz*1.55)),.44,.075,.044,glow)
    if side=='Inner':
        for sign in (-1,1):
            box(V((sign*1.026,-.06,4.26)),.39,2.59,.32,seam)
        box(V((0,1.245,4.291)),1.86,.44,.41,seam)
    part=side+'Zip'
    for i in range(24):
        grid([[V((.862*x,floor+t*(1.47+.862*sqrt(max(0,1-x*x))),z+.012*cos(t*6*pi))) for x in [2*u-1 for u in steps(24)]] for t in (i/24,(i+1)/24)],orange if i in (3,4,16,17) else ivory)
    for sign in (-1,1):
        for j in (0,1,2):
            box(V(((j-1)*.183,-.42-.105*abs(j-1),z+sign*.021)),.156,.084,.035,rubber)
    part=side+'Pull'
    for sign in (-1,1):
        p=Z*.091*sign
        box(p,.102,.13,.08,rubber)
        tube([p+X*(sin(u*tau)*.052)+Y*(cos(u*tau)*.105-.123)+Z*.047*sign for u in steps(16)],.018,gold)
    part='Vestibule'
# Consoles arranged around the perimeter, including a med berth and oxygen rack.
part='Interior'
for i,(a,color) in enumerate([(1.73,orange),(2.89,mint),(-1.73,gold),(-.63,blue)]):
    n=unit(a);u=unit(a+pi/2);p=n*3.51
    def B(x,y,z,w,h,d,m):box(p+u*x+Y*y+n*z,w,h,d,m,a)
    B(0,-.781,0,1.22,1.03,.708,rubber)
    B(0,-.781,-.033,1.16,.91,.716,color if i!=1 else blue)
    for x in [-.48,.48]:
        B(x,-.79,-.414,.067,.883,.06,steel)
        B(x,-.676,-.454,.102,.12,.062,gold)
    B(0,-.264,0,1.39,.116,.88,steel)
    for j in range(4):B(0,-1.08+.067*j,-.397,.644,.035,.033,ink)
    if i==1:
        # Brass switchboard with four projector switches, no computer or feed.
        B(0,.21,.19,1.13,.77,.17,steel)
        B(0,.21,.09,1.04,.69,.08,rubber)
        for k in range(4):
            q=p+u*(k-1.5)*.234+Y*.22
            disk(q,n,.088,.144,gold,16)
            disk(q-n*.078,n,.061,.043,mint,16)
            B((k-1.5)*.234,.422,.01,.184,.04,.064,orange)
        for x in (-.32,.32):B(x,-.158,-.194,.23,.117,.18,mint if x<0 else gold)
    elif i==2:
        B(0,-.116,0,1.23,.238,.76,gold)
        for x in (-.42,.42):B(x,-.122,0,.09,.277,.78,rubber)
    else:
        B(0,.245,.202,1.19,.816,.192,ink)
        B(0,.245,.095,1.068,.66,.056,blue)
        for k in range(6):B(-.196,.452-.082*k,.059,.48-.055*(k%3),.02,.014,color)
        for k in range(8):B(.139+k*.041,.136,.058,.022,.1+.24*sin(k*.71)**2,.014,mint)
        for k in range(10):
            for j in range(3):B(-.39+.069*k,-.187,-.284+.069*j,.06,.035,.052,seam)
        disk(p+u*.412-Y*.189-n*.218,Y,.079,.051,orange)
p=unit(-2.94)*3.21
for h,w,l,m in [(-.95,.895,1.98,steel),(-.575,1.03,2.15,rubber),(-.43,.96,2.1,ivory),(-.305,.82,1.07,blue)]:
    box(p+Y*h,w,.68 if h<-.8 else .177,l,m,-2.94)
box(p+unit(-2.94+pi/2)*.76-Y*.29,.83,.16,.49,seam,-2.94)
for i in range(2):box(p-Y*.203,.36 if i else .119,.022,.119 if i else .36,ivory,-2.94)
for i in range(3):
    q=unit(.52+.103*i)*3.83
    disk(q-Y*.67,Y,.162,1.22,[red,ivory,orange][i])
    for h in (-1.16,-.24):disk(q+Y*h,Y,.174,.076,rubber)
    disk(q,Y,.046,.19,gold)
for side in (-1,1):
    p=V((side*1.55,-.39,4.36))
    disk(p,Z,.216,.28,rubber);disk(p+Z*.154,Z,.168,.121,gold)
    disk(p+Z*.213,Z,.11,.025,ink)
    tube([p+Z*.249+(X*sin(t*tau)+Y*cos(t*tau))*.09 for t in steps(20)],.022,mint if side<0 else orange)
# Compression sleeve and four-corner cradle. Released when the bag inflates.
part='Sleeve'
def pack(a,t,offset=0):
    w=(1.17+.12*cos(t*pi*.5)+.022*sin(4*t*pi+sin(9*a))+.018*cos(18*a)+offset)
    return unit(a)*w+Y*(.56*t)
grid([[pack(tau*u,2*t-1) for u in steps(80)] for t in steps(28)],ivory)
for sign in (-1,1):
    disk(Y*(.565*sign),Y,1.19,.055,rubber,56)
    disk(Y*(.598*sign),Y,1.06,.032,steel,56)
    disk(Y*(.616*sign),Y,.61,.026,ink,32)
    for rad in (.49,.85):tube(arc(rad,.63*sign),.025,gold)
    for i in range(12):disk(unit(i*tau/12)*.99+Y*(.627*sign),Y,.038,.032,ink,6)
    grid([[pack(tau*u,sign*t,.031) for u in steps(80)] for t in (.58,.81)],orange)
for i in range(8):
    a=tau*i/8
    grid([[pack(a+x,2*t-1,.055) for x in (-.061,0,.061)] for t in steps(24)],rubber)
    box(unit(a)*1.344,.213,.245,.078,steel,a)
    box(unit(a)*1.395,.146,.171,.048,rubber,a)
    box(unit(a)*1.421,.109,.041,.02,gold,a)
part='Mount'
for y,h,r,m in [(0,.115,.397,rubber),(-.071,.106,.29,steel),(-.141,.061,.25,orange),(-.21,.104,.153,rubber),(-.29,.067,.196,gold),(-.339,.06,.123,ink)]:
    disk(Y*y,Y,r,h,m,24)
for i in range(8):disk(unit(i*tau/8)*.344-Y*.063,Y,.037,.046,steel,6)
part='Interior'
# Corner hardware, berth headboard, gas bottle cradle and buckles.
for i in range(3):
    a=.52+.103*i
    for y in (-.98,-.38):
        disk(unit(a)*3.83+Y*y,Y,.173,.083,rubber)
        box(unit(a)*3.66+Y*y,.08,.1,.067,gold,a)
for a in [1.73,2.89,-1.73,-.63]:
    for s in (-1,1):
        n=unit(a);u=unit(a+pi/2)
        for y in (-1.13,-.4):
            disk(n*3.055+u*.48*s+Y*y,n,.028,.047,rubber,6)
        box(n*3.51+u*.562*s-Y*1.24,.157,.12,.83,ink,a)
a=-2.94;n=unit(a);u=unit(a+pi/2);p=n*3.21
for s in (-1,1):
    tube([p+u*s*.482+n*z+Y*y for y,z in [(-.58,.36),(-.15,.36),(-.091,.289),(-.091,-.71),(-.15,-.78),(-.58,-.78)]],.032,steel)
box(p+n*.725-Y*.255,.78,.207,.37,ivory,a)
box(p+u*.79+Y*.063,.689,.429,.11,ink,a)
for j in range(14):
    box(p+u*(.52+j*.039)+Y*(.041+.096*sin(1.78*j)*exp(-.26*abs(j-6)))-n*.06,.024,.039,.018,mint,a)
# Instanced pressure-rated pan heads. Unity places and aims the projector mesh.
for part,scale in [('Projector',1)]:
    def lens(z,r,h,m):disk(Z*(z*scale),Z,r*scale,h*scale,m,24)
    for z,r,h,m in [(-.083,.245,.335,ivory),(-.235,.251,.058,rubber),(-.29,.176,.052,steel),(.08,.269,.081,rubber),(.14,.254,.048,gold),(.181,.227,.067,ink),(.217,.17,.033,glow),(.242,.139,.031,ivory)]:
        lens(z,r,h,m)
    for i in range(8):
        v=X*cos(i*pi/4)+Y*sin(i*pi/4)
        disk((Z*.167+v*.241)*scale,Z,.012*scale,.019*scale,steel,6)
    box(Y*.255*scale,.43*scale,.044*scale,.68*scale,steel)
    for sign in (-1,1):
        box(X*(sign*.277*scale)-Y*.151*scale,.078*scale,.39*scale,.14*scale,rubber)
        disk(X*(sign*.316*scale),X,.084*scale,.05*scale,gold,12)
    box(-Y*.357*scale,.621*scale,.076*scale,.155*scale,steel)
    disk(-Y*.423*scale,Y,.13*scale,.11*scale,rubber)
    disk(-Y*.483*scale,Y,.204*scale,.062*scale,orange)
# Keep Unity object names stable and map a repeating metric weave.
objects=[]
for name,(vertices,faces,ids) in parts.items():
    mesh=b.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    obj=b.data.objects.new('GEO-'+name,mesh)
    scene.collection.objects.link(obj);objects.append(obj)
    slots=sorted(set(ids))
    for k in slots:mesh.materials.append(mats[k])
    uv=mesh.uv_layers.new()
    for face,m in zip(mesh.polygons,ids):
        face.material_index=slots.index(m)
        face.use_smooth=m in (ivory,seam,glass)
        axis=max(range(3),key=lambda k:abs(face.normal[k]))
        for loop in face.loop_indices:
            p=mesh.vertices[mesh.loops[loop].vertex_index].co
            uv.data[loop].uv=(p[(axis+1)%3],p[(axis+2)%3])
    if name in ('Collision','Sleeve','Mount','Projector'):obj.hide_render=True
    print(name,len(faces))
b.ops.object.select_all(action='SELECT')
collision=b.data.objects['GEO-Collision']
collision.select_set(False)
b.ops.export_scene.fbx(filepath=str(res/'Nautilus.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False)
# Read/write is needed only for the small physics asset.
b.ops.object.select_all(action='DESELECT')
collision.select_set(True)
b.ops.export_scene.fbx(filepath=str(res/'ShellPhysics.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,axis_forward='-Z',axis_up='Y',bake_anim=False)
scene.render.engine='CYCLES';scene.cycles.samples=5
scene.render.resolution_x=960;scene.render.resolution_y=760;scene.render.resolution_percentage=100
scene.world=b.data.worlds.new('Pelagic');scene.world.color=(.027,.093,.145)
for pos,watts,size,c in [((-6,-7,10),2900,6,(1,.87,.67)),((5,-3,4),1600,7,(.6,.84,1)),((1,9,1),2100,6,(.22,.77,1)),((0,0,2.83),280,2,(1,.91,.71)),((0,-5.6,.99),42,.68,(.57,.91,1))]:
    b.ops.object.light_add(type='AREA',location=pos);o=b.context.object;o.data.energy=watts;o.data.size=size;o.data.color=c
    if size>2:o.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add();cam=scene.camera=b.context.object
def view(name,p,q,lens):
    cam.location=V(p);cam.rotation_euler=(V(q)-V(p)).to_track_quat('-Z','Y').to_euler();cam.data.lens=lens
    scene.render.filepath=str(root/(name+'.png'))
    b.ops.render.render(write_still=True)
b.context.preferences.filepaths.save_version=0
view('Preview',(-12,-16,4.3),(0,-.58,.89),33)
for name in ('Collision','Sleeve','Mount','Projector'):b.data.objects['GEO-'+name].hide_set(True)
# Save to a fresh path so Windows preview handlers cannot block Blender's rename.
import tempfile,shutil
with tempfile.TemporaryDirectory() as tmp:
    source=Path(tmp)/'Nautilus.blend'
    b.ops.wm.save_as_mainfile(filepath=str(source),compress=True,copy=True)
    shutil.copyfile(source,root/'Nautilus.blend')
view('Habitat',(0,-3.7,.35),(0,1.5,.36),16)
view('Airlock',(0,-6.98,.12),(0,-4.2,-.03),16)
