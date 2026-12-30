"""Soundings • the western headland and its two hanging falls.
Local +Y is up. The exposed wall faces -Z and recedes seaward to the east.
"""
from soundings_tools import *

R=random.Random()
rand=R.uniform
UP=V(0,1,0)
WHITE=(.956,.991,1.)
STONE=(.416,.489,.555)
GOLD=(.655,.649,.289)
PINE=(.143,.281,.218)


def blend(a,b,t):
    return tuple(x*(1-t)+y*t for x,y in zip(a,b))


def line(x,stations):
    for (a,h),(b,k) in zip(stations,stations[1:]):
        if x<=b:
            return h+(k-h)*max(0,(x-a)/(b-a))
    return stations[-1][1]


class Piece:
    def __init__(self,name,kind,smooth=False):
        self.name,self.kind,self.smooth=name,kind,smooth
        self.verts,self.faces,self.color,self.flow=[],[],[],[]

    def grid(self,rows,loop=False,cap=True,flip=False):
        for j,row in enumerate(rows):
            n=len(row)
            start=len(self.verts)
            for p,c,t in row:
                self.verts.append(tuple(p))
                self.color.append(c)
                self.flow.append(t)
            if j:
                for i in range(n if loop else n-1):
                    k=(i+1)%n
                    f=(start-n+i,start+i,start+k,start-n+k)
                    self.faces.append(f[::-1] if flip else f)
            elif loop and cap:
                self.faces.append(tuple(range(start,start+n)))
        if loop and cap:
            self.faces.append(tuple(reversed(range(start,start+n))))

    def write(self):
        mesh(self.name,self.verts,self.faces,self.color,self.kind,self.smooth,self.flow)


# World-space stations along the skyline. Upper and lower shelves break the
# slope at the lip of each fall. Corrugate the faces around the spillway.
RIDGE=((-170,0),(-158,63),(-140,106),(-116,124),(-93,132),(-75,144.5),
       (-69,132),(-57,111),(-41,104),(-32,96),(-15,88),(-4,87),
       (14,98),(24,104),(37,86),(54,70),(74,65),(81,52),(96,56),
       (110,45),(121,36),(136,21),(143,24),(151,12),(160,-2))
UPPER=((-170,0),(-131,87),(-74,83),(-42,78),(-10,71),(0,68.53),
       (18,66.7),(39,55),(60,48),(88,39),(112,24),(140,11),(160,0))
LOWER=((-170,0),(-131,48),(-83,51),(-56,42),(-15,37),(0,32.7),
       (12,30.86),(29,30.4),(63,27),(97,17),(115,14),(140,6),(160,0))
# z, height stage, depth of folds, tone, and ground cover.
LAYERS=((-57,0,1,.43,0),(-53,.11,1,.65,0),(-48,.41,.91,.75,0),
        (-45,.61,.7,.88,0),(-44,.82,.44,.74,0),(-42,.98,.52,.94,0),
        (-40,1,.64,1.,.77),(-34,1.016,.59,1.,.94),(-26,1.035,.77,.75,.72),
        (-23,1.1,.58,.61,.02),(-20,1.35,.62,.78,0),(-17,1.58,.49,.94,0),
        (-15,1.79,.54,.71,0),(-12,1.94,.35,.93,.05),(-10,2,.38,1.,.52),
        (-6,2.016,.51,1.,.94),(1,2.11,.71,.77,.84),(6,2.21,.55,.68,.45),
        (10,2.38,.48,.78,.12),(14,2.56,.68,.85,.04),(18,2.63,.64,.97,.76),
        (25,2.67,.75,.95,.89),(30,2.74,.64,.7,.05),(34,2.91,.42,.91,0),
        (38,2.99,.49,.96,.14),(41,3,.36,.89,.79),(48,2.76,.39,.68,.64),
        (55,0,.0,.51,0))


