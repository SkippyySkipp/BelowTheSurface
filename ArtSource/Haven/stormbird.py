"""Foldable twin hydroplane, bias seam, hollow mast, adjustable incidence. Navigation probes."""
from soundings import *
from veranda import spar

def arc(t):
    return P(.046+1.137*t,.082-.16*t-.283*t*t,.073*t*t+.039*sin(pi*t))

def edge(t,a):
    camber=sin(a)
    chord=.443-.164*t-.218*t**5
    phase=(1-cos(a))*.5
    shell=.048*(1-.68*t)*sin(a)*(.36+.67*phase)
    return arc(t)+Y*chord*(phase-.407)+Z*(shell+chord*.096*sin(pi*phase)+t**8*.089)

def foil():
    # Rounded shoulders, fine cutaway tip. Lapped underside and inlaid tightening cords.
    parts=[0,.018,.196,.413,.643,.829,.931,.975,1]
    for index,(lo,hi) in enumerate(zip(parts,parts[1:])):
        spans=[]
        for j in range(9):
            t=lo+(hi-lo)*j/8
            spans.append([edge(t,k*tau/30) for k in range(30)])
        sweep(spans,6 if index in (0,5,7) else 2)
    for t in parts[1:-1]:
        tube([edge(t,k*tau/32) for k in range(33)],.0046,10,7)
    for side in (0,pi,pi*.826,pi*.779,pi*.264):
        tube([edge(k/36,side) for k in range(37)],.008 if side in (0,pi) else .0041,11 if side==0 else 7 if side==pi else 10,8)
    for i in range(3):
        p=arc(.39+i*.057)+Y*.013
        tube([p+Y*t*.012+Z*(.072-.00053*t*t) for t in range(-6,8)],.0055,7,7)
    tube([arc(0)-X*.069,arc(.22)-Z*.057,arc(.73)-Z*.014],[.037,.034,.014],11,15)
    for k in range(4):
        p=arc(.061+.032*k)-Z*.023
        tube([p-Y*.16,p+Y*.25],.014,9,9)
        orb(p+Y*.254,.017,7,12)
    tube([arc(0)+Z*.013-Y*.2,arc(0)+Z*.015+Y*.253],.027,9,16)

def frame():
    for s in (-1,1):
        p=X*s*.108
        tube([p+Y*.164,p+Y*.03-Z*.054,p-Y*.091-Z*.109,p-Y*.214-Z*.123,p-Y*.261-Z*.062],[.02,.026,.018,.017,.019],9,16,True)
        for j in range(7):disc(p-Y*(.124+j*.012)-Z*.119,[(0,.022),(.009,.023)],11 if j%4 else 7,16)
    for y in (-.21,.032,.179):
        tube([P(-.172,y),P(.172,y)],.028,11,15,True)
        for s in (-1,1):
            p=P(s*.174,y)
            orb(p,.033,7,17)
            for i in range(3):orb(p+Z*.031+Y*(i-1)*.013,.004,11,8)
    for j,(r,h,c) in enumerate(((.096,.051,11),(.087,.084,9),(.076,.103,7),(.072,.11,3))):
        post(P(0,0,0),r,h,c,True,52)
    for j in range(32):
        u=P(cos(j*tau/32),sin(j*tau/32),0)
        tube([Z*.115+u*(.046 if j%4==0 else .057),Z*.115+u*.071],.0018,10,6)
    ring(Z*.115,.074,.0036,7)
    orb(Z*.122,.009,7)
    for k in range(4):
        a=k*tau/4
        u=P(cos(a),sin(a),0)
        v=Z.cross(u)
        tube([Z*.114+u*.039-v*.008,Z*.115+u*.026,Z*.114+u*.039+v*.008],.003,7 if k!=1 else 6,8)

def compass():
    for s in (-1,1):
        tube([Y*s*.003,Y*s*.019,Y*s*.059],[.008,.009,.001],6 if s==1 else 10,11,True)
    orb(P(0,0,.006),.008,7,14)
    ring(Z*.001,.012,.002,9,21)

def drift():
    for j,(z,r,h,c) in enumerate(((0,.099,.53,6),(.23,.107,.098,11),(.28,.095,.047,9),(.33,.073,.087,15),(-.23,.093,.11,11),(-.298,.071,.121,9))):
        post(Z*z,r,h,c,True,32)
    for j in range(4):
        a=tau*j/4
        d=P(cos(a),sin(a),0)
        tube([d*.081+Z*.291,d*.113+Z*.21,d*.11-Z*.224,d*.065-Z*.316],.008,7,9)
        spar([d*.078-Z*.114,d*.238-Z*.201,d*.273-Z*.336],.016,.124,2,True)
    for j in range(4):
        ring(Z*(.125-j*.085),.103,.012,10,32)
    orb(Z*.371,(.073,.073,.039),15,18)
    tube([Z*.353,Z*.559,Z*.675],[.013,.008,.007],11,12)
    orb(Z*.681,.016,7,12)

def build_stormbird():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Wing',foil,P(.076,0)),('Spine',frame,P(0,0)),('Card',compass,Z*.128),('Float',drift,P(-.69,0))]:
        random.seed('stormbird-'+name)
        lanterns.clear()
        export('MarineStormbird'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Stormbird.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
