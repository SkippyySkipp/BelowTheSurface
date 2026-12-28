"""Three removable fittings for the original skin-on-frame loan skiff."""
from soundings import *
from veranda import spar

def pivot():
    for s in (-1,1):
        q=X*.068*s
        spar([q-Y*.04,q+Y*.028,q+Y*.048+Z*.04],.034,.034,9,True)
        lug(q-Y*.03+Z*.021,.012,7)
    tube([X*-.105,X*.105],.021,7,18)
    for d in (-.099,.099):
        orb(X*d,.026,9,14)

def keel():
    pivot()
    # Oak tiller with a bronze cap and a laminated, weighted blade.
    tube([Z*.049+Y*.198,Z*.041,Z*.028-Y*.075,-Z*.267-Y*.097],
        [.026,.037,.029,.015],1,20,True)
    for i in range(6):
        tube([P(0,.09+i*.016,.045),P(0,.098+i*.016,.045)],.034,12,17)
    for s in (-1,1):
        p=X*s*.064
        arc=[p,p+P(0,-.113,-.039),p+P(0,-.142,-.197),p+P(0,-.227,-.308)]
        tube(arc,[.019,.012,.014,.019],7,18)
        sweep([[P(x+s*.064,y,z) for x,y in ((.013,y-.08),(.018,y),(.007,y+.043),
            (-.007,y+.043),(-.018,y),(-.013,y-.08))] for y,z in
            ((-.063,-.063),(-.067,-.095),(-.077,-.166),(-.119,-.261),(-.152,-.293))],2)
        orb(arc[-1],(.042,.106,.042),9,21)
    rail(P(0,-.104,-.021),.056,.011,7,36)

def brake():
    pivot()
    for s in (-1,1):
        q=X*.059*s
        tube([q,q+P(.125*s,-.052,.011),q+P(.19*s,-.179,-.041)],
             [.022,.026,.013],9,17,True)
        tube([q+P(.19*s,-.179,-.041),P(.143*s,-.346,-.086)],[.012,.008],12,11)
    # The cloth collapses around a brass mouth ring behind the stern.
    p=P(0,-.346,-.086)
    rail(p,.146,.014,7,44)
    for i in range(10):
        def pt(k,t):
            a=(k/5+i)*tau/10
            r=.145-.101*t+.019*sin(pi*t)
            return p+P(cos(a)*r,-.317*t,sin(a)*r+.042*t)
        loops=[]
        for n in range(9):
            row=[pt(k,n/8) for k in range(6)]
            loops.append(row+[v+Y*.007 for v in reversed(row)])
        sweep(loops,1 if i%2 else 2)
        tube([pt(0,k/8) for k in range(9)],.005,10,8)

def paddle():
    # A carved grip, captive leather collar and a convex half-rib per blade.
    p=P(.192,0,0)
    post(p,.026,.131,9,True,16)
    ring(p+Z*.122,.039,.011,7,25)
    u=P(.828,-.343,-.442).normalized()
    v=P(.343,.828,0).normalized()
    q=p+Z*.122
    tube([q+u*t for t in (-.245,-.193,.26,.396)],[.016,.023,.017,.029],1,16,True)
    for i in range(8):
        tube([q+u*(-.039+i*.011),q+u*(-.031+i*.011)],.023,12 if i%2 else 7,14)
    tube([q-u*.235-v*.056,q-u*.235,q-u*.235+v*.056],[.019,.026,.019],3,15)
    axis=u.cross(v)
    def blade(t,m):
        return q+u*t+v*m*.077+axis*.011*sin(8*t)
    section=[]
    for t,w in ((.286,.21),(.322,.35),(.371,.79),(.414,.98),(.592,1),(.636,.91),(.649,.62)):
        section.append([blade(t,w*cos(j*tau/24))+axis*.012*sin(j*tau/24) for j in range(24)])
    sweep(section,2)
    tube([blade(t,0)+axis*.012 for t in (.276,.336,.431,.514,.62)],[.018,.015,.011,.008,.003],7,12)
    for t in (.554,.566):tube([blade(t,k/12)+axis*.012 for k in range(-11,12)],.004,10,8)

def build_draft():
    for i,(name,fn) in enumerate([('Keel',keel),('Brake',brake),('Paddle',paddle)]):
        random.seed(7254+i)
        export('MarineDraft'+name,fn,0)
        for ob in bpy.context.selected_objects: ob.location=X*i*.69
    out=Path(__file__).resolve().with_name("Draft.blend")
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,out.parent).replace('\\','/')
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',out.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/out.name),compress=True,relative_remap=False)
