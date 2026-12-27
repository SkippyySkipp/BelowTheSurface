"""Speckled thornback. A levelling body, two fin roots and two flexible tips."""
from soundings import *
def spot(p,width,length,rise):
    orb(p,(width,length,rise),11,14)
    orb(p+Z*rise*.75,(width*.69,length*.71,rise*.581),10,12)

def body():
    rows=[(-1.731,.019,.014,-.146),(-1.318,.041,.044,-.092),(-.946,.081,.069,-.017),
          (-.667,.172,.084,0),(-.301,.258,.103,.011),(.161,.298,.151,.019),(.434,.234,.126,.041),
          (.68,.129,.067,.026),(.798,.028,.024,.041)]
    sweep([[P(w*cos(a*tau/24),y,h+z*sin(a*tau/24)) for a in range(24)] for y,w,z,h in rows],8,True)
    for sign in (-1,1):
        p=P(.146*sign,.384,.145)
        orb(p,(.059,.085,.056),9,16)
        orb(p+P(.017*sign,.028,.021),(.032,.058,.048),11,19)
        orb(p+P(.026*sign,.07,.029),.012,10,10)
        for j in range(5):
            y=.211-.077*j
            tube([P(x*sign,y-.021*(x/.18)**2,-.126+.043*(x/.18)**2) for x in (.066,.103,.136,.173,.19)],.009,10,8)
    for j in range(21):
        t=j/20
        p=P(0,-1.5+t*1.644,-.079+t*.247)
        tube([p-Z*.016,p+Z*.05-Y*.062],[.018,.003],10,9)

def blade(tip):
    start=.575 if tip else 0
    width=.541 if tip else .575
    def f(i,j):
        u=i/14*width+start
        t=u/1.129
        v=j/18
        a=1-t**1.23
        y=.621*a-(1.312-.16*t)*a**.83*v-.181*t
        return P(.161+u-start if not tip else u-start,y,.042*sin(t*2*pi)+.063*sin(v*3.14)*(1-t)+.021*cos(v*4*pi)*t)
    strips=[]
    for i in range(15):
        row=[f(i,j) for j in range(19)]
        strips.append(row+[p-Z*(.014+.037*(1-i/14)) for p in reversed(row)])
    sweep(strips,8,True)
    for j in (0,18):tube([f(i,j) for i in range(15)],.009,10,8)
    for j in range(4,17,3):
        tube([f(i,j)+Z*.002 for i in range(15)],.004,2,7)
    for i in (3,7,11):
        for j in range(2,18,4):
            a=(.38 if tip else 1)*(.65+random.random()*.39)
            spot(f(i,j+(i%3)),.033*a,.05*a,.009*a)

def build_skate():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Body',body,P(0,0)),('Root',lambda:blade(False),P(0,0)),('Tip',lambda:blade(True),P(.736,0))]:
        random.seed('skate-'+name)
        lanterns.clear()
        export('MarineSkate'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Skate.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
