"""Soundings • natural landings, in Unity metres relative to each seabed mark.

The separate meshes keep the planted rock strata, living colonies and changing
shader behaviours editable in Blender. +Y points up, +Z towards the next cache.
"""
from soundings_tools import *

UP = V(0, 1, 0)
X = V(1, 0, 0)
Z = V(0, 0, 1)
R = random.Random()
rand = R.uniform
turn = 2*pi


def radial(a):
    return V(cos(a), 0, sin(a))


def tint(rgb, value):
    return tuple(min(1., max(0., x*value)) for x in rgb)


def mix(a, b, t):
    return tuple(x*(1-t) + y*t for x, y in zip(a, b))


class Skin:
    """Sweep closed sections, with independent pigment and deformation weights."""
    def __init__(self, name, kind=4, smooth=True):
        self.name, self.kind, self.smooth = name, kind, smooth
        self.vertices, self.faces, self.colors, self.detail = [], [], [], []

    def grid(self, rows, closed=True, cap=True):
        before = 0
        for j, row in enumerate(rows):
            start = len(self.vertices)
            for p, c, d in row:
                self.vertices.append(tuple(p))
                self.colors.append(c)
                self.detail.append(d)
            n = len(self.vertices) - start
            if j == 0:
                if cap:
                    self.faces.append(tuple(range(start, start+n)))
            else:
                for i in range(n if closed else n-1):
                    k = (i+1) % n
                    self.faces.append((before+i, start+i, start+k, before+k))
            before = start
        if cap:
            self.faces.append(tuple(reversed(range(start, start+n))))

    def pipe(self, pts, widths, base, tip=None, sides=6, sway=False):
        rows = []
        e = None
        for j, p in enumerate(pts):
            t = j/(len(pts)-1)
            axis = (pts[min(j+1,len(pts)-1)]-pts[max(j-1,0)]).normalized()
            if e is None:
                e = Z if abs(axis.z)<.87 else X
            e = (e-axis*axis.dot(e)).normalized()
            f = e.cross(axis)
            tone = mix(base,tip,t**1.4) if tip else base
            rows.append([(p+widths[j]*(cos(turn*k/sides)*e+sin(turn*k/sides)*f),
                          tone, t if sway else 0.) for k in range(sides)])
        self.grid(rows)

    def pebble(self, p, r, c, n=7, squish=.85, seed=0, d=0.):
        rows=[]
        for t, w in ((-.72,.43),(-.23,.95),(.32,1),(.84,.42)):
            row=[]
            for k in range(n):
                a = k*turn/n + seed
                ray = radial(a)
                ray.z *= .84
                row.append((p+r*(ray*w*(.93+.12*sin(3*a+seed))+UP*t*squish),
                            tint(c,.95+.13*t+.07*sin(5*a)),d))
            rows.append(row)
        self.grid(rows)

    def finish(self):
        if self.vertices:
            mesh(self.name,self.vertices,self.faces,self.colors,kind=self.kind,
                 smooth=self.smooth,detail=self.detail)


SLATE = (.32,.414,.469)
OBSIDIAN = (.239,.219,.205)
BLUE = (.256,.337,.443)
PEARL = (.97,.874,.648)


def slab(p, radii, color, lean=0., yaw=0., rake=0., n=10, stratum=False):
    """Broken tabular outcrop. A narrow bedding seam survives below the lip."""
    rx, ry, rz = radii
    phase = rand(0,turn)
    shape = [(k*turn/n+rand(-.15,.15),rand(.87,1.1),rand(-.12,.12)) for k in range(n)]
    rows = []
    profile = [(-1,.68,.56),(-.72,.95,.72),(.34,1,.82),(.71,.98,.93),(.91,.86,1.1),(.98,.55,1.07)]
    if stratum:
        profile[2:2] = [(-.29,.98,.81),(-.16,.91,.51),(-.087,1.035,.97)]
    for j,(level,scale,light) in enumerate(profile):
        row=[]
        for k,(a,width,chip) in enumerate(shape):
            radius = width * scale * (1+.056*sin(3*a+j+phase))
            x = rx*radius*cos(a)
            z = rz*radius*sin(a)
            y = ry*(level+chip+.045*cos(3*a+phase+j))+lean*x+rake*z
            pos = p+V(x*cos(yaw)-z*sin(yaw), y, x*sin(yaw)+z*cos(yaw))
            row.append((pos,tint(color,light*(1+.084*cos(4*a+phase))),phase))
        rows.append(row)
    outcrop.grid(rows)