def headland():
    positions=[]
    for j,(z,t,w,shade,moss) in enumerate(LAYERS):
        row=[]
        for i in range(121):
            x=-170+330*i/120
            edge=min(1,(x+170)/33,(160-x)/28)
            fold=sin(.078*x+.111*z)+.46*cos(.182*x-.08*z)+.17*sin(.563*x+.09*z)
            wall=min(1.,max(0.,(abs(x-(31-15.5*t))-13)/19))
            if t>2.11:
                wall=1.
            gain=edge*wall
            lower=line(x,LOWER)
            upper=line(x,UPPER)
            top=line(x,RIDGE)
            y=line(t,[(0,-5.8),(1,lower),(2,upper),(3,top)])
            if i in (0,120):
                y=-5.1
            if 0<t<3.001:
                y+=gain*(fold*2.75+rand(-1.38,1.44))
            if wall<1 and 1<=t<=2.11:
                # A milled trough beneath the pool and the two overhangs.
                local=line(t,[(1,29.46),(1.038,29.8),(1.1,34.),
                              (1.94,66.41),(2,68.35),(2.016,68.41),(2.11,72.)])
                y=y*wall+local*(1-wall)
            if j==len(LAYERS)-1:
                y=-5.8
            bank=min(1,max(0,(x-50)/106))
            depth=z+(3.55*fold+rand(-.87,.87))*gain*w+bank*34*(1-(z+57)/112)
            dx=gain*(1.25*sin(.15*z+.24*x)+.55*rand(-1,1))
            tone=tint(STONE,shade*(.97+.084*sin(x*.21-z*.15)+rand(-.1,.12)))
            turf=blend((.274,.42,.228),(.664,.706,.286),rand(.14,.94))
            tone=blend(tone,turf,moss)
            row.append((V(x+dx,max(-5.96,min(143.,y)),depth),tone,0.))
        positions.append(row)
    cliff.grid(positions)
    return positions


def plate(p,scale,c,slope=-.35,depth=.07,tilt=.05,n=8,dressed=False,group=None):
    """Chamfered, riven block. A stepped dark bed and bright rim face the camera."""
    target=group or cliff
    sx,sy,sz=scale
    phase=rand(0,2*pi)
    profile=((-1,.57,.57),(-.48,.97,.69),(.35,1.,.93),(.84,.84,1.02),(1.,.42,1.17))
    if dressed:
        profile=((-1,.73,.52),(-.72,.98,.72),(-.36,1,.83),(-.28,.91,.57),
                 (-.16,1,.94),(.59,1.,.86),(.81,.94,1.07),(.98,.66,1.18))
    corners=[(k*2*pi/n+phase,rand(.87,1.15),rand(-.14,.12)) for k in range(n)]
    rows=[]
    for j,(level,r,light) in enumerate(profile):
        ring=[]
        for a,size,dy in corners:
            width=r*size*(1+.054*sin(3*a+level))
            dx=sx*width*cos(a)
            dz=sz*width*sin(a)
            v=p+V(dx+level*sy*tilt,sy*(level+dy)+dx*slope+dz*depth,dz)
            # Taper the submerged footing below the beach datum.
            if v.y< -5.4:
                v.y=-5.4-.56*tanh((-5.4-v.y)*.9)
            ring.append((v,tint(c,light*(.95+.081*cos(4*a+phase))),0.))
        rows.append(ring)
    target.grid(rows,True)


