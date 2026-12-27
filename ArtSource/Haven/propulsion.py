"""Breakwater equipment. Body axes in meters, Y is forward, Z is up."""
from tidevault import *

def pod():
    # Deep intake lip and offset back grille leave the swept volume clear.
    turning(P(0,0),[(-.095,.126),(-.105,.132),(-.105,.144),(-.097,.151),
        (-.076,.153),(-.032,.151),(.026,.155),(.036,.148),(.037,.137),(.032,.13)],11,64,True)
    for y,r,w,c in [(-.098,.145,.006,7),(-.068,.151,.003,9),(-.058,.151,.002,7),
                    (.007,.154,.006,7),(.032,.143,.004,9)]:
        rail(P(0,y),r,w,c)
    for r in (.073,.099,.124):
        rail(-Y*.096,r,.0028,9,48)
    for k in range(16):
        a=tau*k/16
        v=spoke(a)
        tube([spoke(a+.42)*.04-Y*.096,spoke(a+.19)*.082-Y*.096,v*.135-Y*.096],
             [.004,.0027,.0038],11,8)
        lug(v*.14-Y*.101,.0048,9)
        if k%2:continue
        tube([spoke(a)*.066+Y*.024,spoke(a+.24)*.11+Y*.025,
              spoke(a+.27)*.144+Y*.024],[.012,.009,.011],7,12)
    # Machined bearing cap and fluted stator.
    disc(P(0,0),[(-.121,.014),(-.119,.028),(-.113,.04),(-.092,.044),(.024,.043),
        (.048,.077),(.09,.086),(.247,.082),(.284,.075),(.309,.058),
        (.324,.024),(.328,.005)],11,48,True)
    for y,r,w,c in [(-.116,.034,.003,7),(-.121,.019,.002,9),(.074,.087,.009,9),
                    (.099,.086,.004,7),(.221,.084,.007,7),(.257,.081,.004,9),
                    (.292,.071,.004,7)]:
        rail(Y*y,r,w,c,48)
    lug(-Y*.119,.012,7)
    for i in range(12):
        v=spoke(tau*i/12)
        tube([v*r+Y*y for r,y in [(.085,.102),(.091,.123),(.089,.205),(.083,.221)]],
              [.007,.011,.01,.005],7 if i in (1,5,7,11) else 2,10)
    # Knurled grips and spring-loaded paddles. Centre of each palm is at the origin in Y and Z.
    for side in (-1,1):
        x=X*side
        path=[x*.118+Z*.093,x*.18+Z*.111,x*.208+Z*.107,x*.223+Z*.084,
              x*.223-Z*.081,x*.208-Z*.104,x*.176-Z*.104,x*.118-Z*.086]
        tube(path,[.022,.019,.017,.014,.014,.018,.02,.022],7,16,True)
        post(x*.223-Z*.079,.022,.158,11,False,18)
        for j in range(12):
            post(x*.223+Z*(.0117*j-.067),.023,.004,9 if j in (0,11) else 2,False,14)
        tube([x*.205+Z*.083,x*.218+Y*.038+Z*.052,x*.224+Y*.036-Z*.035],[.011,.009,.008],9,12)
        lug(x*.209+Z*.099-Y*.018,.009,11)
        # Double-banded forward lamps.
        p=x*.161+Z*.102
        disc(p,[(-.038,.017),(-.034,.026),(.062,.028),(.069,.026)],11,24,True)
        for d in (-.016,.054,.069):rail(p+Y*d,.027,.003,7,24)
        orb(p+Y*.071,(.022,.009,.022),15,18)
        tube([p+Y*.02,p+Y*.107-X*side*.022,p+Y*.146-x*.079-Z*.079],.005,9,10)
    # Inclinometer pod above the shroud. The battery hand is a separate mesh.
    p=P(0,-.04,.159)
    disc(p,[(-.043,.039),(-.039,.046),(.018,.046),(.041,.032)],11,36,True)
    rail(p-Y*.043,.042,.005,7,40)
    for i in range(13):
        v=spoke((i-6)*.214)
        tube([p-Y*.044+v*.035,p-Y*.044+v*(.024 if i%3==0 else .03)],.0016,9 if i<3 else 10,7)
    for i in (-1,1):
        orb(p+X*.056*i-Z*.016-Y*.036,.007,15,12)

def propeller():
    disc(P(0,0),[(-.021,.042),(-.017,.048),(.016,.048),(.022,.042)],9,36,True)
    for k in range(7):
        # Skew, pitch and camber taper towards the cutwater at the tip.
        rings=[]
        for t in [0,.16,.32,.52,.72,.88,.96,1]:
            mid=tau*k/7+.59*t*t
            r=.041+.08*t
            w=.16+.16*sin(t*pi)-.09*t*t
            rings.append([spoke(mid+w*cos(a))*r+Y*((.014-.008*t)*cos(a)+.004*sin(a)+.003*sin(a)**2)
                          for a in (tau*i/12 for i in range(12))])
        sweep(rings,7,False,True)

def jacket(opened):
    # Two tailored bladders. A flat accordion fold fits under the webbing when spent.
    for side in (-1,1):
        def q(x,y,z):return P(side*x,y,z)
        path=[q(.02,-.143,.097),q(.081,-.137,.104),q(.143,-.087,.127),q(.161,-.024,.141),
              q(.161,.073,.134),q(.151,.132,.097),q(.143,.174,.044),q(.129,.193,-.054),
              q(.115,.196,-.139),q(.108,.194,-.186),q(.1,.184,-.203)]
        if opened:
            radii=[.049,.058,.073,.081,.082,.091,.096,.096,.087,.065,.032]
        else:
            radii=[.026,.035,.04,.041,.044,.042,.044,.042,.042,.038,.023]
        tube(path,radii,6,22,True,.015)
        for sign in (-1,1):
            seam=[v+X*(r*sign*.98) for v,r in zip(path,radii)]
            tube(seam,.0034,10,8)
        for i in (3,7,8):
            v=(path[i+1]-path[i-1]).normalized()
            p=path[i]
            tube([p-v*.012,p+v*.012],radii[i]+.002,11,20)
            tube([p-v*.005,p+v*.005],radii[i]+.003,10,20)
        # Coupler, pull cord, rolled rim and curved waist strap.
        spar([q(.11,.162,-.17),q(.188,.115,-.167),q(.207,0,-.166),q(.18,-.102,-.152),
              q(.12,-.142,-.119),q(.084,-.143,.092)],.033,.013,11,False)
        p=path[8]+Y*radii[8]
        disc(p,[(-.014,.018),(.006,.024),(.015,.019)],7,18)
        if side>0:
            tube([p+Y*.016,p+P(.017,.014,-.036),p+P(.02,0,-.108)],.003,10,8)
            ringpoint=p+P(.02,0,-.12)
            rail(ringpoint,.019,.004,7,24)
            tube([ringpoint-X*.023-Z*.019,ringpoint+X*.023-Z*.019],.008,6,12)
        else:
            post(p-Z*.04,.013,.092,9,False,14)
            post(p+Z*.046,.014,.015,7,False,14)
    for z in (-.04,-.141):
        spar([P(-.112,.191,z),P(0,.208,z),P(.112,.191,z)],.008,.022,11)
        rail(P(0,.213,z),.013,.0034,7,24)
