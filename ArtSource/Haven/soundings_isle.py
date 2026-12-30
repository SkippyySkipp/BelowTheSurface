"""Kestrel's rear reef and the abandoned mine across the channel.
Unity XYZ metres from the waterline beneath the derrick. The two front
legs and the water between the headlands stay open for diving.
"""
from soundings_tools import *
from mathutils.bvhtree import BVHTree

_R = random.Random(9726)
jitter = _R.uniform
pick = _R.choice
# Cold grey schist with warm inclusions. Timber and iron use different
# Littoral channels so that only cut wood receives the shader's grain.
STONE = ('#777a78', '#5d676b', '#787674', '#69727a', '#666466', '#878681')
WOOD = ('#946342', '#996a47', '#805138', '#875635', '#744831', '#ad7d51')
IRON, RUST, BRASS, PITCH = '#494347', '#7e5339', '#c1934e', '#2b2525'
X, Y, Z = V(1,0,0), V(0,1,0), V(0,0,1)


def rgb(col, k=1):
    return tuple(min(1, k * int(col[i:i+2],16)/255) for i in (1,3,5))


def q(x, y, z):
    """Portal and 91 cm gauge track share a centre line."""
    return V(-25.05+x, y, z)


def coast(name, x, z, rx, rz, rings, seed, kind, n=39):
    """Closed, irregular shoreline. Flared toe meets the underwater skirt."""
    v, f, color = [], [], []
    for k,(h, scale, rough, tint) in enumerate(rings):
        for j in range(n):
            a = tau*j/n
            r = scale*(.955+.024*sin(3*a+seed)+.013*cos(7*a+seed)+.008*sin(13*a+k))
            y = h+rough*(.56*sin(4*a+seed)+.3*cos(7*a-1)+.14*sin(13*a+k))
            v.append(V(x+rx*r*cos(a), y, z+rz*r*sin(a)))
            color.append(rgb(tint,jitter(.95,1.05)))
            if k:
                l = (k-1)*n+j
                t = (k-1)*n+(j+1)%n
                f.append((l,l+n,t+n,t))
    f += [tuple(range(n)),tuple(reversed(range(len(v)-n,len(v))))]
    mesh(name,v,f,color,kind,True)


def slab(pos, r, bank=0, yaw=0, moss=False, tint=None, name='Cleaved slate'):
    """A battered stone prism, irregular shoulders, split planes and chipped cap."""
    cx, cy, cz = pos
    rx, ry, rz = r
    c = tint or pick(STONE)
    verts, faces, colors = [], [], []
    sides = 9
    phase = jitter(-.3,.3)
    path = []
    for i in range(sides):
        a = phase+tau*(i+jitter(-.19,.19))/sides
        s = jitter(.89,1)
        path.append((copysign(abs(cos(a))**.58,cos(a))*s,
                     copysign(abs(sin(a))**.58,sin(a))*s,jitter(-.09,.09)))
    for j,(y,f,k) in enumerate(((-1,.64,.51),(-.59,.96,.78),(.56,1,1),(.91,.83,1.12),(1,.52,1.16))):
        for i,(u,w,h) in enumerate(path):
            radius=f*jitter(.94,1.01)
            p=rotate(V(rx*(u*radius+.062*y),ry*(y+h),rz*w*radius),(0,yaw,bank))
            verts.append(V(cx,cy,cz)+p)
            t = ('#83873c' if j==4 else '#66682f') if moss and j>2 else c
            colors.append(rgb(t,k*jitter(.90,1.07)))
            if j:
                a=(j-1)*sides+i
                b=(j-1)*sides+(i+1)%sides
                faces += [(a,a+sides,b),(b,a+sides,b+sides)]
    faces += [tuple(range(sides)), tuple(reversed(range(len(verts)-sides,len(verts))))]
    mesh(name,verts,faces,colors,1,False,detail=jitter(0,6))


