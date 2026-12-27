"""Saltglass fishing lodge. Blender dimensions are metres. Positive Y faces inland."""
from nacre import *
from salon import CENTRE,settees,inlay
def log(a,b,r=.15,c=0,solid=True):
    tube([V(a),V(b)],r,c,10,solid)
from roof import portico,wall,roofing,lantern
def wheel(p,r):
    for scale,c in [(1,0),(.93,7),(.24,7)]:hoop(p,X*scale*r,Z*scale*r,.048*r,c,40)
    for i in range(8):
        d=X*cos(i*pi/4)+Z*sin(i*pi/4)
        tube([p+d*t*r for t in (.07,.28,.74,1.05,1.18,1.27,1.32)],[r*k for k in (.062,.074,.031,.044,.072,.065,.023)],1,9)
    tube([p-Y*.116,p+Y*.114],r*.19,7,16)
    orb(p-Y*.116,r*.106,2)
def tackle(p, *, rear=False):
    starts=[(part,len(part.v)) for part in (kit.body,kit.detail)]
    # Hand-turned cork grips, little brass spinning reels, eyes and monofilament.
    box(p+Z*.156,(3.15,.88,.26),0)
    box(p-Y*.28+Z*.7,(3.15,.11,1.18),3)
    box(p-Y*.112+Z*1.178,(3.12,.26,.12),1)
    box(p-Y*.112+Z*1.226,(3.12,.268,.036),7,False)
    for j in range(6):
        q=p+X*(j-2.5)*.467
        h=2.37+.34*cos(j*1.33)
        post(q+Z*.257,.042,.526,1,False)
        for z in (.27,.59,.724):post(q+Z*z,.056,.038,7,False)
        tip=[q+Z*(.76+t*h)+X*(.19*t*t)-Y*(t*.18) for t in (0,.25,.55,.75,1)]
        tube(tip,[.031,.027,.018,.012,.008],11,8)
        line=[]
        for a in tip:
            hoop(a+Y*.051,X*.037,Z*.04,.009,7,8)
            line.append(a+Y*.054)
        tube(line,.003,10,4)
        o=q+Y*.103+Z*.66
        tube([o-X*.08,o+X*.08],.109,2 if j%2 else 9,12)
        for s in [-1,1]:tube([o+X*s*.068,o+X*s*.087],.133,7,12)
        log(o+X*.091,o+X*.122+Z*.119,.014,11,False)
        log(o+X*.109+Z*.119,o+X*.177+Z*.119,.026,0,False)
    if rear:
        # Turn the whole rack at the rear window. The backboard goes against
        # the glass and the reels face the passage. Preserve winding and UVs.
        for part,first in starts:
            for v in part.v[first:]:
                v.x,v.y=2*p.x-v.x,2*p.y-v.y

def lodge():
    # Foundation, entry deck, sill and long staggered honey-oak boards
    box((0,.48,-.21),(13.38,14.45,.47),3)
    for j in range(40):
        y=-6.49+j*.357
        center=((j%4)-1.5)*1.84
        for left,right in [(-6.65,center),(center,6.65)]:
            beam((left+.004,y,.103),(right-.004,y,.103),.354,.164,1 if j%4!=1 else 0,False)
    # One collision surface avoids catching the controller on board seams.
    box((0,.48,.088),(13.32,14.34,.18),3)
    for i in range(3):
        box((0,-6.85-i*.325,.108-i*.016),(4.43+i*.31,.398,.147),0)
        box((0,-7.036-i*.325,.156-i*.016),(4.49+i*.31,.048,.032),7,False)
    wall()
    tidepool()
    portico()
    roofing()
    # Suspended wheel with a cluster of brass oil lanterns.
    hub=V((0,CENTRE.y,3.48))
    for r,c in [(.531,0),(.583,9),(.156,7)]:hoop(hub,X*r,Y*r,.042,c,30)
    for k in range(6):
        d=X*cos(pi*k/3)+Y*sin(pi*k/3)
        log(hub,hub+d*.64,.033,11,False)
        lantern(hub+d*.549-Z*.312,.875)
        if k%2==0:log(hub+d*.51,hub+Z*.697,.019,11,False)
    log(hub+Z*.666,hub+Z*2.58,.037,11,False)
    lantern(hub-Z*.361,1.19)
    # Planked reef wall, brass-framed aquarium surround and trophy shelves
    for s in [-1,1]:
        for j in range(12):box((s*5.51,3.9,.333+j*.316),(1.507,.39,.312),0 if j%3 else 1)
        wheel(V((s*5.49,3.54,2.65)),.5)
    for j in range(6):
        box((0,3.88,.208+j*.065),(9.52,.285,.063),0,False)
    box((0,3.54,.48),(9.95,.56,.128),1,False)
    box((0,3.26,.485),(9.95,.04,.069),7,False)
    box((0,3.89,4.41),(11.09,.26,.932),3)
    box((0,3.63,4.025),(10.88,.63,.125),1)
    for i in range(-3,4):
        p=V((1.31*i,3.721,4.45))
        hoop(p,X*.489,Z*.489,.034,7,28)
        tube([p+Y*.087,p+Y*.096],.49,2,26)
    settees()
    tackle(V((3.93,-4.58,.187)))
    inlay(CENTRE,1.243)
    for k in range(4):
        j=k*2-3
        tube([(j,3.7,4.91),(j,3.34,5.04),(j,3.14,4.96)],.048,7,8)
        post((j,3.14,4.88),.136,.091,11,False,12)
        post((j,3.14,4.854),.119,.034,15,False,12)

def tidepool():
    # Fit the entire cabinet to the left window bay, facing into the room.
    first=[(part,len(part.v)) for part in (kit.body,kit.detail)]
    p=V()
    for z,w,d,h,c in [(.084,1.82,.856,.142,3),(.409,1.71,.776,.561,0),(.716,1.946,.937,.094,1),
            (.784,1.793,.821,.077,11),(.834,1.774,.793,.038,7),(1.71,1.78,.793,.103,11),(1.768,1.79,.805,.023,7)]:
        box(p+Z*z,(w,d,h),c,z<.78)
    for x in (-.551,0,.551):
        q=p+X*x-Y*.407
        box(q+Z*.39,(.503,.067,.473),3,False)
        box(q+Z*.39-Y*.038,(.411,.034,.368),0,False)
        orb(q-Y*.089+Z*.489,.037,7,8)
    for s in (-1,1):
        for t in (-1,1):
            post(p+X*.84*s+Y*.376*t+Z*.829,.029,.853,11,False,6)
    box(p+Y*.377+Z*1.27,(1.694,.027,.89),2,False)
    for j in range(20):
        q=p+X*R(-.692,.692)+Y*R(-.236,.244)+Z*.879
        rock(q,R(.059,.144),R(.067,.238),4,False)
        sprig_height=R(.16,.44)
        for k in range(3):
            d=q+Z*sprig_height*R(.46,1)+V((R(-.11,.11),R(-.036,.036),0))
            tube([q,q.lerp(d,.49)+X*.032,d],[.019,.034,.009],6 if j%4 else 9,5)
    for j in range(2):
        a=p+X*(.29-j*.56)+Y*.342+Z*1.741
        tube([a,a+Z*.292,a+Z*.324-Y*.306],.024,11,8)
        post(a+Z*.266-Y*.306,.11,.066,11,False,10)
        post(a+Z*.241-Y*.306,.091,.027,7,False,10)

    for part,start in first:
        for v in part.v[start:]:
            v.x,v.y,v.z=-5.72-v.y,-3.79+v.x,.185+v.z
