"""Saltglass aerostat expedition. x right, y away, z up. The lake rim is at z=0."""
from soundings import *
from cirrus import oval

def radial(a):
    return X*cos(a)+Y*sin(a)

def ridge(a):
    return .338+.092*sin(5*a)+.127*sin(2*a)*cos(9*a)+.241*sin(3*a)**2+1.256*abs(sin(a))**4*(.61+.39*sin(7*a))

def shoreline(a):
    # Two old lava deltas with a narrow windward cleft between them.
    # All offsets disappear before the landing shelf or freshwater lip.
    arm=lambda bearing,width: max(0,1-abs(2*sin(.5*(a-bearing)))/width)**1.36
    return (.18+.42*sin(a*3+.72)+.21*sin(a*7-1.28)+.105*cos(a*13)
            +1.62*arm(-1.1,.77)+.94*arm(2.63,.52)-.56*arm(.38,.31))

def basalt(p,u,length,width,height,lean,code):
    # The joints of one flow retreat together. Break each shelf along a
    # dipping plane, keeping the upwind shoulder and a narrow exfoliation rim.
    side=Z.cross(u)
    phase=random.random()*tau
    steps=random.randint(8,11)
    outline=[]
    for j in range(steps):
        a=tau*(j+random.uniform(-.12,.12))/steps
        scale=1+.09*cos(3*a+phase)+.06*sin(a*5-phase)
        outline.append((cos(a)*scale,sin(a)*scale))
    rings=[]
    for z,s in ((-.24,.88),(.08,1),(.58,.94),(.78,.91),(.92,.808),(1,.612)):
        row=[]
        for x,y in outline:
            q=(x*.084+y*.068*cos(phase))*max(0,z)
            row.append(p+u*(length*(x*s+lean*z))+side*(width*(y*s+.09*sin(phase)*z))
                       +Z*height*(z-q))
        rings.append(row)
    sweep(rings,code,False,True)

def crater():
    # The lee side slopes towards two headlands, the opposite side shows
    # broken columnar basalt. The lower apron crosses sea level at -3.45.
    count=160
    rows=[]
    for r,z,k,shore in ((6.61,-5.02,0,1),(6.58,-4.38,0,1),(6.32,-3.74,0,1),
                  (6.09,-3.41,.05,.97),(5.87,-3.23,.077,.95),(5.48,-2.97,.16,.81),
                  (5.21,-2.64,.14,.72),(5.04,-2.38,.118,.63),(4.97,-2.32,.128,.61),
                  (4.69,-1.93,.19,.44),(4.52,-1.46,.27,.36),(4.36,-.82,.47,.23),
                  (4.034,-.3,.964,.114),(3.74,0,1,0),(3.34,.013,.763,0),(3.07,0,.49,0),
                  (2.832,-.26,.24,0),(2.63,-.92,0,0),(2.31,-2.32,0,0),(.142,-2.36,0,0)):
        points=[]
        for j in range(count):
            a=tau*j/count
            roll=.169*sin(a*8)+.21*cos(a*4)+.081*sin(a*22+z)
            drift=.14*sin(2*a+z)+.08*cos(a*13-2*z)
            points.append(radial(a)*(r+shore*shoreline(a)+min(r/6,1)*(roll+drift))+
                Z*(z+ridge(a)*k+.027*sin(a*33+z*1.51)))
        rows.append(points)
    sweep(rows,4,True,True)

    # Tall, tightly packed rods only survive in sheltered fans. Broken
    # blocks grade down into reefs below them. Leave long stretches bare.
    for bearing,n,start in ((.96,9,.83),(2.292,7,.61),(3.44,5,.47),
                             (4.125,9,.74),(5.043,5,.42),(5.93,4,.58)):
        for i in range(n):
            a=bearing+(i-(n-1)*.5)*.112+random.uniform(-.014,.014)
            u=radial(a)
            crown=(.5+.5*sin(pi*(i+.5)/n))*start
            r=4.192+.19*cos(a*6)+.23*random.random()
            s=random.uniform(.215,.396)
            top=min(ridge(a)+.105,-1.93+3.84*crown+random.uniform(-.5,.23))
            if abs(u.y)<.341:top=min(top,.104)
            basalt(u*(5.341+.66*shoreline(a))-Z*3.85,u,s*1.45,s,3.85+top,
                   (r-5.341-.66*shoreline(a))/(s*1.45),4)
    for i in range(23):
        a=tau*(i+random.uniform(-.33,.33))/23
        if cos(3*a-.16)<-.46:continue
        for j in range(random.randint(3,7)):
            b=a+random.uniform(-.16,.16)
            u=radial(b)
            near=j%3==0
            s=random.uniform(.3,.65) if near else random.uniform(.176,.385)
            r=(5.37 if near else 6.37)+.93*shoreline(b)+random.uniform(-.49,.514)
            z=random.uniform(1.46,2.46) if near else random.uniform(.53,1.227)
            basalt(u*r-Z*4.182,u,s*1.381,s,z,random.uniform(-.62,-.14),4 if j%4 else 11)
    # Fractured terraces lead the eye down to the beach. Their narrowed
    # ends overlap the main escarpment where a fresh joint has broken off.
    for a in (-1.22,-1.04,-.91,.16,1.774,2.746,3.68):
        for j in range(3):
            b=a+.054*j
            u=radial(b)
            p=u*(4.65+.51*j+(.32+j*.184)*shoreline(b))
            basalt(p-Z*3.73,u,1.24-.137*j,.586-.028*j,2.93-j*.67,-.42,4)
    for i in range(60):
        a=tau*(i+.263*sin(i*1.81))/60
        p=radial(a)*(2.98+.108*sin(a*13)) + Z*(.042+.06*cos(a*4))
        size=random.uniform(.055,.217)
        basalt(p-Z*size,radial(a),size,size*1.18,size*1.67,-.04,10 if i%7==0 else 4)