def headland():
    # Shore centre (-24, 5), eight-metre plan. The exposed ochre apron below
    # the right jamb slopes into the water, leaving room to read the rails.
    coast('Tidal sand',-24,5,7.96,7.94,[
        (-2.2,.95,0,'#596667'),(-.75,1,.09,'#998665'),(-.16,.99,.074,'#bca276'),
        (.09,.94,.063,'#dcb782'),(.43,.85,.12,'#efcf94'),(.89,.69,.047,'#f1d39f'),
        (.95,.5,0,'#cfaf7c')],1.1,0,58)
    # Concave portal. Only the back wall and the flanks rise above the sand.
    slab((-24.85,2.57,7.22),(4.85,2.78,2.99),-6,4,True,'#657075')
    slab((-25.4,4.08,5.84),(3.69,2.28,2.49),-8,-7,True)
    slab((-26,5.86,4.22),(2.39,1.29,2.24),-9,-3,True)
    slab((-28.61,2.25,4.02),(2.04,2.56,3.18),15,-9,True)
    slab((-21.06,2.0,4.4),(2.24,2.32,3.65),-20,7,True)
    slab((-20,1.25,6.2),(2.05,1.6,2.76),-18,8,True)
    # Several breaks in the same tilted bed wrap around the tunnel lintel.
    slab(q(-.47,4.86,2.5),(2.68,.52,2.38),-5,1,False,'#4d5558')
    slab(q(-.48,5.28,2.37),(2.74,.54,2.36),-6,1,True)
    slab(q(-.26,5.78,3.1),(1.97,.49,2.25),-6,2,True)
    for side in (-1,1):
        for i in range(5):
            u = (3.18+i*.395)*side
            h = 3.27-i*.64
            slab(q(u,h,.96+i*.17),(1.93-i*.073,.51,1.46),
                 -side*(43-i*1.55),side*9,i in (0,3))
        slab(q(side*2.27,2.09,2.35),(.84,1.34,1.61),-side*12,0,False,'#575359')
    # Successively smaller flakes tumble down the edges of the rock shelves.
    for i in range(35):
        a = tau*i/35
        if 4.13<a<5.36:continue
        r = jitter(.46,1.04)
        d = jitter(5.57,6.54)
        slab((-24+d*cos(a),jitter(.25,.81),5+d*sin(a)),(r,r*jitter(.71,1.41),r*.77),
             jitter(-30,30),jitter(-24,24),i%5==0)
    for x,y,z,h in [(-26.2,7.08,3.3,3.24),(-25.04,6.25,4.76,3.07),
                    (-27.95,4.56,4.15,4.63),(-23.28,5.24,4.49,3.72),
                    (-21.97,4.18,5.86,2.91),(-23.7,4.48,7.47,4.97),
                    (-25.5,5.04,7.33,3.64),(-28.12,3.07,7.55,3.72),
                    (-20.42,2.94,4.76,2.45),(-20.03,2.31,6.34,2.37)]:
        fir('Windward pine',V(x,y,z),h,seed=_R.randint(1,998))


def rear_reef():
    coast('Kestrel ledge',0,5.64,7.25,3.71,[
        (-2.28,.92,0,'#445159'),(-.7,1,.22,'#465457'),(.28,.96,.21,'#6c7479'),
        (1.18,.84,.26,'#7b796d'),(1.86,.58,.37,'#687039')],3.7,1)
    for side in (-1,1):
        slab((side*4.97,.68,5.23),(1.97,1.47,1.92),side*8,4,True)
        slab((side*3.71,1.39,6.41),(1.71,1.04,1.84),-side*21,7,True)
        for j in range(6):
            slab((side*(1.04+j*.87),.51+.081*j,3.2+.16*j),(1.18,.54,.82),
                 side*(19+j*2.03),-side*4,j%3==0)
    slab((.76,1.95,6.61),(2.4,.93,1.69),-7,12,True)
    for j in range(36):
        a=tau*j/36
        s=jitter(.26,.61)
        slab((6.53*cos(a),jitter(-.05,.46),5.68+3.11*sin(a)),(s,s*1.2,s),jitter(-30,30),jitter(-25,25))
    for j in range(22):
        a=tau*j/22
        x,z=3.3*cos(a),6.3+1.4*sin(a)
        tuft('Salt sedge',V(x,1.47+.53*(1-abs(x)/3.3),z),jitter(.46,.87),seed=200+j)


