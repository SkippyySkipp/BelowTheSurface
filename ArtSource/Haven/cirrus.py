"""Whalebone airframe, rolled balloon seams, ridge town, harbor lantern, lift and pressure coach."""
from soundings import *
from veranda import spar

def oval(p,rows,c,ratio=1,n=48,solid=True):
    sweep([[p+P(r*cos(i*tau/n),ratio*r*sin(i*tau/n),z) for i in range(n)] for z,r in rows],c,solid)

def envelope():
    def point(i,j):
        t=pi*j/42
        a=tau*i/28
        r=.107+1.277*sin(t)**.853*(.914+.135*j/42)
        return P(cos(a)*r,3.46*cos(t),sin(a)*r)
    for panel in range(14):
        rings=[]
        for k in range(9):
            path=[point(panel*2+k*.25,i) for i in range(43)]
            rings.append(path+[P(p.x*.987,p.y,p.z*.987) for p in reversed(path)])
        sweep(rings,6 if panel in (0,1,5,6,7,8,12,13) else 10)
        tube([point(panel*2,i) for i in range(43)],.018,9,9)
    for j in (7,13,24,33,38):
        tube([point(i*.5,j) for i in range(57)],.027,7,9)
    for j in (0,42):disc(P(0,3.46*cos(pi*j/42)),[(-.086,.183),(.086,.183)],9,22,True)
    for s in (-1,1):
        for j in (13,24,33):
            p=point(0 if s==1 else 14,j)
            q=P(.339*s,p.y*.45,-1.754)
            tube([p,p-Z*.31,q],.02,11,10)
        path=[P(.764*s,-2.18,0),P(1.518*s,-2.974,0),P(1.493*s,-3.336,0),P(.221*s,-3.251,0)]
        sweep([[p+Z*z for p in path] for z in (-.047,.047)],2)
        tube(path,.036,9,9)
    for j in range(3):
        p=P(0,(j-1)*.519,-1.866)
        spar([p-X*.391,p+X*.391],.508,.233,1,True)
        for s in (-1,1):
            q=p+X*s*.397
            orb(q,(.063,.152,.16),7,15)
            orb(q+X*.057*s,(.041,.117,.119),2,15)
    for s in (-1,1):tube([P(.392*s,-.846,-1.76),P(.392*s,.846,-1.76)],.053,7,10)

def belfry():
    for z,r,h,c in ((0,.83,.222,4),(.167,.752,.097,9),(.241,.656,1.98,4),(2.177,.823,.142,9),(2.258,.683,1.016,1),(3.193,.797,.13,9)):
        post(Z*z,r,h,c,True,32)
        ring(Z*(z+h),r+.015,.022,7,32)
    for i in range(8):
        a=tau*i/8;u=P(cos(a),sin(a))
        post(u*.666+Z*.207,.077,2.005,10,True,14)
        p=u*.688+Z*2.734
        orb(p,(.177,.172,.362),15,18)
        post(u*.729+Z*2.286,.038,.986,7,True,14)
        for j in range(3):
            p=u*.651+Z*(.547+.517*j)+P(-sin(a),cos(a))*.196
            orb(p,(.069,.074,.126),2,12)
    oval(Z*3.296,[(0,.829),(.082,.83),(.113,.726),(.423,.371),(.811,.091),(.946,.053)],8)
    orb(Z*4.26,.132,7,16)
    for i in range(12):
        u=P(cos(i*tau/12),sin(i*tau/12))
        tube([u*.837+Z*3.377,u*.416+Z*3.708,u*.06+Z*4.21],.018,9,9)
def villa():
    for s in (-1,1):
        p=X*.651*s
        spar([p-Y*.631+Z*.674,p+Y*.631+Z*.674],.167,1.336,4,True)
        for v in (-1,1):
            q=p+Y*v*.657
            post(q,.112,1.464,9,True,16)
            for z in (.116,1.374):ring(q+Z*z,.133,.034,7,17)
    for j in (-1,1):
        p=Y*.633*j
        spar([p-X*.656+Z*.72,p+X*.656+Z*.72],.139,1.441,1,True)
        for s in (-1,0,1):
            q=p+X*s*.378+Y*.079*j+Z*.676
            disc(q,[(-.022,.157),(.022,.157)],15,23)
            rail(q+Y*.024*j,.165,.027,9,26)
    for i in range(15):
        p=Y*(i-7)*.109+Z*1.932
        path=[p-X*.822-Z*.578,p-X*.465-Z*.261,p,p+X*.465-Z*.261,p+X*.822-Z*.578]
        spar(path,.116,.089,8,True)
        tube(path,.014,7,8)
    for j in (-1,1):spar([P(-.91,j*.786,.091),P(.91,j*.786,.091)],.305,.183,4,True)
