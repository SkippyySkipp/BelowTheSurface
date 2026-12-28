"""A model maker's loft. Lost-wax bird, castellated gears, horn lantern and inlaid oval table."""
from soundings import *
from veranda import spar

def lathe(p,profile,c,n=56,solid=True,ratio=1):
    sweep([[p+P(r*cos(tau*i/n),r*ratio*sin(tau*i/n),z) for i in range(n)] for z,r in profile],c,solid)

def desk():
    lathe(P(0,0),[(-.223,1.15),(-.211,1.52),(-.146,1.641),(-.089,1.68),(-.065,1.675),(-.022,1.741),(-.009,1.696),(0,1.641)],1,88,True,.622)
    for r,z,w,c in ((1.718,-.047,.021,7),(1.59,-.141,.029,9),(1.58,0,.006,7),(1.531,0,.0032,10),(1.061,.001,.008,9)):
        tube([P(r*cos(tau*i/88),r*.622*sin(tau*i/88),z) for i in range(89)],w,c,8)
    for j in range(48):
        a=tau*j/48
        u=P(cos(a),sin(a)*.622)
        p=u*1.393
        tube([p+Z*.003+u*.087,p+Z*.003-u*(.126 if j%4==0 else .029)],[.004,.011],10 if j%4==0 else 7,7)
        if j%4==0:
            orb(p-Z*.112+u*.271,.024,7,12)
            for s in (-1,1):tube([p+Z*.001+u*.017,p+Z*.001+u*.066+P(-sin(a),.622*cos(a))*.033*s],.006,7,7)
    for x in (-1,1):
        for y in (-1,1):
            p=P(.964*x,.442*y,-.787)
            lathe(p,[(0,.132),(.054,.145),(.091,.094),(.391,.065),(.49,.096),(.515,.155),(.671,.151)],9,24)
            for z,r in ((.079,.111),(.368,.079),(.474,.104)):ring(p+Z*z,r,.008,7,20)

def star():
    # Involute-inspired shoulders and open spoke windows.
    p=P(0,0)
    for r,z,w,c in ((.343,0,.024,7),(.338,-.025,.024,9),(.29,-.009,.012,7),(.073,0,.023,11)):
        ring(p+Z*z,r,w,c,62)
    lathe(p,[(-.065,.063),(-.039,.088),(.039,.085),(.061,.061)],9,24)
    for k in range(24):
        a=tau*k/24
        u=P(cos(a),sin(a));v=P(-sin(a),cos(a))
        spar([u*.334-Z*.012,u*.373-Z*.012,u*.398-Z*.012],.042,.049,7,True)
        if k%4==0:
            path=[u*(.065+.268*i/14)+v*(.053*sin(pi*i/14))-Z*.011 for i in range(15)]
            tube(path,[.017+.021*abs(i-7)/7 for i in range(15)],9,11,True)
            orb(u*.32+Z*.019,.019,10,10)
    post(Z*.044,.038,.051,7,True,8)

def bird():
    forms=[]
    for y,r,z in ((-.331,.017,.087),(-.241,.125,.041),(-.087,.203,0),(.061,.221,.006),(.184,.16,.049),(.245,.085,.125),(.254,.019,.168)):
        forms.append([P(cos(tau*i/36)*r,y,z+sin(tau*i/36)*r*.976) for i in range(36)])
    sweep(forms,9)
    orb(P(0,.174,.214),(.137,.159,.141),7,25)
    tube([P(0,.282,.227),P(0,.35,.213),P(0,.488,.181)],[.081,.061,.006],11,15)
    for s in (-1,1):
        eye=P(s*.123,.233,.241)
        orb(eye,.032,11,15);orb(eye+P(s*.025,.006,.012),.008,10,10)
        for k in range(9):
            p=P(.157*s,.111-.019*k,.084-.016*k)
            q=P(s*(.274-.007*k),-.113,.113-.021*k)
            e=P(s*(.119+.014*k),-.474+.027*k,.062-.012*k)
            tube([p,q,(q+e)/2,e],[.016,.044,.037,.005],9 if k%2 else 7,10)
            tube([p+X*.024*s,q+X*.043*s,e+X*.004*s],.005,10,6)
        for k in range(3):
            tube([P(0,-.144,.006),P(s*.071,-.31,.042),P(s*(.153-.052*k),-.637+.083*k,.144)],[.017,.057,.004],2,10)
        tube([P(s*.08,.041,-.08),P(s*.08,-.014,-.212),P(s*.08,.103,-.327)],[.024,.022,.014],9,11)
        tube([P(s*.08,.018,-.303),P(s*.08,.103,-.327),P(s*.08,.163,-.284)],.013,7,8)