def pin(p,r=.037,axis=-Z,metal=IRON):
    rod('Square nail',p-axis*.02,p+axis*.034,r,metal,sides=6)


def portal():
    box('Shaft shadow',q(0,2.57,3.78),(3.86,3.31,.26),'#100f16',1,.01)
    box('Shaft floor',q(0,.96,2),(3.72,.15,3.72),'#493b33')
    for i in range(11):
        box('Lagging',q((i-5)*.32,4.27,2.41),(.313,.21,3.51),rgb(pick(WOOD),.51))
    for s in (-1,1):
        for i in range(10):
            x=s*jitter(1.66,1.78)
            z=.69+i*.324
            bar('Split shoring',q(x,1,z),q(x*.92,4.35,z),.356,.19,
                rgb(pick(WOOD),.52-i*.03),face=X)
    for i,z in enumerate((.58,1.94,3.33)):
        k=(1,.68,.39)[i]
        box('Crown timber',q(0,4.18,z-.052),(4.1,.475,.48),rgb('#a7734c',k),8,.047,(0,0,-1.5))
        for s in (-1,1):
            bar('Battered jamb',q(1.59*s,.72,z),q(1.4*s,4.45,z),.38,.43,rgb('#8b5937',k),8,.044,Z)
            bar('Haunch',q(1.426*s,3.03,z),q(.70*s,4.05,z),.22,.22,rgb('#b48057',k),8,.023,Z)
            if i: continue
            y=4.17-.035*s
            box('Oxide strap',q(s*1.414,y,.265),(.414,.76,.071),RUST,4,.014,(0,0,3*s))
            for dx in (-.119,.119):
                for dy in (-.275,-.065,.25):
                    pin(q(s*1.414+dx,y+dy,.228))
            for j in range(5):
                h=jitter(1.1,2.94)
                w=jitter(-.13,.13)
                tube('Split grain',[q(s*(1.59-.05*(h+t-.72))+w+.011*sin(t*7),h+t,.363)
                    for t in (0,.18,.35,.61,.88)],[.001,.008,.012,.009,.001],'#563926',8,5)
    box('Lantern bracket',q(-1.42,3.83,.279),(.16,.24,.082),IRON,4)
    tube('Bent hook',[q(-1.42,y,z) for y,z in ((3.83,.25),(3.998,.147),(4.04,.053),
        (4.035,-.015),(4.01,-.05),(3.95,-.05))],.027,'#765534',4,9)
    # Roots follow the seam over the timber cap, ending in forked tendrils.
    for i,pts in enumerate([
        [(-1.12,6.95,3.32),(-1.2,6.81,2.49),(-.91,6.52,1.82),(-1,6.31,.94),(-.63,5.98,.46),
         (-.45,5.85,.13),(.14,5.75,-.052),(.51,5.52,-.088),(.64,5.17,-.055),(.75,4.91,-.13),
         (1.03,4.67,-.14),(1.17,4.34,-.098),(1.24,4.18,.04)],
        [(-1,6.49,1.43),(-1.72,6.22,.92),(-1.9,5.97,.35),(-1.81,5.81,.046),
         (-1.56,5.43,-.12),(-1.63,5.08,-.13),(-1.56,4.76,-.05),(-1.49,4.53,.11)],
        [(-.63,6,.48),(.16,5.89,.52),(.86,5.76,.35),(1.25,5.51,.16),(1.34,5.29,.1),
         (1.64,5.12,.09),(1.88,4.83,.14),(1.96,4.52,.08),(2.28,4.28,-.029),(2.4,3.93,-.03)]
    ]):
        pp=[q(x,y,z+(.37 if y<5.6 else .125)) for x,y,z in pts]
        rr=[(.236-.04*i)*(1-j/(len(pp)-.92))**.83 for j in range(len(pp))]
        tube('Pine buttress',pp,rr,'#765139',8,10)
        tube('Root ridge',[p-Z*.86*r+X*.31*r*sin(n*1.6) for n,(p,r) in enumerate(zip(pp,rr))],
             [.33*r for r in rr],'#916341',8,6)
        for j in range(len(pp)-5,len(pp)-1,2):
            p=pp[j]
            d=pick((-1,1))
            tube('Root fibres',[p,p+V(.16*d,-.15,-.084),p+V(.21*d,-.37,-.07),
                p+V(.33*d,-.55,-.045),p+V(.34*d,-.67,-.02)],[.066,.038,.026,.014,.001],'#744930',8,6)



