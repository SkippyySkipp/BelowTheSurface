"""Adjustable workshop pontoons, rolling jacks, bronze drain fittings, cable carrier."""
from soundings import *
from veranda import spar,lantern,binding

def hanger():
    # Project the guide above the wire. Keep both sides and the whole lower half clear for cargo.
    for s in (-1,1):
        p=X*.234*s
        tube([p+P(0,1.563,-.19),p+P(0,1.302,.447),p+P(0,.186,.448),
              p+P(0,-.042,.386),p+P(0,-.07,.321)],[.082,.071,.062,.078,.068],9,16,True)
        tube([p+P(0,1.627,-.683),p+P(0,.576,.393)],.039,7,13)
    tube([P(-.332,0,.414),P(.332,0,.414)],.049,2,15,True)
    disc(Z*.343,[(-.166,.077),(-.121,.114),(-.082,.073),(.083,.073),(.122,.114),(.149,.083)],7,24,True)
    lug(Z*.343-Y*.163,.033,11)

def barge():
    # Sealed flotation capsule with ferrules, inspection manway and anti-slip walking strips.
    disc(P(0,0),[(-1.871,.068),(-1.817,.203),(-1.768,.277),(-1.691,.335),(-1.493,.368),(1.529,.368),
              (1.691,.331),(1.77,.262),(1.829,.176),(1.867,.084)],2,40,True)
    for j in (-1,1):
        for s in (.511,1.406,1.523):
            rail(Y*j*s,.374,.023,9,40)
        for k in range(12):
            p=spoke(k*tau/12)*.368+Y*j*1.474
            orb(p,.024,7,10)
        p=Y*j*1.611+Z*.324
        tube([p,p+Z*.122,p+Z*.133+Y*.231*j],.041,9,14,True)
        for s in (-1,1):
            p=Y*j*1.302+X*s*.359
            spar([p,p+Z*.383],.101,.094,9,True,X)
            orb(p+Z*.393,.061,7,12)
    for j in range(7):
        p=X*.124*(j-3)+Z*.399
        spar([p-Y*1.491,p,p+Y*1.491],.114,.076,1 if j%4 else 0,True)
    for j in (-1,1):
        p=Y*j*.924+Z*.432
        post(p,.202,.027,9,True,35)
        ring(p+Z*.03,.183,.016,7,29)
        for k in range(7):orb(p+direction(k,7)*.156+Z*.032,.017,7,9)
        tube([p-X*.076+Z*.023,p-X*.068+Z*.092,p+X*.068+Z*.092,p+X*.076+Z*.023],.012,11,10)

def jack():
    for s in (-1,1):
        b=Y*s*.174
        tube([b+Z*z for z in (-.629,-.433,-.27,0,1.223,2.693,2.819)],[.136,.113,.096,.077,.061,.084,.064],11,22,True)
        for z in (-.011,.879,1.799,2.614):ring(b+Z*z,.082,.019,7,29)
        tube([b-Z*.182,b+Y*.458*s+Z*.397,b+Z*1.126],.037,9,12,True)
        tube([b+Z*.622,b+X*.392+Z*.391],.052,7,13)
    disc(Z*2.577,[(-.337,.123),(-.239,.172),(-.164,.124),(.164,.124),(.237,.172),(.333,.123)],9,32,True)
    lantern(Z*2.965,.677)
    for j in range(20):
        p=Z*(j*.123+.105)
        tube([p,p+X*(.146 if j%5==0 else .084)],.013,10,9)
    for z in (-.231,.36,2.446):
        tube([P(0,-.336,z),P(0,.336,z)],.074,9,13,True)

def roll():
    # Section runs outward from a side jack to the centreline.
    for s in (-1,1):
        p=Y*.142*s
        spar([p,p-X*.39,p-X*.881,p-X],.12,.122,9,True)
        for j in range(8):
            lug(p+X*(-.096-j*.119)+Z*.01-Y*.056,.023,7)
        tube([p-Z*.301,p-X*.403-Z*.04],.051,11,13,True)
    for x in (.011,.354,.491,.671,.815,.957):
        disc(-X*x,[(-.219,.045),(-.191,.083),(.19,.083),(.226,.045)],2,18,True)
        rail(-X*x-Y*.18,.086,.011,7,19)

def vent():
    p=P(0,0)
    tube([Z*z for z in (-.122,-.082,-.044,.012,.06,.08)],[.086,.17,.131,.131,.209,.192],9,31,True)
    for z in (-.086,.032):ring(p+Z*z,.163,.019,7,39)
    for j in range(12):
        v=direction(j,12)
        orb(v*.139-Z*.102,.022,7,10)
        tube([v*.041-Z*.153,v*.106-Z*.146],.011,11,10)
    post(-Z*.141,.066,.034,7,True,8)
    ring(-Z*.119,.069,.012,10,29)

def build_tern():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Guide',hanger,P(0,0)),('Float',barge,P(1.61,0)),('Jack',jack,P(1.524,0)),('Roller',roll,P(1.524,0,1.53)),('Valve',vent,P(.713,0,1.58))]:
        random.seed('tern-'+name)
        lanterns.clear()
        export('MarineTern'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Tern.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
