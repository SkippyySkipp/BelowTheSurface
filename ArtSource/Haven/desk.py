"""Shared writing desk. Origin at the floor, +Y faces the reader in the aisle."""
from residences import P, X, Y, Z, LR, plank, pad, cloth, post, tube, orb, hoop, beam, sweep, lantern
from math import cos, sin, pi


def cabinet():
    # Twin banks of recessed drawers, turned feet, escutcheons and swinging pulls.
    for side in LR:
        x=side*.634
        for s in LR:
            for t in LR:
                p=P(x+s*.181,t*.278)
                tube([p+Z*z for z in (0,.032,.074,.127,.175)],
                     [.057,.075,.066,.049,.08],0,10,True)
                post(p+Z*.029,.078,.025,7,False,10)
        for z,w,d,h,c in [(.148,.544,.756,.078,1),(.19,.52,.735,.018,7),
                          (.514,.503,.695,.64,3),(.794,.552,.757,.064,0)]:
            plank(x,0,z,w,d,h,c,True)
        for sign in LR:
            plank(x+.233*sign,.004,.493,.054,.75,.581,1,True)
            plank(x+.265*sign,.004,.493,.024,.559,.451,0,True)
        for j in range(3):
            z=.293+.19*j
            plank(x,.358,z,.412,.059,.176,0,True)
            plank(x,.391,z,.359,.029,.128,1)
            for sign in LR:
                q=P(x+.067*sign,.404,z+.012)
                tube([q,q+Y*.029,q+Y*.045],[.028,.016,.02],7,9)
            tube([P(x+a,.45,z+b) for a,b in [(-.066,.014),(-.049,-.031),
                 (0,-.042),(.049,-.031),(.066,.014)]],.009,7,7)
    plank(0,-.315,.521,.789,.082,.59,0,True)
    plank(0,0,.736,.771,.725,.135,0,True)
    pad(0,.367,.735,.709,.038,.106,16)
    for x in (-.251,.251):
        tube([P(x,.381,.74),P(x,.423,.74)],[.018,.028],7,10)
    # Rebated brass rails and a sea-green writing pad with a gilt edge.
    for z,w,d,h,c in [(.818,1.876,.841,.057,3),(.851,1.892,.869,.021,7),
                      (.895,1.937,.906,.078,1),(.937,1.908,.891,.012,0)]:
        plank(0,0,z,w,d,h,c,True)
    plank(0,.058,.949,1.095,.722,.011,7)
    pad(0,.058,.956,1.066,.695,.014,19)
    for s in LR:
        for t in LR:
            q=P(.888*s,.382*t,.946)
            plank(q.x,q.y,q.z,.126,.108,.014,7)
            post(q+Z*.007,.015,.005,11,False,8)


