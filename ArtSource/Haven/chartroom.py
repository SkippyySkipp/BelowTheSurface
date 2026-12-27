"""Deep Current north archive. Radial framing, patinated lantern roof, map
relief, two specimen plinths and an independently driven brass armillary."""
from soundings import *
from veranda import spar,binding,lantern,direction

def rise(i,n=16):return direction(i+4,n)
def deck():
    for j in range(35):
        y=(j-17)*.26
        w=math.sqrt(4.69**2-(abs(y)+.13)**2)
        spar([P(-w,y,-.083),P(w,y,-.083)],.255,.165,0 if j%6 else 1,True)
        for s in (-1,1):
            post(P(s*(w-.11),y),.017,.007,7,False,9)
    for i in range(16):
        u=rise(i)
        q=u*4.04
        tube([q+Z*z for z in (-3.861,-3.529,-.39,-.26)],[.168,.223,.254,.37],0,16,True)
        tube([q-Z*1.59,q-Z*.341],[.293,.343],11,20,True)
        for z in (.451,1.303,1.551):ring(q-Z*z,.35-z*.035,.029,9,22)
        binding(q-Z*.76,.256,3,.029)
        tube([u*1.3-Z*.25,u*4.557-Z*.227],.146,9,12,True)
        v=rise(i+1)
        a,b=u*4.59,v*4.59
        spar([a-Z*.246,b-Z*.246],.273,.399,9,True)
        if i in (7,8):continue
        for z,c in ((.165,2),(.436,2),(.596,7)):
            spar([a+Z*z,b+Z*z],.182,.11 if c==7 else .27,c,True)
        for z in (.856,1.086):tube([a+Z*z,b+Z*z],.034,7,12)
        if i%2==0:continue
        orb((a+b)*.5+Z*.284-u*.102,(.065,.065,.065),7,14)
    post(-Z*.302,4.614,.118,0,True,64)
    ring(P(0,0,.004),2.3,.016,7,100)
    ring(P(0,0,.004),2.46,.016,7,100)
    for j in range(48):
        d=direction(j,48)
        tube([d*2.32,d*(2.44 if j%4==0 else 2.38)],.013,10,8)

def vault():
    for i in range(16):
        if i==8:continue
        u=rise(i)
        q=u*4.578
        tube([q+Z*z for z in (0,.18,.64,.78,2.39,2.52,3.12)],
             [.19,.166,.153,.111,.093,.13,.167],1,16,True)
        for z,r in ((.124,.19),(.627,.174),(.742,.159),(2.395,.147),(2.533,.168),(2.967,.188)):
            post(q+Z*z,r,.062,7,False,16)
        if i%2==1:
            lantern(q-u*.218+Z*2.15,.773)
            tube([q+Z*2.48,q-u*.21+Z*2.412],.034,9,11)
        if i==7:continue
        nxt=rise(i+1)*4.578
        for dz,c in ((0,9),(-.097,7)):
            arch=[q.lerp(nxt,j/18)+Z*(2.255+.589*math.sqrt(max(0,1-(j/9-1)**2))+dz) for j in range(19)]
            tube(arch,.082 if c==9 else .025,c,11,c==9)
        spar([q+Z*3,nxt+Z*3],.271,.225,2,True)
        orb(q.lerp(nxt,.5)+Z*2.887,(.096,.096,.126),10,12)
    for s in (-1,1):
        q=rise(8+s)*4.578
        tube([q+Z*2.358,P(-s*.86,-4.426,2.911),P(-s*.274,-4.53,3.032)],
             [.075,.117,.094],7,12,True)
    for i in (-1,1):
        tube([P(i*.38,-4.31,3.08),P(i*.319,-5.114,3.269)],.061,9,13,True)
    for r,h in ((4.933,3.014),(4.97,3.117),(1.01,5.026)):
        ring(Z*h,r,.076,7,96)
    # Closed folded copper wedges. Stepped profiles form an annular skylight.
    rows=[(4.964,3.07),(4.71,3.128),(4.24,3.196),(3.6,3.385),(2.95,3.68),
          (2.53,3.994),(1.85,4.571),(1.396,4.86),(.977,5.014)]
    for i in range(32):
        ribs=[]
        for r,z in rows:
            sweep_line=[direction(i+j/4,32)*r+Z*(z-.066*sin(j*pi/4)) for j in range(5)]
            ribs.append(sweep_line+[q-Z*.079 for q in reversed(sweep_line)])
        sweep(ribs,8 if i%4 else 2,True)
        tube([direction(i,32)*r+Z*z for r,z in rows],.042,9,10)
        if i%2==0:
            tube([direction(i,32)*r+Z*(z-.156) for r,z in rows],.074,0,10)
    for i in range(16):
        u=direction(i,16)
        t=[u*r+Z*(z-.206) for r,z in rows]
        tube(t,.047,9,12)
        for j in range(1,8,2):
            orb(t[j],.069,7,10)
    for k in range(8):
        d=direction(k,8)
        tube([d*.945+Z*4.92,d*.935+Z*5.937],.058,9,12,True)
    for z in (5.05,5.81):ring(Z*z,.946,.064,7,56)
    tube([Z*z for z in (5.821,5.915,6.319,6.546,7.58)],[1.185,1.193,.556,.171,.025],9,48,True)
    orb(Z*6.736,.148,7,20)
    lantern(Z*5.275,2.72)

