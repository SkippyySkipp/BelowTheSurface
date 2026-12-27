"""Stillwater field atlas. A gilt roller, sprung paper clasps, stitch
punch, hanging map pins and wind rose. The two strips of linen take ink
from the crews' own survey records at runtime. Units in metres."""
from soundings import *
from veranda import spar,binding

def frame():
    # Face of page runs X (-1.04,1.04) to Z (-.536,.536) at y=-.038
    for side in (-1,1):
        p=P(1.046*side,0)
        tube([p+Z*z for z in (-.761,-.643,-.583,-.412,.42,.581,.632,.767)],
             [.028,.081,.076,.06,.061,.083,.078,.023],1,22,True)
        for k in (-1,1):
            post(p+Z*(.532*k-.047),.089,.096,9,True,24)
            for j in (-1,1):ring(p+Z*(.53*k+.045*j),.086,.008,7,28)
            orb(p+Z*(.733*k),(.042,.042,.072),7,21)
            q=p+Z*(.6*k)
            tube([q,q+P(side*.146,.058),q+P(side*.198,.175),q+P(side*.151,.28)],
                 [.023,.033,.026,.019],9,11,True)
        a=P(0,0,.557*side)
        tube([a+X*x for x in (-1.176,-1.125,-1.04,-.94,.94,1.04,1.125,1.176)],
             [.032,.067,.071,.056,.056,.071,.067,.032],1,32,True)
        for j in range(13):
            p=a+X*(j-6)*.15
            hoop(p,Y*.057,Z*.057,.007,7,19)
            if j%3==0:
                path=[p-Y*.073,p-Y*.091-side*Z*.05,p-Y*.064-side*Z*.104]
                spar(path,.061,.009,7,True,X)
                lug(path[0],.015,9)
        # Suspended bindings attach to the arch above and the rail below.
        for x in (-.73,.73):
            p=a+X*x
            tube([p,p+P(0,.068,side*.198),p+P(0,.26,side*.356)],.014,9,11,True)
            hoop(p+P(0,.26,side*.356),Y*.04,Z*.048,.011,7,19)
    for k in range(15):
        x=(k-7)*.136
        spar([P(x,.043,-.553),P(x,.043,.553)],.135,.068,0,True,Y)
    for p in (P(-.93,-.064,-.417),P(.938,-.064,.417)):
        disc(p,[(-.016,.079),(.031,.072),(.064,.052)],9,32,True)
        rail(p,.083,.009,7,38)
        for i in range(8):
            v=spoke(tau*i/8)
            tube([p-Y*.018,p-Y*.026+v*.029,p-Y*.02+v*(.071 if i%2==0 else .04)],[.005,.012,.001],10,10)
    for j in range(22):
        p=P(0,-.048,(j-10.5)*.044)
        tube([p-X*.016,p-Y*.005+Z*.004,p+X*.016+Z*.009],.0032,7,8)

def clasp():
    disc(P(0,0),[(-.034,.067),(-.028,.076),(0,.066),(.016,.056)],3,32,True)
    rail(-Y*.032,.047,.006,9,32)
    for j in range(8):
        p=spoke(tau*j/8)
        orb(p*.057-Y*.032,.006,7,11)
    for s in (-1,1):
        tube([P(.021*s,-.017,-.034),P(s*.031,-.016,-.09),P(s*.067,-.03,-.126)],
             [.015,.021,.016],6,11,True)
    for i in range(2):
        hoop(P((i-.5)*.024,-.037),X*.018,Z*.009,.0036,10,19)

def buoy():
    # Furlable chart pennant. Off the keel line and no physical obstruction.
    post(-Z*.39,.053,1.401,0,True,15)
    tube([Z*z for z in (-.316,-.151,-.047,.029,.151,.193)],[.162,.296,.364,.368,.317,.228],2,28,True)
    for z,r in ((.181,.251),(.041,.362),(-.104,.326),(-.288,.202)):
        ring(Z*z,r,.023,7 if z>0 else 11,32)
    for k in range(8):
        v=direction(k,8)
        tube([v*.212-Z*.296,v*.369-Z*.061,v*.346+Z*.088,v*.214+Z*.211],.014,9,11)
    post(Z*.958,.087,.158,7,True,15)
    orb(Z*1.08,.085,15,19)
    for j in range(3):
        path=[]
        for i in range(11):
            t=i/10
            p=P(.529*t,.063*sin(7*t),.609+.091*t+j*.097*(1-t*.78))
            v=Z*.098*(1-t*.78)
            path.append([p,p+v,p+v+Y*.009,p+Y*.009])
        sweep(path,10 if j==1 else 6,True)
    binding(Z*.282,.066,5,.011)

def build_vellum():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Frame',frame,P(0,0,1.72)),('Seal',clasp,P(0,-.068,1.752)),('Float',buoy,P(2,0))]:
        random.seed('vellum-'+name)
        lanterns.clear()
        export('MarineVellum'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Vellum.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