def banks(site):
    """Graduated shelf on both sides, low chips washed into the sand at its foot."""
    base = OBSIDIAN if site==6 else BLUE if site in (4,5) else SLATE
    tiers = {1:3,2:4,4:6,5:4,6:3}[site]
    for side in (-1,1):
        for z in (-6.,-1.3,3.8,9.2):
            level = rand(-.15,.21)
            for k in range(max(1,round(tiers*rand(.68,1.29)))):
                w,h = rand(3.05,4.48),rand(.8,1.48)
                p = V(side*(9.7+.68*k+rand(-.34,.4)),level,z+rand(-.58,.58))
                slab(p,(w,h,rand(3.3,4.62)),tint(base,rand(.77,1.09)),
                     side*rand(.086,.29),rand(-.28,.28),rand(-.13,.14),12,True)
                level += h*rand(.88,1.4)
        for k in range(25):
            z=rand(-6.8,10.4)
            x=side*rand(4.6,8.15)+.47*cos(z)
            if site==2 and side>0 and z>0 and x<6.6:
                continue
            r=rand(.35,1.48)
            slab(V(x,-.12,z),(r*1.35,r*rand(.52,.94),r),tint(base,rand(.71,1.14)),
                 side*.12,rand(-.64,.64),rand(-.12,.12),8)
        for k in range(56):
            z=rand(-7.4,11)
            x=side*(1.6+rand(0,1)**1.12*3.77)+.32*sin(z*.91)
            r=.05+rand(0,1)**2*.31
            gravel.pebble(V(x,.005,z),r,tint(base,rand(.66,1.44)),6,rand(.52,.89),rand(0,turn))


def arch(forest):
    # These stations agree with Soundings.PortalRock and the diver slide volumes.
    s=1.32 if forest else 1.
    for i in range(14):
        a=pi*i/13
        p=V(3.3 if forest else 0,0,3.5)+s*V(4.15*cos(a),
            4.64*sin(a)-.29+.53*sin(2*a)+.26*sin(5*a),.6*sin(4*a))
        height=s*(1.1+.32*abs(cos(a)))
        for j,dz in enumerate((0,2.72,5.52) if forest else (0,)):
            size=1.035 if j else 1.
            slab(p+Z*dz,(s*rand(1.27,1.56)*size,height*size,s*1.76),
                 tint(SLATE,rand(.72,1.18)), -.29*cos(a),rand(-.24,.23),
                 rand(-.16,.14),11,True)
        ledge=p+V(.04,.48*height,-1.49*s)
        slab(ledge,(s*rand(.78,1.31),.33*s,.67*s),tint(SLATE,rand(.76,.97)),
             -.24*cos(a),rand(-.31,.33),.12,9)
        for k in range(6):
            gravel.pebble(ledge+V(rand(-.46,.55),.21*s,rand(-.36,.14)),
                          rand(.064,.22),R.choice([(.52,.5,.23),(.38,.41,.23),SLATE]),6)
        if forest:
            if i%3==1:
                sponges(ledge+UP*.18,.43,False)
            if i%2==1:
                grass(ledge+UP*.16,rand(.5,1.1))
        else:
            if i in (1,4,7,10,12):
                fan(ledge+UP*.15,rand(1.23,1.78),rand(-.39,.39), i in (4,10))
            if i in (0,3,6,9,12):
                tables(ledge-Z*.24,rand(.61,.96))
            if i in (2,5,8,11,13):
                sponges(ledge+UP*.17,rand(.32,.63),False)

def fan(p, h, yaw, soft=False):
    """Red gorgonian lace or a stouter thicket of rounded staghorn coral."""
    along=radial(yaw)
    front=radial(yaw+pi*.5)
    base=R.choice([(.68,.19,.118),(.84,.237,.126),(.75,.243,.172),(.85,.368,.26)])
    tip=mix(base, (.998,.779,.61), rand(.5,.77))
    def grow(a, direction, length, r, depth):
        vector=(UP*cos(direction)+along*sin(direction)+front*rand(-.18,.18)).normalized()
        bend=along*rand(-.127,.12)+front*rand(-.11,.11)
        mid=a+(vector*.49+bend)*length
        b=a+vector*length
        c=mix(base,tip,.48*(1-depth/5))
        if depth:
            living.pipe([a,mid,b],[r,r*.88,r*.67],c,tint(c,1.11),5)
            split=rand(.32,.72) if depth>1 else rand(.24,.55)
            for side in (-1,1):
                grow(b-vector*.31*r,direction*.68+side*split,length*rand(.57,.86),r*.72,depth-1)
            if depth>=3 and not soft:
                grow(mid,rand(-1.12,1.12),.51*length,.53*r,depth-2)
        else:
            living.pipe([a,mid,b,b+UP*r*.64],[r,r*1.09,r*.86,r*.38],c,tip,6)
    grow(p-UP*.09,rand(-.14,.14),h*.348,h*(.046 if soft else .074),5 if soft else 4)
    for side in (-1,1):
        grow(p+UP*.048,side*rand(.78,1.28),h*.3,h*(.032 if soft else .059),3)


