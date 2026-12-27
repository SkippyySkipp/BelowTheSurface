"""Lathed three-latch foraging puzzle and three rounded stimuli, metre scale."""
from soundings import *
from veranda import spar

def case():
    # Annular drum with a recessed tray. Precise joints under the lid pivot.
    for k in range(2):
        rows=[]
        section=[(-.044,.131),(.036,.159),(.057,.166),(.121,.16),(.13,.156),(.132,.142),(.102,.126),(.069,.112),(.061,.083)] if not k else [(.014,.164),(.021,.174),(.035,.168),(.037,.135),(.018,.134)]
        for i in range(61):
            v=direction(i,60)
            rows.append([v*r+Z*z for z,r in section])
        sweep(rows,1 if not k else 9,True)
    post(Z*.057,.113,.021,11,True,44)
    for z in (.051,.119):ring(Z*z,.163,.006,7,56)
    for j in range(25):
        v=direction(j,25)
        tube([v*.171+Z*.042,v*.163+Z*.074,v*.159+Z*.111],.004,9,9)
        if j%2==0:orb(v*.164+Z*.075,.008,7,10)
    for k in (-1,1):
        p=Y*.156+Z*.141+X*.053*k
        tube([p-X*.018,p+X*.018],.019,7,17)
        spar([p,p-Z*.078],.03,.021,9,True,up=Y)
    for j in range(3):
        a=(j-1)*.567
        q=P(sin(a)*.128,-cos(a)*.128,.071)
        for s in (-1,1):
            v=P(cos(a),sin(a))*.022*s
            tube([q+v,q*1.25+v,q*1.379+v],.007,7,10)

def lid():
    # Origin runs through the rear hinge.
    p=-Y*.156
    sweep([[p+direction(i,52)*r+Z*z for i in range(52)] for r,z in ((.142,-.013),(.16,-.009),(.164,.002),(.159,.012),(.138,.018),(.091,.024),(.04,.031))],2,True)
    for r in (.065,.134,.156):ring(p+Z*(.025 if r<.13 else .014),r,.0047,7,46)
    for k in range(13):
        a=tau*k/13
        v=P(cos(a),sin(a))
        path=[p+v*(.074+.047*t)+P(-v.y,v.x)*.024*sin(t*pi)+Z*.021 for t in (0,.27,.57,.81,1)]
        tube(path,[.003,.007,.008,.006,.003],10,10)
    orb(p+Z*.041,(.039,.039,.021),7,23)
    tube([-X*.093,X*.093],.009,9,21)

def tab():
    spar([Z*z for z in (-.014,0,.049,.066)],.032,.031,7,True,up=X)
    for s in (-1,1):
        orb(P(0,s*.016,.042),(.019,.012,.019),6 if s<0 else 2,17)
    for j in range(3):
        p=P(0,-.024,.037+j*.005)
        tube([p-X*.013,p+X*.013],.0016,10,9)
    tube([-X*.034,X*.034],.007,9,16)

def collar():
    sweep([[direction(k,36)*r+Z*z for k in range(36)] for r,z in ((.035,-.017),(.051,-.012),(.057,0),(.05,.012),(.031,.018))],8,True)
    ring(Z*.011,.046,.004,7,28)
    for k in range(11):orb(direction(k,11)*.042+Z*.014,.006,10,10)

def spindle():
    sweep([[direction(k,30)*r+Z*z for k in range(30)] for r,z in ((.033,-.022),(.051,-.016),(.053,-.012),(.031,-.006),(.031,.006),(.053,.012),(.051,.016),(.033,.022))],6,True)
    ring(P(0,0),.036,.006,10,27)
    for k in range(9):orb(direction(k,9)*.032+Z*.022,.004,7,11)

def cockle():
    sweep([[direction(k,48)*(1+.097*sin(12*tau*k/48))*r+Z*z for k in range(48)] for z,r in ((-.019,.019),(-.009,.052),(.01,.055),(.019,.043),(.023,.013))],10,True)
    for k in range(12):
        v=direction(k,12)
        tube([Z*.024,v*.031+Z*.022,v*.052+Z*.01],.002,9,8)

def build_thimble():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Drum',case,P(0,0)),('Lid',lid,P(0,.156,.141)),('Tab',tab,P(0,-.162,.089)),('Jade',collar,P(.34,.084,.022)),('Spool',spindle,P(.34,-.05,.024)),('Cockle',cockle,P(.34,-.186,.025))]:
        random.seed('thimble-'+name)
        lanterns.clear()
        export('MarineThimble'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Thimble.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
