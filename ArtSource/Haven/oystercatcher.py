"""Oystercatcher harbour packet. Distinctive double-ended clinker hull,
forward apron, boiler, rail and divided windows. Twin independent paddle
wheels mounted on the forward edge of the side housings."""
from soundings import *
from veranda import spar,lantern,binding

def packet():
    shape=[(-2.64,.091,.182),(-2.517,.338,.164),(-2.228,.69,.104),(-1.647,.949,.054),
           (-.953,1.046,.013),(0,1.052,0),(.946,1.024,.031),(1.526,.957,.073),
           (2.021,.727,.184),(2.396,.433,.231),(2.621,.156,.306),(2.73,.039,.342)]
    def plank(s,t,r):
        return [P(s*w*r,y,t+u) for y,w,u in shape]
    contour=[(-1,.511),(-.99,.118),(-.81,-.337),(-.528,-.464),(0,-.546),(.531,-.464),(.81,-.331),(.99,.118),(1,.511),
        (.893,.513),(.827,.154),(-.827,.154),(-.893,.513)]
    sweep([[P(x*w,y,z+u) for x,z in contour] for y,w,u in shape],2,True)
    for s in (-1,1):
        for z,r,c in ((.541,1,1),(.317,1,10),(.159,.996,9),(-.134,.927,3)):
            tube(plank(s,z,r),.051 if c==1 else .031,c,12,True)
        for i in (2,3,7,8,9):
            p=plank(s,.51,1)[i]
            post(p,.031,.34,7,True,13)
            ring(p+Z*.266,.042,.009,9,13)
        for path in (plank(s,.84,1)[2:4],plank(s,.84,1)[7:10]):tube(path,.023,9,12)
        for j in (-1,1):
            p=P(.899*s,1.437*j,.325)
            hoop(p,Y*.167,Z*.164,.033,7,27)
        for u in (0,.031,.064):
            path=[P(s*1.219,.121+.803*cos(k*pi/24),.186+u+.767*sin(k*pi/24)) for k in range(25)]
            tube(path,.045,6 if u else 7,12,True)
        # Curving wheel hood stays open below the waterline.
        rails=[]
        for k in range(23):
            p=P(0,.124+.818*cos(k*pi/22),.194+.841*sin(k*pi/22))
            rails.append([p+X*s*x+Z*z for x,z in ((.947,0),(1.597,0),(1.595,.041),(.947,.041))])
        sweep(rails,8,True)
        tube([r[2] for r in rails],.028,7,11)
        # Glazed divided pilot house and upper vents.
        for j in range(6):
            p=P(s*.703,-1.353+j*.485,.691)
            post(p,.039,.916,0,True,14)
            if j<5:
                for z,r,c in ((.758,.089,8),(.904,.125,9),(1.092,.269,2),(1.336,.173,15),(1.546,.253,1)):
                    spar([P(p.x,y,z) for y in (p.y,p.y+.486)],.064,r,c,True)
                tube([P(p.x,p.y+.263,.86),P(p.x,p.y+.263,1.479)],.021,7,11)
        for y in (-1.382,1.107):
            for z,h,c in ((.505,.704,8),(.928,.149,9),(1.191,.396,2),(1.518,.255,10)):
                spar([P(s*.71,y,z),P(0,y,z)],.066,h,c,True)
            tube([P(s*.34,y,.864),P(s*.34,y,1.548)],.024,7,10)
            for j in (1,2):
                p=P(s*j*.265,y+(.054 if y>0 else -.054),1.211)
                for d,c in ((.013,9),(.044,7),(.051,15)):
                    disc(p,[(d*.881,.125 if d<.05 else .089),(d,.116 if d<.05 else .089)],c,24,d<.05)
            tube([P(x*s,y,.876) for x in (0,.75)],.032,1,12)
        # Fore cabin roof edging and hand ladder.
        tube([P(s*.829,y,1.632) for y in (-1.543,1.241)],.052,9,14)
        for x in (-.247,.247):
            tube([P(x,-1.479,z) for z in (.225,1.738)],.027,7,11)
        if s<0:
            for j in range(8):tube([P(joint,-1.479,.285+j*.199) for joint in (-.279,.279)],.021,1,12)
        lantern(P(.535*s,1.526,.918),.636)
        spar([P(s*.683,1.158,.561),P(s*.504,1.567,.915)],.069,.082,1)
    for y in (-1.381,1.107):
        for z in (.724,1.427,1.556):
            spar([P(x,y+(.039 if y>0 else -.039),z) for x in (-.72,.72)],.044,.045,1)
    for j in range(13):
        x=(j-6)*.128
        spar([P(x,y,1.71-.115*x*x) for y in (-1.523,1.213)],.135,.097,0 if j%2 else 1)
    for y in (-1.521,1.241):
        tube([P(.132*k,y,1.72-.117*(.132*k)**2) for k in range(-6,7)],.046,9,13)
    q=-Y*.334
    tube([q+Z*z for z in (1.636,1.768,1.874,2.257,2.694,2.866)],
         [.306,.342,.271,.213,.224,.284],11,32,True)
    for z,r,c in ((1.802,.294,9),(2.371,.244,6),(2.625,.247,10),(2.814,.284,9)):
        post(q+Z*z,r,.093,c,True,32)
    for j in range(6):
        post(P(0,-.742,.476+j*.182),.057,.181,9,True,12)
    for y in (2.02,-2.17):
        p=P(0,y,.41)
        post(p,.077,.414,9,True,16)
        post(p+Z*.402,.105,.047,7,True,18)
        binding(p+Z*.204,.101,4,.017)
    q=P(0,.813,1.71)
    post(q,.033,1.283,7,True,15)
    lantern(q+Z*1.357,.777)
    for y in (-1.598,1.458):
        p=Y*y+Z*.398
        spar([p+X*s*.774 for s in (-1,1)],.297,.169,1)

def paddles():
    for x in (-.182,.182):
        for r,c in ((.633,7),(.431,9),(.155,11)):
            hoop(X*x,Y*r,Z*r,.026,c,45)
    for i in range(10):
        d=P(0,cos(i*tau/10),sin(i*tau/10))
        v=d.cross(X)
        for x in (-.182,.182):
            tube([X*x+d*r for r in (.077,.413,.674)],[.039,.022,.037],9,13,True)
            orb(X*x+d*.647,.037,7,11)
        sweep([[X*x+d*r+v*t for r,t in ((.537,-.034),(.706,-.034),(.706,.034),(.537,.034))] for x in (-.236,.236)],6,True)
    tube([X*x for x in (-.397,-.326,-.18,.18,.28,.376)],[.079,.116,.139,.139,.121,.065],11,23,True)

def build_oystercatcher():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Packet',packet,P(0,0)),('Wheel',paddles,P(1.287,.124,.194))]:
        random.seed('oystercatcher-'+name)
        lanterns.clear()
        export('MarineOystercatcher'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Oystercatcher.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
