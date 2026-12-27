"""Plover. A retired twin-ended packet, stripped for use as an artificial reef.
All measurements relative to the roll axis. Interchangeable strakes have 20 mm
caulking gaps. Keel lattice, chine hoops, porthole eyebrows and flexible rub rails."""
from soundings import *
from veranda import spar,lantern,binding

def half(z):
    return 3.63-.036*(z-.27)**2-.043*(z-1.34)**2*(z<0)
def section(i):
    return P(0,0,-3.78+2.52*i)

def floor(i):
    z=section(i).z
    w=(2.596,3.217,3.524)[i]
    for j in range(-16,16):
        y=(j+.5)*.376
        span=w-.034*max(0,abs(y)-4)
        if abs(y)<1.88 and i:
            intervals=[(-span,-1.836),(1.836,span)]
        else:intervals=[(-span,span)]
        for a,b in intervals:
            spar([P(a,y,z-.071),P(b,y,z-.071)],.369,.142,1 if j%4 else 0,True)
            if j%2==0:
                for x in (a+.121,b-.121):
                    post(P(x,y,z-.003),.028,.017,7,False,7)
    for s in (-1,1):
        spar([P(s*(w-.181),y,z-.179) for y in (-5.943,5.943)],.19,.192,9,True)
        if i:
            spar([P(1.867*s,y,z-.061) for y in (-1.974,1.974)],.108,.196,9,True)
            spar([P(x,1.917*s,z-.061) for x in (-1.938,1.938)],.103,.197,7)
        for y in (-5.93,-2.07,2.07,5.93):
            tube([P(s*(w-.306),y,z-.108),P(s*(w-.765),y,z-.159)],.084,7,10)
    for y in (-5.934,-2,2,5.934):
        spar([P(-w,y,z-.201),P(w,y,z-.201)],.171,.125,0,True)

def ribs():
    for y in (-5.95,-2,2,5.95):
        for s in (-1,1):
            path=[P(s*x,y,z) for x,z in ((.15,-4.039),(2.471,-4.02),(2.869,-3.74),(3.314,-1.66),
                (3.544,-.662),(3.675,1.226),(3.489,3.247),(3.41,3.635),(3.14,3.852))]
            spar(path,.249,.211,9,True,Y)
            spar([a+Y*.117 for a in path],.071,.259,7,False,Y)
            for p in path[1:]:
                lug(p-Y*.143,.047,7)
            for i in range(3):
                p=P(s*(2.842+.259*i),y,section(i).z)
                tube([p+Z*.631+X*s*.082,p+Z*.139,p-X*s*.65-Z*.145],.062,9,10)
        spar([P(x,y,3.76+.212*cos(x*.48)) for x in (-3.33,-2.76,-1.87,-.812,0,.812,1.87,2.76,3.33)],.241,.242,0,True)
        for s in (-1,1):
            lantern(P(s*2.686,y,3.426),.784)
    for s in (-1,1):
        for z,x,c in ((-3.89,2.544,9),(-1.351,3.458,9),(1.222,3.757,9),(3.49,3.551,0)):
            spar([P(s*x,y,z) for y in (-6.156,-5.852,5.852,6.156)],.251,.253,c,True)
            if z>1:tube([P(s*(x+.12),y,z+.036) for y in (-6.16,6.16)],.041,7,12)
        for y in (-5.781,5.781):
            p=P(3.446*s,y,3.694)
            post(p,.161,.561,9,True,18)
            binding(p+Z*.095,.174,3,.024)
            post(p+Z*.519,.204,.063,7,False,15)
    spar([P(0,y,-4.084) for y in (-6.02,6.02)],.327,.213,11,True)

def strake(i):
    # Each of three curved outer belts fits any of the three longitudinal bays.
    z=section(i).z
    x=(2.79,3.453,3.659,3.459)
    def edge(t,y,dx=0):
        return P(x[i]+(x[i+1]-x[i])*t+.043*sin(t*pi)+dx,y,z+2.481*t)
    for k in range(8):
        rings=[]
        for l in range(4):
            t=(k+.011+l*.326)/8
            rings.append([edge(t,y,dx) for y,dx in ((-1.911,-.089),(-1.912,.076),(-1.865,.116),(1.865,.116),(1.912,.076),(1.911,-.089))])
        sweep(rings,(2,8,2)[i] if k%4 else 9,True)
        for s in (-1,1):
            p=edge((k+.51)/8,1.697*s,.124)
            tube([p,p+X*.024],.038,7,8)
    # Blind bronze deadlights on the outside. The solid bulkhead remains obvious.
    for side in (-1,1):
        p=edge(.577,side*.791,.179)
        tube([p+X*d for d in (-.152,.066,.094)],[.482,.47,.451],9,28)
        hoop(p+X*.099,Y*.401,Z*.401,.042,7,26)
        tube([p+X*d for d in (.095,.116)],.339,11,32)
        tube([p+X*.133+Y*(a*.068)+Z*(.294-.019*a*a) for a in range(-3,4)],.011,10,8)
    for z in (.16,.835):
        tube([edge(z,y,.14) for y in (-1.912,1.912)],.038,9,10)