def jetty():
    for s in (-1,1):
        box('Stringer',q(.97*s,.84,-2.27),(.21,.28,5.27),'#65462e')
        for i,z in enumerate((-.78,-2.72,-4.76)):
            x=1.237*s
            h=1.44 if i!=1 else 1.19
            tube('Oak pile',[q(x,y,z) for y in (-1.6,-.18,.18,.33,h)],
                 [.152,.18,.173,.168,.158],['#392f23','#423323','#473524','#72492e','#a7764a'],8,12)
            rod('Pile cap',q(x,h-.049,z),q(x,h+.022,z),.167,BRASS,4,.154,12)
            rod('End grain',q(x,h+.02,z),q(x,h+.03,z),.124,WOOD[0],8,sides=12)
            for j in range(22):
                a=2.4*j
                axis=V(cos(a),jitter(.04,.57),sin(a))
                c=q(x,jitter(.028,.25),z)+axis*.154
                r=jitter(.013,.043)
                rod('Limpet',c,c+axis*.042,r,pick(('#cfbd87','#99875a','#ece0a5')),4,r*.41,5)
            if i:
                for j in (0,1):
                    bar('Diagonal bracing',q(x-s*(.052+j*.11),.03+.79*j,z),
                        q(x-s*(.052+j*.11),.82-.79*j,z+1.98),.136,.109,'#795237',8,.018,X)
        bar('Cross buck',q(s*1.23,-.01,-4.72+s*.064),q(-1.22*s,.8,-4.72+s*.064),
            .157,.118,'#9a673e',8,.016,Z)
        box('Dock strap',q(s*1.18,.918,-4.994),(.228,.296,.062),RUST,4,.018)
        for y in (.83,1.006):pin(q(s*1.18,y,-5.028),.044,-Z,BRASS)
    for i in range(23):
        z=-4.855+i*.239
        box('Pier plank',q(0,.978+jitter(-.009,.005),z),(jitter(2.7,2.86),.147,.233),
            pick(WOOD),8,.014,(0,jitter(-.32,.32),0))
        if i%2:
            for s in (-1,1):pin(q(.949*s,1.037,z),.022,Y)
    # A slack length of hawser sags outside the seaward piling.
    for i in range(3):
        coil('Hemp wrap',q(-1.237,1.089+.059*i,-4.76),Y,.174,.032,'#c39662',4,18,6)
        rope=[q(x,y,z+.08*i) for x,y,z in ((-1.13,1.134,-4.62),(-1.12,1.1,-4.18),
            (-1.31,1.1,-3.95),(-1.445,1.052,-3.84),(-1.49,.85,-3.81),
            (-1.51,.59-i*.082,-3.69),(-1.515,.51-i*.08,-3.52),(-1.489,.63-i*.085,-3.35),
            (-1.458,.99,-3.28),(-1.39,1.087,-3.21),(-1.17,1.118,-3.19))]
        tube('Hemp coil',rope,.037,'#bd925d',4,7)
    for i in range(17):
        z=-4.62+.502*i
        box('Sleeper',q(0,1.087,z),(1.35,.08,.159),pick(('#60402c','#634531','#77482d')),8,.012)
        for s in (-1,1):pin(q(.543*s,1.117,z),.025,Y)
    for s in (-1,1):
        for y,w,t,k in ((1.142,.128,.031,RUST),(1.181,.046,.084,IRON),(1.23,.081,.044,'#aa886d')):
            box('Rail',q(.455*s,y,-.56),(w,t,8.34),k,4,.008)


