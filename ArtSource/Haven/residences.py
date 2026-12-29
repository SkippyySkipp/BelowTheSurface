"""Harbor upgrades. Dimensions in metres, measured inland from the original pier.
Run harbor.py -- --housing [2|3|4]. The FBX and the host's collision, light,
room and exhibit anchors come from the same layout.
"""
from veranda import *
from roof import rose
from finery import visor, pot, louvers, canted, cascade_bank, branches, aquarium_fan
from lodge import wheel, tackle
from salon import cloth
import salon, json, os

# Shared decorative vocabulary. The portico, roof and room plans differ by tier.
LR=(-1,1)
def P(x,y,z=0):return V((x,y,z))
def plank(x,y,z,w,d,h,c=0,outer=False):
    if d>w:beam((x,y-d/2,z),(x,y+d/2,z),w,h,c,outer)
    else:box((x,y,z),(w,d,h),c,outer)
def pad(x,y,z,w,d,h,c=16):
    cloth(c,lambda:plank(x,y,z,w,d,h,14))
def arr(p):return [round(i,4) for i in (p.x,p.z,p.y)]
def block(x,y,z,w,d,h,slope=0):
    plan['blocks'].append(dict(at=arr(P(x,y,z)),size=arr(P(w,d,h)),pitch=round(slope,4)))
def mark(name,x,y,z):
    plan['rooms'].append(dict(name=name,at=arr(P(x,y,z))))
def unit(a):return X*cos(a)+Y*sin(a)
def lines(start,end,n):return [start+(end-start)*i/n for i in range(n+1)]

def column(p,h,r,grand=False):
    # Turned foot, tapered octagonal shaft, bronze collars, carved capital.
    rows=[(0,1.36),(.16,1.36),(.42,1.13),(.68,1.04),(h-.49,.89),(h-.29,1.21),(h,1.37)]
    tube([p+Z*t for t,w in rows],[r*w for t,w in rows],0,10,True)
    for t,w,k in [(.12,1.4,.083),(.58,1.18,.107),(h-.51,1.04,.092),(h-.25,1.32,.12)]:
        post(p+Z*t,r*w,k,7,False,10)
    if grand:
        for j in range(8):
            d=direction(j,8)
            tube([p+Z*.69+d*r,p+Z*(h-.5)+d*r*.87],r*.123,1,6)
    block(p.x,p.y,p.z+h/2,r*2.12,r*2.12,h)

def arch(p,u,r,h,w=.16,c=0,outer=False):
    q=[p+u*r*cos(a)+Z*h*sin(a) for a in lines(0,pi,22)]
    spar(q,w*1.34,w,c,outer,u.cross(Z))
    if w>.105:
        spar([v+u.cross(Z)*w*.65 for v in q],.046,.048,7,False,u.cross(Z))
        tube([p+Z*(h-.14),p+Z*(h+.16)],[w*.62,w*1.11],7,6)

def medallion(p,r):
    starts=[(m,len(m.v)) for m in (kit.body,kit.detail)]
    rose()
    for m,idx in starts:
        for v in m.v[idx:]:v.xyz=p+(v-P(0,-7.372,4.03))*r

def flag(p,size):
    post(p,.044,1.99*size,11,False)
    orb(p+Z*2*size,.085,7,7)
    sweep([[p+size*P(.032+t*1.7,.18*sin(t*8+v),1.86-v*.57-.21*sin(pi*t)+.08*cos(7*t))+Y*dy
        for v,dy in [(0,0),(.5-t**6*.31,.004),(1,0),(.5-t**6*.31,-.025)]] for t in lines(0,1,13)],14,False,True)

def banner(p,w,h):
    tube([p-X*w*.68,p+X*w*.68],.065,7,10)
    for s in LR:orb(p+X*s*w*.69,.094,7,8)
    def edge(t,v):return p+X*w*t+Y*(.031*cos(t*15)-.068*sin(v*pi))-Z*(.03+h*v*(.79+.21*(1-abs(t)*2)))
    sweep([[edge(t,v)+Y*b for v,b in [(0,0),(1,0),(1,.024),(0,.024)]] for t in lines(-.5,.5,14)],14,False)
    for s in LR:
        tube([edge(.5*s,t) for t in lines(0,1,10)],.033,7,6)
        tube([edge(t*s,1) for t in lines(0,.5,7)],.037,7,6)
    q=p-Z*h*.445-Y*.133
    hoop(q,X*w*.257,Z*w*.257,.021,7,28)
    for j in range(8):
        u=(X*cos(j*pi/4)+Z*sin(j*pi/4))*w
        tube([q,q+u*.11,q+u*(.43 if j%4==2 else .34 if j%2==0 else .23)],[.036,.057,.006],7,4)
    orb(q,.077,7,7)

def awn(a,b,f,dye=10,sag=.61):
    def sail(t,v):
        return a.lerp(b,t)-Y*f*v+Z*(v*.08-sag*(sin(pi*t)*(.37+.63*v)+.42*sin(pi*v)))+Z*.043*sin(19*t+v)
    for row in range(5):
        i,j=row/5,(row+1)/5
        sweep([[sail(t,v)+Z*h for v,h in [(i,0),(j,0),(j,-.028),(i,-.028)]]
            for t in lines(0,1,20)],dye,True)
    for v in (0,1):
        tube([sail(t,v) for t in lines(0,1,24)],.043,7 if dye==14 else 12,7)
    for t in (0,1):
        tube([sail(t,v) for v in lines(0,1,9)],.04,12,6)
    for t in lines(.12,.88,6):
        p=sail(t,1)
        tube([p,p-Z*.126],[.014,.04],7,6)

