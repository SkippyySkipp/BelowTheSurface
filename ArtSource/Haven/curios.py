"""Lantern pike study, starboard elevation. Mount and three pieces share one datum."""
from soundings import *

def eye_loop(p,r,w):
    pts=[p+P(r*cos(i*tau/28),0,r*.83*sin(i*tau/28)) for i in range(29)]
    tube(pts,w,10,11)

def skull():
    for side in (-1,1):
        def A(x,z,y):return P(x,y*side,z)
        eye=A(-.357,.286,.052)
        eye_loop(eye,.038,.008)
        # Nasal bridge, frontal plates and hinged jaw, with a tooth row on each.
        tube([A(-.542,.27,.009),A(-.457,.29,.028),A(-.377,.334,.043),A(-.302,.328,.044),A(-.258,.292,.036)],
             [.009,.014,.011,.019,.008],10,15,True)
        tube([A(-.534,.26,.011),A(-.409,.26,.028),A(-.342,.236,.044),A(-.274,.286,.048)],
             [.007,.012,.013,.015],10,13)
        tube([A(-.543,.198,.019),A(-.471,.2,.021),A(-.403,.208,.029),A(-.349,.211,.047),A(-.303,.259,.044)],
             [.006,.012,.009,.013,.016],10,14,True)
        for j in range(14):
            t=j/14
            h=.014+.008*cos(3.16*j)+.015*(1-t)**3
            for k in (-1,1):
                a=A(-.521+.139*t,.233+k*(.028-.005*t),.016+.017*t)
                tube([a,a+P(.001,0,-k*h*.51),a+P(.007,0,-k*h)],[.0038,.0027,.0008],10,8)
        for i in range(5):
            x=-.327+i*.012
            tube([A(x,.315,.039),A(x+.017,.287,.064),A(x+.021,.227,.067),A(x-.006,.182,.041)],
                 [.006,.009,.008,.002],10,11)
        for j in range(4):
            t=j/4
            tube([A(-.264,.246,.051),A(-.224,.225,.083),A(-.146+.037*t,.159-.062*t,.147-.04*t)],
                 [.005,.004,.001],10,9)
    orb(P(-.285,0,.284),(.042,.044,.032),10,19)
    tube([P(-.398,0,.297),P(-.354,0,.313),P(-.277,0,.29)],[.015,.025,.027],10,13)

def spine(i):
    return P(-.253+.024*i,.022*sin(i*.36),.286+.021*sin(i*.282)-.0017*i)

def column(first,last,tail=False):
    for i in range(first,last):
        t=i/27
        p=spine(i)
        r=.017-.008*t
        tube([p+X*x for x in (-.012,-.009,0,.008,.012)],[r*.86,r,r*.68,r,r*.85],10,14,True)
        for k in (-1,1):
            tube([p+Z*(k*r*.24),p+P(.007,0,k*.021),p+P(.027,0,k*(.067-t*.037))],
                 [.005,.004,.0015],10,8)
        if i<13:
            length=.145-.005*i+.021*sin(pi*i/13)
            for sign in (-1,1):
                pts=[p+P(.034*u,.073*sign*sin(u*pi*.95)*(.91-i*.031),-length*u) for u in [k/10 for k in range(11)]]
                tube(pts,[.0049-.0033*k/10 for k in range(11)],10,8)
        if i in range(6,16):
            tube([p+P(.023,0,.051),p+P(.044,0,.081),p+P(.085,0,.092+.059*sin((i-5)*pi/11))],
                 [.0043,.003,.001],10,7)
    if tail:
        for sign in (-1,1):
            for i in range(13):
                d=i/12
                p=spine(last-1)+Z*(sign*d*.014)
                tube([p,p+P(.033,0,sign*(.019+d*.034)),p+P(.09+.063*d,0,sign*(.012+.163*d))],
                     [.005,.0034,.0009],10,9)

def torso():column(0,15)
def tail():column(15,27,True)