def tables(p, s):
    """Tiered lettuce coral with scalloped rolled lips and pale polyp colonies."""
    for j in range(3):
        q=p+s*V((j-1)*.42,.28*j,-.09*j)
        r=s*rand(.62,.97)
        n=26
        rows=[]
        phase=rand(0,turn)
        pigment=R.choice([(.96,.62,.15),(.88,.45,.137),(.83,.628,.229)])
        for y,w,t in ((-.29,.105,.41),(.03,.18,.62),(.19,.81,.84),(.252,1,1.),
                      (.323,.985,1.22),(.28,.82,1.),(.22,.43,.85),(.185,.14,.68)):
            row=[]
            for i in range(n):
                a=turn*i/n
                l=w*(1+.072*sin(5*a+phase)+.057*sin(9*a))
                v=q+r*(l*radial(a)+UP*(y+l*(.078*cos(a+phase)+.043*sin(8*a+phase))))
                row.append((v,mix(tint(pigment,t),PEARL,.51 if t>1 else .035),0))
            rows.append(row)
        living.grid(rows)
        for k in range(0,n,2):
            v=Vector(rows[4][k][0])
            living.pipe([v-UP*.045*r,v+UP*rand(.024,.066)*r],[.039*r,.021*r],pigment,PEARL,5)


def sponges(p, h, violet):
    skin=R.choice([(.38,.28,.64),(.255,.31,.62)]) if violet else R.choice([(.89,.49,.085),(.83,.353,.08)])
    edge=(.629,.671,.973) if violet else (.982,.764,.392)
    for i in range(6):
        a=i*2.4
        lateral=radial(a)
        base=p+radial(a)*h*rand(.1,.46)-UP*.14*h
        high=h*rand(.59,1.18)
        r=h*rand(.095,.163)
        rows=[]
        for y,radius,c in ((0,1.2,tint(skin,.56)),(.45,1.,skin),(.83,.84,skin),(.95,1.03,edge),
                         (1.,.94,edge),(.97,.71,edge),(.87,.65,tint(skin,.52)),(.64,.49,tint(skin,.15))):
            q=base+UP*high*y+lateral*high*.33*y*y
            rows.append([(q+radial(k*turn/9)*r*radius+UP*r*.12*sin(3*k),c,0.) for k in range(9)])
        living.grid(rows)


def blade(p, a, length, width, c, tall=False):
    """Folded, twisting lamina with raised central vein and rippling free blade."""
    ray=radial(a)
    cross=ray.cross(UP)
    phase=rand(0,turn)
    arch=rand(.18,.37)
    sweep=rand(.16,.52)
    rows=[]
    for i in range(10):
        t=i/9
        bow=sin(pi*t)
        half=width*(.035+.97*(bow**.74))*(1+.096*sin(19*t+phase))
        mid=p+length*(ray*(sweep*t if tall else t)+UP*(t if tall else .23*t+arch*bow+.09*sin(5*t))+
                      cross*(.076*sin(phase+t*6)*t))
        twist=.75*sin(phase+6*t)
        side=cross*cos(twist)+(ray if tall else UP)*sin(twist)
        raised=(ray if tall else UP)*half
        pigment=mix(tint(c,.67),tint(c,1.32),t)
        row=[]
        for j,w in enumerate((-1.,-.63,0.,.62,1.)):
            v=mid+side*w*half+raised*(.21*abs(w)**2+.16*sin(t*17+w*4)*abs(w)+(.14 if j==2 else 0.))
            row.append((v,tint(pigment,(1.16,.86,1.24,.91,1.13)[j]),t))
        rows.append(row)
    leaves.grid(rows,closed=False,cap=False)


def grass(p, h):
    for i in range(5):
        blade(p+radial(i*2.4)*h*.078-UP*.084,i*2.4,h*rand(.42,1.07),.105*h,
              R.choice([(.37,.56,.145),(.144,.39,.154),(.52,.54,.141)]),True)


