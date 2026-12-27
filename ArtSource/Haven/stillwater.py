"""Stillwater Quay. 6 m piles, buoyant market barges, bridge, repair shop,
lens tower, keeper and a traveling bell-diving merchant. All altitudes from the deck."""
from soundings import *
from veranda import spar, binding, lantern

def pontoon():
    for j in range(20):
        y=j*.3-2.85
        span=min(2.998,3.05-.76*max(0,abs(y)-2.42))
        spar([P(-span,y,-.075),P(span,y,-.075)],.294,.15,1 if j%4 else 0,True)
        for s in (-1,1):
            post(P((span-.187)*s,y,-.001),.022,.009,11,False,7)
    for side in (-1,1):
        for i in range(2):
            q=X*side*(1.6+i*.97)
            tube([q+Y*y-Z*.773 for y in (-2.85,-2.724,-2.55,2.55,2.724,2.85)],
                [.271,.433,.493,.493,.433,.271],2 if i else 9,24,True)
            for y in (-2.21,-.86,.86,2.21):
                hoop(q+Y*y-Z*.773,X*.497,Z*.497,.035,7,22)
        for sig in (-1,1):
            q=P(2.54*side,2.54*sig)
            post(q-Z*1.26,.165,2.31,0,True,14)
            for z in (-.35,.17,.844):binding(q+Z*z,.163,3,.024)
            post(q+Z*.99,.189,.065,7,False,15)
            lantern(q+Z*1.292,.702)
        for dim in (0,1):
            q=(X if dim else Y)*side*2.877
            v=(Y if dim else X)
            spar([q-v*2.63-Z*.183,q+v*2.63-Z*.183],.23,.226,0,True)
            for j in (-1,1):
                p=q+v*j*1.92
                tube([p+Z*.126,p-Z*.044+q*.086,p-Z*.51+q*.126],.029,10,10)
                hoop(p-Z*.375+q*.118,v*.249,Z*.29,.082,11,22)
    for i in (-1,1):
        tube([P(i*1.29,-2.667,.1)+X*t for t in (-.25,.25)],.05,7,13)
        post(P(i*1.29,-2.667),.073,.14,9,True,12)

def span():
    for i in range(15):
        y=-1.4+.2*i
        spar([P(-1.031,y,-.06),P(1.031,y,-.06)],.194,.119,0 if i%3 else 1,True)
        for s in (-1,1):
            post(P(s*.92,y),.025,.009,7,False,8)
    for s in (-1,1):
        x=s*.959
        spar([P(x,-1.5,-.13),P(x,1.5,-.13)],.135,.193,0,True)
        for y in (-1.411,0,1.411):
            p=P(x,y)
            post(p,.049,.873,7,True,12)
            orb(p+Z*.861,.069,9,12)
        for z in (.392,.855):
            tube([P(x,1.409*i/12,z-.123*abs(sin(pi*i/12))) for i in range(-12,13)],.026,10,9)