def fold():
    # Foldwater. An uplifted double sea bridge and an apron of stranded boulders.
    for z in range(2):
        rows=[]
        for i in range(51):
            a=pi*i/50
            tangent=P(-sin(a),.063*cos(a*3),cos(a))
            shoulder=P(cos(a),.086*sin(3*a),sin(a))
            p=P((3.126+.067*z)*cos(a)-.387,4.224+.738*z+.18*sin(3*a),.187+(3.57-.42*z)*sin(a))
            ringPoints=[]
            for j in range(20):
                b=tau*j/20
                scale=.688+.123*cos(7*a+.27*z)+.146*sin(2*b+3*a)+.134*cos(b*4+5*a)
                rough=.034*sin(i*4+j*12)
                ringPoints.append(p+(shoulder*cos(b)+Y*sin(b)*.719)*(scale+rough)+tangent*rough)
            rows.append(ringPoints)
        sweep(rows,4,z==0,True)
    for side in (-1,1):
        for j in range(7):
            p=P(3.106*side-.372+.33*cos(2*j),4.424+.715*sin(3*j),-3.85)
            r=.731+.67*random.random()
            tube([p+Z*h for h in (0,1.3,2.65,3.19,4.67+.7*sin(2*j))],
                [r*1.24,r,r*.843,r*.611,r*.476],4,14,False,.173)
    for i in range(35):
        t=i*pi/34
        p=P(3.162*cos(t)-.389,4.088+.207*sin(3*t),.208+3.848*sin(t))
        orb(p,(.531,.326,.397+.14*cos(i*5)),10 if i%11==0 else 4,11)

def needles():
    # The upper basalt splits into leaning sea stacks on a pre-existing fault.
    for i in range(18):
        a=.597+.117*i+.043*sin(i*7)
        v=radial(a)
        h=.67+3.71*abs(cos(i*1.216+.46))**4+.924*random.random()
        q=v*(4.673+.686*sin(7*i)) - Z*3.68
        axis=P(-.819,.11,h+3.68)
        s=random.uniform(.44,.694)
        path=[q+axis*t+P(.287*cos(i*1.62)*t*t,.113*sin(12*t+i)*t,0) for t in (0,.22,.37,.62,.761,.91,.966,1)]
        tube(path,[s*1.39,s*1.55,s*1.21,s*1.13,s*.978,s*.721,s*.412,s*.211],4,13,True,.136)
        for j in range(3):
            u=v.cross(Z)*.361*(j-1)+v*.351
            tube([path[k]+u*(1-.11*k) for k in range(1,6)],[.397,.386,.324,.216,.12],4 if j!=1 else 11,9,False,.153)
        if h>3.71:
            for j in range(4):
                p=path[-1]+P(.13*cos(j*4),.131*sin(j*4),-.178)
                tube([p-Z*.091,p,p+P(-.066,0,.324+random.random()*.354)],[.115,.135,.024],10,9,False,.12)

def grove():
    # Wind-pruned dark pines with exposed roots and flattened boughs.
    for j in range(12):
        a=.54+j*.192
        p=radial(a)*(3.83+.417*sin(j*1.73))+Z*.071
        h=ridge(a)+.94+.664*random.random()
        def trunk(t):return p+P(.681*t*t,.091*sin(t*7),h*t)
        tube([trunk(i/14) for i in range(15)],[.111-.092*i/14 for i in range(15)],1,10,True,.126)
        for k in range(3):
            d=radial(tau*k/3+j)
            tube([trunk(.256),p+d*.238,p+d*.546-Z*.091],[.073,.055,.029],1,8)
        for k in range(9):
            t=.417+k*.069
            u=radial(k*2.39)
            tip=trunk(t)+u*(.174+.286*(1-t))+P(.219,.033,.054)
            tube([trunk(t),tip-Z*.039,tip],[.043,.023,.011],1,8)
            radius=.243+.28*(1-t)+.064*cos(4*k)
            spray=[]
            for z,r in ((-.088,.17),(-.075,.84),(.031,1),(.124,.67),(.214,.136)):
                spray.append([tip+P(.049*z,0,z)+radial(tau*i/12)*r*radius*(1+.19*cos(i*2.91+k)) for i in range(12)])
            sweep(spray,3 if k%3 else 8,False,True)

