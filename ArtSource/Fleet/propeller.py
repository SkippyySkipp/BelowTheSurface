"""Run in Blender background mode, from the project root. Units are metres."""
from pathlib import Path
import bpy, bmesh, math, wave, struct, random
from math import sin, cos, pi, tau
from mathutils import Vector

b = bpy.ops
b.wm.read_factory_settings(use_empty=True)
out = Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Fleet'
pigments = []
for name in ['Enamel_154554','Iron_253047','Brass_E5A052','Edge_FFE2A2','Seal_51D6C5']:
    m = bpy.data.materials.new(name)
    m.diffuse_color = [float(c/255)**2.2 for c in bytes.fromhex(name.split('_')[1])] + [1]
    m.metallic = .6
    m.roughness = .32
    pigments.append(m)

verts, faces, colors = [], [], []
def grid(rows, color, closed=False):
    n = len(rows[0])
    base = len(verts)
    verts.extend((-x,-z,y) for row in rows for x,y,z in row)
    for i in range(len(rows)-1):
        for j in range(n if closed else n-1):
            a = base+i*n+j
            c = base+i*n+(j+1)%n
            faces.append((a,c,c+n,a+n))
            colors.append(color[i] if isinstance(color,list) else color)

def lathe(profile, color, at=(0,0), sides=32):
    grid([[(at[0]+r*cos(i*tau/sides), at[1]+r*sin(i*tau/sides), z)
           for i in range(sides)] for r,z in profile],color,True)

def beam(a,b,r,s,color):
    a,b=Vector(a),Vector(b)
    d=(b-a).normalized()
    u=d.cross(Vector((0,0,1))).normalized()
    v=d.cross(u)
    grid([[p+(u*cos(i*pi/4)*r+v*sin(i*pi/4)*s)*k for i in range(8)]
          for p,k in [(a,0),(a,1),(b,1),(b,0)]],color,True)

def finish(name):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    for m in pigments: mesh.materials.append(m)
    for f,c in zip(mesh.polygons,colors): f.material_index=c
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    verts.clear()
    faces.clear()
    colors.clear()

# Scimitar blades. Each radial station sweeps a closed, pitched foil.
for blade in range(4):
    rows=[]
    for i in range(13):
        t=i/12
        width=.047+.058*sin(t*pi*.81)
        if i>9: width*=math.sqrt(1-((i-9)/3)**2)
        row=[]
        for j in range(10):
            u=cos(j*tau/10)
            angle=blade*pi/2+.63*t*t+width*u/(.105+.24*t)
            r=.084+.321*t
            z=width*u*(.79-.48*t)+sin(j*tau/10)*(.015-.009*t)+.024*t*t
            row.append((r*cos(angle),r*sin(angle),z))
        rows.append(row)
    grid(rows,[1,2,2,2,2,2,2,2,2,2,3,3],True)
lathe([(0,-.166),(.046,-.16),(.084,-.125),(.107,-.075),(.11,-.055),(.11,.067),(.078,.09),(0,.09)],
      [3,2,0,4,0,2,1])
finish('Rotor')
lathe([(.447,-.097),(.475,-.117),(.502,-.092),(.502,-.067),(.495,-.055),(.495,.093),(.48,.115),(.445,.115),(.433,.088),(.433,-.078),(.447,-.097)],
      [3,2,2,1,0,2,2,1,1,1])
lathe([(0,.09),(.073,.09),(.073,.14),(.113,.151),(.113,.186),(.072,.21),(.067,.39),(0,.39)],[1,1,1,2,0,1,1])
for i in range(8):
    a=tau*i/8
    x,y=cos(a),sin(a)
    if i%2==1:
        beam((.07*x,.07*y,.17),(.47*x,.47*y,.108),.028,.026,1)
    lathe([(0,-.123),(.016,-.122),(.022,-.091),(0,-.09)],1,(x*.473,y*.473),6)
for s in [-1,1]:
    beam((0,0,.33),(.28*s,.69,.5),.073,.062,0)
    beam((.215*s,.54,.464),(.256*s,.64,.489),.084,.073,2)
    beam((.28*s,.62,.48),(.28*s,1.21,1.04),.11,.1,1)
finish('Mount')
b.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('Propeller.blend')))
b.export_scene.fbx(filepath=str(out/'Propeller.fbx'),object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',
                   bake_space_transform=True,axis_forward='-Z',axis_up='Y',bake_anim=False)

# Seamless two-second loop: four blade pulses per shaft revolution.
rng=random.Random(820)
with wave.open(str(out/'Screw.wav'),'wb') as clip:
    clip.setparams((1,2,24000,0,'NONE','NONE'))
    noise=0
    for i in range(48000):
        t=tau*i/24000
        noise=.91*noise+.09*rng.uniform(-1,1)
        a=t*18+.028*sin(3*t)
        s=.28*sin(4*a)+.16*sin(8*a)+.09*sin(11*a)+.16*sin(3*a)
        clip.writeframesraw(struct.pack('<h',int(23500*(s+noise*.65)*(.72+.19*sin(a)+.09*sin(4*a)))))

