"""Wren. 3.12 m two-person quick-release rigid inflatable, +Y forward,
two thwart centres at -.53 and +.49 from the origin on the running waterline."""
from soundings import *

def hull():
    # Laminated clinker shoe with a swept stem and folded band at the transom.
    line=[(-1.31,.523),(-1.26,.594),(-1.12,.616),(-.86,.626),(-.56,.627),
          (.04,.63),(.57,.621),(.864,.565),(1.097,.461),(1.274,.267),(1.385,.046)]
    def rail(y,w,x,z):
        return P(x*w,y,z+.103*max(0,y)**2+.024*y*y)
    bottom=[(-1,.15),(-.98,.012),(-.89,-.109),(-.65,-.172),(-.23,-.259),
        (0,-.271),(.23,-.259),(.65,-.172),(.89,-.109),(.98,.012),(1,.15),
        (.94,.156),(.733,-.028),(-.733,-.028),(-.94,.156)]
    sweep([[rail(y,w,x,z) for x,z in bottom] for y,w in line],2,True)
    for sign in (-1,1):
        for t in (.28,.677):
            tube([rail(y,w,sign*t,-.26+t*.12) for y,w in line],.022,11,13)
        path=[rail(y,w,sign,.159) for y,w in line]
        tube([path[0]-Y*.16]+path+[path[-1]+X*(-sign*.044)],
              [.057,.147,.194]+[.214]*8+[.197,.177],6,26,True)
        # Guard rope, four spliced loops, valve caps and bonded wear strips.
        tube([p+X*(sign*.201) for p in path[:-2]],.038,11,14)
        tube([p+X*(sign*.233) for p in path[:-2]],.009,10,9)
        for j in [1,3,5,7]:
            q=path[j]
            post(q+Z*.183,.071,.039,11,False,20)
            post(q+Z*.214,.049,.024,7,False,8)
            if j<7:
                r=path[j+2]
                tube([q.lerp(r,i/10)+Z*(.243-.045*sin(pi*i/10))+X*sign*.127*sin(pi*i/10) for i in range(11)],.015,10,11)
            if j not in (3,7):continue
            w=q.x
            for offset in (-.053,.053):
                tube([q+Y*offset+P(cos(i*tau/24)*.218,0,sin(i*tau/24)*.218) for i in range(25)],.016,10,11)
        tube([path[-3],path[-2],path[-1]],.043,9,12)
        # Laminated footwell rails and boarding loop.
        for i in range(4):
            a=-.181+i*.048
            tube([P(a*sign,-1.22,.043),P(a*sign,.981,.043)],.024,1 if i%2 else 0,10)
        tube([P(.797*sign,-.41,.087),P(.873*sign,-.4,-.176),P(.898*sign,-.1,-.227),
              P(.883*sign,.21,-.156),P(.801*sign,.23,.08)],.019,7,12)
        for y in (-.51,.47):
            tube([P(sign*.39,y,-.032),P(sign*.39,y,.305)],[.043,.033],9,16,True)
            for z in (.12,.227):post(P(sign*.39,y,z),.049,.03,7,False,14)
            for offset in (-.094,.094):post(P(.306*sign,y+offset,.327),.022,.018,7,False,6)
    for y in (-.51,.47):
        for i in range(4):
            tube([P(x,y-.149+.1*i,.292) for x in (-.499,-.435,-.401,.411,.454,.497)],
                 [.038,.051,.052,.052,.048,.037],0 if i%2 else 1,18,True)
        for side in (-1,1):
            tube([P(side*.294,y-.173,.289),P(side*.294,y+.171,.289)],.018,7,12)
        # Sewn patch on the chine, laced seam and a row of white Morse flashes.
        for i in range(9):
            y=-.78+i*.143
            a=i%3
            length=.085 if a!=1 else .056
            p=P(sign*.813,y,.258)
            tube([p,p+Y*length],.012,10 if i%3 else 7,8)
        for j in range(3):
            p=path[j*2+2]
            tube([p+P(.218*sign*cos(a/26*pi),0,.218*sin(a/26*pi)) for a in range(-6,14)],.007,9,8)
        for x in (-1,1):
            p=P(sign*.46,.88,.37)
            tube([p+P(.035*x,0,0),p+P(.046*x,.118,.042),p+P(.01*x,.171,.048)],.011,7,11)
    # Red brass cleat and folded two-part line on the foredeck.
    for y,w in ((.884,.43),(.981,.357),(1.078,.312)):
        tube([P(-w,y,.32),P(w,y,.32)],.06,0,14,True)
    post(P(0,1,.36),.078,.103,7,False,16)
    tube([P(-.139,1,.476),P(.139,1,.476)],.029,9,16)
    for i in range(5):ring(P(0,1,.397+i*.014),.093+.008*(i%2),.009,10,28)
    tube([P(-.533,-1.215,.13),P(.533,-1.215,.13)],.151,1,16,True)
    for s in (-1,1):
        q=P(.234*s,-1.22,.212)
        tube([q,q+Z*.642],[.044,.026],9,16)
        orb(q+Z*.617,.074,15 if s>0 else 6,16)
        for i in range(6):
            post(q+Z*(.22+.04*i),.04,.013,10,False,16)
    tube([P(-.236,-1.22,.858),P(.236,-1.22,.858)],.026,7,14)