def sea_palm(p,h,hero=False):
    phase=rand(0,turn)
    drift=rand(-.7,.8)
    color=R.choice([(.413,.479,.098),(.536,.529,.131),(.242,.382,.098),(.291,.457,.164)])
    root=(.343,.271,.077)
    def mid(t):
        return p+V(t*(.55*sin(7*t+phase)+drift),t*h,.49*t*cos(5*t+phase))
    n=18 if hero else 12
    living.pipe([mid(i/n) for i in range(n+1)],[.034+.048*(1-i/n)**3 for i in range(n+1)],root,color,7)
    for i in range(7 if hero else 4):
        a=i*2.399+phase
        dr=radial(a)*rand(.28,.75)
        living.pipe([p+UP*.41,p+dr*.27+UP*.14,p+dr*.71+UP*.045,p+dr-UP*.31],
                    [.071,.076,.042,.018],root,tint(root,.7),5)
    for i in range(1,n+1):
        t=i/n
        a=i*2.397+phase
        start=mid(t)
        r=rand(.76,1.63)*(1.38 if hero else 1.06)
        blade(start,a,r,r*rand(.111,.165),color)
        if hero and i%2:
            living.pebble(start+radial(a)*.065+UP*.045,.071,tint(color,1.48),7,1.69)


def garden(forest):
    arch(forest)
    if forest:
        # Preserve the open lane on the left and the offset cave mouth at right.
        for side in (-1,1):
            for k in range(14):
                z=-6.4+1.31*k+rand(-.57,.46)
                x=side*rand(4.2,7.92)
                if side>0 and z>0:
                    x=rand(7.75,9.3)
                hero=k in (0,1,3,5)
                sea_palm(V(x,-.13,z),rand(6.8,14.7),hero)
        for x,z,h in ((-4.1,-4.9,12),(-3.2,-1.7,8.2),(4.86,-4.7,11),(6.1,-2.3,14),(-2.8,9.4,14)):
            sea_palm(V(x,-.14,z),h,True)
    for side in (-1,1):
        for j in range(7):
            z=-5.74+j*2.36+rand(-.42,.56)
            x=side*rand(3.52,5.62)
            if forest and x>0 and z>0:
                x+=3.6
            h=rand(.61,1.13)
            p=V(x,-.14,z)
            slab(p,(1.37*h,h,1.16*h),tint(SLATE,rand(.88,1.19)),.083*side,.28*side)
            crown=p+UP*h*.76
            grass(crown+V(-.34*side,0,-.39),rand(.62,1.3))
            if j%2==0:
                sponges(crown+V(-.42*side,0,.11),rand(.41,.68),False)
            if not forest and j in (0,3,5):
                tables(crown+V(-.38*side,.06,-.13),rand(.63,1.18))
            if not forest or j%3==1:
                fan(crown,rand(.67,1.2) if forest else rand(.95,1.84),rand(-.51,.57),j==1)

def geode(p,h):
    slab(p,(.49*h,.194*h,.374*h),BLUE,.07,rand(-.6,.6),.1,7)
    phase=rand(0,turn)
    for i in range(7):
        a=i*2.4+phase
        ray=radial(a)
        base=p+ray*h*(.015 if i==0 else rand(.07,.27))
        size=h*(1 if i==0 else rand(.26,.76))
        axis=UP+ray*(rand(.04,.21) if i==0 else rand(.33,.81))
        hue=R.choice([(.113,.75,.908),(.09,.62,.81),(.21,.47,.831)])
        rows=[]
        for level,r in ((-.06,1.33),(.18,1.12),(.56,.96),(.65,.99),(.8,.97),(1,.085)):
            row=[]
            for j in range(6):
                orientation=j*pi/3+phase
                direction=radial(orientation)
                height=level+(.047*cos(orientation+.96) if level<1 else 0.)
                q=base+size*(axis*height+direction*.164*r+ray*.065*level**2)
                shade=mix(BLUE,hue,min(1,max(0,height*1.6)))
                if level>.7:
                    shade=mix(shade,(.73,.966,1.),.19 if level<1 else .78)
                row.append((q,tint(shade,.79+.24*sin(orientation)),max(0,level)))
            rows.append(row)
        quartz.grid(rows)