def lanternfish():
    # A low, rolled gunwale keeps the ballast below the glowing panes. Four
    # swept vanes carry the tide, with a brass lip tracing each leading edge.
    from veranda import lantern
    lathe(P(0,0),[(0,.206),(.013,.257),(.037,.305),(.068,.328),(.093,.33),
                  (.112,.321),(.123,.307),(.132,.258),(.135,.238)],1,48)
    lathe(Z*.131,[(0,.245),(.009,.232),(.011,.143),(.021,.118),(.023,.077)],2,48)
    ring(Z*.096,.328,.009,7,48)
    ring(Z*.128,.271,.005,9,48)
    ring(Z*.144,.142,.007,7,40)
    post(Z*.144,.084,.018,9,True,28)
    lantern(Z*.398,.771)
    for j in range(8):
        a=tau*j/8;u=P(cos(a),sin(a));v=P(-sin(a),cos(a))
        orb(u*.206+Z*.14,.011,7,9)
        if j%2==0:
            blade=[u*.293+Z*.072,u*.356+v*.026+Z*.091,u*.403+v*.077+Z*.102,
                   u*.429+v*.149+Z*.112,u*.44+v*.224+Z*.127]
            tube(blade,[.023,.043,.042,.025,.005],2,10)
            tube([p+u*w for p,w in zip(blade,(.02,.042,.042,.025,.003))],
                 [.006,.007,.007,.006,.003],7,7)

def glass():
    lathe(P(0,0),[(0,.148),(.036,.151),(.062,.104),(.098,.115),(.164,.259),(.271,.36),(.361,.399),(.407,.394),(.411,.386),(.355,.383),(.281,.343),(.177,.244),(.105,.077)],8,64)
    ring(Z*.408,.392,.009,10,51)
    for j in range(21):
        a=tau*j/21
        tube([P(r*cos(a+z*1.46),r*sin(a+z*1.46),z) for z,r in ((.097,.117),(.162,.26),(.27,.362),(.36,.402),(.408,.396))],.0063,7,8)

def gazette():
    for i in range(3):
        path=[P(-.414+.046*j,.039*i,.008*i+.044*cos((j*.144+i*.116)*pi)+.019*j/18) for j in range(19)]
        spar(path,.657,.009,10,True)
    def pos(x,y):return P(x,y,.026+.044*cos(((x+.414)*.144/.046+.232)*pi)+.019*(x+.414)/.828)
    for i in range(3):
        x=-.373+i*.246
        for k in range(15):
            if i==1 and k in range(4,12):continue
            y=-.202+.0292*k
            tube([pos(x+.198*j/12,y) for j in range(13)],.0034 if k%6 else .007,2,7)
    for i in range(2):
        tube([pos(-.373+.042*j,.258+i*.026) for j in range(18)],.009,9,7)
    ring(pos(-.024,.024)+Z*.036,.074,.01,9,22)
    post(pos(-.024,.024)+Z*.016,.068,.023,6,False,24)

def build_swallow():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Basin',desk,P(0,0)),('Wheel',star,P(-.693,0,.13)),('Bird',bird,P(0,0,.379)),('Float',lanternfish,P(.82,0,.042)),('Dome',glass,P(1.73,0)),('Press',gazette,P(-1.874,0,.13))]:
        random.seed('swallow-'+name)
        lanterns.clear()
        export('MarineSwallow'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Swallow.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
