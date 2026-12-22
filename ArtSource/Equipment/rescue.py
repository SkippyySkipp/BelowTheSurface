"""Locking rescue snaps, four sheaths and stowed lifelines. Blender 5.2, axes and materials shared with tackle.py."""
import sys
from pathlib import Path
from math import pi, tau, sin, cos
sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.argv.append('--tackle')
import build as kit
from build import (bpy, V, X,Y,Z, disc,tube,panel,ring,scene,cam,red,coral,oxblood,
                   seal,navy,petrol,bronze,brass,hide,gold,ivory,mint,silver,ocean)

# clip spine, keeper, barrel, tracer, rope strands
styles=[
    (bronze,hide,brass,ivory,(hide,brass,hide)),
    (silver,petrol,silver,mint,(petrol,ivory,ocean)),
    (navy,red,silver,ivory,(red,seal,red,ivory)),
    (brass,navy,gold,mint,(navy,brass,navy,mint))
]


def clip(t):
    metal,keeper,trim,light,_=styles[t]
    # Interlocking D-ring on a padded folded webbing tab, 0 at the suit anchor.
    panel((0,0,-9),(37,36,24),seal,6,3)
    for s in [-1,1]:
        panel((s*13,0,-9),(5,31,26),keeper,2,1)
        disc((s*12,0,-13),Y,3,29,trim,8)
    tube([(0,-19,0),(0,-19,13),(0,-15,20),(0,-9,24),(0,9,24),
          (0,15,20),(0,19,13),(0,19,0)],X,4.2,metal)
    disc((0,0,0),Y,6,48,trim)
    # Forged asymmetrical spine and hooked nose. The gate hinges on a cross pin.
    path=[(16,0,35),(12,0,24),(7,0,17),(0,0,14),(-9,0,16),(-14,0,24),
          (-23,0,68),(-22,0,77),(-15,0,85),(-6,0,88),(10,0,88),(18,0,84),(22,0,75),(21,0,65)]
    tube(path,Y,5.3+.45*t,metal,10)
    a,b=V((15,0,29)),V((21,0,69))
    axis=(b-a).normalized()
    disc((a+b)*.5,axis,5.4,46,trim,10)
    disc((a+b)*.5,axis,8.3,26,keeper,14,2)
    for j in range(6):
        disc(a.lerp(b,.28+j*.09),axis,8.9,2.5,trim if j in (0,5) else light if j==4 else seal,14,.55)
    for k in (-1,1):
        disc((15,k*6,30),Y,5,3,seal)
        disc((15,k*8,30),Y,3,2,trim,6)
    a,b=V((-14,0,24)),V((-23,0,68))
    axis=(b-a).normalized()
    disc((a+b)*.5,axis,6.8+t*.42,37,keeper,10)
    for i in range(t+1):
        disc(a.lerp(b,.61-.114*i),axis,7.5+t*.42,2.2,light,10,.6)
    if t>=1:
        tube([(-9,0,17),(-5,0,28),(7,0,29),(13,0,23)],Y,3.2,trim)
    if t>=2:
        tube([(-18,0,74),(-8,0,69),(12,0,70),(19,0,76)],Y,3.4,trim)
    # Swivelling thimble, crimp ferrule, ribbed strain relief. Socket at 164 mm.
    tube([(0,-4,100),(0,-10,94),(0,-10,83),(0,-6,78),(0,6,78),
          (0,10,83),(0,10,94),(0,4,100)],X,3.8,trim)
    disc((0,0,107),Z,10,19,metal)
    disc((0,0,133),Z,13+t,51,keeper,12,3)
    for i,z in enumerate((106,115,137,146,154,162)):
        disc((0,0,z),Z,15+t-i*.68,5 if i!=1 else 8,trim if i<3 or t>1 and i==5 else seal,12)
    for j in range(6):
        a=tau*j/6
        disc((cos(a)*(13+t),sin(a)*(13+t),126),Z,2.3,14,light if t==3 else metal,6)
    if t==3:
        for s in (-1,1):
            tube([(s*9,0,92),(s*19,0,106),(s*18,0,135)],Y,3.5,metal)
            disc((s*16,0,109),Y,4.8,14,mint)


def coil(t):
    # A tied hank on the starboard fairlead. Braid three to four coloured strands.
    metal,keeper,trim,light,strands=styles[t]
    r=9.5+t*1.6
    for j,c in enumerate(strands):
        path=[]
        for i in range(481):
            a=i*tau/120
            cross=i*tau/12+j*tau/len(strands)
            width=94+cos(cross)*r*.49
            path.append((width*cos(a),width*sin(a)*.66, r+.01667*r*i+sin(cross)*r*.49))
        tube(path,Z,r*.62,c,5)
    for s in (-1,1):
        h=5*r
        panel((s*94,0,h),(2.65*r,9.08*r,32),keeper,8,3)
        for y in [-15,15]:
            panel((s*94,y,h),(2.8*r,9.22*r,6),trim,4,1)
        disc((s*94,0,h*1.94),Z,8,3.8,trim)
        disc((s*94,0,h*1.94+2),Z,5,2.5,light,6)


objects=[]
for i in range(4):
    for name,fn in [('Snap',clip),('Hank',coil)]:
        fn(i)
        obj=kit.finish(name+str(i+1))
        kit.export(obj)
        objects.append(obj)
for i,obj in enumerate(objects):
    kit.render_icon(obj,(.36,-1,.27) if i%2==0 else (.49,-1,1.8),.57 if i%2==0 else -.24)
    obj.location+=V(((i//2-1.5)*.30,0,(.5-i%2)*.32))
for obj in objects:
    obj.hide_render=False
kit.studio()
cam.data.ortho_scale=1.23
scene.render.film_transparent=False
scene.render.resolution_x,scene.render.resolution_y=1320,690
scene.cycles.samples=12
scene.render.filepath='//Rescue.png'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(kit.here/'Rescue.blend'),compress=True)
if '--' in sys.argv:
    scene.render.filepath=str(Path(sys.argv[sys.argv.index('--')+1])/'Rescue.png')
    bpy.ops.render.render(write_still=True)
