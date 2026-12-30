"""Shelves, ice, sea arches and the twelve playable bank profiles. Metres, Y up."""
from soundings_tools import *
from soundings_keeper import stitch, ray, UP, IRON, GOLD, TAR
from soundings_falls import Piece, sprays

def ring_body(name,rows,kind=1,smooth=True):
    n=len(rows[0])
    verts,faces,col,detail=[],[],[],[]
    for j,row in enumerate(rows):
        if j: stitch(faces,(j-1)*n,n)
        for p,c,t in row:
            verts.append(p)
            col.append(c)
            detail.append(t)
    faces.append(tuple(range(n)))
    # Concave ridges need a fan rather than a single pinched n-gon.
    head=len(verts)
    verts.append(sum(verts[-n:],V(0,0,0))/n)
    col.append(col[-1])
    detail.append(detail[-1])
    for j in range(n):
        faces.append((head-n+j,head,head-n+(j+1)%n))
    mesh(name,verts,faces,col,kind,smooth,detail)

def windbreak(at,h,seed):
    rng=random.Random(seed)
    p=at-UP*.085*h
    lean=V(rng.uniform(-.092,.071),0,rng.uniform(-.05,.036))
    colour=rng.choice(('244537','294a35','426032','3d643b','275448'))
    tube('Split cedar | bole',[p+h*t*(UP+lean) for t in (-.19,.22,.69,1.04)],
         [.042*h,.023*h,.011*h,.003*h],'453628',4,7)
    canopy=Piece('Wind-combed needles',2)
    phase=rng.random()*tau
    for j in range(6):
        t=.20+j*.14
        ring=[]
        for k in range(3):
            row=[]
            for i in range(10):
                a=i*tau/10+phase+1.7*j
                r=(.232-.029*j)*(.71 if i%2 else 1)*rng.uniform(.83,1.18)*(.27,1,.046)[k]
                v=t+(-.01,rng.uniform(-.069,.035),.177)[k]
                row.append((p+h*((UP+lean)*v+ray(a)*r),tint(colour,(.54,.95,1.32)[k]+.26*t),v))
            ring.append(row)
        canopy.grid(ring,True)
    sprays(p,h,lean,.92,colour,phase,canopy)
    canopy.write()

def mark(y):
    # White limewash and copper storm cap on the four lit skerries.
    def P(x): return UP*(y+x)
    def turn(name,levels,colour,kind=4,n=28):
        tube(name,[P(h) for h,r in levels],[r for h,r in levels],colour,kind,n)
    turn('Stone footing',[(-1.2,2.4),(.35,2.25),(.53,1.81)],'75695e',1)
    turn('Light | limewash',[(.43,1.76),(.68,1.59),(3.91,1.26)],'fff1d5')
    turn('Light | red band',[(3.90,1.27),(5.86,1.13)],'b34126')
    turn('Light | crown',[(5.85,1.13),(6.79,1),(7.04,1.43)],'f8e8c9')
    turn('Gallery',[(7,1.51),(7.15,1.58),(7.24,1.46)],IRON)
    turn('Gallery | fresnel',[(7.2,.77),(8.54,.77)],'ffa640',5,16)
    turn('Copper cap',[(8.49,1.11),(8.67,1.11),(9.03,.35),(9.28,.21)],'276465')
    turn('Finial',[(9.23,.205),(9.31,.26),(9.91,.026)],GOLD)
    for k in range(12):
        d=ray(tau*k/12)
        rod('Gallery | posts',P(7.17)+d*1.35,P(7.83)+d*1.35,.035,IRON,sides=6)
        if k%2==0:rod('Light | mullion',P(7.23)+d*.78,P(8.53)+d*.78,.064,IRON,sides=7)
    for h in (7.52,7.83):coil('Gallery | rail',P(h),UP,1.35,.03,GOLD,steps=24,sides=5)
    for k in (0,1,2):
        a=k*tau/3
        for h in (2.46,5.22):
            r=1.414 if h<4 else 1.166
            coil('Light | bronze surround',P(h)+ray(a)*r,ray(a),.264,.048,GOLD,steps=18,sides=6)
            rod('Light | recess',P(h)+ray(a)*(r-.055),P(h)+ray(a)*(r+.035),.235,'192526',4,sides=18)

