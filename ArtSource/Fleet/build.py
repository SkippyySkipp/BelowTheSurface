"""Tidefin and Crownfin fittings and portraits. Run build.py in Blender 5.2+ from the project root.
Reuse the Tidefin relief atlas and loft/export tools. All dimensions in local metres.
"""
import bpy, sys, shutil, importlib.util
from pathlib import Path
from math import sin, cos, pi, tau

here=Path(__file__).resolve().parent
root=here.parents[1]
game=root/'Assets/BelowTheSurface'
out=game/'Resources/Fleet'
out.mkdir(parents=True,exist_ok=True)
tmp=root/'Library/Tidefin'
tmp.mkdir(parents=True,exist_ok=True)
for t in ('Color','Normal'):
    f='Tidefin_'+t+'.png'
    shutil.copyfile(game/'Models/Boats/Tidefin'/f,tmp/f)
sys.dont_write_bytecode=True
spec=importlib.util.spec_from_file_location('loft',here.parent/'Tidefin/build.py')
b=importlib.util.module_from_spec(spec)
spec.loader.exec_module(b)
sys.path.insert(0,str(here))
from finish import finish,studio_finish
studio_finish(b)
V,X,Y,Z=b.V,b.X,b.Y,b.Z
tube,rod,group,lathe,sweep=b.tube,b.rod,b.group,b.lathe,b.sweep
iron,steel,bronze,gold,cream,red,aqua,ink,glow,bark,amber,edge,tin,sea,night,orange=range(16)
def spar(p,q,r,c,n=8):
    rod(p,q,r,c,n if not L else 6)
def bulb(p,r):
    old=b.part
    group('Lantern glass')
    lathe(p,[(0,r*.8),(.28*r,r),(1.9*r,r),(2.18*r,r*.8)],glow,8)
    group(old)
def beacon(p,r=.083):
    p=V(p)
    lathe(p,[(-r*.32,1.23*r),(.12*r,1.23*r)],metal)
    bulb(p,r)
    lathe(p,[(1.98*r,1.29*r),(2.26*r,1.29*r),(2.95*r,.24*r)],metal)
    if not L:
        for i in range(4):
            v=p+V((cos(i*pi/2)*r,sin(i*pi/2)*r,0))
            spar(v,v+Z*r*2.1,r*.1,bronze,4)
def ring(p,u,v,R,r,c,n=14):
    tube([V(p)+(u*cos(j*tau/n)+v*sin(j*tau/n))*R for j in range(n+1)],r,c,7 if not L else 5,u.cross(v))

def curve(p,q,r,steps=16):
    return [V(p)*(1-t)**2+V(q)*(2*t*(1-t))+V(r)*t*t for t in [i/steps for i in range(steps+1)]]
def flag(p,s,c):
    p=V(p)
    sweep([[p+X*t*s+Y*(sin(t*5)*.095*s+u)+Z*(.14*t*s-z*s) for u,z in [(-.01,0),(.01,0),(.01,.49),(-.01,.49)]] for t in (0,.22,.43,.72,1)],c)
def festoon(p,q,sag,r,n):
    path=curve(p,(V(p)+V(q))/2-Z*(2*sag),q,n*4)
    tube(path,r,'rope',7)
    if L==2:return
    for j in range(n):
        pos=path[j*4+2]
        b.collar(pos-Z*r,Z,r*1.66,bronze,.046)
        bulb(pos-Z*r*4.8,r*1.86)

scene=b.scene
scene.render.engine='CYCLES'
scene.cycles.samples=9
scene.cycles.max_bounces=3
scene.cycles.use_denoising=True
scene.render.film_transparent=True
scene.render.resolution_x,scene.render.resolution_y=1024,650
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.world=bpy.data.worlds.new('Blue hour')
scene.world.color=(.47,.66,.94)
for j,(v,h,c) in enumerate([((.65,-.4,1),3.8,(1,.925,.817)),((-.4,1,.47),2.12,(.49,.77,1))]):
    lamp=bpy.data.lights.new('Sun'+str(j),'SUN')
    lamp.energy=h
    lamp.color=c
    lamp.angle=.28
    ob=bpy.data.objects.new(lamp.name,lamp)
    b.studio.objects.link(ob)
    ob.rotation_euler=(-V(v)).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.objects.new('Fleet camera',bpy.data.cameras.new('Dry dock'))
b.studio.objects.link(cam)
cam.data.type='ORTHO'
scene.camera=cam
def render(obs):
    q=V((-1,.665,-.402)).to_track_quat('-Z','Y')
    pts=[q.inverted()@V(v) for ob in obs for v in ob.bound_box]
    lo=V(tuple(min(p[i] for p in pts) for i in range(3)))
    hi=V(tuple(max(p[i] for p in pts) for i in range(3)))
    cam.location=q@((lo+hi)/2+Z*42)
    cam.rotation_euler=q.to_euler()
    cam.data.ortho_scale=max((hi-lo).x,(hi-lo).y*752/478)*1.068
    scene.render.filepath=str(target/'Crownfin_Preview.png' if N==2 else out/(tag+'View.png'))
    bpy.ops.render.render(write_still=True)

b.low.hide_render=True
# Both skiffs have separate moving oars. The wider hull is re-lofted at
# every station with nineteen planks, keeping the same center canopy.
b.oars=lambda:None
expanded='--expanded' in sys.argv
if expanded:
    b.breadth=1.68
    b.stations=[(y,.04+(w-.04)*b.breadth,h) for y,w,h in b.stations]

