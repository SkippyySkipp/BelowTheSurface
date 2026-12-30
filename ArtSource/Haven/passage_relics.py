"""Four deep landing scenes. World axes in metres, with +Z toward the cache.
Keep the original swim corridors through the split and the broken ring.
"""
from soundings_relics import *
import soundings_gardens as beds

def seam(p,h,k):
    # Cleaved prisms with an opaque glacial foot and a fractured luminous core.
    rng=random.Random(k)
    rows=[];colors=[]
    v=V(.24*cos(k),1,.16*sin(k))
    for y,w in ((-.04,.18),(.46,.155),(.65,.174),(.87,.14),(1,.033)):
        row=[]
        for j in range(7):
            a=j*tau/7
            r=w*(1+.23*cos(4*a+k))
            row.append(p+h*(v*y+V(r*cos(a),.042*sin(a+k),r*sin(a))))
            colors.append(tint('74eeee' if y>.64 else '1683aa',rng.uniform(.73,1.09)))
        rows.append(row)
    ob=sweep('Frosted beryl',rows,colors,9,True)
    ob.data.attributes['Relief'].data.foreach_set('value',[.85]*len(colors))
    for j in range(4):
        a=rows[j][k%7]
        b=rows[j+1][k%7]
        rod('Luminous edge',a,b,.008*h,'71edff',5,.005*h,6)

def north():
    beds.build(4)
    for s in (-1,1):
        for j in range(11):
            x=3.75+.69*sin(.81*j+s)
            z=j*.85-.83
            h=.78+2.94*(.5+.5*cos(j*2.1+s))**2
            seam(V(s*x,-.24,z),h,j+31*s)
    # A pressure recorder snagged in the seam. The broken spar lies along
    # the left wall, with the last length of cable still wound on the drum.
    p=V(-2.68,.74,-.71)
    for s in (-1,1):
        rod('Recorder crutch',p+RIGHT*(s*.26),p+V(s*.44,-.85,.083),.041,BRASS)
    rod('Broken spar',p+V(-1,-.9,-2.2),p+V(.45,1.26,1.7),.132,IRON,r2=.074)
    for n in range(13):
        coil('Signal cable',p+UP*(n*.049-.25),UP,.437,.026,'a25e31',steps=28,sides=6)
    rod('Sounder drum',p-UP*.34,p+UP*.39,.422,OXIDE,sides=36)
    for s in (-1,1):
        coil('Rolled edge',p+UP*.34*s,UP,.42,.06,GOLD)
    coil('Lens bezel',p+FRONT*.432,FRONT,.17,.036,BRASS)
    orb('Locator',p+FRONT*.455,(.158,.158,.061),LENS,5)

def bell():
    build_gate=random.Random(5117*7)
    gate(build_gate)
    landscape(7,build_gate)
    escarpment(7)
    # The crown is hung from a salvaged transom spanning the broken keystone.
    p=V(1.16,4.12,4.26)
    a,b=p+V(-2.55,2.48,.34),p+V(2.66,1.69,-.7)
    bar('Bell yoke',a,b,.25,.31,OXIDE,4,.046)
    for end,j in ((a,10),(b,5)):
        u=j*pi/16
        seat=V(0,3,4)+rotate((4.21*cos(u),4.21*sin(u),-.18),(-12,-12,-18))
        rod('Keystone brace',seat,end,.214,BRASS,r2=.155,sides=16)
        orb('Pinned tenon',end,(.235,.253,.223),OXIDE)
        rod('Swaged pin',end,end+FRONT*.274,.143,GOLD,sides=8)
    for x in (.077,.118,.395,.5,.605,.882,.923):
        coil('Yoke collar',a.lerp(b,x),b-a,.196,.039,BRASS,steps=28)
    for i in range(13):
        at=a.lerp(b,(i+1)/14)+FRONT*.135
        rod('Weathered stud',at-FRONT*.058,at+FRONT*.048,.043,GOLD,sides=8)
    for s in (-1,1):
        q=p+RIGHT*(s*.245)+UP*1.61
        tube('Yoke strap',[q,q+UP*.34,q+UP*.47+FRONT*.2,q+UP*.56+FRONT*.18],.056,BRASS,sides=10)
        coil('Crown loop',q,FRONT,.163,.048,GOLD)
    profile=[(-.02,1.05),(.055,1.08),(.11,1.025),(.16,.981),(.24,.882),(.43,.768),
        (.71,.66),(1.03,.59),(1.26,.56),(1.34,.505),(1.45,.316),(1.47,.015)]
    # Inner return keeps a real flared mouth and visible clapper in an upward view.
    profile+=[(1.31,.015),(1.23,.413),(.87,.48),(.48,.61),(.23,.756),(.03,.875),(-.02,1.05)]
    rows=[];colors=[]
    for j,(y,r) in enumerate(profile):
        row=[]
        for k in range(80):
            u=k*tau/80
            patina=sin(14*u+y*8)*.28+sin(3*u-y*7)*.69+.21*cos(27*u)
            row.append(p+V(r*cos(u),y,r*sin(u)))
            c=OXIDE if patina>.71 else 'c1863b' if j<12 else '57351e'
            colors.append(tint(c,.81+.18*cos(u)+.1*patina))
        rows.append(row)
    faces=[]
    for j in range(len(rows)-1):
        for k in range(80):
            l=j*80+k;r=j*80+(k+1)%80
            faces.append((l,l+80,r+80,r))
    mesh('Cast bronze mantel',sum(rows,[]),faces,colors,4)
    for h,r in ((.072,1.06),(.32,.846),(.42,.78),(1.1,.59),(1.29,.55)):
        coil('Chased band',p+UP*h,UP,r,.026,GOLD,steps=72)
    for j in range(24):
        u=j*tau/24
        ray=V(cos(u),0,sin(u))
        q=p+ray*.66+UP*.747
        tube('Raised fluting',[p+ray*.735+UP*.51,q,p+ray*.605+UP*.99],
             [.012,.052,.009],GOLD,sides=8)
        orb('Glass inset',q+ray*.045,(.027,.065,.027),'75efd9',5,sides=8,rings=5)
    rod('Clapper spindle',p+UP*1.34,p-UP*.144,.064,IRON)
    orb('Clapper',p-UP*.197,(.214,.231,.21),GOLD)

