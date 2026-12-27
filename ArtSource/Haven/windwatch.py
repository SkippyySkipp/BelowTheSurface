"""Coastal wind recorder with a pressure clock, chase bands and a three-cup rotor."""
from soundings import *

def socket():
    heights=[0,.021,.044,.095,.123,.167,.193]
    tube([Z*h for h in heights],[.274,.314,.312,.27,.25,.235,.161],4,32,True,.023)
    for z,r in [(.046,.31),(.121,.25),(.165,.225)]:ring(Z*z,r,.012,9,39)
    for i in range(9):post(direction(i,9)*.22+Z*.115,.023,.05,7,False,7)
    tube([Z*h for h in (.187,.207,.42,.46)],[.151,.166,.134,.143],0,21,True)
    ring(Z*.407,.142,.011,7)

def pole():
    tube([Z*h for h in (.415,.452,.706,1.41,1.908,2.085)],[.13,.142,.112,.089,.066,.048],2,25,True)
    for h,r in ((.466,.145),(.752,.116),(1.06,.108),(1.57,.093),(1.836,.08),(2.043,.06)):
        post(Z*h,r,.047,9,False,24)
        ring(Z*(h+.046),r,.009,7)
        ring(Z*h,r,.006,11)
    for s in (-1,1):
        tube([P(s*.16,0,.14),P(s*.179,.01,.32),P(s*.164,0,.52),P(s*.07,0,.712)],.018,7,12)
        tube([P(s*.14,0,.148),P(s*.189,0,.178)],.035,9,9)

def dial():
    # Face points out to sea. Rear conduit, split bezel, scale in three bands.
    disc(P(0,0),[(-.028,.217),(-.024,.254),(.033,.278),(.13,.262),(.169,.199)],11,48,True)
    disc(P(0,0),[(-.051,.232),(-.024,.252)],10,64)
    for d,r,w,c in [(-.051,.251,.018,7),(-.04,.266,.009,9),(.054,.277,.012,7),(.109,.271,.008,9),(-.053,.149,.004,9)]:
        rail(Y*d,r,w,c,56)
    for k in range(49):
        a=(k-24)*.095
        d=P(sin(a),0,cos(a))
        p=-Y*.058+d*.222
        tube([p,p-d*(.052 if k%4==0 else .025)],.005 if k%4==0 else .003,11 if k<32 else 9,8)
        if k%4==0:lug(d*.251-Y*.063,.009,9)
    for i in range(5):
        p=P((i-2)*.043,-.061,-.122)
        disc(p,[(-.006,.014),(.012,.013)],9 if i>2 else 11,12)
        if i<2:lug(p-Y*.005,.006,7)
    for s in (-1,1):
        p=P(.124*s,.14,-.154)
        tube([p,p-Z*.084,p-Z*.239-X*.061*s,p-Z*.272-X*.125*s],.024,9,11)
    ring(Z*.237+Y*.048,.068,.009,7,20)

def cups():
    tube([Z*h for h in (-.146,-.096,.039,.088)],[.051,.042,.064,.023],9,25,True)
    orb(Z*.086,.032,7,16)
    ring(Z*.018,.059,.008,7,21)
    for i in range(3):
        d=direction(i,3);w=Z.cross(d)
        tube([d*.044,d*.096,d*.291],[.026,.012,.012],7,12)
        # Closed, hollow hemispheres with a rolled lip.
        p=d*.315
        rows=[]
        for y,r in ((-.084,.013),(-.072,.051),(-.042,.083),(-.01,.094),(.023,.094),(.028,.088),(.018,.081),(-.02,.077),(-.05,.05),(-.069,.011)):
            rows.append([p+w*y+r*(Z*cos(tau*k/24)+d*sin(tau*k/24)) for k in range(24)])
        sweep(rows,7,False,True)
        hoop(p+w*.023,Z*.091,d*.091,.006,9,29)

def indicator():
    disc(P(0,0),[(-.023,.019),(-.011,.034),(.026,.031)],9,21,True)
    tube([-Z*.094,-Z*.028,Z*.02,Z*.183,Z*.207],[.012,.023,.014,.009,.002],11,12)
    lug(-Y*.021,.014,7)
    orb(Z*.176,.009,15,10)

def build_windwatch():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Base',socket,P(0,0)),('Pole',pole,P(0,0)),('Clock',dial,P(0,-.211,1.337)),
                        ('Hand',indicator,P(0,-.292,1.337)),('Cups',cups,P(0,0,2.187))]:
        random.seed('windwatch-'+name)
        lanterns.clear()
        export('MarineWindwatch'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Windwatch.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