def regatta():
    # Add carved fittings to the two small hulls, preserving every existing station.
    group('20 | Shellwork and engraved stem')
    for s in (-1,1):
        # A brass and blue enamel sheer stripe follows the original loft.
        line=[]
        for i in range(51):
            y=-2.756+5.392*i/50
            w,h=b.at(y)
            line.append((s*(w+.056),y,h-.038))
        tube(line,.014,gold,7)
        for j in range(12):
            y=-2.412+j*.436
            w,h=b.at(y)
            b.collar((s*(w+.056),y,h-.046),X,.027,gold,.017,10)
        # Two hand-forged scrolls return into a raised finial on the prow.
        path=curve((s*.096,-2.848,.822),(s*.492,-2.586,1.082),(s*.636,-2.059,.716),20)
        tube(path,[.025+.017*sin(j*pi/20) for j in range(21)],bronze if N==1 else gold,8)
        tube([p+Z*.039 for p in path],.011,gold,7)
        for j in range(4):
            p=path[j*4+3]
            w,h=b.at(p.y)
            spar(p,(w*s,p.y,h-.052),.018,gold)
        for y in [-1.115,1.348]:
            w,h=b.at(y)
            lathe((s*(w-.022),y,h),[(0,.073),(.036,.076),(.057,.049),(.139,.041),(.152,.062),(.184,.055)],gold,12)
        # Running light at each side of the canopy, with a gold and enamel mounting.
        x,y,z=(.812*s,2.446,2.026) if N==1 else (1.036*s,2.516,2.513)
        lathe((x,y,z-.079),[(0,.053),(.088,.066),(.116,.101),(.153,.098),(.189,.044)],gold,14)
        if N==1:
            b.collar((x,y,z+.163),Z,.067,bronze,.082)
            beacon((x,y,z+.19),.068)
        else:
            lathe((x,y,z+.173),[(0,.055),(.047,.089),(.113,.068),(.218,.012)],aqua,10)
        if L==2:continue
        q=V((s*(.802 if N==1 else .886),1.532 if N==1 else .918,1.61 if N==1 else 1.938))
        festoon(q,(x,y,z-.062),.142,.013,4)
        # Short bunting on the aft frame leaves the working cockpit clear.
        if not L:
            for j in range(3):
                p=q.lerp(V((x,y,z-.062)),.25*(j+1))-Z*(.142 if j==1 else .107)
                sweep([[p+X*t+Y*a+Z*v for a,v in [(-.084,.014),(.084,.014),(.011,-.189)]] for t in (-.006,.006)],aqua if j%2==0 else gold)
        for y in (-1.746,-1.163,.48,1.385,2.207):
            w,h=b.at(y)
            p=V((s*(w+.043),y,h-.166))
            b.collar(p,X,.056,bronze,.023,12)
            b.collar(p+X*s*.014,X,.037,aqua if N==1 else gold,.017,8)
    for z in (1.08,1.426,1.892):b.collar((0,-2.757,z),Z,.117,gold,.052,16)
    lathe((0,-2.774,1.935),[(0,.123),(.039,.124),(.082,.073),(.126,.061)],gold,18)
    lathe((0,-2.774,2.048),[(0,.053),(.066,.116),(.146,.079),(.256,.012)],aqua if N==1 else gold,9)
    if N==2:
        spar((0,2.543,2.471),(0,2.553,3.342),.034,gold)
        flag((0,2.553,3.286),.816,'blue')
        beacon((0,2.553,3.314),.058)

choices=set(sys.argv[sys.argv.index('--')+1:])&{'1','2'} if '--' in sys.argv else set()
for N in (1,2):
    if choices and str(N) not in choices:continue
    small='Tidefin' if N==1 else 'Crownfin'
    tag=f'Hull{N:02}'
    target=game/'Models/Boats'/small
    b.ship=small+('Expanded' if expanded else '')
    b.body.name=small
    metal=gold
    old_build,old_rig,old_stage=b.build_hull,b.rig,b.staging
    images={}
    if N==2:
        crown=importlib.util.spec_from_file_location('crown',here.parent/'Crownfin/build.py')
        royal=importlib.util.module_from_spec(crown)
        royal.b=b
        crown.loader.exec_module(royal)
        for node in b.tree.nodes:
            if node.type=='TEX_IMAGE':
                images[node]=node.image
                node.image=bpy.data.images.load(str(target/node.image.name.replace('Tidefin',small)))
                node.image.colorspace_settings.name=images[node].colorspace_settings.name
    base=b.rig
    def fitted():
        base()
        regatta()
    b.rig=fitted
    levels=[]
    for L in range(3):
        obs=b.assemble(L)
        finish(obs,L)
        levels.append(obs)
    seal=b.water_seal()
    b.export(levels,seal)
    shutil.copyfile(tmp/(b.ship+'.fbx'),(out if expanded else target)/(b.ship+'.fbx'))
    if expanded:
        for node in images:node.image.pack()
        b.low.hide_viewport=True
        bpy.ops.wm.save_as_mainfile(filepath=str(here/(b.ship+'.blend')),compress=True,copy=True)
        b.low.hide_viewport=False
    elif '--model-only' not in sys.argv:render(levels[0])
    for node,image in images.items():node.image=image
    b.build_hull,b.rig,b.staging=old_build,old_rig,old_stage
    b.body.name='Tidefin'
    for ob in sum(levels,[])+[seal]:bpy.data.objects.remove(ob,do_unlink=True)