def ledger(collection=False):
    # Tilt the open logbook toward the reader. Each leaf rises away from
    # the binding and rolls off again at the outer edge.
    base=P(0,0,.969) if collection else P(.024,.108,.97)
    def page(x,y,z=0):
        return base+P(x,y,z+.041+.03*sin(abs(x)*10.8)-y*(.48 if collection else .21))
    for side in LR:
        def leaf(w,d,lo,hi,c,material=None):
            def shape():
                sweep([[page(side*w*k/10,y,h) for y,h in
                        ((-d,lo),(d,lo),(d,hi),(-d,hi))] for k in range(11)],c,False)
            if material is None:shape()
            else:cloth(material,shape)
        leaf(.366,.234,.012,.036,2)
        leaf(.351,.219,.038,.077,10,17)
        for dy in (-.135,-.116,.111):
            tube([page(side*x,dy,.078) for x in (.05,.095,.15,.22,.269,.301)],.0022,3,5)
    # Inked fish and catch notes on the left, floor plan on the right.
    def ink(path,c=2,width=.003):
        tube([page(x,y,.079) for x,y in path],width,c,6)
    ink([(.094,.012),(.122,-.016),(.192,-.036),(.235,-.019),(.266,.015),
         (.213,.045),(.156,.045),(.094,.012),(.056,.051),(.062,-.025),(.094,.012)])
    ink([(.137,.038),(.159,.078),(.212,.046)])
    ink([(.211,-.026),(.202,.007),(.222,.039)])
    orb(page(.236,.015,.081),.007,3,7)
    if collection:
        # A second species, a measured fork length and a ribbon down the spine.
        ink([(-.25,.019),(-.207,.056),(-.156,.062),(-.102,.012),(-.066,.047),
             (-.061,-.037),(-.102,.012),(-.182,-.048),(-.237,-.012),(-.25,.019)])
        ink([(-.195,.042),(-.177,.013),(-.204,-.018)])
        orb(page(-.221,.019,.084),.006,3,7)
        # Gilt lateral lines, pectoral fins, scales and the two ruled page margins.
        for side in LR:
            def stroke(points,c=3):
                tube([page(side*x,y,.081) for x,y in points],.00145,c,5)
            stroke([(.113,.013),(.147,.003),(.177,.005)],7)
            stroke([(.145,.018),(.161,.037),(.17,.015),(.145,.018)])
            for x in (.124,.14,.156,.172):
                stroke([(x,-.004),(x+.005,-.01),(x,-.016)])
            stroke([(.328,-.19),(.328,.193)],9)
            for y in (-.19,.194):
                stroke([(.042,y),(.12,y),(.2,y),(.266,y),(.328,y)],9)
                stroke([(.29,y),(.311,y*.89),(.328,y*.8)],7)
        ink([(-.266,-.077),(-.073,-.077)],9)
        for j in range(10):
            x=-.266+j*.0212
            ink([(x,-.077),(x,-.093+j%2*.006)],9,.0016)
    else:
        ink([(-.063,.074),(-.063,-.069),(-.289,-.069),(-.289,.074),(-.063,.074)])
        for a,b in [(-.131,-.069),(-.219,.073)]:
            ink([(a,b),(a,.0)])
        ink([(-.063,-.003),(-.173,-.003)])
        ink([(-.213,-.003),(-.289,-.003)])
    for a in LR:
        ink([(a*.069,.163),(a*.185,.163),(a*.255,.163)],3,.006)
    tube([page(0,-.214,.083),page(0,.212,.083),page(0,.245,.064),
          page(0,.282,.012)],(.014,.004),9,6)
    if not collection:plank(0,-.062,1.004,.574,.064,.085,0)


def miniature():
    # Tiny lodge with an overhanging indigo roof and lights in the windows.
    x=-.677
    for z,w,d,h,c in [(.964,.459,.431,.04,3),(.99,.438,.413,.014,7),
                      (1.009,.393,.381,.029,0),(1.119,.321,.289,.194,1)]:
        plank(x,0,z,w,d,h,c)
    sweep([[P(x+dx,y,z) for dx,z in [(-.164,1.204),(0,1.353),(.164,1.204)]]
           for y in (-.143,.143)],0,False)
    plank(x,.148,1.105,.083,.019,.157,2)
    for side in LR:
        u=P(x+side*.113,.148,1.126)
        plank(u.x,u.y,u.z,.054,.016,.087,15)
        plank(u.x,u.y+.009,u.z,.008,.009,.088,0)
        plank(x+side*.138,.172,1.119,.019,.02,.194,7)
        for j in range(4):
            p=P(x+side*(.18-.051*j),0,1.217+.044*j)
            beam(p+P(-.04*side,0,.033),p+P(.04*side,0,-.033),.394,.024,14,False)
        beam(P(x,.195,1.392),P(x+side*.227,.195,1.192),.025,.026,7,False)
    hoop(P(x,.151,1.258),X*.029,Z*.029,.006,7,16)
    post(P(x-.104,-.071,1.268),.024,.113,3,False,6)
    post(P(x-.104,-.071,1.367),.032,.021,7,False,6)