def wagon():
    # Flanged wheels, through axles and a tapered, iron strapped hopper.
    z=.83
    for w in (z-.47,z+.47):
        rod('Axle',q(-.633,1.421,w),q(.633,1.421,w),.055,IRON)
        for s in (-1,1):
            p=q(s*.455,1.421,w)
            rod('Wheel',p-.055*X,p+.055*X,.169,IRON,4,sides=18)
            rod('Flange',p-.06*s*X,p-.04*s*X,.195,PITCH,4,sides=18)
            coil('Oxidised rim',p+.055*s*X,X,.148,.021,RUST,4,20,6)
            rod('Hub',p,p+s*.137*X,.078,RUST,4,.057,9)
    box('Trolley frame',q(0,1.616,z),(1.198,.149,1.56),'#5c3925')
    for s in (-1,1):
        for i in range(4):
            y=1.739+i*.144
            w=.5+i*.031
            box('Cart end',q(0,y,z+s*(w+.146)),(w*2,.144,.085),pick(WOOD),8,.008,(12*s,0,0))
            box('Cart side',q(s*w,y,z),(.09,.144,w*2+.336),pick(WOOD),8,.009,(0,0,-12*s))
        box('Hopper rim',q(0,2.274,z+s*.767),(1.389,.076,.103),IRON,4,.016)
        box('Hopper rim',q(s*.625,2.274,z),(.098,.076,1.5),IRON,4,.015)
        for t in (-1,1):
            bar('Strap',q(.512*s,1.661,z+t*.478),q(.655*s,2.27,z+t*.478),.093,.043,RUST,4,.008,X)
            bar('Strap',q(.406*s,1.661,z+t*.658),q(.406*s,2.27,z+t*.793),.094,.052,RUST,4,.007,Z)
            pin(q(.406*s,2.18,z+t*.798),.021,t*Z)
            pin(q(.406*s,1.771,z+t*.707),.021,t*Z)
    box('Black ore',q(0,2,z),(1.08,.261,1.3),'#3a3739',1)
    for i in range(12):
        slab(q(jitter(-.37,.37),2.12+jitter(-.04,.075),z+jitter(-.41,.41)),(.178,.14,.192),jitter(-40,40),tint='#494047')
    coil('Tow eye',q(0,1.607,z-.832),Z,.092,.028,'#a87d48',4,15,6)