def spruce(p,h):
    """Alternating tiers of overhanging boughs, dark lower faces, sunlit tips."""
    lean=V(rand(-.042,.057),0,rand(-.032,.032))
    p=p-UP*(.104*h)
    trunk.grid([[(p+h*(UP*t+lean*t+r*V(cos(a),0,sin(a))),(.34,.226,.138),0.)
                 for a in (0,pi*.4,pi*.8,pi*1.2,pi*1.6)]
                for t,r in ((-.13,.034),(.65,.016))],True)
    needle=blend(PINE,(.34,.386,.118),rand(0,.53))
    phase=rand(0,2*pi)
    breadth=rand(.81,1.21)
    for j in range(4):
        tier=.245+j*.202
        radius=(.176-.028*j)*breadth
        top=tier+(.367 if j<3 else .291)
        shade=1.+j*.052
        rows=[]
        for layer in range(3):
            ring=[]
            for i in range(8):
                a=phase+i*pi*.25+j*.92
                if layer==0:
                    level=tier-.029
                    r=radius*.29
                    val=.54
                elif layer==1:
                    level=tier+rand(-.071,.041)
                    r=radius*rand(.82,1.16)*(1.14 if i%2 else .81)
                    val=rand(.83,1.27)
                else:
                    level=top
                    r=.0037
                    val=1.31
                v=p+h*(UP*level+lean*level+V(cos(a),0,sin(a))*r)
                ring.append((v,tint(needle,val*shade),0))
            rows.append(ring)
        forest.grid(rows,True)
    if h>4.1:
        sprays(p,h,lean,breadth,needle,phase,forest)


def sprays(p,h,lean,breadth,needle,phase,canopy):
    # The silhouette comes from overlapping split branches. Work from the
    # trunk outwards, drooping at the base and lifting the last needles.
    rng=random.Random(int(phase*13049))
    for k in range(26 if h>8.5 else 17):
        f=k/(26 if h>8.5 else 17)
        a=phase+2.39996*k+.14*sin(k)
        radial=V(cos(a),0,sin(a))
        side=V(-sin(a),0,cos(a))
        t=.243+.77*f
        foot=p+(UP+lean)*t*h
        width=h*(.046+.226*(1-f)**.7)*breadth*rng.uniform(.79,1.19)
        tip=foot+width*(radial+UP*(.29*f-rng.uniform(.16,.38)))
        start=len(canopy.verts)
        for u,v,z,shade in ((0,0,.21,.55),(.55,.33,-.07,.86),(.84,.16,-.059,1.22),
                             (1,0,.07,1.46),(.73,-.24,-.06,1.24),(.51,-.35,.04,.91),
                             (.61,.03,.24,1.22)):
            canopy.verts.append(tuple(foot.lerp(tip,u)+(side*v+UP*z)*width))
            canopy.color.append(tint(needle,(.92+.32*f)*shade))
            canopy.flow.append(f)
        canopy.faces.extend((start+j,start+(j+1)%6,start+6) for j in range(6))


def terrace(grid):
    # Bands of rock are pitched consistently, with individual chips tilting
    # against the grain. Use the actual ledges for root and scree attachment.
    for j,count in ((2,22),(4,19),(10,22),(12,15),(18,14),(22,19),(23,11)):
        for _ in range(count):
            p=grid[j][R.randrange(9,114)][0].copy()
            if (j<9 and -3<p.x<49) or (9<=j<16 and -26<p.x<25):
                continue
            size=rand(.61,1.24)*min(1.,max(.32,p.y/27))
            if j>=18:
                p+=V(0,-2.17,1.2)
                size*=.67 if p.x< -105 else .78
            if p.x< -125:
                size*=.48
                p+=V(2.8,-2.4,1.1)
            color=tint(STONE,rand(.91,1.39))
            plate(p,(size*rand(6,15),size*rand(2.66,6.52),size*rand(2.7,6.1)),color,
                  rand(-.83,-.27),.16,rand(-.09,.34),9,True)
    # Closely spaced saplings on the skyline. Reserve the tall old trees for
    # the near slopes to make the distance between the two falls legible.
    for j,count,height in ((6,9,13.6),(7,10,10.1),(15,14,10.3),(16,9,7.6),(20,11,7.1),(25,12,4.5)):
        for _ in range(count):
            centre=R.randrange(8,115)
            for k in range(R.randrange(2,6)):
                i=centre+R.randrange(-3,4)
                p=grid[j][i][0].lerp(grid[j][i+1][0],rand(.06,.95))
                if p.y<3 or (j<10 and -7<p.x<44) or (10<=j<19 and -14<p.x<16):
                    continue
                if p.x>133 and j>16:
                    continue
                h=min(144.9-p.y,height*rand(.46,1.27))
                if h>2.22:
                    spruce(p,h)
    # Descending spurs of grass on the lower shoulders.
    for j,i in ((6,15),(6,25),(7,31),(15,18),(15,30),(15,44),(7,85),(7,98)):
        p=grid[j][i][0]
        plate(p,(10.2,1.1,4.5),(.513,.599,.259),-.18,.14,.07,8,False,forest)
        for k in range(3):
            x=rand(-5.6,5.6)
            spruce(p+V(x,.81-.18*x,rand(-1.,1.)),rand(7.2,13.))

