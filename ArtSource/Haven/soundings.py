"""Petrel deck gear and vent field. Metres, right / away / up."""
from tidevault import *

def ring(p,r,wire,c,count=44):
    path=[p+P(r*cos(tau*i/count),r*sin(tau*i/count)) for i in range(count+1)]
    tube(path,wire,c,9)

def scanner():
    # Centre of the knurled grip is also the right glove target.
    tube([P(0,.03*t,.17*t) for t in (-.62,-.53,-.47,.36,.5,.62)],
         [.021,.027,.024,.024,.028,.024],11,24,True)
    for j in range(13):
        p=P(0,-.013+j*.002,-.078+j*.011)
        tube([p,p+P(0,.0009,.005)],.025,9 if j in (0,12) else 2,19)
    for side in (-1,1):
        path=[P(side*.063,.027,.118),P(side*.066,.079,.068),
              P(side*.033,.137,.018),P(side*.021,.192,-.006)]
        tube(path,[.012,.011,.009,.011],9,12)
    # Articulated stems and a weather-sealed braided helix.
    a=P(0,.046,.097)
    d=P(0,.912,-.41)
    q=a+d*.55
    tube([a+d*t for t in (0,.025,.184,.194,.5,.526,.575)],[.025,.039,.025,.017,.014,.021,.018],11,24,True)
    for t in (.046,.133,.177,.211,.418,.511,.535):
        tube([a+d*t,a+d*(t+.011)],.029 if t<.19 else .019,7,19)
    path=[a+d*(.17+.337*i/138)+P(.023*cos(i*.36),.012*sin(i*.36),.022*sin(i*.36)) for i in range(139)]
    tube(path,.004,9,7)
    disc(P(0,0,.151),[(-.045,.066),(-.041,.074),(-.021,.079),(.024,.078),(.045,.064)],2,48,True)
    p=P(0,-.049,.151)
    post(P(0,.011,.092),.026,.052,7,False,20)
    rail(p,.072,.007,7,44)
    rail(p,.061,.0028,9,44)
    disc(p,[(-.001,.058),(.006,.063)],11,46)
    for i in range(23):
        v=spoke((i/22-.5)*2.67)
        tube([p+v*.053-Y*.003,p+v*(.039 if i%4==3 else .044)-Y*.003],.00134,15 if i>18 else 10,7)
    for i in range(6):lug(p+spoke(i*tau/6)*.071,.0045,9)
    for j in range(3):
        orb(p+P((j-1)*.017,-.005,-.036),.004,15 if j==1 else 9,12)
    # Broad search head with an open centre, concentric traces and curved stays.
    end=q+P(0,.044,-.042)
    ring(end,.174,.014,11)
    ring(end+Z*.002,.147,.009,9)
    ring(end+Z*.01,.175,.004,7)
    tube([q-X*.023,q+X*.023],.014,7,16,True)
    for side in (-1,1):
        for front in (-1,1):
            path=[q+X*(side*.023),end+P(side*.049,front*.045,.009),end+P(side*.127,front*.084,0)]
            tube(path,[.016,.012,.008],2,12)
        for i in range(5):
            theta=tau*i/10
            v=P(cos(theta),sin(theta))*side
            tube([end+v*.141,end+v*.188],.007,7 if i%2 else 2,9)
        orb(end+X*(side*.173)+Z*.013,.008,15,13)

def needle():
    disc(P(0,0),[(-.009,.009),(-.006,.011),(.001,.011)],7,19,True)
    tube([-Z*.014,P(0,0),Z*.05],[.002,.004,.001],15,10)
    lug(-Y*.011,.004,9)

def butterfly():
    p=P(0,0,.037)
    ring(p,.146,.017,9)
    ring(p,.144,.006,7)
    ring(p,.086,.009,11)
    post(p-Z*.041,.037,.094,7,True,24)
    for j in range(5):
        a=j*tau/5
        d=P(cos(a),sin(a))
        f=P(-sin(a),cos(a))
        tube([p+d*.029,p+d*.071+f*.016,p+d*.129+f*.023],[.018,.012,.013],9,13)
        post(p+d*.118+f*.024,.006,.019,7,False,9)
    post(p+Z*.048,.021,.016,11,False,8)
    post(p+Z*.064,.012,.005,7,False,20)

