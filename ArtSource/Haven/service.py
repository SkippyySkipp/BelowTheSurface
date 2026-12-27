"""Cast enamel cartouches. A lead line on a compass rose, a split grapnel
and two unfurling fronds with a floating pearl. Face the negative Y axis."""
from soundings import *

def badge(kind):
    p=P(0,0,0)
    disc(p,[(-.046,.266),(-.043,.289),(-.027,.301),(.017,.297),(.022,.271)],9,72,True)
    rail(p-Y*.044,.279,.012,7)
    disc(p,[(-.06,.248),(-.055,.26),(-.044,.269)],(2,6,8)[kind],64,True)
    rail(p-Y*.061,.248,.006,10)
    for i in range(32):
        u=spoke(i*tau/32)
        if i%4==0:lug(u*.27-Y*.054,.012,10)
        else:orb(u*.269-Y*.054,.006,7,9)
    def stroke(points,c=7,r=.015,d=.069):
        tube([P(x,-d,z) for x,z in points],r,c,12)
    if kind==0:
        for i in range(8):
            u=spoke(i*pi/4)
            v=spoke(i*pi/4+pi/2)
            t=.223 if i%2==0 else .134
            tube([u*l-Y*.077 for l in (.027,.064,t)],[.018,.029,.003],7 if i%2 else 10,9)
        rail(-Y*.084,.149,.007,7)
        disc(p,[(-.117,.026),(-.102,.049),(-.078,.052)],9,32)
        orb(-Y*.12,(.021,.01,.021),15,12)
    elif kind==1:
        rail(Z*.142-Y*.076,.047,.016,10,36)
        stroke([(0,.1),(0,-.157)],10,.019)
        stroke([(-.134,.068),(.134,.068)],7,.018,.085)
        for s in (-1,1):
            stroke([(s*.172*sin(i*pi/30),-.156+.139*(1-cos(i*pi/30))) for i in range(16)],10,.017)
            stroke([(s*.17,-.07),(s*.166,-.01),(s*.147,.028)],7,[.017,.041,.004],.08)
            orb(P(s*.122,-.089,.066),.025,9,13)
    else:
        orb(P(0,-.082,.091),(.052,.038,.052),10,23)
        for s in (-1,1):
            pts=[(s*(.028+.11*sin(t*pi/34)+.02*sin(t*pi/15)),-.183+.36*t/32) for t in range(33)]
            stroke(pts,10,.01)
            for i in (5,11,17,23):
                x,z=pts[i]
                stroke([(x,z),(x-.048*s,z+.032),(x-.073*s,z+.079)],7,[.008,.021,.002],.078)
                if i<17:stroke([(x,z),(x+.037*s,z+.018),(x+.058*s,z+.054)],10,[.008,.017,.003])
        for i in range(3):orb(P(.027*sin(i*2.2),-.076,-.104+i*.043),.016-i*.003,15,12)

def build_service():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Rose',lambda:badge(0),P(-.7,0)),('Grapnel',lambda:badge(1),P(0,0)),('Pearl',lambda:badge(2),P(.7,0))]:
        random.seed('service-'+name)
        lanterns.clear()
        export('MarineService'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Service.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