def roof(x,y0,y1,r,eave,lift,style=0):
    # Staggered overlapping courses fitted to a bell, a flared ogee or a swept gable.
    def crown(t):
        t=min(1,abs(t))
        if style==0:return (1-t*t)**3
        if style==1:return (1-t)**2.24+.13*t**9
        return .66*(1-t)**2.3+.34*(1-t)+.135*t**10
    def at(s,t,y):
        over=max(0,1-min(y-y0,y1-y)/2.76)**2
        # Raise the inner canopy behind the front rake, exposing blue slate at pier level.
        terrace=min(1,max(0,(y-y0)/4.3))*min(1,max(0,(y1-y)/3.6))
        # The back of the gallery is taller than the open entrance. Lift only the
        # last roof courses so the slates clear the aquarium cornice and fanlights.
        inland=max(0,min(1,(y-y1+5.75)/5.03))
        gallery=({2:.46,3:1.54,4:.86}[level]*inland**2*(3-2*inland)) if x==0 else 0
        return P(x+s*r*t,y,eave+gallery+lift*crown(t)+over*(.19+.21*t**3)+terrace*(1.12+.41*(1-t)))
    for sign in LR:
        count=math.ceil(r/.42)
        for j in range(count):
            u=j/count;v=(j+1)/count
            a=at(sign,u,y0);b=at(sign,v,y0)
            path=[at(sign,(u+v)*.5,y) for y in lines(y0,y1,math.ceil(y1-y0))]
            normal=(b-a).cross(Y*sign).normalized()
            spar([q-Z*.143 for q in path],(b-a).length+.065,.225,0,True,normal)
            seams=[y0-.04]+[y0+.51*(j%2)+.93+k*1.18 for k in range(int((y1-y0)/1.18)) if y0+.51*(j%2)+.93+k*1.18<y1-.25]+[y1+.04]
            for lo,hi in zip(seams,seams[1:]):
                def point(t,y):return at(sign,t,y)+normal*(.009+.037*((t-u)*count))
                sweep([[point(t,y)+normal*h for y,h in [(lo,.034),(hi-.01,.034),(hi-.01,-.046),(lo,-.046)]]
                    for t in [u-.013,v+.012]],13,True)
        for end,y in enumerate((y0,y1)):
            face=1 if end else -1
            edge=[at(sign,t,y) for t in lines(0,1,24)]
            spar(edge,.29,.31,1,True,Y)
            spar([q+Y*face*.143+Z*.052 for q in edge],.088,.081,7,False,Y)
            for t in (.54,.98):
                p=at(sign,t,y)+Y*face*.173
                tube([p,p+Y*face*.103],[.196,.153],7,4)
            # Stave infill up to the underside of the rake.
            for j in range(count):
                t=(j+.5)/count
                top=max(at(sign,j/count,y).z,at(sign,(j+1)/count,y).z)-.055
                beam((x+sign*r*t,y-.1*face,eave-.23),(x+sign*r*t,y-.1*face,top),r/count+.065,.186,0,True,up=Y)
        spar([at(sign,1,y)-Z*.14 for y in lines(y0,y1,24)],.28,.26,0,True)
    ridge=[at(1,0,y)+Z*.165 for y in lines(y0,y1,32)]
    spar(ridge,.281,.197,0,True)
    for y in lines(y0,y1,math.ceil((y1-y0)/2.2)):
        plank(x,y,at(1,0,y).z+.173,.338,.117,.251,7)
    tube([ridge[0]-Z*.341,ridge[0]+Z*.115,ridge[0]+Z*.527],[.194,.161,.018],7,6)
    return at

def lantern_tower(p,r,h):
    n=12
    tube([p,p+Z*h],[r*.95,r],0,n,True)
    for ht,rad,c in [(0,1.08,7),(.18,1.08,0),(h-.31,1.09,1),(h-.113,1.15,7)]:
        post(p+Z*ht,r*rad,.13,c,True,n)
    for j in range(n):
        d=direction(j,n)
        post(p+d*r,.092,h,1,True,8)
        post(p+d*r+Z*(h-.4),.137,.11,7,False,8)
        if j%2==0:
            d=direction(2*j+1,n*2);u=Z.cross(d)
            q=p+d*r*.974+Z*.44
            width=r*.157
            for j in range(-2,3):
                a=q+u*j*width*.4
                post(a,.045,h-.99+.14*cos(j*.76),15,False,5)
            arch(q+Z*(h-1.05),u,width+.047,.207,.069,7)
            for s in LR: post(q+u*s*(width+.047),.045,h-1.05,11,False,6)
    path=[(1.22,0),(1.07,.17),(.72,.46),(.42,.83),(.21,1.19),(.104,1.54)]
    apex=p+Z*h
    tube([apex+Z*z*r*.92 for w,z in path],[r*w for w,z in path],13,n,True)
    for j in range(n):
        d=direction(j,n)
        tube([apex+Z*z*r*.92+d*r*w for w,z in path],.043,7,6)
    for w,z in [(1.22,0),(.24,1.19),(.13,1.51)]:
        post(apex+Z*z*r*.92,r*w,.095,7,False,n)
    orb(apex+Z*r*1.47,r*.096,7,9)
    tube([apex+Z*r*1.45,apex+Z*r*1.86],[.099,.007],7,7)

def flooring(x,y,z,w,d,outer=False):
    plank(x,y,z-.209,w,d,.318,3,outer)
    block(x,y,z-.18,w,d,.36)
    n=math.ceil(d/.37)
    for i in range(n):
        yy=y-d/2+(i+.5)*d/n
        cuts=[-w/2]+[j*5.67+R(-1.1,1.1) for j in range(-6,7) if abs(j*5.67)<w/2-1.42]+[w/2] if w>6 else [-w/2,w/2]
        for a,b in zip(cuts,cuts[1:]):
            plank(x+(a+b)/2,yy,z-.044,b-a-.009,d/n-.006,.088,0 if i%5==3 else 1,outer)

def stairs(x,y0,z0,y1,z1,width,n):
    dy=(y1-y0)/n;dz=(z1-z0)/n
    for j in range(n):
        mid=y0+dy*(j+.5)
        plank(x,mid,z0+(j+1)*dz-.152,width,dy+.022,.304,0,True)
        plank(x,mid-dy*.47,z0+(j+1)*dz-.031,width+.045,.054,.046,7)
    # A shallow ramp prevents the controller from snagging on every nosing.
    a=math.atan2(z1-z0,y1-y0)
    block(x,(y0+y1)/2+.088*math.sin(a),(z0+z1)/2-.088*math.cos(a)+dz*.44,
        width,math.hypot(z1-z0,y1-y0)+.12,.176,-math.degrees(a))
    for s in LR:
        p=P(x+s*width*.5,y0,z0);q=P(p.x,y1,z1)
        beam(p-Z*.06,q-Z*.06,.22,.42,1,True)
        beam(p+Z*.894,q+Z*.894,.132,.118,1)
        beam(p+Z*.948,q+Z*.948,.088,.04,7,False)
        for j,t in enumerate(lines(0,1,n)):
            o=p.lerp(q,t)
            post(o-Z*.076,.108 if not j%n else .044,1.006,0,True,8)
            if j in (0,n):
                post(o+Z*.83,.157,.12,7,False)
                lantern(o+Z*1.208,.94)
        block(p.x,(y0+y1)/2,(z1+z0)/2+.45,.15,math.hypot(z1-z0,y1-y0),1,-math.degrees(a))

