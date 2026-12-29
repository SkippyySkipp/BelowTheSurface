"""The shore cabinet and four aquarium dioramas. Blender 5.3 via harbor.py -- --lagoon.
Metres, -Y towards the audience. All five have real floor pivots. The cabinet's
raised sand at .90 m is the contact reference used by the live crab's gait.
"""
from tidevault import *


def turn(p, rows, c, n=32, solid=False):
    tube([p+Z*z for z,r in rows],[r for z,r in rows],c,n,solid)


def oval(p,w,d,section,c,solid=False):
    sweep([[p+P(w*s*cos(i*tau/52),d*s*sin(i*tau/52),z)
            for i in range(52)] for z,s in section],c,solid,True)


def eelgrass(p,h,amount=6):
    for i in range(amount):
        a=i*2.4
        u=P(cos(a),sin(a))
        v=Z.cross(u)
        leaf=[]
        for j in range(10):
            t=j/9
            q=p+h*(Z*t*(.76+.21*sin(7*a))+u*(.12+.28*t*t)+v*(.12*sin(a+5*t)))
            w=h*(.013+.073*sin(t*pi)**.65)
            leaf.append([q-u*w*.26,q+v*w,q+u*w*.65,q-v*w])
        sweep(leaf,6 if i%3==0 else 8,False,True)


def scallop(p,r,lean=0,colour=10):
    # Hinge, fluted nacre and a scalloped rim. Front and reverse meet around
    # each growth line. No open back when viewed through a side window.
    d=Z*cos(lean)+Y*sin(lean)
    n=Y*cos(lean)-Z*sin(lean)
    rings=[]
    for j in range(11):
        t=.045+.0955*j
        sides=[[],[]]
        for k in range(67):
            a=(k-33)*.035
            rib=cos(k*pi/3)
            q=p+(d*cos(a)+X*sin(a))*t*r*(1+.022*rib)
            q-=n*r*(.14*sin(t*pi)*cos(a)+.031*t*rib)
            sides[0].append(q)
            sides[1].append(q+n*r*.057)
        rings.append(sides[0]+sides[1][::-1])
    sweep(rings,colour,False,True)
    tube(rings[-1][:67],r*.022,7,7)


def shelter():
    # A bow-front cabinet on turned feet, lifted off the boards.
    for side in (-1,1):
        for back in (-1,1):
            p=P(side*.407,back*.221)
            turn(p,[(0,.052),(.013,.059),(.036,.061),(.056,.041),(.089,.057),(.124,.063)],0,16,True)
            post(p+Z*.026,.062,.012,7,False,18)
        q=P(side*.449,-.24,.159)
        turn(q,[(0,.062),(.057,.065),(.09,.043),(.241,.054),(.487,.038),(.53,.063),(.588,.055)],1,18,True)
        for z in (.058,.104,.501,.533):post(q+Z*z,.056,.016,7,False,18)
    for z,w,d,h,c in ((.125,1.038,.669,.089,0),(.177,1,.646,.023,7),
                      (.449,.94,.57,.522,3),(.714,1.01,.649,.079,0)):
        box((0,0,z),(w,d,h),c)
    for side in (-1,1):
        p=P(side*.201,-.29,.445)
        for w,d,h,c in ((.397,0,.491,1),(.35,.025,.44,7),(.33,.037,.42,2)):
            box(p-Y*d,(w,.045,h),c,False)
        arc=[p+P(.135*cos(a*tau/48),-.064,.173*sin(a*tau/48)) for a in range(49)]
        tube(arc,.008,7,8)
        scallop(p+P(0,-.068,-.086),.135,0,7)
        orb(p+P(0,-.081,-.078),.021,10,14)
        for x in (-1,1):
            for z in (-1,1):
                orb(p+P(x*.138,-.065,z*.181),.01,7,8)
    # Raised lips and two gold pinstripes frame a shallow bed of shell sand.
    for z,w,d,c in ((.734,.548,.399,0),(.764,.553,.401,7),(.782,.559,.407,1),(.813,.551,.4,7)):
        oval(P(0,0,z),w,d,[(0,.979),(.007,1),(.018,1),(.029,.974)],c,True)
    oval(P(0,0,.827),.538,.388,[(0,.986),(.047,1),(.093,.954),(.096,.923),(.075,.9)],2,True)
    oval(P(0,0,.886),.535,.378,[(0,.984),(.014,1),(.023,.97)],7)
    oval(P(0,0,.884),.498,.358,[(0,.98),(.016,.967),(.018,.878)],10)
    # A tide-worn cave of arching slats and two retaining bands, open to the room.
    base=P(-.046,.238,.899)
    for j in range(13):
        a=(j+.5)*pi/13
        p=base+P(.181*cos(a),-.094,.183*sin(a))
        beam(p,p+Y*.174,.043,.026,0 if j%3 else 1,True,up=P(cos(a),0,sin(a)))
    for depth in (-.08,.038):
        path=[base+P(.189*cos(j*pi/28),depth,.193*sin(j*pi/28)) for j in range(29)]
        tube(path,.011,7,9)
    for x in (-.4,.39):
        p=P(x,.093,.902)
        for j in range(6):
            orb(p+P(.051*cos(j),.045*sin(j),.014),(.048,.046,.032),5 if j%2 else 4,11)
        eelgrass(p,.27 if x<0 else .176)
    # Use the identical casing, warm glazing and finial as the pier lamps.
    plinth=P(.273,.229,.894)
    turn(plinth,[(0,.095),(.064,.089),(.074,.066),(.177,.061),(.19,.079)],0,18,True)
    post(plinth+Z*.142,.068,.023,7,False,20)
    lantern(plinth+Z*.346,.54)


