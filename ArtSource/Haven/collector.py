"""The collector fleet. Build through harbor.py --collectors in a clean Blender 5.3 process.
Coordinates match the launch helm. +Y is the bow, +Z is up. Copper, shell, glass
and enamel use the same FleetLacquer atlas remap as the larger fishing vessels.
"""
from math import cos,sin,pi,tau,sqrt
from build import X,Y,Z,V,beam,tube,hoop,post,sweep

cedar,oak,paint,tar,iron,brass,red,canvas,rubber,cord,glass,teal,light=0,1,2,3,4,7,9,10,11,12,13,14,15

def stations(n):
    return [j/n for j in range(n+1)]

def turned(p,axis,pairs,c,n=16,solid=False):
    p=V(p)
    tube([p+axis*z for z,r in pairs],[r for z,r in pairs],c,n,solid)

def cap(p,r,c=brass):
    turned(p,Z,[(0,r),(.28*r,r),(.59*r,.74*r),(.76*r,.28*r)],c,10)

def line(points,w,c,n=7):
    tube(points,w,c,n)

def rope(a,b,drop,w=.014,c=cord):
    line([a.lerp(b,t)-Z*(4*t*(1-t)*drop) for t in stations(11)],w,c,6)

def arc(p,w,l,r,z):
    # Continuous rounded rectangle cross section. Preserve the straight window runs.
    q=[]
    for j in range(4):
        x=w-r if j in (0,3) else r-w
        y=l-r if j<2 else r-l
        for i in range(7):
            a=(j+i/6)*pi/2
            q.append(p+V((x+r*cos(a),y+r*sin(a),z)))
    return q

def molding(p,w,l,r,h,c,solid=False,slope=0):
    # Planed edge, two eased chamfers, a straight body and a small overhang.
    e=min(h*.27,r*.26,.041)
    paths=[]
    for z,o in ((0,-e),(.31*e,-.27*e),(e,0),(h-e,0),(h-.31*e,-.27*e),(h,-e)):
        t=slope*z/h
        paths.append(arc(p,w+o+t,l+o+t,r+o,z))
    sweep(paths,c,solid,True)

def cabin(p,w,l,h,base,levels,sub=False):
    for floor in range(levels):
        r=min(w*.63,.39)
        molding(p,w+.075,l+.075,r,.082,rubber)
        molding(p+Z*.055,w+.054,l+.054,r,.056,brass)
        molding(p+Z*.077,w,l,r,h*.48,base,True,-.044)
        inset=p+Z*(h*.48)
        molding(inset,w-.027,l-.027,r,h*.43,glass,False,.046)
        molding(inset-Z*.017,w+.018,l+.018,r,.048,oak)
        roof=p+Z*(h*.89)
        molding(roof,w+.086,l+.086,r,.079,brass)
        molding(roof+Z*.06,w+.115,l+.115,r,.084,tar)
        molding(roof+Z*.132,w+.068,l+.068,r,.045,base)
        for side in (-1,1):
            # Curved corners, upright windshield frames and recessed brass catches.
            for j in range(5):
                t=(l-r)*(j/2-1)
                beam(inset+V(((w-.027)*side,t,0)),roof+V(((w+.018)*side,t,0)),.044,.058,brass,False)
            for j in range(3):
                t=(w-r)*(j-1)
                beam(inset+V((t,(l-.027)*side,0)),roof+V((t,(l+.018)*side,0)),.044,.058,cedar,False)
            for j in range(3):
                q=p+V(((w-.013)*side,(j-1)*.39,.205))
                turned(q,X*side,[(0,.075),(.044,.086),(.061,.067)],brass,12)
                turned(q+X*side*.06,X*side,[(0,.052),(.008,.047)],rubber,10)
            line([p+V((w*side,y,.135)) for y in (r-l,l-r)],.012,brass)
            # Wing lights under the brim have dark shields and a polished lip.
            lamp=p+V((side*(w+.074),.39*l,h*.89))
            post(lamp,.066,.105,tar,False,14)
            post(lamp+Z*.09,.052,.069,light,False,14)
            cap(lamp+Z*.159,.065)
        p=roof+Z*.171
        l*=.74;w*=.81
    return p