def skerry(form):
    # Exactly match OffshoreBank.Radius at the waterline. Every projecting
    # shelf, boulder and tide pool retreats inside this ring.
    size=14+form%4*1.45
    def radius(a):
        return size*(1+.135*sin(3*a+form)+.091*cos(2*a-form)+.063*sin(7*a+form*.65))
    rng=random.Random(87131+form*367)
    h=6.4+(form%3)*3.5+rng.uniform(.1,1.69)
    strata=rng.choice(('786e60','656878','69686a','766e63','586568'))
    phase=form*1.86
    rows=[]
    for j,(level,r) in enumerate(((-2.5/h,1.08),(0,1),(.027,.977),(.081,.925),(.112,.91),
                        (.23,.79),(.32,.78),(.36,.714),(.388,.773),(.47,.752),
                        (.61,.71),(.79,.63),(.809,.594),(.856,.619),(.912,.585),
                        (.979,.52),(1,.405),(1,.273),(1,.14))):
        row=[]
        for k in range(128):
            a=k*tau/128
            schist=sin(4*a+phase)+.44*sin(9*a-.13*form)+.23*cos(18*a+phase)
            moss=sin(2*a+form)+.48*cos(9*a+phase)
            v=level
            r1=r
            if j>2:
                w=min(1,(level-.026)*3,(1-r)*4)*min(1,r*4)
                v+=w*(.12*schist+.052*sin(5*a+v*2)+.02*rng.uniform(-1,1))
                v=min(v,1.15) if j<16 else 1+.021*moss
                r1+=w*(.041*schist+.024*rng.uniform(-1,1))
            gain=(.61 if j<3 else .58 if j in (7,12) else 1.18 if j in (5,9,14) else 1)
            c=tint(strata if j<15 else '63703b',gain*(.91+.09*moss+.09*rng.random()))
            row.append((ray(a)*radius(a)*r1+UP*v*h,c,level))
        rows.append(row)
    ring_body('Schist | anchored tide line',rows)
    # Split and rotate each slab relative to the local direction of bedding.
    for j in range(29):
        a=tau*j/29+rng.uniform(-.08,.08)
        r=rng.uniform(.44,1.65)
        pos=ray(a)*(radius(a)-r*1.7-.73)
        z=r*rng.uniform(.65,1.3)
        slab=stone('Riven stone',pos+UP*(r*.39), (r,r*rng.uniform(1,2.44),z),
                   rng.choice((strata,'6b7475','7c776f')),(11,-degrees(a),rng.uniform(-29,26)))
        # A rolled slab on the inside of a tight cove can lean past the
        # waterline. Dress the exposed edge back into the body of the bank.
        for vertex in slab.data.vertices:
            v=vertex.co
            length=hypot(v.x,v.y)
            limit=radius(atan2(-v.y,v.x))-.19
            if length>limit:
                v.xy*=limit/length
        slab.data.update()
    # Long slabs weather out of the lee face. Each foot slides beneath
    # the apron and each cap reaches back into the folded bedding.
    cut=random.Random(1163+form*477)
    for j in range(28):
        a=tau*(j+cut.uniform(-.29,.29))/28
        rad=radius(a)
        u,v=ray(a),ray(a+pi*.5)
        rise=sin(3*a+.67*form)+.43*sin(5*a-form)
        altitude=min(h*1.05,h*(.56+.21*rise+cut.uniform(-.19,.25)))
        scale=cut.uniform(1.65,3.68)
        width=cut.uniform(1.28,2.87)
        length=cut.uniform(1.16,2.71)
        turn=cut.uniform(-.7,.53)
        rift=cut.uniform(.17,.44)
        hue=cut.choice((strata,'726f67','606572','565962','898479','555957'))
        paths=[]
        center=0
        for k,(y,out,span,gain) in enumerate(((-.53/altitude,.96,1.16,.47),
             (.08,1,1,.63),(.44,.91,1,.84),(.51,.86,.93,.55),(.54,.94,.95,.87),
             (.84,.92,.86,.98),(.94,.81,.74,1.11),(1,.57,.59,1.21))):
            center=rad*(.831+.048*rise-.18*y)-.93
            mid=u*center+v*(turn*y*scale)
            band=[]
            for l,(x,z) in enumerate(((.85,-.95),(1.02,-.37),(.91,.61),(.76,.92),
                    (-.34,1),(-1,.54),(-.92,-.87),(.1,-1))):
                f=.1*sin(j*78+l*47)+cut.uniform(-.066,.066)
                point=mid+v*width*span*(z+f)+u*length*(x*out+f)
                limit=radius(atan2(point.z,point.x))-.13
                if point.length>limit:point*=limit/point.length
                point.y=altitude*(y+.023*f)-max(0,y)*scale*(x*rift+.17*z)
                band.append((point,tint(hue,gain*(.96+f)),y))
            paths.append(band)
        ring_body('Weathered buttress',paths,1,False)
        if rise>-.19 and j%3!=2:
            bed=paths[-1][0][0].lerp(paths[-1][4][0],.46)
            orb('Sea thrift',bed,(width*.56,.51,length*.46),cut.choice(('6b8038','647334','677943')),2,(9,-degrees(a),-2),10,5)
            if j%4==0: windbreak(bed,cut.uniform(2.34,4.31),form*49+j)
    beacon=form%3==0
    if beacon:mark(h-.32)
    for j in range(11 if beacon else 19):
        a=phase+j*2.39996
        d=(.24 if beacon else .05)+rng.random()*(.104 if beacon else .293)
        if beacon and d*radius(a)<2.48:continue
        windbreak(ray(a)*(radius(a)*d)+UP*h*.981,rng.uniform(2.41,6.76),j+form*73)
    for j in range(36):
        a=tau*j/36
        p=ray(a)*radius(a)*rng.uniform(.27,.395)+UP*h*.976
        orb('Gorse and thrift',p,(1.15,.71,.88),rng.choice(('4f662c','748333','7c9148')),2,
            (8,degrees(-a),12),9,5)

