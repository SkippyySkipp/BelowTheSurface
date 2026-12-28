"""Outfit the five large vessels. Shared keel, machinery, UV atlas and export in flotilla.py."""
from math import sin,cos,pi,tau,sqrt
from mathutils import Vector as V

def outfit(f):
    W,B,S,D=f.W,f.B,f.S,f.D
    X,Y,Z=f.X,f.Y,f.Z
    gold,iron,steel,copper,paint,night,cream,ivory,glow,glass,red=f.gold,f.iron,f.steel,f.copper,f.paint,f.night,f.cream,f.ivory,f.glow,f.glass,f.red
    beam,box,collar,lathe,tube,sweep,rod=f.beam,f.box,f.collar,f.lathe,f.tube,f.sweep,f.rod
    group,series,lit,pin,ring,run,taper,curve,quad,rope=f.group,f.series,f.lit,f.pin,f.ring,f.run,f.taper,f.curve,f.quad,f.rope
    sides,near,detail,style=f.sides,f.near,f.detail,f.style
    river,junk,foil,scarlet,violet=[style==k for k in ('river','junk','foil','scarlet','violet')]
    front=2.98
    rear=S-f.ship['aftDeck']
    y=(front+rear)/2
    w=W-f.ship['sideDeck']
    d=(rear-front)/2
    def radial(o,u,v,r,a):
        return o+(u*cos(a)+v*sin(a))*r
    def ellipse(o,u,v,r,t,m,c=0,n=32):
        path=[radial(o,u,v,r,tau*j) for j in series(n if detail else n//2)]
        if c:lit(tube,path,t,m,7 if near else 4,u.cross(v))
        else:tube(path,t,m,7 if near else 4,u.cross(v))
    def facing(o,axis,r,color=paint):
        for dep,rad,m,depth in [(.016,1,iron,.107),(.065,.89,gold,.069),(.094,.733,night,.045)]:
            collar(o+axis*dep,axis,r*rad,m,depth,16)
        lit(collar,o+axis*.121,axis,r*.624,color,.026,20)
        if detail:
            u,v=f.b.coords(axis,Z)
            for j in range(6):pin(radial(o+axis*.104,u,v,r*.824,tau*j/6),axis,.013,cream)
    def casing(center,profile,mat):
        # Each course can have its own rake, corner cut and longitudinal setback.
        sweep([[(a,center+b+offset,h) for a,b in f.b.border(2*x,2*length,cut)]
               for h,x,length,cut,offset in profile],mat)
    def inset(p,a,b,h,mat,cut):
        sweep([[(p.x+u,p.y+v,p.z+z) for u,v in f.b.border(a,b,cut)] for z in (-.041,h)],mat)
    def medallion(o,r,points,material):
        # Flush star cut into the lid, not a walk-blocking prop.
        for j in range(points):
            a=tau*j/points
            u=X*cos(a)+Y*sin(a)
            v=Z.cross(u)
            taper([o+u*r*t for t in (.16,.32,.49,.91)],r*(.179 if j%2 else .246),.009,material,Z)
        collar(o,Z,r*.202,gold,.017,16)
        collar(o+Z*.008,Z,r*.139,paint,.018,16)
    def lid(center,r):
        p=V((0,center,D))
        inset(p,2*r,1.82*r,.006,'dark' if f.timber else steel,r*.27)
        inset(p,2*r-.088,1.82*r-.088,.009,gold,r*.236)
        inset(p,2*r-.144,1.82*r-.144,.013,'cedar' if f.timber else night,r*.22)
        if f.astral or junk or river:
            o=p+Z*.016
            ellipse(o,X,Y,.743*r,.014,gold)
            ellipse(o,X,Y,.676*r,.009,paint)
            medallion(o+Z*.001,.714*r,10 if junk else 12,gold)
        else:
            for s in sides:
                q=p+X*s*(.5*r-.03)
                inset(q,r-.156,1.82*r-.248,.016,paint,.122)
                inset(q,r-.24,1.82*r-.343,.02,steel,.099)
                for k in range(-4,5):
                    box(q+Z*.022+Y*.118*k,.458*r,.038,.009,night,.002)
                for k in sides:
                    box(q+Z*.023+Y*k*(.91*r-.272),r-.414,.038,.007,gold,.002)
        for i in sides:
            for j in sides:
                q=p+X*i*(r-.134)+Y*j*(r*.537)+Z*.021
                box(q,.238,.098,.018,copper,.005)
                rod(q-Y*.074,q+Y*.074,.022,gold,7)
    def deck():
        group('11 | Flush covers, transom, handrails and mooring gear')
        lid(-B*.47,min(1.612,W*.362))
        lid((S+rear)*.5,min(1.56,(S-rear)*.293))
        # Four rows of metal inlay taper toward the bow with the planks.
        for s in sides:
            for j in (0,1):
                line=[f.sidepoint(s,q,D+.001,-.306-j*.049) for q in [-B+1.51+t*(B+S-1.85) for t in series(40)]]
                run(line,.028 if not j else .012,.009,gold if not j else paint,ch=.002)
            for a in (-B*.64,-B*.387,2.84,S-1.64):
                p=f.topside(s,a)
                v=(f.topside(s,a+.021)-f.topside(s,a-.021)).normalized()
                beam(p-v*.366,p+v*.366,.24,.085,night,.019)
                for k in sides:
                    q=p+v*k*.196
                    lathe(q,[(.024,.114),(.09,.083),(.18,.067),(.202,.112),(.235,.102)],copper,9)
                    collar(q+Z*.132,Z,.079,gold,.036,8)
            # Corner fairleads and alternating inset deck lamps.
            for j in range(8):
                q=-B+.963+(S+B-1.83)*j/7
                if abs(q)<2.22:continue
                p=f.topside(s,q)
                box(p,.177,.23,.136,iron,.032)
                lit(box,p-X*s*.089,.025,.163,.065,glow,.009)
            for h in (.087,.473):
                p=V((s*(f.width(S)-.23),S+.048,h))
                beam(p-Y*.052,p+Y*.072,.324,.098,gold,.014)
        breadth=f.width(S)
        z=f.sheer(S)
        for j in range(13):
            p=V(((breadth-.073)*(j/6-1),S,z))
            rod(p,p+Z*.284,.037,steel if not f.timber else 'oak',8)
            collar(p+Z*.26,Z,.064,gold,.079,8)
        for h,t,m in ((.14,.021,copper),(.281,.049,'dark' if f.timber else iron),(.329,.013,gold)):
            rod((-breadth,S,z+h),(breadth,S,z+h),t,m,8)
        for h,mat in [(-.095,paint),(.18,iron),(.47,gold)]:
            box((0,S+.052,h),2*breadth,.096,.068,mat,.016)
        for s in sides:
            q=V((s*breadth*.644,S+.1,.235))
            box(q,1.01,.132,.276,night,.044)
            for j in range(-1,2):lit(box,q+X*j*.241+Y*.068,.193,.037,.092,glow,.014)
        for k in sides:
            lit(taper,[V(((t-.5)*1.21,S+.124,.274+k*.073+.052*sin(t*tau))) for t in series(16)],.056,.031,paint,Y)
    def door(p,n):
        # A watertight hatch with raised gasket, wheel and dogs.
        u=n.cross(Z)
        for a,dep,dx,m in ((1.042,.134,.027,iron),(.967,.076,.106,gold),(.887,.071,.148,night)):
            beam(p+n*dx-u*a/2,p+n*dx+u*a/2,dep,1.56-(1.042-a),m,.037)
        facing(p+n*.16+Z*.228,n,.247)
        ellipse(p+n*.253-Z*.242,u,Z,.163,.028,gold,n=18)
        for j in range(3):
            v=radial(p+n*.253-Z*.242,u,Z,.163,tau*j/3)
            rod(p+n*.19-Z*.242,v,.018,copper,7)
        for s in sides:
            for k in sides:
                q=p+n*.188+u*s*.423+Z*k*.48
                rod(q-Z*.072,q+Z*.072,.042,copper,8)
    def salon():
        group('12 | Carved salon, doors and lantern gallery')
        box((0,y,1.118),2*w,d*2,2.121,'dark',.09)
        for j in range(10):
            h=D+.106+.211*j
            box((0,y,h),2*w+.032,2*d+.019,.205,['oak','dark','cedar'][j%3],.03)
        for s in sides:
            for k in sides:
                p=V((s*w,y+k*d,D))
                lathe(p,[(0,.117),(.212,.117),(.276,.084),(1.749,.077),(1.991,.144),(2.1,.135)],'dark',9)
                for z in (.196,.36,1.79,1.95):collar(p+Z*z,Z,.119,gold,.04,9)
                f.arch((s*w*.647,y+k*d,.787),X,Y*k,.616,.92)
            for j in range(4):
                f.arch((s*w,y+d*((j+.5)/2-1),.78),Y,X*s,min(.631,d*.36),.97)
            door(V((0,y+d*s,.914)),s*Y)
            for h,m in ((.441,copper),(.583,gold),(1.918,gold)):
                beam((w*s,y-d,h),(w*s,y+d,h),.136,.072,m)
        f.tiles(0,y,2.172,w+.255,d+.278,.277)
        for s in sides:
            q=V((s*(w+.175),front-.256,1.616))
            f.lantern(q,.537)
            rod(q+Z*.266,q+Z*.602,.034,gold,8)
    def paddle_steamer():
        salon()
        group('13 | Paddle boxes • scalloped casings and radial blades')
        for s in sides:
            axis=X*s
            hub=V((s*(W+.445),4.94,.28))
            collar(hub-axis*.593,axis,.244,steel,1.355,16)
            for i in range(14):
                a=tau*i/14
                u=Y*cos(a)+Z*sin(a)
                v=Z*cos(a)-Y*sin(a)
                tip=hub+u*1.291
                beam(hub+u*.113,tip,.111,.133,'honey',.012,axis)
                beam(tip-axis*.39,tip+axis*.39,.131,.332,paint,.018,u)
                if detail:
                    rod(hub+u*.285+axis*.28,tip+axis*.29,.032,gold,7)
                    pin(tip+axis*.398,axis,.041)
            for k in sides:
                p=hub+axis*k*.315
                for r,m in ((.423,copper),(1.124,'dark'),(1.266,gold)):
                    ellipse(p,Y,Z,r,.054,m)
            for offset,r,mat in ((.311,.469,night),(.403,.353,gold),(.494,.26,paint)):
                collar(hub+axis*offset,axis,r,mat,.152,18)
            facing(hub+axis*.546,axis,.181)
            arc=[radial(hub,Y,Z,1.584,.081+(pi-.162)*t) for t in series(32 if detail else 15)]
            run(arc,.171,1.109,paint,axis,.038)
            for i in sides:
                tube([v+axis*.536+Z*i*.056 for v in arc],.045,gold,8)
            for i in range(9):
                a=.098+(pi-.196)*i/8
                v=radial(hub+axis*.561,Y,Z,1.576,a)
                collar(v,axis,.074,copper,.074,8)
                lit(collar,v+axis*.046,axis,.039,glow,.032,8)
            for j in sides:
                v=hub+Y*j*1.54+Z*.159
                beam(v+axis*.386,v-axis*.686,.19,.22,'dark',.022)
        group('14 | Gilt stacks, upper pilothouse and steam whistles')
        q=V((0,y-.621,2.886))
        box(q,2.497,1.893,1.077,'dark',.065)
        for s in sides:
            for j in (-1,0,1): f.arch(q+Y*.947*s+X*j*.712-Z*.304,X,Y*s,.516,.685)
            for j in sides:f.arch(q+X*s*1.236+Y*j*.423-Z*.302,Y,X*s,.566,.714)
            v=V((s*1.194,y+.897,2.299))
            lathe(v,[(0,.413),(.265,.439),(.545,.299),(2.45,.266),(2.764,.376),(2.834,.389)],night,16)
            for z,r,m,t in ((.194,.466,gold,.092),(.532,.338,copper,.074),(.976,.311,paint,.768),(1.384,.311,gold,.072),(2.222,.312,gold,.07),(2.43,.344,paint,.238),(2.8,.429,gold,.148)):
                collar(v+Z*z,Z,r,m,t,16)
            for j in range(12):
                a=tau*j/12
                start=radial(v,X,Y,.407,a)
                end=radial(v,X,Y,.518,a)
                beam(start+Z*2.826,end+Z*(3.047+.123*(j%2)),.106,.041,copper,.009,Z)
            tube([v+Z*.29+X*s*.35,v+Z*.584+X*s*.472,v+Z*1.809+X*s*.472,v+Z*1.956+X*s*.269],.046,gold,9)
            for z in (1,1.7):collar(v+Z*z+X*s*.472,Z,.078,copper,.076)
        f.tiles(0,q.y,3.422,1.453,1.192,.235)
        rod((0,q.y,3.58),(0,q.y,5.024),.052,'oak',10)
        f.pennant((0,q.y,5.021),1.193)
        # Long curved prow cheeks and a scrolled, hanging-lantern stem.
        for s in sides:
            q=f.sidepoint(s,-B+.67,.553,.064)
            path=curve([q+X*s*.31+Z*.41,q+Z*.244,f.sidepoint(s,-B+1.83,.431,.067),f.sidepoint(s,-B+3.411,.384,.069)])
            taper(path,.175,.101,gold,X*s)
            a=f.topside(s,-B+1.566)+Z*.271
            rod(a,a+Z*.928,.043,copper)
            f.lantern(a+Z*1.031,.511)
            rope(a+Z*.742,f.topside(s,-B+4.161)+Z*.277,.25)
            # Tall quarter posts aft support the lantern canopy.
            p=V((s*(W-.791),S-.655,D))
            lathe(p,[(0,.311),(.121,.295),(.34,.162),(2.018,.091),(2.214,.169)],'oak',10)
            for z in (.129,.36,1.882,2.14):collar(p+Z*z,Z,.176,gold,.08)
            f.lantern(p+Z*2.469,.733)
            f.festoon(p+Z*2.124,V((s*w,rear,2.154)),.337)
        f.festoon(V((W-.791,S-.655,2.184)),V((.791-W,S-.655,2.184)),.231)

        # Fan-shaped cutwater with a raised lamp on the stem.
        stem=V((0,-B,.947))
        for s in sides:
            arch=curve([stem,stem+Y*.084+Z*.594,stem+X*s*.125-Y*.289+Z*1.113,stem+Y*.376+Z*1.447])
            taper(arch,.184,.107,gold,X)
            for j in range(4):
                tip=f.sidepoint(s,-B+.72+j*.265,1.221+.119*j,.033)
                path=quad(stem+X*.096*s,tip+Z*(.286+j*.095),tip)
                taper(path,.185,.074,paint if j%2 else gold,X)
        f.lantern(stem+Y*.352+Z*1.008,.684)
        rod(stem+Y*.353+Z*1.417,stem+Y*.353+Z*1.291,.034,copper)

    def junk_rig():
        salon()
        group('13 | Vermilion palace • rising eaves and porcelain lanterns')
        # The upper tier has swept ridges with darker undersides and curled end shoes.
        def roof(center,w1,d1):
            def eave(u,v):
                return center+X*u*w1*(.915+.085*v*v)+Y*v*d1+Z*(.54*(1-u*u)+.47*(u*v)**4+.041*sin(v*tau*6))
            for j in range(12):
                a=j/6-1
                sweep([[eave(u,v)+Z*z for v,z in [(a,-.14),(a+.167,-.14),(a+.167,0),(a,0)]] for u in [2*t-1 for t in series(12 if detail else 5)]],night)
            for s in sides:
                path=[eave(t*2-1,s) for t in series(24 if detail else 10)]
                run(path,.112,.154,paint,Y)
                tube([p+Z*.076 for p in path],.032,gold,7)
                run([eave(s,t*2-1) for t in series(12)],.156,.092,gold)
                for k in sides:
                    p=eave(k,s)
                    taper(quad(p-X*k*.273-Z*.197,p+X*k*.227,p+X*k*.321+Y*s*.143+Z*.401),.137,.097,gold,Y)
                    paper(p-Z*.418,.82)
        def paper(o,size):
            # Keep the lacquer tassels, hanger and their old attachment points.
            f.b.deck_lamp(o,size,3)
            rod(o+Z*.26*size,o+Z*.551*size,.019,copper,6)
            for i in range(3):rod(o+X*.037*(i-1)-Z*.251*size,o+X*.052*(i-1)-Z*.518*size,.022,red,5)
        for s in sides:
            for k in sides:
                # A bracket outboard of each carved pillar keeps the glass
                # clear of both the window frame and the saloon pair.
                q=V((s*(w+.312),y+k*(d-.367),1.746))
                paper(q,.943)
                state=f.random.getstate()
                rod(q-X*s*.337+Z*.392,q+X*s*.041+Z*.392,.032,gold,8)
                f.random.setstate(state)
        box((0,y,2.741),w*1.477,d*1.442,1.135,paint,.078)
        for s in sides:
            for j in range(4):
                p=V((s*w*.741,y+(.5+j-2)*d*.343,2.816))
                lit(box,p,.046,.398,.556,glow)
                for k in sides:
                    box(p+Y*.203*k,.106,.048,.702,'dark')
                    box(p+Z*.13*k,.081,.422,.029,'dark')
            for j in (-1,0,1):f.arch((j*.78,y+d*.72*s,2.525),X,s*Y,.52,.625)
        roof(V((0,y,3.264)),w*.924,d*.947)
        group('14 | Stitched fan sails with bamboo battens and sun crests')
        def fan(base,k,h,angle):
            ax=Y*cos(angle)+X*sin(angle)
            n=ax.cross(Z)
            mast=base+Z*h
            root=mast+Z*.16
            top=mast+Z*(5.25*k)
            rod(base,top,.095*k,'dark',10)
            for t in (.01,.163,.288,.513,.829,.926,.986):
                collar(base.lerp(top,t),Z,.137*k,gold,.069*k,10)
            f.pennant(top,.762*k)
            def surface(u,v):
                # A fan pivot near the leading edge. Each batten lifts more toward the clew.
                l=-1.08-.29*sin(pi*v)+.311*v
                r=2.516+.65*sin(pi*v)-1.61*v**3
                a=l+(r-l)*u
                b=3.84*v+1.112*v*u+.39*(u-.53)**2-.211*sin(pi*u)
                billow=.424*sin(pi*u)*(.76+.24*sin(pi*v))+.069*sin(pi*v*8)**2
                return root+k*(ax*a+Z*b+n*billow)
            for j in range(8):
                # Four sub-strips per pocket give a gently convex cloth surface.
                sub=3 if detail else 1
                for l in range(sub):
                    a=(j+l/sub)/8
                    b1=(j+(l+1)/sub)/8
                    sweep([[surface(u,v)+n*t for v,t in [(a,-.015),(b1,-.015),(b1,.015),(a,.015)]] for u in series(12 if detail else 6)],paint if j%3!=2 else red)
            for j in range(9):
                path=[surface(t,j/8) for t in series(16 if detail else 7)]
                tube(path,.045*k,'honey' if j in (0,8) else 'dark',7)
                if detail:
                    for t in (0,-1):collar(path[t],ax,.061*k,gold,.073*k)
            for j in (0,1):
                path=[surface(j,t) for t in series(24)]
                tube(path,.032*k,gold,7)
            # A raised gilt ring and comet-shaped koi brushstrokes on either face.
            for s in sides:
                def mark(u,v):return surface(u,v)+n*(s*.063*k)
                path=[mark(.468+.217*cos(a*tau),.538+.189*sin(a*tau)) for a in series(36)]
                tube(path,.042*k,cream,6,n)
                for j in sides:
                    path=[mark(.469+j*.162*cos(3.45*t+.59)*(.24+.76*t),.539+j*.139*sin(3.45*t+.59)*(.24+.76*t)) for t in series(18)]
                    taper(path,.177*k,.031,gold if j<0 else cream,n)
                    p=path[-1]
                    collar(p,n,.071*k,cream,.037)
                for v in (.061,.931):tube([mark(t,v) for t in series(17)],.019*k,gold,6)
            for u in (0,1):rope(surface(u,1),top,.184,.022)
            # Outboard stays brace the spars without crossing the main aisle.
            if base.z<1:
                rope(surface(0,.184),f.topside(-1,-.815*B)+Z*.273,.125,.021)
                rope(surface(1,.184),base+Z*1.707,.082,.021)
                rope(top-Z*.54,f.topside(-1,-B*.87)+Z*.311,.272,.018)
            else:
                for s in sides:
                    rope(surface(int(s>0),.19),V((s*w,y+s*d,2.416)),.17,.023)
        # The forward spar sits on the far gunwale, leaving the aisle clear.
        foot=f.topside(-1,-B*.52)
        lathe(foot,[(-.081,.206),(.254,.216),(.49,.13)],gold,9)
        fan(foot,1.067,1.621,.42)
        fan(V((0,y,3.688)),1.383,.184,.64)
        for s in sides:
            p=V((s*(W-.791),S-.655,D))
            lathe(p,[(0,.298),(.144,.303),(.38,.127),(2.771,.087),(2.992,.116)],'dark',9)
            for z in (.204,2.689,2.958):collar(p+Z*z,Z,.156,gold,.112)
            f.pennant(p+Z*3.033,.991)
            rope(p+Z*2.8,V((s*w,rear,2.339)),.237)
            for j in range(3):
                t=(j+1)/4
                paper(p.lerp(V((w*s,rear,D)),t)+Z*(2.497-.487*t-.236*4*t*(1-t)),.746)
        # A forked golden prow and hooked whiskers.
        root=V((0,-B,.606))
        path=curve([root-Z*.75,root-Y*.394+Z*.398,root-Y*.282+Z*1.323,root-Y*1.267+Z*1.69])
        taper(path,.651,.326,paint,X)
        for s in sides:
            q=root-Y*.55+Z*1.38+X*s*.163
            facing(q,X*s,.136,glow)
            path=curve([q-Y*.528+Z*.18,q+Z*.407+Y*.22,q+Y*1.11+Z*.881])
            taper(path,.26,.124,gold,X)
            path=curve([q-Y*.453,q+X*s*.514+Y*.17-Z*.67,f.sidepoint(s,-B+2.17,.371,.138),f.sidepoint(s,-B+3.69,.156,.08)])
            tube(path,.052,gold,8)
        paper(root-Y*1.126+Z*.992,1.236)

    def hydrofoil():
        group('12 | Manta • wedge cockpit, visor and recessed intakes')
        def skin(a,h,b1,b2,m):
            casing(y,[(a,*b1),(h,*b2)],m)
        skin(D,.379,(w-.186,d-.157,.561,0),(w,d,.489,0),night)
        skin(.377,.934,(w,d,.482,0),(w-.149,d-.117,.644,.06),ivory)
        skin(.932,1.109,(w-.142,d-.11,.622,.053),(w-.073,d-.082,.61,.046),paint)
        skin(1.107,1.179,(w-.062,d-.087,.623,.043),(w-.023,d-.046,.742,.048),gold)
        skin(1.178,2.066,(w-.026,d-.041,.744,.05),(w-.423,d-.638,.672,.254),glass)
        skin(2.056,2.135,(w-.312,d-.572,.62,.255),(w-.191,d-.438,.677,.224),night)
        skin(2.127,2.279,(w-.189,d-.436,.677,.226),(w-.72,d-1.03,.631,.455),ivory)
        skin(2.273,2.316,(w-.718,d-1.031,.63,.455),(w-.813,d-1.139,.524,.449),paint)
        for s in sides:
            for n,u,xspan,vspan,count in ((X*s,Y,w,d,5),(Y*s,X,d,w,6)):
                # Conforming trapezoids on the raked wraparound windshield.
                def visor(j,t):
                    return V((0,y+.05+.204*t,1.178+.888*t))+n*(xspan-(.026+.397*t if n.x else .041+.597*t)+.017)+u*(j*(vspan-.805-t*(.326 if n.x else .543)))
                for j in range(count):
                    a=2*j/count-1+.017
                    b2=2*(j+1)/count-1-.017
                    corners=[visor(i,t) for i,t in [(a,.105),(a,.91),(b2,.91),(b2,.105)]]
                    lit(sweep,[[p+n*depth for p in corners] for depth in (0,.025)],paint)
                    beam(corners[0],corners[1],.063,.072,iron,.009,n)
                lit(tube,[visor(-1,.014),visor(1,.014)],.027,paint,7)
            a=V((s*(w-.006),y,.657))
            for j in range(6):
                v=a+Y*(j-2.5)*.318
                beam(v-Z*.174-Y*.073,v+Z*.171+Y*.123,.129,.142,night,.027,X)
            t=V((s*.779,y+.562,2.271))
            path=curve([t-Y*1.069,t+Z*.29,t+Y*1.524+Z*1.416,t+Y*2.973+Z*1.916])
            taper(path,.773,.142,paint,X)
            lit(tube,[p+X*s*.079 for p in path],.042,paint,7)
            q=V((s*(w+.105),front-.155,1.575))
            beam(q,q-X*s*.91+Y*.85-Z*.354,.153,.105,ivory,.02)
            facing(q,-Y,.167)
            # Long secondary hulls grow from the shoulders, then sweep outward.
            # The foremost tips start well aft of the swimmer's reach.
            group('13 | Outboard waterjets, compressor rings and delta wings')
            jet=V((s*(W+.606),S-.751,.372))
            for j in (0,1,2):
                p=jet-Y*(j*1.47+.34)
                beam(p-X*s*.966-Z*.155,p,.251,.243,iron,.044)
            def nacelle(t):
                return jet+Y*t-X*s*.324*(t/5)**2+Z*(.091*t+.066*sin(t))
            sweep([[radial(nacelle(t),X,Z,r,tau*i) for i in series(16 if detail else 10)[:-1]]
                   for t,r in [(-5.36,.092),(-4.51,.494),(-2.07,.743),(-.415,.731),(.097,.629)]],ivory)
            for t,r,m in ((-3.845,.566,paint),(-.512,.746,night),(-.138,.696,paint),(.082,.656,gold)):
                collar(nacelle(t),Y,r,m,.176,20)
            # Bolted nacelle flanges, swept flash and cooling slits.
            for t in (-3.083,-1.004):
                r=.611 if t< -3 else .746
                collar(nacelle(t),Y,r+.015,steel,.127,20)
                collar(nacelle(t),Y,r+.025,paint,.07,20)
            for side in sides:
                accent=[]
                for t in series(21):
                    v=-4.426+3.86*t
                    r=min(.743,.521+.097*(v+4.426))
                    a=side*(.226+.222*sin(pi*t))
                    accent.append(nacelle(v)+(s*X*cos(a)+Z*sin(a))*(r+.028))
                taper(accent,.171,.034,paint,s*X)
                lit(tube,accent,.022,paint,6)
            for j in range(5):
                v=nacelle(-1.31-j*.21)+s*X*.752
                beam(v-Y*.045-Z*.111,v+Y*.045+Z*.118,.083,.026,iron,.007,s*X)
            q=nacelle(.19)
            collar(q,Y,.599,night,.163,20)
            for r in (.325,.516):ellipse(q+Y*.103,X,Z,r,.041,paint,1)
            if detail:
                for j in range(11):
                    u=radial(q+Y*.094,X,Z,.171,tau*j/11)
                    v=radial(q+Y*.079,X,Z,.493,tau*(j+.61)/11)
                    beam(u,v,.073,.048,steel,.009,Y)
            lit(collar,q+Y*.137,Y,.194,paint,.095)
            def foil_section(t,v):
                span=3.24*t
                sweepback=6.8*t-1.27*sin(t*pi)
                chord=6.11*(1-t)**1.32+.285
                h=.386+.671*sin(t*pi*.77)+2.382*t**4+.29*sin(pi*v)
                return V((s*(W-.083+span),3.05+sweepback+chord*v,h))
            def strip(a,b1,mat,depth=0):
                sweep([[foil_section(t,v)+Z*(dz*(1-.66*t)+depth)
                       for v,dz in [(a,-.11),(b1,-.108),(b1,.098),(a,.101)]] for t in series(23 if detail else 11)],mat)
            strip(0,.107,night)
            strip(.104,.261,paint)
            strip(.258,.726,ivory)
            strip(.724,1,paint)
            for j in (0,.26,.73,.993):
                line=[foil_section(t,j)+Z*(.104*(1-.66*t)) for t in series(26 if detail else 9)]
                if j in (0,.73):lit(tube,line,.037,paint,6)
                else:tube(line,.023,gold,6)
            # Two dark wing markings and a raised tip cap.
            for j in (0,1):
                taper([foil_section(t,.413+.107*j)+Z*(.125*(1-.66*t)) for t in series(16)],.136,.022,paint,Z)
            facing(foil_section(.986,.47),s*X,.119)
            # Flattened cephalic fins and the long luminous prow.
            p=curve([f.sidepoint(s,-3.107,.228,.018),f.sidepoint(s,-7.21,.12,.396),
                f.sidepoint(s,-B+3.02,.623,.433),V((s*1.23,-B-.76,.814)),V((s*.605,-B-1.869,1.145))],7)
            taper(p,.668,.264,ivory,X)
            lit(tube,[v+X*s*.137 for v in p],.048,paint,7)
            taper([v-Z*.126+X*s*.128 for v in p],.18,.044,paint,X)
            for j in range(3):
                a=f.sidepoint(s,-B+2.713+j*.566,.39,.076)
                beam(a,a+X*s*.871+Y*.236-Z*.169,.149,.153,steel,.03)
        # An open tapered radar arch leaves the roofline low between the dorsal fins.
        p=V((0,y+.262,2.227))
        lathe(p,[(0,.59),(.317,.402),(.523,.122),(.884,.068)],steel,16)
        collar(p+Z*.843,Z,.481,night,.135,16)
        lit(collar,p+Z*.856,Z,.495,paint,.044,16)
        lathe(p+Z*.897,[(0,.402),(.116,.244),(.183,.114)],ivory,16)
        for s in sides:
            n=Y*s
            p=V((0,y+s*(d-.065),.517))
            box(p,1.416,.195,.651,paint,.088)
            for j in range(3):
                box(p+n*.11+Z*(j-1)*.143,1.163,.037,.067,night,.011)

    def alien():
        group('12 | Split carapace, vanes and illuminated cutwaters')
        edge=steel if scarlet else gold
        def blade(points,r,dep,n,rising=False,piping=True):
            # Loft a sharpened ridge with a split shoulder and an integral plasma channel.
            path=curve(points,(5 if len(points)<=4 else 3) if near else (3 if len(points)<=4 else 2))
            ribs=[]
            for j,p in enumerate(path):
                u=(path[min(j+1,len(path)-1)]-path[max(j-1,0)]).normalized()
                v=n.cross(u).normalized()
                a=u.cross(v).normalized()
                t=j/(len(path)-1)
                k=(.036+sin(pi*t)**.77)*(1.18-.59*t) if not rising else .033+(1-t)**.67
                ribs.append((p,v*r*k,a*dep*(.09+.91*k)))
            sweep([[p+v*x+a*z for x,z in [(-1,0),(-.71,-.58),(-.16,-1),(.61,-.78),(1,0),(.52,.88),(-.17,1),(-.82,.49)]] for p,v,a in ribs],night,
                  side=[edge,night,night,edge,night,paint,night,edge])
            if piping and (detail or r>.2):
                for k in (sides if near else (1,)):
                    line=[p+a*(1.02*k)-v*.142 for p,v,a in ribs]
                    lit(tube,line,[max(.009,v.length*.119) for _,v,_ in ribs],paint,5 if near else 4)
                if detail:tube([p+v*.94 for p,v,a in ribs],min(.041,r*.09),gold,5,n)
        def gem(o,h,r):
            lit(lathe,o,[(-h,.012),(-.183*h,r*.957),(.082*h,r),(.974*h,.012)],paint,7)
            collar(o,Z,r*1.068,edge,.079,7)
            for j in range(4):
                v=X*cos(j*pi/2)+Y*sin(j*pi/2)
                path=[o+v*r*.09-Z*h*.948,o+v*r*1.015,o+v*r*.091+Z*h*.93]
                tube(path,.017,gold,5)
        def ridge(s,coords,r,depth,offset=.09):
            blade([f.sidepoint(s,q,h,offset if len(a)==2 else a[2]) for a in coords for q,h in [a[:2]]],r,depth,X*s)
        for s in sides:
            a=X*s
            # Hooked lower jaw and a long, upswept second beak.
            q=V((0,-B,.3))
            tip=V((s*.059,-B-(2.394 if scarlet else 1.87),1.176))
            blade([f.sidepoint(s,-B+3.2,.335,.071),f.sidepoint(s,-B+1.197,.707,.124),
                   q+a*.245+Z*.659,tip+Y*.819+Z*.169,tip],.43,.174,a)
            blade([f.sidepoint(s,-B+2.2,.147,.117),q-Z*.253+a*.123,
                   q-Y*.417-Z*.437,tip+Y*.178-Z*1.265],.306,.197,a)
            if scarlet:
                for i in range(3):
                    z=1.61-.227*i
                    ridge(s,[(-B+2+i*.574,.489),(-B+1.925+i*.754,1.049),(-B+1.318+i*.72,z)],.227,.116)
                for i in range(5):
                    v=.451*i-B+3.238
                    p=f.sidepoint(s,v,.139,.092)
                    c=f.sidepoint(s,v-.254,.513,.096)
                    beam(p,c,.315,.103,night,.021,a)
                    lit(beam,p+a*.058,c+a*.058,.141,.038,paint,.013,a)
            else:
                ridge(s,[(-B+4.8,.376),(-B+2.8,.867),(-B+1.442,1.557),(-B+.366,2.138)],.25,.107)
                gem(f.topside(s,-B+1.37)+Z*.783,.481,.158)
            for i in range(3):
                q=-B+.455+i*1.216
                ridge(s,[(q,.281),(q+1.66,.093),(q+2.74,.48),(q+3.627,.739)],.159,.078,.126+i*.026)
            # Finlets on the stern turn outward, staying behind the boarding sills.
            for i in range(3):
                m=S-4.36+i*1.347
                end=.85+.362*i
                ridge(s,[(m,-.223),(m+1.735,.36,.236),(m+2.929,end,.489),
                         (m+4.13,end+.198,.759)],.493,.183,.193)
            for j in range(4):
                m=1.666+j*2.133
                ridge(s,[(m,.038),(m+.68,-.236,.095),(m+1.782,-.129,.118),(m+2.25,.126,.064)],.125,.091)
        # An octagonal lower shell protects the two doors. The flared glazing rises
        # above the crew's eye line, leaving the outer paths uncovered.
        group('13 | Alien command dome and faceted glass irises')
        casing(y,[(D,w-.089,d-.111,.473,0),(.294,w,d,.501,0),(1.482,w-.207,d-.198,.699,0),
                  (1.685,w-.081,d-.073,.522,0)],night)
        for s in sides:
            door(V((0,y+s*(d-.115),.862)),Y*s)
            for k in sides:
                facing(V((s*w*.632,y+k*(d-.153),.974)),Y*k,.342,glow)
            for j in range(3):
                v=V((s*(w-.073),y+(j-1)*d*.542,.76))
                facing(v,X*s,.394,glow)
            blade([V((w*s,y-d+.219,.163)),V((s*(w+.078),y-.567,.331)),V((s*w,y+1.05,1.247)),V((s*(w+.121),y+d-.195,1.543))],.21,.091,X*s)
            q=V((s*(w+.132),front-.185,1.522))
            gem(q,.514,.199)
            beam(q,q-X*s*.658+Y*.661,.134,.14,edge,.016)
        def gallery(h,rx,ry,lift):
            seg=12 if scarlet or h>3 else 16
            def row(rx,ry,z):
                return [V((rx*cos(a),y+ry*sin(a),z)) for a in [tau*(j+.5)/seg for j in range(seg)]]
            def band(z,r,u,t,m):
                sweep([row(rx*r,ry*r,h+z),row(rx*u,ry*u,h+z+t)],m)
            band(-.082,1.1,1.246,.182,night)
            band(.086,1.246,1.221,.079,gold)
            band(.153,1.224,.938,.158,paint)
            band(.291,.907,1.041,lift,glass)
            lo=row(rx*.938,ry*.938,h+.317)
            hi=row(rx*1.084,ry*1.084,h+.272+lift)
            for j in range(seg):
                a,b=lo[j-1],lo[j]
                c,e=hi[j-1],hi[j]
                coords=[a.lerp(b,.139),b.lerp(a,.139),e.lerp(c,.052),c.lerp(e,.052)]
                n=((a+b)*.5-V((0,y,a.z))).normalized()
                lit(sweep,[[v+n*k for v in coords] for k in (-.051,.026)],glow)
                beam(b,e,.128,.123,edge,.014,n)
                if detail:
                    m=a.lerp(b,.5)
                    rod(m,c.lerp(e,.5),.026,night,6)
            band(lift+.254,1.084,1.291,.14,night)
            band(lift+.387,1.291,1.276,.066,gold)
            band(lift+.447,1.282,.783,.293,paint)
            band(lift+.733,.783,.739,.063,night)
        gallery(1.694,w*.852,d*.923,.704)
        if violet:
            gallery(3.087,w*.538,d*.574,.487)
            top=4.314
        else:top=3.147
        p=V((0,y,top))
        lathe(p,[(-.144,1.03),(.123,.776),(.301,.459),(.483,.283)],night,12)
        for s in sides:
            blade([p+X*s*.369,p+X*s*.916+Z*.583,p+X*s*.969+Y*.516+Z*1.236,p+X*s*.654+Y*1.354+Z*1.821],.26,.141,Y,True)
        gem(p+Z*.929,.671,.342)
        # The twin aft pedestals are the only solid feet on the recovery deck.
        # Cantilever the large orbital mechanism out over the transom.
        group('14 | Magnetic cradle, suspended heart and orbital tracks')
        r=3.025 if scarlet else 3.469
        o=V((0,S+.317,r+1.634))
        axis=(Y*.977+X*.214).normalized()
        normal=axis.cross(Z)
        for s in sides:
            a=V((s*(W-.791),S-.655,D))
            lathe(a,[(0,.321),(.192,.329),(.432,.233),(.587,.206)],edge,10)
            foot=o-Z*r
            path=[a+Z*.391,a-X*s*.576+Z*.973,foot+X*s*1.323-Z*.419,foot]
            blade(path,.382,.247,Y,True)
            for j in range(2):
                pts=[]
                for t in series(8):
                    angle=t*(2.876 if scarlet else 3.072)
                    pts.append(o+axis*s*(r+.312*j)*sin(angle)-Z*(r+.068*j)*cos(angle)+normal*(j*.244-.118))
                blade(pts,.542 if not j else .25,.215,normal,False,not j)
            for j in range(1,4):
                a1=.71*j
                p=o+axis*r*sin(a1)*s-Z*r*cos(a1)
                q=(p-o).normalized()
                blade([p-q*.126,p+q*.466,p+q*(1.161 if scarlet else .754)+Z*.286],.219,.108,normal,True,False)
                facing(p+normal*.218,normal,.17)
                if not scarlet:gem(p+q*.823,.237,.13)
            if scarlet:
                blade([o+Z*r*.57+axis*s*2.29,o+Z*(r-.066)+axis*s*1.502,o+Z*r+axis*s*.539,
                       o+Z*(r-.547)+axis*s*.178],.409,.287,normal)
        collar(o-Z*r,Z,.546,night,.435,14)
        gem(o-Z*(r-.665),.493,.172)
        radius=1.014 if scarlet else 1.213
        lit(lathe,o,[(radius*sin(a),radius*max(.024,cos(a))) for a in [(t-.5)*pi for t in series(14 if detail else 8)]],paint,24 if detail else 12)
        for k in (-1,1):
            u=(axis+Z*k*.282).normalized()
            v=(normal+Z*.164).normalized()
            ellipse(o,u,v,radius*(1.623+.17*k),.047,paint,1,52)
            for j in range(4):
                q=radial(o,u,v,radius*(1.623+.17*k),j*pi*.5)
                collar(q,Z,.082,gold,.119,8)
        if violet:
            ellipse(o,axis,Z,r-.537,.046,paint,1,48)
            for j in range(24):
                q=radial(o,axis,Z,r-.547,j*tau/24)
                rod(q,q+(q-o).normalized()*(.287 if j%3==0 else .137),.023,gold,6)
            gem(o+Z*r,.886,.263)
        else:
            # Obsidian plates break apart over a hot fissured core.
            for i in range(6):
                a=tau*i/6
                n=axis*cos(a)+Z*sin(a)
                t=normal.cross(n)
                pts=[o+n*radius*cos(k)+normal*radius*sin(k) for k in (-1.17,-.61,.064,.729,1.034)]
                taper(pts,.298,.102,night,n)
        group('15 | Serrated dorsal blades' if scarlet else '15 | Paired amethyst nebula sails')
        for s in sides:
            x=X*s
            if scarlet:
                # Blades cant outward from the rim. The horizontal forks sit far above heads.
                for j in range(2):
                    q=-B*(.661-.32*j)
                    foot=f.sidepoint(s,q,.344)
                    elbow=foot+x*(.976+.53*j)+Y*.66+Z*(3.365-.987*j)
                    blade([foot,foot+x*.697+Y*.35+Z*1.292,elbow-Y*.256,elbow+Y*1.862+Z*.942],.684,.209,x,True)
                    blade([elbow-Y*2.813-Z*.533,elbow-Y*.717+Z*.077,elbow+Y*1.847+Z*.552,
                           elbow+Y*4.003+Z*1.543],.664,.297,x)
                    blade([elbow-Y*.962,elbow+Y*.08-Z*.472,elbow+Y*.689-Z*1.551],.387,.18,x)
                    gem(elbow+x*.257,.488,.182)
                for j in range(4):
                    p=f.sidepoint(s,-B*.515+j*.848,.432,.062)
                    blade([p-Z*.372,p+x*.222+Z*.239,p+Y*.611+Z*.732+x*.24],.201,.121,x,True,False)
            else:
                # Double-curved membranes, with the spars outboard of the steps.
                root=f.sidepoint(s,-B*.583,.29)
                heel=root+x*.881+Y*1.431+Z*2.477
                blade([root,root+Y*.333+x*.309+Z*1.32,heel,heel+Y*1.221+Z*1.352],.416,.174,x,True)
                gem(heel+x*.081,.761,.254)
                rod(heel,heel+x*.431,.129,gold,9)
                def silk(t,v):
                    top=heel+x*(.311+1.63*t)+Y*(9.997*t-.548*sin(pi*t))+Z*(5.477*t+1.255*sin(pi*t))
                    bottom=heel+x*(.311+1.862*t)+Y*(7.644*t-.362*sin(pi*t))+Z*(.96*t+.742*abs(sin(3*pi*t))-.802*t**4)
                    return top.lerp(bottom,v)+x*(.615*sin(pi*t)*sin(pi*v))+Y*(.357*t*sin(pi*v))
                for j in range(9):
                    sweep([[silk(t,v)+x*depth for v,depth in [(j/9,-.016),((j+1)/9,-.016),((j+1)/9,.016),(j/9,.016)]]
                           for t in [.017+.983*k for k in series(21 if detail else 12)]],paint if j not in (0,8) else night)
                for i in [0,1,8,9]:
                    path=[silk(t,i/9) for t in series(21 if detail else 12)]
                    if i in (0,9):
                        tube(path,.061,gold,7)
                    else:lit(tube,path,.033,paint,6)
                for i in range(1,4):
                    path=[silk(i/3,v) for v in series(14)]
                    tube(path,.046,gold,7)
                    gem(path[-1],.281,.087)
                blade([heel-x*.19,silk(.386,0),silk(.813,0),silk(1,0)+Y*.912+Z*.514],.226,.089,x)
                if near:
                    import random
                    stars=random.Random(273+s)
                    for i in range(36):
                        q=silk(.176+.804*stars.random(),.132+.741*stars.random())
                        lit(collar,q,X,.012+.019*stars.random(),paint,.086,4)
            # A forked streamer follows the crest of each rear spine.
            if scarlet:
                q=f.sidepoint(s,S-4.63,.601,.076)
                rod(q-X*s*.143,q+X*s*.357,.052,gold,9)
                for j in range(6):
                    sweep([[q+x*(.277+.09*sin(t*6)+offset)+Y*((u-.5)*.812*(1-.81*t)+t*.652)
                            -Z*(.086+t*(.876+.25*sin(u*pi))) for u,offset in [(j/6,-.017),((j+1)/6,-.017),((j+1)/6,.017),(j/6,.017)]]
                           for t in series(8)],paint if j in (0,5) else night)
                f.crystal(q+x*.334-Z*.363+Y*.12,.316,.099)
            # Narrow, hooked stern horns balance the bow.
            q=f.sidepoint(s,S-4.856,.154)
            blade([q,q+x*.591+Y*1.77+Z*.587,q+x*1.364+Y*3.563+Z*2.577,
                   q+x*1.523+Y*5.241+Z*3.129],.474,.186,x)

    deck()
    if river:paddle_steamer()
    elif junk:junk_rig()
    elif foil:hydrofoil()
    elif scarlet or violet:alien()
