"""Meridian afterword. A matched pair of wind-up pond yachts with a braided
practice knot on the bowsprit, nickel key and hand stitched mainsails."""
from soundings import *
from veranda import spar,lantern,binding

def yacht(paint):
    # Fine strakes and swept sheer. +Y is the bow.
    def at(i,j):
        t=i/22
        side=j/10
        w=.123*(1-.33*(1-t)**5-.971*t**3)
        return P(side*w,.636*t-.318,.087+.043*t**5+.021*(1-t)**7)
    for s in (-1,1):
        for j in range(5):
            rings=[]
            for i in range(23):
                a=at(i,10*s)
                def pl(l):
                    v=l*pi/10
                    return P(a.x*cos(v),a.y,a.z-.108*sin(v))
                u=pl(j+.051)
                v=pl(j+1.003)
                rings.append([u,v,v-X*s*.005,u-X*s*.006])
            sweep(rings,paint if j<2 else 10 if j==2 else 9,True)
        tube([at(i,10*s) for i in range(23)],.008,7,12)
        for i in range(1,22,3):
            orb(at(i,s*10)-Z*.016,.004,7,9)
    for j in range(-5,5):
        rings=[]
        for i in range(23):
            a=at(i,2*j+.038)
            b=at(i,2*j+1.962)
            rings.append([a,b,b-Z*.012,a-Z*.012])
        sweep(rings,1 if j%3 else 0,True)
    spar([P(0,-.292,-.013),P(0,.285,-.013),P(0,.314,.062)],.019,.019,7,False)
    tube([P(0,-.322,.05),P(0,-.313,.047)],[.054,.056],1,20)
    spar([P(-.074,-.319,.082),P(.074,-.319,.082)],.018,.052,1,True)
    q=Y*.037
    tube([q+Z*z for z in (.09,.18,.514,.625)],[.014,.009,.007,.004],0,16,True)
    for z in (.12,.151,.551,.563):post(q+Z*z,.014,.006,7,False,14)
    for s in (-1,1):
        tube([P(s*.112,-.061,.089),P(s*.005,.037,.55)],.002,10,8)
    tube([P(0,-.252,.171),q+Z*.165],.007,7,12)
    for side in (-1,1):
        def cloth(a,b):
            y=.037+side*((.015+.273*a)*(1-b)+.009*b)
            x=(.057 if side<0 else -.039)*sin(a*pi)*(1-b)**.71
            return P(x,y,.173+.038*(a**2)*(1-b)+b*(.388 if side<0 else .312))
        for j in range(6):
            strips=[]
            for i in range(13):
                strip=[cloth(i/12,(j+t*.25)/6*.98) for t in range(5)]
                strips.append(strip+[p-X*.0021 for p in reversed(strip)])
            sweep(strips,paint if j==1 or j==4 and side==-1 else 10,False)
            tube([cloth(i/12,j/6*.98) for i in range(13)],.0014,0,7)
        tube([cloth(1,j/14) for j in range(15)],.002,9,7)
    for i in range(5):
        spar([P(-.053,-.131+i*.019,.098),P(.053,-.131+i*.019,.098)],.018,.012,9)
    # Forward spar with a loop of the child's red line and an overturned half hitch.
    tube([P(0,.221,.11),P(0,.371,.129)],.007,7,12)
    p=P(0,.329,.126)
    for k in (-1,1):
        tube([p+P(k*.022*sin(i*pi/24),.035*sin(2*pi*i/24),.013*cos(i*pi/12)) for i in range(25)],.004,6,10)
    lantern(P(0,.029,.645),.16)
    hoop(P(0,-.184,.134),X*.041,Z*.026,.005,7,22)
    post(P(0,-.184,.092),.006,.021,7,False,14)

def pond():
    rows=[(-.239,.573),(-.206,.647),(-.161,.671),(-.124,.596),(-.071,.629),(-.041,.725),(.003,.728)]
    tube([Z*z for z,r in rows],[r for z,r in rows],1,72,True)
    for z,r in ((-.172,.671),(-.106,.62),(-.038,.719),(.009,.708)):ring(Z*z,r,.016,7,80)
    post(Z*.006,.691,.012,2,True,80)
    for i in range(5):
        path=[P(cos(j*tau/168)*(.137+i*.128),sin(j*tau/168)*(.137+i*.128),.021+.003*sin(j*2.14+i)) for j in range(169)]
        tube(path,.004,10 if i%2 else 7,7)
    for side in (-1,1):
        p=P(side*.505,0,.019)
        post(p,.054,.085,9,False,18)
        binding(p+Z*.043,.053,2,.006)
        post(p+Z*.091,.061,.023,7,False,18)
    for j in range(32):
        d=direction(j,32)
        tube([d*.655-Z*.177,d*.6-Z*.082],.012,7,8)
    for i in range(3):
        tube([direction(i,3)*.517-Z*.239,direction(i,3)*.568-Z*.336],[.067,.039],9,16,True)

def bracket():
    for y,z in ((0,.114),(.384,.045)):
        p=Y*y
        spar([p-X*.119+Z*.009,p+X*.119+Z*.009],.071,.018,1,True)
        post(p+Z*.014,.013,z-.012,9,True,14)
        tube([p+X*(.036*sin(t*.17))+Z*(z+.037*(1-cos(t*.17))) for t in range(-9,10)],.007,7,10)
        for s in (-1,1):post(p+X*(s*.082)+Z*.017,.008,.006,7,False,12)

def build_regatta():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Ruby',lambda:yacht(6),P(-.218,0,.043)),('Teal',lambda:yacht(8),P(.218,0,.043)),('Pond',pond,P(0,0)),('Cradle',bracket,P(1.008,0))]:
        random.seed('regatta-'+name)
        lanterns.clear()
        export('MarineRegatta'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Regatta.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
