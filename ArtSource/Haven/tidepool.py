"""Saltwater garden. Amphitheatre of fluted stone, reclaimed hull bands and a reed bed."""
from gannet import *

def edge(a,s=1):
    return P(1.47*cos(a),.914*sin(a))*s

def voussoir(a,b,bottom,height,c,solid=True):
    # Radiused corner cuts on each piece, wider mortar lines along the cap.
    rings=[]
    for i,k in [(0,.026),(.023,.006),(.066,0),(.24,0),(.45,-.004),(.68,0),(.94,0),(.98,.005),(1,.025)]:
        t=a+(b-a)*i
        rings.append([edge(t,r)+Z*(bottom+h*height) for r,h in
            [(.905+k,.09),(.928+k,0),(1-k,0),(1.02-k,.075),(1.025-k,.92),(1-k,1),(.917+k,1),(.895+k,.9)]])
    sweep(rings,c,solid,True)

def plinth():
    sweep([[edge(tau*j/68,r)+Z*z for j in range(68)] for r,z in
        [(.91,.004),(.962,.033),(.978,.085),(.967,.134),(.951,.146)]],4,True,True)
    for i in range(29):
        if 17<=i<=21:continue
        voussoir(tau*i/29+.001,tau*(i+1)/29-.001,.084,.425+.026*sin(i*11),4 if i%4 else 3)
    for k in range(53):
        a=k*2.39996
        p=edge(a,.76+.12*sin(k*11))+.131*Z
        orb(p,(.105+.03*cos(6*k),.082,.073+.025*cos(4*k)),4 if k%3 else 3,10)
    for j in range(7):
        a=j*tau/7
        shell(edge(a,.73)+Z*.17,.117,10)

def fallen():
    for j in range(7):
        basalt(P(-.79+.168*j,-.716-.06*sin(j),.091),.159,.19,.204+.081*cos(j*7),j)
    for i in (0,1):
        p=P(-.54+1.48*i,-.57,.212)
        q=P(1.13-i,-.22+.43*i,.483)
        beam(p,q,.171,.065,i,False,.042)
        for k in (.119,.144,.91,.933):
            a=p.lerp(q,k)
            tube([a-Y*.079,a+Y*.079],.013,9,9)

def bands():
    for i in range(17,22):
        voussoir(tau*i/29+.001,tau*(i+1)/29-.001,.084,.425+.026*sin(i*11),1)
    for h in (.161,.467,.514):
        p=Z*h
        hoop(p,1.508*X,.939*Y,.022,9 if h==.161 else 7,98)
        for j in range(24):
            orb(p+edge((j+.5)*tau/24,1.03),.018,9 if h==.514 else 7,8)
    for i in range(24):
        a=i*tau/24
        voussoir(a+.001,a+tau/24-.001,.499,.144,2 if i%4 else 1)
        for j in (.27,.73):
            p=edge(a+j*tau/24,.951)+.642*Z
            post(p,.014,.007,7,False,9)
    for s in (-1,1):
        p=P(1.29*s,.335,.493)
        tube([p,p+Z*.167,p+Z*.296],[.077,.08,.057],9,23,True)
        for z in (.17,.284):hoop(p+Z*z,X*.069,Y*.069,.012,7,24)

def reeds():
    for s in (-1,1):
        p=P(1.29*s,.335,.771)
        tube([p,p+Z*.035,p+Z*.106,p+Z*.143],[.051,.083,.11,.097],2,24,True)
        hoop(p+.139*Z,.098*X,.098*Y,.011,7,32)
        for k in range(16):
            d=direction(7*k,16)
            blade(p+Z*.124,d*(.24-.008*k),.178+.021*k,.037,6 if k%3 else 2)
            if k%3==0:
                q=p+d*.177+Z*(.62+.15*sin(3*k))
                tube([p+Z*.106,p+d*.055+Z*.39,q],[.014,.01,.006],6,9)
                tube([q-Z*.04,q,q+Z*.101,q+Z*.114],[.009,.022,.018,.009],0,10)
        for i in range(4):
            pad=P(s*(1.01-.128*i),.284+.24*sin(i*2),.579+.009*(i%3))
            r=.133+.032*cos(i*4)
            orb(pad,(r,r*.89,.015),6,24)
            for n in range(9):
                d=direction(n,9)*r
                tube([pad+Z*.015,pad+d*.59+Z*.012,pad+d*.883+Z*.005],[.0028,.002,.001],2,5)
            if i%2:continue
            for j in range(16):
                blade(pad+Z*.009,direction(j*7,16)*(.085-.003*j),.021+.0054*j,.024,10 if j<9 else 7)
            orb(pad+.065*Z,.028,7)
    for i in range(4):
        p=edge(1.11+.37*i,.841)+.151*Z
        fern(p,.13)

def build_tidepool():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn in [('Stone',plinth),('Debris',fallen),('Frame',bands),('Reeds',reeds)]:
        random.seed('tidepool-'+name)
        lanterns.clear()
        export('MarineTidepool'+name,fn,0)
        for ob in bpy.context.selected_objects:
            if name=='Debris':ob.hide_set(True)
            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Tidepool.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
