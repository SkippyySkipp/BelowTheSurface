"""Switchable outlet gear for the Petrel current lab. All pivots relative to the rear sill."""
from soundings import *
from veranda import spar,lantern,binding

def bridge():
    for s in (-1,1):
        p=X*s*.625
        tube([p+Z*z for z in (0,.132,.369,.992,1.728,2.11,2.188)],[.127,.161,.092,.074,.085,.109,.066],2,24,True)
        for z in (.23,.378,.74,1.389,1.62,1.925):
            ring(p+Z*z,.11 if z<.38 else .089,.019,7,28)
        tube([p+Z*.811,p-Y*.421],.046,9,12,True)
        tube([p+Z*1.49,p-X*s*.15+Z*1.735,p-X*s*.251+Z*1.791],.027,9,14)
        orb(p+Z*2.192,.071,7,19)
    for h in (1.833,2.013):
        path=[P(.738*j/10,0,h-.095*(j/10)**2) for j in range(-10,11)]
        spar(path,.117,.116,0,True)
        tube([p-Y*.07 for p in path],.024,7,11)
        for j in (2,5,9,11,15,18):lug(path[j]-Y*.09,.022)
    p=P(.513,-.187,2.307)
    hoop(p,X*.291,Z*.369,.033,9,45)
    lantern(p,1.015)
    p=P(-.461,-.011,2.433)
    tube([p-Z*.562,p,p-Y*.144,p-Y*.264],.043,9,15,True)
    tube([p-Z*.182,p+X*.343-Z*.466],.028,7,12)
    # Mouth of the aeration hose, perforated gauze under the rim
    p=P(.298,-.357,.094)
    tube([p+X*.469-Y*.455,p+X*.347-Y*.101,p,p+Z*.078,p+Z*.177],[.036,.037,.057,.081,.113],9,21,True)
    ring(p+Z*.181,.125,.022,7,28)
    for j in range(9):
        d=(j-4)*.025
        a=math.sqrt(.12**2-d*d)
        for v,w in [(X,Y),(Y,X)]:tube([p+Z*.182+v*d-w*a,p+Z*.182+v*d+w*a],.004,11,6)

def gate():
    for j in range(8):
        p=Z*(.137*j-.544)
        path=[p+P(.55*k/6,-.071+.06*(k/6)**2,.023*sin(k*.4+j*.59)) for k in range(-6,7)]
        spar(path,.083,.109,1 if j%3 else 2,True)
    for j in (-1,1):
        p=X*j*.447
        tube([p+Z*z-Y*.108 for z in (-.638,-.513,.37,.571,.652)],[.031,.043,.036,.052,.039],9,13,True)
        for i in range(8):lug(p+Z*(.137*i-.544)-Y*.14,.024)
    hoop(-Y*.144,X*.248,Z*.251,.028,7,34)
    disc(P(0,0),[(-.187,.082),(-.123,.115),(.041,.113)],9,26,True)
    for j in range(8):
        v=spoke(j*tau/8)
        tube([v*.078-Y*.152,v*.298-Y*.155],[.032,.01],7,9)
    tube([P(-.593,0,.576),P(.593,0,.576)],.052,11,16,True)

def bell():
    # Hollow bell, chased lips, separate fixed clapper with a lanyard.
    profile=[(.028,.041),(-.053,.063),(-.081,.128),(-.112,.148),(-.182,.155),(-.26,.174),
             (-.304,.203),(-.347,.245),(-.377,.25),(-.385,.223),(-.303,.176),(-.17,.135),(-.109,.097)]
    sweep([[direction(j,48)*r+Z*z for j in range(48)] for z,r in profile],7,True)
    for z,r in ((-.133,.15),(-.265,.179),(-.288,.194),(-.349,.241)):ring(Z*z,r,.01,9)
    tube([-Z*.09,-Z*.489],.021,11,13)
    orb(-Z*.364,.068,9,15)
    binding(-Z*.512,.024,4,.009)

def weight():
    for j in range(3):
        p=-Z*.099*j
        tube([p+Z*z for z in (-.051,-.029,.022,.04)],[.088,.126,.126,.095],11 if j!=1 else 7,29,True)
        ring(p,.127,.012,9,27)
    hoop(Z*.071,X*.049,Z*.061,.014,7,21)

def cord():
    tube([P(0,0),Z],.014,0,13,True)
    for k in range(3):
        path=[Z*(j/82)+direction(j+4*k,12)*.014 for j in range(83)]
        tube(path,.005,12,6)

def build_semaphore():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Bridge',bridge,P(0,0)),('Gate',gate,P(0,0,.74)),('Bell',bell,P(-.461,-.224,2.394)),('Weight',weight,P(-1.303,0,1.645)),('Cord',cord,P(-1.303,0,1.74))]:
        random.seed('semaphore-'+name)
        lanterns.clear()
        export('MarineSemaphore'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Semaphore.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
