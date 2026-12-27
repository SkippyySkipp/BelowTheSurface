"""City at Two Tides. The lower promenade, gates and the bell tower niche."""
from soundings import *
from cirrus import oval

def quay():
    # Divided porphyry slabs with worn courses and a band of shipwright tiles.
    for j in range(7):
        slots=10 if j%2 else 9
        w=4.6/slots
        for i in range(slots):
            p=P((i+.5)*w-2.3,(j-3)*.467,-.083+random.uniform(-.004,.004))
            cut=.051*random.uniform(.71,1.16)
            a=w*.499;b=.233
            q=[P(x*a,y*b) for x,y in ((-1+cut,-1),(.88,-1),(1,-.76),(1,.81),(.84,1),(-.97,1),(-1,.95),(-1,-.83))]
            sweep([[p+v*r+Z*z for v in q] for r,z in ((.921,-.076),(1,-.06),(.997,.042),(.93,.073))],
                  4 if (i+j*7)%5 else 11,True)
    for s in (-1,1):
        y=s*1.553
        for h in (-.078,-.17):
            spar([P(-2.298,y,h),P(2.298,y,h)],.136,.117,7 if h<-.1 else 10)
        for i in range(16):
            p=P((i-7.5)*.28,y,-.002)
            orb(p,(.082,.036,.018),2 if i%4 else 9,10)
    for x in (-1.86,0,1.86):
        for y in (-1.391,1.39):
            p=P(x,y)
            oval(p,[(-2.781,.41),(-2.53,.427),(-.519,.273),(-.326,.353),(-.244,.484),(-.13,.486)],4,1,18)
            for z,r in ((-1.04,.342),(-.346,.374),(-.241,.494)):ring(p+Z*z,r,.044,9,23)
    # Drains with grate bars and arched braces below the pier.
    for s in (-1,1):
        tube([P(s*(.942+.938*cos(i*pi/26)),-1.396,-1.342+1.093*sin(i*pi/26)) for i in range(27)],.171,4,14,True)
        p=P(s*1.553,-.196,0)
        post(p,.193,.018,11,False,24)
        ring(p+Z*.022,.197,.017,7,22)
        for j in range(-3,4):
            length=math.sqrt(.176**2-(j*.044)**2)
            tube([p+P(j*.044,y,.023) for y in (-length,length)],.014,9,8)
    for s in (-1,1):
        p=P(s*1.923,-1.486)
        post(p,.094,.347,1,True,22)
        ring(p+Z*.263,.093,.012,7,24)
        oval(p,[(.31,.107),(.366,.121),(.38,.098),(.41,.042),(.42,.013)],7,1,25)

def archivolt():
    # A clinker-lined tide arch carries the bronze clock that records a family's choice.
    for s in (-1,1):
        p=X*(1.129*s)
        oval(p,[(-.047,.271),(.083,.314),(.17,.277),(.234,.219),(.316,.183),(1.552,.174),
                (1.628,.201),(1.653,.251),(1.797,.247)],4,1,22)
        for h,r in ((.179,.261),(.307,.207),(1.361,.187),(1.457,.187),(1.627,.226),(1.783,.257)):
            ring(p+Z*h,r,.025,7,24)
        for i in range(8):
            u=P(cos(i*tau/8),sin(i*tau/8))
            tube([p+u*.176+Z*h for h in (.316,1.617)],.023,10 if i%2 else 1,8)
        q=p-Y*.257+Z*1.336
        disc(q,[(-.026,.117),(.214,.117)],7,16)
        orb(q-Y*.041,(.089,.094,.121),15,17)
        for h in (-.117,.117):ring(q+Z*h,.127,.012,9,18)
    t=Z*1.747
    for j in range(21):
        rows=[]
        for k in range(5):
            a=pi*((j+.014)+.974*k/4)/21
            rows.append([t+P(cos(a)*r,y,sin(a)*r)
                         for r,y in ((.949,-.172),(.971,-.212),(1.29,-.212),(1.327,-.167),
                                     (1.327,.167),(1.29,.212),(.972,.212),(.953,.167))])
        sweep(rows,4 if j%3 else 10,True)
    for y in (-.219,.219):
        for r in (.978,1.269):
            tube([t+P(cos(i*pi/56)*r,y,sin(i*pi/56)*r) for i in range(57)],.037,7,10)
    q=P(0,-.241,2.849)
    disc(q,[(-.097,.322),(.022,.316)],2,42,True)
    for r,w,c in ((.309,.03,9),(.223,.016,7),(.155,.008,15)):rail(q-Y*.1,r,w,c,36)
    for i in range(16):
        p=q-Y*.099
        tube([p+spoke(tau*i/16)*r for r in (.207,.247)],.014,10,8)
    for s in (-1,1):
        v=spoke(s*.872)
        tube([q-Y*.122,q-Y*.128+v*(.179 if s==1 else .128)],.017,7,9)
    orb(q-Y*.144,.047,15,16)

