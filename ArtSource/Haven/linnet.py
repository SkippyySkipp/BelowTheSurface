"""Society display, registered to the enamel Service seals.
Walnut box with clipped corners and embroidered moire ribbon beds.
"""
from soundings import *
from veranda import spar

def outline(w,h,r,y):
    edge=[]
    for j,(x,z) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for k in range(10):
            t=pi*.5*(j+k/9)
            edge.append(P(x*(w-r)+r*cos(t),y,z*(h-r)+r*sin(t)))
    return edge

def board():
    # Recess a layered panel behind the rolled edge.
    for y,w,h,d,c in ((.041,.736,.306,.069,1),(-.017,.733,.301,.016,7),
                      (-.029,.717,.291,.023,0),(-.044,.693,.263,.012,2)):
        rings=[outline(w-v,h-v,.081-v,y-d*t) for t,v in
               ((0,.009),(.18,.002),(.39,0),(.63,0),(.91,.002),(1,.009))]
        sweep(rings,c,True)
    for w,h,r,c in ((.718,.292,.008,9),(.697,.274,.006,7),(.681,.252,.003,10)):
        pts=outline(w,h,.073,-.051)
        tube(pts+pts[:1],r,c,8)
    for s in (-1,1):
        for j in (-1,1):
            q=P(.649*s,-.054,.217*j)
            disc(q,[(-.011,.015),(-.008,.018),(.003,.019)],7,21)
            tube([q-Y*.011+P(t*.009,0,t*.007) for t in (-1,1)],.0016,1,6)
    for n in range(3):
        x=(n-1)*.435
        for s in (-1,1):
            if n!=2 and s==1:
                q=P(x+.217,-.056,0)
                tube([q-Z*.206,q-Z*.166,q+Z*.168,q+Z*.206],[.002,.006,.006,.002],9,9,True)
            for j in range(2):
                q=P(x+s*(.086-.019*j),-.071,.191)
                spar([q-Z*.054,q+Z*.046],.012,.008,7 if j==0 else 10,True,Y)
        spar([P(x,-.062,.057),P(x,-.062,.238)],.212,.01,(2,6,8)[n],True,Y)
        tube([P(x+t,-.068,.231) for t in (-.117,.117)],.009,7,12,True)
        p=P(x,-.063,.017)
        disc(p,[(-.011,.159),(-.004,.164),(.003,.164)],11,45)
        rail(p-Y*.011,.163,.005,9,55)
        for k in (-1,0,1):
            q=P(x+k*.072,-.056,-.198)
            disc(q,[(-.006,.022),(.003,.024)],11,22)
            rail(q-Y*.006,.022,.002,9,21)

def pip():
    # Four raised rays alternate with four short rays over enamel.
    disc(P(0,0),[(-.007,.019),(-.004,.02),(.003,.021)],7,24,True)
    disc(P(0,0),[(-.008,.016),(-.007,.017)],2,22)
    for j in range(8):
        q=spoke(j*tau/8)
        tube([-Y*.01,-Y*.01+q*(.009 if j%2 else .016)],[.004,.0008],10,7)
    orb(-Y*.012,.004,7,9)

def build_linnet():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Board',board,P(0,0)),('Pip',pip,P(0,-.062,-.198))]:
        random.seed('linnet-'+name)
        lanterns.clear()
        export('MarineLinnet'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Linnet.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
