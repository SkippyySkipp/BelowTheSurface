"""Starling. Paired induction feathers hinge at the ends of a sprung bronze fork.
The handle origin, bearing dial and hinge centres are shared with the diver rig."""
from soundings import *
from veranda import binding
q=P(0,.552,-.152)
def meter():
    a=P(0,.013,.088)
    tube([P(0,.032*t,.173*t) for t in (-.61,-.56,-.48,.37,.51,.67)],
         [.018,.031,.026,.021,.029,.023],9,24,True)
    for i in range(12):
        t=i/12-.46
        tube([P(0,.032*(t+d),.173*(t+d)) for d in (0,.055)],.027,8 if i%3 else 7,16)
    for s in (-1,1):
        path=[a.lerp(q,i/20)+X*s*(.019+.068*sin(i*pi/20)) for i in range(21)]
        tube(path,.013,9,16,True)
        tube([p+Z*.012 for p in path],.003,7,9)
        for i in range(3,18,4):
            tube([path[i],path[i+1]],.017,7,16)
        tube([a,a+P(s*.081,.017,.018),a+P(s*.078,-.004,.086)],.009,9,12)
        tube([q+X*(s*.017)+Y*t for t in (-.052,-.032,.03,.056)],[.009,.016,.016,.009],7,18)
    tube([q-Y*.052,q+Y*.114],[.016,.006],11,18,True)
    orb(q+Y*.103,.009,15,13)
    d=P(0,.539,-.24)
    for j in range(2):
        path=[a+d*i/120+P(.014*cos(i*.46+pi*j),.006*sin(i*.46+pi*j),.014*sin(i*.46+pi*j)) for i in range(121)]
        tube(path,.003,2 if j else 10,8)
    centre=P(0,0,.151)
    disc(centre,[(-.053,.07),(-.049,.081),(-.015,.085),(.014,.082),(.044,.041)],8,56,True)
    p=centre-Y*.052
    rail(p,.076,.006,7,48)
    disc(p,[(-.001,.065),(.003,.071)],11,48)
    rail(p-Y*.002,.061,.002,10)
    for i in range(25):
        v=spoke((i-12)*.108)
        tube([p+v*.056-Y*.002,p+v*(.04 if i%4==0 else .048)-Y*.002],.0012,15 if i>16 else 7,7)
    for i in range(8):lug(p+spoke(i*tau/8)*.075-Y*.006,.004,10)
    for j in range(3):
        v=P(j*.021-.021,-.004,-.036)+p
        disc(v,[(-.002,.008),(.003,.009)],9,14)
        orb(v-Y*.003,.005,15 if j==1 else 6,13)
    for s in (1,-1):
        disc(centre+X*s*.087,[(-.012,.008),(-.007,.013),(.021,.012)],7,14)
        orb(centre+X*s*.087-Y*.012,.006,15,13)

def wing():
    def feather(a,t):
        return P((.079+.013*sin(a))*cos(a)*t+.084,.148*sin(a)*t+.009,.008*cos(a))
    for i in range(4):
        path=[feather(tau*j/48,1-i*.129) for j in range(49)]
        tube(path,.009 if i==0 else .004,(9,7,2,7)[i],10,i==0)
    for j in range(12):
        a=tau*j/12
        tube([feather(a,.538),feather(a,1.06)],.006,8 if j%2 else 10,9)
    for j in (-1,1):
        tube([P(0,0),P(.052,.053*j,.025),P(.114,.113*j,.011)],[.014,.007,.004],9,10)
    orb(P(.079,.008,.017),(.018,.046,.01),7,16)
    orb(P(.079,.011,.026),(.011,.03,.006),15,14)

def compass():
    disc(P(0,0),[(-.013,.006),(-.009,.012),(.002,.011)],7,24,True)
    tube([-Z*.021,P(0,0),Z*.029,Z*.054],[.004,.003,.005,.001],15,9)
    orb(-Y*.012,.007,9,15)

def build_starling():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Meter',meter,P(0,0)),('Wing',wing,q+X*.017),('Index',compass,P(0,-.058,.151))]:
        random.seed('starling-'+name)
        lanterns.clear()
        export('MarineStarling'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Starling.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
