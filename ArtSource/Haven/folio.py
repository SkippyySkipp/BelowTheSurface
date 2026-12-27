"""Hand-rolled brass and inked maple frame. Printable area 34 x 19.125 cm.
The recess faces -Y. Origin on both small domed feet."""
from soundings import *

def loop(w,h,r,y):
    a=[]
    for j,(x,z) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        for i in range(12):
            u=(j+i/11)*pi*.5
            a.append(P((w-r)*x+r*cos(u),y,.135+(h-r)*z+r*sin(u)))
    return a+[a[0]]

def stand():
    tube(loop(.189,.115,.018,0),.016,1,19,True)
    for w,d,y,c in [(.201,.009,-.005,9),(.179,.005,-.012,7),(.172,.002,-.014,10),(.191,.003,-.016,2)]:
        tube(loop(w,w-.074,max(.004,w-.17),y),d,c,12)
    # Rear oak slats are scarfed into the rail at both ends.
    for i in range(7):
        z=.048+i*.0291
        tube([P(-.178,.014,z),P(.178,.014,z)],.016,0 if i%3 else 1,12,True)
    for s in (-1,1):
        for z in (.04,.232):
            p=P(s*.183,-.018,z)
            tube([p,p-Y*.004],.0084,7,14)
            tube([p-Y*.004-X*.004,p-Y*.004+X*.004],.001,9,6)
        for i in range(10):
            q=P(s*.188,-.016,.062+.0161*i)
            orb(q,(.003,.0017,.004),7,10)
        q=P(s*.139,0)
        tube([q-Y*.027+Z*.006,q+Y*.028+Z*.006,q+Y*.029+Z*.036],.009,7,16)
        tube([q+Z*.022,q+Y*.094+Z*.006,q+Y*.016+Z*.172],.007,9,14,True)
        p=P(s*.131,.033,.164)
        tube([p-X*.023,p+X*.023],.011,7,13)
    # A tiny rope crest with a five-armed copper star in the splice.
    p=P(0,-.013,.249)
    for s in (-1,1):
        tube([p+P(s*i*.006,.002,.008*sin(i*.44)) for i in range(27)],.0025,7,8)
    for i in range(5):
        v=P(sin(i*tau/5),0,cos(i*tau/5))
        tube([p-Y*.007+v*t for t in (.001,.007,.016,.021)],[.006,.005,.003,.0009],6,13)
    orb(p-Y*.011,.006,7,15)

def build_folio():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Stand',stand,P(0,0))]:
        random.seed('folio-'+name)
        lanterns.clear()
        export('MarineFolio'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Folio.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