def bridge(kind,base):
    sub=kind==4
    p=V((0,-.42 if not sub else -.58,1.17 if sub else 1.29))
    width=.619 if sub else .814
    length=[1.03,1.02,1.39,1.24,1.06][kind]
    top=cabin(p,width,length,.67 if not sub else .51,base,1 if sub else 2,sub)
    if sub:
        for j,side in enumerate((-1,1)):
            q=top+X*.22*side+Y*(.24-j*.41)
            h=.46+j*.32
            turned(q,Z,[(0,.113),(.06,.127),(.14,.079),(.89*h,.061)],rubber)
            bend=[q+Z*(h-.105+.128*sin(t*pi/2))+Y*(.128-.128*cos(t*pi/2)) for t in stations(9)]
            line(bend,.072,brass,14)
            turned(bend[-1],Y,[(0,.074),(.088,.109),(.137,.098)],rubber)
            turned(bend[-1]+Y*.135,Y,[(0,.078),(.024,.071),(.034,.024)],glass)
        q=top-Y*.48
        turned(q,Z,[(0,.253),(.037,.254),(.084,.211),(.111,.117)],brass,20)
        hoop(q+Z*.197,X*.102,Y*.102,.016,red)
        post(q+Z*.08,.024,.12,tar,False)
        return
    if kind==0:
        q=top-Y*.39
        turned(q,Z,[(0,.205),(.065,.249),(.151,.192),(.535,.155)],cedar)
        turned(q+Z*.46,Z,[(0,.17),(.021,.183),(.096,.18),(.131,.203)],brass)
        turned(q+Z*.574,Z,[(0,.208),(.083,.228),(.095,.21)],tar)
        for j in range(4):
            t=top+V((-.34+j*.216,.36,0))
            post(t,.02,.18,brass,False)
            turned(t+Z*.158,Y,[(-.113,.024),(.011,.042),(.13+j*.053,.094)],brass,12)
    elif kind==2:
        q=top+Y*.25
        turned(q,Z,[(0,.19),(.08,.21),(.14,.085),(.74,.062)],rubber)
        q+=Z*.79
        orient=V((.57,.74,.33)).normalized()
        axis=orient.cross(Z).normalized()
        cross=orient.cross(axis)
        turned(q,orient,[(-.18,.063),(-.098,.27),(.015,.45),(.065,.484)],teal,32)
        hoop(q+orient*.066,axis*.492,cross*.492,.025,brass,36)
        for j in range(8):
            d=axis*cos(tau*j/8)+cross*sin(tau*j/8)
            line([q+orient*(-.104+.89*r*r)+d*r for r in [.08,.24,.4,.48]],.013,brass)
        turned(q,orient,[(0,.033),(.271,.027),(.31,.067)],rubber)
        cap(q+orient*.32,.043,light)
    else:
        for side in (-1,1):
            q=top+V((side*.29,-.45,0))
            turned(q,Z,[(0,.161),(.106,.183),(.227,.151),(.568,.142)],tar)
            for z in [.21,.28,.512]:post(q+Z*z,.16,.04,red,False,16)
            turned(q+Z*.569,V((0,-.937,.348)).normalized(),[(0,.113),(.18,.146),(.28,.145)],rubber)
        for j in range(5):
            q=top+V(((j-2)*.23,.536,.1))
            post(q-Z*.1,.024,.14,iron,False)
            turned(q,Y,[(-.06,.05),(0,.104),(.064,.092)],brass,12)
            turned(q,Y,[(.062,.081),(.084,.072)],light,12)
    # VHF aerial, stays and masthead lantern
    foot=top-Y*(length*.56)
    post(foot,.03,.96,iron,False)
    post(foot+Z*.88,.041,.07,brass,False)
    cap(foot+Z*.96,.044,light)
    for sign in (-1,1):
        rope(foot+V((width*.46*sign,.068,0)),foot+Z*.79,.045,.008,rubber)