def tilted_stack(p,w,d,h,rng,ice=False,cliff=False):
    """Cross bedding follows a shared fault angle while each stack tilts independently."""
    tilt=rng.uniform(-.27,.28)
    grain=rng.uniform(0,tau)
    yaw=rng.uniform(-.24,.24)
    shell=rng.choice(('565864','54606a','635e55','76706a'))
    n=18
    rows=[]
    profile=((-6/h,1.08),(0,1),(.06,.96),(.083,.914),(.09,.974),(.26,.94),(.38,.86),
             (.44,.749),(.47,.83),(.73,.797),(.818,.81),(.87,.739),(.92,.71),(.991,.55),(1,.32))
    for j,(t,r) in enumerate(profile):
        ring=[]
        for k in range(n):
            a=tau*k/n
            chip=.064*sin(3*a+grain)+.103*cos(5*a-grain)+.047*cos(7*a+grain+t)
            cut=r+.022*rng.uniform(-1,1)+chip
            if ice and not cliff:cut*=1-.73*max(0,t)**1.82
            x=cos(a)*cut
            z=sin(a)*cut
            y=t+max(0,t)*(.167*x*(-1 if tilt>0 else 1)+.052*chip+.054*sin(a*3+grain))
            q=p+rotate(V(w*x+tilt*t*h,h*y,d*z),(0,degrees(yaw),0))
            if ice:
                col=tint('e0f5ff' if (t>.87 or y>.8 and j%2) else '549cb7',.76+.22*max(0,t)+chip)
            else:
                col=tint(shell if j<13 else '788641',(.66 if j in (3,7,11) else .92)+.19*t+.51*chip)
            ring.append((q,col,t))
        rows.append(ring)
    ring_body('Tilted serac' if ice else 'Split caprock',rows,9 if ice else 1)
    return p+rotate(V(tilt*h,h,0),(0,degrees(yaw),0))

def arch(high,rng):
    width,h,r=(54,114,24) if high else (43,76,18)
    sections=72
    rows=[]
    for j in range(sections+1):
        u=j*pi/sections
        p=V(width*cos(u),h*sin(u)-6,6*sin(3*u))
        outward=V(h*cos(u),width*sin(u),0).normalized()
        size=r*(1+.28*cos(2*u)+.12*sin(9*u)+.085*cos(17*u))
        row=[]
        for k in range(27):
            a=k*tau/27
            fault=sin(14*u+sin(7*a)+.65*cos(3*a))+.4*sin(58*u+4*a)
            rr=size*(1+.115*sin(5*a)+.081*fault-.091*exp(-14*fault**2)+rng.uniform(-.039,.039))
            q=p+rr*(outward*cos(a)+V(0,0,sin(a)))
            tinting='6f8644' if cos(a)>.76 and sin(u)>.83 else '696971'
            row.append((q,tint(tinting,.91+.12*cos(a)+.078*fault-.241*exp(-21*fault*fault)),sin(u)))
        rows.append(row)
    ring_body('Eroded voussoirs',rows)
    for side in (-1,1):
        for j in range(8):
            p=V(side*(width+5+j*5),0,rng.uniform(-9,8))
            scale=rng.uniform(13,29)-j*.69
            top=tilted_stack(p,scale,scale*.81,scale*rng.uniform(.84,2.12),rng)
            if j%3==0:windbreak(top,rng.uniform(6,13),j+side*48)
    for j in range(16):
        u=pi*(.344+.322*j/15)
        p=V(width*cos(u),h*sin(u)-6,6*sin(3*u))
        outward=V(h*cos(u),width*sin(u),0).normalized()
        size=r*(1+.28*cos(2*u)+.12*sin(9*u)+.085*cos(17*u))
        stone('Hanging beds',p+outward*size*.81,(6.24,4.12,6.8),'686866',(0,j*31,32))
    if high:
        catenary=[V(.77*width*t,h*(.585+.125*t*t),-4+5*t*t) for t in (i/22 for i in range(-22,23))]
        tube('Hanging cable',catenary,.44,TAR,4,10)
        hook=catenary[22]
        rod('Suspension link',hook+UP*.58,hook-UP*4.22,.49,IRON)
        coil('Bronze clevis',hook-UP*3.29,(0,0,1),1.06,.29,GOLD)
        dock_lantern(hook-UP*9.55,18.6)