def desk():
    cabinet()
    ledger()
    miniature()
    # Oil lamp, inkwell and striped feather quill. Space behind the book
    # is reserved for the player's shell award.
    post(P(.71,-.131,.942),.141,.037,0,False,14)
    post(P(.71,-.131,.976),.108,.049,7,False,14)
    lantern(P(.71,-.131,1.255),.831)
    ink=P(.598,.239,.943)
    tube([ink+Z*z for z in (0,.021,.091,.108,.137)],
         [.061,.075,.072,.039,.037],2,10)
    post(ink+Z*.129,.044,.017,7,False,12)
    start=ink+Z*.125
    tip=ink+P(.224,.013,.503)
    tube([start,tip],[.008,.003],7,6)
    for side in LR:
        for n in range(7):
            a=.248+n*.088
            p=start.lerp(tip,a)
            q=p+P(side*.058,-.003,-side*.029)*sin(pi*(a-.166)*1.2)
            sweep([[v,v+P(0,.008,0),v+P(.017,0,.026)] for v in
                   (p,q+P(.016,0,.037),q.lerp(tip,.314))],10 if side>0 else 14,False)


def lectern():
    # Turned oak pedestal, cast collars and splayed feet. The local +Y side
    # faces the reader. Use the same inclined plane as the two illustrated leaves.
    for z,w,d,h,c in [(.045,.68,.544,.09,3),(.098,.663,.527,.018,7),(.133,.594,.454,.055,1)]:
        plank(0,0,z,w,d,h,c,True)
    tube([Z*z for z in (.149,.186,.231,.266,.712,.788,.833,.89)],
         [.224,.231,.171,.133,.15,.188,.177,.244],0,12,True)
    for z,r,h,c in [(.174,.231,.031,7),(.244,.169,.027,9),(.276,.143,.021,7),
                     (.685,.154,.038,7),(.756,.184,.022,9),(.802,.191,.036,7)]:
        post(Z*z,r,h,c,False,12)
    for k in range(8):
        d=X*cos(k*pi/4)+Y*sin(k*pi/4)
        tube([d*.136+Z*.303,d*.153+Z*.671],.009,9,6)
    for side in LR:
        beam(P(side*.071,0,.592),P(side*.369,0,.914),.078,.095,1)
        tube([P(side*.141,0,.761),P(side*.281,0,.825),P(side*.347,0,.919)],.018,7,7)
    normal=(Z+Y*.48).normalized()
    def board(y,z,w,d,h,c):
        u=P(0,y,z-.48*y)
        beam(u-X*(w*.5),u+X*(w*.5),d,h,c,True,up=normal)
    board(0,.892,.941,.692,.087,0)
    board(0,.942,.962,.707,.021,7)
    board(0,.963,.935,.684,.016,3)
    board(.281,1.002,.913,.046,.062,1)
    for s in LR:
        for t in LR:
            p=P(.426*s,.254*t,.977-.48*.254*t)
            tube([p,p+normal*.014],.023,7,8)
    ledger(True)
    # A hooded reading lamp over the binding. Its foot is behind the book,
    # clear of both pages as seen from standing height.
    base=P(0,-.288,1.10)
    post(base,.048,.038,7,False,12)
    arm=[base+Z*.022, P(0,-.30,1.278), P(0,-.30,1.402), P(0,-.284,1.462),
         P(0,-.247,1.495), P(0,-.196,1.496), P(0,-.163,1.467)]
    tube(arm,.014,7,9)
    post(base+Z*.039,.026,.06,9,False,10)
    orb(arm[-1],.027,7,9)
    lens=P(0,-.153,1.404)
    tube([lens-X*.204,lens+X*.204],.029,15,12)
    def rim(x):
        return [lens+X*x+(Y*sin(a)+Z*cos(a))*r for r in (.054,.045)
                for a in [(i-6)*.263 for i in (range(13) if r>.05 else reversed(range(13)))]]
    cloth(16,lambda:sweep([rim(-.211),rim(.211)],14,False))
    for side in LR:
        p=lens+X*(side*.213)
        tube([p-X*(side*.007),p+X*(side*.011),p+X*(side*.02)],[.057,.057,.038],7,12)
        orb(p+X*(side*.023),.021,9,8)
        edge=lens+Y*(side*.049)
        tube([edge-X*.21,edge+X*.21],.007,7,7)