def square_rig():
    mast=Z*1.28
    turned(mast,Z,[(0,.158),(.24,.132),(3.32,.091),(5.89,.047)],cedar,18,True)
    for j in range(2):
        h=2.34+j*1.95
        w=1.74-j*.32
        for z in [h+.07,h+1.75]:
            turned(Z*z,X,[(-w-.15,.033),(-w+.055,.051),(0,.072),(w-.055,.051),(w+.15,.033)],oak,12)
            post(Z*z,.116,.061,brass,False,12)
        # Individual broadcloth gores, stitched around the curve of the sail.
        def sail(x,t):
            return V((x*w*(.94+.06*t),.059+.52*sin(pi*t)*(1-.3*x*x)+.026*sin(5*pi*x),
                h+1.76*t+.175*x*x*(1-t)-.078*(1-x*x)*(1-t)))
        for g in range(10):
            left=g*.2-1
            rings=[]
            for t in stations(14):
                a,b=sail(left,t),sail(left+.2,t)
                rings.append([a,b,b+Y*.026,a+Y*.026])
            sweep(rings,canvas if j else red,False,True)
            line([sail(left,t)+Y*.032 for t in stations(14)],.008,oak)
        for s in (-1,1):
            line([sail(s,t)+Y*.028 for t in stations(14)],.025,cord)
            rope(X*w*s+Z*(h+1.78),V((s*.77,-2.36,1.41)),.133,.019)
    turned(Z*6.19,Z,[(0,.175),(.17,.452),(.28,.451)],cedar,24)
    hoop(Z*6.47,X*.453,Y*.453,.028,brass,24)
    for s in (-1,1):
        for y in [-.52,.04,.59]:
            rope(V((1.1*s,y,1.38)),Z*6.2,.027,.014,rubber)
        for t in stations(12)[1:-1]:
            a=V((1.1*s,-.52,1.38)).lerp(Z*6.19,t)
            line([a,a+Y*1.11*(1-t)],.012,cord)
    for i in range(2):
        h=6.84+i*.24
        line([V((.055*sin(t*5),-t*.78,h+.063*sin(t*6))) for t in stations(10)],.011,brass)
    sweep([[V((.055*sin(t*5)+d,-t*.78,6.84+.063*sin(t*6)+z)) for d,z in [(0,0),(0,.24),(.019,.24),(.019,0)]] for t in stations(10)],red,False)
    cap(Z*7.17,.089)

def breadth(y):
    # Rounded stern, full amidships and a fine stem with a flared gunwale.
    t=(y+.11)/(3.83 if y<-.11 else 4.0)
    return .05+1.199*max(.0003,1-abs(t)**(2.92 if y>-.11 else 3.8))**(.7 if y>-.11 else .59)

def outer(y):
    return .034*y*y+.014*y

def gunwale(s,y):
    return V((s*breadth(y),y,1.05+outer(y)))

def plank_hull(kind,color):
    ys=[-3.92+7.781*t for t in stations(54)]
    def ring(y):
        w=breadth(y)
        points=[]
        # A shallow U in section, hollow on top, with thickness under the rail.
        for t in stations(22):
            a=t*pi
            points.append(V((-w*cos(a),y,1+outer(y)-1.69*sin(a)**.726)))
        for t in stations(18):
            a=t*pi
            points.append(V(((w*.857)*cos(a),y,1+outer(y)-1.47*sin(a)**.744)))
        return points
    sweep([ring(y) for y in ys],color,True,True)
    for side in (-1,1):
        for dz,r,mat in [(0,.071,oak),(-.087,.026,brass),(-.32,.037,rubber),(-.365,.013,brass),(-.91,.022,tar)]:
            k=sqrt(1-(max(0,(-dz-.05)/1.69))**(2/.726))
            line([V((side*(breadth(y)*k+.005),y,1.05+outer(y)+dz)) for y in ys],r,mat,9)
        for j in range(18):
            y=-3.36+.393*j
            t=gunwale(side,y)
            if j%2==0:
                post(t,.028,.36,brass,False)
                cap(t+Z*.36,.045)
                if j<16:rope(t+Z*.308,gunwale(side,y+.786)+Z*.308,.072,.013)
            # Cast diamond cleats below the handrail.
            turned(t-Z*.18,X*side,[(-.033,.031),(.016,.042),(.028,.036)],brass,8)
        for j in range(6):
            y=-2.06+.801*j
            port=V((side*(breadth(y)*.948),y,.48+outer(y)))
            normal=V((side,.086*y,0)).normalized()
            across=normal.cross(Z)
            turned(port,normal,[(-.059,.146),(.013,.188),(.044,.175),(.053,.167)],brass,22)
            turned(port,normal,[(.05,.142),(.078,.128),(.085,.078)],glass,20)
            hoop(port+normal*.077,across*.128,Z*.128,.013,rubber,22)
            for i in range(6):
                t=port+normal*.056+(across*sin(i*tau/6)+Z*cos(i*tau/6))*.154
                turned(t,normal,[(0,.011),(.013,.008)],oak,6)
        # Bevelled stanchions under the walkway and rub blocks.
        for j in (-2.62,-1.47,1.58,2.51):
            t=gunwale(side,j)
            q=t+X*side*.075
            rope(t+Z*.161,q-Z*.32,.024,.022)
            turned(q-Z*.84,Z,[(0,.035),(.064,.083),(.14,.089),(.47,.088),(.535,.036)],tar,12)
            for z in [.134,.43]:post(q+Z*(z-.84),.093,.036,oak,False,12)
    # Trim the plank ends to the deck rather than piercing the stem.
    for i in range(-5,6):
        x=i*.189
        path=[y for y in ys if breadth(y)>abs(x)+.094]
        if len(path)<2:continue
        beam((x,path[0],1.222),(x,path[-1],1.222),.183,.089,oak if i%2 else cedar,False)
    for sy in [-1,1]:
        p=V((0,sy*2.38,1.254))
        turned(p,Z,[(0,.29),(.079,.29),(.119,.176),(.27,.174),(.326,.245),(.381,.24)],rubber,18)
        for j in range(4):hoop(p+Z*(.136+j*.036),X*.172,Y*.172,.019,cord,18)
        cap(p+Z*.377,.16)
        for side in (-1,1):
            rope(p+Z*.22,gunwale(side,sy*2.78)+Z*.14,.072,.023)
    if kind==3:
        for s in (-1,1):
            def jaw(t):
                return V((s*1.37*(1-t**1.55),1.7+2.45*t,.51+.33*t*t))
            segments=[]
            for t in stations(18):
                p=jaw(t)
                segments.append([p+X*(s*x)+Z*z for x,z in [(-.09,-.276),(.032,-.42),(.092,-.367),(.044,.316),(-.074,.296)]])
            sweep(segments,iron,False,True)
            line([jaw(t)+X*s*.04+Z*.32 for t in stations(19)],.042,red)
            for i in range(8):
                p=jaw((i+.36)/8)
                beam(p+V((s*.033,0,-.384)),p+V((s*.092,0,.283)),.04,.048,brass,False)

