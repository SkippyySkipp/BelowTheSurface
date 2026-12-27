"""The Breaker's Yard. X follows the beam survey, Z up. Deck datum at zero.
Use harbor.py -- --auk. One metre per Blender unit. Fittings match the three
Curlew stations on 1.16 m centres. No player-facing marks baked in the deck.
"""
from soundings import *

def vessel(ice):
    # Shell frames follow a knuckled ice bow or a near-flat river bottom.
    # A soft chine runs under the ice belt. Leave midships clear for the lift.
    stern,bow=(-4.77,4.86) if ice else (-4.525,4.593)
    frames=70
    def shape(t):
        x=stern+(bow-stern)*t
        fore=max(0,(t-.721)/.279)
        aft=max(0,1-t/.247)
        w=1.094*(1-(.607 if ice else .241)*aft**2.6)*max(.007,1-fore**(2.41 if ice else 2.05))**(.58 if ice else .406)
        sheer=(.36 if ice else .191)*fore**2+.103*aft**2
        return x,w,sheer
    def skin(t,side,z,factor):
        x,w,lift=shape(t)
        bend=(max(0,(t-.68)/.32)**2.4 if ice else .28*max(0,(t-.71)/.29)**3)
        slip=max(0,1-t/.197)**2
        return P(x+(z*.472*bend-z*.183*slip),side*w*factor,z+lift)
    if ice:
        profile=[(-1.718,.109),(-1.688,.276),(-1.634,.479),(-1.506,.706),(-1.308,.859),
                 (-1.099,.944),(-.906,.981),(-.786,.993),(-.738,1.018),(-.631,1.016),
                 (-.581,1.002),(-.127,1),(-.094,1.008),(-.064,1.013),(-.029,1.007),(0,.983)]
    else:
        profile=[(-1.331,.748),(-1.32,.815),(-1.288,.884),(-1.222,.939),(-1.136,.966),
                 (-.984,.982),(-.515,.992),(-.206,1.01),(-.112,1.035),(-.053,1.041),(-.012,1.031),(0,.99)]
    def frame(t):
        return [skin(t,s,z,f) for s in (1,-1) for z,f in profile[::s]]
    sweep([frame(j/frames) for j in range(frames+1)],2 if ice else 1,True)
    # Camber, end-grain joints and brass rubbing edges follow the sheer.
    for s in (-1,1):
        def edge(depth,beam,c,r):
            tube([skin(j/frames,s,depth,beam) for j in range(frames+1)],r,c,12)
        edge(-.057,1.024 if ice else 1.046,9,.034)
        edge(-.622,1.019 if ice else 1,7 if ice else 10,.031)
        edge(-.77,1.019 if ice else 1,6 if ice else 9,.047)
        if ice:
            edge(-.89,1.005,11,.024)
            for i in range(22):
                t=(i+.5)/22
                a=skin(t,s,-.855,1.019)
                b=skin(t,s,-.648,1.024)
                spar([a,b],.072,.034,9,False,Y*s)
                for p in (a.lerp(b,.167),a.lerp(b,.823)):orb(p+Y*s*.017,.019,7,9)
        else:
            edge(-.174,1.024,7,.019)
        # Lamps are kept clear of the three pump spindles.
        for j in range(23):
            t=.076+.037*j
            x,_,_=shape(t)
            if abs(x)<1.53 or not ice and -3.63<x<-1.96:continue
            p=skin(t,s,-.306,1.003)
            disc(p,[(-.051,.101),(-.033,.117),(.033,.117),(.051,.101)],9,21)
            rail(p+Y*s*.05,.097,.014,7,24)
            orb(p+Y*s*.05,(.082,.019,.082),15 if j%4 else 11,14)
        for start,stop in ((.022,.287),(.712,.987)):
            ps=[skin(start+(stop-start)*j/29,s,.206,.959) for j in range(30)]
            tube(ps,.017 if ice else .013,7 if ice else 9,10)
            for k in range(0,30,3):
                tube([ps[k]-Z*.228,ps[k]],.015,9,10)
            tube([p-Z*.087 for p in ps],.009,2,8)
    for i in range(11):
        # Follow taper at both ends instead of passing through the stem.
        lane=(i-5)*.158
        path=[]
        for j in range(53):
            x,w,h=shape(j/52)
            p=P(x,lane*min(w,.974),h+.012+.008*(1-abs(lane)))
            a=min(.974,w)*.077
            path.append([p+P(0,y*a,z*.015) for y,z in [(-.92,-1),(.92,-1),(1,-.58),(1,.68),(.92,1),(-.92,1),(-1,.68),(-1,-.58)]])
        sweep(path,0 if i%3 else 1,True)
    for i in (-1,1):
        p=P(i*4.071,0,.107 if i<0 else .193)
        for side in (-1,1):
            q=p+Y*.346*side
            post(q-Z*.097,.055,.216,11,False,14)
            ring(q+Z*.109,.057,.012,7,16)
            ring(q,.062,.016,9,16)