def piston():
    for i,(z,h,r,c) in enumerate(((0,.028,.085,11),(.027,.123,.07,9),(.063,.027,.085,7),(.14,.18,.036,11),(.31,.036,.073,7),(.342,.036,.067,9))):
        post(P(0,0,z),r,h,c,i in (1,3),32)
    for z in (.03,.046,.12,.138,.321,.368):ring(P(0,0,z),.07,.006,7)
    for i in range(9):
        d=P(cos(i*tau/9),sin(i*tau/9))
        tube([d*.069+Z*.024,d*.069+Z*.124],.005,11,9)
    tube([P(-.092,0,.34),P(.092,0,.34)],.021,11,17)
    for x in (-.093,.089):
        tube([P(x,0,.34),P(x+.005,0,.34)],.023,7,16)

def spool():
    # A cable drum whose last turn has begun to unravel.
    for z in (.013,.153):
        post(P(0,0,z),.112,.021,9,True,28)
        ring(P(0,0,z+.017),.11,.008,7)
        for i in range(8):
            a=i*tau/8
            post(P(.073*sin(a),.073*cos(a),z+.021),.009,.008,11,False,7)
    post(P(0,0,.02),.079,.141,11,True,32)
    for j in range(8):ring(P(0,0,.043+j*.014),.084,.009,7 if j%4 else 9)
    tube([P(0,-.08,.041),P(.11,-.079,.03),P(.18,-.04,.013),P(.209,.037,.008)],.009,9,11)

def smoker():
    # Branching precipitate collars around a perforated hot throat.
    def pipe(p,h,r):
        bands=[]
        phase=R(0,tau)
        for z,width in ((-.23,1.44),(.17,1.24),(.39,1),(.61,.89),(.74,.78),(.83,.87),(.97,.75),(1,.67),(1,.48),(.79,.42),(.39,.31)):
            ringv=[]
            for k in range(23):
                a=k*tau/23
                size=r*width*(1+.067*sin(a*4+phase)+.064*cos(7*a+z*6))
                ringv.append(p+P(size*cos(a)+z*.047,size*sin(a)+.13*r*sin(z*5+phase),z*h+.049*r*cos(6*a+phase)))
            bands.append(ringv)
        sweep(bands,4,True,True)
        # Offset mineral ledges grow in broken fans on the lee side of each spire.
        for level in (.18,.47,.72,.96):
            q=p+P(level*.047,.13*r*sin(level*5+phase),level*h)
            begin=phase+level*5.8
            path=[]
            for i in range(16):
                a=begin+i*.296
                u=P(cos(a),sin(a))
                z=.052*sin(a*2+phase)+.027*cos(5*a)
                t=q+u*r*(1.15-.47*level+R(-.045,.045))+Z*z
                path.append(t)
                if i%2==0:
                    size=R(.143,.414)*r
                    sparline=[t-u*r*.174,t+u*size*.61+Z*r*.045,t+u*size+Z*R(.01,.057)]
                    tube(sparline,[(size*.6,size*.37),(size*.78,size*.27),(.017,.009)],4 if level<.95 else 9,9,False,.14)
            tube(path,[r*(.014+.091*sin(i*pi/15)) for i in range(16)],5 if level<.9 else 7,9,False,.19)
            if level==.96:
                orb(q+Z*(.054*r),(r*.48,r*.48,r*.15),15,18)
                for i in range(13):
                    a=tau*i/13
                    p0=q+P(cos(a),sin(a))*r*.584-Z*.052
                    tube([p0,p0+Z*R(.083,.162)],[.029,.004],5,8)
        for j in range(14):
            a=phase+j*tau/14
            d=P(cos(a),sin(a))
            v=p+d*(r*R(.943,1.27))
            tube([v-Z*.05,v+Z*h*.23-d*.017,v+Z*h*R(.31,.64)-d*r*.179],[r*.169,r*.215,.014],13 if j%3 else 4,10,False,.112)
    pipe(P(0,0),1.81,.39)
    for i in range(8):
        a=tau*i/8
        pipe(P(cos(a),sin(a))*R(.52,.789),R(.4,1.34),R(.138,.261))
    for j in range(41):
        a=j*tau/41
        p=P(cos(a),sin(a))*R(.92,1.17)
        w=R(.14,.39)
        orb(p,(w,w,w*.82),13 if j%3 else 4,10)
    for j in range(33):
        a=j*tau/33
        p=P(cos(a),sin(a))*R(1.28,1.53)
        t=p+P(-.113*cos(a),-.11*sin(a),R(.19,.44))
        tube([p-Z*.095,p,t],[.05,.047,.014],9,10)
        orb(t,.028,15,10)