def rail(p,q,n,rope=False):
    if not rope:
        beam(p+Z*.884,q+Z*.884,.149,.111,1)
        beam(p+Z*.943,q+Z*.943,.088,.036,7,False)
        beam(p+Z*.176,q+Z*.176,.109,.094,0)
    for j,t in enumerate(lines(0,1,n)):
        o=p.lerp(q,t)
        post(o,.104 if rope or j%4==0 else .047,.932,0,True,8)
        if rope or j%4==0:
            post(o+Z*.794,.137,.1,7,False,8)
            orb(o+Z*.964,.093,7,6)
        if rope and j:hawser(p.lerp(q,(j-1)/n)+Z*.74,o+Z*.74,.188)
    m=(p+q)*.5
    block(m.x,m.y,m.z+.44,abs(p.x-q.x)+.128,abs(p.y-q.y)+.128,.89)

def approach():
    flooring(0,-14.79,.106,3.7,7.18,True)
    flooring(0,-10.98,.106,6.28,.62,True)
    stairs(0,-10.73,.106,-8.03,floor,4.77 if level<4 else 5.74,steps)
    for s in LR:
        for j,y in enumerate([-18.13,-15.112,-12.064,-10.92]):
            p=P(s*1.69 if j<3 else s*2.98,y,.106)
            bollard(p,.664 if j<2 else .836,True)
            if j in (1,3):hawser(last,p+Z*.52,.19)  # Middle bay opens onto a neighbor’s bridge.
            last=p+Z*.52
        for z in [-.22,-1.38]:
            beam((s*1.52,-18.23,z),(s*1.52,-11,z),.251,.253,0,True)
    flooring(0,(-8.04-4.74)/2,floor,(width-1.2)*2,3.3,True)
    for s in LR:
        rail(P(s*3.18,-7.951,floor),P(s*(width-1.39),-7.951,floor),5,True)
        rail(P(s*(width-1.39),-7.951,floor),P(s*(width-1.39),-4.75,floor),2,True)
        for i in range(6):
            x=s*(3.44+i*(width-5.04)/5)
            post(P(x,-7.74,-3.76),.23,3.76+floor,0,True)
            post(P(x,-7.74,floor-.47),.258,.13,7,False)
        for i in range(3):
            coopers(P(s*(half+1.31+i*.84),-6.3-.26*(i%2),floor),.384,.75+.17*(i%2))
        palm_tree(P(s*(width-1.5),-8.63,floor-.343),7.8 if level<4 else 11.7,-s*1.13)
        for i in range(15):
            x=s*(3.28+(width-2.3)*i/14)
            spills=[width*.618]+([width*.383] if level==4 else [])
            spring=level>2 and min(abs(abs(x)-u) for u in spills)<1.28
            high=R(-.28,.22)+floor
            rock(P(x,-7.77 if spring else R(-8.71,-7.97),-2.84),.87 if spring else R(1.11,1.87),2.78+high,4 if i%3 else 5,True)
            if spring:continue
            for j in range(2):
                v=P(x+R(-.54,.54),-9.02-.51*j,-2.41)
                v.y-=R(0,.95)
                rock(v,R(.77,1.44),R(1.25,2.02)+.491*floor,4 if (i+j)%3 else 5,True)
                if j==1 and i%3==1 and abs(x)>5:
                    rock(v-Y*1.27,.91,1.43,5,True)
                    fern(v+Z*(1.36+.41*floor),.739)
            fern(P(x,-8.28,high-.174),R(.71,1.22))
            if not i%3:branches(P(x,-8.7,high-.21),.586)
        if level>2:
            for j in range(2 if level==4 else 1):
                high=1.89 if level==4 and s>0 and not j else 0
                cascade_bank(s,s*width*(.383 if j else .618),-8.44,floor+high-.048,1.48 if j else 2.22,high)
        for j in range(12):
            y=-5.3+j*(back+5.27)/11
            rock(P(s*(width+.79),y,-3.1),R(1.28,1.91),2.83+floor,5 if j%2 else 4,True)
            if j%3==2:fern(P(s*(width+1.39),y,floor-.28),.98)
        for i in range(8):
            rock(P(s*(i+.5)*width/8,back+.96,-3.24),width*.127,2.79+floor,4,True)
    plank(0,(back-5.56)/2,floor*.5-1.74,width*2,back+5.56,floor+2.84,3,True)

def chandelier(x,y,z,r,drop):
    p=P(x,y,z)
    for rr,c in [(r,0),(r+.04,7),(r-.1,7)]:hoop(p,X*rr,Y*rr,.041,c,32)
    for k in range(6):
        d=direction(k,6)
        tube([p,p+d*r],.043,7,6)
        lantern(p+d*r-Z*.209,min(.93,r*1.06))
        if k%2==0:tube([p+d*r,p+Z*.779],.022,11,5)
    lantern(p-Z*.33,1.16)
    post(p+Z*.71,.039,drop,11,False,6)

def joinery(rake,r,eave):
    # The cross beams are hung from the clerestory, never from the ships'
    # trophies. Stop before the panorama glass. A continuous ridge carries
    # the two lantern chains between frames.
    last=back-[0,0,3.94,5.19,6.77][level]-4.12
    crown=lambda y:rake(1,0,y)-Z*.37
    spar([crown(y) for y in lines(-7.48,back+.31,36)],.29,.36,1,True)
    belt=floor+upper+3.81
    tie=eave+(.9 if upper else .56)
    for y in lines(-3.15,last,level):
        apex=crown(y)
        plank(0,y,tie,2*half+.18,.304,.305,0,True)
        # Raised centre boss, paired shoulders and pegged joinery.
        beam(P(0,y,tie-.08),apex,.249,.272,1,True,up=Y)
        for s in LR:
            x=s*half
            top=rake(s,half/r,y)-Z*.215
            low=min(tie-.112,belt-.06)
            beam(P(x,y,low),top,.301,.329,0,True,up=Y)
            plank(x,y,belt+.052,.374,.431,.185,1)
            plank(x,y,belt-.036,.391,.44,.062,7)
            # Rib hugs each curved roof profile, including the raised rear.
            path=[rake(s,t*half/r,y)-Z*.325 for t in lines(0,1,18)]
            spar(path,.269,.241,1,True,Y)
            # The knees bear directly on the lower beam and the hanging stile.
            knee=P(x,y,min(tie+.871,top.z-.025))
            spar([knee+X*(-s*1.14*t*t)+Z*((tie-knee.z)*(1-(1-t)**2))
                for t in lines(0,1,8)],.173,.174,1,True,Y)
            beam(P(s*half*.48,y,tie),P(0,y,apex.z-1.24),.179,.173,0,True)
            for offset in (.079,.49):
                x=s*half*(1-offset)
                plank(x,y,tie,.148,.325,.337,11)
                for side in LR:
                    head=P(x,y+side*.151,tie)
                    tube([head,head+Y*side*.038],[.055,.038],7,8)
        for z,rad,depth,c in [(-.214,.224,.18,1),(-.234,.229,.037,7),(.204,.212,.067,7)]:
            post(P(0,y,tie+z),rad,depth,c,False,8)
    return crown

