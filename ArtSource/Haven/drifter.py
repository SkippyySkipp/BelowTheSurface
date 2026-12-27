"""Two shore crabs. Bent joint pivots, keeled chelae and a ribbed spiral whelk."""
from soundings import *

def body(hermit=False):
    # Lower skirt, flared margin, scalloped shield and shallow dome.
    rings=[]
    for h,r in ((-.047,.43),(-.038,.69),(-.013,.93),(.009,1),(.021,.974),(.03,.97),(.063,.62),(.076,.23)):
        ringpts=[]
        for i in range(48):
            a=tau*i/48
            q=r*(1+.014*cos(12*a))
            ringpts.append(P(.111*q*cos(a)*(1-.14*sin(a)),(.083 if hermit else .1)*q*sin(a),h+.007*r*cos(2*a)))
        rings.append(ringpts)
    sweep(rings,6,True,True)
    for j in range(19):
        a=j*tau/19
        p=P(.101*cos(a)*(1-.14*sin(a)),(.076 if hermit else .092)*sin(a),.037+.007*cos(a*2))
        orb(p,(.007,.011,.008),10 if j%3 else 8,9)
    for s in (-1,1):
        p=P(s*.05,-.062,.033)
        q=p+P(s*.009,-.019,.062)
        tube([p,p+P(0,-.016,.021),q],[.018,.013,.012],6,16)
        orb(q,(.023,.019,.025),10,24)
        orb(q+P(.002*s,-.009,.002),(.019,.015,.021),2,27)
        orb(q+P(-.004,-.023,.012),.004,15,10)
        for j in (0,1):
            p=P(s*(.023-.016*j),-.062,.02)
            tube([p,p+P(.018*s,-.036,.023),p+P(.061*s,-.072,.048),p+P(s*(.139-.061*j),-.141+.03*j,.019+.053*j)],
                 [.004,.003,.002,.0009],6 if j else 8,8)
        for j in range(4):
            p=P(.014*s,-.093,.016-j*.012)
            orb(p,(.014,.012,.008),8 if j%2 else 6,10)
    if not hermit:
        for i in range(25):
            a=tau*i/25
            p=P(.059*cos(a),.056*sin(a),.061+.004*cos(2*a))
            orb(p,(.012,.018,.007),8,11)
        return
    # Logarithmic whelk growth. The lip has its own rolled edge and ridges.
    rows=[]
    for i in range(145):
        t=i/144
        a=7.5*tau*.5*t+.3
        d=X*cos(a)+Y*sin(a)
        p=P(0,.103,.252)+d*(.006+.059*t*t)-Z*(.139*t*t+.023*t)
        r=.012+.091*t*t
        rib=1+.032*cos(39*t*pi)
        rows.append([p+(d*cos(tau*k/28)+Z*(.82*sin(tau*k/28)))*r*rib for k in range(28)])
    sweep(rows,10,False,True)
    for j in range(15,144,6):
        tube(rows[j]+rows[j][:1],.0012+j*.000012,8,6)
    tube(rows[-1]+rows[-1][:1],.006,10,11)

def limb():
    a=P(.07,.011,.053);b=P(.118,.014,.012);c=P(.144,.016,-.076)
    tube([P(0,0),a*.28,a*.91,a],[.014,.019,.012,.011],6,12,True)
    tube([a,a.lerp(b,.36),b],[.012,.016,.008],8,12,True)
    orb(a,.014,10,12)
    orb(b,.011,8,12)
    tube([b,b.lerp(c,.55)+X*.007,c-X*.018],[.01,.008,.002],6,12)
    tube([c-X*.018,c-X*.023+Y*.002+Z*-.008],[.004,.001],2,10)

def pincer():
    path=[P(0,0),P(.04,-.027,.012),P(.068,-.079,.043),P(.062,-.092,.069)]
    tube(path,[.015,.024,.017,.019],8,14,True)
    orb(path[1],.022,6,15)
    p=path[-1]
    tube([p,p-Y*.022,p-Y*.052,p-Y*.067],[.025,.043,.039,.024],6,21,True)
    for s in (-1,1):
        q=p-Y*.053+Z*(.019*s)
        tube([q,q-Y*.022+Z*.011*s,q-Y*.052+Z*.009*s,q-Y*.069-Z*.012*s],[.021,.018,.011,.002],10,15)
        for i in range(4):
            orb(q-Y*(.009+.011*i)-Z*.007*s,.005,8,8)
    for i in range(6):
        orb(p+P(.009*sin(i),-.007*i,.024+.003*i),.006,8,10)

def bed():
    sweep([[P(cos(tau*i/54)*r,sin(tau*i/54)*r*.75,h) for i in range(54)]
        for h,r in ((0,.282),(.017,.328),(.049,.348),(.058,.332),(.043,.291))],0,True,True)
    for j in range(3):
        tube([P(.327*cos(tau*i/119),.244*sin(tau*i/119),.026+j*.011+.006*sin(tau*i/7+j*2.09))
            for i in range(120)],.008,12 if j%2 else 1,9)
    orb(P(0,0,.04),(.29,.217,.025),4,23)
    for i in range(9):
        a=tau*i/17
        p=P(.243*cos(a),.186*sin(a),.056)
        orb(p,(.048,.031,.026+.012*sin(i*3)),4 if i%4 else 10,11)
        if i%3==1:fern(p,.102)

def build_drifter():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Hermit',lambda:body(True),P(0,0,.148)),('Fiddler',body,P(.667,0,.148)),('Leg',limb,P(.083,0,.142)),
                        ('Claw',pincer,P(.074,-.051,.142)),('Bed',bed,P(0,0))]:
        random.seed('drifter-'+name)
        lanterns.clear()
        export('MarineDrifter'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Drifter.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
