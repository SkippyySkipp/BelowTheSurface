"""Story jack and archaeologist's clasps. Blender 5.3, factory settings.
Run blender -b -t 3 --python-exit-code 1 -P ArtSource/Haven/wayfinder.py
Reuses the lodge's baked brass, worn enamel, linen, relief, AO and phosphor atlas.
Metres. The jack's ferrule origin seats on the nav light. The clasps share
the Coffer origin so discoveries can be returned to the streaming pool intact.
"""
import sys
from pathlib import Path
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / 'Discoveries'))
sys.argv.insert(1, '--haven')
sys.dont_write_bytecode = True
from nacre import *
mat.name = 'Harbor'
brass, dark, teal, ivory, liner, mint, honey = 7, 11, 2, 10, 13, 14, 15


def turned(p, profile, tint, solid=False):
    tube([p + Z*h for h,r in profile], [r for h,r in profile], tint, 18, solid)


def rosette(p, hor, vert, r, gem, side):
    # A shallow, domed dial with long cardinal points and raised enamel inserts.
    axis = hor.cross(vert).normalized() * side
    tube([p+axis*d*r for d in (-.11,.03,.11,.15)], [r*a for a in (.94,1,.97,.84)], brass, 24)
    tube([p+axis*d*r for d in (.12,.18)],[.84*r,.81*r], dark, 24)
    for i in range(8):
        theta = tau*i/8
        a = hor*cos(theta) + vert*sin(theta)
        b = vert*cos(theta) - hor*sin(theta)
        length = (.86 if i%2==0 else .62)
        sweep([[p+r*(a*t + b*x*w + axis*z) for x,z in [(-1,.19),(0,.32),(1,.19),(0,.16)]]
               for t,w in [(.12,.07),(.29,.132),(length,.012)]], ivory if i%2 else brass, False)
    orb(p+axis*r*.275, .20*r, gem, 10)


def pennant():
    # Turned socket with a scalloped lip, eyelets and a gilt drop finial.
    turned(V(), [(-.083,.062),(-.064,.076),(-.01,.076),(.009,.057),(.04,.057),(.056,.029)], dark, True)
    for h,r in [(-.057,.078),(.009,.062),(.062,.036),(.174,.033),(.688,.033),(.742,.041)]:
        turned(Z*h, [(-.012,r*.88),(-.008,r),(.008,r),(.012,r*.88)], brass)
    turned(V(), [(.047,.025),(.65,.017),(.764,.016)], brass, True)
    orb(Z*.798,(.037,.037,.056), honey)
    turned(V(), [(.755,.022),(.778,.039),(.789,.035)],brass)
    # A split linen fly. All seams follow the cloth rather than sitting on a plane.
    def fabric(u,v):
        t = u*(.76+.21*abs(v*2-1))
        return V((.111*t*sin(8*t-1.25*v)+.022*t*sin(16*t+v),
                  .023+t, .186+v*.494-t*(.073+.06*v)+.046*t*sin(7.5*t+v)))
    def strip(a,b,c):
        rings=[]
        for i in range(33):
            u=i/32
            rings.append([fabric(u,v)+X*d for d,v in [(-.006,a),(.006,a),(.006,b),(-.006,b)]])
        sweep(rings,c,True,True)
    for a,b,c in [(0,.041,brass),(.041,.095,ivory),(.095,.255,teal),(.255,.5,dark),
                  (.5,.75,dark),(.75,.905,teal),(.905,.959,ivory),(.959,1,brass)]:
        strip(a,b,c)
    for v in (.032,.962):
        tube([fabric(i/24,v) for i in range(25)],.008,brass,6)
    for v in (.06,.93):
        hoop(fabric(0,v)-Y*.015,X*.033,Y*.052,.008,brass,12)
    for side in (-1,1):
        rosette(fabric(.331,.51) + X*.023*side, Y, Z, .156, mint, side)
        for wave in range(2):
            line=[fabric(t/36,.38+wave*.14+.053*sin(t/3+wave)) + X*.009*side for t in range(19,35)]
            tube(line,[.009-.0004*i for i in range(len(line))],liner if wave else ivory,5)


def clasp(crown):
    glow = honey if crown else mint
    for side in (-1,1):
        # Strap feet curl over the corners of the coffer lid.
        c = Y*.307*side
        beam(c-X*.453+Z*.512,c+X*.453+Z*.512,.039,.048,brass,True)
        for s in (-1,1):
            a=c+X*s*.403
            beam(a+Z*.068,a+Z*.525,.04,.066,brass,True)
            for d in (.135,.472):
                orb(a+Y*.025*side+Z*d,.019,ivory,6)
            path=[c+X*s*(.054+.336*t/10)+Z*(.337+.077*sin(t*pi/9)) + Y*.036*side for t in range(11)]
            tube(path,.015,brass,6)
        rosette(c+Y*.051*side+Z*.329,X,Z,.139,glow,-side)
    if crown:
        # Five lobes form a coronet around the original sea glass crystal.
        turned(V(),[(.56,.212),(.605,.242),(.629,.235),(.656,.226)],brass,True)
        turned(V(),[(.612,.243),(.636,.245)],dark)
        for i in range(10):
            d=X*cos(i*tau/10)+Y*sin(i*tau/10)
            h=Z.cross(d)
            end=.872 if i%2==0 else .756
            sweep([[d*(r+y)+h*x*w+Z*z for x,y in [(-1,-.018),(1,-.018),(1,.012),(0,.031),(-1,.012)]]
                   for r,z,w in [(.214,.631,.068),(.225,.687,.054),(.256,end,.012)]],brass,False)
            orb(d*.256+Z*end,.027,glow,7)
            orb(d*.242+Z*.622,.016,mint,7)
    else:
        for s in (-1,1):
            p=X*.309*s
            turned(p,[(.581,.075),(.615,.081),(.645,.057)],brass,True)
            orb(p+Z*.684,(.048,.048,.084),mint,8)


for i,(name,build_model) in enumerate([('WayfinderJack',pennant),('Starfall',lambda:clasp(False)),
                                       ('Coronation',lambda:clasp(True))]):
    kit.index=i
    export(name,build_model,0)
    for obj in bpy.context.selected_objects:
        obj.location=(i*1.46,0,0)
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Wayfinder.blend'),compress=True)
