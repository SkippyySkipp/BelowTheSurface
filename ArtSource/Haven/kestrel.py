"""No. 9 Kestrel. Flanged risers, derrick, bulkhead console and pump lineage.
All measurements in metres relative to the upper service deck."""
from soundings import *

def plate(x,y,z,dx,dy,h,c):
    spar([P(x-dx/2,y,z-h/2),P(x+dx/2,y,z-h/2)],dy,h,c,True)

def pipe(p,d,r,c):
    tube([p+d*f for f in (0,.028,.07,.93,.97,1)], [r*.94,r,r,r,r,.94*r],c,24,True)
    for t in (.09,.89):
        q=p+d*t
        tube([q,q+d*.022],r*1.114,7,20)

def leg():
    # End rings share identical diameters so columns can extend down to the bed.
    pipe(-Z*5,Z*5,.684,9)
    for z in (-4.66,-4.31,-.55,-.19):
        post(Z*z,.748,.108,11,True,28)
        for j in range(10):
            p=Z*(z-.021)+direction(j,10)*.708
            post(p,.024,.153,7,False,6)
    for i in (1,2):
        d=direction(i*3+1,10)
        tube([d*.834-Z*5,d*.834],.102,6 if i==1 else 11,14,True)
        for k in range(4):
            tube([d*.62-Z*(k+.71),d*.92-Z*(k+.71)],.053,7,8)

def ladder():
    # Open back, return bends over the lip. Head clearance for two-way escape.
    for s in (-1,1):
        q=X*.5*s
        tube([q+P(0,y,z) for y,z in [(0,-8.6),(0,.75),(.026,.86),(.086,.945),(.21,1),(.44,1),(.735,.88),(.94,.65),(.98,0)]],
            .051,6,16,True)
        for i in range(9):
            tube([q-Z*i,q-Z*i+Y*.244],.046,9,11)
        for j in range(3):
            post(q+Z*(.35+.15*j),.056,.072,10,False,12)
    for j in range(31):
        p=Z*(-.055-j*.28)
        tube([p-X*.51,p+X*.51],.041,9,12,True)
        for i in (-1,1):
            tube([p+X*i*.35,p+X*i*.48],.046,7,9)
    lantern(P(.57,.13,1.24),.777)

def girder():
    for s in (-1,1):
        for z in (0,-2.4):
            tube([P(-5,s*.119,z),P(5,s*.119,z)],.152,11,14,True)
    for j in range(6):
        p=P(-5+j*10/6,0,0 if j%2 else -2.4)
        tube([p,p+P(10/6,0,-2.4 if j%2 else 2.4)],.124,9,12,True)
        tube([p-Y*.29,p+Y*.29],.204,7,11)

def deck():
    for j in range(14):
        plate(0,j-6.5,0,14,.991,.202,9 if j%3 else 11)
        for x in (-6.67,-3.45,-.38,.38,3.45,6.67):
            post(P(x,j-6.17,-.006),.036,.014,7,False,7)
    for i in range(4):
        u=direction(i,4)
        v=Z.cross(u)
        q=u*6.76
        for a,b in ([(-6.76,-4.4),(-2.86,2.86),(4.4,6.76)] if i==3 else ([(-6.76,-1),(1,6.76)] if i==1 else [(-6.76,6.76)])):
            count=math.ceil((b-a)/1.86)
            for j in range(count+1):
                p=q+v*(a+(b-a)*j/count)
                post(p,.051,1.04,9,True,10)
                post(p,.095,.109,11,False,12)
            for h in (.55,1.025):
                tube([q+v*t+Z*h for t in (a,b)],.047,6,12,True)
        lantern((u+v)*6.76+Z*1.34,.99)
    for x in (-4.79,4.79):
        for i in range(10):
            plate(x,-6.59+i*.64,.009,.109,.359,.02,10)

def lattice():
    pts=[(0,1.86),(3.66,1.535),(7.32,1.204),(10.98,.87),(14.64,.532)]
    for j in range(4):
        a=direction(j,4)+direction(j+1,4)
        b=direction(j+1,4)+direction(j+2,4)
        path=[a*w+Z*z for z,w in pts]
        tube(path,[.184,.161,.129,.096,.073],6 if j%2 else 9,16,True)
        for k,(z,r) in enumerate(pts):
            p=a*r+Z*z
            tube([p,b*r+Z*z],.105,9,12,True)
            if k==4:break
            height,nr=pts[k+1]
            for u,v in ((a,b),(b,a)):
                tube([u*r+Z*z,v*nr+Z*height],.065,6 if k%2==1 else 10,10,True)
            post(p-Z*.144,.213,.36,11,False,12)
    for z in (0,7.32,14.62):
        w=4.3-z*.19
        plate(0,0,z+.075,w,w,.153,11)
    for y in (-.24,.24):
        tube([P(0,y,2.19),P(0,y,14.64)],.031,11,10)
    disc(P(0,0,2.17),[(-.227,.342),(.227,.342)],9,24,True)
    rail(P(0,-.238,2.17),.251,.038,7)
    lantern(Z*15.04,1.36)

