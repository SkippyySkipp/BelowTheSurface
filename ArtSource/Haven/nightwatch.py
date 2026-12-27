"""Nightwatch. Inclinometer-style counter and a radial octopus hiding inside a salvage buoy."""
from soundings import *

def rim(z,r,h,c,solid=True):
    tube([Z*(z+t*h) for t in (0,.19,.54,.86,1)],[r*.91,r*.991,r,r*.98,r*.92],c,48,solid)

def counter():
    # On top of the forward bulkhead. Eight milled numerals, hatch marks and a pin at zero.
    rim(-.052,.151,.07,9)
    rim(.012,.157,.015,7)
    rim(.023,.142,.015,2)
    ring(Z*.038,.148,.006,7,56)
    ring(Z*.039,.086,.0019,7,48)
    for j in range(8):
        a=pi*1.18-j*pi*.194
        d=P(cos(a),sin(a))
        side=P(d.y,-d.x)
        for k in range(5 if j<7 else 1):
            q=a-pi*.194*k/5
            v=P(cos(q),sin(q))
            tube([v*(.069 if not k else .078)+Z*.04,v*.086+Z*.04],.0021 if not k else .001,10,8)
        o=d*.109+Z*.041
        segments=[(-1,2,1,2),(1,2,1,0),(1,0,1,-2),(-1,-2,1,-2),(-1,0,-1,-2),(-1,2,-1,0),(-1,0,1,0)]
        for i in ('012345','12','01643','01236','1562','05623','056234','012','0123456')[j]:
            x,y,u,v=segments[int(i)]
            tube([o+P(x*.009,y*.008),o+P(u*.009,v*.008)],.00245,10,8)
    for i in range(12):
        v=P(cos(tau*i/12),sin(tau*i/12))
        orb(v*.135+Z*.038,.004,9,8)
    # Three swimmer silhouettes on a fired enamel badge.
    for k in (-1,0,1):
        o=P(k*.026,-.067,.042)
        orb(o,(.008,.008,.003),7,9)
        tube([o+P(-.012,-.017),o-Y*.011,o+P(.012,-.017)],.0045,7,9)

def hand():
    tube([P(0,k) for k in (-.039,-.027,0,.042,.075,.091)],[.004,.009,.007,.005,.004,.001],6,13,True)
    rim(-.006,.015,.016,7,False)
    orb(Z*.009,.007,11,10)

def pearl():
    # A lost copper diving float. The seams part radially to expose the animal.
    rim(-.14,.204,.06,9)
    rim(-.094,.23,.026,7)
    rim(-.072,.165,.177,11)
    for z in (-.113,-.071,.091):ring(Z*z,.21 if z<0 else .155,.007,7)
    for i in range(16):
        d=P(cos(tau*i/16),sin(tau*i/16))
        orb(d*.207-Z*.074,.009,9,8)
    for i in range(3):
        p=Z*(.1+i*.028)
        ring(p,.104-i*.017,.014,7)
        post(p,.092-i*.017,.027,15,False,24)
    for s in (-1,1):
        q=P(.088*s,0,.12)
        tube([q,q+P(.012*s,.002,.105),q+P(-.041*s,0,.14),q+P(-.105*s,0,.141)],
            [.023,.022,.021,.019],9,15)
    # Tiny chromatophore rings around the irises, visible once the shell opens.
    for n in range(4):
        axis=P(cos(n*pi/2),sin(n*pi/2))
        a=axis*.157
        orb(a,.067,11,16)
        tube([a+axis*h for h in (.045,.057,.062)],[.047,.043,.036],7,23,False)
        tube([a+axis*.056,a+axis*.065],.027,15,17)
        tube([a+axis*.063,a+axis*.071],(.01,.025),11,14)
        orb(a+axis*.071+Z*.014,.006,10,8)

def mantle():
    # One of eight overlapping bronze valves. Origin at the flexor.
    rows=[]
    for z,r,w in [(0,0,.06),(.014,.046,.079),(.068,.064,.089),(.122,.052,.083),(.179,.007,.064),(.208,-.054,.043),(.222,-.082,.026)]:
        row=[]
        for j in range(24):
            a=tau*j/24
            row.append(P(w*sin(a),r+.014*cos(a)-.012*sin(a)**2,z))
        rows.append(row)
    sweep(rows,9,True,True)
    for idx in (0,3,21):
        tube([r[idx]+Y*.003 for r in rows],[.004,.006,.005,.005,.004,.003,.002],7,9)
    for row in (rows[1],rows[4]):
        orb(row[0]+Y*.005,.009,7,10)
    tube([X*-.042,X*.042],.025,11,14)

def tendril():
    path=[]
    size=[]
    for i in range(25):
        t=i/24
        r=.049*(1-.94*t)**.87
        path.append(P(.067*sin(t*5.13)*t,t*.522+.06*sin(t*3),.044*sin(6*t)-.141*t*t))
        size.append((r,r*.76))
    tube(path,size,6,15,True,.054)
    for side in (-1,1):
        for i in range(2,22,2):
            rad=size[i][0]
            q=path[i]+P(side*.36*rad,0,.62*rad)
            tube([q,q+Z*rad*.22,q+Z*rad*.35],[rad*.31,rad*.32,rad*.36],10,9)
            tube([q+Z*.34*rad,q+Z*.38*rad],rad*.21,9,8)
    tube([p-Z*size[i][0]*.72 for i,p in enumerate(path)],[r[0]*.18 for r in size],7,8)

def wick():
    # Inverted cage on the other boat, free-floating flame on the phantom tower.
    rim(-.131,.113,.041,9)
    rim(-.094,.084,.19,15)
    rim(.092,.118,.038,7)
    ring(Z*.015,.103,.006,7,20)
    for j in range(6):
        p=P(cos(j*tau/6),sin(j*tau/6))*.093
        tube([p-Z*.092,p+Z*.096],.007,11,8)
    tube([P(0,0,.11),Z*.132,Z*.18],[.106,.096,.032],9,23,True)
    orb(Z*.176,.024,7,11)

def build_nightwatch():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Counter',counter,P(-.54,-.37)),('Hand',hand,P(-.54,-.37,.058)),('Pearl',pearl,P(0,0,.21)),('Mantle',mantle,P(.37,-.29,.19)),('Tendril',tendril,P(.54,-.27,.19)),('Wick',wick,P(-.49,.2,.18))]:
        random.seed('nightwatch-'+name)
        lanterns.clear()
        export('MarineNightwatch'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Nightwatch.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
