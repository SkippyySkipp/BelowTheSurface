"""Pair fittings, meters. The pressure line exits along local +Y. Mechanically independent latches."""
from soundings import *

def socket():
    # Ribbed breathing hose ferrule, anodized shoulder, two seals and a ball valve.
    tube([Y*t for t in (-.032,-.027,-.012,0,.006,.025,.034,.049,.059,.075,.082)],
        [.029,.045,.048,.043,.034,.03,.023,.021,.017,.014,.013],9,28,True)
    for t,r,h,c in ((-.023,.049,.009,11),(-.006,.051,.007,7),(.003,.038,.006,2),
                    (.011,.036,.011,6),(.024,.031,.006,7),(.03,.028,.007,11)):
        tube([Y*(t+i*h) for i in (0,.18,.8,1)],[r*.91,r,r,r*.92],c,26)
    for k in range(6):
        tube([Y*(.042+k*.006),Y*(.045+k*.006)],.024-k*.00135,11,16)
    for i in range(16):
        p=P(.0325*cos(i*tau/16),.01,.0325*sin(i*tau/16))
        tube([p,p+Y*.012],.004,7,7)
    post(P(0,.017,.017),.011,.024,9,True,17)
    post(P(0,.017,.04),.012,.009,7,False,17)
    orb(P(.0,.017,.049),(.009,.009,.004),15,11)

def snap():
    # Curved stainless spring gate, continuous load path, short captive webbing.
    tube([P(0,t,0) for t in (-.029,-.013,.009,.021)],[.022,.028,.026,.014],2,26,True)
    tube([Y*.004,Y*.009],.028,7,17)
    q=P(0,.034,0)
    tube([q+P(.021*cos(i*tau/24),.023*sin(i*tau/24),0) for i in range(25)],.0065,9,11)
    spine=[P(.014,.061),P(.016,.047),P(.008,.042),P(-.009,.045),P(-.019,.064),
          P(-.014,.106),P(-.006,.114),P(.009,.116),P(.021,.109),P(.022,.102),P(.019,.098)]
    tube(spine,[.006,.006,.007,.008,.007,.007,.007,.006,.007,.007,.005],7,13,True)
    tube([spine[0],spine[-1]],.0051,9,11)
    tube([spine[0]+Y*.004,spine[-1]-Y*.006],.0078,6,13)
    for i in range(4):
        q=spine[0].lerp(spine[-1],.24+i*.13)
        tube([q,q+Y*.002],.0083,11,13)
    orb(spine[0],.007,10,13)
    tube([Y*.117,Y*.124,Y*.132],[.016,.017,.012],11,13)
    tube([Y*.118,Y*.123],.0172,7,16)

def build_lifeline():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Socket',socket,P(0,0)),('Snap',snap,P(.14,0))]:
        random.seed('lifeline-'+name)
        lanterns.clear()
        export('MarineLifeline'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Lifeline.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
