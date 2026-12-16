"""Blender 4.3 --background --factory-startup --python generate_diver.py
Rebuilds the editable Pelagic suit and Unity FBX. Run in a fresh Blender process.
Coordinates below are Unity metres: +Y up, +Z forward. Each origin is a joint.
"""
import bpy, bmesh
from math import sin, cos, tau, copysign
from mathutils import Vector
from pathlib import Path

root = Path(__file__).resolve().parents[1]
source = root / 'Blender/Source~'
models = root / 'Models/Player'
for folder in (source, models):
    folder.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
# One palette lookup per face in Unity. Alpha supplies the smoothness of each finish.
paints = [
    ('Abyss','102035',.23), ('Rubber','182534',.28), ('Graphite','34475B',.38),
    ('Neoprene','11556A',.29), ('Reef','16A7AD',.34), ('Rescue','FF6724',.36),
    ('Ceramic','E1F3EC',.42), ('Alloy','84A5AE',.62), ('Gasket','080F1B',.23),
    ('Lens','02749D',.82), ('Light','67FFFF',.48), ('Highlight','FFB443',.45),
    ('Ocean','167E92',.33), ('Sapphire','083858',.68), ('Boot','182534',.28),
    ('Palm','243549',.18)]
N,R,G,S,T,O,W,A,K,V,L,Y,B,D,BOOT,P = range(len(paints))
H = G
materials = []
pixels = []
for label, colour, gloss in paints:
    rgb = [int(colour[i:i+2],16)/255 for i in (0,2,4)]
    mat = bpy.data.materials.new(label)
    mat.diffuse_color = [c**2.2 for c in rgb]+[1]
    mat.roughness = 1-gloss
    materials.append(mat)
    pixels += rgb+[gloss]
atlas = bpy.data.images.new('Pelagic',width=16,height=1,alpha=True)
atlas.alpha_mode = 'CHANNEL_PACKED'
atlas.pixels[:] = pixels
atlas.filepath_raw = str(models/'Pelagic.png')
atlas.file_format = 'PNG'
atlas.save()

def coords(v):
    x,y,z = v
    return (-x,-z,y)

def part(name, origin):
    global verts, faces, colors, joint, title
    verts, faces, colors, joint, title = [], [], [], Vector(origin), name

def finish():
    mesh = bpy.data.meshes.new(title)
    mesh.from_pydata(verts,[],faces)
    for m in materials:
        mesh.materials.append(m)
    for face,c in zip(mesh.polygons,colors):
        if title.endswith('Boot') and c in (R,N):
            c = BOOT
        if title.endswith('Glove') and c == R:
            c = P
        face.material_index = c
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for e in bm.edges:
        e.smooth = e.calc_face_angle(3.14) < .84
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(mesh)
    bm.free()
    uv = mesh.uv_layers.new()
    for face in mesh.polygons:
        for idx in face.loop_indices:
            uv.data[idx].uv = ((face.material_index+.5)/16,.5)
    ob = bpy.data.objects.new(title,mesh)
    scene.collection.objects.link(ob)
    ob.location = coords(joint)

def shell(rings, paint):
    n = len(rings[0])
    start = len(verts)
    for i, ring in enumerate(rings):
        verts.extend(coords(Vector(p)-joint) for p in ring)
        if i == 0:
            faces.append(tuple(range(start,start+n)))
            colors.append(paint[0] if isinstance(paint,list) else paint)
            continue
        for j in range(n):
            a,b = start+j,start+(j+1)%n
            faces.append((a,b,b+n,a+n))
            colors.append(paint[i-1] if isinstance(paint,list) else paint)
        start += n
    faces.append(tuple(range(start,start+n)))
    colors.append(colors[-1])

def arc(a,p):
    return copysign(abs(a)**p,a)

# Cross sections: height, half-width, half-depth, optional forward offset.
def shape(x, sections, c, n=16, power=.84):
    shell([[(x+w*arc(cos(t*tau/n),power),y,(z[0] if z else 0)+d*arc(sin(t*tau/n),power))
            for t in range(n)] for y,w,d,*z in sections],c)

def panel(x,y,z,w,h,d,c,angle=0):
    # Chamfered, raised patch facing forward, dimensions are full extents.
    rings = []
    for k,q in [(-.5,.86),(-.28,1),(.28,1),(.5,.88)]:
        row=[]
        for i in range(12):
            a,b = w*q*.5*arc(cos(tau*i/12),.38), h*q*.5*arc(sin(tau*i/12),.38)
            row.append((x+a*cos(angle)-b*sin(angle),y+b*cos(angle)+a*sin(angle),z+d*k))
        rings.append(row)
    shell(rings,c)