def table():
    tube([Z*z for z in (.003,.08,.143,.21,.664,.783,.879)],[.867,.887,.819,.622,.588,.967,.99],0,56,True)
    for r,z,c in ((.817,.135,9),(.661,.227,7),(.633,.605,7),(.963,.736,9),(.997,.833,7),(.966,.928,7)):
        ring(Z*z,r,.034,c,64)
    post(Z*.871,.998,.058,2,True,64)
    for i in range(24):
        d=direction(i,24)
        tube([d*.62+Z*.196,d*.528+Z*.418,d*.611+Z*.671],.025,7,10)
        tube([d*(.767 if i%3 else .721)+Z*.936,d*.912+Z*.936],.009,10,8)
    for i in range(3):
        ring(Z*.936,.276+.206*i,.006,7,58)
    for i in range(6):
        q=direction(i+.49,6)*(.42 if i%2 else .59)
        for level in range(3):
            path=[]
            for j in range(25):
                a=tau*j/24
                r=.158+.037*sin(a*3+i)+.026*cos(a*5+2*i)-level*.037
                path.append(q+P(r*cos(a),r*sin(a)*.71,.936+.005*level))
            tube(path,.007,10,7)
        post(q+Z*.928,.019,.077,7,False,12)
        orb(q+Z*1.015,.028,6 if i%2 else 15,12)
    post(Z*.936,.092,.149,9,True,24)
    post(Z*1.068,.11,.032,7,False,32)

def globe():
    for i in range(3):
        hoop(P(0,0),direction(i,6)*.276,Z*.276,.011,7,40)
    for i in (-1,0,1):
        ring(Z*(.152*i),.276 if not i else .23,.008,10)
    hoop(P(0,0),X*.337,(Y*.438+Z*.899)*.337,.018,9,56)
    hoop(P(0,0),X*.336,(-Y*.899+Z*.438)*.336,.013,7,56)
    tube([-Z*.359,Z*.36],.014,9,14,True)
    orb(P(0,0),.104,15,28)
    orb(Z*.339,.026,7,14)
    orb(X*.336,.038,6,14)

def shelf():
    for j in (-1,1):
        for k in (-1,1):
            p=P(j*.913,k*.369)
            post(p,.058,.956,0,True,14)
            for z in (.076,.622,.775):
                post(p+Z*z,.073,.051,7,False,14)
    for z in (.127,.839):
        for i in range(-2,3):
            spar([P(s*1.084,i*.195,z) for s in (-1,1)],.192,.079,1,True)
        for k in (-1,1):
            spar([P(s*1.039,k*.475,z) for s in (-1,1)],.052,.089,9,False)
    for j in range(-4,5):
        p=P(j*.204,0,.23)
        spar([p,p+Z*(.37+.105*cos(j*1.52))],.17,.374,(2,8,9,6)[j%4],True,up=Y)
        for z in (.083,.174):
            tube([p+P(x,-.19,z) for x in (-.075,.075)],.009,7,8)

def build_chartroom():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Deck',deck,P(0,0)),('Rotunda',vault,P(0,0)),('Table',table,P(0,0)),('Sphere',globe,Z*1.457),('Shelf',shelf,P(-3.36,0))]:
        random.seed('chartroom-'+name)
        lanterns.clear()
        export('MarineChartroom'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Chartroom.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
