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
    # A breached central chimney above a stepped fault. Positive Y is away
    # from the approach. Leave the lower foreground open for a swimming diver.
    def radial(a):
        return P(cos(a),sin(a))

    def flue(pos,h,r,lean,phase,hot=False):
        # The lip folds into an open throat. Eroded ribs follow the outside
        # all the way down to a broad buried root, even on the downhill side.
        count=41 if hot else 27
        def core(z):
            return pos+lean*(z*z)+P(.15*r*sin(z*5+phase),.12*r*sin(z*8-phase),h*z)
        def skin(a,z,w):
            flute=.067*sin(5*a+phase+z)+.037*sin(11*a-z*3)+.088*cos(3*a+z*2)
            fall=.18*cos(2*a+phase)+.075*cos(a*5+phase)+.038*sin(a*9)
            return core(z)+radial(a)*r*w*(1+flute)+Z*r*fall*(.37+.63*z)
        rows=[(-.48/h,1.32),(.09,1.58),(.19,1.29),(.24,1.33),(.31,.98),
              (.43,.91),(.46,1.05),(.49,.97),(.55,.86),(.63,.91),(.69,.72),
              (.77,.67),(.81,.83),(.84,.8),(.87,.67),(.94,.64),(.96,.73),
              (.995,.68),(1,.55),(.99,.47),(.955,.43),(.84,.38),(.65,.27)]
        sweep([[skin(j*tau/count,z,w) for j in range(count)] for z,w in rows],4,True,True)
        # Scalloped mineral skirts read as broken crescents, never as
        # complete horizontal hoops. The lower edge runs back into the wall.
        for i,(level,w) in enumerate(((.29,1.08),(.432,.93),(.605,.89),(.802,.76),(.96,.69))):
            begin=phase+i*3.98
            span=R(2.67,4.67)
            bands=[]
            for j in range(27):
                t=j/26
                a=begin+t*span
                reach=(.28+.104*cos(7*a)+.054*sin(13*a+phase))*sin(pi*t)**.67
                base=skin(a,level+.033*sin(2*a+phase),w)
                bands.append([base+(radial(a)*x+Z*y)*r for x,y in
                    ((-.32,-.13),(-.04,-.08),(.84*reach,.022+reach*.14),
                     (reach,.071+reach*.21),(.85*reach,.103+reach*.21),(-.29,.057))])
            sweep(bands,5 if i>1 else 13,False,True)
        # Amber liquid sits below the cap. Only the central vent carries
        # a plume. The outlying cooler openings stay dark.
        if hot:
            orb(core(.934),(.439*r,.439*r,.035),15,24)
        for j in range(13 if hot else 7):
            a=phase+j*2.4
            d=radial(a)
            v=R(.38,.89)
            start=pos+d*r*1.18-Z*.26
            tube([start,skin(a,.21,1.21),skin(a,v*.68,.98),skin(a,v,.77)],
                 [r*.24,r*.228,r*.139,.017],4 if j%4 else 5,11,False,.075)

    flue(P(0,0),1.81,.432,P(.048,.036),2.68,True)
    for x,y,h,r,dx,dy,angle in (
            (-.41,.17,1.47,.289,-.153,.08,2.14),(-.74,.23,.927,.204,-.18,.071,1.1),
            (-.355,-.25,.824,.245,-.08,-.13,2.6),(.39,.23,.958,.252,.23,.124,1.6),
            (.62,.015,.691,.224,.12,.035,4.19),(.186,.615,1.16,.153,.06,.076,2.22),
            (.14,-.46,.54,.184,.089,-.04,3.81)):
        flue(P(x,y),h,r,P(dx,dy),angle)

    # Strike of the shale continues out under the sand. Varying the length
    # and cut of each exposed shelf keeps the edge from drawing a circle.
    def shelf(x,y,w,d,h,phase):
        bands=[]
        for z,s in ((-.59,.87),(.025,1),(.62*h,.92),(.89*h,.84),(h,.59),(h+.013,.18)):
            ringv=[]
            for j in range(21):
                a=tau*j/21
                b=s*(1+.09*sin(a*3+phase)+.041*cos(7*a+z))
                dx,dy=w*b*cos(a),d*b*sin(a)
                ringv.append(P(x+dx+.16*dy+.12*z,y+dy-.17*dx,z+.131*dx+.017*sin(3*a+phase)*b))
            bands.append(ringv)
        sweep(bands,13,False,True)
    for i,seat in enumerate(((-.45,-.27,.88,.52,.39),(.61,.25,.88,.52,.32),
            (-.81,.33,.74,.44,.36),(.46,-.54,.52,.39,.276),(.175,.66,.67,.47,.31),
            (-1.19,.21,.58,.27,.22),(-.46,-.75,.46,.27,.193),(.92,-.29,.56,.25,.213))):
        shelf(*seat,i*.91)
    for x,y in ((-1.1,-.18),(-.84,-.63),(.81,-.46),(1.12,.26),(-.34,.87)):
        for j in range(6):
            scale=R(.073,.23)
            shelf(x+R(-.26,.26),y+R(-.18,.18),scale,scale*R(.39,.86),R(.106,.23),R(0,tau))

    # Tube worms gather in the shelter of the shelves. Their gill fans
    # flare out of ivory lips. A few luminous eggs mark the warm clefts.
    for x,y,height,num,heading in ((-.79,-.32,.66,9,3.8),(.69,-.37,.524,6,5.16),
                                  (.77,.457,.63,5,.68),(-.62,.51,.78,6,2.15)):
        for j in range(num):
            a=heading+R(-1.1,1.1)
            f=radial(a)
            p=P(x+R(-.136,.136),y+R(-.094,.094))
            tip=p+f*R(.062,.147)+Z*(height*R(.69,1.07))
            throat=tip-f*.021-Z*.047
            w=R(.018,.036)
            tube([p-Z*.32,p+Z*(tip.z*.43),p.lerp(tip,.72),throat,tip],
                 [w*1.5,w*1.13,w,w*.85,w*.79],13,10)
            tube([throat,tip,tip+Z*.011],[w*.82,w*1.09,w*.83],5,11)
            if j%4==0:
                orb(tip+Z*.015,(w*.755,w*.755,w*.904),15,12)
            else:
                for k in range(6):
                    plume=radial(a+k*tau/6)
                    l=w*R(1.46,2.71)
                    tube([tip,tip+plume*(.43*w)+Z*(.47*l),tip+plume*(1.31*w)+Z*l+f*.014],
                         [(w*.23,w*.24),(w*.55,w*.38),(.0028,.0022)],14,7)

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
    destination=Path(os.environ.get("BTS_HAVEN_SOURCE",scene_path.parent)).resolve()
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/scene_path.name),compress=True,relative_remap=False)
