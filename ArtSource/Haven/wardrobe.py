"""Double leaf diving locker with a slatted drying tray, hanger, hose clips and boot hooks."""
from vitrine import *
from soundings import ring

def flute(at,axis,width,height,corner,size,c):
    # Rolled picture-frame profiles in a vertical plane. Round the top
    # corners with real tangent arcs so light follows the shoulders.
    pts=[]
    for i,(x,z) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for k in range(10):
            a=(i+k/9)*pi/2
            pts.append(at+axis*(x*(width-corner)+corner*cos(a))+Z*(z*(height-corner)+corner*sin(a)))
    tube(pts+[pts[0]],size,c,9)

def field(p,w,h,front,c):
    # Cross-sections lie in the x/z plane. Taper the enamel in its own
    # plane so thin panels never invert the mould's bevel at the rim.
    contours=[]
    for depth,edge in ((-.016,.005),(-.008,0),(.002,0),(.006,.004)):
        curve=profile(w-edge,h-edge,.108-edge,0)
        row=[p+P(v.x,front*depth,v.y) for v in curve]
        contours.append(row if front<0 else list(reversed(row)))
    sweep(contours,c,False,True)

def casing():
    # Continuous toe board, turned column feet and two little brass ferrules.
    for i in (-1,1):
        for s in (-1,1):
            p=P(.496*i,.25*s)
            tube([p+Z*h for h in (-.005,.01,.043,.061,.103,.115,.158)],
                [.076,.08,.076,.057,.073,.081,.079],1,28,True)
            for h,r in ((.019,.08),(.113,.083)):ring(p+Z*h,r,.0065,7,28)
        mould(P(.562*i,0,.147),.044,.326,.041,2.036,0,True)
        for j in range(6):
            mould(P(.607*i,-.237+j*.095,.217),.008,.046,.006,1.868,3 if j%3 else 0)
        flute(P(.618*i,0,1.157),Y,.279,.932,.114,.021,1)
        flute(P(.624*i,0,1.157),Y,.238,.889,.102,.0065,7)
        for side in (-1,1):
            p=P(.579*i,.298*side,.188)
            post(p,.052,1.921,1,False,26)
            for h,r in ((.061,.053),(.091,.052),(1.826,.053),(1.861,.053)):
                ring(p+Z*h,r,.008,7,25)
        # The side panel is split by a rail at the level of the desk.
        mould(P(.612*i,0,.922),.024,.285,.02,.046,1)
        for y in (-.212,.212):orb(P(.641*i,y,.943),.011,7,12)
    mould(P(0,.281,.119),.58,.039,.036,2.12,0,True)
    for i in range(13):mould(P((i-6)*.081,.229,.176),.039,.018,.016,1.995,1 if i%3 else 0)
    for h,w,d,t,c in ((.088,.632,.366,.089,1),(.161,.637,.366,.017,7),(.179,.617,.353,.043,0),
        (2.095,.629,.361,.062,1),(2.149,.643,.383,.023,7),(2.168,.651,.387,.057,0),(2.22,.638,.376,.023,3)):
        mould(P(0,0,h),w,d,.087,t,c,True)
    # Curved transom like the rim of the reading desk. The arch is fixed to
    # the carcass, clear of the leaves and the top of a stored diving suit.
    for h,r,c in ((0,.024,1),(.018,.012,7)):
        path=[P(x*.607,-.347,2.229+h+.11*(1-x*x)**2) for x in [j/26 for j in range(-26,27)]]
        tube(path,r,c,13)
    for j in range(25):
        x=(j-12)/12
        post(P(.556*x,-.347,2.218),.024,.019+.11*(1-(x*.914)**2)**2,1,False,10)
    # Opal working light tucked beneath the cornice.
    for z,r,c in ((2.077,.083,7),(2.054,.062,15)):
        a=P(-.29,-.242,z)
        b=P(.29,-.242,z)
        tube([a-X*.019,a,b,b+X*.019],[r*.41,r*.46,r*.46,r*.41],c,18)
    for i in range(22):
        beam(P((i-10.5)*.047,-.28,.219),P((i-10.5)*.047,.258,.219),.041,.032,1,False)
    tube([P(-.564,0,2.049),P(.564,0,2.049)],.022,7,18)
    for i in (-1,1):
        for j in range(5):
            p=P(.467*i,.182,.391+j*.29)
            disc(p,[(-.036,.031),(.046,.036)],7,17)
            tube([p+P(0,-y,z) for y,z in ((.011,0),(.077,0),(.121,-.032),(.174,-.022),(.208,.027))],.013,9,11)
            orb(p+P(0,-.208,.027),.021,7,10)
        for j in range(3):
            p=P(.566*i,-.333,.33+j*.754)
            post(p,.037,.15,9,False,22)
            for k in (0,.078,.148):ring(p+Z*k,.038,.006,7,22)

