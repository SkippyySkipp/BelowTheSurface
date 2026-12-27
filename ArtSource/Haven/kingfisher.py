"""Glass Mile. Spun bronze hoops and raised teak bed. Passage runs along X,
6 m to the next expansion joint. The glazed shells are generated to match the supports."""
from soundings import *
from veranda import spar,binding,lantern

def rib():
    for x in (-.099,.099):
        hoop(P(x,0,1.195),Y*1.54,Z*1.54,.067,9,72)
        hoop(P(x,0,1.195),Y*1.46,Z*1.46,.023,7,72)
    for j in range(32):
        v=Y*cos(tau*j/32)+Z*sin(tau*j/32)
        p=Z*1.195+v*1.53
        tube([p-X*.191,p-X*.121,p+X*.117,p+X*.198],[.068,.043,.046,.068],2,12,True)
        orb(p+X*.201,.043,7,11)
        orb(p-X*.201,.043,7,11)
    for s in (-1,1):
        p=Y*1.082*s+Z*.78
        tube([p+Y*s*.271,p-Y*s*.079,p-Y*s*.133+Z*.076,p-Y*s*.133+Z*.189],.038,9,12,True)
        lantern(p-Y*s*.133+Z*.327,.524)
        spar([p-Z*.523,p-Y*s*.39-Z*.848],.133,.125,2,True)
        rail(p,.083,.017,7,19)

def bed():
    for j in range(9):
        p=Y*(j-4)*.191-Z*.058
        spar([p-X*3,p-X*1.56,p+X*1.363,p+X*3],.183,.104,0 if j%4==0 else 1,True)
        for k in range(4):
            post(p+X*(k*1.778-2.665)+Z*.031,.018,.023,9,False,12)
    for k in range(11):
        p=X*(k-5)*.572
        for s in (-1,1):
            q=p+Y*.939*s
            tube([q-Z*.186,q+Y*.166*s-Z*.006,q+Y*.193*s+Z*.16],.028,9,11,True)
            if k%5==0:
                tube([q,q+Z*.227,q+Y*.131*s+Z*.451,q+Y*.119*s+Z*.734],.039,9,14,True)
                ring(q+Y*.119*s+Z*.733,.066,.013,7,19)
    for s in (-1,1):
        p=Y*.916*s
        spar([p-X*3,p+X*3],.094,.159,2,True)
        for y,z,w,c in ((.14,.755,.049,7),(.147,.59,.016,9),(.15,.475,.016,9),(.08,-.298,.108,11),(.771,2.488,.03,9)):
            q=p+Y*s*y+Z*z
            if z>2:q=Y*.774*s+Z*z
            tube([q-X*3,q+X*3],w,c,16)
    for k in (-1,1):
        p=X*2.821*k
        for j in range(5):
            q=p+Y*.27*(j-2)
            tube([q-X*.051-Y*.069,q+X*.033,q-X*.051+Y*.069],.013,7,9)

def support():
    for s in (-1,1):
        p=Y*.923*s-Z*.402
        path=[p-Z*j+Y*s*.044*math.sqrt(j) for j in (0,.21,.58,1.347,3.86,7.431,14.7,30.92,61.18)]
        tube(path,[.247,.336,.196,.171,.169,.188,.193,.23,.248],2,22,True)
        for q in path[:7]:
            for n in (0,.163):ring(q-Z*n,.224,.035,9,33)
        for j in (-1,1):
            tube([p-Z*2.177,p-Z*1.25+X*.839*j,p+X*1.29*j],.091,9,14,True)
        for k in range(5):
            q=p-Z*(k*1.76+.66)
            tube([q,q-Y*.923*s-Z*.728],.067,7,13,True)
            tube([q,q-Y*.923*s+Z*.729],.067,7,13,True)
    for j in (0,1.43,3.76,7.325):
        q=-Z*(j+.372)
        spar([q-Y*1.333,q+Y*1.333],.26,.171,11,True)

def arch():
    for s in (-1,1):
        p=X*.226*s+Z*1.195
        for r,w,c in ((1.563,.061,9),(1.467,.041,7),(1.358,.032,8)):
            hoop(p,Y*r,Z*r,w,c,72)
        for j in range(18):
            v=Y*cos(j*tau/18)+Z*sin(j*tau/18)
            tube([p+v*1.343,p+v*1.633],.039,9,11)
        lantern(p+Z*.982,.731)
    for j in range(7):
        q=X*((j-3)*.072)+Z*1.195
        hoop(q,Y*1.467,Z*1.465,.041,8 if j%2 else 2,64)
    for j in range(16):
        d=Y*cos(tau*j/16)+Z*sin(tau*j/16)
        p=Z*1.195+d*1.592
        tube([p-X*.342,p+X*.342],.061,7,14,True)
        for s in (-1,1):orb(p+X*.357*s,.069,9,11)

def build_kingfisher():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Rib',rib,P(0,0)),('Bed',bed,P(3,0)),('Brace',support,P(0,0)),('Lock',arch,P(6,0))]:
        random.seed('kingfisher-'+name)
        lanterns.clear()
        export('MarineKingfisher'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Kingfisher.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