def summits():
    for side in (-1,1):
        # Glacial strata taper towards two broken slate ridges. Their pale seams
        # follow the bedding dip, lifting together at the edge of the gorge.
        for j,(x,z,r,h) in enumerate(((6.,4.,3.21,6.04),(4.7,7.,2.69,8.67),(7.48,10.,3.75,10.7))):
            phase=rand(0,turn)
            profile=[(-.22,1.),(.11,1.05),(.33,.97),(.53,.92),(.73,.69),(.91,.41),(1,.065)]
            for tier,((bottom,breadth),(top,crest)) in enumerate(zip(profile,profile[1:])):
                section=[]
                pigment=tint(BLUE,rand(.78,1.21))
                for u,fac,lit in ((-.28,.93,.63),(.02,.98,.72),(.09,.99,.81),(.12,1.,.94),(.18,1.,1.03),(.23,1.,.9),
                                  (.74,1.03,.97),(.9,1.03,1.1),(1.,.92,1.21)):
                    t=bottom+u*(top-bottom)
                    row=[]
                    for i in range(13):
                        a=i*turn/13
                        w=(breadth*(1-u)+crest*u)*fac*(1+.094*sin(3*a+phase)+.058*cos(7*a+t))
                        dx=cos(a)*r*w
                        dz=sin(a)*4.06*w
                        dy=t*h-dx*.58*side+dz*.29+.13*sin(3*a+phase)
                        v=V(side*(x-.95*t*t)+dx,dy,z+dz+.56*t)
                        c=tint(pigment,lit)
                        if tier in (3,4) and u in (.12,.18):
                            c=mix(c, (.85,.786,.554),.65 if tier==3 else .28)
                        row.append((v,c,phase))
                    section.append(row)
                outcrop.grid(section)
            # Thin triangular spurs jut from the flank. Stagger each ridge crest
            # relative to the main peak, keeping the facing chasm open.
            for k in range(3):
                root=V(side*(x+1.24+k*.56),h*.21,z-1.44+k*1.46)
                height=h*(.68+.137*k)
                rows=[]
                for t,w,shade in ((-.33,.9,.58),(.17,1.,.77),(.59,.79,.91),(.82,.38,1.),(.86,.34,1.34),(1.,.034,1.3)):
                    row=[]
                    for i in range(7):
                        a=i*turn/7+.19*k
                        dx=1.73*w*cos(a)
                        dz=1.36*w*sin(a)
                        v=root+V(dx-side*t*2.21,t*height-.63*side*dx+.28*dz,dz+t*.79)
                        row.append((v,tint(BLUE,shade),phase))
                    rows.append(row)
                outcrop.grid(rows)
        for j in range(6):
            p=V(side*rand(2.48,3.11),0,.29+1.26*j+rand(-.63,.54))
            geode(p,rand(.56,1.77))
        for x,z,h in ((3.6,-4.4,1.76),(5.22,-1.5,1.43),(6.5,1.,2.71)):
            p=V(x*side,-.35,z)
            slab(p,(1.62,h,1.51),SLATE,.12*side,.22,.09,12,True)
            q=p+UP*.79*h
            if side>0:
                geode(q,rand(.71,1.39))
            else:
                fan(q,rand(.89,1.42),rand(-.7,.24),True)
            grass(q-X*.49*side,.83)


