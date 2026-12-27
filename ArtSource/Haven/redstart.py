"""Opal signalling board with tinned copper buses, rocker, folding hood and enamel semaphore."""
from soundings import *
from veranda import spar

def corner(x,y,t):
    a=t*pi*.5
    return P(x*(.493+.157*cos(a)),y*(.492+.157*sin(a)),0)
def outline():
    return [corner(x,y,k/10) for x,y in ((1,1),(-1,1),(-1,-1),(1,-1)) for k in (range(11) if x==y else range(10,-1,-1))]
def bridge():
    edge=outline()
    def loop(t,z):return [P(q.x*2.29*t,q.y*t,z) for q in edge]
    sweep([loop(t,z) for t,z in ((.872,-.392),(.96,-.337),(1,-.28),(1,-.081),(.98,-.037),(.95,-.012))],2)
    for t,z,r,c in ((1,-.181,.025,7),(.952,-.025,.038,9),(.911,0,.012,10),(.72,-.001,.013,11)):
        line=loop(t,z)
        tube(line+[line[0]],r,c,10)
    for x in (-1,1):
        for i in range(11):
            p=P(1.233*x,.084*(i-5),.009)
            tube([p-X*.084,p+X*.084],.012 if i%5 else .021,10,8)
        for y in (-1,1):
            p=P(x*1.29,y*.529,.021)
            post(p,.047,.012,9,True,13)
            post(p+Z*.009,.032,.014,7,False,8)
    for i in range(5):
        for j in range(3):
            p=P(.456*(i-2),.317*(j-1),.019)
            post(p,.136,.014,11,True,24)
            ring(p+Z*.019,.128,.007,7,23)
            for k in range(4):
                a=tau*k/4
                u=P(cos(a),sin(a))
                tube([p+u*.094+Z*.016,p+u*.113+Z*.016],.006,10,8)
            if i<4:tube([p+X*.137,p+X*.318],.006,9,8)
    for i in range(51):
        p=P((i-25)*.042,-.523,.012)
        tube([p,p+Y*(.045 if i%5==0 else .019)],.005,7,7)
def lantern_pin():
    post(P(0,0),.081,.024,9,True,24)
    post(Z*.021,.055,.043,7,True,19)
    orb(Z*.103,(.063,.063,.082),15,22)
    for i in range(7):
        p=P(cos(i*tau/7),sin(i*tau/7))
        tube([p*.056+Z*.039,p*.067+Z*.11,p*.042+Z*.18],.005,9,7)
    ring(Z*.18,.038,.011,7,22)
    post(Z*.179,.031,.017,11,True,13)
def hood():
    for s in (-1,1):
        p=P(s*.108,0,0)
        post(p,.012,.193,7,True,12)
        orb(p+Z*.199,.019,9,12)
    for j in range(7):
        a=pi*j/14
        path=[P(.211*(i/14-.5),.027*cos(i*pi/7)*sin(a),.042+.022*j+.022*cos(i*pi/7)) for i in range(15)]
        spar(path,.009,.024,1 if j%2 else 2,True)
    rail(Z*.118-Y*.031,.05,.007,9,23)
    disc(Z*.118,[(-.033,.034),(-.029,.042)],10,28)
def dial():
    post(P(0,0),.103,.032,9,True,24)
    post(Z*.028,.081,.016,11,True,24)
    ring(Z*.051,.089,.01,7,28)
    for n in range(10):
        u=P(cos(tau*n/10),sin(tau*n/10))
        tube([u*.064+Z*.047,u*.086+Z*.047],.0041,10,7)
    tube([-X*.053+Z*.06,Z*.056,X*.077+Z*.053],[.011,.012,.002],6,8)
    orb(Z*.066,.017,7,10)

def build_redstart():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Board',bridge,P(0,0)),('Pin',lantern_pin,P(-.451,0,.051)),('Blind',hood,P(0,0,.051)),('Gauge',dial,P(.45,0,.051))]:
        random.seed('redstart-'+name)
        lanterns.clear()
        export('MarineRedstart'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Redstart.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