def submersible():
    # Domed pressure shell with external hoop frames, a stern duct and a copper propeller.
    def rad(y):
        t=abs(y)/3.88
        return .061+1.182*(1-t**2.78)**.71
    ys=[-3.858+7.618*t for t in stations(56)]
    tube([Y*y for y in ys],[rad(y) for y in ys],brass,44,True)
    for y in (-2.55,-1.68,-.63,.47,1.59,2.54):
        r=rad(y)
        hoop(Y*y,X*r,Z*r,.04,rubber,40)
        hoop(Y*(y+.042),X*r,Z*r,.017,oak,40)
        for i in range(10):
            d=Z*cos(tau*i/10)+X*sin(tau*i/10)
            turned(Y*y+d*r,d,[(0,.043),(.054,.031)],cedar,8)
    for side in (-1,1):
        axis=X*side
        for y in [-2.07,-1.14,0,1.07,2.038]:
            p=Y*y+axis*(rad(y)-.039)+Z*.074
            turned(p,axis,[(-.06,.161),(.026,.192),(.083,.164)],rubber,20)
            hoop(p+axis*.076,Y*.161,Z*.161,.028,oak,24)
            turned(p,axis,[(.078,.143),(.12,.126),(.134,.079)],glass,22)
        for level in [-.64,.59]:
            path=[V((side*.87*rad(y),y,level*rad(y)*.83)) for y in ys[4:-4]]
            line(path,.025,cedar)
        sweep([[V((s*side,y-.25*s,z)) for y,z in [(-1.97,.091),(-1.88,.142),(-1.34,.142),(-1.22,.081),(-1.88,.031)]]
               for s in [1,1.77,1.81]],paint,False)
    turned(Y*3.13,Y,[(0,.739),(.088,.752),(.258,.671)],rubber,32)
    turned(Y*3.29,Y,[(.089,.657),(.165,.626),(.311,.526),(.46,.351),(.534,.167),(.551,.054)],glass,32)
    hoop(Y*3.382,X*.67,Z*.67,.039,oak,36)
    for i in range(10):
        t=tau*i/10
        d=X*cos(t)+Z*sin(t)
        turned(d*.653+Y*3.415,Y,[(0,.024),(.047,.021)],light,9)
    hoop(Y*(-3.626),X*.622,Z*.622,.072,rubber,32)
    for j in range(5):
        d=X*cos(tau*j/5)+Z*sin(tau*j/5)
        a=d.cross(Y)
        sweep([[d*r+Y*(-3.67+.14*r)+a*(s*r+.023)+Y*t for s,t in [(-.37,.044),(.19,-.034),(.18,-.076),(-.38,.006)]] for r in [.093,.346,.526]],oak,False)
    turned(Y*(-3.67),-Y,[(0,.169),(.193,.126),(.262,.04)],rubber)

def ship(kind):
    color=[canvas,cedar,paint,red,brass][kind]
    if kind==4:submersible()
    else:plank_hull(kind,color)
    if kind==1:square_rig()
    else:bridge(kind,color)