def medusa(p, size, roll, phase, fine):
    """Moon jelly. The luminous four-petalled gonads follow the bell surface.
    Ruffled oral arms drift downstream while the thin outer tentacles trail."""
    deep=(.043,.284,.51)
    edge=(.347,.856,.963)
    pearl=(.74,.992,1.)
    def world(q):
        return p+size*rotate(q,(-18+7*sin(phase),0,roll))
    def shell(a,t):
        r=cos(t*pi/2)*(1+.024*cos(14*a)*(1-t)**2+.13*sin(4*t))
        y=.74*sin(t*pi*.5)+.046*cos(14*a)*(1-t)**2
        return radial(a)*r+UP*y
    rows=[]
    n=56 if fine else 28
    for t in (-.11,-.04,0.,.046,.16,.32,.47,.63,.78,.906,.987):
        row=[]
        for i in range(n):
            a=turn*i/n
            q=shell(a,max(t,0.))
            if t<0:
                q=q*(1+t*1.7)+UP*abs(t)*.39
            c=mix(deep,edge,.19+.36*t+.135*cos(14*a))
            if -.05<t<.05:
                c=mix(edge,pearl,.21+.18*cos(a*14))
            row.append((world(q),c,1.))
        rows.append(row)
    glow.grid(rows)
    for j in range(4):
        a=j*pi/2+phase*.21
        origin=radial(a)*.241
        pts=[]
        for k in range(17):
            v=origin+.144*radial(k*turn/16)
            q=atan2(v.z,v.x)
            t=.77+.19*(.4-v.length)/.28
            # Solve for the radius so each luminous petal hugs its dome.
            for _ in range(3):
                t+=(shell(q,t).xz.length-v.length)*.6
            pts.append(world(shell(q,t)+UP*.018))
        glow.pipe(pts,[.023]*len(pts),pearl,pearl,5)
    for i in range(4):
        a=i*pi*.5+phase
        rowset=[]
        for j in range(16):
            t=j/15
            r=(1-.83*t)*(.171+.046*sin(t*17+a))
            mid=radial(a+t*1.23)*(.16+t*.15)+V(.35*t*t+.12*sin(6*t+a),.17-1.8*t,.15*sin(t*9+a))
            row=[]
            for k in range(5):
                u=k*.5-1
                pos=mid+radial(a+.64*sin(15*t))*r*u+UP*(sin(29*t+u*2)*r*.58*abs(u))
                row.append((world(pos),mix(edge,deep,.51*t+.17*abs(u)),1.))
            rowset.append(row)
        glow.grid(rowset,closed=False,cap=False)
    for i in range(14 if fine else 8):
        a=turn*i/(14 if fine else 8)
        length=rand(1.07,2.32)
        pts=[]
        for j in range(11):
            t=j*.1
            local=radial(a)*(.86-.24*t)+V(.4*t*t+.09*sin(9*t+a),.08-t*length,.064*sin(13*t+a))
            pts.append(world(local))
        glow.pipe(pts,[.0118*(1-.73*i*.1) for i in range(11)],edge,deep,4)


def basin():
    # The diagonal shoal leads towards the cache. Leave the centre near the bed open.
    for i,(x,y,z,s) in enumerate(((3.1,3.21,-3.82,.74),(2.3,4.31,-.1,.62),(.82,5.03,1.57,.58),
                                 (-1.46,5.93,3.4,.47),(-2.8,6.46,5.8,.44),(-4.52,7.24,8.2,.54),
                                 (-6.7,8.51,10.5,.42),(5.16,2.68,-.08,.43),(4.32,3.68,3.36,.37))):
        medusa(V(x,y,z),s,rand(9,27),rand(0,turn),i<3)
    for i in range(8):
        t=(i+1)/10
        p=V(4.54-11.7*t,2.81+5.93*t,-1.9+12.9*t)
        medusa(p+V(rand(-.74,.55),rand(-.63,.42),rand(1.,3.)),rand(.14,.29),rand(-9,21),rand(0,turn),False)
    for i in range(73):
        t=rand(0,1)
        p=V(4.25-10.48*t+rand(-.6,.7),1.96+5.81*t+rand(-.53,.37),-.7+13.3*t+rand(-1.1,1.3))
        glow.pebble(p,rand(.009,.032),(.19,.577,.83),5,.87)
    for side in (-1,1):
        for z in (-4.4,.27,3.11,8.1):
            h=rand(.48,1.41)
            p=V(rand(4.1,5.2)*side,-.24,z)
            slab(p,(2.08,h,1.91),tint(BLUE,1.14),.142*side,.21,.046,13,True)
            sponges(p+UP*h*.84,rand(.34,.58),True)

def worms(p,h):
    """Limestone chimneys of a tube-worm colony, each with a feathery red crown."""
    for i in range(6):
        a=i*2.4
        axis=radial(a)
        size=h*rand(.43,1.04)
        base=p+axis*h*rand(.04,.32)-UP*h*.19
        end=base+size*(UP+axis*rand(.18,.68))
        widths=[size*r for r in (.069,.055,.052,.058,.061,.048)]
        pts=[base.lerp(end,t)+axis*.062*size*sin(pi*t) for t in (0,.4,.72,.89,.96,1)]
        living.pipe(pts,widths,(.659,.479,.319),(.983,.934,.824),7)
        for j in range(6):
            feeler=radial(j*turn/6)
            plume=end+(.209*UP+.087*feeler+.049*axis)*size
            living.pipe([end-UP*.018*size,end.lerp(plume,.61)-feeler*.022*size,plume],
                        [size*.026,size*.017,size*.004],(.641,.066,.037),(.947,.334,.191),4)


