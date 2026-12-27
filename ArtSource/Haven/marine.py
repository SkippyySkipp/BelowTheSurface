from residences import P,X,Y,Z,LR,plank,pad,post,tube,orb,hoop,beam,sweep,cloth
from math import pi,sin,cos,tau
import random

def wall_chart():
    # Silhouette follows the open ledger and clears the lamp and lodge miniature.
    for side in LR:
        x=.461*side
        plank(x,-.372,1.364,.058,.064,.845,0,True)
        for z in (1.015,1.259,1.786):post(P(x,-.372,z),.051,.024,7,False,12)
        orb(P(x,-.372,1.825),.047,7,12)
    for i in range(6):
        plank(0,-.372,1.315+i*.083,.868,.04,.082,3 if i%2 else 0,True)
    for z in (1.25,1.8):
        plank(0,-.372,z,1.04,.081,.043,1,True)
        plank(0,-.329,z,.94,.01,.009,7)
    def ink(points,c=2,r=.002,y=-.316):
        tube([P(x,y,z) for x,z in points],r,c,5)
    pad(-.111,-.339,1.52,.59,.008,.416,18)
    # Compass card, soundings, reefs and a plotted route.
    for dx,dz,s in [(-.1,1.481,.057),(-.286,1.609,.064),(.094,1.63,.034),(-.242,1.379,.025)]:
        for k in (1,1.28):
            ink([(dx+s*k*cos(t)*(1+.34*sin(3*t)),dz+s*k*sin(t)) for t in [i*tau/20 for i in range(21)]],0 if k==1 else 7)
    for n in range(14):
        x=-.34+n*.031
        z=1.477+sin(n*.49)*.093
        ink([(x,z),(x+.013,1.477+sin((n+.43)*.49)*.093)],9,.004)
    for n in range(2):
        x=.315-.028*n
        z=1.625-.207*n
        pad(x,-.34,z,.2,.014,.173,18)
        ink([(x+a*.008,z+.037+.025*sin(a*pi/8)) for a in range(-8,9)]+[(x+.06,z+.038),(x+.084,z+.062),(x+.084,z+.016),(x+.06,z+.038)])
        for j in range(3):ink([(x-.076,z-.016-j*.016),(x+.083-j*.018,z-.016-j*.016)],0)
    for x,z in [(-.375,1.705),(.154,1.704),(.32,1.695),(.277,1.491)]:
        orb(P(x,-.315,z),.013,7,8)
    # Adjustable brass magnifier with index marks and a polished stem.
    base=P(.404,-.208,.963)
    post(base,.092,.022,7,False,18)
    arm=[base,base+Z*.221,base+Z*.305-X*.103]
    tube(arm,.014,7,10)
    for a in arm:orb(a,.022,9,10)
    lens=arm[-1]-X*.118
    for y in (-.009,.009):hoop(lens+Y*y,X*.118,Z*.118,.008,7,28)
    for i in range(8):
        v=X*cos(i*tau/8)+Z*sin(i*tau/8)
        tube([lens+v*.109,lens+v*.124],.004,9,6)
    ink([(.094,1.305),(.104,1.325),(.124,1.342)],15,.004,-.202)
    # Three graduated specimen vials in a brass-edged walnut rack.
    for k in range(3):
        p=P(-.447+.075*k,-.262,.971)
        tube([p+Z*v for v in (0,.018,.13,.158,.181)], [.026,.033,.033,.02,.02],(6,8,11)[k],14)
        post(p+Z*.179,.022,.026,0,False,12)
        post(p+Z*.17,.023,.009,7,False,12)
    for z in (1.005,1.078):plank(-.377,-.221,z,.268,.012,.016,7)