def motor():
    # Flooded duplex pump. Exposed impeller and numbered trim bands.
    for i in (-1,1):
        pipe(P(i*.537,0,-.566),Z*1.732,.365,8)
        post(P(i*.537,0,1.159),.406,.14,7,True,24)
        tube([P(i*x,0,z) for x,z in ((.54,1.24),(.54,1.59),(.52,1.69),(.41,1.792),(0,1.792))],.137,9,15,True)
        for u in range(9):
            d=direction(u,9)
            post(P(i*.537,0,.18)+d*.37,.029,.75,11,False,9)
    disc(P(0,0,.244),[(-.754,.43),(-.712,.57),(-.495,.619),(-.32,.548),(.22,.532)],11,32,True)
    m=P(0,-.756,.244)
    rail(m,.476,.049,7)
    for j in range(10):
        a=j*tau/10
        lug(m+spoke(a)*.484,.046,10)
        tube([m+spoke(a+t*.4)*(.084+t*.297) for t in (0,.3,.68,1)],.062,9,11)
    orb(m,.176,7,20)
    lantern(P(0,.021,2.064),.91)
    plate(0,0,-.556,2.08,1.159,.147,9)
    for s in (-1,1):
        # Either outboard branch sockets onto a standpipe, the other joins the sump.
        tube([P(s*x,y,z) for x,y,z in ((.54,0,-.479),(.54,.035,-.91),(.59,-.12,-1.017),
           (.704,-.373,-1.057),(.97,-1.379,-1.099))],.112,9,15,True)
        for y in (-.982,-1.213):tube([P(.887*s,y,-1.082),P(.916*s,y-.108,-1.087)],.154,7,15)
        post(P(.825*s,-.383,-.581),.065,.098,7,False,8)

def house():
    # Half-height walls and broken upper glazing. Entrance is on the south.
    plate(0,0,3.26,6.57,4.63,.174,2)
    for i in range(4):
        u=direction(i,4)
        v=Z.cross(u)
        w=2 if i%2==0 else 3
        base=u*(5-w)
        for a,b in ([(-w,-1.075),(1.075,w)] if i==3 else [(-w,w)]):
            for j in range(6):
                p=base+Z*(.118+.202*j)
                spar([p+v*a,p+v*b],.163,.196,2 if j!=4 else 10,True)
            n=math.ceil((b-a)/1.328)
            for k in range(n+1):
                p=base+v*(a+(b-a)*k/n)
                post(p,.078,3.19,11,True,12)
                post(p+Z*1.216,.107,.101,9,False,12)
            for h in (1.24,2.883):
                tube([base+v*a+Z*h,base+v*b+Z*h],.086,7,12,True)
    for i in (-1,0,1):
        p=P(i*1.37,.996)
        spar([p-X*.637+Z*.57,p+X*.637+Z*.57],.881,1.14,8,True)
        m=p+P(0,-.318,1.352)
        disc(m,[(-.176,.285),(-.115,.32),(.128,.338)],11,26,True)
        rail(m-Y*.183,.26,.032,7)
        # Pressure cabinet feet, detachable face plate, recess and service lines.
        for side in (-1,1):
            q=p+X*.518*side
            post(q,.084,1.168,9,False,17)
            post(q,.107,.074,7,False,16)
            for h in (.174,.928):lug(q+P(0,-.475,h),.03,9)
            tube([q+P(-side*x,y,z) for x,y,z in ((0,-.297,.994),(.02,-.311,1.253),
                (.082,-.31,1.384),(.192,-.31,1.416),(.31,-.31,1.4))],.047,9,14)
        panel=p+P(0,-.45,.389)
        for j in range(7):
            q=panel+Z*(j*.048-.167)
            spar([q-X*.409,q+X*.409],.056,.027,9 if j==6 else 11,False)
        for z in (.099,.576,1.091):
            spar([p+P(-.591,-.451,z),p+P(.591,-.451,z)],.072,.046,7,False)
        for j in range(i+2):lug(m+P((j-(i+1)*.5)*.134,-.201,0),.045,15)
        for j in range(5):
            q=p+P((j-2)*.182,-.466,.77)
            lug(q,.059,11)
            tube([q,q+P(.013,-.089,.09 if j%2 else -.09)],.019,7,8)
        lantern(p+P(0,.135,2.736),.71)
    post(P(2,1,3.24),.094,1.94,7,True,12)
    for z in (3.7,4.93):post(P(2,1,z),.14,.161,11,False)

def rotor():
    for i in range(3):
        d=direction(i,3)
        p=d*.693
        tube([Z*0,p],.026,9,10,True)
        orb(p,(.148,.139,.119),6,16)
        post(p-Z*.065,.151,.071,10,False,14)
    post(-Z*.156,.123,.34,7,True,16)

def build_kestrel():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Deck',deck,P(0,0)),('Leg',leg,P(5,5)),('Truss',girder,P(0,-5,-.52)),('Mast',lattice,P(3.6,-3.2)),('Ladder',ladder,P(-3.6,-7.25)),('Pump',motor,P(-4,-3.6,-9)),('Cab',house,P(0,3.6)),('Gauge',rotor,P(2,4.6,5.19))]:
        random.seed('kestrel-'+name)
        lanterns.clear()
        export('MarineKestrel'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Kestrel.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