def pendant(p,size):
    # The underside of a gallery board is 368 mm below its walking surface.
    # The original rod projected another 407 mm *above* that surface.
    end=floor+(upper-.348 if upper else 3.861)
    if abs(p.x)<half-.15 and (not upper or p.y<8.04):
        # These lamps sit beside an open stairwell / passage. Carry them on
        # short wall arms instead of sending a hanger up through empty space.
        edge=P(math.copysign(half+.102,p.x),p.y,end)
        seat=P(p.x,p.y,end-.04)
        beam(edge,seat,.142,.145,1,True)
        tube([edge,seat-Z*.27,seat],.03,7,8)
        end=seat.z
    foot=p.z+.277*size
    assert foot<end and (not upper or end<floor+upper-.30)
    post(P(p.x,p.y,foot),.027,end-foot,11,False,8)
    mount=P(p.x,p.y,end)
    tube([mount-Z*.122,mount-Z*.059,mount-Z*.045,mount],[.042,.078,.128,.128],7,10)
    post(p+Z*(.299*size),.046,.051,7,False,8)
    lantern(p,size)

def entrance():
    estate=level==4
    xarc=3.26 if estate else 2.82
    spring=floor+(4.4 if estate else 2.57)
    rise=2.48 if estate else 2.06
    eave=spring+rise+.32
    r=half+.3
    front=-7.56
    # Deep rebated archivolts and an open arch on axis.
    for y in (front,-5.06):
        for s in LR:
            column(P(s*xarc,y,floor),spring-floor,.296,True)
            column(P(s*(r-.524),y,floor),eave-floor-.1,.269,True)
            beam((s*xarc,y,spring-.175),(s*xarc,y,eave),.39,.39,0,True)
            beam((s*xarc,y,spring-.74),(s*(r-.57),y,eave-.21),.247,.293,0,True)
            arch(P(s*(xarc+r-.52)*.5,y,spring),X,(r-.52-xarc)/2,.76,.182,1,True)
        for k in range(3):
            arch(P(0,y+.112*k,spring),X,xarc-.177+k*.149,rise+k*.157,.238,0 if k!=1 else 1,True)
        plank(0,y,eave-.021,r*2,.35,.316,0,True)
    for s in LR:
        bracket(P(s*xarc,front-.14,spring-.493),1.54)
        banner(P((xarc+r-.49)*.5*s,front-.36,eave-.39),1.33 if not estate else 1.49,2.84 if not estate else 3.92)
        fern(P((xarc+r-.41)*.5*s,front-.27,floor+.039),1.04)
        if level>2:garland(P((r-.52)*s,front-.31,eave+.18),2.57)
    rake=roof(0,front-.144,back+.62,r,eave,3.13 if not estate else 4.22,level-2)
    medallion(P(0,front-.34,eave+.654),1.382 if not estate else 1.94)
    crown=joinery(rake,r,eave)
    chandelier(0,-6.202,spring+.399,.624,crown(-6.202).z-spring-1.109)
    for s in LR:
        # Carry the side of the lifted roof down to the portico lintel.
        # A flat board here left a triangular strip of sky at the shoulders.
        lip=lines(front,-4.71,12)
        wallTop=[rake(s,half/r,y).z-.145 for y in lip]
        sweep([[P(x,y,z) for x,z in [(s*half-.092,eave-.083),(s*half-.092,top),
            (s*half+.092,top),(s*half+.092,eave-.083)]] for y,top in zip(lip,wallTop)],0,True)
        beam((s*half,front,eave-.061),(s*half,-4.71,eave-.061),.259,.174,1,True)
        # Tuck the blue side slates behind the clerestory on single-storey homes.
        cx=s*((half+width)*.5+(0 if estate else .29))
        rad=(width-half)*.5+(.44 if estate else .15)
        base=floor+3.89+upper
        # A continuous lower hip, cut by the estate's projecting balcony gables.
        if not estate:
            roof(cx,-5.54,back+.46,rad,base,1.72 if level==2 else 2.1,1)
        else:
            roof(cx,-6.23,back+.54,rad,base,2.53,2)
            roof(cx+s*1.42,-7.37,-.62,4.39,base+.44,2.84,2)
            for x in (cx+s*1.42-2.31,cx+s*1.42+2.31):
                column(P(x,-6.96,floor),upper,.201)
                column(P(x,-6.96,floor+upper),3.99,.182)
                bracket(P(x,-7.13,base-1.214),1.15)
            arch(P(cx+s*1.42,-7.18,base-1.27),X,2.31,1.47,.217,0,True)
        visor(s,r-.31,width-.8,base+.032,2.23 if not estate else 2.09)
        for bayX in (half+2.13,width-3.77):
            bracket(P(s*bayX,-4.93,floor+2.11),1.18)
            if estate:bracket(P(s*bayX,-4.93,floor+upper+2.33),1.04)
        for i in range(4):
            x=s*(half+.57+(width-half-2.1)*i/3)
            column(P(x,-7.421,floor),3.93 if not estate else upper,.181)
            # Keep the coloured light in discrete arched windows between timber piers.
            for az in ([0,upper] if estate else [0]):
                post(P(x,-4.93,floor+az),.151,3.89,0,True,8)
                post(P(x,-4.93,floor+az+.71),.175,.089,7,False,8)
            if not estate:
                beam((x,-7.46,floor+3.88),(x,-4.74,floor+4.12),.206,.195,0,True)
            if i in (0,3):bracket(P(x,-7.52,floor+2.51),1.24)
        awn(P(s*(r-.33),-5.18,floor+(3.65 if estate else 3.89)),P(s*(width-1.49),-5.18,floor+3.74),2.71,14 if estate else 10,1.51 if estate else 1.04)
        if estate:
            # Pick up the high edge of each pennant from the raised ridge. The
            # old flat edge ran through both the slate and the interior lining.
            peak=rake(1,0,-4.1).z+.75
            if s<0:
                for y in (-4.1,-5.67):
                    foot=rake(1,0,y).z+.081
                    post(P(0,y,foot),.092,peak-foot+.167,0,True)
                    orb(P(0,y,peak+.159),.123,7,9)
                beam((0,-5.67,peak),(0,-4.1,peak),.163,.176,1,True)
            awn(P(.043*s,-4.1,peak),P(s*(half+3),-4.1,eave+4.22),1.57,14,1.09)
            beam((s*(half+3),-5.68,eave+4.265),(s*(half+3),-4.1,eave+4.265),.097,.097,1)
            flag(P(s*(half+3),-5.63,eave+4.2),1.41)
            post(P(s*(half+3),-5.63,base-.13),.088,eave+4.42-base,0)
        if level==2:
            if s<0:netting(P(-r-.2,-7.39,floor+3),P(-r-3.64,-7.39,floor+3.17))
            flag(P(s*(r-.74),-1.57,base+1.23),1.12)
    if level==2:
        lantern_tower(P(width-4.96,-1.29,floor+6.12),1.71,2.39)
    elif level==3:
        # Fit the cupola to the actual raised ridge. The old fixed height
        # left its gold base exposed inside the hall. Follow the curved slate
        # with a ring of timber staves carrying a level brass sill.
        seat=rake(1,0,3.44).z+.143
        skirt=[]
        for j in range(12):
            d=direction(j,12)*1.923
            atY=d.y+3.44
            root=rake(1,abs(d.x)/r,atY).z-.062
            skirt.append((P(d.x,atY,root),P(d.x,atY,seat+.05)))
        for a,b in zip(skirt,skirt[1:]+skirt[:1]):
            # Closed stave section with a narrow interior return.
            def section(pair):
                lo,hi=pair
                offset=P(-lo.x,3.44-lo.y)*.047
                return [lo,hi,hi+offset,lo+offset]
            sweep([section(a),section(b)],0,True)
        lantern_tower(P(0,3.44,seat),2.02,1.81)
        for x in (-width+4,half+3):
            plank(x,3,base+2.5,.84,.78,4.28,0,True)
            for z in (4.195,4.62):plank(x,3,base+z,1.03,.99,.17,1,True)
    else:
        for s in LR:
            lantern_tower(P(s*(half+3.57),-1.23,base+2.61),2.12,2.96)
            garland(P(s*(half+3.61),-7.41,floor+upper+.26),1.93)
    return crown

