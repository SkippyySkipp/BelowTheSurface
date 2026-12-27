"""Double leaf diving locker with a slatted drying tray, hanger, hose clips and boot hooks."""
from vitrine import *
from soundings import ring

def casing():
    for i in (-1,1):
        for s in (-1,1):
            p=P(.486*i,.251*s)
            tube([p+Z*h for h in (0,.024,.081,.123)],[.063,.078,.049,.068],11,18,True)
            ring(p+Z*.068,.054,.006,7)
        mould(P(.568*i,0,.157),.041,.323,.036,2.118,2,True)
        for j in range(3):
            post(P(.611*i,-.216+j*.206,.19),.018,2.023,1,False,12)
        for h in (.17,1.91,2.231):mould(P(.569*i,0,h),.052,.331,.047,.043,7)
    mould(P(0,.278,.119),.576,.041,.037,2.18,0,True)
    for i in range(13):
        mould(P((i-6)*.081,.22,.176),.039,.018,.016,2.011,1 if i%3 else 0)
    for h,w,d,t,c in ((.098,.607,.33,.081,0),(.163,.61,.335,.028,7),(2.191,.607,.33,.071,1),
        (2.241,.62,.342,.065,9),(2.287,.604,.338,.047,2)):
        mould(P(0,0,h),w,d,.074,t,c,True)
    for i in range(22):
        beam(P((i-10.5)*.047,-.28,.207),P((i-10.5)*.047,.258,.207),.041,.038,11,False)
    tube([P(-.564,0,2.068),P(.564,0,2.068)],.022,7,14)
    for i in (-1,1):
        for j in range(5):
            p=P(.467*i,.182,.391+j*.29)
            disc(p,[(-.036,.031),(.046,.036)],7,17)
            tube([p+P(0,-y,z) for y,z in ((.011,0),(.077,0),(.121,-.032),(.174,-.022),(.208,.027))],.013,9,11)
            orb(p+P(0,-.208,.027),.021,7,10)
        for j in range(3):
            p=P(.566*i,-.333,.36+j*.812)
            post(p,.041,.159,9,False,16)
            for k in (0,.078,.155):ring(p+Z*k,.042,.005,7,19)

def panel():
    p=P(.281,0,.191)
    mould(p,.281,.041,.037,2,1,True)
    for x in (.051,.501):
        mould(P(x,-.048,.212),.048,.022,.019,1.962,2,True)
        post(P(x,-.075,.258),.008,1.874,7,False,10)
    for z in (.201,.544,1.83,2.096):
        mould(P(.281,-.05,z),.275,.032,.028,.072,2,True)
        for k in range(4):lug(P(.074+k*.138,-.083,z+.035),.011)
    for row,z in ((5,.313),(3,1.928)):
        for i in range(row):
            q=P(.281,-.044,z+i*.046)
            beam(q-X*.167,q+X*.167,.068,.021,11,False,up=Y+Z*.47)
    disc(P(.28,-.049,1.488),[(-.022,.147),(.023,.127)],11,31)
    for r in (.128,.15):rail(P(.28,-.072,1.488),r,.011,7,40)
    for i in range(8):
        a=tau*i/8
        tube([P(.28,-.08,1.488),P(.28+.107*cos(a),-.08,1.488+.107*sin(a))],[.018,.004],7,8)
    for i in (-1,1):
        p=P(.444,-.053,1.051+.131*i)
        disc(p,[(-.036,.035),(.014,.044)],7,18)
    tube([P(.444,y,1.051+z) for y,z in ((-.061,-.131),(-.129,-.131),(-.161,-.103),(-.16,.101),(-.129,.131),(-.061,.131))],.018,9,14)
    for k in range(11):ring(P(.444,-.16,.971+.016*k),.018,.003,7,21)
    for j in (0,1):
        q=P(.273,.046,.32+.368*j)
        mould(q,.224,.042,.036,.088,11)
        tube([q+P(x,y,.153) for x,y in [(-.213,0),(-.208,.079),(.208,.079),(.213,0)]],.009,7,11)

def stand():
    tube([Z*h for h in (0,.027,.048,.085,.11)],[.176,.19,.18,.102,.052],9,32,True)
    post(Z*.087,.036,1.501,11,True,21)
    for s in (-1,1):
        tube([P(0,0,1.45),P(.172*s,0,1.404),P(.29*s,0,1.34),P(.322*s,0,1.28)],
              [.042,.054,.036,.024],1,19)
    for h in (.129,.974,1.401,1.536):ring(Z*h,.047,.011,7)

def build_wardrobe():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Casing',casing,P(0,0)),('Leaf',panel,P(-.56,-.339)),('Stand',stand,P(0,0,.223))]:
        random.seed('wardrobe-'+name)
        lanterns.clear()
        export('MarineWardrobe'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Wardrobe.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