def ghost_lobe(side):
    # A tied, tapered pocket. Opposite halves pull apart after the cut.
    def knot(i,j,face):
        x=i/6
        z=(j-3)*.172
        d=.047+.31*(1-x*x)*(1-(z/.6)**2)
        return P(side*(x*.81+.019*sin(3*j+x)),face*d+.037*sin(i*.84+z),z+.127*x*x-.043*x+.012*sin(i*j))
    for face in LR:
        for direction in LR:
            for origin in range(-6,13):
                pts=[knot(i,origin+i*direction,face) for i in range(7) if 0<=origin+i*direction<=6]
                if len(pts)>1:tube(pts,.0075 if face==1 else .009,12,5)
        for i in range(1,7):
            for j in range(7):
                if (i+j)%2==0:orb(knot(i,j,face),.016,12,6)
        for j in (0,6):
            edge=[knot(i,j,face) for i in range(7)]
            tube(edge,.019,12,7)
        for j in range(7):tube([knot(6,j,-1),knot(6,j,1)],.013,12,5)
    for i in (1,4,6):
        a=knot(i,6,1)
        beam(a-.061*X,a+.061*X,.091,.089,9 if i!=4 else 1,True)
        for n in LR:post(a+X*n*.039-Z*.051,.014,.104,7,False,8)
        w=knot(i,0,1)
        tube([w,w-Z*.089,w-Z*.157,w-Z*.184],[.009,.019,.051,.04],3,9)
        for n in range(4):
            tube([w+X*.034*n+P(.019*sin(j+n),.014*cos(j+n),-.047*j) for j in range(n+4)],.005,12,5)
    ends=[knot(6,j,1) for j in range(7)]
    tube(ends,.034,12,9)
    for j in (0,2,4,6):
        a=ends[j]
        hoop(a,X*.053,Z*.054,.014,7,12)
        for m in range(3):
            p=a+P(.041*m,-.011*m,.021*m)
            tube([p,p+P(.025,.041,.079),p+P(-.036,.065,.144+m*.023)],[.014,.026,.003],6,6)
    for j in (2,4):
        p=knot(0,j,1)
        tube([p,p+P(-.03*side,.02,-.06),p+P(-.081*side,.05,-.092)],.009,12,6)

def salvage():
    # Rolled cable, brass terminal clamps, orange marker buoys.
    for j in range(13):
        p=X*(j-6)*.032
        hoop(p,Z*(.159+.006*sin(j)),Y*.167,.019,12,22)
    for s in LR:
        p=X*(s*.229)
        tube([p-X*.032,p+X*.032],.195,3,22,True)
        for d in LR:hoop(p+X*d*.027,Z*.196,Y*.196,.009,7,26)
        for j in range(6):
            orb(p+(Y*cos(j*tau/6)+Z*sin(j*tau/6))*.193,.018,7,9)
        tube([p,p+Z*.218,p+P(.068*s,0,.32)],.02,12,8)
        orb(p+P(.068*s,0,.324),.082,9,12)
    tube([-X*.32,X*.32],.069,7,16,True)

def harness():
    # Broad webbing over a steel inner hoop, ratchet, brass jaws and a two-part bridle.
    for y in (-.31,.25):
        for s in LR:
            hoop(Y*(y+s*.036),X*.456,Z*.403,.015,7,28)
        hoop(Y*y,X*.456,Z*.403,.041,2,32)
        for j in range(12):
            a=tau*j/12
            orb(P(.486*cos(a),y,.436*sin(a)),.014,7,8)
        plank(0,y,.442,.183,.135,.054,3,True)
        plank(0,y,.482,.127,.081,.028,7,True)
        tube([P(-.064,y,.503),P(.064,y,.503)],.022,9,12)
        hoop(P(0,y,.55),X*.061,Z*.052,.013,7,16)
        for s in LR:
            a=P(.043*s,y,.59)
            b=P(.016*s,0,.747)
            tube([a,(a+b)*.5+X*.016*s,b],.012,12,7)
    hoop(Z*.778,Y*.053,Z*.049,.013,7,16)
    for s in LR:
        tube([P(.477*s,y,0) for y in (-.36,-.32,.24,.31)],[.017,.024,.024,.017],3,10,True)
        tube([P(.48*s,y,.035) for y in (-.36,.31)],.01,7,7)

