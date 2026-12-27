"""Hollow return bottles, a letter, salvage float and six hand-cut
signs. The pawl, clamp and brass ferrule share one bored fixing diameter."""
from soundings import *
from veranda import spar,binding

def bottle():
    path=[(-.217,.079),(-.225,.104),(-.218,.119),(-.187,.127),(.046,.126),(.079,.122),
          (.106,.109),(.142,.077),(.168,.059),(.246,.052),(.258,.066),(.287,.067),(.295,.057),(.291,.043)]
    tube([Z*z for z,r in path],[r for z,r in path],2,48,True)
    for z,r in ((-.188,.125),(-.154,.124),(.037,.126),(.257,.064),(.282,.066)):
        ring(Z*z,r,.004,10,40)

def scroll():
    post(-Z*.263,.124,.045,9,True,32)
    for z in (-.224,-.168,.029):
        ring(Z*z,.129,.012,7,36)
    post(Z*.255,.047,.088,0,True,18)
    post(Z*.33,.052,.019,7,False,26)
    binding(Z*.151,.063,5,.008)
    for side in (-1,1):
        tube([P(side*x,0,z) for x,z in ((.112,-.234),(.143,-.213),(.139,.043),(.076,.167))],.009,9,11)
        hoop(P(side*.142,0,.068),Y*.029,Z*.039,.007,7,21)
    # Individual paper edges turn into a rolled spiral.
    rings=[]
    for i in range(84):
        a=i*.173
        r=.063-.0027*i/1.2*.146
        v=P(cos(a),sin(a))
        rings.append([v*(r+d)+Z*(z+.005*sin(i*.21)) for d,z in ((0,-.179),(0,.094),(.003,.093),(.003,-.179))])
    sweep(rings,10,True)
    binding(-Z*.074,.071,3,.006)
    disc(P(0,-.067,-.053),[(-.019,.029),(-.014,.037),(.009,.038)],6,21)
    orb(P(0,-.086,-.053),.014,7,11)
    hoop(Z*.38,X*.036,Z*.041,.008,7,22)

def lift():
    tube([Z*z for z in (-.203,-.174,-.121,.126,.184,.201)],[.048,.091,.125,.123,.084,.044],6,32,True)
    for j in range(8):
        u=direction(j,8)
        tube([Z*z+u*r for z,r in ((-.206,.046),(-.144,.119),(0,.129),(.142,.121),(.203,.047))],.007,10,9)
    for z in (-.132,.117):
        ring(Z*z,.127,.011,7,32)
    post(Z*.196,.036,.044,9,False,19)
    hoop(-Z*.224,X*.044,Z*.034,.009,9,17)
    tube([-Z*.243,-Z*.399],.006,10,9)

def sign(shape):
    p=P(0,0)
    disc(p,[(-.083,.287),(-.061,.313),(.09,.317),(.13,.211)],9,36,True)
    disc(p,[(-.093,.261),(-.069,.281)],(2,8,6,11,2,8)[shape],36,True)
    rail(-Y*.081,.281,.014,7,48)
    for i in range(6):lug(spoke(i*tau/6)*.282-Y*.094,.015,10)
    q=-Y*.111
    if shape==0:
        for j in (-1,1):
            tube([q+P(.144*sin(i*pi/15),0,.169*cos(i*pi/15)+j*.061) for i in range(16)],.014,10,11)
    elif shape==1:
        rail(q,.133,.017,10,38)
        for j in range(8):
            d=spoke(tau*j/8)
            tube([q+d*.121,q+d*.209],.012,10,10)
    elif shape==2:
        for i in range(6):
            d=spoke(tau*i/6)
            tube([q,q+d*.111,q+d*.209],[.011,.041,.004],10,11)
    elif shape==3:
        for i in range(3):
            z=i*.101-.102
            tube([q+P(k*.021,0,z+.036*sin(k*.47)) for k in range(-8,9)],.016,10,11)
    elif shape==4:
        tube([q+spoke(i*.226)*(.029+.0027*i) for i in range(69)],.015,10,11)
    else:
        for side in (-1,1):
            tube([q+P(x*side,0,z) for x,z in ((0,-.129),(.17,-.036),(.152,.048))],.016,10,11)
        tube([q-Z*.17,q+Z*.176],.016,7,10)
        rail(q+Z*.144,.049,.014,10,24)
        tube([q-X*.11+Z*.053,q+X*.11+Z*.053],.016,10,10)

def build_flask():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Bottle',bottle,P(0,0)),('Letter',scroll,P(0,0)),('Lift',lift,P(.641,0))]+[('Mark'+str(k),lambda i=k:sign(i),P((k-2.5)*.72,1)) for k in range(6)]:
        random.seed('flask-'+name)
        lanterns.clear()
        export('MarineFlask'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Flask.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
