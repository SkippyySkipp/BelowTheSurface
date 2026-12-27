"""The sounding pit. Twenty-metre basalt sleeves, suspended decompression
stations, sun glass at the last ledge and a ribbon of unnaturally large larvae."""
from soundings import *

def sleeve():
    # Linear sections are kept in the same band at both seams. An uneven
    # inner/outer profile carries the visible striation into the shaft.
    n=143
    for j in range(13):
        phase=j*11
        def wedge(k):
            a=tau*(phase+k)/n
            u=P(cos(a),sin(a))
            w=.58*sin(23*a)+.49*cos(12*a)+.27*sin(72*a)
            out=[]
            for m in range(13):
                t=m/12
                z=.35-20.7*t+sin(pi*t)*(.451*sin(a*6+m)+R(-.238,.238))
                r=9.64+.36*w+sin(pi*t)*(.327*sin(a*13+2.67*m)+.309*cos(7*a)+R(-.191,.167))
                out.append(u*r+Z*z)
            for m in range(12,-1,-1):
                t=m/12
                z=.35-20.7*t+sin(pi*t)*(.38*sin(a*6+m))
                r=12.81+w+.394*sin(pi*t)*cos(m+a*7)
                out.append(u*r+Z*z)
            return out
        sweep([wedge(k) for k in range(12)],4 if j not in (1,6,10) else 11,True,True)
        for k in (1,2,3):
            u=direction(phase+k*3,n)
            v=Z.cross(u)
            z=R(-17,-.261)
            p=u*9.699+Z*z
            tube([p+u*r+Z*h for r,h in ((.391,.76),(.003,.414),(-.291,.072),(-.278,-.461),(-.124,-1.68),(.381,-2.411))],
                [.118,.451,.513,.454,.186,.041],11 if k%2 else 4,13,True,.177)
            for t in range(4):
                orb(p-u*.692+v*R(-.243,.234)+Z*R(-.632,.034),(.069,.087,.157),8 if t else 15,10)
    # The interrupted gold line reads as a depth mark through the fog.
    for j in range(7):
        a=j*tau/7
        tube([P(9.097*cos(t+a),9.097*sin(t+a),-1.236+.164*sin(t*6)) for t in (i*.039 for i in range(15))],.054,7,9)

def rim():
    ring(Z*.171,9.418,.441,9,92)
    ring(-Z*.361,9.053,.104,7,84)
    for j in range(32):
        u=direction(j,32)
        p=u*10.61
        h=1.281+.919*sin(j*3.738)+.48*cos(j*1.495)
        tube([p+u*r+Z*z for r,z in ((.22,-1.91),(.124,-.134),(.043,.048),(-.096,h*.61),(.04,h+.464),(.219,h+.861))],
            [.803,1.258,1.346,1.173,.673,.292],4 if j%4 else 11,17,True,.136)
        if j%2==0:
            q=u*9.111
            post(q-Z*.398,.099,1.657,7,True,13)
            lantern(q+Z*1.619,1.372)
    for i in range(4):
        d=direction(i,4)
        for s in (-1,1):
            path=[d*(9.801-1.11*t)+Z*(.488+5.201*t)+Z.cross(d)*(s*(1.622-1.146*t)) for t in (0,.223,.47,.691,.81,.96,1)]
            tube(path,[.462,.413,.341,.296,.223,.112,.024],9,19,True)
        for j in range(5):
            t=.201*j
            p=d*(9.801-1.11*t)+Z*(.488+5.201*t)
            h=Z.cross(d)*(1.621-1.145*t)
            tube([p-h,p+h],.084,7,12)

def ledge():
    # A shallow scallop shell anchored to the rock on the north face.
    for k in range(13):
        a=(k-6)*.132
        p=P(0,3.46,-1.635)
        d=P(sin(a),-cos(a))
        reach=5.917-.071*(k-6)**2
        tube([p+d*(reach*t)+Z*(.082*t*t) for t in (0,.24,.46,.72,.94,1)],
            [(.124,.137),(.163,.223),(.213,.281),(.297,.326),(.338,.27),(.262,.204)],9 if k%2 else 4,14,True)
    for s in (-1,1):
        p=P(.624*s,.392,-1.396)
        tube([p+Z*z for z in (.01,.123,.221,1.71,1.863,1.973)],[.21,.29,.309,.309,.26,.159],8,24,True)
        for z in (.281,1.62):ring(p+Z*z,.317,.042,7,27)
        tube([p+P(x*s,y,z) for x,y,z in ((0,0,1.931),(-.037,0,2.341),(-.193,0,2.469),(-.585,-.241,2.219),(-.627,-.399,1.573))],.052,7,14)
        tube([p+P(.338*s,y,z) for y,z in ((-.73,.03),(-.59,.63),(.291,.841),(1.228,1.058),(2.704,1.712))],.074,9,14,True)
        lantern(p+Z*2.633,.765)
    disc(P(0,.127),[(-.196,.482),(-.111,.54),(.668,.49)],11,36,True)
    for r in (.407,.52):rail(-Y*.196,r,.042,7,39)
    for i in range(14):lug(-Y*.216+spoke(i*tau/14)*.45,.029,10)
    tube([P(0,.023,-.472),P(0,.026,-1.5)],.163,9,19,True)

def floor():
    post(-Z*1.614,10.58,1.616,11,True,62)
    for j in range(6):
        r=.541+j*1.346
        ring(Z*.113,r,.071,7 if j%2 else 8,54)
        for n in range(8):
            u=direction(n,8)
            tube([u*r+Z*.098,u*(r+1.214)+Z*.098],.071,9,13,True)
    for j in range(20):
        v=direction(j,20)
        for i in (0,1):
            p=v*(8.439+.516*i)+Z*.014
            tube([p,p+Z*.211,p+Z*R(.421,.74),p+Z*R(1.01,2.679)+v*R(-.316,.106)],
                [.637,.71,.438,.076],4,13,True,.15)
    post(Z*.086,.508,.173,9,True,33)
    orb(Z*.375,(.284,.284,.416),15,27)
    for j in range(4):
        u=direction(j,4)
        tube([u*r+Z*z for r,z in ((.465,.161),(.397,.504),(.316,.742),(.089,.862))],.035,7,13)

def shoal():
    for j in range(7):
        p=direction(j,7)*R(3.414,6.722)+Z*R(-1.839,1.437)
        t=Z.cross(p).normalized()
        u=t.cross(Z)
        tube([p+t*a+u*(.137*sin(4*a))+Z*(.173*cos(a*2)) for a in (-1.453,-1.352,-1.167,-.997,-.581,-.188,.34,.612,.813,.991)],
            [.011,.046,.049,.037,.067,.097,.116,.183,.122,.021],8,15,True)
        for i in range(7):
            a=i*.188-.679
            q=p+t*a+u*(.14*sin(4*a))+Z*(.173*cos(a*2))
            orb(q+Z*(.107+.053*a),(.034,.034,.059),15,11)

def build_chime():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Sleeve',sleeve,P(0,0)),('Rim',rim,P(0,0)),('Ledge',ledge,P(0,6.5,-9)),('Glass',floor,P(0,0,-20)),('Ribbon',shoal,P(0,0,-14))]:
        random.seed('chime-'+name)
        lanterns.clear()
        export('MarineChime'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Chime.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