def sanctuary():
    # 18 m curved viewing wall. Two-stage mechanical filter with readable dials.
    def bow(x):return -.77+1.3*(x/9)**2
    for z,r,c in [(.09,.24,0),(.32,.057,7),(.44,.101,3),(7.19,.14,0),(7.34,.061,7),(7.46,.11,3)]:
        tube([P(x,bow(x),z) for x in [j*.375 for j in range(-24,25)]],r,c,9,True)
    cloth(21,lambda:plank(0,7.29,3.64,23,.18,9,2))
    cloth(23,lambda:plank(0,3.64,.32,18.2,7.22,.19,10))
    plank(0,3.64,7.38,18.5,7.38,.18,3,True)
    for n in range(15):
        x=n*1.172-8.21
        plank(x,1.02,7.27,.75,.29,.107,15)
        post(P(x,bow(x)-.094,.426),.043,.083,7,False,10)
    for s in LR:
        for x in (7.23,8.64):
            p=P(x*s,bow(x),.43)
            post(p,.141,6.8,7,True,18)
            for z in (0,.37,5.82,6.31):post(p+Z*z,.21,.16,3,False,18)
        plank(s*8.93,4,3.78,.34,7.71,7.5,3,True)
        p=P(s*7.98,bow(8)+.45,.31)
        tube([p+Z*v for v in (0,.43,1,5.41,6.13,6.44)],[.61,.52,.45,.45,.56,.36],2,18,True)
        for z in (1,1.22,4.66,5.69):post(p+Z*z,.503,.121,7,False,18)
        for n in range(10):post(p+Z*(1.55+n*.132),.456,.021,3,False,18)
        tube([p+P(x*s,y,z) for x,y,z in [(0,0,6.18),(0,0,6.44),(0,.31,6.59),(0,2,6.59),(-.3,2.13,6.59),(-1.75,2.13,6.59),(-1.85,2.13,6.16)]],.156,7,13)
        q=p-Y*.518+Z*3.811
        tube([q+Y*.15,q],.405,7,18)
        tube([q,q-Y*.016],.347,10,24)
        for i in range(-6,7):
            d=X*sin(i*.33)+Z*cos(i*.33)
            tube([q+d*.251-Y*.024,q+d*.328-Y*.024],.014,3,6)
        tube([q-Y*.035,q+X*.132+Z*.211-Y*.035],.023,9,6)
        for i in range(15):
            t=i/14
            q=P(s*(6.95-6.58*t),4.87+random.uniform(-.46,1.22),.43)
            r=.71+random.random()*.73
            tube([q+Z*k*r-X*t*.18 for k in (0,.4,.8,1.25)],[r,r,.73*r,.39*r],4+i%2,9,False,.29)

def garden_kit(which):
    # Keep the plants within the substrate and behind all occupied lanes.
    for j in range(7):
        p=P((j-3)*.14,.071*sin(j*4),0)
        h=.173+.138*random.random()
        tube([p-Z*.034,p+Z*h*.29,p+Z*h*.713,p+Z*h*.92],[.13,.109,.081,.045],4+j%2,7,True,.32)
        if which==0:
            from finery import aquarium_fan
            aquarium_fan(p,X,9 if j%2 else 7,h*1.33)
        if which in (1,3):
            for s in LR:
                q=p+P(s*.076,0,h*1.44)
                tube([p,p+P(s*.064,0,h*.67),q],[.018,.012,.009],6,6)
                orb(q,.036,15,7)
                if which==3:
                    for k in range(3):
                        tube([q,q+P((k-1)*.064,.02,.095)], [.021,.003],11,6)
        if which==2:
            for k in range(2):
                q=p+X*(k-.5)*.05
                tube([q-Y*.058,q+P(-.02,-.061,h*.64),q+P(.026,-.02,h)],.009,15,6)
                tube([q,q+Z*h*.96,q+Z*h*1.18],[.04,.032,.007],9,8)