def outpost():
    # Bent ash hoops, double layers of oiled canvas and a split entry.
    for j in range(12):
        p=P((j-5.5)*.139,-.801,0)
        spar([p,p+Y*1.59],.135,.082,0 if j%3 else 1,True)
    for side in (-1,1):
        for y in (-.721,.718):
            p=P(.707*side,y,-.637)
            post(p,.055,.768,1,True,12)
            binding(p+Z*.663,.064,3,.012)
        for j in range(6):
            rows=[]
            for i in range(7):
                a=(j+i/6)*pi/12
                path=[]
                for k in range(13):
                    y=k/12
                    radius=.653-.052*sin(pi*y)+.012*sin(i*pi/6)
                    path.append(P(side*cos(a)*radius,(y-.5)*1.27,.039+sin(a)*radius*1.34))
                rows.append(path+[P(q.x*.991,q.y,q.z*.988) for q in reversed(path)])
            sweep(rows,6 if j%3 else 10,True)
        for y in (-.641,0,.641):
            tube([P(side*.666*cos(a*pi/40),y,.046+.889*sin(a*pi/40)) for a in range(21)],.019,9,10)
        for y in (-.612,.612):
            tube([P(.507*side,y,.663),P(.703*side,y*1.056,.202),P(.796*side,y*1.116,.045)],.011,12,9)
    p=P(0,0,.113)
    disc(p,[(-.578,.067),(-.559,.074),(.382,.074),(.428,.054)],3,19,True)
    for j in range(7):
        q=P((j-3)*.087,.06,.103)
        spar([q-Y*.538,q+Y*.387],.085,.091,1 if j==0 else 8)
    # The canvas roll is bound down and each quilt channel is stuffed.
    for side in (-1,1):
        spar([P(.677*side,-.757,-.077),P(.677*side,.755,-.077)],.097,.112,1)
        tube([P(.68*side,-.616,-.26),P(.68*side,-.354,-.052)],.038,0,12)
    for j in range(9):
        y=.046*j-.308
        tube([P((i-7)*.037,y,.158+.035*cos((i-7)*.167)+.008*sin(i*1.99+j*.4)) for i in range(15)],
             [(.029,.019+.02*sin(i*pi/14)) for i in range(15)],3 if j!=2 else 10,12)
    for s in (-1,1):
        tube([P(.259*s,-.372,.172),P(.255*s,-.212,.194),P(.252*s,.036,.168)],.009,9,9)
    orb(P(0,.316,.194),(.268,.128,.066),10,24)
    p=P(.793,-.786,.06)
    post(p,.026,.61,9,True,16)
    post(p+Z*.487,.072,.131,15,False,22)
    for z in (.476,.615): ring(p+Z*z,.083,.016,7,26)
    for i in range(5):post(p+Z*.475+radial(i*tau/5)*.073,.007,.135,9,False,7)

def funnel():
    # Vortical, fluted core. Fine streaks are carried by the same flow.
    rings=[]
    for i in range(65):
        t=i/64
        radius=.208+.901*t**3+.27*(1-t)**10+.034*sin(t*24)
        centre=P(.186*sin(7*t),.37*t*t,5.88*t)
        rings.append([centre+radial(j*tau/48)*radius*(1+.071*cos(9*(j*tau/48-7*t))+.059*sin(5*(j*tau/48-8*t))) for j in range(48)])
    sweep(rings,4,True,True)
    # Tapered wet filaments and spray rotate about the centre of the vortex.
    for j in range(16):
        path=[]
        for i in range(76):
            t=i/75
            a=tau*(j/16+t*(1.36+.05*sin(j)))
            radius=.236+.94*t**3+.182*(1-t)**14+.067*sin(j*4.39+5*t)
            path.append(radial(a)*radius+P(.186*sin(7*t),.37*t*t,5.88*t))
        tube(path,[.009+.028*sin(i*pi/75)**.54*(1+i/63) for i in range(76)],2 if j%4 else 10,8,j%3==0)
    for i in range(91):
        a=i*2.35
        p=radial(a)*random.uniform(.391,.826)+Z*random.uniform(0,.64)
        orb(p,(.027,.034,.077),10,8)
    for i in range(4):ring(Z*(.176-i*.047),.395+i*.139,.014,10,36)