def blackwater():
    beds.build(6)
    # A mineralised rib cage embedded in the hot mud between smoker stacks.
    for s in (-1,1):
        for j in range(8):
            foot=V(s*(2.74+.2*cos(j)),0,j*1.44-2.49)
            h=(1.5+.77*sin(j*.66))*(.92+.23*sin(j*5+s))
            curve=[]
            for k in range(16):
                t=k/15
                curve.append(foot+V(s*(.41*sin(4*t)-.91*t*t),h*(sin(1.26*t)-.063),t*.39))
            tube('Petrified rib',curve,[.18*(1-(k/15)**1.6)+.012 for k in range(16)],
                 [tint('d1b780',.34+.6*k/15) for k in range(16)],4,16)
            for k in (2,4,6):
                orb('Sulfur nodule',curve[k]-RIGHT*s*.116,(.062,.11,.076),'ffa323',5,sides=9,rings=6)
            stone('Ash foot',foot,(.44,.28,.67),'423846',(4,j*7,11))
        path=[V(s*(2.31+.25*cos(j*.63)+.112*sin(j*1.63)),.031+.026*sin(.89*j),j*.27-4) for j in range(64)]
        tube('Sulfide vein',path,[.031+.02*sin(1.5*j) for j in range(64)],'e6641a',5,7)

