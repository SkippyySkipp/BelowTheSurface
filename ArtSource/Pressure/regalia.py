"""Makers' patterns for the seven upgrades. Coordinates are metres in Brassfin's rest pose."""
from math import sin,cos,pi,tau
from mathutils import Vector as V
import json

names=(None,'Skiff','Breakwater','Hadal','Prism','Furnace','Oracle','Eclipse','Sovereign')
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
iron,steel,gold,rim,canvas,hide,dark,rubber,glove,lens,rope,vessel,gem,silk,fire,inlay=range(16)
paint=[]

def write_layout(out):
    with (out/'layout.json').open('w') as f:
        json.dump([(tag,c.x,c.y,c.dx,c.dy,c.rotate) for tag,c in paint],f)

def armor(joint,tier,lathe,cyl,box,tube,strap,stud,tor,sweep,charts):
    # The numbers here refer to the designs in the reference sheet, in reverse tier order.
    design=9-tier
    court=design>=2
    royal=design>=3
    abyss=design>=4
    crown=design>=5
    wing=design>=6
    ruby=design==7
    s=1 if joint.startswith('Left') else -1
    def badge(c,normal,w,h,metal,depth=.012,points=4,pinch=1):
        # A shallow faceted boss with a peaked centre and a steep rim.
        c=V(c);n=V(normal).normalized();u=n.cross(Z).normalized();v=u.cross(n)
        rings=[]
        for r,a in ((.91,-.6),(1,0),(.82,.4),(.105,1)):
            ring=[]
            for k in range(points):
                b=k*tau/points
                q=r*(pinch if k%2 else 1)
                ring.append(c+n*(a*depth)+u*(w*sin(b)*q)+v*(h*cos(b)*q))
            rings.append(ring)
        sweep(rings,metal,edges=[.28,.82,.55])
    def star(c,n,w,h):
        n=V(n).normalized();c=V(c)
        badge(c,n,w,h,gold,.016,8,.53 if crown else .76)
        badge(c+n*.012,n,w*.76,h*.79,gem,.016,8,.47 if crown else .72)
        if royal:badge(c+n*.026,n,w*.34,h*.52,fire,.007,8,.32)
    def talon(path,r):
        # Sharpened curved fins, gold socket and crystalline blade.
        p=list(map(V,path))
        tube(p,[r*q for q in (.75,1,.72,.41,.034)],gem,5)
        tube([p[0],p[0].lerp(p[1],.8),p[1]],[r*.96,r*1.16,r*1.06],gold,6)
        tube([v+Y*r*k for v,k in zip(p[1:],(.82,.63,.35,.025))],[.004,.003,.002,.0006],fire,4)
    def hose(path,r):
        path=list(map(V,path))
        tube(path,r,rubber,9)
        for i,(a,b) in enumerate(zip(path,path[1:])):
            middle=(a+b)*.5
            band=(b-a).normalized()*(.009 if i in (0,len(path)-2) else .002)
            tube([middle-band,middle+band],r*1.065,gold if i in (0,len(path)-2) else iron,8)
    def trident(c,scale,color):
        def P(x,z):return V(c)+X*x*scale+Z*z*scale
        tube([P(0,-.033),P(0,.027)],.0045*scale,color,6)
        tube([P(-.025,.016),P(-.023,-.002),P(-.015,-.008),P(.015,-.008),P(.023,-.002),P(.025,.016)],.0035*scale,color,6)
        for i in (-1,0,1):
            z=.014 if i else .024
            tube([P(.025*i,z),P(.025*i,z+.003),P(.025*i,z+.016)],[.0065*scale,.007*scale,.0007*scale],color,5)
    if joint=='Hood':
        for a in (-1,1):
            for z in (1.46,1.442):
                cyl((a*.045,.174,z),.028,.016,gold,X,10)
            if royal:
                strap([(a*.132,.131,1.674),(a*.123,.112,1.7),(a*.089,.078,1.744),(a*.063,.03,1.759)],.019,.009,rim,Z)
                stud((a*.115,.11,1.717),Z,.005)
            if crown:
                tube([(a*.154,.028,1.69),(a*.143,.071,1.714),(a*.085,.125,1.735),(0,.163,1.715)],.011,gold,6)
                talon([(a*.097,.1,1.717),(a*.104,.1,1.739),(a*.112,.097,1.754),(a*.123,.088,1.768),(a*.134,.079,1.785)],.017)
                badge((a*.118,.185,1.61),Y,.023,.026,rim)
            if wing:
                talon([(a*.173,-.013,1.63),(a*.21,-.02,1.667),(a*.251,-.026,1.669),(a*.284,-.03,1.654),(a*(.33 if ruby else .308),-.035,1.61)],.032)
                talon([(a*.183,0,1.604),(a*.216,-.008,1.617),(a*.241,-.01,1.623),(a*.257,-.013,1.62),(a*.271,-.014,1.609)],.017)
        if crown:
            star((0,.148,1.75),Y,.042,.069)
            talon([(0,.124,1.732),(0,.125,1.769),(0,.117,1.795),(0,.11,1.814),(0,.091,1.858 if ruby else 1.839)],.027)
            badge((0,.187,1.493),Y,.018,.025,gold)
            for a in (-1,1):
                talon([(a*.045,-.046,1.748),(a*.064,-.056,1.77),(a*.073,-.069,1.784),(a*.08,-.078,1.796),(a*.088,-.093,1.805)],.014)
        if court:
            tor((0,0,1.434),.194,.014,rubber,n=26,ratio=.98)
    if joint=='Harness':
        # Split rack, forged end bells, reservoirs and breathing lines.
        for k in ((-1,0,1) if crown else (-1,1)):
            x=k*(.141 if crown else .087)
            z=1.085+(.019 if k==0 else 0)
            y=-.215 if k==0 else -.179 if crown else -.206
            r=.066 if crown and k else .077
            lathe((x,y,z),r,r,[(-.024,.41),(-.016,.76),(.012,.94),(.034,1),(.244,1),(.267,.88),(.285,.56),(.289,.33)],iron,14,high=True)
            lathe((x,y,z),r*1.018,r*1.018,[(.046,1),(.232,1)],vessel,16)
            paint.append(('tank',charts[-3]))
            for dz,h,rr,col in [(-.028,.023,.31,gold),(.031,.039,1.094,gold),(.052,.007,1.077,rim),(.232,.034,1.09,gold),(.251,.008,1.066,rim),(.289,.019,.5,gold),(.306,.018,.33,steel)]:
                cyl((x,y,z+dz),r*rr,h,col,n=14,bev=.064)
            for dz in (.028,.233):
                if crown:badge((x,y-r*1.12,z+dz),-Y,.018,.035,rim)
                for t in (-.63,.63):stud((x+sin(t)*r*1.09,y-cos(t)*r*1.09,z+dz),Y,.005,dark)
            for dz in (.038,.231):tube([(x,-.069,z+dz),(x,y,z+dz)],.029,dark)
            if k==0 or (k==1 and not crown):
                hose([(x,y,z+.31),(x,y,1.44),(.085,-.239,1.49),(.095,-.255,1.54),(.085,-.245,1.58),(.054,-.21,1.601),(0,-.152,1.614)],.022)
            else:
                hose([(x,y,z+.308),(x*1.2,y,1.446),(k*.207,-.182,1.475),(k*.243,-.14,1.514),(k*.243,-.092,1.559),(k*.213,-.062,1.586),(k*.162,-.045,1.603)],.019)
            if wing:
                for a in (-1,1):tube([(x+a*r*.92,y-.025,z+.05),(x+a*r*.92,y-.025,z+.228)],.004,gold,5)
        if royal:
            hose([(0,-.2,1.46),(-.064,-.224,1.524),(-.106,-.222,1.598),(-.115,-.202,1.683),(-.092,-.17,1.727),(-.052,-.117,1.738)],.018)
        # Radiused shield buckle and a raised fork emblem.
        badge((0,.15,1.046),Y,.082,.075,gold,.016,6 if royal else 8)
        badge((0,.164,1.046),Y,.069,.064,iron,.012,6 if royal else 8)
        trident((0,.18,1.046),1.08,gem if crown else rim)
        if court:
            strap([(-.064,.161,1.22),(.037,.163,1.275),(.112,.163,1.321),(.153,.118,1.364)],.031,.016,hide)
            for depth,r,col in ((.17,.046,dark),(.182,.041,gold),(.192,.033,lens)):
                cyl((.111,depth,1.295),r,.013,col,Y,14)
            for a in range(4):
                v=V((cos(a*pi/2+.43),0,sin(a*pi/2+.43)))
                tube([V((.111,.203,1.295)),V((.111,.203,1.295))+v*.032],[.004,.001],gold,4)
            stud((.111,.205,1.295),Y,.005)
            for a in (-1,1):
                strap([(0,.13,1.001),(a*.09,.129,.968),(a*.157,.085,.961)],.019,.012,gold)
                if abyss:
                    # Pendant links and compass drops.
                    for i in range(6 if wing else 4):
                        tor((a*(.107+.005*i),.169,.981-i*.018),.011,.0037,gold,Y if i%2==0 else X,8,4,1.35)
                    badge((a*(.135 if wing else .125),.17,.866 if wing else .902),Y,.017,.033,rim)
        # Centre pennants. Each has its own painted wave border.
        if court:
            for a in (-1,1):
                rings=[]
                sides=[(-1,.0),(-.97,.007),(-.6,.01),(0,.016),(.6,.01),(.97,.007),(1,0),(.93,-.009),(0,-.01),(-.93,-.009)]
                length=(.27 if royal else .213)+(.042 if wing else 0)+(.04 if a==-1 else 0)
                def edge(u,t):
                    return V((u*(.059+.026*t),a*(.12+.046*t+.01*sin(t*pi)),1.006-length*t+abs(u)*.062*t**4))
                for t in (0,.24,.51,.8,1):
                    rings.append([edge(u,t)+Y*(a*offset) for u,offset in sides])
                sweep(rings,silk)
                paint.append(('tabard',charts[-3]))
                for k in (-1,1):
                    tube([edge(k,t)+Y*a*.006 for t in (0,.24,.51,.8,1)]+[edge(0,1)+Y*a*.015],.006,gold,5)
                    stud(edge(k*.88,.94)+Y*a*.012,Y,.005)
                if crown and a==1:
                    trident((0,.168,.883 if wing else .895),.92,rim if tier==3 else gem)
                if ruby:badge(edge(0,1)+Y*a*.018,Y*a,.014,.034,rim)

    if joint.endswith('Sleeve'):
        x=s*.253
        if court:
            # Segmented, overhanging pauldrons. Offset the lips so each course reads.
            layers=2 if royal else 1
            for j in range(layers):
                z=1.378-j*.063
                r=.125-j*.006
                tilt=-s*(.026 if royal else .02)
                lathe((x,0,z),r,r+.006,[(-.053,.97),(-.03,1),(.015,.935),(.057,.725),(.084,.42),(.091,.22)],iron if j else steel,14,.83,tilt=tilt,high=True)
                lathe((x,0,z),r+.002,r+.008,[(-.057,.98),(-.054,1),(-.042,1),(-.038,.98)],gold,14,.83,tilt=tilt,edges=[.35,.6,.84])
                for a in (.4,1.15,1.92):
                    stud((x+s*r*cos(a),.004+(r+.006)*sin(a),z-.047-.022*cos(a)),Y,.0055)
            star((x+s*.084,.091,1.373),(s*.68,.72,.2),.046 if royal else .034,.059 if royal else .041)
            if crown:
                talon([(s*.322,.046,1.392),(s*.352,.05,1.42),(s*.369,.048,1.45),(s*.38,.04,1.48),(s*(.365 if wing else .39),.035,1.526)],.032)
                talon([(s*.346,.044,1.35),(s*.371,.051,1.363),(s*.395,.049,1.377),(s*.407,.046,1.396),(s*.41,.042,1.415)],.018)
                if ruby:talon([(s*.309,-.065,1.407),(s*.322,-.073,1.436),(s*.33,-.084,1.45),(s*.344,-.095,1.463),(s*.361,-.119,1.478)],.021)
        else:
            for a in (-1,1):
                strap([(x+s*.107,.007*a,1.287),(x+s*.099,.009*a,1.362),(x+s*.073,.008*a,1.417),(x+s*.034,a*.008,1.45)],.014,.009,gold,X)
    if joint.endswith('Forearm'):
        x=.272*s
        for a in (-1,1):
            strap([(x+s*.043,.061*a,.827),(x+s*.067,.039*a,.906),(x+s*.059,.06*a,.97)],.012,.01,gold,X)
        star((x+s*.057,.052,.915),(s*.75,.67,0),.035 if court else .02,.054 if court else .029)
        if crown:
            talon([(s*.333,.012,.916),(s*.361,.013,.941),(s*.372,.016,.964),(s*.38,.015,.994),(s*.376,.012,1.017)],.021)
        if wing:
            badge((x,.083,.949),Y,.024,.041,gold)
            badge((x,.096,.949),Y,.015,.032,gem)
    if joint.endswith('Glove'):
        x=.283*s
        box((x+s*.061,0,.73),(.008,.071,.011),gold)
        if royal:star((x+s*.06,.009,.756),X*s,.017,.021)
    if joint.endswith('Thigh'):
        x=.106*s
        # Coat skirts ride on the thighs to clear the knee during the kick.
        for back in (1,-1):
            def flap(u,t):
                theta=.32+u*1.43+t*.23
                rad=.094+.046*t+.03*t*t
                offset=(.025 if royal else 0)+(.055 if wing else 0)
                fall=.206+offset+(.098 if back==-1 else .025)*u
                return V((x+s*(rad*sin(theta)-.017),back*(rad+.028)*cos(theta),.979-fall*t+.052*t**3*(1-u)))
            layers=2 if royal else 1
            for j in range(layers):
                scale=.72 if j else 1
                def point(u,t):
                    return flap(u,t*scale)+V((s*.017*j,.019*j*back,.014*j))
                ranges=(0,.33,.65,1)
                rings=[]
                for t in ranges:
                    p=[point(u,t) for u in (0,.25,.5,.75,1)]
                    rings.append(p+[v-V((s*.008,.008*back,0)) for v in reversed(p)])
                sweep(rings,steel if j or not court else silk)
                for u in (0,1):
                    tube([point(u,t) for t in ranges],.005,gold,5)
                tube([point(u,1) for u in (0,.25,.5,.75,1)],.007,gold,5)
                stud(point(.08,.91)+Y*back*.004,Y,.006)
                if crown:badge(point(.65,.97),(.88*s,.45*back,0),.014,.032,gem if ruby else rim)
        if wing:
            # Tapering swallowtails with a notched trailing edge.
            for j in range(2):
                p=[(s*(.157+.039*j),-.083,.954),(s*(.194+.023*j),-.129,.784),(s*(.218+.026*j),-.152,.66),(s*(.231+.024*j),-.167,.517+.067*j)]
                strap(p,.059,.013,silk,X)
                tube(p,[.011,.008,.006,.002],inlay,6)
    if joint.endswith('Shin'):
        x=s*.106
        badge((x,.105,.46),Y,.102,.107,gold,.032,4 if royal else 6)
        badge((x,.126,.46),Y,.089,.091,iron,.029,4 if royal else 6)
        if royal:star((x,.155,.462),Y,.043,.065)
        else:badge((x,.151,.462),Y,.028,.044,gold)
        if court:
            for a in (-1,1):
                strap([(x+a*.045,.077,.296),(x+a*.021,.086,.218),(x+a*.037,.083,.147)],.012,.009,gold)
            if crown:badge((x,.089,.259),Y,.026,.046,gem if wing else rim)
            box((x+s*.083,0,.273),(.016,.061,.052),gold)
    if joint.endswith('Boot'):
        x=.106*s
        for a in (-1,1):
            tube([(x+a*.077,.15,.052),(x+a*.069,.169,.096),(x+a*.054,.143,.121),(x+a*.031,.087,.151)],.0045,gold,5)
        if crown:badge((x,.206,.056),Y,.021,.039,gold)
        if wing:badge((x,.219,.056),Y,.012,.027,gem)