def panel(a,b,h,windows=False):
    d=(b-a).normalized();mid=(a+b)*.5;length=(b-a).length
    if length<.04:return
    block(mid.x,mid.y,mid.z+h*.5,abs(b.x-a.x)+.129,abs(b.y-a.y)+.129,h)
    def run(z,height,c,w=.154):
        beam(a+Z*z,b+Z*z,w,height,c,True)
    if windows and length>=1.84:
        cloth(22,lambda:beam(a+Z*1.888,b+Z*1.888,.019,2.35,2,False))
        n=max(1,round(length/2.65))
        for j in range(n):
            p=a.lerp(b,(j+.5)/n)
            r=(length/n-.34)/2
            for s in LR:
                post(p+d*s*r,.098,3.13,0,True)
                post(p+d*s*r+Z*2.268,.126,.096,7,False)
                tube([p+d*s*r+Z*2.36,p+Z*3.02],.032,0,6)
            arch(p+Z*2.26,d,r,.797,.116,1,True)
            post(p+Z*.706,.038,2.32,0,True,6)
        run(.35,.7,0);run(.697,.092,1,.242)
        run(2.262,.064,0)
        run(3.05+(h-3.05)*.5,h-3.05,3)
    else:
        for i in range(5):run(h*(i+.5)/5,h/5,0 if i%3 else 3)
    for z,c,t in [(.085,1,.13),(.184,7,.034),(h-.169,1,.153)]:
        run(z,t,c,.202)

def wall(x,y,x2,y2,z,doors=(),h=3.84,window=False):
    a=P(x,y,z);b=P(x2,y2,z);d=(b-a).normalized()
    last=a
    for value in doors:
        p=P(value,y,z) if y2==y else P(x,value,z)
        panel(last,p-d*.889,h,window)
        last=p+d*.889
        for s in LR:post(p+d*s*.914,.098,2.67,1,True,8)
        beam(p-d*.94+Z*((h+2.62)/2),p+d*.94+Z*((h+2.62)/2),.153,h-2.62,0,True)
        arch(p+Z*2.162,d,.864,.484,.142,1,True)
    panel(last,b,h,window)

def table(x,y,z,w=2,d=.88):
    plank(x,y,z+.79,w,d,.113,1)
    plank(x,y,z+.718,w-.06,d-.055,.043,7)
    for s in LR:
        for t in LR:
            p=P(x+s*(w*.5-.143),y+t*(d*.5-.114),z)
            tube([p+Z*i for i in (0,.13,.59,.74)],[.091,.058,.068,.119],0,7)
    block(x,y,z+.399,w,d,.8)
def sofa(x,y,z,w,sign,c=16):
    plank(x,y,z+.211,w,.862,.342,0)
    plank(x,y,z+.321,w+.02,.877,.046,7)
    n=max(1,round(w/.74))
    for j in range(n):
        a=x-w*.5+(j+.5)*w/n
        pad(a,y,z+.477,w/n-.027,.81,.17,c)
        pad(a,y+.388*sign,z+.771,w/n-.036,.209,.684,c)
        orb(P(a,y+.271*sign,z+.8),.029,7,6)
    for s in LR:pad(x+(w/2-.064)*s,y,z+.626,.16,.88,.19,17)
    block(x,y,z+.485,w,.94,.97)
def shelf(x,y,z,w):
    plank(x,y,z+1.29,w,.35,2.58,3)
    for s in LR:plank(x+s*w*.486,y-.15,z+1.32,.117,.49,2.63,0)
    for i in range(5):
        height=z+.24+i*.51
        plank(x,y-.161,height,w,.527,.085,1)
        for j in range(9):
            a=x+(j-4)*w*.094
            h=R(.23,.426)
            plank(a,y-.281,height+.04+h*.5,w*.088,.204,h,random.choice([2,9,0,1,3]))
            plank(a,y-.392,height+.11,w*.089,.021,.019,7)
    block(x,y-.18,z+1.31,w,.57,2.62)

def study(x,y,z,side,span,captain):
    mark('Office' if captain else 'Study',x,y-.78,z)
    shelf(x-side*.59,y+span/2-.38,z,2.18)
    table(x,y+.213,z,2.22,1.011)
    pad(x,y+.08,z+.855,1.16,.58,.018,17)
    for s in LR:tube([P(x+s*.591,y-.195,z+.89),P(x+s*.591,y+.374,z+.89)],.047,10,8)
    lantern(P(x-.834,y+.19,z+1.083),.823)
    if captain:wheel(P(x+side*1.44,y+span/2-.286,z+1.76),.624)
    else:orb(P(x+.836,y+.202,z+1.101),.249,2,10)
    sofa(x-.381*side,y+1.113,z,.863,1)
    pot(P(x+side*1.673,y+1.31,z),.769)
    for j in range(7):
        a=P(x-.401+j*.109,y+.072+.13*sin(j*1.31),z+.869)
        tube([a,a+X*.072],.009,2,5)
    hoop(P(x-.274,y+.094,z+.874),X*.16,Y*.16,.008,9,18)
    pad(x,y,z+.012,3.27,span*.734,.021,16 if captain else 18)

