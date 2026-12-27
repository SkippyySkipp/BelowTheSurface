"""Crossed decks. Flooded oak gallery, transverse steel mail coach, log desk.
The pilot lane lies on X=0. +Y points through the two open end frames.
"""
from soundings import *

def station(p,width,z,c):
    # Brass ribs are mortised into flared oak knees.
    arch=[p+P(-width,0,0),p+P(-width,0,z*.62)]
    arch.extend(p+P(-width*cos(i*pi/22),0,z*(.68+.32*sin(i*pi/22))) for i in range(23))
    arch.extend((p+P(width,0,z*.62),p+P(width,0,0)))
    tube(arch,.097,c,11,True)
    for dy in (-.083,.083):tube([v+Y*dy for v in arch],.033,7,8)
    for s in (-1,1):
        foot=p+X*width*s
        for h,w in ((0,.166),(.146,.129),(.317,.116),(z*.59,.123),(z*.63,.126)):
            post(foot+Z*h,w,.086,7 if h>0 else 11,True,13)
        for k in (1,3,6):
            q=p+P(s*width*cos(k*pi/22),0,z*(.68+.32*sin(k*pi/22)))
            disc(q,[(-.131,.037),(-.115,.057),(-.099,.064)],9,10)
            disc(q,[(.098,.052),(.125,.041)],7,9)
    tube([arch[10]-Z*.072,arch[10]-Z*.125],.047,7,12)
    for dy in (-.081,.081):rail(arch[13]+Y*dy,.167,.016,9,22)

def gallery():
    # The broken edge alternates at every bay. No transverse knee blocks
    # either of the 1.4 m passages between adjacent windows.
    for n in range(13):
        y=-3.24+n*.271
        end=4.131+random.uniform(-.181,.073)
        length=4.562+random.uniform(-.213,.205)
        path=[P(x,y,-.067+.012*sin(x+n)-.011*(x*.42)**2) for x in (-length,-3.55,-2.04,0,2.04,3.276,end)]
        spar(path,.263,.115,1 if n%3 else 0,True)
        for x in (-3.58,0,3.473):
            post(P(x,y,-.038),.021,.045,7,False,8)
    for i in (-1,0,1):
        q=P(i*3.08,0,0)
        station(q,1.032,2.721,1)
        for t in (-1,1):
            v=q+X*t*.899
            tube([v+Z*.317,v+Z*1.763,v+Z*1.895],.057,7,13)
        # Struck ceiling slats, no solid roof over the swim lane.
        for k in range(-3,4):
            x=k*.272
            length=random.uniform(.59,1.213)
            path=[q+P(x+.028*sin(v),-v*length,2.754-.357*x*x-.023*v*v) for v in (0,.4,.8,1,1.21)]
            spar(path,.251,.109,0 if k%3 else 1,True)
        for j in (0,1):
            y=-2.91+j*.131
            tube([q+P(-1.551,y,2.941),q+P(.121,y,2.978),q+P(1.547,y,2.921)],.051,7 if j else 11,10)
    for i in (-1,1):
        q=P(-.18+i*4.15,-1.77)
        # The broad openings remain accessible from the two ends.
        for dy in (-1.13,1.22):
            post(q+Y*dy,.133,2.984,1,True,15)
            for h in (.06,2.18,2.744):
                post(q+P(0,dy,h),.177,.124,7,False,16)
        spar([q+P(0,y,2.866+.127*cos(y)) for y in (-1.51,-1.18,0,1.18,1.47)],.163,.222,0,True)

