"""Blender 5.3 background. Pass a staging directory after --.
Local Z runs from the keel at 0 to the buried toe below -1.
"""
import math
from math import tau,cos,sin
from pathlib import Path
import random
import sys

import bpy
import bmesh

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Fleet'))
from finish import finish

output=Path(sys.argv[sys.argv.index('--')+1]).resolve()
output.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
rock=bpy.data.materials.new('Littoral slate')
rock.diffuse_color=(.242,.322,.299,1)
rock.roughness=.79
rng=random.Random(34882)
points,faces,tex=[],[],[]
def crag(x,y,w,d,top,lean,roll,n=11):
    # Two erosion shelves. The ribs turn and lean back into the core as they
    # rise. Never put a flat lid across the cut under the keel.
    base=len(points)
    phi=rng.uniform(.01,5)
    tooth=[rng.uniform(.83,1.14) for j in range(n)]
    skirt=-1.14
    layers=[(.0,1.16),(.175,1.12),(.39,.924),(.532,.885),(.568,.761),
            (.729,.708),(.821,.525),(.93,.438),(.977,.267)]
    def face(ids,uv):
        faces.append(ids)
        tex.extend(uv)
    for k,(h,r) in enumerate(layers):
        for j in range(n):
            a=phi+tau*j/n+.182*h
            p=cos(a)*w*r*tooth[j]
            q=sin(a)*d*r*tooth[j]
            px=x+p+lean*(1-h)
            py=y+q+roll*(1-h)
            rise=h+.091*sin(3*a+phi+h)*sin(h*2.82)+.053*sin(5*a-phi)*sin(h*3.12)
            z=skirt+(top-skirt)*rise
            points.append((px,py,z))
        if k:
            for j in range(n):
                i=base+(k-1)*n
                a=i+j
                b=i+(j+1)%n
                u,v=j/n,(j+1)/n
                y0=layers[k-1][0]
                face((a,b,b+n,a+n),[(u,y0),(v,y0),(v,h),(u,h)])
    for idx,height,reverse in [(0,skirt-.02,True),(len(layers)-1,top,False)]:
        center=len(points)
        points.append((x+lean*(1-layers[idx][0]),y+roll*(1-layers[idx][0]),height))
        for j in range(n):
            a=base+idx*n
            u,v=(j+1,j) if reverse else (j,j+1)
            def circle(i):return (.5+.44*cos(i*tau/n),.5+.44*sin(i*tau/n))
            face((a+u%n,a+v%n,center),[circle(u),circle(v),(.5,.5)])

crag(-.095,.04,.752,.936,.004,.085,-.18,17)
crag(.221,-.04,.442,.753,-.006,.183,-.14,13)
crag(-.465,-.029,.394,.632,-.089,-.182,.096)
crag(.574,.083,.251,.469,-.231,.285,.084)
crag(-.689,.12,.235,.527,-.359,-.18,.29)
crag(-.234,.43,.325,.537,-.185,-.165,.117)
crag(.428,.538,.34,.292,-.42,.032,.272)
crag(.062,-.423,.332,.418,-.247,-.14,-.28)
for i in range(11):
    a=tau*i/11+.18
    crag(.723*cos(a),.786*sin(a),rng.uniform(.113,.238),rng.uniform(.213,.375),
         rng.uniform(-.784,-.495),.239*cos(a),.32*sin(a),8)

m=bpy.data.meshes.new("KeelReef")
m.from_pydata(points,[],faces)
m.uv_layers.new(name='Stone').data.foreach_set('uv',[x for uv in tex for x in uv])
bm=bmesh.new()
bm.from_mesh(m)
bmesh.ops.triangulate(bm,faces=list(bm.faces))
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges)
assert all(f.calc_area()>1.e-10 for f in bm.faces)
bm.to_mesh(m)
bm.free()
m.update()
m.materials.append(rock)
ob=bpy.data.objects.new(m.name,m)
bpy.context.collection.objects.link(ob)
finish([ob],0)
assert max(v.co.z for v in m.vertices)<.035
assert max(math.hypot(v.co.x,v.co.y) for v in m.vertices)<1.84
for p in m.polygons:
    a,b,c=[m.uv_layers[0].data[i].uv for i in p.loop_indices]
    assert abs((a-b).cross(a-c))>1.e-10
print("Reef",len(m.vertices),len(m.polygons),"triangles")
bpy.context.view_layer.objects.active=ob
ob.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(output/'KeelReef.blend'),compress=True)
bpy.ops.export_scene.fbx(filepath=str(output/'KeelReef.fbx'),use_selection=True,bake_anim=False,
    apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
    use_triangles=True,mesh_smooth_type='OFF')