def freight():
    for j in range(6):
        z=-.789+j*.232
        box('Loading apron',q(2.275,.964,z),(1.93,.159,.223),pick(WOOD),8,.017)
    box('Apron bearers',q(2.32,.767,-.689),(1.79,.271,.266),WOOD[2])
    for x in (1.6,3.02):
        rod('Crib',q(x,-.37,-.69),q(x,.781,-.69),.107,'#694432',8)
    c=q(1.855,1.043,-.1)
    tube('Coopered keg',[c+Y*h for h in (0,.1,.42,.75,.881)],
         [.285,.313,.357,.317,.279],'#955e35',8,16)
    for i in range(16):
        a=tau*i/16
        ray=V(cos(a),0,sin(a))
        tube('Stave joint',[c+Y*h+ray*r for h,r in ((0,.285),(.1,.313),(.42,.357),(.75,.317),(.881,.279))],
            .007,'#5f3d2b',8,4)
    for y,r in ((.061,.301),(.262,.338),(.696,.326),(.827,.299)):
        rod('Keg hoop',c+Y*(y-.035),c+Y*(y+.035),r+.018,IRON,4,sides=16)
        coil('Hoop bead',c+Y*(y+.031),Y,r+.016,.008,'#978265',4,16,4)
    rod('Bung',c+.88*Y+.07*X,c+.895*Y+.07*X,.044,WOOD[4],8)
    c=q(2.579,1.357,-.34)
    box('Crate',c,(.614,.619,.617),'#6c422c')
    for i in range(6):
        box('Crate stave',c+V((i-2.5)*.099,0,-.308),(.093,.6,.033),pick(WOOD),8,.006)
    for s in (-1,1):
        for j in (-1,1):
            box('Crate corner',c+V(.289*s,0,.29*j),(.089,.65,.09),WOOD[5],8,.008)
        for y in (-.272,.272):
            box('Crate edge',c+V(0,y,.325*s),(.639,.08,.055),WOOD[5],8,.006)
        bar('Crate brace',c+V(.237*s,-.23,-.346),c+V(-.237*s,.23,-.346),
            .071,.034,WOOD[1],8,.007,Z)


def bracken(p,h):
    verts,faces,colors=[],[],[]
    for j in range(8):
        a=j*2.4+jitter(-.31,.31)
        r=V(cos(a),0,sin(a))
        tangent=V(-sin(a),0,cos(a))
        lean=jitter(.58,1.17)
        def pt(t):
            return p+h*(Y*(1.55*t-lean*t*t)+r*t*lean*.74)
        for i in range(7):
            t=i*.116
            k=len(verts)
            verts.extend([pt(t)-tangent*h*.019,pt(t)+tangent*h*.019])
            colors.extend(('#677032','#999d4a'))
            if i:faces.append((k-2,k-1,k+1,k))
        for i in range(6):
            t=.19+i*.116
            for s in (-1,1):
                k=len(verts)
                v=tangent*s*h*.168*(1-t*.65)
                verts.extend([pt(t),pt(t+.061)+v*.68+Y*h*.047,pt(t+.182)+v,pt(t+.149)])
                colors.extend(('#697b2e','#8e993d','#abac46','#6e7723'))
                faces.append((k,k+1,k+2,k+3))
    mesh('Brake fern',verts,faces,colors,2,True,.14)