def shoreline():
    for i in range(63):
        x=rand(-142,144)
        east=max(0.,(x-59)/98)
        z=-53+east*32+rand(-9,3)+2.91*sin(x*.102)
        if 14<x<41:
            continue
        r=rand(1.6,7.16)
        plate(V(x,.04,z),(1.44*r,.57*r,.91*r),tint(STONE,rand(.78,1.35)),
              rand(-.46,-.05),.04,.14,8)
    # Split buttresses frame the two openings. Keep the cascade visibly
    # recessed between the shoulders without crossing the white-water sheets.
    for x,y,z,w,h,d,angle in (
            (-41,22,-49,24,12,10,-.39),(-19,27,-40,17,7,7,-.31),
            (-11,17,-47,16,8,8,-.57),(1,9,-50,13,8,7,-.61),
            (57,18,-41,20,11,10,-.34),(48,25,-39,15,7,8,-.34),
            (56,7,-53,17.5,6,7,-.37),(74,11,-43,20,9,11,-.46),
            (-29,56,-21,15,8,7,-.44),(-20,59,-16,12,11,9,-.42),
            (32,51,-21,13,9,6,-.32),(38,39,-23,15,6,7,-.56),
            (49,47,-17,16,9,7,-.31),(-61,38,-39,20,8,8,-.37)):
        p=V(x,y,z)
        plate(p,(w,h,d),tint(STONE,rand(.87,1.06)),angle,.13,.1,10,True)
        # Flat grassy cap with a broken outline at the exposed edge.
        grass=p+UP*h*.89
        plate(grass,(w*.81,.74,d*.71),(.473,.551,.245),angle,.13,.09,10,False,forest)
        for m in range(3):
            offset=rand(-.42,.43)*w
            spruce(grass+V(offset,angle*offset,rand(-.17,.24)*d),rand(5.6,13.1))
    # Close shingle bars at the waterline, broken with individual skerries.
    for j in range(40):
        x=rand(-146.,122.)
        if 15<x<40:
            continue
        z=rand(-68,-57)+max(0,x-48)*.32
        r=rand(.57,3.1)
        plate(V(x,.13,z),(r*1.46,r*.61,r),tint(STONE,rand(.91,1.29)),rand(-.21,.15),.14,.18,7)


def whitewater(p,width,depth):
    # Low aerated tongues and a few secondary beads, with the base below water.
    for i in range(26):
        phase=rand(0,2*pi)
        r=rand(.39,.99)
        centre=p+V(width*cos(phase)*r,.36,depth*sin(phase)*r)
        height=rand(.57,2.15)*(1.44-r*.58)
        plate(centre,(rand(1.34,3.23),height,rand(1.16,2.13)),(.879,.965,.998),.04,.05,0,6,False,foam)
    for k in range(46):
        x=rand(-width*.9,width*.9)
        z=rand(-depth*.67,depth*.58)
        h=rand(.54,3.19)*max(.42,1-.31*abs(x)/width)
        base=p+V(x,0,z)
        rows=[]
        for t,r in ((0,.53),(.51,.36),(1,.083)):
            center=base+V(x*.31*t,h*t,-1.71*t*t)
            rows.append([(center+r*V(cos(a),0,sin(a)),WHITE,0.) for a in (0,pi/2,pi,pi*1.5)])
        foam.grid(rows,True)
        if k%2==0:
            q=base+V(x*.32,h+.58,-1.98)
            plate(q,(.16,.242,.19),WHITE,0.,0.,0.,4,False,foam)