def leaf():
    for s in (-1,1):
        tube([P(s*.941,0,h) for h in (0,1.667,1.91)],.041,9,12,True)
    for j in range(-8,9):
        x=j*.108
        h=1.511+.313*cos(x*1.622)
        tube([P(x,.02,z) for z in (.083,.17,h-.071,h)],.02,9,9,True)
        tube([P(x,.02,h+z) for z in (-.019,.057,.217)],[.024,.053,.004],7,9)
        if j%2==0:
            rail(P(x,-.042,.971),.117,.013,7,19)
    for h in (.089,.191,.894,1.057,1.492):
        tube([P(x,-.013,h) for x in (-.962,.962)],.032,7,10)
    p=P(0,-.066,.916)
    rail(p,.313,.029,9,34)
    rail(p,.211,.026,7,24)
    for i in range(8):tube([p+spoke(tau*i/8)*r for r in (.036,.279)],.016,9,8)
    disc(p,[(-.064,.077),(.022,.093)],15,16)

def chart():
    # Undulating vellum, inset marginal braid, perforated route and survey rose.
    rows=[]
    for j in range(26):
        y=(j/25-.5)*.643
        h=.019*sin(j*pi/13)
        rows.append([P(x,y,h+z+.034*(x/.225)**4) for x,z in [(-.241,.008),(-.201,.012),(-.15,.012),(0,.012),(.151,.012),(.207,.012),(.241,.008),(.241,0),(.208,0),(.154,0),(0,0),(-.151,0),(-.206,0),(-.241,0)]])
    sweep(rows,10,True)
    for side in (-1,1):
        y=side*.321
        tube([P(x,y,.051) for x in (-.277,-.218,.217,.277)],[.031,.057,.057,.031],10,19,True)
        for s in (-1,1):orb(P(.283*s,y,.051),.034,7,12)
    p=P(-.082,.128,.054)
    for r in (.074,.092):ring(p,r,.005,9,23)
    for j in range(8):
        v=P(cos(tau*j/8),sin(tau*j/8))
        tube([p,p+v*(.119 if j%2==0 else .068)],[.014,.003],2,8)
    for j in range(17):
        p=P(.074+.083*sin(j*.534),-.203+j*.024,.026+.016*sin(j*.34))
        orb(p,.011,6 if j%5 else 7,8)

def seedbox():
    oval(P(0,0),[(0,.136),(.027,.157),(.044,.151),(.277,.151),(.281,.159),(.296,.154)],2,1,36)
    for h in (.017,.055,.246,.291):ring(Z*h,.154,.013,7,34)
    disc(P(0,-.152,.15),[(-.022,.093),(.021,.093)],10,24)
    for s in (-1,1):
        tube([P(.057*s*sin(j*pi/19),-.177,.092+.006*j) for j in range(20)],.009,8,8)
    post(Z*.292,.146,.01,1,True,28)
    for j in range(25):
        p=P(.024*cos(j*2.395)*math.sqrt(j),.024*sin(j*2.395)*math.sqrt(j),.32+.011*sin(j*4.36))
        orb(p,(.022,.029,.031),6 if j%7 else 15,10)
    q=P(.274,0,.004)
    post(q,.167,.038,7,True,39)
    ring(q+Z*.042,.157,.011,9,34)

def key():
    tube([Y*h+Z*.042 for h in (-.296,-.276,.105,.137)],[.026,.033,.029,.019],7,23,True)
    for i in range(4):
        rail(P(0,-.066+i*.04,.042),.037,.008,9,19)
    for i in range(5):
        p=P(0,-.268+.029*i,.044)
        spar([p,p+X*(.086+.026*cos(i*3.151))],.024,.045,9,True)
    p=P(0,.241,.041)
    ring(p,.129,.025,7,32)
    ring(p,.073,.014,9,32)
    for j in range(8):
        u=P(cos(j*tau/8),sin(j*tau/8))
        tube([p+u*r for r in (.066,.128)],.013,7,9)
        orb(p+u*.143,.017,2,12)
    orb(p,(.049,.047,.039),15,16)

def build_dovecote():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Quay',quay,P(0,0)),('Arch',archivolt,P(0,2.2)),
          ('Grille',leaf,P(3,2)),('Chart',chart,P(3,0)),('Seeds',seedbox,P(4,0)),('Key',key,P(5,0))]:
        random.seed('dovecote-'+name)
        lanterns.clear()
        export('MarineDovecote'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Dovecote.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
