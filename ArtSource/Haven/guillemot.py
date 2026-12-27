"""Bolted coamings for the four rail stations, and a sealed flotation sled."""
from soundings import *
from veranda import spar

def footing():
    for y in (-.179,.179):
        post(P(0,y),.071,.042,9,True,24)
        post(P(0,y,.037),.035,.494,11,True,20)
        for j in (0,1):
            ring(P(0,y,.129+j*.268),.04,.006,7,20)
        for x in (-.054,.054):orb(P(x,y,.046),.009,7,10)
    for x in (-.105,.105):
        spar([P(x,-.241,.552),P(x,.241,.552)],.061,.036,9)
    for j in range(6):
        y=-.209+j*.084
        spar([P(-.144,y,.583),P(.144,y,.583)],.078,.041,1)
        for s in (-1,1):orb(P(s*.106,y,.605),.007,7,9)
    tube([P(0,-.18,.283),P(0,.18,.283)],.026,9,12)

def net():
    footing()
    for s in (-1,1):
        p=P(0,.133*s,.68)
        ring(p,.053,.011,9)
        post(p-Z*.078,.056,.073,11,True,20)
        tube([p-Z*.029,p+Z*.294],.015,7,13)
        top=p+Z*.391
        path=[]
        for k in range(47):
            a=k*tau/46
            path.append(top+P(.105*cos(a),0,.123*sin(a)))
        tube(path,.008,9,9)
        for axis in (0,1):
            for j in range(-5,6):
                tran=j/6
                points=[]
                for k in range(-5,6):
                    u=k*.2*math.sqrt(1-tran**2)
                    x,z=(tran,u) if axis else (u,tran)
                    points.append(top+P(.105*x,-s*.068*(1-u*u-tran*tran),.123*z))
                tube(points,.0024,10 if axis else 2,6)

def jar():
    footing()
    for y in (-.129,.129):
        p=P(0,y,.607)
        post(p,.112,.194,2,True,32)
        for k in range(5):
            ring(p+Z*(.019+.045*k),.111,.008,7 if k%4==0 else 11,28)
        orb(p+Z*.197,(.11,.11,.053),3,24)
        ring(p+Z*.222,.093,.006,7,28)
        for k in range(6):
            a=tau*k/6
            tube([p+P(cos(a),sin(a),0)*r+Z*z for z,r in ((0,.111),(.2,.112),(.238,.067),(.251,.024))],.005,9,7)
        post(p+Z*.242,.041,.029,9,True,18)

def bench():
    footing()
    for j in range(4):
        p=P(-.054,-.181+.124*j,.607)
        post(p,.042,.144,8 if j%2 else 6,True,19)
        for h in (.012,.146):
            post(p+Z*h,.056,.015,7,False,23)
        for k in range(8):ring(p+Z*(.023+.015*k),.043,.0054,10 if j%2 else 2,20)
    post(P(.074,0,.605),.031,.214,9,True,16)
    tube([P(.076,0,.813),P(.08,.109,.812),P(.079,.174,.85)],[.021,.015,.009],11,13)
    for k in range(3):orb(P(.073,.159+k*.015,.85),.009,7,9)

def winch():
    footing()
    p=Z*.774
    for s in (-1,1):
        tube([p+Y*s*.144-Z*.155,p+Y*s*.144],.036,11,14,True)
        disc(p+Y*.147*s,[(-.013,.116),(0,.122),(.016,.114)],9,28)
        rail(p+Y*.147*s,.117,.011,7,36)
    disc(p,[(-.21,.035),(.209,.035)],11,22,True)
    path=[]
    for j in range(347):
        a=j*tau/22
        path.append(p+P(.077*cos(a),-.122+.245*j/346,.077*sin(a)))
    tube(path,.0088,10,7)
    tube([p+Y*.206,p+Y*.21+Z*.124,p+Y*.295+Z*.124],.018,7,13)
    disc(p+Z*.124,[(.224,.023),(.29,.027),(.309,.012)],1,15)

def raft():
    for s in (-1,1):
        path=[P(.526*s,y,z)for y,z in ((-.93,.117),(-.71,.016),(-.47,0),(.53,0),(.78,.04),(.97,.19),(1.014,.24))]
        tube(path,[.051,.163,.19,.19,.167,.111,.036],6,22,True)
        for j in (-.47,.03,.51):
            rail(P(s*.526,j),.197,.016,11,29)
    for j in range(9):
        y=-.71+j*.173
        spar([P(-.581,y,.201),P(.581,y,.201)],.163,.072,1)
        for x in (-.516,.516):orb(P(x,y,.236),.017,7,12)
    for x,y in ((.273,.224),(-.173,-.29)):
        p=P(x,y,.241)
        post(p,.24,.416,2,True,36)
        for k in range(5):ring(p+Z*(.018+.097*k),.242,.017,9 if k%2 else 7,36)
        post(p+Z*.412,.221,.031,11,True,29)
    post(P(-.376,.59,.226),.024,1.13,9,True,12)
    orb(P(-.376,.59,1.36),(.082,.082,.096),15,18)

def build_guillemot():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Rack',net,P(-1.1,0)),('Jar',jar,P(-.43,0)),('Bench',bench,P(.23,0)),('Winch',winch,P(.97,0)),('Sled',raft,P(2.4,0))]:
        random.seed('guillemot-'+name)
        lanterns.clear()
        export('MarineGuillemot'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Guillemot.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