def plunge(top):
    # Build the curtain from a folded central sheet, a family of uneven
    # white streamers, and narrow outriders peeling off the fractured lip.
    x0,y0,z0,dx,dy,dz,span=(0,69.,-10.8,7.5,38.,17.,5.27) if top else (22.4,30.94,-42.,8.14,31.37,17.42,7.04)
    def sample(t,u,offset):
        q=max(0.,(t-.118)/.882)
        lead=min(1.,t/.118)
        x=x0+q*dx+u*span*(1+.09*sin(q*6)+.3*q**3)
        x+=.223*sin(u*5.2+q*3.53)+.124*sin(q*18.7+u*3.87)
        y=y0-dy*q*q+.094*cos(13*u+q*19)
        z=z0+5.11*(1-lead)-dz*q-.71*sin(pi*q)
        z+=.54*cos(7*u+q)+.28*sin(14.61*u+q*.81)+.18*cos(u*39+q)
        return V(x,y,z-offset)
    for stream in range(15):
        middle=(stream-7.9)*.172+rand(-.051,.051)
        half=rand(.013,.072) if stream>0 else 1.
        base=R.choice([(.86,.948,.993),WHITE,(.73,.917,.987)])
        offset=rand(.36,.93) if stream else 0.
        rows=[]
        count=3 if stream else 28
        for j in range(19):
            t=j/18
            row=[]
            for i in range(count+1):
                w=2*i/count-1
                u=w if not stream else middle+w*half*(1+.34*sin(t*18+stream))
                p=sample(t,u,offset*sin(pi*t)**.46)
                if stream:
                    c=blend(base,WHITE,.67*(1-abs(w)))
                else:
                    c=blend((.303,.609,.771),(.886,.979,1.),.51+.31*cos(16*u+2*t)+.13*sin(38*u))
                row.append((p,c,t))
            rows.append(row)
        # The visible skin faces -Z. +t points downward and across the ledge.
        sheets.grid(rows,flip=True)
    whitewater(V(x0+dx,y0-dy+.48,z0-dz-.77),span*1.61,4.43)


def basin():
    rows=[]
    for j in range(13):
        t=j/12
        row=[]
        for i in range(17):
            u=i/8-1
            p=V(7.4+t*15.0+u*(9.2+3.18*sin(pi*t)),30.89+.18*(1-t)+.108*sin(3*i+j*.6),-24.-18.08*t)
            row.append((p,blend((.168,.49,.567),(.81,.938,.97),.28+.25*cos(14*u+t*3)),0.))
        rows.append(row)
    foam.grid(rows,flip=True)
    for k in range(14):
        t=rand(0,1)
        x=8+t*14.6+R.choice((-1,1))*rand(10.8,13.7)
        plate(V(x,30.06,-25-16*t),(rand(1.,3.11),rand(1.17,2.42),2.33),STONE,-.17,.12,.13,7)


def build(id):
    global cliff,forest,trunk,sheets,foam
    R.seed(37901)
    cliff=Piece('West shore | fracture planes',1)
    forest=Piece('Skylight pines and turf',2)
    trunk=Piece('Wind-bent trunks',4)
    sheets=Piece('Twin falls | flowing curtains',3,True)
    foam=Piece('Hanging pool and spindrift',4,True)
    terrace(headland())
    shoreline()
    basin()
    plunge(True)
    plunge(False)
    # Low western spur planted down into the beach, below the high ridge.
    for x,y,z,w,h in ((-132,10,-51,22,12),(-111,16,-53,22,13),(-91,9,-57,20,8)):
        p=V(x,y,z)
        plate(p,(w,h,11),tint(STONE,1.13),-.31,.12,.14,10,True)
        ledge=p+UP*h*.89
        plate(ledge,(w*.68,1.12,7),(.473,.573,.258),-.31,.12,.14,8,False,forest)
        for d in (-6.,1.,5.):
            spruce(ledge+V(d,.8-.31*d,rand(-2.2,2.2)),rand(8.,15.8))
    for group in (cliff,forest,trunk,sheets,foam):
        group.write()