def cradle(close=False):
    # Three inset stones sit against a carved rail. Brass cradle forks index the bones.
    for k in range(3):
        z=k*.022
        a=.498-.019*k
        beam(P(-a,0,z),P(a,0,z),.163-.02*k,.028,7 if k==1 else 3,True,.05,up=Z)
        for side in (-1,1):
            post(P(side*a,0,z-.012),.081-.01*k,.026,7 if k==1 else 3,False,30)
    for i,x in enumerate((-.334,0,.334)):
        h=(.219,.295,.246)[i]
        for z,r,size,c in ((.058,.038,.018,7),(.074,.019,h-.079,9),(.084,.025,.016,7),(h-.017,.024,.017,7)):
            post(P(x,.016,z),r,size,c,False,22)
        for s in (-1,1):
            tube([P(x,.016,h),P(x,.046*s,h-.003),P(x,.064*s,h+.026)],.0046,7,10)
        if not close:
            rail(P(x,-.078,.027),.039,.005,7,32)
            disc(P(x,-.079,.027),[(-.004,.035),(.009,.036)],11,28)
            for k in range(4):
                delta=spoke(pi*(.25+.5*k))
                tube([P(x,-.081,.027)+delta*.04,P(x,-.095,.027)+delta*.025],[.0035,.0029],7,7)
            continue
        # Bushed bezel with a dark seat, counter-twisted silver wire,
        # stippling and four bent claws thrown over the glass.
        seat=P(x,-.079,.027)
        disc(seat,[(-.002,.038),(.004,.044),(.011,.043)],11,58)
        turning(seat,[(-.008,.034),(-.012,.035),(-.013,.039),(-.01,.044),(-.005,.047),(.006,.047),
                      (.008,.045),(.005,.035)],7,68)
        rail(seat-Y*.009,.044,.0019,9,62)
        rail(seat-Y*.013,.0358,.0014,10,62)
        for direction in (-1,1):
            braid=[]
            for j in range(217):
                t=j*tau/216
                r=.041+.00132*direction*cos(t*18)
                braid.append(seat+P(r*cos(t),-.0127+.00127*direction*sin(t*18),r*sin(t)))
            tube(braid,.00117,7 if direction<0 else 9,7)
        for k in range(36):
            t=(k+.5)*tau/36
            orb(seat+P(.038*cos(t),-.0131,.038*sin(t)),.00091,9,6)
        for k in range(4):
            t=pi*(.25+.5*k)
            tip=seat+spoke(t)*.025-Y*.0154
            tube([seat+spoke(t)*r-Y*y for r,y in ((.039,.009),(.035,.014),(.032,.016),(.028,.0168),(.025,.0154))],
                 [.0037,.0031,.0029,.0025,.00215],7,10,True)
            orb(tip,(.0032,.0029,.0033),7,11)
        for s in (-1,1):
            # Recessed scroll escutcheons sit on the wood fascia.
            for j in (-1,1):
                path=[seat+P(s*(.049+.052*k/25),.005+.003*sin(pi*k/25),j*(.003+.007*sin(k*pi/25))) for k in range(26)]
                tube(path,.00176,9,8,True)
            lug(seat+P(s*.089,.005,0),.004,7)
    for x in (-.491,.491):
        post(P(x,0,-.044),.059,.037,11,True,24)
        ring(P(x,0,-.011),.051,.008,7,23)

def worn(phase):
    # Three different glass blanks. Rounded fracture ridges run under the frosted skin.
    strips=[]
    for y,r in ((-.348,.114),(-.34,.327),(-.316,.54),(-.278,.715),(-.215,.862),(-.132,.965),
                (-.058,1.01),(.038,1.035),(.123,.995),(.181,.902),(.232,.68),(.249,.399)):
        strip=[]
        for j in range(64):
            t=j*tau/64
            curve=1+.089*sin(3*t+phase)+.051*cos(4*t+2*phase)+.067*sin(2*t)+.009*cos(t*9+phase*4)
            drift=r*(.02*sin(3*t+phase)+.011*cos(t*6+phase-y*5))
            strip.append(P(r*curve*cos(t),y+drift,r*curve*.945*sin(t))*.098)
        strips.append(strip)
    sweep(strips,14,True,False)
    for k in range(5):
        angle=k*1.12+phase
        p=P(.042*cos(angle),-.029,.036*sin(angle))
        orb(p,.0025+.001*(k%3),14,10)

def legs():
    for x in (-.491,.491):
        p=P(x,0,-.876)
        post(p,.016,.851,11,True,19)
        for z in (0,.138,.761,.816):
            post(p+Z*z,.026,.039,7,False,26)
            ring(p+Z*(z+.022),.027,.004,9,14)
        post(p,.047,.013,9,True,24)
        tube([p+Z*.587,p+Z*.738-X*x*.114,p+Z*.854-X*x*.325],[.009,.011,.009],7,13)

def build_curios():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    from vitrine import vitrine,dome,spindle
    poses=[('Spindle',spindle,P(1.291,0,1.281)),('Vitrine',vitrine,P(2.11,0)),('Pane',dome,P(2.11,0)),('Mount',cradle,P(0,0)),('Bezel',lambda:cradle(True),P(0,1.22)),('Stands',legs,P(0,0)),('Jaw',skull,P(0,0)),('Ribs',torso,P(0,0)),('Fan',tail,P(0,0))]
    for i,name in enumerate(('Fern','Milk','Amber')):
        poses.append((name,lambda phase=i:worn(phase*1.64),P((i-1)*.334,-.086,.027)))
    for name,fn,offset in poses:
        lanterns.clear()
        random.seed('cabinet-'+name)
        export('MarineCurio'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            if name in ('Fern','Milk','Amber'):ob.scale*=.315
            assert len(ob.data.uv_layers)==3
    scene_path=Path(__file__).resolve().with_name('Curios.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,scene_path.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(scene_path),compress=True,relative_remap=False)
