"""Curved salon settees around the floor compass, in metres."""
from nacre import *

CENTRE=V((0,-.58,.185))
OPENING=math.radians(59)
# Surface codes 16-19 are separate from the atlas cells on the UV0 layer.
PETROL,LINEN,SAFFRON,LAGOON=16,17,18,19

def cloth(color,make):
    # Record the vertices belonging to each textile. The export triangulates
    # faces but preserves the source vertex indices.
    part=kit.detail
    first=len(part.v)
    make()
    if not hasattr(part,'fabrics'):part.fabrics={}
    part.fabrics.update(dict.fromkeys(range(first,len(part.v)),color))

def at(angle,radius,z):
    return CENTRE+V((cos(angle)*radius,sin(angle)*radius,z))

def profile(r,w,b,h,rounding,lean=0):
    # Four quarter-rounds on the radial section of the cushions and wood rails.
    path=[]
    for i in range(4):
        for j in range(3):
            t=pi*.5*(i+j/2)
            x=(w*.5-rounding)*(1 if i in (0,3) else -1)+rounding*cos(t)
            z=(h*.5-rounding)*(1 if i in (0,1) else -1)+rounding*sin(t)
            path.append((r+x+lean*z,b+h*.5+z))
    return path

def rail(start,end,r,w,b,h,c,solid=False):
    cross=profile(r,w,b,h,min(.022,min(h,w)*.37))
    steps=max(2,math.ceil((end-start)*13))
    sweep([[at(start+(end-start)*j/steps,x,z) for x,z in cross] for j in range(steps+1)],c,solid)

def cushion(start,end,r,w,b,h,color,lean=0):
    cross=profile(r,w,b,h,min(.068,min(w,h)*.32),lean)
    rings=[]
    for f,scale in [(0,.797),(.028,.944),(.104,1),(.32,1.039),(.5,1.05),(.68,1.039),(.896,1),(.972,.944),(1,.797)]:
        mid=b+h*.5
        rings.append([at(start+(end-start)*f,r+(x-r)*scale,mid+(z-mid)*scale) for x,z in cross])
    cloth(color,lambda:sweep(rings,14,False))
    # Cream welt follows the visible edge and rounds the ends of each pad.
    path=[ring[4] for ring in rings]
    path.extend(rings[-1][5:9])
    path.extend(ring[8] for ring in rings[-2::-1])
    path.extend(rings[0][7:3:-1])
    tube(path,.0085,10,5)

def pillow(angle,color,tilt):
    # Plump linen cushion with a stitched flange and a woven compass applique.
    radial=V((cos(angle),sin(angle),0))
    tangent=Z.cross(radial)
    ahead=(-radial+Z*.29).normalized()
    up=Z.lerp(radial,.225).normalized()
    side=tangent*cos(tilt)+up*sin(tilt)
    vertical=up*cos(tilt)-tangent*sin(tilt)
    center=at(angle,1.836,.758)
    def soft(t):return math.copysign(abs(t)**.52,t)
    border=[side*(.24*soft(cos(tau*j/24)))+vertical*(.224*soft(sin(tau*j/24))) for j in range(24)]
    rings=[[center+ahead*z+v*f for v in border] for z,f in
           [(-.11,.42),(-.084,.78),(-.042,.94),(0,1),(.042,.94),(.084,.78),(.114,.42)]]
    cloth(color,lambda:sweep(rings,10,False))
    tube(rings[3]+rings[3][:1],.008,10,5)
    mark=center+ahead*.119
    for j in range(4):
        t=pi*j*.5
        arm=side*cos(t)+vertical*sin(t)
        tip=side*sin(t)-vertical*cos(t)
        sweep([[mark+ahead*d+arm*.132,mark+ahead*d-tip*.034,mark+ahead*d+tip*.034]
            for d in (-.005,.001)],10 if color==SAFFRON else 2,False)


def inlay(p,r):
    # All points stay in separate 22.5 degree sectors. Seat the brass above
    # the enamel with a full-width wood border and a separate bearing hub.
    post(p+Z*.001,r*1.047,.014,0,False,96)
    cloth(PETROL,lambda:post(p+Z*.014,r*.991,.009,14,False,96))
    for radius,height,width in [(1.022,.018,.009),(.982,.025,.014),(.929,.026,.007)]:
        hoop(p+Z*height,X*r*radius,Y*r*radius,width,7,96)
    for i in range(64):
        angle=i*pi/32
        d=X*cos(angle)+Y*sin(angle)
        if i%4:
            length=.033 if i%2 else .062
            beam(p+d*r*(.917-length)+Z*.027,p+d*r*.917+Z*.027,.009,.006,7,False)
            continue
        tip=.894 if i%16==0 else .793 if i%8==0 else .594
        for sign,c in [(-1,7),(1,9)]:
            edge=angle+sign*(pi/16-.004)
            shoulder=X*cos(edge)+Y*sin(edge)
            sweep([[p+v*r+Z*h for v in (d*.115,shoulder*.351,d*tip)]
                   for h in (.022,.031)],c,False)
    post(p+Z*.03,r*.136,.009,7,False,48)
    post(p+Z*.038,r*.097,.007,9,False,40)
    post(p+Z*.044,r*.061,.007,7,False,32)


def settees():
    for heading in (0,pi):
        a,b=heading-OPENING,heading+OPENING
        # Use the wood itself as the lodge collider. The raised houses use
        # the seat volumes in the plan. No visible proxy inside the trim.
        rail(a,b,1.938,.731,.002,.115,3)
        rail(a,b,1.938,.79,.114,.024,7)
        rail(a,b,1.938,.924,.138,.161,0,True)
        rail(a,b,1.938,.933,.298,.022,7)
        rail(a,b,2.332,.134,.319,.556,0,True)
        rail(a,b,2.332,.15,.875,.033,7)
        for j in range(5):
            start=a+.101+j*(b-a-.202)/5
            end=a+.101+(j+1)*(b-a-.202)/5
            # The compressed pad is narrower than the space inside the
            # frame, even at the middle of the arc where the cloth bulges.
            cushion(start+.002,end-.002,1.759,.511,.323,.165,LAGOON)
            cushion(start+.002,end-.002,2.144,.188,.359,.648,PETROL,.062)
            for t in (.312,.688):
                u=start+(end-start)*t
                tube([at(u,2.032,.752),at(u,2.072,.752)],.018,9,8)
            for z in (.195,.737):
                tube([at((start+end)/2,2.386,z),at((start+end)/2,2.414,z)],.019,7,7)
        for sign in (-1,1):
            tip=heading+sign*(OPENING-.046)
            # End the arm at the inside of the curved back, with a narrow
            # reveal around its upholstered top. No crossing brass bands.
            rail(tip-.046,tip+.046,1.87,.785,.32,.294,0,True)
            rail(tip-.046,tip+.046,1.87,.788,.614,.023,7)
            cushion(tip-.043,tip+.043,1.87,.716,.638,.108,PETROL)
            pillow(heading+sign*.696,SAFFRON if sign<0 else LINEN,sign*.16)