def chimney(p, h, index):
    # The actual smoke source in Seafloor.Illumination sits on the top lip at 1.13 h.
    phase=index*2.83
    n=28
    def radius(t):
        return .061+.112*(1-min(1,t*.89))**1.52+.011*cos(t*17+.38)+.009*cos(t*29+.53)+.087*max(0.,1-3*t)**2
    def point(t,a):
        r=radius(t)*(1+.092*cos(5*a+phase+t*4)+.055*sin(11*a-t*6))
        drift=.06*sin(pi*min(1,t/1.13))
        return p+h*(radial(a)*r+radial(phase+t*4)*drift+UP*(t+.009*sin(a*5+phase)))
    sulfide=(.206,.17,.14)
    realgar=(.788,.267,.068)
    sulfur=(.981,.634,.084)
    def color(t,a):
        amt=.51+.27*sin(a*4+phase+t*2)+.09*cos(a*11-t*7)+.11*sin(t*18)+.27*t*t
        pigment=mix(sulfide,(.429,.339,.245),.72*t)
        if amt>.64:
            pigment=mix(pigment,realgar,min(1,4.75*(amt-.64)))
        if amt>.83:
            pigment=mix(pigment,sulfur,min(1,6*(amt-.83)))
        return pigment
    rows=[]
    for k in range(24):
        t=(k-1)*1.13/22
        row=[]
        for i in range(n):
            a=i*turn/n
            row.append((point(t,a),color(t,a),phase))
        rows.append(row)
    # Deep, open-looking bore, contoured rim and blackened interior.
    for y,r,col in ((1.136,.048,sulfur),(1.129,.034,realgar),(1.074,.028,(.19,.08,.03)),
                    (1.,.026,(.053,.031,.027))):
        rows.append([(p+h*(radial(k*turn/n)*r+UP*(y+.005*cos(k))),col,0.) for k in range(n)])
    outcrop.grid(rows)
    for j in range(4):
        angle=phase+j*1.62
        t0=rand(.17,.84)
        stones=[]
        for k in range(12):
            t=t0+(1.13-t0)*k/11
            a=angle+.145*sin(8*t+phase)+.057*sin(t*41)
            q=point(t,a)
            stones.append(q+radial(a)*.009*h)
            gravel.pebble(q,.017*h*rand(.43,1.63),tint(mix(realgar,sulfur,t*.86),rand(.7,1.11)),7,1.64,a)
        if j<2:
            heat.pipe(stones,[h*(.0014+.0019*k/11) for k in range(12)],(.51,.102,.028),(.971,.422,.043),5)
    for k in range(18):
        a=k*turn/18
        q=point(rand(1.09,1.13),a)
        gravel.pebble(q,.012*h*rand(.64,1.36),tint(sulfur,rand(.67,1.13)),7,1.11,a)
    for j in range(2):
        # Thin branching rivulets along the dark ground, outside the swim corridor.
        side=1 if p.x>0 else -1
        start=p+V(side*h*.14,.034,(j-.5)*.28*h)
        path=[]
        for k in range(9):
            q=start+V(side*h*.074*k,.015*sin(k*1.2),h*((j-.5)*.08*k+rand(-.054,.054)))
            path.append(q)
            if k%3==0:
                gravel.pebble(q,.106*h,tint(realgar,rand(.42,.84)),8,.18,rand(0,turn))
        heat.pipe(path,[h*(.008-.00088*k) for k in range(9)],(.934,.289,.039),(.452,.088,.016),5)
    for j in range(21):
        a=rand(0,turn)
        q=p+UP*(h*1.13+rand(0,1.28))+radial(a)*rand(.018,.22)
        bubbles.pebble(q,rand(.008,.032),mix(PEARL,sulfur,rand(.38,.91)),5,1.12,a,rand(0,1))


def vents():
    for j in range(9):
        sign=1 if j%2==0 else -1
        p=V(sign*(3.81+1.27*sin(j*3.78)),0,j*1.42-2.6)
        h=3.81+2.63*cos(j*2.57+.97)
        chimney(p,h,j)
        for k in range(3):
            a=rand(0,turn)
            radius=rand(.25,.62)
            q=p+radial(a)*(.24*h)
            slab(q,(radius*1.38,radius*.61,radius),OBSIDIAN,.1*sign,a,.12,9)
            if k==1:
                worms(q+UP*.46*radius,rand(.41,.73))
    for side in (-1,1):
        for z in (-5.3,-3.2,1.5,6.3):
            p=V(side*rand(3.14,4.3),-.15,z)
            slab(p,(1.27,.74,1.18),tint(OBSIDIAN,1.24),.11*side,.37,.06,11,True)
            worms(p+UP*.61,rand(.6,.98))


