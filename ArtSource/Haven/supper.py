"""A supper at sea. Rolled porcelain, hand-notched garnish and a gilt-edged logbook."""
from soundings import *
from swallow import lathe

def rim():
    lathe(Z*.003,[(0,.26),(.013,.278),(.024,.278),(.037,.363),(.061,.409),
        (.074,.413),(.081,.408),(.081,.381),(.058,.346),(.041,.262)],2,76)
    for z,r,w,c in ((.084,.405,.005,7),(.079,.375,.004,10),(.061,.337,.004,7)):
        ring(Z*z,r,w,c,64)
    for k in range(28):
        a=k*tau/28
        d=P(cos(a),sin(a))
        tube([d*.36+Z*.075,d*.385+Z*.086,d*.396+Z*.085],[.002,.006,.003],10,6)

def citrus(p,r=.071):
    lathe(p,[(0,r*.88),(.009,r),(.027,r),(.033,r*.88)],8,30,False)
    ring(p+Z*.034,.822*r,.004,10,28)
    for j in range(7):
        a=tau*j/7
        tube([p+Z*.034,p+P(cos(a),sin(a))*r*.82+Z*.034],.0022,10,6)

def sprig(p,angle):
    u=P(cos(angle),sin(angle))
    v=P(-u.y,u.x)
    tube([p,p+u*.088+Z*.017,p+u*.166+Z*.047],[.005,.004,.002],6,7)
    for k in range(4):
        for sign in (1,-1):
            q=p+u*(.026+.033*k)+Z*.01*k
            d=u*(.043+.009*k)+v*sign*(.05-.008*k)
            tube([q,q+d*.41+Z*.021,q+d*.74+Z*.024,q+d+Z*.033],
                 [(.004,.003),(.02,.005),(.015,.007),(.002,.002)],6,9)

def chowder():
    rim()
    lathe(Z*.046,[(0,.137),(.014,.17),(.044,.207),(.13,.254),(.182,.27),(.194,.271),
                     (.2,.264),(.192,.252),(.14,.233)],10,64)
    for z,r,c in ((.239,.27,7),(.22,.268,2),(.212,.267,2),(.092,.209,7)):
        ring(Z*z,r,.005,c,54)
    lathe(Z*.196,[(0,.234),(.018,.245),(.023,.21)],14,54,False)
    for i in range(19):
        a=2.397*i
        p=P(.04*cos(a)*i**.5,.04*sin(a)*i**.5,.217+.006*sin(a*3))
        orb(p,(.035,.028,.021),[1,12,10,6][i%4],11)
    for i in range(3):
        a=i*2.086+.26
        q=P(.168*cos(a),.168*sin(a),.211)
        u=P(cos(a),sin(a))
        v=P(-u.y,u.x)
        for s in (-1,1):
            path=[q+v*s*.027*k+Z*(.048*k)+u*.024*k for k in (0,.43,.98,1.25,1.39)]
            tube(path,[(.021,.014),(.039,.011),(.043,.008),(.032,.006),(.011,.003)],3,16)
            tube([p+v*.009*s for p in path],.003,10,6)
    sprig(P(-.114,-.095,.224),.31)
    sprig(P(.013,.017,.214),1.73)

