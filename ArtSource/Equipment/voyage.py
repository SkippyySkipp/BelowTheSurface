"""Run in Blender with -b -P voyage.py, then again with -- --tackle for the intakes."""
from pathlib import Path
import sys
from math import tau, sin, cos
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build as b
from build import (V, X, Y, Z, panel, tube, disc, red, coral, oxblood, seal, navy,
                   petrol, bronze, brass, gold, ivory, mint, silver, ocean)
import tackle

# Base enamel, metal edges and emissive inlays, shared between matching sets.
palettes = [(petrol,silver,mint),(red,brass,ivory),(navy,silver,mint),
            (ocean,bronze,mint),(oxblood,gold,ivory),(navy,gold,ivory),
            (seal,brass,mint),(silver,ocean,mint),(red,gold,oxblood),(seal,gold,mint),
            (coral,silver,ivory),(petrol,bronze,ivory),(ocean,gold,oxblood),
            (oxblood,silver,mint),(navy,silver,ivory),(seal,gold,oxblood)]


if b.prefix=='Tackle':
    palettes=[(oxblood,brass,ivory),(ocean,silver,mint),(petrol,gold,mint),
              (navy,gold,oxblood),(petrol,ivory,mint),(silver,brass,ivory),
              (seal,gold,ivory),(seal,silver,oxblood),(red,gold,ivory),
              (silver,ocean,mint),(navy,bronze,oxblood),(red,silver,oxblood),
              (coral,gold,ivory),(ocean,silver,oxblood),(seal,gold,oxblood),
              (navy,gold,mint)]


def blade(p, d, normal, height, span, cut):
    # Paired split hydrofoils with a luminous leading seam.
    end = p+d*span
    a = p+d*span*.37+normal*height
    c = p+d*span*.69+normal*height*cut
    tip = end+normal*height*(cut+.37)
    guide = d.cross(normal).normalized()
    tackle.tapered([p,a,c,tip],[8,20,14,1.8],guide,b.paint,8,.42)
    tube([p,a+normal*17,c+normal*12,tip],guide,3.4,b.trim)
    tube([p,a+guide*8,c+guide*5,tip],guide,2.7,b.glow,6)


def fins(i):
    b.Fins()
    for s in (-1,1):
        x=X*s
        # The blade has a flexible heel and a central split. Keep these clear.
        u=x*68+Y*46+Z*44
        disc(u,x,23,15,b.trim,16,3)
        disc(u+x*9,x,17,7,seal,16,2)
        disc(u+x*13,x,12,5,b.glow,12)
        for k in range(2+i//4):
            root=x*(90+11*k)+Y*(186+62*k)+Z*12
            blade(root,Y,(x+Z*(.18+.16*(i%3))).normalized(),
                  21+i*2,112+i*5,1+(i%4)*.19)
        tube([x*48+Y*99+Z*58,x*67+Y*167+Z*19,x*87+Y*230+Z*12],
             Z,7,b.trim)
        for j in range(2+i//3):
            panel((s*40,64+j*19,60),(19,10,7),b.glow,3,1,h=X,v=Y)
    # Progressively extend only the split swim blades. Keep the shoe mount fixed.
    for p in b.pts:
        p.y+=max(0,p.y-170)*i*.019


def net(i):
    # Bake reach into the shaft, so first person grip updates never reset it.
    b.Net(8*i,5*i)
    root=Z*(495+i*8)
    U=-Y*.94-Z*.341
    F=Z*.94-Y*.341
    r=360+5*i
    for s in (-1,1):
        x=X*s
        for k in range(1+i//4):
            a=.56+.31*k
            d=x*sin(a)*(1-.14*cos(a))-F*cos(a)
            p=root+r*F+d*r*(1+.08*sin(4*a)**2)
            blade(p,(x*cos(a)+F*sin(a)).normalized(),d.normalized(),
                  32+3*i,131+6*i,.8+.16*(i%4))
        tube([Z*148+x*18,Z*195+x*30,root-Z*97+x*30,root-Z*33+x*14],Y,6,b.trim)
    for j in range(3+i//2):
        disc(Z*(189+j*26),Z,26,13,b.trim,12,3)
        disc(Z*(196+j*26),Z,23,7,b.glow,12)
    p=root+F*(2*r)
    disc(p,U,37,32,b.trim,8)
    disc(p+U*20,U,30,13,seal,8)
    disc(p+U*28,U,20,10,b.glow,8)


def intake(i):
    t=5 if i<5 else 6
    tackle.kits[t]=(b.paint,b.trim,b.glow)
    tackle.vacuum(t)
    p=Z*106
    # Fluted bell over the outlet. The glass and grip coordinates never move.
    mouth=87+4*t
    l=11+3*i
    tackle.lathe(p+Y*385,Y,[(0,mouth-7,b.trim),(l,mouth+4,b.paint),
        (l+10,mouth+4,b.trim),(l+14,mouth,seal),(l+12,mouth-12,b.glow),
        (l+8,mouth-14,navy),(0,mouth-16,seal)],32)
    for k in range(4+i//4):
        a=tau*(k+.5)/(4+i//4)
        d=X*cos(a)+Z*sin(a)
        blade(p+Y*328+d*(mouth-9),Y,d,19+i,74+i*3,.92+(i%3)*.18)
    for s in (-1,1):
        d=X*s
        tube([p+Y*202+d*60,p+Y*214+d*101,p+Y*312+d*126,p+Y*349+d*104],
             Z,8,b.trim)
        for k in range(2+i//5):
            q=p+d*78+Y*(-135+k*17)
            disc(q,d,15,18,b.trim,12,3)
            disc(q+d*10,d,9,7,b.glow,10)
    for j in range(2+i//6):
        tackle.hoop(p+Y*(334+j*13),Y,mouth-3+j,5,b.glow)


def emit(name,rank,view,roll):
    obj=b.finish(name+str(rank))
    b.export(obj)
    b.render_icon(obj,view,roll)


b.t=5
for index,(b.paint,b.trim,b.glow) in enumerate(palettes):
    if b.prefix=='Tackle':
        intake(index+1)
        emit('Intake',8+index,(1,.91,.65),.28)
    elif index<10:
        fins(index+1)
        emit('Fins',6+index,(.36,-.38,1.2),.74)
        net(index+1)
        emit('Net',6+index,(.46,-1,.47),.6)