def bottle():
    # Broad cast skid. Protective hoops let a diver find the valve from either side.
    for z,r,h,c in ((-.018,.185,.034,11),(.016,.17,.029,7),(.042,.147,.02,2)):
        post(P(0,0,z),r,h,c,True,38)
    for j in range(8):
        a=j*tau/8
        p=P(cos(a),sin(a))
        tube([p*.18-Z*.029,p*.169+Z*.041,p*.087+Z*.079],[.019,.018,.014],9,11)
        post(p*.161+Z*.038,.009,.016,7,False,8)
    for side in (-1,1):
        p=P(side*.068,.025,.059)
        tube([p+Z*t for t in (0,.01,.03,.31,.327,.343,.348)],
             [.042,.051,.059,.059,.051,.034,.022],2,36,True)
        for t in (.06,.266):
            post(p+Z*t,.061,.035,10,False,28)
            for height in (0,.033):ring(p+Z*(t+height),.061,.004,7,26)
        post(p+Z*.343,.021,.05,9,False,17)
        post(p+Z*.385,.03,.021,7,False,16)
        tube([p+Z*.395,p+Z*.398-X*side*.068],.012,7,13)
        for h in (.135,.192,.229):
            post(p+Z*h,.061,.014,15,False,32)
        tube([P(side*.152,0,.057),P(side*.153,0,.464),P(side*.128,0,.51),P(side*.094,0,.523),P(0,0,.523)],.011,7,14)
    tap=P(0,-.062,.409)
    disc(tap,[(-.024,.046),(-.017,.057),(.016,.058),(.071,.044)],11,32)
    rail(tap-Y*.024,.049,.006,7,36)
    disc(tap,[(-.026,.043),(-.023,.048)],10,32)
    for j in range(17):
        d=spoke((j/16-.5)*4.5)
        tube([tap-Y*.027+d*.038,tap-Y*.027+d*(.031 if j%4 else .026)],.0018,9,6)
    tube([tap-Y*.03,tap-Y*.03+P(.014,0,.026)],[.003,.001],11,8)
    # A wound regulator hose with a cream bite piece.
    path=[]
    for i in range(100):
        t=i/99
        a=t*tau*1.69-1
        path.append(P(.149*cos(a),.061+.108*sin(a),.243+.151*cos(a+.45)+.05*t))
    tube(path,.009,11,9)
    tube([path[0],P(.091,-.065,.423),P(.036,-.059,.416)],.009,11,10)
    tube([path[-1],P(-.067,-.098,.189),P(0,-.106,.206)],.01,11,10)
    disc(P(0,-.113,.201),[(-.018,.037),(.004,.043),(.023,.031)],7,25)
    tube([P(-.063,-.129,.208),P(-.032,-.153,.189),P(.032,-.153,.189),P(.063,-.129,.208)],.009,10,10)

def build_soundings():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    from propulsion import pod,propeller,jacket
    poses=[('Pod',pod,P(2.21,0,.22)),('Rotor',propeller,P(2.21,-.039,.22)),
           ('Vest',lambda:jacket(False),P(2.9,0,.34)),('Bladder',lambda:jacket(True),P(3.55,0,.34)),
           ('Coil',scanner,P(0,0,.56)),('Needle',needle,P(0,-.056,.711)),
           ('Valve',butterfly,P(1.11,0)),('Cylinder',piston,P(.6,0)),
           ('Cable',spool,P(.83,.39)),('Spring',smoker,P(-2.57,0)),('Reserve',bottle,P(1.54,0))]
    for name,fn,offset in poses:
        random.seed('petrel-'+name)
        lanterns.clear()
        if name=='Spring':lanterns.append((0,0,1.94,1.26))
        export('MarineSounding'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(not any(math.isnan(v) for v in vert.co) for vert in m.vertices)
    scene_path=Path(__file__).resolve().with_name('Soundings.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,scene_path.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(scene_path),compress=True,relative_remap=False)
