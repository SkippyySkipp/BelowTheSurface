"""A non-invasive sonar skiff and three soft anatomical chambers, in metres."""
from soundings import *
from cirrus import oval

def fringe():
    # Arched plankton sieves with a line of individually tapered rakers.
    for s in (-1,1):
        for i in range(4):
            y=.379*(i-1.5)
            def root(t):
                a=t*1.61-.684
                return P(s*(1.137+.067*sin(i*2.61))*cos(a),y+.075*sin(4*t),1.226*sin(a))
            tube([root(j/28) for j in range(29)],[.083-.023*sin(j*pi/28) for j in range(29)],6,14,True)
            for j in range(17):
                t=j/17
                p=root(t)
                length=.263+.091*sin(j*.611+i)
                path=[p+P(-s*length*u,.126*u*u,.06*u+.112*u*u*sin(7*t)) for u in (0,.42,.69,.93,1)]
                tube(path,[.034,.031,.022,.011,.004],10 if j%5 else 9,9)
                if j%4==0:orb(path[-2],(.022,.033,.017),15,9)
        for k in range(2):
            path=[P(s*(.886+.171*k)*cos(i*pi/24),-.87+.41*k,1.093*sin(i*pi/24)) for i in range(12)]
            tube(path,[.081-.037*j/12 for j in range(12)],6,13)

def plume():
    # Scalloped respiratory fans. The outer and inner sheets share a rolled lip.
    for w in range(7):
        a=tau*w/7
        v=spoke(a)
        b=spoke(a+pi/2)
        def point(t,h):
            r=1.354-.534*h+.073*sin(t*5*pi+h*4)*h
            return v*r+b*(.627*(t-.5)*(1.23-.36*h))+Y*(.214*sin(3*h)+.519*h+.017*sin(7*pi*t))
        rings=[]
        for j in range(24):
            t=j/23
            sheet=[point(t,i/13) for i in range(14)]
            rings.append(sheet+[p+v*.012-Y*.012 for p in reversed(sheet)])
        sweep(rings,6,True,True)
        for i in range(7):
            vein=[point(i/6,j/11)-Y*.018 for j in range(12)]
            tube(vein,[.022-.014*j/11 for j in range(12)],9,9)
            if i%2==0:orb(vein[-1],(.027,.039,.039),15,10)
        tube([point(i/30,1) for i in range(31)],.021,10,10)
        for s in (-1,1):
            p=point(.5+s*.427,.136)
            orb(p+v*.168,(.121,.139,.116),10,13)

def coil():
    # High pressure animal. Spiral pillows run the length of a reinforced valve.
    for j in range(12):
        a=tau*j/12
        path=[]
        for n in range(29):
            t=n/28
            radius=1.273-.142*sin(pi*t)+.036*cos(t*7)
            path.append(spoke(a+1.12*t)*radius+Y*(t-.5)*1.27)
        tube(path,[.126+.118*sin(n*pi/28)**.578 for n in range(29)],6,15,True,.022)
        for s in (-1,1):
            vein=[p+spoke(a+1.12*n/28+pi+s*.61)*(.124+.121*sin(n*pi/28)**.578) for n,p in enumerate(path)]
            tube(vein,.019,9 if s==1 else 10,9)
            for p in vein[2::8]:orb(p,(.047,.061,.041),15 if s>0 else 9,11)

def probe():
    # Flooded spherical array, fairing, antifouling rails, copper horns and a fin.
    disc(P(0,0),[(-.282,.043),(-.236,.107),(-.174,.152),(-.107,.177),(.012,.181),(.094,.142),
                  (.17,.109),(.262,.061),(.333,.042)],2,36,True)
    for y,r in ((-.211,.132),(-.109,.18),(-.043,.184),(.089,.149),(.293,.061)):
        rail(P(0,y),r,.011,7,29)
    p=P(0,-.231,0)
    disc(p,[(-.041,.079),(.01,.125)],7,28)
    orb(p-Y*.056,(.077,.048,.081),15,19)
    for i in range(8):lug(p+.107*spoke(i*tau/8)-Y*.018,.013,9)
    for s in (-1,1):
        p=X*s
        path=[p*x+P(0,y,z) for x,y,z in ((.118,.162,-.056),(.212,.107,-.029),(.238,-.126,.011),(.197,-.229,.046))]
        tube(path,[.034,.029,.018,.011],9,11,True)
        orb(path[-1],.023,15,10)
        for v in (-1,1):
            tube([p*x+P(0,y,v*z) for x,y,z in ((.132,.026,.12),(.163,.086,.206),(.232,.181,.203),(.272,.293,.119))],
                 [(.024,.096),(.027,.084),(.027,.053),(.01,.013)],6,13)
    rail(P(0,.251),.136,.017,11,34)
    for i in range(4):
        q=spoke(i*pi/2)
        tube([q*.074+Y*.158,q*.138+Y*.254],.012,7,9)

def sensor():
    # Probe-mounted iris. Each opposing pair occupies one sector.
    turning(P(0,0),[(-.043,.191),(-.038,.251),(-.018,.281),(.047,.262),(.067,.194)],7,39,True)
    for j in range(6):
        a=tau*j/6
        rows=[]
        for k in range(15):
            u=k/14
            p=spoke(a+.413*u)*(.194+.178*u)+Y*(.016-.26*u*u)
            b=spoke(a+.413*u+pi*.5)
            v=spoke(a+.413*u)
            rows.append([p+b*cos(tau*i/12)*(.048+.039*sin(u*pi))+v*sin(tau*i/12)*(.012+.013*sin(u*pi)) for i in range(12)])
        sweep(rows,2,False,True)
        for k in range(0,13,4):orb(rows[k][3],.017,15,9)
        tube([row[6] for row in rows],.012,9,9)

def build_whorl():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Fringe',fringe,P(0,0)),('Plume',plume,P(4,0)),
          ('Coil',coil,P(8,0)),('Probe',probe,P(0,3)),('Sensor',sensor,P(1,3))]:
        random.seed('whorl-'+name)
        lanterns.clear()
        export('MarineWhorl'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Whorl.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
