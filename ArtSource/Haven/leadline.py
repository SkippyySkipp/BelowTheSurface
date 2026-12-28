"""Diving survey gear. All distances in metres. Load via harbor.py --leadline."""
from soundings import *
from swallow import lathe

def socket():
    # Rolled bronze swivel, opposing jaws, porcelain spacer and cable eye.
    for x in (-.042,.042):
        beam(P(x,0,.13),P(x,0,.234),.028,.031,9,False)
        lug(P(x,-.012,.197),.017)
    rail(Z*.249,.056,.011,7,28)
    post(Z*.101,.085,.052,11,False,26)
    ring(Z*.14,.082,.009,7,30)
    ring(Z*.092,.073,.008,9,30)
    for i in range(9):
        t=tau*i/9
        d=P(cos(t),sin(t),0)
        post(Z*.033+d*.077,.005,.051,7,False,6)

def chalk():
    socket()
    tube([Z*t for t in (-.119,-.109,-.081,-.07,.038,.054,.081,.122)],
         [.062,.077,.083,.089,.089,.077,.075,.072],2,28,True)
    for j,z in enumerate([-.103,-.072,-.033,.021]):
        ring(Z*z,.084 if j else .074,.008,9 if j%2 else 7,29)
    for j in range(3):
        p=Z*(-.277+.013*j)+P((j-1)*.046,0,0)
        tube([p+Z*z for z in (.0,.018,.149,.188)],[.006,.019,.02,.014],10,11)
        for offset in (.081,.103):ring(p+Z*offset,.021,.0035,1,14)

def lamp():
    socket()
    tube([Z*z for z in (-.194,-.17,-.141,-.124,.057,.073,.108,.122)],
         [.041,.089,.096,.084,.084,.102,.094,.071],15,32,True)
    for z in (-.148,.068):
        ring(Z*z,.09,.017,9,33)
        post(Z*z,.092,.028,11,False,24)
    for i in range(11):ring(Z*(i*.016-.105),.084,.007,13,24)
    for j in range(6):
        a=j*tau/6
        d=P(cos(a),sin(a),0)
        tube([d*r+Z*z for r,z in [(.083,-.167),(.108,-.138),(.114,-.098),(.114,.054),(.079,.114)]],.008,7,8)
    post(Z*(-.221),.047,.058,7,False,18)
    ring(Z*(-.223),.048,.009,11,18)

def plate():
    socket()
    disc(Z*(-.065),[(-.022,.153),(-.014,.176),(.033,.176),(.041,.154)],11,12,True)
    disc(Z*(-.065),[(-.031,.143),(-.022,.144)],9,24)
    rail(Z*(-.065)-Y*.024,.152,.009,7,32)
    for i in range(12):
        u=spoke(tau*i/12)
        beam(Z*(-.065)-Y*.034+u*.1,Z*(-.065)-Y*.034+u*.135,.005,.004,10,False)
        lug(u*.156+Z*(-.065)-Y*.033,.009)
    for i in range(3):rail(Z*(-.065)-Y*.033,.043+i*.032,.003,7,28)
    beam(P(-.082,-.044,-.174),P(.08,-.044,.028),.009,.006,11,False)
    disc(Z*(-.065),[(-.061,.018),(-.058,.024),(-.033,.019)],7,14)

def nozzle():
    # The visible outlet is just under 23 cm wide. Leave the bore open.
    turning(P(0,0,0),[(-.202,.092),(-.19,.111),(-.144,.107),(-.095,.072),
        (.031,.078),(.08,.125),(.128,.118),(.16,.091),(.153,.061),(-.103,.052),(-.194,.073)],9,32,True)
    rail(-Y*.19,.097,.012,7,32)
    rail(-Y*.165,.108,.008,11,32)
    for j in range(5):rail(Y*(j*.021-.083),.078,.005,7,22)
    for i in range(8):
        d=spoke(i*pi/4)
        beam(-Y*.109+d*.083,Y*.079+d*.117,.012,.014,2,False)
        lug(-Y*.189+d*.092,.012,11)
    disc(P(0,-.121),[(-.025,.069),(-.011,.075)],11,22)
    for j in range(4):
        d=spoke(j*pi/2)
        beam(-Y*.148+d*.006,-Y*.154+d*.074,.007,.006,7,False)
    disc(P(0,-.159),[(-.013,.013),(.014,.021)],15,14)
    # The side pins lie exactly on the elevation axis.
    tube([P(-.227,0),P(.227,0)],.027,7,18)
    for side in (-1,1):
        lug(P(side*.23,0),.038,7)

def yoke():
    # Fixed cast yoke seats in the bottom of the circular port. The twin
    # feed pipes run inside the arms, clear of the rotating vent's barrel.
    lathe(P(0,0),[(-.795,.119),(-.682,.153),(-.631,.152),(-.614,.113),
        (-.578,.103),(-.558,.087),(-.346,.073),(-.288,.097),(-.262,.081)],9,32)
    for z,r in [(-.643,.162),(-.567,.099),(-.386,.083),(-.342,.084),(-.298,.094)]:
        ring(Z*z,r,.013,7,32)
    for k in range(8):
        a=tau*k/8
        lug(P(cos(a)*.122,sin(a)*.122,-.619),.014,11)
    for s in (-1,1):
        def pt(x,z,y=0):return P(x*s,y,z)
        path=[pt(x,z) for x,z in ((.042,-.302),(.122,-.282),(.17,-.233),(.191,-.16),(.194,-.038),(.194,0))]
        tube(path,[.055,.052,.047,.036,.035,.044],11,18,True)
        tube([p-Y*.034 for p in path],.012,7,12)
        lug(pt(.194,0),.06,9)
        lug(pt(.195,0,-.05),.019,7)

def build_leadline():
    for n,(name,fn) in enumerate([("Chalk",chalk),("Cage",lamp),("Plate",plate),("Vent",nozzle),("Yoke",yoke)]):
        random.seed(170310+n)
        export('MarineLead'+name,fn,0)
        for ob in bpy.context.selected_objects:ob.location=X*n*.48
    out=Path(__file__).resolve().with_name("Leadline.blend")
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method="REMOVE")
            image.filepath='//'+os.path.relpath(image.filepath,out.parent).replace('\\','/')
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',out.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/out.name),compress=True,relative_remap=False)
