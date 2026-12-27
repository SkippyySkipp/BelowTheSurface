"""Rib vault, layered tracery, graduated plumbs, anamorphic port and twin guide derrick."""
from soundings import *
from veranda import spar

def arch():
    # A moulded two-centred arch. Six paired shafts, springing blocks and rose.
    for s in (-1,1):
        q=X*s*1.48
        for k in range(6):
            a=tau*k/6
            u=P(cos(a),sin(a),0)
            post(q+u*.137,.078,2.17,4,True,16)
        for z,r,h,c in ((0,.318,.18,4),(.154,.271,.151,9),(.274,.241,.164,4),(2.079,.281,.207,4),(2.201,.318,.115,9)):
            post(q+Z*z,r,h,c,True,24)
            ring(q+Z*(z+h),r,.021,10,24)
        for y,r,c in ((0,.193,4),(.135,.081,10),(-.135,.081,10),(-.21,.036,7)):
            path=[]
            for k in range(29):
                a=k/28
                path.append(P(s*(1.48-1.48*a*a),y,2.288+2.371*a-.254*a*a))
            tube(path,r,c,11)
        for i in range(7):
            u=P(cos(i*tau/7),sin(i*tau/7),0)
            p=q+u*.168+Z*1.916
            tube([p,p+u*.044+Z*.093,p+u*.126+Z*.171,p+u*.16+Z*.125],[.046,.083,.052,.019],9,9)
        for j in range(2):
            path=[]
            for k in range(21):
                a=k*pi/20
                path.append(P(s*(1.36-.59*k/20-.097*sin(a)),.028,2.22+.848*k/20+.211*sin(a)+.181*j))
            tube(path,.047,4 if j else 10,8)
    center=Z*3.411
    rail(center,.687,.086,4,36)
    rail(center-Y*.043,.584,.028,7,36)
    for i in range(8):
        a=tau*i/8
        u=spoke(a)
        rail(center+u*.384,.153,.021,10,17)
        tube([center,center+u*.19,center+u*.273],[.059,.031,.013],9,9)
    orb(center,(.148,.129,.148),7,19)

def portal():
    p=Z*1.113
    for r,y,w,c in ((.843,.031,.079,11),(.826,.064,.057,9),(.743,-.015,.062,7),(.681,-.036,.027,11),(.913,.114,.015,10)):
        rail(p+Y*y,r,w,c,58)
    for i in range(16):
        a=tau*i/16
        q=p+spoke(a)*.806
        disc(q,[(-.062,.039),(-.026,.046),(.043,.039)],9,10,True)
        orb(q-Y*.064,.029,7,10)
    for s in (-1,1):
        base=P(s*.563,.053,0)
        tube([base,base+Z*.426,base+Z*.795],[.078,.091,.043],11,14,True)
        post(base,.125,.064,7,True,17)
    for k in range(2):
        p=P(-.887,0,.91+.364*k)
        post(p,.061,.141,7,True,20)
        ring(p+Z*.081,.064,.013,11,19)

def plumb():
    grid=[]
    for z,r in ((0,.047),(.023,.088),(.061,.115),(.158,.142),(.267,.095),(.289,.064),(.372,.048),(.388,.037)):
        grid.append([P(r*cos(tau*k/32),r*sin(tau*k/32),z) for k in range(32)])
    sweep(grid,9)
    for z,r in ((.043,.108),(.124,.139),(.279,.077),(.36,.057)):
        ring(Z*z,r,.009,7,32)
    rail(Z*.429,.061,.016,11,22)
    for j in range(11):
        p=P(.142*cos(tau*j/11),.142*sin(tau*j/11),.149)
        orb(p,.014,10,9)

def derrick():
    for s in (-1,1):
        for y in (.27,.812):
            p=P(4.38*s,y,3.343)
            tube([p,p+Z*1.23,p-X*s*1.117+Z*2.075,P(0,y,5.45)],[.122,.121,.108,.103],11,13,True)
            for i in range(3):ring(p+Z*(.14+i*.39),.121,.017,7,22)
            tube([p+Z*1.02,p-X*s*.72+Z*1.75,P(-.017,y,5.167)],.053,9,9)
        for j in range(9):
            t=.43*j
            tube([P(s*t,.28,5.45),P(s*(t+.318),.54,5.21),P(s*t,.812,5.45)],.021,7,9)
        for j in range(2):
            y=.24+.31*j
            spar([P(4.618*s,y,3.29),P(4.436*s,y,3.29),P(4.38*s,-.17,3.29)],.106,.123,2)
        tube([P(s*4.38,.54,4.44),P(s*4.38,.54,7)],[.061,.046],9,10)
    for i in (-1,1):tube([P(i*.179,0,4.19),P(i*.179,.59,4.19),P(i*.179,.59,5.33)],.054,7,10,True)

def tile():
    post(P(0,0,0),.426,.143,4,True,30)
    post(Z*.126,.386,.099,2,True,30)
    for z,r in ((.039,.421),(.134,.421),(.223,.384)):ring(Z*z,r,.018,9,31)
    for j in range(12):
        a=tau*j/12
        u=P(cos(a),sin(a),0)
        tube([u*.218+Z*.226,u*.361+Z*.226],.012,10,8)
    ring(Z*.224,.186,.014,7,30)

def build_vesper():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Arch',arch,P(-5.34,0)),('Port',portal,P(-2.333,0)),('Plumb',plumb,P(-.631,0)),('Derrick',derrick,P(3.93,0)),('Tile',tile,P(.343,0))]:
        random.seed('vesper-'+name)
        lanterns.clear()
        export('MarineVesper'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Vesper.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