def coach():
    for n in range(12):
        x=(n-5.5)*.261
        path=[P(x,y,-.084-.023*x*x+.008*cos(2.43*y+x)) for y in (.183,1.12,2.87,4.46,5.32+random.uniform(-.113,.12))]
        spar(path,.254,.143,11 if n in (0,11) else 1,True)
        for j in range(4):post(P(x,.463+j*1.544,-.029-.023*x*x),.028,.041,7,False,9)
    for i in range(4):
        station(Y*(.656+1.491*i),1.297,3.22,11)
    for s in (-1,1):
        for i in range(8):
            h=.256*i
            path=[P(s*(1.378+.023*sin(h*3)),y,h+.089) for y in (.523,.837,2.14,3.631,5.212)]
            if i>2 and s==-1:
                path=path[2:]
            spar(path,.094,.25,2 if i%4 else 11,True)
        for h in (.735,.811,2.214,2.405):
            tube([P(s*1.306,y,h+.04*sin(y*2.1)) for y in (.524,1.171,1.975,3.17,4.28,5.153)],.039,7,11)
        for j in range(3):
            p=P(s*1.341,1.37+1.482*j,1.49)
            if j==0 and s==-1:continue
            for r,w,c in ((.396,.053,7),(.331,.021,9)):
                tube([p+P(-s*.067,r*cos(tau*i/32),r*sin(tau*i/32)) for i in range(33)],w,c,10)
            orb(p-X*.086*s,(.028,.327,.327),11,19)
    for i in range(17):
        a=(i+.5)*pi/17
        path=[P(1.384*cos(a),y,2.221+1.112*sin(a)) for y in (.437,1.59,2.938,3.661,5.3)]
        if i<5:path=path[1:]
        if 6<i<10:path=path[2:]
        spar(path,.246,.093,0 if i%4 else 7,True)
    # Twin handrails end before the aft escape arch.
    for s in (-1,1):
        tube([P(.887*s,y,.06) for y in (.242,1.647,4.76,5.139)],.027,9,10)

def register():
    # Port-side wall bracket with scroll braces and pegged corners.
    for j in range(4):
        spar([P(-.374,(j-1.5)*.175,-.082),P(.374,(j-1.5)*.175,-.082)],.171,.125,1,True)
    for s in (-1,1):
        v=Y*s*.273
        tube([v+P(.359-.615*(1-cos(k*pi/22)),0,-.643+.526*sin(k*pi/22)) for k in range(12)],.027,7,10)
        tube([v+P(.357,0,-.772),v+P(.357,0,-.054)],.041,11,11)
    # Curved leaf blocks, a central fold, gold tooling and two bookmarks.
    for sign in (-1,1):
        spar([P(-.291,.147*sign,-.01),P(.291,.147*sign,-.01)],.286,.073,2,True)
        for leaf in range(4):
            path=[P(u,.137*sign-.007*sign*leaf,.031+.014*leaf+.016*cos(7*u)) for u in (-.266,-.201,-.127,0,.137,.216,.262)]
            spar(path,.244-leaf*.002,.012,10,True)
        # Rows of broken strokes follow the crown of each leaf, as seen
        # from the middle of the corridor. Keep the seal and gutter clear.
        for j in range(9):
            u=(j-4)*.045
            start=.041 if j!=0 else .084
            end=.214-.047*(j==8)
            while start<end:
                stop=min(start+random.uniform(.029,.087),end)
                path=[]
                for k in range(7):
                    t=k/6
                    x=u+random.uniform(-.003,.003)+.003*sin(j+t*9)
                    path.append(P(x,sign*(start+(stop-start)*t),.081+.016*cos(7*x)))
                tube(path,.00176 if j>0 else .0035,1,5)
                start=stop+random.uniform(.009,.019)
    # Lacquered pencil, turned ferrule and short graphite point.
    q=P(.291,-.213,.089)
    a=P(-.086,.987,.01)
    for x,y,r,c in ((0,.043,.013,7),(.043,.339,.012,6),(.339,.368,.009,0)):
        tube([q+a*x,q+a*y],r,c,9)
    tube([q+a*.366,q+a*.394],[.009,.001],11,9)
    for h in (.013,.019,.025,.031):
        tube([q+a*h,q+a*(h+.003)],.0145,9,11)
    tube([P(.252,0,.067),P(-.078,0,.086),P(-.292,0,.054),P(-.327,.041,-.141)],.013,6,9)
    for s in (-1,1):
        for j in (-1,1):
            post(P(s*.254,j*.263,-.01),.036,.052,7,True,8)
    q=P(-.204,-.124,.102)
    post(q,.061,.026,6,True,23)
    ring(q+Z*.026,.047,.006,9,21)
    for k in range(5):
        a=k*tau/5
        tube([q+Z*.034,q+P(.035*cos(a),.035*sin(a),.034)],.005,9,7)

def build_smew():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Gallery',gallery,P(0,0)),('Coach',coach,P(7,0)),('Register',register,P(10,0,1.3))]:
        random.seed('smew-'+name)
        lanterns.clear()
        export('MarineSmew'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Smew.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
