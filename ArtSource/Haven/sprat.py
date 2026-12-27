"""Sprat club. Sailcloth skipping fish, cork trap, depth hoops and recovery token.
Origin at the rim of the basket. Put the exercise float at 1.9 m above water."""
from soundings import *

def practice():
    def form(z,a,scale=1):
        r=(max(.005,1-z*z)**.51)*(.82+.20*z)*scale
        return P(.087*r*cos(a),.163*z,.113*r*sin(a)+.016*z*z)
    sweep([[form(i/22,a*tau/36) for a in range(36)] for i in range(-22,23)],6,True,True)
    sweep([[form(i/20,pi+k*pi/22,1.01) for k in range(23)] for i in range(-19,18)],10,False)
    for side in (-1,1):
        # Patched, overlocked seam, black glass eye with a crescent of reflected sky.
        for a in (-1.5,1.51):
            tube([form(i/20,a,1.024) for i in range(-19,20)],.0028,9,8)
        for z in range(-17,17,2):
            tube([form(z/20,side*1.53+k*.027,1.036) for k in range(-3,4)],.0019,7,7)
        for i in (0,1):
            y=-.41+i*.32
            sweep([[form(y+t,k*tau/32,r) for k in range(32)] for t,r in
                [(-.089,1),(-.075,1.058),(-.028,1.067),(.017,1.048),(.026,1)]],2,False,True)
        p=P(side*.059,.098,.025)
        orb(p,(.018,.023,.026),10,18)
        orb(p+X*side*.011,(.012,.016,.018),11,18)
        orb(p+X*side*.019+Y*.005+Z*.009,.0042,15,10)
        # Hand-filled fins slope away from the flank.
        tube([P(side*x,y,h) for x,y,h in [(.048,.04,.01),(.081,.014,.006),(.105,-.03,-.005),(.107,-.045,-.009)]],
              [.014,.022,.015,.003],6,14)
        tube([P(0,-.139,0),P(0,-.164,.019*side),P(0,-.191,.038*side),P(0,-.219,.067*side)],
              [.018,.031,.022,.005],2,19)
    tube([P(.039*cos(t*.147),.147+.01*sin(t*.147),-.011+.005*sin(t*.147)) for t in range(2,20)],.0038,9,9)

def trap():
    post(P(0,0,-.906),.455,.073,9,True,40)
    for z,r,w,c in [(0,.575,.045,6),(-.059,.567,.018,10),(-.616,.399,.019,7),(-.861,.476,.048,7)]:
        ring(Z*z,r,w,c,60)
    for i in range(20):
        a=tau*i/20
        for s in (-1,1):
            def knot(j):
                t=j/11
                d=a+s*j*.15708
                return P(cos(d),sin(d))*(.57-.18*sin(t*2.47))+Z*(-.846*t)
            tube([knot(j) for j in range(12)],.009,10 if s>0 else 1,7)
        if i%2==0:
            q=P(cos(a),sin(a))*.574
            tube([q-P(-sin(a),cos(a))*.059,q+P(-sin(a),cos(a))*.059],.05,7,12)
    # Carved catch tray, hollow support and floating ring of bound cork.
    for i in range(11):
        y=(i-5)*.076
        length=math.sqrt(.437**2-y*y)
        tube([P(-length,y,-.815),P(length,y,-.815)],.038,1 if i%2 else 0,10)
    for s in (-1,1):
        q=P(s*.30,0)
        tube([q+Z*i for i in (-1.96,-1.5,-1,-.86)],[.075,.051,.067,.078],9,19,True)
        for z in (-1.12,-1.81):post(q+Z*z,.083,.046,7,False,18)
        tube([q-Z*1.87,-q-Z*.96],.024,11,12)
    ring(-Z*1.926,.58,.144,6)
    for i in range(12):
        p=P(cos(i*tau/12),sin(i*tau/12))
        tube([p*(.58+.149*cos(a*tau/18))-Z*(1.926+.149*sin(a*tau/18)) for a in range(19)],.022,10,9)