def distinction(theme):
    # Small desk curio: layered walnut plinth with a naval rosette, enamel sea
    # fan or a carved tooth in a gimballed brass frame.
    for z,r,h,c in [(0,.159,.036,3),(.035,.164,.009,7),(.046,.146,.033,0),(.08,.114,.008,7)]:
        post(P(0,0,z),r,h,c,True,24)
    hoop(P(0,0,.278),X*.18,Z*.18,.013,7,28)
    for sign in LR:
        tube([P(.093*sign,0,.068),P(.182*sign,0,.179),P(.193*sign,0,.267)],[.021,.012,.018],7,10)
        orb(P(.192*sign,0,.276),.025,9,10)
    p=P(0,0,.278)
    if theme==0:
        for i in range(-5,6):
            v=Z*cos(i*.217)+X*sin(i*.217)
            q=p-Z*.115
            tube([q,q+v*.13,q+v*.23],[.013,.034,.02],10 if i%2 else 7,9)
        orb(p+Y*.034-Z*.092,.045,11,14)
    elif theme==1:
        tube([p+P(z*z*.391,0,z) for z in [-.151,-.06,.027,.068,.11]],[.002,.031,.069,.095,.079],10,14)
        beam(p-X*.107+Z*.11,p+X*.107+Z*.11,.079,.043,7,True)
        post(p+Z*.12,.023,.052,7,False,12)
    else:
        for i in range(8):
            v=Z*cos(i*tau/8)+X*sin(i*tau/8)
            tube([p,p+v*.058,p+v*(.161 if i%2==0 else .111)],[.02,.043,.002],7,6)
        orb(p+Y*.054,.045,15,14)
    plank(0,.146,.037,.127,.024,.036,7)

def optics():
    # A brass monocular microscope with a cast yoke, vernier dial, adjustable
    # carriage and slide over a lamp. Coordinates relative to the office table.
    for h,r,z,c in [(0,.179,.032,3),(.031,.182,.01,7),(.042,.164,.033,6),(.075,.153,.008,7)]:
        post(P(0,0,h),r,z,c,True,24)
    tube([P(x,0,z) for x,z in ((.107,.071),(.14,.188),(.13,.35),(.073,.478),(-.053,.54))],
         [.041,.037,.028,.031,.036],7,12)
    post(P(-.053,0,.085),.061,.031,3,False,16)
    post(P(-.053,0,.113),.054,.012,15,False,16)
    for h,c in [(.18,7),(.193,6)]:plank(-.026,0,h,.261,.232,.014,c)
    plank(-.06,0,.209,.091,.182,.012,11)
    for s in LR:
        plank(-.051,.072*s,.217,.171,.013,.008,7)
        p=P(.102,0,.396)
        tube([p,p+s*Y*.057,p+s*Y*.076,p+s*Y*.092],[.028,.032,.06,.058],3,16)
        tube([p+s*Y*.092,p+s*Y*.102],.043,7,16)
        for i in range(12):
            d=X*cos(i*tau/12)+Z*sin(i*tau/12)
            tube([p+d*.026+s*Y*.104,p+d*.039+s*Y*.104],.003,0,5)
    for h,r,z,c in [(.266,.021,.018,11),(.284,.027,.044,7),(.325,.047,.055,3),(.38,.053,.164,7),(.498,.059,.027,0),(.526,.051,.083,6),(.606,.056,.014,7)]:
        post(P(-.053,0,h),r,z,c,False,18)
    v=(Z-X*.56).normalized()
    p=P(-.053,0,.606)
    for t,u,r,c in [(0,.09,.038,7),(.09,.141,.033,3),(.14,.173,.052,7),(.173,.18,.041,11)]:
        tube([p+v*t,p+v*u],r,c,14)

def specimens():
    # Graduated flasks with retaining straps along the back of the Estate table.
    plank(0,0,.046,.826,.204,.09,0,True)
    plank(0,0,.083,.841,.211,.014,7)
    for s in LR:
        post(P(s*.38,0,.086),.014,.168,7,False,10)
        orb(P(s*.38,0,.253),.025,9,10)
        tube([P(-.38,s*.071,.232),P(.38,s*.071,.232)],.008,7,8)
    for j in range(4):
        p=P((j-1.5)*.179,0,.09)
        h=(.239,.31,.267,.211)[j]
        tube([p+Z*z for z in (0,.034,h*.8,h,h+.046)], [.057,.071,.071,.038,.038],(8,11,9,6)[j],16)
        post(p+Z*(h+.041),.052,.019,7,False,16)
        post(p+Z*(h+.06),.038,.024,1,False,12)
        for k in range(5):plank(p.x,-.071,.134+.017*k,.04 if k%2==0 else .024,.005,.004,10)
