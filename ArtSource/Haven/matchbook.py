"""Voyage planning case and three palm-sized study pieces.
The triptych carries six jobs depending on what is laid at the bow."""
from soundings import *
from veranda import spar,binding

def case():
    # Perimeter follows the three lapped trays with a leather-sewn bronze binding.
    shape=[]
    for a in range(49):
        t=a*tau/48
        u,v=cos(t),sin(t)
        shape.append(P(.193*math.copysign(abs(u)**.44,u),.069*math.copysign(abs(v)**.512,v)))
    sweep([[v*k+Z*z for v in shape[:-1]] for k,z in ((.873,0),(.98,.004),(1,.012),(.988,.026),(.907,.032),(.855,.028))],0,True)
    for z,r in ((.01,.0031),(.027,.0028)):tube([v+Z*z for v in shape],r,7,10)
    for n in (-1,0,1):
        p=X*.114*n+Z*.015
        post(p,.06,.014,1,True,40)
        ring(p+Z*.015,.051,.005,9,34)
        ring(p+Z*.017,.046,.0014,7,34)
        for j in range(2-n):
            orb(p+P((j-.5*(1-n))*.011,.062,.015),.0039,10,10)
    for s in (-1,1):
        q=P(.183*s,0,.012)
        hoop(q+X*.012*s,X*.019,Y*.023,.0039,9,22)
        tube([q+Y*y for y in (-.038,.038)],.005,7,12)
    for i in range(38):
        a=P((i-18.5)*.009,-.068,.018)
        tube([a-X*.0028-Z*.001,a+X*.0028+Z*.001],.00096,10,7)

def tooth():
    path=[P(.022*sin(i*.351),.004*sin(i*.24),i*.0063) for i in range(15)]
    tube(path,[.023-.021*i/14 for i in range(15)],10,23,True)
    for j in (-1,1):
        tube([P(.022*j,0,.005),P(.009*j,0,.019),Z*.029],[.009,.011,.011],10,19)
    for i in range(2,12):
        p=path[i]
        orb(p+X*(.022-.019*i/14),.0023,10,10)
    ring(path[2],.021,.002,7,26)

def optic():
    p=Z*.056
    post(P(0,0),.008,.043,1,True,15)
    disc(p,[(-.017,.022),(-.012,.029),(.009,.035),(.014,.036)],9,36,True)
    disc(p,[(-.019,.004),(-.017,.026),(.012,.027),(.018,.021)],2,32,True)
    for j in (-1,1):
        rail(p+Y*(j*.016),.028,.0034,7,32)
    for j in range(16):lug(p+spoke(j*tau/16)*.031+Y*.012,.002,10)
    orb(p+P(.007,.017,.007),.004,15,10)

def buckle():
    tube([Z*z for z in (.012,.017,.024,.036,.057,.063,.068)],
         [.041,.042,.034,.028,.022,.017,.006],7,34,True)
    for z,r in ((.016,.041),(.024,.034),(.052,.024)):ring(Z*z,r,.0024,9,36)
    hoop(Z*.074,X*.011,Z*.012,.0031,11,22)
    orb(Z*.008,.008,9,13)
    for i in range(11):
        p=direction(i,11)
        tube([Z*.034+p*.028,Z*.043+p*.026],.0018,10,8)

def build_matchbook():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Tray',case,P(0,0)),('Tooth',tooth,P(-.114,0,.031)),('Lens',optic,P(0,0,.031)),('Bell',buckle,P(.114,0,.031))]:
        random.seed('matchbook-'+name)
        lanterns.clear()
        export('MarineMatchbook'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Matchbook.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
