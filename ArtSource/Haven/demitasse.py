"""Enamel cup, porcelain octopus and coiled armatures. Animation pivots
are the inner lip of the cup, pallial crown, arm roots and eye sockets."""
from soundings import *
from veranda import spar
def mug():
    # Turned cross-section around Z, hollow with a rolled lip.
    rows=[(.094,.005),(.145,.013),(.159,.041),(.177,.236),(.183,.275),(.179,.291),(.166,.294),
          (.161,.269),(.149,.064),(.112,.053)]
    for j,(r,z) in enumerate(rows):
        w,h=rows[(j+1)%len(rows)]
        path=[]
        for k in range(49):
            v=direction(k,48)
            path.append([v*(x+d)+Z*(y+dz) for x,y,d,dz in ((r,z,0,0),(w,h,0,0),(w,h,-.002,.002),(r,z,-.002,.002))])
        sweep(path,7 if j in (0,4,5,6) else 11 if j>=7 else 2,True)
    post(P(0,0,.018),.134,.037,11,True,32)
    for z in (.043,.217,.246):ring(Z*z,.158+.077*z,.005,7)
    tube([P(.156+.148*sin(k*pi/24),0,.154+.102*cos(k*pi/24)) for k in range(25)],.017,7,16)
    for z in (.058,.244):orb(P(.168,0,z),(.021,.028,.026),9,14)
    p=P(0,-.174,.132)
    for k in range(4):
        v=spoke(k*pi/2)
        tube([p,p+v*.039,p+v*.064],[.011,.016,.002],10,9)
    disc(p,[(-.009,.017),(.007,.019)],7,16)
    # Embedded grit and worn shell fragments below a flared foot.
    tube([Z*z for z in (-.236,-.149,-.051,-.013)], [.143,.156,.18,.164],4,22,True)
    for k in range(19):
        v=direction(k,19)
        r=random.uniform(.027,.072)
        orb(v*(.179+random.uniform(-.033,.043))-Z*.014,(r*1.46,r,.68*r),13 if k%4 else 4,14)
    for i in range(14):
        a=i*.124+.047
        t=P(-sin(a),cos(a))
        q=P(-.17,-.136,.013)
        tube([q,q+t*.058+Z*.022],[.004,.0057],10,8)
def loft(points,n):
    v=[P(*q) for q in points]
    v=[v[0]]+v+[v[-1]]
    for j in range(1,len(v)-2):
        a,b,c,d=v[j-1:j+3]
        for k in range(n):
            t=k/n
            yield .5*((b*2)+(c-a)*t+(a*2-b*5+c*4-d)*t*t+(-a+3*b-3*c+d)*t*t*t)
    yield v[-1]

def mantle():
    rows=[(-.061,.016,0),(-.037,.074,0),(.006,.092,-.003),(.041,.085,.009),(.076,.076,.019),
          (.128,.089,.043),(.173,.072,.054),(.197,.033,.053),(.201,.003,.052)]
    sweep([[direction(k,44)*r+Y*y+Z*z for k in range(44)] for z,r,y in loft(rows,4)],6,True)
    for s in (-1,1):
        orb(P(.044*s,-.058,.049),(.044,.043,.043),6,26)
        for i in range(6):
            a=i/5
            p=P(s*(.074+.01*sin(pi*a)-.013*a),.004+.028*a,.079+.092*a)
            orb(p,(.009,.009-.004*a,.008-.004*a),10,12)
        path=[P(s*(.051+.025*cos(k*pi/16)),-.096+.003*sin(k*pi/16),.048+.026*sin(k*pi/16)) for k in range(17)]
        tube(path,.005,6,11)
    tube([P(0,-.081,-.022),P(.008,-.117,-.036)],[.014,.01],10,14)
def arm():
    rows=[(.012,.026,.006),(-.003,.061,.036),(-.008,.084,.041),(.013,.133,.044),
          (.021,.181,.027),(.004,.221,-.016),(-.024,.228,-.072),(-.051,.237,-.096),
          (-.078,.249,-.099),(-.092,.258,-.073),(-.077,.258,-.061),(-.069,.252,-.071)]
    path=list(loft(rows,4))
    size=[.029-.026*j/(len(path)-1) for j in range(len(path))]
    tube(path,size,6,16,True)
    for j in range(4,35,3):
        r=size[j]*.44
        tangent=(path[j+1]-path[j-1]).normalized()
        v=X.cross(tangent).normalized()
        if v.z>0:v=-v
        for side in (-1,1):
            p=path[j]+v*(size[j]*.84)+X*side*r
            tube([p-v*r*.48,p+v*r*.34,p+v*r*.62,p+v*r*.56],[r,r*.86,r*.9,r*.56],10,11)
            orb(p+v*r*.51,r*.44,9,8)
def pupil():
    disc(P(0,0),[(-.018,.014),(-.012,.023),(.002,.025),(.014,.019)],10,32,True)
    rail(-Y*.009,.023,.0032,9,32)
    orb(-Y*.017,(.019,.008,.009),11,24)
    orb(-Y*.025+X*.006+Z*.003,.003,15,12)

def build_demitasse():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Cup',mug,P(0,0)),('Head',mantle,Z*.343),('Arm',arm,Z*.304),('Eye',pupil,P(.051,-.096,.391))]:
        random.seed('demitasse-'+name)
        lanterns.clear()
        export('MarineDemitasse'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Demitasse.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