def sail():
    # A two-tone tensile canopy with rope welts and weighted tassels.
    for x in (-1.788,1.788):
        for y in (-1.073,1.073):
            p=P(x,y)
            post(p,.076,2.822,0,True,16)
            binding(p+Z*1.71,.079)
            post(p+Z*2.77,.109,.119,7,False,16)
            orb(p+Z*2.93,.116,9,14)
        tube([P(x,-1.073,2.762),P(x,1.073,2.762)],.053,7,14)
    for k in range(12):
        def panel(u,v):
            x=-1.938+.323*(u+k)
            y=v*1.327
            drop=.166*cos(x*.849)+.043*sin(u*pi)
            return P(x,y,2.723+.45*(1-v*v)-drop-.058*abs(v)**8*sin(pi*u))
        strips=[]
        for v in range(-10,11):
            strip=[panel(a/6,v/10) for a in range(7)]
            strips.append(strip+[p-Z*.018 for p in reversed(strip)])
        sweep(strips,6 if k%2 else 10,False,True)
        tube([panel(0,v/10)+Z*.009 for v in range(-10,11)],.011,7,8)
        for d in (-1,1):
            tube([panel(a/16,d)-Z*(.077*sin(a*pi/16)) for a in range(17)],.014,0,8)
        if k%3==0:
            p=panel(.5,-1)-Z*.12
            tube([p,p-Z*.159],[.016,.035],7,11)
    for z in (.059,.233,.436,.639,.824):
        spar([P(-1.669,-.88,z),P(1.669,-.88,z)],.234,.213,2 if z>.15 else 9,True)
    for y in (-.72,-.91,-1.1):
        spar([P(-1.804,y,.969),P(1.804,y,.969)],.186,.087,0,True)
    for side in (-1,1):
        p=P(1.47*side,-.887,1.01)
        post(p,.153,.042,7,False,18)
        lantern(p+Z*.351,.95)
        for j in range(3):
            q=P(side*(1.092-.209*j),-.964,1.01)
            post(q,.086,.121+.08*j,9,False,13)
            ring(q+Z*(.124+.08*j),.085,.006,7,24)
            post(q+Z*(.126+.08*j),.062,.029,6,False,12)

def lighthouse():
    # Open trellis, internal iron stair and polished Fresnel lantern.
    post(P(0,0),1.194,.42,9,True,30)
    for i in range(6):
        u=P(cos(i*tau/6),sin(i*tau/6))
        v=P(cos((i+1)*tau/6),sin((i+1)*tau/6))
        def beamAt(t,d):return d*(1.04-.081*t)+Z*t
        tube([beamAt(t,u) for t in (.11,.55,2.98,5.49,5.76)],[.163,.13,.092,.086,.113],2,14,True)
        for j in range(3):
            z=.4+j*1.717
            tube([beamAt(z,u),beamAt(z+1.715,v)],.041,7,10)
            tube([beamAt(z,v),beamAt(z+1.715,u)],.033,9,10)
        for h in (5.938,6.344):tube([u*.995+Z*h,v*.995+Z*h],.028,7,11)
        post(u*.995+Z*5.646,.038,.715,9,True,10)
    post(Z*.28,.16,5.389,11,True,15)
    for i in range(29):
        z=.392+.177*i
        u=P(cos(.55*i),sin(.55*i))
        spar([u*.123+Z*z,u*(.865-.065*z)+Z*z],.24,.058,1,True)
    for z,h,r,c in [(5.478,.188,1.164,0),(5.649,.073,1.207,7),(5.72,.221,.74,9),(5.94,.16,.62,2),
                    (6.1,1.32,.463,15),(7.38,.12,.794,7)]:
        post(Z*z,r,h,c,True,32)
    for i in range(12):
        ring(Z*(6.154+.103*i),.461,.024,10 if i%4 else 7,36)
    for i in range(8):
        post(P(.581*cos(i*tau/8),.581*sin(i*tau/8),5.966),.042,1.456,7,False,11)
    tube([Z*z for z in (7.48,7.59,7.688,7.87,8.41)],[.774,.777,.598,.347,.04],8,32,True)
    orb(Z*8.382,.112,7,19)