def mound():
    # Low asymmetric rock pool. A flat underside beds into the sand, never
    # floating, while the chamfered upper shelf carries the set piece.
    a=[(cos(tau*i/36),sin(tau*i/36),R(.884,1.045)) for i in range(36)]
    sweep([[P(x*r*w,y*r*w*.447,h+.018*sin(8*x)*h/.16) for x,y,r in a]
          for h,w in ((-.033,.956),(.039,1),(.112,.916),(.164,.746))],4,True,True)
    for j in range(17):
        a=j*2.39997
        p=P(.824*cos(a),.334*sin(a),.071)
        orb(p,(R(.072,.148),R(.064,.103),R(.05,.118)),(5,4,12)[j%3],11)
        if j%4==2:eelgrass(p,.25+.09*sin(j),4)


def pearl():
    mound()
    p=P(0,.121,.159)
    scallop(p,.628,.313)
    scallop(p,.493,-1.34)
    orb(p+P(.011,-.215,.226),.155,10,32)
    for side in (-1,1):
        q=p+P(.621*side,.019,-.046)
        eelgrass(q,.49)
        for i in range(3):
            c=q+P(.066*(i-1),-.127,0)
            turn(c,[(0,.036),(.122+.05*i,.025),(.157+.05*i,.062),(.163+.05*i,.046)],9,9)
            orb(c+Z*(.171+.05*i),.024,15,9)


def beacon():
    mound()
    p=P(.195,0,.114)
    turn(p,[(0,.258),(.075,.261),(.108,.213),(.515,.134),(.534,.187)],10,27,True)
    for z,r in ((.114,.217),(.266,.186),(.416,.16)):
        turn(p+Z*z,[(0,r),(.061,r-.011)],9,27)
    post(p+Z*.531,.222,.033,0,True,24)
    for i in range(12):
        d=P(.206*cos(i*tau/12),.206*sin(i*tau/12))
        post(p+d+Z*.542,.009,.13,7,False,8)
    hoop(p+Z*.667,.207*X,.207*Y,.011,7,28)
    lantern(p+Z*.777,.74)
    for j in range(5):
        q=P(-.718+j*.15,.063,.09)
        post(q,.037,.251+.028*sin(j),0,True,12)
        post(q+Z*.195,.04,.036,12,False,12)
    beam(P(-.769,.08,.273),P(-.097,.08,.287),.246,.047,1,True)
    eelgrass(P(-.395,.149,.122),.527)