def motor():
    tube([Z*t for t in (-.486,-.377,.013,.16,.215,.229)],[.025,.068,.058,.084,.103,.091],9,19,True)
    # Cowl profile, recoil starter, inset ventilation fins and a hinged throttle.
    for z,r,c in ((.159,.155,11),(.21,.178,2),(.242,.173,6),(.286,.182,2),(.34,.157,11)):
        tube([P(0,y,z) for y in (-.23,-.195,-.141,.083,.153,.193)],
            [r*.634,r*.859,r,r,r*.853,r*.488],c,24,True)
    for s in (-1,1):
        for j in range(9):
            p=P(.169*s,-.15+.026*j,.289)
            tube([p,p+P(.01*s,.018,-.046)],.008,7 if j==0 else 11,9)
    tube([P(.069,.136,.338),P(.448,.34,.461),P(.365,.968,.493)],[.041,.025,.021],9,16,True)
    for i in range(14):
        q=P(.383-i*.0015,.824+i*.011,.485+i*.00058)
        tube([q,q+Y*.009],.031,11 if i%6 else 7,13)
    tube([P(0,-.145,-.381),P(0,.171,-.381)],.041,7,16)
    hoop(P(0,-.119,-.381),X*.17,Z*.17,.012,11,28)
    for a in range(5):
        v=P(cos(tau*a/5),0,sin(tau*a/5))
        tube([P(0,-.119,-.381)+v*t+Y*(t*.29) for t in (0,.077,.11,.148)],
            [.021,.031,.022,.004],7,12)

def cradle():
    # Water-releasing side rollers. Open jaws leave the return channel clear.
    for side in (-1,1):
        y=side*.97
        tube([P(x,y,z) for x,z in [(-1.15,.24),(-1.01,.24),(-.88,.187),(-.71,-.14),(-.462,-.27),(0,-.37)]],
            [.056,.078,.064,.048,.043,.036],9,16,True)
        q=P(-.918,y,.217)
        tube([q-Y*.204,q+Y*.204],.047,7,17)
        for i in range(8):
            a=q-Y*(.133-.035*i)
            tube([a,a+Y*.029],.076,11,14)
        p=P(-1.129,y,.211)
        tube([p,p+Z*.28],[.049,.034],11,16,True)
        orb(p+Z*.311,(.042,.042,.094),15,18)
        ring(p+Z*.254,.048,.008,7,22)
    tube([P(-1.13,-1.18,.192),P(-1.13,1.18,.192)],.091,6,19,True)
    for i in range(6):
        a=P(-1.13,-1.14+.42*i,.192)
        tube([a,a+Y*.112],.101,10,14)

def build_wren():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Hull',hull,P(0,0)),('Motor',motor,P(0,-1.368,.1)),('Cradle',cradle,P(0,0))]:
        random.seed('wren-'+name)
        lanterns.clear()
        export('MarineWren'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Wren.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