def berth(side,i,a,b,z,number):
    x=side*(width-1.39)
    y=(a+b)/2+.66
    mark('Cabin '+str(number),x-side*1.15,y-1.58,z)
    plank(x,y,z+.248,2.26,1.68,.388,0)
    plank(x+side*1.103,y,z+.616,.15,1.806,1.161,1)
    plank(x+side*1.103,y,z+1.13,.174,1.812,.059,7)
    pad(x,y,z+.517,2.198,1.622,.263,17)
    canted(x-side*.372,y,z+.618,1.52,1.684,.136,[16,18,19][i])
    for s in LR:canted(x+side*.731,y+s*.373,z+.626,.651,.765,.239,17)
    block(x,y,z+.391,2.29,1.74,.782)
    table(x+side*.63,y-1.33,z,.804,.751)
    lantern(P(x+side*.63,y-1.33,z+1.094),.84)
    pad(x-side*.47,y-1.38,z+.016,1.29,.788,.025,16)
    if b-a>5:
        plank(x,a+.41,z+.392,1.98,.611,.746,0)
        for dx in [-.74,0,.74]:orb(P(x+dx,a+.729,z+.488),.061,7,6)
        block(x,a+.41,z+.39,1.98,.61,.78)

def compass(x,y,z,r):
    salon.inlay(P(x,y,z),r)

def aquarium(name,x,y,z,w,d,h,slots,side=0):
    # The wet volume excludes the carved base, noggins and crown mouldings.
    u=Y if side else X
    v=X*side if side else Y
    p=P(x,y,z)
    plan['tanks'].append(dict(name=name,at=arr(p+Z*(.449+h/2)),size=arr(P(w,d,h) if not side else P(d,w,h)),slots=slots))
    block(x,y,z+(.53+h)*.5,d+.194 if side else w+.194,w+.194 if side else d+.194,.53+h)
    def rim(q,length,depth,height,c):
        beam(q-u*(length/2),q+u*(length/2),depth,height,c,True)
    for t,a,b,c in [(.183,.23,.355,0),(.376,.346,.089,7),(.421,.17,.053,11),
                    (h+.493,.19,.118,7),(h+.61,.27,.144,0),(h+.695,.349,.058,7)]:
        rim(p+Z*t,w+a,d+a,b,c)
    for s in LR:
        for t in LR:post(p+u*s*w*.5+v*t*d*.5+Z*.376,.076,h+.134,7,False,8)
    # A wave-lit blue backdrop and lighter terraced reef bed behind the swimming lanes.
    cloth(21,lambda:beam(p-u*w*.5+v*d*.5+Z*(.449+h*.5),p+u*w*.5+v*d*.5+Z*(.449+h*.5),.071,h,2,False))
    cloth(23,lambda:beam(p-u*w*.49+Z*.464,p+u*w*.49+Z*.464,d-.053,.029,10,False))
    for j in range(round(w*2.65)):
        q=p+u*R(-w*.45,w*.45)+v*R(-d*.32,d*.392)+Z*.469
        size=R(.181,.461)*(1.21 if not side else 1)
        if j%3==0:aquarium_fan(q,u,9 if side<=0 else 7,size*2.42)
        rock(q,size,size*R(.66,1.46),4 if j%2 else 5,False)
        for k in range(3):
            a=q+u*R(-.34,.34)+v*R(-.19,.19)
            stem=a+Z*size*R(1.03,2.26)
            tube([a,a.lerp(stem,.38)+u*.121,stem-u*.091,stem],[.038,.08,.059,.015],6 if j%3 else 8,5)
            if k==1 and j%2:orb(stem,.083,9 if side<0 else 7,6)

def services(s,z):
    x=s*(half+2.39)
    for cx,label in [(x,'Galley' if s>0 else 'Workshop'),(s*(half+6.38),'Supplies' if s>0 else 'Store')]:
        mark(label,cx,-2.32,z)
    wall(s*half,-1.69,s*(half+8.18),-1.69,z,[x,s*(half+6.38)])
    for i in [4.68,8.18]:wall(s*(half+i),-4.72,s*(half+i),-1.69,z)
    for i in range(3):
        q=P(s*(half+5.41+i),-4.01,z)
        if i==1:coopers(q,.421,.95)
        else:cargo(q,.844)
        block(q.x,q.y,z+.45,.86,.86,.9)
    table(x,-3.86,z,3.79,.93)
    for i in range(-2,3):
        q=P(x+i*.69,-3.85,z+.853)
        if s==1:
            tube([q,q+Z*.144,q+Z*.19],[.138,.222,.208],9,12)
            orb(q+Z*.18,(.189,.19,.054),7 if i%2 else 10,9)
        else:
            tube([q-X*.21,q+X*.21],.036,0,6)
            tube([q+X*.171-Y*.121,q+X*.171+Y*.121],.079,11,7)
    pendant(P(x,-3.1,z+2.84),1)
    if s==-1:
        tackle(P(x,-4.37,z+.087))
    else:
        for t in LR:sofa(x+t*1.62,-2.39,z,.749,1,19)