def smoke():
    rim()
    for i in range(2):
        q=P(-.236,(i-.5)*.19,.073)
        row=[]
        for k in range(18):
            t=k/17
            r=(.046+.048*sin(pi*t**.75))*(1-.46*t)
            row.append([q+P(t*.465,r*cos(j*tau/22)+.034*sin(5*t),(.41+.19*sin(pi*t))*r*sin(j*tau/22))
                        for j in range(22)])
        sweep(row,1,False,True)
        for k in range(2,16,2):
            tube([row[k+abs(j-5)//3][j]+Z*.001 for j in range(1,11)],.004,3,7)
            tube([row[k-1][j]+Z*.001 for j in range(1,11)],.0021,12,7)
    citrus(P(-.169,-.172,.077))
    citrus(P(-.072,-.215,.062),.059)
    sprig(P(.052,.156,.064),.27)
    sprig(P(.021,.179,.061),2.43)

def crab():
    rim()
    q=Z*.153
    orb(q,(.168,.127,.078),0,32)
    orb(q+P(0,-.069,-.016),(.141,.067,.052),12,22)
    for s in (-1,1):
        v=X*s
        for k in range(4):
            base=q+v*(.104+.015*k)+Y*(.087-.042*k)
            outer=q+v*(.187+.031*k)+Y*(.244-.083*k)
            bend=outer-Z*.055-v*.027
            toe=bend-Z*.037+Y*.058-v*.039
            tube([base,(base+outer)*.5+Z*.039,outer,bend,toe],[.014,.024,.027,.016,.002],0,13)
            orb(outer,.025,1,10)
        hook=q+v*.186-Y*.145
        tube([q+v*.091,q+v*.23-Y*.062,hook],[.045,.048,.034],0,16)
        orb(hook,(.07,.068,.043),0,16)
        for arm in (-1,1):
            p=hook+v*arm*.038
            tube([p,p-Y*.06-v*.025,p-Y*.113-v*.061],[.033,.025,.004],0,14)
        orb(q+v*.065-Y*.102+Z*.039,.015,3,11)
        for j in range(5):
            p=q+v*(.017+.024*j)+Y*.026+Z*(.078-.009*j)
            orb(p,(.009,.013,.006),1,9)
    citrus(P(-.092,.205,.069))
    sprig(P(.067,.242,.07),-.26)
    sprig(P(.01,-.018,.229),.32)

def logbook():
    for side in (-1,1):
        v=X*side
        q=v*.162
        box(q+Z*.018,(.32,.396,.035),3,True)
        for k in range(3):
            box(q+Z*(.042+.014*k),(.298,.369,.014),10,False)
        # Lift towards the gutter, curl down over the fore edge.
        def page(t,y):
            return P((.016+.298*t)*side,y,.075+.042*sin(pi*t**.61))
        for i in range(9):
            y=.124-i*.03
            tube([page(.11+j*.069,y) for j in range(8+i%5)],.0036,2 if i else 0,7)
        paper=[]
        for i in range(33):
            p=page(i/32,0)
            paper.append([p+P(0,width,h) for width,h in
                ((-.18,-.012),(.18,-.012),(.184,-.009),(.184,-.004),(.18,0),(-.18,0),(-.184,-.004),(-.184,-.009))])
        sweep(paper,10,False,True)
        for y in (-.18,.18):
            tube([page(i/24,y) for i in range(25)],.004,7,7)
    tube([P(0,-.244,.019),P(0,-.177,.093),P(0,.19,.09)],(.014,.004),0,10)
    for y in (-.131,0,.131):
        tube([P(.045*cos(a*pi/12),y,.085+.033*sin(a*pi/12)) for a in range(13)],.005,7,8)

def foot():
    lathe(Z*.002,[(0,.175),(.013,.195),(.034,.192),(.056,.141),(.072,.159),(.077,.144)],2,44)
    ring(Z*.032,.192,.006,7)
    ring(Z*.078,.15,.004,7)
    lathe(Z*.08,[(0,.068),(.019,.055),(.051,.031),(.09,.027)],9,27)

def key():
    foot()
    tube([Z*.137,Z*.371],[.024,.018],7,20,True)
    rail(Z*.406,.082,.017,7,40)
    rail(Z*.406,.052,.007,9,29)
    for i in range(3):
        p=Z*(.18+i*.031)
        beam(p,p+X*(.071-.012*(i%2)),.027,.02,7,False)
    for h in (.296,.314,.49):
        ring(Z*h,.029,.007,9,22)

def fluke():
    foot()
    for s in (-1,1):
        pts=[Z*.112,Z*.248,P(.068*s,-.01,.311),P(.179*s,-.023,.323),
             P(.215*s,-.039,.372),P(.242*s,-.043,.433)]
        tube(pts,[(.049,.059),(.038,.019),(.087,.02),(.062,.02),(.029,.009),(.004,.004)],2,18,True)
        tube([p-Y*.032 for p in pts[2:]],[.008,.013,.008,.002],7,10)

def bottle():
    foot()
    lathe(Z*.105,[(0,.036),(.039,.078),(.056,.089),(.264,.091),(.297,.054),
                   (.312,.035),(.37,.031),(.384,.051),(.398,.047)],5,34)
    for z,r in ((.163,.089),(.225,.092),(.294,.093),(.35,.092),(.489,.048)):
        ring(Z*z,r,.004,7,30)
    lathe(Z*.497,[(0,.03),(.031,.036),(.037,.031)],12,19,False)

def build_supper():
    models=[('Chowder',chowder),('Smoke',smoke),('Crab',crab),('Book',logbook),
            ('Key',key),('Fluke',fluke),('Bottle',bottle)]
    for j,(name,fn) in enumerate(models):
        random.seed(5201+j)
        export('MarineSupper'+name,fn,0)
        for ob in bpy.context.selected_objects: ob.location=P(j%4,-1.1*(j//4))
    out=Path(__file__).resolve().with_name("Supper.blend")
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,out.parent).replace('\\','/')
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',out.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/out.name),compress=True,relative_remap=False)