def tide_line(existing):
    # Probe the crags so tufts and small stones follow individual ledges.
    vv,ff=[],[]
    for ob in tuple(bpy.context.scene.objects):
        if ob in existing or ob.get('surface') not in (0,1):continue
        k=len(vv)
        vv.extend(V(v.co.x,v.co.z,-v.co.y) for v in ob.data.vertices)
        ff.extend(tuple(k+j for j in f.vertices) for f in ob.data.polygons)
    cliff=BVHTree.FromPolygons(vv,ff)
    def top(x,z):
        return cliff.ray_cast(V(x,15,z),-Y)[0]
    for n in range(56):
        x=pick((-1,1))*jitter(1.71,4.31)
        z=jitter(-1.2,.85)
        p=top(x-25.05,z)
        if p is None or (x>0 and x<3.18 and z<.57):continue
        s=jitter(.134,.54) if p.y<1.3 else jitter(.126,.26)
        stone('Scree',p,(s,s*jitter(.7,1.34),s*.851),pick(STONE),(0,jitter(-55,55),jitter(-23,23)))
    for j in range(41):
        x=jitter(-21.81,-18.71)
        z=jitter(-1.19,1.94)
        p=top(x,z)
        if p is None or p.y<.12 or p.y>1.27:continue
        r=jitter(.043,.191)
        slab(p,(r,r*.69,r*.64),jitter(-24,26),jitter(-37,39))
    for i in range(2):
        p=top(-20.688+.22*i,-.49+.12*i)
        tube('Bleached branch',[p+V(x,y,z) for x,y,z in ((-.85,.114,.27),(-.64,.116,.18),
            (0,.051,.016),(.436,.032,.081),(.685,.008,.16))],[.018,.054,.087,.071,.041],
            '#aa764b',8,7)
    for j in range(93):
        if j<58:
            x=-25.05+jitter(-2.91,3.72)
            z=jitter(.032,1.372)
            if z<.412 and abs(x+25.05)<1.83:continue
        elif j<79:
            x=-24+jitter(-5.1,5.88)
            z=jitter(2.47,8.09)
        else:
            x=jitter(-4.2,4.2)
            z=jitter(3.58,5.97)
        p=top(x,z)
        if p is None or p.y<1.4 or p.y>7.1:continue
        bracken(p-.046*Y,jitter(.36,.71))
        if j%4==1:tuft('Lime sedge',p,jitter(.33,.59),seed=j+715)
    for j in range(33):
        x=jitter(-29.5,-20.3) if j<20 else jitter(-5.85,5.85)
        z=0 if j<20 else 3.51
        p=top(x,z+jitter(.18,.81))
        if p is None or p.y<1.34 or (abs(x+25.05)<1.95 and p.y<4.65):continue
        s=jitter(.16,.37)
        stone('Weathered edge',p,(s,s*.64,s*.83),pick(STONE),(0,jitter(-25,41),jitter(-44,55)))
    for x,y,z,r in [(-2.6,.14,-1.48,.97),(-3.28,.87,-.51,.73),(-2.33,.91,-.34,.827),
                    (-3.9,.033,-1.03,.78),(-1.89,.21,-1.83,.58),(-3.3,.29,-1.03,.84),
                    (3.79,.95,.28,.64),(3.46,1.81,.69,.76),(4.84,.69,.39,.78),
                    (5.39,1.27,1.47,.94),(6.45,.68,2.34,1.02),(6.95,.31,1.87,.75)]:
        stone('Rockfall',q(x,y,z),(r,r*1.16,r*.96),pick(STONE),(0,jitter(-45,45),-18))
        for i in range(5):
            p=q(x+jitter(-.62,.62)*r,y+r*jitter(-.02,.58),z-r*.78)
            s=jitter(.126,.452)*r
            slab(p,(s,s*1.37,s*.958),jitter(-40,40),jitter(-76,79))
    for j in range(28):
        x,z=pick(((-19.66,3.3),(-23.89,1.26),(-26.79,.72),(-29.54,2.86),(2.66,4.4)))
        p=top(x+jitter(-1.01,1.14),z+jitter(-.43,1.17))
        if p is None or p.y<1.53:continue
        bracken(p-.045*Y,jitter(.43,.77))


def trim_shore(existing):
    # Keep the toes of the tilted beds inside the shared collision cylinder.
    # Run before the jetty, which has its own narrow landing envelope.
    for ob in tuple(bpy.context.scene.objects):
        if ob in existing or ob.get('surface') not in (0,1):continue
        if ob.data.vertices[0].co.x>-11:continue
        # Scale whole rocks to avoid coincident planes on the outer arc.
        extent=max(hypot(v.co.x+24,v.co.y+5) for v in ob.data.vertices)
        if extent<=7.96:continue
        scale=7.96/extent
        for v in ob.data.vertices:
            v.co.x=(v.co.x+24)*scale-24
            v.co.y=(v.co.y+5)*scale-5
        ob.data.update()



def build(id):
    _R.seed(9726)
    existing=set(bpy.context.scene.objects)
    headland()
    rear_reef()
    tide_line(existing)
    trim_shore(existing)
    portal()
    jetty()
    wagon()
    freight()