def pipe(points, radii, c, n=10):
    path = list(map(Vector,points))
    u = Vector((1,0,0))
    rings = []
    for i,pt in enumerate(path):
        axis = (path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        if abs(axis.dot(u))>.99:
            u = Vector((0,1,0))
        v = axis.cross(u).normalized()
        u = v.cross(axis)
        r = radii[i] if isinstance(radii,list) else radii
        rings.append([pt+r*(cos(tau*j/n)*u+sin(tau*j/n)*v) for j in range(n)])
    shell(rings,c)

def disk(x,y,z,r,d,c,n=16):
    pipe([(x,y,z+a*d) for a in (-.5,-.3,.32,.5)],[r*.87,r,r,r*.86],c,n)

def band(x,y,w,d,h,c,z=0):
    shape(x,[(y+h*k,w*f,d*f,z) for k,f in ((-.5,.94),(-.36,1),(.36,1),(.5,.94))],c)

def chevron(x,y,z,width,c):
    for side in (-1,1):
        panel(x+side*abs(width)*.22,y,z,abs(width)*.53,abs(width)*.14,.003,c,side*copysign(.48,width))

part('Harness',(0,.93,0))
shape(0,[(.824,.122,.074),(.87,.178,.113),(.95,.184,.123),(1.04,.158,.109),
         (1.15,.165,.117),(1.29,.207,.135),(1.38,.228,.13),(1.435,.217,.107),
         (1.475,.112,.086),(1.493,.079,.078)],[N,N,R,S,S,B,S,N,N],20)
band(0,1.473,.106,.095,.046,R)
band(0,1.483,.1065,.096,.012,T)
# Buoyancy vest, zip, padded shoulder straps and quick release waist belt.
shape(0,[(1.012,.158,.114),(1.07,.185,.139),(1.292,.227,.155),
         (1.378,.235,.14),(1.402,.208,.127)],[G,N,S,N],20,.74)
pipe([(0,1.02,.119),(0,1.09,.143),(0,1.29,.156),(0,1.393,.134)],.008,K)
panel(0,1.337,.157,.017,.044,.01,O)
band(0,.992,.196,.142,.085,K)
band(0,.994,.198,.145,.046,G)
panel(0,.994,.146,.112,.072,.029,A)
panel(0,.994,.163,.087,.052,.014,R)
panel(0,.994,.172,.05,.031,.009,O)
for s in (-1,1):
    x = s*.126
    shape(x,[(1.026,.032,.028,.087),(1.075,.046,.045,.103),
             (1.294,.043,.046,.121),(1.394,.043,.05,.096),
             (1.454,.04,.071,.034),(1.461,.035,.069,.017)],[R,G,G,R,R],12,.58)
    panel(x,1.304,.161,.074,.114,.021,K)
    panel(x,1.308,.175,.056,.067,.013,O)
    panel(x,1.31,.183,.043,.032,.006,N)
    panel(x,1.364,.157,.048,.018,.012,W)
    panel(x,1.127,.141,.094,.124,.048,R)
    panel(x,1.157,.17,.091,.048,.018,H)
    panel(x,1.139,.184,.021,.044,.011,T)
    panel(s*.14,.971,.114,.089,.096,.064,N)
    panel(s*.14,.984,.149,.077,.033,.013,S)
    panel(s*.14,.984,.158,.034,.012,.005,W)
    pipe([(s*.076,1.409,.099),(s*.062,1.353,.142),(s*.042,1.28,.155)],.007,T)
chevron(.052,1.236,.161,.063,W)
chevron(.052,1.214,.161,.063,T)
# Cylinder, valve and cradle.
panel(0,1.219,-.143,.247,.428,.082,G)
shape(0,[(.898,.068,.068,-.222),(.921,.097,.097,-.222),(1.371,.097,.097,-.222),
         (1.416,.083,.083,-.222),(1.446,.049,.049,-.222),(1.451,.028,.028,-.222)],
      [R,W,O,O,A],20,1)
for y,c in [(.945,N),(1.052,G),(1.289,G),(1.35,O)]:
    band(0,y,.102,.102,.043,c,-.222)
pipe([(0,1.44,-.222),(0,1.488,-.222)],.026,A)
pipe([(-.062,1.48,-.222),(.044,1.48,-.222),(.074,1.48,-.222)],.021,[G,O])
finish()

part('Hood',(0,1.47,0))
shape(0,[(1.46,.081,.079),(1.515,.101,.102,.02),(1.598,.117,.119,.009),
         (1.692,.111,.115),(1.753,.084,.092),(1.781,.048,.053),(1.79,.021,.023)], [R,N,N,S,S,S],20)
band(0,1.625,.121,.121,.043,G)
# Curved smoked mask with titanium rim, aqua glass and a narrow sky reflection.
for z,w,h,c in [(.087,.132,.073,K),(.096,.128,.069,O),(.105,.122,.062,N),(.111,.114,.054,V)]:
    shape(0,[(1.63+h*k,w*q,.052*q,z) for k,q in
             [(-1,.61),(-.83,.94),(-.57,1),(.62,1),(.89,.92),(1,.68)]],
          c if c!=V else [D,D,V,B,T],24,.72)
for s in (-1,1):
    pipe([(s*.104,1.622,0),(s*.127,1.622,0),(s*.138,1.622,0)], [.049,.048,.038],[K,H],16)
    pipe([(s*.138,1.622,0),(s*.14,1.622,0)],.025,O,16)
    panel(s*.078,1.644,.154,.008,.033,.009,L,-.38)
pipe([(.026,1.48,-.221),(.143,1.499,-.173),(.208,1.504,-.067),(.226,1.488,.038),
      (.198,1.461,.166),(.136,1.467,.201),(.088,1.502,.194),(.035,1.53,.161)],.0155,R,12)
for z,r,d,c in [(.121,.062,.061,R),(.16,.047,.038,G),(.18,.039,.014,A),(.19,.032,.01,K),(.197,.021,.007,T)]:
    disk(0,1.532,z,r,d,c)
finish()

for side,s in [('Left',-1),('Right',1)]:
    x = s*.248
    part(side+'Sleeve',(x,1.399,0))
    shape(x,[(1.034,.032,.035),(1.07,.059,.063),(1.147,.067,.072,-.012),
             (1.248,.078,.081),(1.345,.086,.091),(1.403,.082,.083),
             (1.445,.059,.065),(1.462,.027,.032)], [R,N,S,S,T,T,B])
    band(x,1.312,.086,.092,.021,W)
    band(x,1.277,.084,.089,.034,O)
    panel(x,1.205,.075,.078,.091,.014,N)
    chevron(x,1.22,.085,.057,T)
    chevron(x,1.201,.085,.057,W)
    finish()
    x += s*.016
    part(side+'Forearm',(x,1.075,0))
    shape(x,[(.787,.041,.036),(.836,.046,.041),(.936,.063,.061),
             (1.003,.07,.068),(1.069,.063,.062),(1.103,.045,.044),(1.115,.023,.026)],
          [R,S,B,N,N,R])
    band(x,1.048,.067,.067,.021,G)
    band(x,1.011,.072,.07,.03,O)
    band(x,.985,.071,.069,.012,W)
    for t in (-1,1):
        pipe([(x+t*.041,.848,.019),(x+t*.054,.94,.036),(x+t*.059,.978,.039)],.004,T,8)
    band(x,.813,.056,.05,.062,K)
    band(x,.803,.057,.051,.015,O)
    if s<0:
        # Left wrist computer, pressure arc and status lights.
        band(x,.896,.065,.063,.081,R)
        panel(x,.893,.059,.12,.114,.041,G)
        panel(x,.893,.08,.11,.105,.017,O)
        panel(x,.893,.09,.098,.093,.011,K)
        disk(x-.009,.893,.096,.036,.005,D,20)
        for j in range(13):
            a = .17+j*.232
            panel(x-.009+.028*cos(a),.893-.028*sin(a),.099,.004,.009,.002,L if j<10 else Y,tau/4-a)
        chevron(x-.009,.894,.101,-.034,W)
        chevron(x-.009,.905,.101,-.034,L)
        for j in range(4):
            panel(x+.034,.874+j*.012,.097,.012,.006,.003,L if j<3 else T)
        for j in (-1,1):
            panel(x+.061,.896+j*.023,.06,.009,.022,.019,A)
    else:
        panel(x,.924,.059,.084,.106,.023,G)
        panel(x,.926,.071,.069,.092,.013,N)
        for j,c in enumerate((W,T,B)):
            chevron(x,.95-.021*j,.08,.051,c)
    finish()
    x += s*.019
    part(side+'Glove',(x,.79,0))
    # A tapered palm with a separate thenar pad and curved, splayed fingers.
    shape(x,[(.682,.041,.018),(.693,.054,.023),(.731,.055,.028),(.758,.046,.028),
             (.791,.04,.032),(.814,.041,.033)], [P,R,P,R,R],16,.72)
    panel(x,.738,.025,.085,.07,.013,S)
    panel(x,.74,.032,.062,.046,.007,N)
    chevron(x,.747,.037,.044,W)
    chevron(x,.733,.037,.044,O)
    pipe([(x-s*.024,.753,-.005),(x-s*.046,.737,-.013),(x-s*.065,.712,-.021),
          (x-s*.076,.691,-.033),(x-s*.076,.673,-.049),(x-s*.074,.67,-.053)],
         [.018,.022,.017,.015,.012,.008],[P,P,G,R,R])
    for j,(offset,length,r) in enumerate([(-.038,.091,.0136),(-.012,.101,.0139),(.014,.094,.0129),(.038,.074,.0116)]):
        xx = x+s*offset
        curve = .025+.006*j
        pts = [(xx+s*offset*f*.46,.7-length*f,.001-curve*f*f) for f in (0,.26,.47,.55,.75,.92,.99,1.02)]
        pipe(pts,[k*r for k in (.99,1.04,.94,.9,.91,.86,.64,.32)],[P,G,R,P,R,R,R],10)
        panel(xx,.698,.018,r*1.64,.028,.012,H)
        panel(xx+s*offset*.16,.7-length*.35,.011-curve*.12,r*1.49,.014,.005,O if j==0 else B)
    finish()

    x = s*.106
    part(side+'Thigh',(x,.915,0))
    shape(x,[(.469,.043,.053,.01),(.503,.072,.079,.012),(.584,.078,.086,.007),
             (.755,.1,.11),(.863,.105,.115),(.923,.093,.097),(.961,.05,.067)],
           [R,N,S,S,N,N])
    band(x,.729,.102,.114,.045,G)
    band(x,.655,.096,.105,.017,T)
    panel(x+s*.049,.762,.093,.103,.136,.051,N)
    panel(x+s*.049,.798,.12,.102,.051,.017,B)
    panel(x+s*.049,.782,.132,.034,.036,.011,O)
    finish()
    part(side+'Shin',(x,.503,.012))
    shape(x,[(.108,.05,.056),(.239,.055,.066,-.014),(.354,.073,.084,-.018),
             (.429,.07,.078),(.507,.069,.078,.012),(.549,.051,.052,.012)],[R,S,B,R,N])
    panel(x,.491,.085,.133,.161,.045,G)
    panel(x,.492,.109,.111,.128,.023,N)
    for j in range(3):
        panel(x,.467+.025*j,.122,.082,.01,.006,H)
    band(x,.396,.076,.085,.032,O)
    band(x,.363,.076,.087,.014,W,-.015)
    band(x,.192,.066,.077,.09,R)
    band(x,.223,.067,.078,.017,G)
    finish()
    part(side+'Boot',(x,.113,0))
    shape(x,[(.005,.072,.14,.056),(.015,.078,.148,.055),(.041,.079,.15,.055),
             (.052,.078,.15,.055),(.093,.073,.137,.049),(.121,.066,.095,.016),
             (.15,.064,.075),(.194,.063,.07)],[K,R,H,N,N,R,R],16,.63)
    band(x,.166,.067,.078,.025,B)
    for j in range(3):
        panel(x,.103+.014*j,.15-.023*j,.086,.016,.027,G)
    panel(x,.065,.199,.064,.015,.012,O)
    finish()

# Keep separate editable finishes in Blender. Collapse to a single GPU material for the FBX.
for area in bpy.context.screen.areas:
    if area.type == 'VIEW_3D':
        area.spaces.active.region_3d.view_location = (0,0,.9)
        area.spaces.active.region_3d.view_distance = 2.8
        area.spaces.active.shading.color_type = 'MATERIAL'
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Pelagic.blend'),compress=True)
shared = bpy.data.materials.new('Pelagic')
for ob in scene.objects:
    ob.data.materials.clear()
    ob.data.materials.append(shared)
    for face in ob.data.polygons:
        face.material_index = 0
print('Diver triangles:',sum(len(p.vertices)-2 for o in scene.objects for p in o.data.polygons))
bpy.ops.export_scene.fbx(filepath=str(models/'Pelagic.fbx'),object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True, bake_anim=False, mesh_smooth_type='OFF')