def ice_shell():
    vessel(True)

def low_shell():
    vessel(False)

def pilothouse():
    # Rounded two-step house with a glazed lantern ring, split brow
    # and a weather antenna. Raked supports follow the overhanging eave.
    for h,r,c in ((.06,.69,11),(.152,.679,1),(.747,.665,2),(.836,.82,7),(.91,.739,9),(1.449,.838,2),(1.498,.86,9)):
        depth=.612 if h==.152 else .128 if h==.747 else .074
        post(Z*h,r,depth,c,True,42)
        ring(Z*h,r,.019,7,42)
    for j in range(14):
        u=direction(j,14)
        a=direction(j-.473,14)
        b=direction(j+.473,14)
        p=u*.66
        tube([p+Z*.261,p+Z*.766,u*.842+Z*.856],.027,9,10)
        for h in (.279,.613):orb(p+Z*h,.039,7,9)
        pole=direction(j+.5,14)
        tube([pole*.716+Z*.928,pole*.815+Z*1.48],.027,7,10)
        glazing=[]
        for h,f in ((.946,.72),(1.481,.812)):
            glazing.append([v*r+Z*h for v,r in ((a,f-.033),(b,f-.033),(b,f),(a,f))])
        sweep(glazing,11,True)
        tube([a*.749+Z*1.093,b*.749+Z*1.093],.013,9,9)
        orb(u*.801+Z*1.46,.032,15,10)
    p=Z*1.574
    post(p,.196,.073,7,True,31)
    tube([p,p+Z*.683,p+Z*1.26],[.061,.037,.018],9,15,True)
    for i in range(2):
        a=p+Z*(.574+.367*i)
        tube([a-Y*.464,a+Y*.464],.022,7,11)
        for s in (-1,1):
            orb(a+Y*s*.454,.054,15,12)
            tube([a+Y*s*.432,p+Z*(.746+.401*i)],.009,11,8)
    for s in (-1,1):
        q=P(-.385,s*.478,1.561)
        tube([q,q+Z*.183,q+Z*.253-X*.047,q+Z*.283-X*.19],[.081,.078,.083,.133],6,17)
        orb(q-X*.19+Z*.283,(.031,.109,.109),11,17)

def tow_gear():
    # Aft slipway with a double-drum bridle and a folding A-frame.
    for s in (-1,1):
        foot=Y*s*.536+X*.34
        spar([foot-X*.89,foot+X*.388],.19,.218,11,True)
        p=Y*s*.396
        spar([p+Z*.08,p+Z*.508],.129,.21,2,True)
        disc(p+Z*.444,[(-.09,.196),(.09,.196)],7,23)
        tube([foot,foot+Z*.57-X*.119,foot+Z*1.32-X*.414,foot+Z*1.52-X*.723],
             [.09,.086,.081,.066],9,14,True)
        tube([foot+X*.314,foot+Z*1.32-X*.414],.064,6,12,True)
        cable=[Y*s*(.201+.329*j/20)-X*(.337*j/20)+Z*(.639+.853*j/20) for j in range(21)]
        tube(cable,.023,11,10)
    p=Z*.444
    disc(p,[(-.573,.068),(-.393,.099),(.393,.099),(.573,.068)],9,21,True)
    for k in (-1,0,1):
        disc(p+Y*.339*k,[(-.022,.266),(.022,.266)],7,31,True)
    for s in (-1,1):
        tube([p+Y*s*(.048+.244*j/96)+spoke(tau*j/16)*.191 for j in range(97)],.022,1,10)
    p=Z*1.52-X*.383
    disc(p,[(-.618,.067),(.618,.067)],2,14,True)
    for i in (-1,1):
        rail(p+Y*.53*i,.097,.048,7,22)
        disc(p+Y*.53*i,[(-.087,.096),(.087,.096)],9,23)
    post(P(.528,0,.036),.263,1.158,6,True,29)
    for h in (.063,.169,.751,1.109,1.181):
        ring(P(.528,0,h),.264,.024,7 if h<1 else 11,29)
    post(P(.528,0,1.2),.227,.012,11,False,27)