def keeper():
    # Weather cape, waxed apron, hard hat and pieced face shield.
    for s in (-1,1):
        x=s*.167
        tube([P(x,.06,0),P(x,.04,.081),P(x,0,.46),P(x,0,.89)],[.085,.123,.117,.159],2,18,True)
        orb(P(x,-.061,.103),(.136,.194,.106),11,16)
        for z in (.277,.336):ring(P(x,0,z),.124,.013,9,20)
        # Padded shoulder, accordion elbow, storm cuff, stitched hand and thumb.
        path=[P(s*x,y,z) for x,y,z in ((.217,.008,1.36),(.278,.012,1.331),(.325,.009,1.292),
            (.359,-.001,1.231),(.365,-.023,1.186),(.357,-.061,1.143),(.336,-.11,1.111),
            (.316,-.16,1.081),(.264,-.245,1.046),(.227,-.327,1.033))]
        tube(path,[.121,.133,.144,.137,.129,.131,.126,.113,.111,.092],6,28,True)
        for i in (3,5,6,7,8):
            d=(path[i+1]-path[i-1]).normalized()
            r=[.145,.141,.133,.132,.124][(3,5,6,7,8).index(i)]
            tube([path[i]+d*t for t in (-.023,0,.023)],[r-.015,r,r-.011],7 if i>6 else 6,22)
        orb(P(s*.205,-.36,1.04),(.091,.106,.074),11,20)
        orb(P(s*.128,-.389,1.059),(.036,.062,.035),11,16)
        for j in range(4):
            d=.023*(j-1.5)
            orb(P(s*(.21+1.59*d),-.447+.361*d,1.024),(.022,.057,.032),11,14)
        tube([P(s*x,y,z) for x,y,z in ((.212,-.13,1.407),(.188,-.24,1.332),
            (.155,-.27,1.265),(.129,-.276,1.162),(.126,-.267,1.051),(.113,-.262,.97))],.027,0,13)
        orb(P(.135*s,-.291,1.201),(.045,.019,.051),7,17)
        tube([P(.29*s,.054,1.69),P(.346*s,.058,1.618),P(.331*s,.125,1.514),
              P(.235*s,.23,1.406),P(.145*s,.286,1.24),P(.112*s,.277,1.104)],.022,11,12)
    tube([Z*z for z in (.563,.62,.932,1.189,1.358,1.464)],[.323,.35,.271,.304,.338,.19],8,30,True)
    for z,r in ((.606,.349),(.97,.293),(1.416,.276)):ring(Z*z,r,.026,9,35)
    for j in range(3):
        orb(P(0,-.298,1.056+j*.094),.024,7,12)
    for k in range(2):
        tube([P(.165*cos(t),-.301+.044*cos(t)**2,1.262+.04*k-.073*sin(t))
              for t in (pi*j/24 for j in range(25))],.007,7,8)
    m=P(0,-.331,1.201)
    disc(m,[(-.024,.047),(.012,.051)],7,20)
    disc(m,[(-.027,.031),(-.024,.035)],2,20)
    rail(m-Y*.029,.026,.003,7,18)
    tube([Z*1.39,Z*1.495],[.29,.245],7,24,True)

def helmet():
    orb(Z*.223,(.282,.261,.293),9,32)
    for side in (-1,1):
        tube([P(side*x,0,.218) for x in (.195,.236,.304,.319)],[.125,.121,.1,.087],7,20,True)
        tube([P(side*.31,0,.218),P(side*.334,0,.218)],.069,2,15)
        tube([P(side*.297,0,.202),P(side*.331,.089,.03),P(side*.276,.142,-.092)],.024,11,11)
    tube([P(0,y,.221) for y in (-.133,-.21,-.264,-.277)],[.198,.209,.191,.163],11,26,True)
    hoop(P(0,-.27,.221),X*.177,Z*.177,.029,7,32)
    for i in range(12):
        orb(P(.191*cos(i*tau/12),-.292,.221+.191*sin(i*tau/12)),.014,9,10)
    for s in (-1,1):
        orb(P(s*.075,-.278,.237),(.028,.011,.048),15,13)
    tube([Z*t for t in (.418,.436,.452,.489,.534)],[.303,.319,.267,.181,.071],6,24,True)
    ring(Z*.436,.295,.018,9)
    orb(Z*.541,.053,7,13)

def build_stillwater():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Pontoon',pontoon,P(0,0)),('Span',span,P(0,-4.5)),('Sail',sail,P(0,1)),('Tower',lighthouse,P(4,1)),('Keeper',keeper,P(0,.82)),('Helmet',helmet,P(0,.82,1.47))]:
        random.seed('stillwater-'+name)
        lanterns.clear()
        export('MarineStillwater'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Stillwater.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
