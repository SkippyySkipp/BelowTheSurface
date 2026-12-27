"""A brass and blue lacquer shore cinema, tracking dolly and fluted shell balcony."""
from math import acos
from soundings import *
from veranda import spar

def theatre():
    # The opening is 4.13 m by 1.73 m, centered on the projection axis.
    for s in (-1,1):
        q=P(s*2.213,0,-1.063)
        tube([q+Z*h for h in (0,.114,.193,.256,.361,1.674,1.719,1.83,1.914,2.159)],
             [.237,.234,.197,.181,.148,.146,.159,.178,.221,.243],2,32,True)
        for h,r in ((.207,.194),(.309,.172),(.393,.153),(1.62,.149),(1.74,.163),(1.809,.179),(1.921,.229)):
            ring(q+Z*h,r,.012,7,25)
        for i in range(16):
            a=tau*i/16
            u=P(cos(a),sin(a))
            tube([q+u*.148+Z*h for h in (.427,1.603)],.008,9,8)
        p=q-Z*.031+Z*1.114-Y*.177
        orb(p,(.068,.061,.221),15,21)
        for i in (-1,1):
            rail(p+Z*i*.137,.082,.009,7,17)
            orb(p+Z*i*.208,(.084,.078,.066),9,19)
        for j in range(4):
            path=[P(s*(2.078-.431*t),.018*j,.553+.304*sin(t*pi*.563)+.042*j) for t in [k/19 for k in range(20)]]
            tube(path,.02,9 if j%2 else 7,11)
    for h in (-1.121,1.101):
        spar([P(-2.447,0,h),P(2.447,0,h)],.239,.392,1,True)
        for i in (-1,1):
            tube([P(x,-.123,h+i*.177) for x in (-2.401,2.401)],.021,7,13)
        for n in range(27):
            p=P((n-13)*.153,-.122,h*.882)
            rail(p,.028,.008,7,12)
            orb(p-Y*.011,(.021,.023,.021),15,10)
    for i in range(9):
        p=P((i-4)*.469,-.171,.999)
        path=[p+P(.231*cos(pi*k/28),.064*sin(pi*k/28),-.135*sin(pi*k/28)) for k in range(29)]
        tube(path,.035,2,13)
        tube([q-Z*.028 for q in path],.013,7,8)
    for i in range(7):
        d=spoke((i-3)*.31)
        p=P(0,-.191,1.064)
        tube([p+d*.043,p+d*.174],[.019,.047],9,12)
        orb(p+d*.179,(.043,.028,.044),7,13)

def chaise():
    # Concave back, returned piping and bent brass arms.
    def scallop(t):
        return P(.318*cos(t),.162*sin(t),.663+.098*sin(t))
    path=[scallop(pi*j/24) for j in range(25)]
    for j in range(10):
        p=P((j-4.5)*.06,0)
        r=scallop(acos(p.x/.318))
        tube([p+Z*.176,r-Z*.243,r-Z*.081,r],[.032,.04,.041,.028],2,11,True)
    tube(path,.022,7,12)
    orb(P(0,-.062,.261),(.312,.307,.123),2,32)
    for s in (-1,1):
        foot=X*s*.248
        tube([foot+P(0,y,z) for y,z in ((-.229,.035),(.055,.03),(.099,.259),(.091,.47),(-.28,.424))],
             [.046,.051,.033,.029,.038],9,13,True)
        tube([foot+P(0,y,z) for y,z in ((-.28,.434),(-.194,.452),(.096,.487))],[.061,.053,.043],1,12)
        for j in range(5):
            orb(foot+P(0,-.27+j*.078,.471+j*.009),(.015,.018,.012),7,9)

def tracking():
    for s in (-1,1):
        for r,h,c in ((.044,.023,2),(.026,.12,7)):
            tube([P(x,s*.338,h) for x in (-1.69,1.69)],r,c,14,True)
    for i in range(9):
        p=X*(i-4)*.409
        spar([p+Y*y+Z*.043 for y in (-.481,.481)],.134,.082,1,True)
        for s in (-1,1):
            post(p+Y*s*.41+Z*.081,.025,.019,9,False,11)
            ring(p+Y*s*.41+Z*.082,.027,.006,7,13)
            post(p+Y*s*.338+Z*.073,.026,.042,9,False,11)

def carriage():
    for s in (-1,1):
        for t in (-1,1):
            p=P(s*.292,t*.338)
            disc(p,[(-.052,.077),(-.031,.088),(.041,.088),(.057,.069)],11,24,True)
            for k in (-1,1):
                rail(p+Y*k*.051,.065,.013,9,17)
                lug(p+Y*k*.069,.026)
        spar([P(x,s*.241,.103) for x in (-.457,.457)],.071,.136,9,True)
    for j in range(8):
        p=X*(j-3.5)*.122
        spar([p+P(0,y,.194) for y in (-.481,.481)],.117,.061,0 if j%2 else 1,True)
        for s in (-1,1):orb(p+P(0,s*.428,.227),(.017,.017,.011),7,11)
    tube([P(.378,-.359,.193),P(.381,-.43,.612),P(.381,.431,.612),P(.378,.359,.193)],.024,9,11)
    for j in range(8):
        tube([P(.381,-.134+j*.038,.612),P(.381,-.11+j*.038,.612)],.031,2,10)

def build_shear():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('House',theatre,P(0,0,1.38)),('Seat',chaise,P(0,-2)),('Track',tracking,P(0,3)),('Dolly',carriage,P(0,3,.208))]:
        random.seed('shear-'+name)
        lanterns.clear()
        export('MarineShear'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Shear.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