def panel():
    # Oiled quarter-sawn stiles, a recessed enamel field, a radial marquetry
    # rose and a reinforced louver for draining a wet suit.
    mould(P(.28,0,.227),.277,.039,.033,1.858,1,True)
    for x in (.047,.513):mould(P(x,-.044,.237),.041,.026,.019,1.829,0,True)
    for z in (.241,.592,1.998):mould(P(.28,-.05,z),.258,.025,.019,.064,0,True)
    field(P(.28,-.068,1.313),.174,.631,-1,2)
    eye=P(.28,-.067,1.313)
    flute(eye,X,.189,.647,.119,.023,3)
    flute(eye-Y*.015,X,.169,.623,.112,.0065,7)
    flute(eye-Y*.002,X,.205,.662,.124,.005,9)
    for i in range(5):
        q=P(.28,-.048,.321+i*.055)
        beam(q-X*.171,q+X*.171,.067,.023,3,False,up=Y+Z*.53)
        tube([q-X*.169-Y*.029+Z*.011,q+X*.169-Y*.029+Z*.011],.0045,9,9)
    # Eight raised points match the existing rug and seat cushions.
    p=P(.28,-.084,1.547)
    disc(p,[(-.003,.141),(.017,.147)],1,54)
    for r,w in ((.122,.0045),(.143,.007)):rail(p-Y*.011,r,w,7,54)
    for i in range(8):
        a=tau*i/8
        u=spoke(a)
        v=spoke(a+pi/2)
        tip=.118 if i%2==0 else .083
        tube([p-Y*.009+u*.012,p-Y*.016+u*.045,p-Y*.011+u*tip],[.021,.017,.002],7 if i%2==0 else 9,9)
        lug(p+spoke(a+pi/8)*.131-Y*.012,.005,7)
    lug(p-Y*.024,.022,7)
    for sign in (-1,1):
        mount=P(.438,-.083,1.057+sign*.116)
        disc(mount,[(-.029,.034),(-.009,.041),(.018,.033)],7,25)
        rail(mount-Y*.024,.033,.004,9,26)
    path=[P(.438,-.108-.065*sin(t),1.057+.116*cos(t)) for t in [pi*j/26 for j in range(27)]]
    tube(path,[.014+.005*sin(j*pi/26) for j in range(27)],7,15)
    # Shaped cedar lining with narrow brass retaining rails, a spare
    # braided hose and straps secured to the inside of each door.
    q=P(.28,.051,1.397)
    field(q,.204,.568,1,0)
    flute(q+Y*.012,X,.207,.571,.114,.009,9)
    for x in (.143,.413):
        p=P(x,.071,1.787)
        tube([p,p+Y*.062,p+Y*.074+Z*.034],.014,7,14)
        orb(p+Y*.074+Z*.034,.019,7,14)
        for k in range(2):
            loop=[p+P((.069+.018*k)*cos(tau*i/44),.039+.014*k+.014*sin(2*tau*i/44),.287*(sin(tau*i/44)-1)) for i in range(45)]
            tube(loop,.012,12,10)
        mould(P(x,.139,1.398),.097,.023,.018,.06,1)
        orb(P(x,.163,1.427),.014,7,12)
    for j in (0,1):
        q=P(.273,.046,.312+.368*j)
        mould(q,.224,.042,.036,.088,1)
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
        for ob in list(bpy.context.selected_objects):
            ob.location=offset
            if name=='Leaf':
                other=ob.copy()
                other.scale.x*=-1
                other.location=P(.56,-.339)
                bpy.context.collection.objects.link(other)

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Wardrobe.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',file.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/file.name),compress=True,relative_remap=False)