def wheel():
    # Two immersed rows of oak floats and a phosphor bronze star hub.
    disc(P(0,0),[(-.286,.073),(-.257,.131),(-.168,.16),(.168,.16),(.257,.131),(.286,.073)],9,32,True)
    for s in (-1,1):
        p=Y*s*.151
        for r,w,c in ((.177,.029,7),(.572,.027,11),(.721,.031,9)):
            rail(p,r,w,c,51)
        for j in range(14):
            u=spoke(tau*j/14)
            spar([p+u*.143,p+u*.719],.052,.036,6,True,Y)
            for k in (.177,.571,.714):orb(p+u*k+s*Y*.024,.033,7,10)
            if s<0:
                q=u*.673
                spar([q-Y*.183,q+Y*.183],.194,.046,1,True,u)
                for k in (-1,1):
                    tube([q+Y*.188*k+u*.028,q+Y*.188*k-u*.134],.018,9,8)
            link=spoke((j+.5)*tau/14)
            tube([p+u*.296,p+link*.591,p+spoke((j+1)*tau/14)*.296],.016,7,9)
def river_house():
    # A bowed two-deck verandah. Brass scrollwork is separate from the
    # solid treads and the hull remains readable behind the open rail.
    def surround(height,rx,ry):
        return [P(rx*cos(tau*j/48),ry*sin(tau*j/48),height) for j in range(48)]
    for floor in range(2):
        base=floor*.507
        half=.641-.072*floor
        width=.791-.119*floor
        for h,extra,c in ((base,.078,1),(base+.464,.048,7)):
            levels=[surround(h+z,half+extra+d,width+extra+d) for z,d in ((0,-.043),(.016,0),(.063,0),(.078,-.019))]
            sweep(levels,c,True,True)
        post(Z*(base+.03),.46-.066*floor,.477,10,True,32)
        for j in range(18):
            u=direction(j,18)
            p=P(half*u.x,width*u.y,base+.076)
            post(p,.019,.405,9,False,10)
            for z in (.068,.331):ring(p+Z*z,.024,.009,7,11)
            orb(u*(.451-.066*floor)+Z*(base+.284),(.073,.069,.137),11 if j%5 else 15,12)
            curve=[P(half*cos(a),width*sin(a),base+.369+.086*sin(pi*k/10)) for k in range(11) for a in [tau*(j+k/10)/18]]
            tube(curve,.014,7,9)
        for h in (.176,.267):
            rim=surround(base+h,half,width)
            tube(rim+[rim[0]],.012,7,9)
    for side in (-1,1):
        p=P(-.293,.238*side,1.013)
        tube([p+Z*h for h in (0,.077,.134,.846,.977,1.047)],[.138,.143,.109,.114,.154,.161],11,24,True)
        for h,r in ((.117,.123),(.844,.113),(.978,.148),(1.04,.162)):ring(p+Z*h,r,.014,9,27)
        for k in range(9):
            u=direction(k,9)
            q=p+Z*1.033+u*.152
            tube([q,q+Z*.09+u*.04,q+Z*.138+u*.036],[.017,.021,.006],7,9)
        tube([p+Z*.889,p+Y*side*.374+Z*.066],.012,7,9)
        tube([p+Z*.882,p+X*.641+Z*.105],.013,7,10)
    p=P(.265,0,1.047)
    post(p,.198,.391,2,True,24)
    ring(p+Z*.391,.211,.029,9,24)
    orb(p+Z*.391,(.198,.198,.104),7,22)
    for j in range(10):
        orb(p+direction(j,10)*.195+Z*.256,(.052,.049,.079),15,12)

def guard():
    # Stand-off gap around the moving buckets, flared copper cap and drain lip.
    path=[spoke((j/42-.5)*3.26)*.823 for j in range(43)]
    spar(path,.476,.093,2,True,Y)
    for side in (-1,1):
        tube([p+Y*side*.228 for p in path],.027,9,11)
        for j,p in enumerate(path):
            if j%2==0:orb(p+Y*side*.252,.025,7,11)
        for s in (-1,1):
            p=P(s*.759,side*.225,.142)
            tube([p,p-X*s*.213+Z*.343],[.028,.033],7,10)
    for i in (-1,1):
        a=P(i*.776,-.301,.201)
        spar([a,a+Y*.63],.073,.077,9,True)
        for s in (-1,1):
            foot=P(i*.823,s*.17,.133)
            spar([foot-Z*.106,foot+X*i*.106+Z*.112],.061,.072,11,True)

def build_auk():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Ice',ice_shell,P(0,0)),('River',low_shell,P(0,4.4)),('Lantern',pilothouse,P(2.694,0)),('Bridle',tow_gear,P(-2.757,0)),('Float',wheel,P(-2.736,3.038,-.411)),('Gallery',river_house,P(2.73,4.4)),('Cap',guard,P(-2.736,3.038,-.411))]:
        random.seed('auk-'+name)
        lanterns.clear()
        export('MarineAuk'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Auk.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
