"""Channel markers, service rings, eroded channel stacks and an orchid house on two pontoons."""
from soundings import *
from veranda import spar

def funnel():
    for y in (-1.37,0,1.37):
        rail(P(0,y),1.85,.084,9 if y==0 else 7,56)
        rail(P(0,y),1.936,.034,11,56)
    for k in range(16):
        a=tau*k/16
        p=P(cos(a),0,sin(a))*1.858
        tube([p-Y*1.5,p+Y*1.5],.049,2,10,True)
        for s in (-1,1):
            end=p+Y*s*1.39
            disc(end,[(-.117,.078),(.118,.078)],7,12,False)
            orb(end+Y*s*.126,.062,15 if k%2 else 6,10)
        for s in (-1,1):
            tube([p,p+Y*s*.61+Z*.073,p+Y*s*1.24],.021,10,7)
    disc(P(0,0,-1.813),[(-.17,.186),(.19,.186)],9,24,True)
    for k in range(4):
        a=k*tau/4
        u=P(cos(a),0,sin(a))
        tube([P(0,-.22,-1.813),P(0,-.22,-1.813)+u*.171],.018,7,9)
    rail(P(0,-.22,-1.813),.19,.026,6,29)

def beacon():
    for z,r,h,c in ((-.41,.245,.373,11),(-.113,.371,.184,9),(-.092,.33,.45,6),(.308,.259,.146,10),(.376,.132,.88,2),(1.246,.168,.193,15)):
        post(P(0,0,z),r,h,c,True,32)
    for i in range(3):
        ring(P(0,0,-.014+.158*i),.34,.018,7,36)
    for i in range(8):
        u=P(cos(tau*i/8),sin(tau*i/8),0)
        tube([u*.207+Z*.362,u*.168+Z*.52,u*.143+Z*1.21,u*.181+Z*1.229,u*.18+Z*1.428,Z*1.531],.013,9,8)
    for z in (1.229,1.421):ring(Z*z,.18,.018,7,32)
    for i in range(3):
        p=Z*(.604+.204*i)-Y*.157
        tube([p-X*.116,p+Z*.073,p+X*.116],.032,15,9)

def stack():
    course=[]
    for j in range(22):
        t=j/21
        ringPts=[]
        for k in range(33):
            a=k*tau/33
            r=(1.69-1.03*t-.554*t**11)*(1+.12*cos(7*a+.46*t)+.072*cos(4*a)+.085*cos(37*t+a)+.047*cos(44*a+t))
            ringPts.append(P(cos(a)*r+.176*t*t,sin(a)*r,t*7.83-5+.146*sin(3*a+4*t)))
        course.append(ringPts)
    sweep(course,4)
    for j in range(19):
        a=j*2.4
        u=P(cos(a),sin(a),0)
        p=u*(.83+.212*sin(j)) + Z*(.17+1.64*sin(j*3.3))
        orb(p,(.29,.314,.379),4,13)
        for k in range(5):
            q=p+u*.231+Z*.075*k
            orb(q,(.091,.09,.063),10 if k%2 else 8,8)

def scow():
    for s in (-1,1):
        path=[P(s*.884,y,z) for y,z in ((-3,.453),(-2.746,.175),(-2.513,.038),(2.231,.038),(2.57,.18),(2.883,.37),(2.953,.473))]
        tube(path,[.05,.227,.366,.366,.318,.186,.043],2,27,True)
        for y in (-2,-1.3,.13,1.3,2.09):rail(P(.884*s,y,.033),.369,.027,7,30)
        tube([P(.81*s,2.013,.446),P(.78*s,2.61,.627),P(.23*s,2.973,.561),P(0,3,.55)],.045,9,12)
    for j in range(21):
        y=-2.25+.224*j
        spar([P(-1.17,y,.427),P(1.17,y,.427)],.218,.112,1,True)
        for s in (-1,1):
            orb(P(.89*s,y,.49),.026,7,10)
    for y in (-1.71,-.836,0,.836,1.71):
        path=[P(.973*cos(pi*k/32),y,.529+1.946*sin(pi*k/32)) for k in range(33)]
        tube(path,.049,9 if y else 7,12)
        for j in (3,8,16,24,29):orb(path[j],.079,7,13)
    for k in range(11):
        q=P(.973*cos(pi*k/10),0,.531+1.946*sin(pi*k/10))
        tube([q-Y*1.83,q+Y*1.83],.027,7 if k%2 else 9,9)
    ring(P(0,3,.552),.107,.026,7,24)
    post(P(-.914,-2.037,.46),.061,.85,9,True,18)

def panes():
    for j in range(10):
        a0=pi*j/10
        rows=[]
        for k in range(8):
            a=a0+pi*k/70
            p=P(.965*cos(a),0,.531+1.921*sin(a))
            n=P(cos(a),0,.49*sin(a))
            rows.append([p-Y*1.705,p-Y*1.705-n*.019,p+Y*1.705-n*.019,p+Y*1.705])
        sweep(rows,3)
    for y in (-1.707,1.707):
        tube([P(-.971,y,.556),P(.971,y,.556)],.024,9,9)

def mast():
    post(P(0,0,0),.048,2.313,1,True,18)
    for i in range(6):ring(P(0,0,.232+i*.346),.052,.009,7,21)
    orb(Z*2.33,.127,15,17)
    for i in range(2):
        tube([Z*(1.755+.282*i),Z*(1.707+.254*i)-Y*.726],[.136,.016],6 if i==0 else 10,16)

def build_osprey():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Tube',funnel,P(-7,0)),('Mark',beacon,P(-3,0)),('Stack',stack,P(3,0)),('Barge',scow,P(0,0)),('Glass',panes,P(0,0)),('Mast',mast,P(-.914,-2.037,1.297))]:
        random.seed('osprey-'+name)
        lanterns.clear()
        export('MarineOsprey'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Osprey.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
