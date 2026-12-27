"""Shipwright's finish for the three new houses. Work in island metres."""
from veranda import *
from salon import cloth

def visor(s,near,far,top,reach):
    # A visible, shingled hip over the wing with swept corners and gilded drip edge.
    def point(u,v):
        x=near+(far-near)*u
        heave=(u-.53)**2*2.7
        lift=1.82*max(0,1-v)**1.72+heave+.32*v**5
        return V((x*s,-4.32-reach*v,top+lift))
    for k in range(6):
        t=k/6
        n=14
        for j in range(n):
            u=j/n
            rings=[]
            for v in [t-.006,t+.18]:
                a=point(u,v);b=point(u+.07125,v)
                h=Z*((v-t)*.344)
                rings.append([a+h,b+h,b-Z*.11,a-Z*.11])
            sweep(rings,13,True)
    path=[point(j/32,1) for j in range(33)]
    spar([p-Z*.078 for p in path],.251,.26,1,True)
    spar([p-Y*.131 for p in path],.056,.057,7)
    for i in range(5):
        path=[point(i/4,v/16)+Z*.066 for v in range(17)]
        spar(path,.091,.076,7 if i in (0,4) else 3)
        tube([path[-1],path[-1]-Z*.192],[.129,.081],7,6)
    for t in [.23,.78]:
        p=point(t,1)
        beam(p+Y*.69-Z*.586,p-Z*.184,.17,.198,0,True)

def aquarium_fan(p,s,hue,height):
    # Branched sea fans and pink and gold polyps.
    for i in range(4):
        t=(i-1.5)*.48
        q=p+s*height*t*.52+Z*height*(1-.44*t*t)
        mid=p.lerp(q,.48)+s*.036
        tube([p,mid,q],[.069,.038,.019],hue,6)
        for j in [-1,1]:
            r=q.lerp(mid,.33)+s*j*.086*height
            tube([mid,r,r+Z*.118*height],[.031,.022,.008],hue,5)
        orb(q,.038,7,6)

def pot(p,size=1):
    tube([p+Z*h*size for h in (0,.062,.429,.501,.557)],[r*size for r in (.23,.267,.371,.38,.33)],0,10)
    for z,r in ((.051,.27),(.41,.374),(.511,.39)):
        post(p+Z*z*size,r*size,.029*size,7,False,10)
    fern(p+Z*.51*size,.71*size)

def louvers(o,sign,r):
    # Two facets per louver and turned metal pins surround the porthole.
    for radius,w,c in [(r,.083,1),(r*.89,.032,7),(r*.65,.017,7)]:
        hoop(o,Y*radius,Z*radius,w,c,36)
    for j in range(8):
        d=Y*cos(j*pi/4)+Z*sin(j*pi/4)
        orb(o+d*r-X*sign*.084,.034,7,6)
        tube([o,o+d*r*(.78 if j%2==0 else .52)],[.102,.011],7 if j%2==0 else 9,4)

def canted(x,y,z,w,d,h,c):
    # Rounded seam on the edge of the quilt. The shoulder softens into the ticking.
    rings=[]
    for scale,height in ((.85,0),(.982,.17),(1,.49),(.968,.73),(.852,.98),(.24,1)):
        ring=[]
        for i in range(20):
            a=tau*i/20
            def soft(f):return math.copysign(abs(f)**.37,f)
            ring.append(V((x+w*.5*scale*soft(cos(a)),y+d*.5*scale*soft(sin(a)),z+height*h)))
        rings.append(ring)
    cloth(c,lambda:sweep(rings,14,False,True))
    tube(rings[2]+[rings[2][0]],.009,10,5)

def cascade_bank(s,x,y,z,w,high):
    # Splash apron and the projecting spring mouth behind the curved ribbon.
    p=V((x,y,z))
    box(p-Z*.186,(w+.27,.61,.316),4,True)
    for t in (-1,1):
        q=p+X*t*(w*.5+.265)
        rock(q-Z*(high+2.31),.651,high+2.44,5 if t==1 else 4,True)
        fern(q-Z*.022,.74)
        if high>1:garland(q-Y*.29,2.37)

def branches(p,h):
    for j in range(5):
        q=p+V((R(-.41,.41),R(-.25,.25),0))
        tube([q,q+Z*h*.48,q+Z*h],[.021,.032,.016],6,5)
        for k in range(4):
            d=direction(k,4)
            o=q+Z*(h-.043)
            orb(o+d*.063,(.079,.072,.059),9 if j%2 else 7,6)
        orb(q+Z*h,.058,10,6)

