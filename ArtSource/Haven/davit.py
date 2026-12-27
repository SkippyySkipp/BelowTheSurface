"""Twin grab rail on Petrel ram and swivelling recovery saddle for Gannet Cut."""
from soundings import *

def frame():
    # Z is the long axis of the piston. A ferrule at each end, double return
    # on the guest side. Shorter dark grip on the operator side.
    for z in (.061,.331):
        radius=.089 if z<.15 else .079
        for offset in (-.014,.014):
            ring(Z*(z+offset),radius,.005,7)
        for side in (-1,1):
            y=.196 if side>0 else -.115
            tube([P(0,side*.068,z),P(0,y*.79,z),P(0,y*.96,z),P(0,y,z+(.019 if z<.2 else -.019))],
                [.021,.017,.016,.015],9,16,True)
            a=z+(.009 if z<.2 else -.009)
            for s in (-1,1):
                tube([P(s*.008,y-.002,a),P(s*.024,y-.002,a)],.009,7,8)
    for y,c in [(.196,6),(-.115,11)]:
        tube([P(0,y,t) for t in (.069,.085,.112,.273,.305,.322)],[.014,.021,.016,.016,.021,.014],c,22,True)
        for t in (.089,.105,.282,.301):ring(P(0,y,t),.0195,.0027,7,20)
        tube([P(.017*cos(tau*i/14),y+.017*sin(tau*i/14),.112+i*.00056) for i in range(298)],.0023,9 if y<0 else 10,6)
    for k in (-1,1):
        path=[P(k*.057*sin(pi*t),.076+.099*t,.059+.275*t) for t in [i/17 for i in range(18)]]
        tube(path,.0045,11,8)

def saddle():
    # Splayed toes and stone bolts, bronze swivels, coiled trim lash and
    # two porcelain reflectors. Cradle measures 62 cm between the outside lips.
    for s in (-1,1):
        x=s*.246
        for k in (-1,1):
            p=P(x*1.21,k*.225)
            post(p,.079,.049,11,True,24)
            ring(p+Z*.034,.069,.01,7)
            for a in range(5):
                post(p+.048*P(cos(a*tau/5),sin(a*tau/5),.99),.01,.013,7,False,6)
            tube([p+Z*.03,P(x,k*.134,.264),P(x,k*.075,.46),P(x,0,.651)],
                [.046,.041,.035,.036],9,18,True)
            tube([P(x,k*.186,.132),P(-x,k*.077,.432)],.016,11,12)
        for dx in (-.034,.034):
            path=[P(x+dx,.16*sin(a*.115),.797-.16*cos(a*.115)) for a in range(-13,14)]
            tube(path,.022,7,16,True)
            for q in (path[0],path[-1]):
                orb(q,(.027,.027,.034),15,16)
        tube([P(x-.065,0,.578),P(x+.065,0,.578)],.043,11,16)
        tube([P(x+s*.064,0,.578),P(x+s*.083,0,.578)],.031,7,8)
    for z,r in ((.233,.032),(.548,.024)):
        tube([P(-.257,0,z),P(.257,0,z)],r,9,16,True)
    for i in range(17):
        q=-.168+i*.011
        tube([P(q,.042*sin(j*tau/22),.233+.042*cos(j*tau/22)) for j in range(23)],.0056,6 if i%6 else 10,7)
    tube([P(.014,0,.196),P(.092,.038,.147),P(.178,.035,.204),P(.245,.082,.362)],.0056,6,9)

def build_davit():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Frame',frame,P(.7,0)),('Saddle',saddle,P(0,0))]:
        random.seed('davit-'+name)
        lanterns.clear()
        export('MarineDavit'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Davit.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