def coach():
    # Pressed curved roof and fluted wood side panels. Local Y is along the tracks.
    grid=[]
    for y in (-1.983,-1.857,1.857,1.983):
        grid.append([P(x,y,z) for x,z in ((-.538,.271),(.538,.271),(.643,.367),(.643,1.307),(.561,1.492),(.319,1.582),(0,1.613),(-.319,1.582),(-.561,1.492),(-.643,1.307),(-.643,.367))])
    sweep(grid,2)
    for k in range(9):
        a=k*pi/8
        p=P(.661*cos(a),0,1.328+.318*sin(a))
        tube([p-Y*2,p+Y*2],.019,9,9)
    for s in (-1,1):
        for z in (.367,.698,1.354):tube([P(.637*s,-1.97,z),P(.637*s,1.97,z)],.034,7,11)
        for j in range(6):
            q=P(.648*s,(j-2.5)*.584,1.017)
            for d in (-1,1):
                tube([q+Y*.214*d-Z*.253,q+Y*.214*d+Z*.253],.018,7,10)
            orb(q,(.041,.197,.244),15,17)
            for k in range(3):
                p=q+Y*(k-1)*.133-Z*.613
                tube([p,p+Z*.241],.018,9,8)
        for j in (-1,1):
            for k in (-1,1):
                p=P(.503*s,j*1.369+k*.24,.232)
                tube([p-X*.084,p+X*.084],.216,11,20,True)
                tube([p+X*.087*s,p+X*.119*s],.161,9,22,True)
                tube([p+X*.121*s,p+X*.14*s],.067,7,16)
            q=P(0,j*2.031,.857)
            for k in (-1,1):post(q+X*.473*k-Z*.582,.034,1.071,7,True,12)
            rail(q,.217,.043,7,24)
            disc(q,[(-.018,.203),(.018,.203)],11,28)
            spar([q-X*.643-Z*.629,q+X*.643-Z*.629],.238,.097,9,True)
def tunnel():
    for j in range(5):
        p=Y*(j-2)*.632
        path=[p+P(1.382*cos(pi*i/42),0,1.727*sin(pi*i/42)) for i in range(43)]
        tube(path,.073,9,12,True)
        for i in range(7):
            q=path[3+6*i]
            orb(q,(.096,.132,.095),15,12)
    for i in range(12):
        a=pi*i/11
        q=P(1.38*cos(a),0,1.724*sin(a))
        tube([q-Y*1.32,q+Y*1.32],.022,7,9)
    for s in (-1,1):
        p=X*.516*s
        spar([p-Y*1.38,p+Y*1.38],.131,.123,11,True)
        tube([p-Y*1.36+Z*.057,p+Y*1.36+Z*.057],.041,7,9)

def organ():
    for i in range(13):
        path=[]
        for j in range(35):
            a=tau*j/34
            d=1.521+.106*sin(6*a+.82*i)+.232*sin(i*.647)
            path.append(P(cos(a)*d,(i-6)*.453+.072*sin(a*7),sin(a)*d))
        tube(path,.248,6,13,True)
    for u in range(13):
        path=[]
        for j in range(30):
            a=tau*u/13+.031*j
            path.append(P(1.311*cos(a),(j-15)*.176,1.311*sin(a)))
        tube(path,.039,9 if u%2 else 10,9)
        for p in path[1::6]:orb(p,.073,15,12)

def build_cirrus():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Envelope',envelope,P(-4.5,0,3)),('Tower',belfry,P(-1.51,0)),('Home',villa,P(.551,0)),('Coach',coach,P(3,0)),('Tube',tunnel,P(6,0)),('Pulse',organ,P(10,0,2))]:
        random.seed('cirrus-'+name)
        lanterns.clear()
        export('MarineCirrus'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Cirrus.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
