"""Walkable rail saloons and a brass ticket machine, measured in metres.
The reveals on PuffinCabin are 3.734 m wide. Car centres are 4.4 m apart.
"""
from soundings import *
from veranda import spar
from cirrus import oval

def aisle():
    for j in range(10):
        y=-1.541-j*.182
        spar([P(x,y,-.077) for x in (-2.2,2.2)],.18,.151,1 if j%4 else 0,True)
    for side in (-1,1):
        x=1.877*side
        tube([P(x,y,.002) for y in (-3.27,-1.449)],.018,7,10)
        for j in range(4):
            orb(P(x+.063*side,-1.601-j*.494,.001),(.019,.019,.008),7,9)
    # Two interlaced borders and a rolled wool centre mat.
    spar([P(x,-2.39,.006) for x in (-2.196,2.196)],1.196,.016,6,True)
    for s in (-1,1):
        y=-2.39+.484*s
        for j in (-1,1):
            tube([P(x,y+j*.061,.014) for x in (-2.196,2.196)],.007,7,7)
            tube([P((k/144-.5)*4.392,y+.045*j*sin(k*tau/12),.019+.003*j*cos(k*tau/12)) for k in range(145)],.006,10,6)
    for k in range(5):
        q=P((k-2)*.884,-3.203,0)
        oval(q,[(0,.071),(.096,.066),(.207,.037),(.694,.026),(.798,.047)],9,1,12)
        for z in (.097,.671,.738):ring(q+Z*z,.041,.007,7,13)
    for h,r in ((.447,.016),(.82,.044)):
        tube([P(x,-3.203,h) for x in (-1.86,1.86)],r,7,12,True)

def join():
    # Pleats over a steel coupling. The opening is clear of the walking line.
    for j in range(9):
        x=(j-4)*.074
        thick=.039 if j%2 else .058
        q=P(x,-1.254,0)
        spar([q,q+Z*1.849],thick*2,.226 if j%2 else .29,2 if j%2 else 9,True)
        tube([q+P(0,-.592+.538*cos(t),1.81+.539*sin(t)) for t in [i*pi/36 for i in range(19)]]+
             [P(x,-2.361,2.349),P(x,-2.893,2.349),P(x,-3.103,2.283),P(x,-3.203,2.091),P(x,-3.203,.814)],thick,9 if j in (0,8) else 2,11)
    for s in (-1,1):
        q=P(.259*s,-1.464,.021)
        post(q,.034,1.802,7,True,15)
        for h in (.047,.147,1.419,1.639,1.768):ring(q+Z*h,.039,.009,9,14)
    for h in (.188,.813,1.656):
        tube([P(x,-1.489,h) for x in (-.271,.271)],.023,7,11,True)
    disc(P(0,-1.491,1.156),[(-.051,.171),(-.031,.19),(.028,.184),(.069,.145)],7,37,True)
    orb(P(0,-1.565,1.156),(.145,.074,.143),15,22)
    for j in (-1,0,1):
        z=1.156+j*.068
        tube([P(.162*sin(i*pi/20),-1.496-.151*cos(i*pi/20),z) for i in range(-10,11)],.008,9,7)

def punch():
    # Fluted foot, enamel housing, feed rollers, flywheel and sprung handle.
    oval(P(0,0),[(0,.178),(.028,.19),(.074,.152),(.153,.083),(.583,.049),(.757,.134),(.813,.137)],9,.844,29)
    for z,r in ((.032,.186),(.125,.096),(.571,.054),(.746,.129)):
        oval(Z*z,[(-.012,r),(.0,r+.009),(.013,r)],7,.844,25,False)
    for k in range(12):
        a=k*tau/12
        tube([P(r*cos(a),.844*r*sin(a),z) for z,r in ((.135,.093),(.184,.078),(.517,.053),(.587,.049))],.008,7,7)
    p=Z*.804
    spar([p-X*.197,p+X*.197],.288,.041,1,True)
    oval(p,[(.013,.167),(.042,.178),(.127,.171),(.213,.152),(.238,.129)],6,.741,28)
    for k in range(6):
        spar([p+P(x,-.126,.075+k*.018) for x in (-.067,.067)],.013,.008,9,True)
    for x in (-.124,.124):
        orb(p+P(x,-.086,.167),(.022,.022,.022),7,12)
    for z in (.031,.173):
        tube([p+P(x,-.149,z) for x in (-.104,.104)],.013,7,12,True)
    for y in (-.058,.051):
        tube([p+P(x,y,.242) for x in (-.119,.119)],.024,7,16,True)
    tube([p+P(.099+.106*cos(t),-.037,.253+.117*sin(t)) for t in [pi*i/23 for i in range(24)]],.014,7,10)
    orb(p+P(.208,-.037,.246),(.038,.038,.052),1,19)

def ticket():
    # A stock ticket rising from the feeder. Pivots at the bottom edge.
    path=[P(0,-.116*t*t,.193*t) for t in [i/9 for i in range(10)]]
    spar(path,.131,.006,10,True,Y)
    for k in (2,3,6,8):
        q=path[k]-Y*.007
        tube([q-X*.051,q+X*(.051 if k!=6 else .033)],.004,9,8)
    for k in range(5):
        orb(path[5]+P(.022*(k-2),-.007,0),(.006,.004,.006),1,8)


def build_whimbrel():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Aisle',aisle,P(0,0)),('Join',join,P(3,0)),('Punch',punch,P(0,0)),('Ticket',ticket,P(1,0))]:
        random.seed('whimbrel-'+name)
        lanterns.clear()
        export('MarineWhimbrel'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Whimbrel.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