def limpet(p,size,a):
    """Fluted calcareous shells among the loose chips beside the swim lane."""
    rows=[]
    tone=R.choice([PEARL,(.863,.749,.591),(.691,.526,.373)])
    for t,w in ((-.24,.86),(.08,1.),(.23,.83),(.43,.47),(.52,.18)):
        row=[]
        for k in range(24):
            phi=turn*k/24
            ridge=k%2
            ray=radial(phi+a)
            ray.z*=.83
            q=p+size*(ray*w*(.84+.15*ridge)+UP*(t+.037*ridge)+radial(a)*t*.35)
            row.append((q,tint(tone,.75+.27*ridge),0))
        rows.append(row)
    living.grid(rows)


def drifts(site):
    """Broken fans of scree alternate with pockets of sand along each shoulder."""
    base=OBSIDIAN if site==6 else BLUE if site in (4,5) else SLATE
    for s in (-1,1):
        for j in range(6):
            z=-6.51+2.78*j+rand(-.88,.82)
            root=V(s*rand(2.62,3.53),-.036,z)
            if site==2 and s>0 and z>0:
                root.x+=3.26
            r=rand(.33,.85)
            slab(root,(r*1.36,r*.69,r*1.07),tint(base,rand(.84,1.29)),.11*s,rand(-.61,.73),.08,9)
            for k in range(9):
                size=rand(.048,.188)
                q=root+V(-s*rand(.44,1.17),.046,rand(-.61,.63))
                gravel.pebble(q,size,tint(base,rand(.69,1.21)),6,rand(.44,.89),rand(0,turn))
            crown=root+UP*r*.54
            if site in (1,2,4) and j in (0,1,3,5):
                grass(crown,rand(.37,.79))
            if site in (1,6) and j%2==0:
                limpet(root+V(-s*(r+.37),.05,-.43),rand(.091,.231),rand(0,turn))
            if site==5 and j%3==0:
                sponges(crown,.31,True)
            if site==6:
                path=[]
                for m in range(8):
                    q=root+V(-s*(.68*r+rand(.16,.47)),.062,-.61+m*.16)
                    path.append(q)
                    gravel.pebble(q,.16,tint((.851,.306,.046),rand(.47,.93)),6,.24)
                heat.pipe(path,[.016,.011,.014,.022,.011,.014,.024,.005],(.886,.338,.084),(.67,.178,.029),5)
    if site==1:
        for side in (-1,1):
            p=V(side*2.91,-.12,rand(-5.09,-3.74))
            slab(p,(1.09,.57,.93),SLATE,.11*side,rand(-.18,.22))
            fan(p+UP*.39,1.12,-.26*side,False)
            sponges(p+V(-.57*side,.34,-.44),.38,False)
    elif site==2:
        for side in (-1,1):
            p=V(side*3.11,-.14,rand(-5.4,-3.77))
            slab(p,(1.17,.94,.88),SLATE,.22*side,.1)
            sea_palm(p+UP*.83,rand(9.2,11.7),True)
    elif site==4:
        for side in (-1,1):
            for j in range(4):
                z=-2.6+2.63*j
                root=V(side*(3.9+.23*j),.17+j*.94,z)
                slab(root,(1.6,.63,1.78),tint(SLATE,.94),.32*side,.12,.08,10,True)
                if j in (1,3):
                    geode(root+V(-.61*side,.27,-.39),rand(.57,1.14))
                else:
                    grass(root+UP*.52,rand(.71,1.54))


def build(id):
    """Called once per cleared Blender scene. All random streams are repeatable."""
    global outcrop, gravel, living, leaves, quartz, glow, heat, bubbles
    if id not in (1,2,4,5,6):
        raise ValueError('No garden at landing %s' % id)
    R.seed(12319+id*513)
    outcrop=Skin('Split shelves and folded strata',1,False)
    gravel=Skin('Shingle and encrustations',1)
    living=Skin('Reef communities',4)
    leaves=Skin('Current swept blades',3)
    quartz=Skin('Prismatic twin veins',9,False)
    glow=Skin('Moon jelly procession',6)
    heat=Skin('Hot sulfide seams',5)
    bubbles=Skin('Mineral bubbles',7)
    banks(id)
    if id in (1,2):
        garden(id==2)
    elif id==4:
        summits()
    elif id==5:
        basin()
    elif id==6:
        vents()
    drifts(id)
    for group in (outcrop,gravel,living,leaves,quartz,glow,heat,bubbles):
        group.finish()