def high_falls(rng):
    for j in range(-6,7):
        top=tilted_stack(V(j*17,0,32),33,34,129-abs(j)*16+rng.uniform(-8,7),rng)
        windbreak(top,9.8,j+17)
    for s in (-1,1):
        for j in range(15):
            top=tilted_stack(V(s*(24+5.78*j),0,-26+rng.uniform(-11,4)),
                             16.7,18.3,93-j*5+rng.uniform(-4,15),rng)
            windbreak(top,12.8-j*.44,81+j*s)
    for j in range(5):
        top=tilted_stack(V((j-2)*8,0,-11),18,22,90,rng)
    stone('High river shelf',V(0,83,-12),(19,6.2,25),'5b6464',(1,-1,0))
    for j in range(31):
        a=j*tau/31
        s=rng.uniform(1.5,4.41)
        stone('Toe of the plunge pool',V(17*cos(a),-.4,-60+6*sin(a)),(s,s*.47,s),'586568',(0,j*57,8))
    for s in (-1,1):
        rows=[]
        for j in range(31):
            t=j/30
            row=[]
            for k in range(22):
                u=k/21
                x=s*(6.6+8*u+2.3*sin(t*4.7)+t**6*u*6)
                y=89.06-91*t*t+.31*sin(11*u)
                z=-12-49*t-1.48*sin(12*u)-.44*sin(57*u+5.3*t)
                col=tint('b0d7ef',1+.103*sin(13*u+t*2)+.121*sin(39*u+t))
                row.append((V(x,y,z),col,t))
            rows.append(row)
        foam=Piece('High cataracts',3,True)
        foam.grid(rows,flip=s>0)
        foam.write()
        for j in range(12):
            orb('Standing foam',V(s*rng.uniform(4,18),.23,rng.uniform(-63,-57)),
                (rng.uniform(1,5),rng.uniform(.54,2.8),2.67),'b6dfea',4,sides=11,rings=6)

def build(i):
    rng=random.Random(8129+i*1121)
    if i==29:
        for j in range(31):
            v=(j-15)/15
            p=V(95*v,0,rng.uniform(-13,13))
            r=rng.uniform(17,32)*(1-.45*v*v)
            top=tilted_stack(p,r,r*1.2,49-35*v*v+rng.uniform(-8,7),rng)
            windbreak(top,rng.uniform(8,19),j)
            if j%3==0:
                top=tilted_stack(p+V(5,0,-25),r*.81,r*.55,12+rng.uniform(-5,8),rng)
                windbreak(top,rng.uniform(6,14),j+23)
    elif i in (30,31): arch(i==31,rng)
    elif i==32:high_falls(rng)
    elif i in (33,34):
        for j in range(43):
            size=rng.uniform(11,32)
            x=rng.uniform(-91,91)
            z=rng.uniform(-38,38)
            h=(rng.uniform(36,102) if i==33 else rng.uniform(49,65))*(1-.76*abs(x)/105)
            tilted_stack(V(x,0,z),size,size*.86,h,rng,True,i==34)
        for j in range(26):
            scale=rng.uniform(2,9)
            tilted_stack(V(rng.uniform(-92,92),0,-52+rng.uniform(-25,11)),scale,scale*.93,
                         scale*.7,rng,True,True)
    elif i==35:
        from soundings_ranges import ridge
        ridge(3,-1,(0,0,0),(213,161,400),117,24)
    else:skerry(i-36)