def flask():
    # Double-walled sampler with a protective cage, weighted foot and lifting eye.
    oval(P(0,0),[(0,.168),(.022,.214),(.066,.218),(.109,.161),(.437,.161),
          (.482,.127),(.513,.092),(.562,.089)],2,1,44,True)
    for z,r in ((.062,.2),(.115,.181),(.445,.177),(.516,.104)):
        ring(Z*z,r,.018,7,36)
    for i in range(10):
        u=radial(tau*i/10)
        tube([u*.197+Z*.061,u*.187+Z*.118,u*.187+Z*.441,u*.112+Z*.532],.012,9,9)
        orb(u*.192+Z*.109,.019,7,10)
        post(u*.16+Z*.14,.012,.276,15 if i%2 else 8,False,10)
    post(Z*.539,.103,.045,7,True,28)
    rail(Z*.629,.081,.018,9,30)
    for i in range(11):
        tube([P(-.067,-.17,.151+.023*i),P(-.027 if i%2 else .01,-.17,.151+.023*i)],.004,10,6)

def pulley():
    # Drum, staggered faces, pawl and a fairlead.
    disc(P(0,0),[(-.34,.052),(.34,.052)],9,26,True)
    disc(P(0,0),[(-.202,.167),(-.18,.176),(.18,.176),(.203,.167)],1,42,True)
    for i in range(16):rail(Y*((i-7.5)*.022),.177,.011,12,42)
    for side in (-1,1):
        p=Y*(side*.21)
        disc(p,[(-.034,.226),(-.023,.251),(.023,.251),(.034,.226)],7,42,True)
        rail(p+Y*(side*.035),.203,.018,9,39)
        for j in range(10):
            q=p+spoke(tau*j/10)*.153+Y*(side*.033)
            disc(q,[(-.018,.029),(.018,.029)],2,8)
        for d in (-1,1):
            tube([Y*(side*.28),P(d*.242,side*.283,.32)],.029,9,11)
    tube([P(0,.325,0),P(.255,.325,0),P(.255,.423,0)],.02,7,12)
    disc(P(.255,.388,0),[(-.012,.042),(.054,.042)],1,16)

def stove():
    # Pressure stove with a rolled reservoir, priming cup, wind guard and tea kettle.
    oval(P(0,0),[(.026,.106),(.028,.13),(.047,.159),(.086,.164),(.116,.152),(.141,.108),(.148,.042)],7,1,42)
    for z,r in ((.038,.14),(.11,.153),(.156,.067),(.226,.116),(.254,.125),(.282,.12)):ring(Z*z,r,.009,9,32)
    post(Z*.145,.046,.074,11,True,26)
    post(Z*.218,.112,.056,15,True,36)
    for j in range(4):
        p=radial(j*tau/4+.739)
        tube([p*.177,p*.185+Z*.032,p*.121+Z*.117],.012,9,9)
        tube([p*.136+Z*.085,p*.143+Z*.144,p*.145+Z*.281,p*.123+Z*.298,p*.079+Z*.299],.011,11,9)
    oval(P(0,0),[(.304,.113),(.321,.152),(.348,.169),(.442,.15),(.472,.103),(.474,.088)],2,1,38)
    ring(Z*.47,.108,.012,7,37)
    tube([P(-.107,0,.349),P(-.188,0,.397),P(-.204,0,.474),P(-.251,0,.489)],[.051,.037,.032,.028],7,16)
    post(Z*.481,.039,.019,7,False,24)
    orb(Z*.517,(.041,.041,.031),1,16)
    tube([P(0,.192*cos(i*pi/28),.396+.239*sin(i*pi/28)) for i in range(29)],.014,9,11)
    for s in (-1,1):
        disc(P(0,s*.158,.397),[(-.043,.028),(.043,.028)],7,20)

def hawser():
    # Metre-long braid. Carry the strands to both rolled ferrules.
    post(P(0,0),.014,1,12,True,12)
    for j in range(3):
        tube([radial(tau*(j/3+i/10))*.011+Z*(i/110) for i in range(111)],.008,12 if j else 1,7)
    for z in (.018,.946):
        post(Z*z,.022,.039,7,True,16)
        for d in (.002,.031):ring(Z*(z+d),.02,.004,9,18)

def build_caldera():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Rim',crater,P(0,0)),('Bothy',outpost,P(9,0)),
            ('Funnel',funnel,P(7,4)),('Flask',flask,P(9,2)),('Pulley',pulley,P(10,2)),
            ('Stove',stove,P(10,3)),('Hawser',hawser,P(10,4)),
            ('Fold',fold,P(-13,0)),('Needle',needles,P(-13,-8)),('Grove',grove,P(0,-10))]:
        random.seed('caldera-'+name)
        lanterns.clear()
        export('MarineCaldera'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Caldera.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