def wings(s):
    z=floor
    start=half
    inner=width-(5.79 if level==2 else 6.23)
    outer=inner+1.914
    studyY=bay+1.94
    studyEnd=studyY+4.36
    services(s,z)
    wall(start*s,-4.74,start*s,-1.66,z)
    wall(start*s,-4.74,width*s,-4.74,z,window=True,h=4.11 if upper else 4.26)
    wall(width*s,-4.74,width*s,back,z,window=True,h=4.11 if upper else 4.26)
    wall(start*s,back,width*s,back,z,window=True,h=4.26)
    for y in [0,bay,studyY,studyEnd]:wall(start*s,y,inner*s,y,z)
    wall(start*s,0,start*s,bay,z,[] if upper or s<0 or level>2 else [bay*.5])
    wall(inner*s,0,inner*s,bay,z,[bay*.5])
    wall(inner*s,studyY,inner*s,studyEnd,z,[(studyY+studyEnd)/2])
    wall(start*s,studyY,start*s,studyEnd,z,[(studyY+studyEnd)/2])
    study((start+inner)*.5*s,(studyY+studyEnd)/2,z,s,4.36,s==1)
    # West show tank backs onto the hall. The east side becomes the rare room in the manor.
    exhibit=s<0 or level>2
    cx=(inner+start)*.5*s
    if exhibit:
        depth=[0,0,2.85,3.55,4.17][level]
        aquarium('West reef' if s<0 else 'Rare gallery',s*(start+depth/2+.22),bay*.5,z,bay-.67,depth,
            [0,0,2.82,2.96,3.13][level],[0,0,10,14,18][level] if s<0 else (12 if level==3 else 18),-s)
        # Door on the passage side only. Keep the centre sight line clear.
        cx=s*(inner-.961)
    else:
        table(cx,bay*.5,z,1.244,.72)
    for t in LR:sofa(cx,1.04 if t<0 else bay-1.04,z,1.395 if exhibit else 2.92,t,17 if s>0 else 16)
    pad(cx,bay*.5,z+.016,1.45 if exhibit else 3.64,bay-.82,.027,16 if s>0 else 19)
    mark('West lounge' if s<0 else 'Rare lounge' if exhibit else 'East lounge',cx,bay*.5-.916,z)
    wall(outer*s,0,outer*s,back,z,[(i+.5)*back/3-.89 for i in range(3)])
    for i in range(3):
        y=back*i/3
        wall(outer*s,y,width*s,y,z)
        berth(s,i,y,back*(i+1)/3,z,i+1+(3 if s>0 else 0))
    # Rear mess and rigging bay, with space to walk through to the gallery.
    y=back-.91
    if s>0:
        cx=s*(start+inner)*.5
        table(cx,y-.59,z,3.64,1.12)
        for sign in LR:sofa(cx,y-.59+sign*.961,z,3.59,sign,17)
        for j in range(5):post(P(cx+(j-2)*.63,y-.59,z+.855),.182,.029,10,False,12)
    else:
        tackle(P(s*(start+inner)*.5,y,z),rear=True)
        block(s*(start+inner)*.5,y,z+.726,3.28,1,1.446)
    mark('Mess' if s>0 else 'Equipment',s*(start+inner)*.5,studyEnd+.762,z)
    for y in [-.85,studyY-.88,studyEnd+.69]:
        for x in [start,(outer+inner)/2]:
            q=P(x*s,y,z+2.955)
            pendant(q,.933)

def upper_deck(s):
    z=floor+upper
    # The two open flights rise beside the atrium. Each lands on a floor return.
    stairs(s*(half-1.278),.12,floor,8.04,z,2.1,23)
    flooring(s*(width+half)/2,(back-7.26)/2,z,width-half,back+7.26)
    for a,b in [(-4.74,.07),(8.04,back-7.11)]:
        flooring(s*(half-1.272),(a+b)/2,z,2.55,b-a)
        rail(P(s*(half-2.51),a,z),P(s*(half-2.51),b,z),max(5,int((b-a)*2.6)))
    rail(P(s*half,.08,z),P(s*half,8.04,z),23)
    rail(P(s*(half-2.51),.07,z),P(s*half,.07,z),7)
    rail(P(s*half,-7.17,z),P(s*(width-.058),-7.17,z),36)
    rail(P(s*width,-7.17,z),P(s*width,-4.75,z),6)
    rail(P(s*half,-7.17,z),P(s*half,-4.75,z),6)
    wall(half*s,-4.74,width*s,-4.74,z,[s*(half+4.4),s*(width-2.31)],4.01,True)
    wall(width*s,-4.74,width*s,back,z,window=True,h=4.11)
    wall(half*s,back,width*s,back,z,window=True,h=4.11)
    mark('Port balcony' if s<0 else 'Starboard balcony',s*(half+4.4),-5.79,z)
    mark('Port landing' if s<0 else 'Starboard landing',s*(half-1.228),9.17,z)
    wall(s*(half+2.47),-4.74,s*(half+2.47),7.52,z,[-1.52,4.8])
    for y in [1.67,7.52]:
        wall(s*(half+2.47),y,s*width,y,z,[s*(width-3.06)])
    for j,y in enumerate([-1.52,4.8]):
        cx=s*(half+6.63)
        table(cx,y,z,3.54,1.22)
        for t in LR:sofa(cx,y+t*1.39,z,3.43,t,16+j)
        shelf(cx,y+2.36,z,2.78)
        pad(cx,y,z+.019,4.75,4.03,.026,19 if s<0 else 18)
        chandelier(cx,y,z+3.01,.529,.37)
        mark(('Library' if j else 'Saloon')+str(s),cx-2.73*s,y,z)
    aquarium('Abyss' if s<0 else 'Sunlit coast',s*(half+7.11),back-2.73,z,10.91,4.79,3.227,16)
    cx=s*(half+7.11)
    for x in [cx-3.83,cx+3.83]:
        sofa(x,10.27,z,2.97,-1,19)
        fern(P(x,9.29,z),.83)
    mark('Sky gallery '+str(s),cx,back-7.27,z)
    compass(cx,14.37,z,1.61)
    chandelier(cx,14.37,z+3.02,.752,.54)