def cutter():
    mound()
    # A clinker cutter with a swept bow, broken mast and sweeping backstay.
    def station(t):
        return P(.82*t,.032*sin(3*t),.16+.141*t*t)
    for s in (-1,1):
        for j in range(5):
            path=[]
            for i in range(25):
                t=i/12-1
                y=.016+(.19-(j-4)**2*.0085)*(1-t*t)**.69
                p=station(t)+P(0,s*y,j*.046)
                path.append([p+P(0,dy*s,dz) for dy,dz in ((-.02,-.03),(.012,-.018),(.025,.017),(.001,.028))])
            sweep(path,0 if j%2 else 1,True,True)
        tube([station(i/12-1)+P(0,s*(.017+.19*(1-(i/12-1)**2)**.69),.213) for i in range(25)],.019,7,10)
    for j in range(9):
        t=j/5-.82
        box(station(t)+Z*.156,(.154,.339*(1-t*t)**.69,.034),1)
    for k,x in enumerate((-.291,.227)):
        p=P(x,0,.31)
        peak=p+P(-.088,0,.533 if k==0 else .396)
        tube([p,peak],[.031,.016],0,14)
        boom=peak-Z*.122
        beam(boom-X*.146,boom+X*.179,.024,.03,1)
        tube([station(-.8 if k==0 else .84)+Z*.235,peak],.009,12,8)
        rows=[]
        for j in range(9):
            t=j/8
            q=boom-P(.013*t,.073*sin(pi*t),.233*t)
            rows.append([q+P(dx,dy,0) for dx,dy in ((-.145,-.007),(.142-.122*t,-.007),(.142-.122*t,.007),(-.145,.007))])
        sweep(rows,10,False,True)
    eelgrass(P(.543,-.21,.145),.293)


def ruins():
    mound()
    for x,z in ((-.44,.563),(.014,.56),(.487,.238)):
        p=P(x,.047,.147)
        box(p,(.251,.288,.093),5)
        for h,r,c in ((.052,.129,10),(.095,.107,7),(z,.121,7),(z+.037,.136,10)):
            post(p+Z*h,r,.043,c,False,23)
        turn(p,[(.093,.095),(.144,.091),(z-.03,.079),(z,.106)],10,27,True)
        for j in range(10):
            d=P(cos(j*tau/10),sin(j*tau/10))
            tube([p+d*.091+Z*.124,p+d*.08+Z*z],.01,10,7)
    p=P(-.212,.04,.844)
    box(p,(.879,.299,.104),10)
    box(p+Z*.054,(.917,.316,.032),7)
    for s in (-1,1):
        beam(p+X*.491*s+Z*.082,p+Z*.292,.314,.062,10)
    scallop(p+P(0,-.164,-.011),.171,0,7)
    eelgrass(P(.33,-.084,.114),.433)
    eelgrass(P(-.654,.067,.087),.412)


def counter_stand():
    # Mount a gimballed people counter outboard. Pivot .592 m above deck.
    turn(P(0,0),[(0,.106),(.016,.107),(.039,.081),(.061,.077),(.074,.061)],11,26,True)
    for j in range(6):
        orb(P(.087*cos(j*tau/6),.087*sin(j*tau/6),.024),(.012,.012,.008),7,9)
    for z in (.06,.11,.373,.426):post(Z*z,.067,.018,7,False,24)
    turn(P(0,0),[(.029,.058),(.094,.064),(.173,.053),(.342,.048),(.395,.062),(.441,.065)],0,27,True)
    for s in (-1,1):
        tube([P(0,0,.399),P(.112*s,0,.419),P(.165*s,0,.472),P(.176*s,0,.597)],
            [.027,.026,.023,.018],7,12,True)
        tube([P(.144*s,0,.592),P(.186*s,0,.592),P(.204*s,0,.592)],[.027,.032,.021],11,18)
        orb(P(.204*s,0,.592),(.011,.021,.021),7,13)


def build_lagoon():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for tag,model in [('Counter',counter_stand),('Shelter',shelter),('Pearl',pearl),('Light',beacon),('Cutter',cutter),('Ruins',ruins)]:
        random.seed('lagoon-'+tag)
        lanterns.clear()
        export('Lagoon'+tag,model,0)
        for ob in bpy.context.selected_objects:
            mesh=ob.data
            assert len(mesh.uv_layers)==3 and mesh.color_attributes.get('Cove')
            assert all(math.isfinite(x) for v in mesh.vertices for x in v.co)
            assert max(abs(v.co.y) for v in mesh.vertices)<.55 and max(abs(v.co.x) for v in mesh.vertices)<1.1