def gate():
    def arc(t,r=1):
        return P(r*cos(t),0,r*sin(t))
    for i in range(8):
        a=tau*i/8
        tube([arc(a+n*pi/64) for n in range(17)],.062,2 if i%2 else 6,16,True)
        v=arc(a)
        for j in (-1,0,1):
            tube([arc(a+.035*j+t) for t in (-.014,0,.014)],[.072,.079,.072],7 if j else 10,14)
        if i%2:
            orb(v,(.09,.096,.091),15,16)
    for side in (-1,1):
        tube([P(side*.084,-.023,-.99),P(side*.061,-.026,-1.16),P(0,0,-1.28)],.011,10,8)
    post(P(0,0,-1.41),.096,.16,9,False,22)
    ring(P(0,0,-1.304),.094,.012,7)
    # Top notch carries an arrow pointing in the direction of travel.
    for x in (-.17,.17):
        tube([P(x,-.16,1.11),P(0,.12,1.11)],[.04,.038],10,10)
    tube([P(0,-.25,1.11),P(0,.12,1.11)],.038,6,12)
    tube([P(0,0,1.025),P(0,0,1.11)],.023,7,12)

def bell():
    post(P(0,0,-.19),.16,.071,9,True,28)
    tube([Z*t for t in (-.132,-.113,-.068,.082,.102,.121)],[.178,.179,.131,.126,.08,.04],7,28,True)
    for z in (-.11,-.09,.068):ring(Z*z,.152 if z<0 else .129,.009,9)
    tube([P(.087*cos(a*pi/24),0,.118+.092*sin(a*pi/24)) for a in range(25)],.015,7,14)
    for k in range(8):
        q=P(cos(k*tau/8),sin(k*tau/8))*.13
        orb(q,(.019,.019,.04),15,12)

def stay():
    tube([Z*i for i in (0,.493,1)],.011,1,12,True)
    for i in (0,.333,.666):
        tube([Z*(i+.018),Z*(i+.025)],.013,7,9)

def plummet():
    tube([Z*t for t in (0,.036,.079,.136,.195,.21)],[.237,.261,.24,.192,.152,.118],9,24,True)
    ring(Z*.065,.247,.012,7)
    post(Z*.2,.077,.048,6,False,16)
    tube([P(.053*cos(i*pi/14),0,.23+.054*sin(i*pi/14)) for i in range(15)],.012,7,13)

def mark():
    # Flat, tarred deck trim with brass studs and four ochre chevrons.
    for i in (-1,1):
        tube([P(-1.56,i*.84),P(1.56,i*.84)],.024,7,12,True)
        for k in range(18):
            x=-1.48+.173*k
            tube([P(x,i*.84),P(x+.084,i*.84)],.026,6 if k%2 else 10,12)
        for k in range(4):
            x=.61+k*.234
            tube([P(x,.276*i),P(x+.142,0)],.031,6 if k%2 else 7,11)

def blind():
    ring(P(0,0),.48,.065,9)
    for z in (-.03,.03):ring(Z*z,.52,.026,6)
    for i in range(6):
        t=i*tau/6
        tube([P(.49*cos(t),.49*sin(t)),P(0,0,-.163)],.016,9,11)
    orb(-Z*.167,.045,7,12)
    # Curled strips of kelp. Their distinct notches leave gaps for the seeker.
    for i in range(11):
        phase=R(0,tau)
        q=P(.48*cos(phase),.48*sin(phase))
        h=R(1.54,2.19)
        rows=[]
        for j in range(19):
            t=j/18
            k=phase+t*1.53
            c=q+P(.13*cos(k*4)*t,.28*sin(k*2)*t,h*t)
            r=P(cos(k),sin(k))*(.013+.17*(sin(pi*t)**.61))
            side=P(-sin(k),cos(k))*.022
            row=[c+r*x+side*s for x,s in ((-1,0),(-.39,.8),(0,1.86),(.42,.67),(1,0),(.25,-.12),(0,.41),(-.33,-.16))]
            rows.append(row)
        sweep(rows,8 if i%3 else 2,True,True)
        orb(q,(.123,.126,.155),4,14)
        tube([row[2] for row in rows],.007,8,7)

def build_sprat():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Practice',practice,P(0,0,1)),('Trap',trap,P(-1.5,0,2)),('Gate',gate,P(1.15,0,1.5)),('Bell',bell,P(0,0,.21)),('Blind',blind,P(3.25,0)),('Mark',mark,P(0,2)),('Plummet',plummet,P(0,-1)),('Stay',stay,P(0,-1,.25))]:
        random.seed('sprat-'+name)
        lanterns.clear()
        export('MarineSprat'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Sprat.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