def bollard():
    # No loose floating interface. Compass dial, three vent keys and steel feet.
    tube([Z*z for z in (-5.68,-.271,-.143,.011,.254,.91,1.126)],[.18,.25,.456,.493,.264,.147,.211],9,22,True)
    for z in (.413,.725):binding(Z*z,.205 if z<.5 else .176,3,.029)
    p=Z*1.517
    disc(p,[(-.11,.44),(-.076,.498),(.071,.497),(.188,.43)],2,48,True)
    rail(p-Y*.118,.433,.037,7)
    disc(p,[(-.12,.371),(-.10,.385)],11,46)
    for i in range(36):
        v=spoke(tau*i/36)
        tube([p+v*.333-Y*.127,p+v*(.242 if i%3==0 else .296)-Y*.127],.009,10,7)
    for i in range(3):
        q=p-Y*.159+spoke(i*tau/3)*.145
        disc(q,[(-.023,.063),(.048,.069)],7,19)
        rail(q-Y*.029,.056,.009,9,22)
        orb(q-Y*.032,(.039,.021,.039),(6,15,8)[i],13)
    lantern(p+Z*.797,.89)

def mirror():
    p=P(0,0)
    disc(p,[(-.063,.348),(-.035,.394),(.068,.385),(.137,.192)],9,40,True)
    rail(p-Y*.052,.352,.032,7)
    disc(p,[(-.075,.316),(-.062,.308)],10,40)
    for j in range(3):rail(p-Y*.076,.296-.094*j,.005,7 if j%2 else 2,32)
    for k in range(12):
        lug(p+spoke(k*tau/12)*.362-Y*.076,.017,7)
    for s in (-1,1):
        tube([X*.371*s,X*.456*s],.061,9,16)
    orb(-Y*.084,(.069,.021,.069),15,15)

def stand():
    p=P(0,0)
    tube([Z*z for z in (-1.256,-1.149,-1.078,-.558,-.442)],[.276,.244,.118,.061,.11],9,21,True)
    for z in (-.751,-.94,-.986):ring(Z*z,.099,.014,7,19)
    tube([P(.429*sin(i*pi/32),0,-.45*cos(i*pi/32)) for i in range(-16,17)],.036,7,12)
    for s in (-1,1):
        orb(X*(s*.429),.073,9,14)

def valve():
    p=Y*.041
    disc(p,[(-.068,.116),(-.026,.159),(.115,.147),(.133,.253)],11,28,True)
    for j in range(6):
        v=spoke(j*tau/6)
        tube([p-Y*.046,p+v*.35-Y*.079],.023,7,10)
    rail(p-Y*.073,.343,.038,6,36)
    rail(p-Y*.062,.306,.014,9,32)
    lug(p-Y*.092,.087,7)
    orb(p-Y*.095+Z*.341,.053,15,12)

def sun():
    p=P(0,0)
    disc(p,[(-.019,.781),(.05,.838),(.19,.721)],2,56,True)
    for r in (.829,.755,.339,.235):rail(p-Y*.025,r,.024,7,56)
    for j in range(16):
        a=tau*j/16
        v=spoke(a)
        tube([spoke(a+.093*sin(i*pi/16))*(.346+.0237*i)-Y*.038 for i in range(17)],
             [.011+.044*sin(i*pi/16) for i in range(17)],10 if j%2 else 7,10)
        orb(v*.783-Y*.054,.019,9,12)
    disc(p,[(-.05,.197),(-.019,.23)],8,36)
    orb(-Y*.049,(.127,.066,.127),15,16)

def build_plover():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Keel',lambda:floor(0),P(0,0)),('Main',lambda:floor(1),P(0,0)),('Upper',lambda:floor(2),P(0,0)),('Ribs',ribs,P(0,0)),('Bilge',lambda:strake(0),P(0,0)),('Belt',lambda:strake(1),P(0,0)),('Rail',lambda:strake(2),P(0,0)),('Post',bollard,P(0,-11)),('Lens',mirror,P(-1.98,1.61,2.52)),('Stand',stand,P(-1.98,1.61,2.52)),('Valve',valve,P(-2.45,-6.21,.14)),('Sun',sun,P(-1.29,5.883,-2.419))]:
        random.seed('plover-'+name)
        lanterns.clear()
        export('MarinePlover'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Plover.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