def research():
    landscape(8,random.Random(9563))
    escarpment(8)
    # A twin-pontoon observatory with a spun glass dome, gimballed floodlights
    # and folding sonar dishes. All three beacons match the glow pass in Unity.
    p=V(.4,1.94,3)
    for s in (-1,1):
        for y in (-1.51,-.53):
            a=p+RIGHT*s*1.15+UP*y
            profile=[(-1.31,.083),(-1.29,.137),(-1.18,.212),(-1.11,.26),(-1,.274),
                     (.93,.274),(1.17,.22),(1.39,.138),(1.57,.027)]
            tube('Enamel float',[a+FRONT*d for d,r in profile],[r for d,r in profile],
                 'ca5928' if y> -1 else IRON,4,36)
            for k in (-1.07,-.85,.56,.8):
                coil('Seal hoop',a+FRONT*k,FRONT,.269,.038,BRASS if k<0 else GOLD)
            for k in (-.78,.36):
                q=a+FRONT*k
                rod('Bent strut',q,p+RIGHT*(s*.56)+FRONT*(k*.6)-UP*.18,.074,STEEL)
                if y<-1:
                    rod('Drop arm',q,q+UP,.091,IRON)
                    rod('Splayed skid',q,q-UP*.51,.094,STEEL,r2=.14)
                    shoe=q-UP*.377
                    rod('Landing shoe',shoe-UP*.108,shoe+UP*.06,.236,IRON,r2=.163,sides=16)
                    coil('Skid bumper',shoe,UP,.21,.035,BRASS)
                    for l in range(4):
                        coil('Skid spring',q-UP*(.16+.042*l),UP,.117,.017,OXIDE,steps=16)
            # The regulator line follows the outer pontoon, held by four
            # quick-release collars. Vent grilles sit on the forward caps.
            run=a+RIGHT*(s*.234)+UP*.098
            tube('Regulator hose',[run+FRONT*z+UP*(.057*cos(2*z)) for z in
                 (-1.15,-1,-.7,-.28,.1,.48,.87,1.1)],.033,DARK,sides=8)
            for k in (-.9,-.35,.18,.73):
                coil('Compression strap',a+FRONT*k,FRONT,.281,.018,STEEL,steps=32)
            nose=a+FRONT*1.36
            rod('Intake body',nose-FRONT*.113,nose+FRONT*.196,.16,IRON,r2=.128,sides=20)
            coil('Intake lip',nose+FRONT*.197,FRONT,.129,.028,BRASS,steps=28)
            for k in range(-2,3):
                q=nose+FRONT*.207+UP*k*.037
                rod('Intake vane',q-RIGHT*.103,q+RIGHT*.103,.011,STEEL,sides=6)
        r=p+RIGHT*1.07*s+V(0,.69,-.18)
        rod('Dish axle',p,r,.075,BRASS)
        axis=V(.522*s,.78,-.48).normalized()
        x,y,z=axis_frame(axis)
        for j in range(12):
            t=tau*j/12
            ray=x*cos(t)+y*sin(t)
            tube('Sonar spoke',[r+ray*(k*.097)+z*(k*k*.009) for k in range(7)],
                 [.031,.025,.024,.021,.017,.016,.015],STEEL,4,8)
        for j in (2,4,6):
            coil('Array rim',r+z*(j*j*.009),axis,j*.097,.016,BRASS)
        rod('Transducer',r,r+axis*.62,.027,STEEL)
        orb('Ceramic tip',r+axis*.591,(.083,.083,.083),GOLD)
        # The sampling claws stay folded inside the silhouette of the pontoons.
        pivot=p+V(.85*s,-.61,-.35)
        elbow=p+V(1.45*s,-1.08,-.67)
        wrist=p+V(.84*s,-1.21,-1.27)
        for j,(q,r) in enumerate(((pivot,elbow),(elbow,wrist))):
            rod('Hydraulic sleeve',q,q.lerp(r,.66),.099,OXIDE,sides=16)
            rod('Oil-polished piston',q.lerp(r,.56),r,.052,STEEL,sides=14)
            coil('Actuator seal',q.lerp(r,.62),r-q,.104,.022,GOLD,steps=24)
            rod('Shoulder clevis',q-FRONT*.128,q+FRONT*.128,.133,IRON,sides=16)
            rod('Clevis boss',q+FRONT*.128,q+FRONT*.158,.077,BRASS,sides=8)
        orb('Wrist',wrist,(.122,.112,.113),BRASS)
        for j in (-1,1):
            tube('Sample tongs',[wrist,wrist+V(j*.126,.006,-.153),wrist+V(j*.115,-.055,-.303),
                wrist+V(j*.046,-.041,-.379)],[.054,.041,.028,.019],STEEL,sides=9)
        tube('Flexible coupling',[pivot+UP*.09,elbow+UP*.21,elbow+RIGHT*s*.086,
             elbow-UP*.129,wrist-UP*.047],.025,DARK,sides=9)
        q=V(.4+s*.62,1.87,2.29)
        rod('Headlight',q-FRONT*.24,q+FRONT*.072,.169,IRON,sides=24)
        coil('Lamp hood',q+FRONT*.11,FRONT,.165,.041,GOLD)
        orb('Halogen',q+FRONT*.105,(.158,.158,.076),HOT,5,sides=20)
    orb('Survey nacelle',p,(.914,.864,1.15),'376868',4,sides=56,rings=30)
    for k in (-.38,.28,.55):
        coil('Pressure rib',p+FRONT*k,FRONT,.909-.359*k*k,.055,BRASS,steps=56)
    lens=p+FRONT*.90+UP*.124
    orb('Observation dome',lens,(.578,.567,.452),'144058',4,sides=48,rings=22)
    coil('Lens gasket',lens,FRONT,.589,.069,IRON,steps=64)
    coil('Glass keeper',lens+FRONT*.111,FRONT,.57,.04,GOLD,steps=64)
    for k in range(16):
        a=k*tau/16
        q=lens+V(.583*cos(a),.583*sin(a),-.15)
        rod('Flange nut',q,q+FRONT*.052,.025,STEEL,sides=6)
    for s in (-1,1):
        tube('Dome guard',[lens+V(.58*sin(t*pi/24),.17*s,-.45*cos(t*pi/24))
                           for t in range(-12,13)],.017,BRASS,sides=8)
    lamp=V(.4,4.31,3)
    rod('Emergency mast',p+UP*.53,lamp,.079,STEEL,r2=.041)
    for s in (-1,1):
        rod('Antenna stay',p+RIGHT*s*.61+UP*.54,lamp-UP*.27,.021,OXIDE)
    coil('Hazard shroud',lamp-UP*.089,UP,.122,.035,IRON)
    orb('Warning beacon',lamp,(.118,.173,.118),HOT,5)

def build(i):
    (north,bell,blackwater,research)[i-48]()