def interior(crown):
    flooring(0,(back-4.74)/2,floor,width*2,back+4.74,True)
    for s in LR:
        wings(s)
        if upper:upper_deck(s)
        else:
            # Boarded soffit. The arched front screens open to the great hall.
            plank(s*(width+half)/2,(back-4.74)/2,floor+3.99,width-half,back+4.74,.291,0,True)
        # Close the clerestory above the side passages, including the rear gable.
        for y in (-4.74,back):
            beam((s*half,y,floor+3.81+upper),(s*half,y,floor+5.22+upper),.18,.2,0,True)
        # Ridge lift is higher inland. Lap the frieze behind the rake to seal the joint.
        for zz in (4.014,4.541,5.068,5.595,6.122):
            plank(s*half,(back-4.74)/2,floor+zz+upper,.23,back+4.77,.53,3,True)
        for zz in (4.17,4.713,5.25):
            plank(s*(width-.041),(back-4.74)/2,floor+zz+upper,.188,back+4.75,.56,0,True)
        plank(s*half,(back-4.74)/2,floor+3.826+upper,.342,back+4.79,.201,0,True)
        plank(s*(half+.167),(back-4.74)/2,floor+3.778+upper,.041,back+4.79,.033,7)
        plank(s*(half-.167),(back-4.74)/2,floor+3.778+upper,.041,back+4.79,.033,7)
        for y in (-4.78,back):
            # A stepped cornice under the eaves of each side wing.
            plank(s*(width+half)*.5,y,floor+3.88+upper,width-half,.283,.269,1,True)
        if upper:
            # Timber-lined ceilings above the libraries and upper tanks.
            plank(s*(width+half)*.5,(back-4.72)/2,floor+upper+4.144,width-half,back+4.72,.078,3,True)
            for j in range(16):
                yy=-4.72+(back+4.72)*(j+.5)/16
                plank(s*(width+half)*.5,yy,floor+upper+4,width-half,(back+4.72)/16-.005,.274,0,True)
                if j%2:plank(s*(width+half)*.5,yy,floor+upper+3.804,width-half,.244,.154,1,True)
        for y in (-.01,bay+.15):
            if not upper:column(P(s*(half-.341),y,floor),4.91,.194)
        for y in lines(-4.71,back,8):
            beam((s*half,y,floor+3.72),(s*width,y,floor+3.72),.147,.21,0,True)
    height=[0,0,4.04,5.07,6.39][level]
    dep=[0,0,3.94,5.19,6.77][level]
    length=2*half-.71
    tankY=back-dep/2-.261
    aquarium('Panorama',0,tankY,floor,length,dep,height,[0,0,15,24,32][level])
    # IDs persist across upgrades, regardless of the build order of the wings.
    order=['Panorama','West reef','Rare gallery','Abyss','Sunlit coast']
    plan['tanks'].sort(key=lambda tank:order.index(tank['name']))
    wall(-half,back,half,back,floor,h=height+1.42)
    face=tankY-dep/2
    plan['face']=round(face,3)
    # Case the trophy rail in dark timber. Give each disc a brass rim.
    plank(0,face-.039,floor+height+1.159,length+.265,.257,1.004,0,True)
    for i in range(-3,4):
        hoop(P(i*1.31,face-.17,floor+height+1.129),X*.437,Z*.437,.027,7,32)
    for s in LR:
        column(P(s*(half-.27),face-.166,floor),height+1.452,.235,True)
        if upper:column(P(s*(half-2.512),8.22,floor),upper,.196,True)
        # Paired lit wall medallions, sconce brackets and a planted pot at the lounge doors.
        for y in (1.267,bay-1.257):
            p=P(s*(half-.156),y,floor)
            if not upper:
                louvers(p+Z*1.92,s,.583)
                pot(p-X*.44*s-Y*.71,.95)
            q=p-X*s*.328+Z*2.918
            pendant(q,1.123)
        pot(P(s*(half-1.27),face-.746,floor),1.318)
        if upper:pot(P(s*(half-2.21),9.37,floor+upper),.843)
        else:banner(P(s*(half-.53),bay-.231,floor+3.51),.86,1.461)
    for s in LR:
        for y in [bay+1.09,face-1.89]:
            p=P(s*(half-.63),y,floor+2.94)
            pendant(p,1.18)
    plank(0,face-.19,floor+.293,length+.42,.54,.132,1)
    # Upholstered crescent seats around the brass floor rose.
    cy=bay*.544
    salon.CENTRE=P(0,cy,floor)
    salon.settees()
    for s in LR:
        for i in range(-4,5):
            a=i*.219
            block(1.955*s*cos(a),cy+1.955*sin(a),floor+.419,.857,.632,.838)
    compass(0,cy,floor,1.185)
    z=floor+(5.111 if upper else 3.915)
    chandelier(0,cy,z,1.042,crown(cy).z-z-.71)
    compass(0,cy-4.34,floor,1.37)
    mark('Hall',0,cy,floor)
    mark('Panorama',0,face-1.72,floor)
    # The player approaches the freestanding harbor desk from the centre aisle.
    # Its prefab, brass lamp and rotated collision box are shared with the lodge.
    mark('Plans',-2.54,-2.44,floor)
    for t in LR:fern(P(t*(half-.62),-4.11,floor),.634)
    # Keep the two upgraded display galleries over their own wings.
    if upper:
        for s in LR:rail(P(s*(half-2.48),back-7.11,floor+upper),P(s*half,back-7.11,floor+upper),8)
        # Both lamp pairs sit directly below walkable gallery returns. Check
        # the actual trim vertices rather than relying on mount dimensions.
        for v in kit.detail.v:
            if floor+upper+.002<v.z<floor+upper+.7 and abs(abs(v.x)-(half-.63))<.18:
                assert min(abs(v.y-bay-1.09),abs(v.y-face+1.89))>.18,('gallery penetration',v)

def build(dress):
    global level,plan,floor,steps,width,half,back,bay,upper
    target=Path(os.environ.get('BTS_VAULT_OUT',out)).resolve()
    target.mkdir(exist_ok=True,parents=True)
    specs=[('Pavilion','Harbor Pavilion',5000,15.66,5.36,17.8,7.4,4),
           ('Manor','Captain’s Manor',25000,18.64,6.48,20.72,8.62,7),
           ('Estate','Grand Harbor Estate',100000,21.55,7.91,24.13,9.97,12)]
    for level,(key,title,price,width,half,back,bay,steps) in enumerate(specs,2):
        if sys.argv[-1].isdigit() and int(sys.argv[-1])!=level:continue
        random.seed(7313+level)
        lanterns.clear()
        floor=round(.106+steps*.176,4)
        upper=4.11 if level==4 else 0
        plan=dict(tier=level,name=title,asset=key,price=price,width=width,back=back,floor=floor,upper=upper,
            desk=[-3.62,round(floor+.94,4),-3.52],rooms=[],blocks=[],tanks=[])
        kit.body=Part();kit.detail=Part()
        approach()
        crown=entrance()
        interior(crown)
        assert sum(t['slots'] for t in plan['tanks'])==[0,0,25,50,100][level]
        print('MODEL',key,len(kit.body.v),len(kit.detail.v),flush=True)
        objects=[kit.body.make(key+'Solid'),kit.detail.make(key+'Trim')]
        print('BAKE',key,flush=True)
        dress(objects)
        bpy.ops.object.select_all(action='DESELECT')
        for ob in objects:
            ob.select_set(True)
            assert len(ob.data.uv_layers)==3 and all(p.area>0 for p in ob.data.polygons)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.export_scene.fbx(filepath=str(target/(key+'.fbx')),use_selection=True,bake_anim=False,
            apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
            use_triangles=True,mesh_smooth_type='OFF')
        plan['lamps']=[dict(x=round(x,3),y=round(z,3),z=round(y,3),size=round(w,3)) for x,y,z,w in lanterns]
        (target/(key+'Plan.json')).write_text(json.dumps(plan,ensure_ascii=False,indent=1),encoding='utf8')
        print('EXPORTED',key,sum(len(m.data.polygons) for m in objects),len(lanterns),flush=True)
        for ob in objects:ob.location.x=56*(level-2)
    if not sys.argv[-1].isdigit():
        source=Path(os.environ.get('BTS_HAVEN_SOURCE',Path(__file__).parent)).resolve()
        source.mkdir(exist_ok=True,parents=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(source/'Residences.blend'),compress=True,relative_remap=False)

