"""Broadclub cuttlefish with W pupil, fringe curtain, paired feeding tentacles,
chromatophore papillae and textured slabs for colour trials. Front is +Y."""
from soundings import *
from demitasse import loft

def sepia():
    shoulder=[(-.792,.012,.011),(-.742,.133,.063),(-.656,.201,.109),(-.549,.254,.161),
              (-.39,.298,.202),(-.197,.311,.213),(.036,.306,.177),(.107,.261,.128),(.139,.179,.094)]
    rows=list(loft(shoulder,5))
    def skin(y,w,h,a):
        bulge=1+.048*sin(y*8)*cos(a*6)
        return P(w*cos(a)*bulge,y,h*sin(a)*(.88+.12*sin(a))-.026*cos(y*5.1))
    sweep([[skin(y,w,h,tau*k/48) for k in range(48)] for y,w,h in rows[::-1]],6,True)
    for side in (-1,1):
        # Double membrane along the entire mantle with a rolled iridescent edge.
        fringe=[]
        for y,w,h in rows:
            edge=sin(pi*(y+.792)/.931)**.58 if -.792<y<.139 else 0
            def seam(u):
                return P(side*(w*.89+.119*u*edge+.031*u),y-.04*u,.057*u*sin(y*24)+.014*u*u)
            pts=[seam(j/8) for j in range(9)]
            fringe.append(pts+[p-Z*.008 for p in pts[::-1]])
        sweep(fringe,2,True)
        tube([q[8] for q in fringe],.008,10,10)
        for j in range(2,len(fringe)-1,3):
            tube(fringe[j][:9],.0044,10,8)
        for i in range(5):
            for a,y in enumerate(rows[3:37:2]):
                pos=skin(*y,(.26+i*.224) if side>0 else pi-(.26+i*.224))
                rr=.007+.006*random.random()
                orb(pos,(rr*.903,rr*1.28,rr*.84),10 if i==0 else 6,9)
        cheek=P(side*.155,.213,.048)
        orb(cheek,(.168,.152,.138),6,30)
        axis=P(side*.616,.721,.19).normalized()
        u=axis.cross(Z).normalized()
        v=u.cross(axis).normalized()
        c=cheek+axis*.109
        orb(c,.098,7,32)
        for j in range(3):
            hoop(c+axis*(.019+.012*j),u*(.103-j*.003),v*(.104-j*.004),.014-j*.003,6 if j==0 else 10,36)
        def pupil(t):
            x=t*.082
            z=.016*cos(6.17*t)+.004*sin(4*t)
            return c+u*x+v*z+axis*math.sqrt(.0985**2-x*x-z*z)
        tube([pupil(i*.05-1) for i in range(41)],[.004+.011*sin(pi*i/40) for i in range(41)],11,13)
        orb(pupil(.17)+v*.013+axis*.011,.009,10,14)
        for j in range(4):
            p=cheek-X*side*.049-Z*(.051-j*.031)+Y*.114
            tube([p,p+Y*.078+Z*.011,p+Y*.148+X*side*.038],[.027,.021,.009],2,11)
    orb(P(0,.217),(.182,.198,.123),6,33)
    tube([P(0,.079,-.053),P(.012,.151,-.114),P(.037,.216,-.131)],[.058,.048,.037],10,21,True)

def arm():
    points=list(loft([(0,0,0),(.014,.066,-.013),(.033,.163,-.047),(.064,.221,-.061),(.065,.291,-.043),
                      (.042,.343,-.018),(.009,.366,.021),(-.008,.352,.049),(-.013,.327,.058)],4))
    radii=[.047-.044*(j/(len(points)-1))**1.274 for j in range(len(points))]
    tube(points,radii,6,16,True)
    for sign in (-1,1):
        for j in range(3,27,2):
            p=points[j]+(X*sign*.47-Z*.854)*radii[j]
            orb(p,radii[j]*.276,10,11)
            ring(p-Z*radii[j]*.23,radii[j]*.197,radii[j]*.051,9,11)

def feeler():
    tube([Y*x+Z*.018*sin(12*x) for x in (0,.046,.127,.275,.384,.527,.579,.661,.752,.771)],
        [.025,.029,.021,.019,.021,.034,.056,.049,.03,.007],2,17,True)
    for k in range(13):
        p=P(.025*(-1)**k,.571+.013*k,-.031)
        orb(p,.016,10,10)
        ring(p-Z*.013,.009,.003,9,11)

def slate():
    # Sixteen relief channels with a polished radius around all four corners.
    pts=[]
    for k in range(84):
        a=tau*k/84
        def soft(v):return math.copysign(abs(v)**.364,v)
        pts.append(P(1.182*soft(cos(a)),1.257*soft(sin(a))))
    sweep([[p*r+Z*z for p in pts] for z,r in ((-.183,.91),(-.161,.98),(-.131,1),(-.051,1),(-.017,.981),(0,.947))],6,True)
    tube([p*.972-Z*.018 for p in pts+[pts[0]]],.017,7,11)
    for j in (-1,1):
        for i in (-1,1):
            p=P(j*.903,i*1.04)
            post(p,.066,.018,9,True,24)
            ring(p+Z*.012,.061,.012,7,22)
            tube([p+X*.042+Z*.013,p-X*.042+Z*.013],.011,11,9)

def trail():
    # Two fluted valves over a mound, with a crescent of real bite chips.
    for k in range(3):
        v=direction(k,3)
        orb(v*.155,(.298,.237,.086),4,21)
    for side in (-1,1):
        rows=[]
        for j in range(15):
            row=[]
            for i in range(41):
                a=i*pi/40
                r=(.044+j*.018)*(1+.063*cos(a*17))
                row.append(P(cos(a)*r*.842,sin(a)*r-.117,.131+side*(.045*sin(j*pi/14)+r*.257+.008*sin(a*19))))
            rows.append(row)
        for i in range(40):
            sweep([[row[i],row[i+1],row[i+1]+Z*.011,row[i]+Z*.011] for row in rows],10,True)
        for j in range(3,40,4):tube([r[j]+Z*.009 for r in rows],.006,6,9)
    for j in range(8):
        a=j*.324+.339
        v=P(cos(a),sin(a))
        orb(v*.328+Z*.049,(.036,.063,.019),11,12)
        orb(v*.39+Z*.064,(.026,.037,.031),10,12)

def build_sepia():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Mantle',sepia,P(0,0,.33)),('Arm',arm,P(.116,.298,.33)),('Feeler',feeler,P(-.1,.329,.311)),('Slate',slate,P(0,0)),('Trail',trail,P(2,0))]:
        random.seed('sepia-'+name)
        lanterns.clear()
        export('MarineSepia'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Sepia.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
