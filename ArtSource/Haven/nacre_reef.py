"""Sea caves in weathered nacre, two lit sea fans and a rippled shell bank."""
from soundings import *

def tunnel():
    # Natural through arch worn out of the nacre of a giant shell. Partly buried feet.
    def point(k,a,r):
        low=.041*sin(a*7+k*.5)+.026*cos(13*a+k*.83)
        return P((r+low)*cos(a)+.155*sin(a)+k*.089,.752*k+.059*cos(a*6+k*3),
                 (r*.777+low)*sin(a)+.21+.07*cos(a*3)*sin(a))
    grid=[]
    for j in range(57):
        a=-.272+(pi+.544)*j/56
        row=[]
        for y,r in ((-1,.942),(-.97,1.056),(-.86,1.103),(-.48,1.183),(.24,1.163),(.73,1.135),(.94,1.041),(1,.932),
                    (.984,.851),(.728,.792),(.163,.727),(-.499,.774),(-.883,.813),(-.97,.874)):
            row.append(point(y,a,r))
        grid.append(row)
    sweep(grid,10,True)
    for k in range(17):
        v=-.951+k*.114
        r=1.073+.139*sin(k*pi/16)
        path=[point(v,-.197+j*(pi+.394)/45,r) for j in range(46)]
        tube(path,.019 if k%5 else .039,6 if k in (1,6,11,16) else 10,10)
    for j in range(25):
        a=j*pi/24
        p=point(-.954,a,1.075)
        orb(p,(.047,.041,.069),9 if j%5==0 else 10,13)
    for side in (-1,1):
        for j in range(18):
            q=P(side*(.969+.107*sin(j*2.45)),.76*cos(j*1.849),.091+.116*sin(j*.785))
            orb(q,(.247,.152,.162),4 if j%3 else 9,12)

def fan():
    for i in range(3):
        p=X*(i-1)*.104
        orb(p,(.14,.124,.107),4,14)
    def branch(p,a,r,h,k):
        v=P(sin(a),.23*sin(a*3+h),cos(a))
        end=p+v*h
        tube([p,p+v*h*.26+Y*h*.112,p+v*h*.57+X*.027,end],[r,r*.91,r*.754,r*.44],2 if k>2 else 6,10,True)
        if k==0:
            for j in range(3):
                twig=end+direction(j,3)*.031+Z*.034
                tube([end,twig],[.013,.008],6,8)
                orb(twig,.016,10,9)
            return
        for s in (-1,1):
            branch(end,a*.87+s*(.251+.12*random.random()),r*.704,h*(.71+.16*random.random()),k-1)
        if k==2:
            for j in range(1,4):
                v=p.lerp(end,j*.22)
                orb(v+Y*r*.75,(.016,.02,.021),10,10)
    for j in range(3):
        branch(P(.088*(j-1),0,.046),(j-1)*.729,.068,.46 if j==1 else .318,4)

def bank():
    for j in range(5):
        rows=[]
        for i in range(61):
            x=(i-30)*.173
            def pt(u):
                y=(j-2)*.847+.452*u
                z=.044*sin(x*3+y*4)+.045*cos(y*2.83-x*2.12)+.031*sin(x*6+y*13)
                return P(x,y,z)
            rows.append([pt(u*.2-1) for u in range(11)]+[pt(1)-Z*.671,pt(-1)-Z*.671])
        sweep(rows,4,True)
    for j in range(165):
        p=P(random.uniform(-4.9,4.9),random.uniform(-1.84,1.84),.043)
        a=random.uniform(.039,.136)
        orb(p,(a*1.35,a*.924,a*.673),9 if j%7==0 else 4 if j%3 else 10,10)
    for j in range(49):
        p=P(random.uniform(-4.9,4.9),random.uniform(-1.76,1.76),.084)
        tube([p,p+X*.062+Z*.037,p+X*.139+Y*.042,p+X*.162+Y*.074+Z*.088],[.019,.036,.025,.01],10,10)

def build_nacre():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Tunnel',tunnel,P(0,0)),('Fan',fan,P(-2,0)),('Bank',bank,P(0,0,-.087))]:
        random.seed('nacre-'+name)
        lanterns.clear()
        export('MarineNacre'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Nacre.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
