"""The pilgrim market. Hexapod chassis, hydraulic articulations, soft-sole shoes, windlass and scalloped canopies."""
from soundings import *
from veranda import spar,lantern

def base():
    for h,r,d,c in ((-.61,2.43,.32,11),(-.42,2.74,.19,2),(-.281,2.853,.221,9),(-.099,2.774,.116,1)):
        rows=[]
        for z,w in ((0,.986),(.14,1),(.81,1),(1,.982)):
            rows.append([P(r*w*cos(tau*i/84),r*w*1.38*sin(tau*i/84),h+z*d) for i in range(84)])
        sweep(rows,c)
    for j in range(3):
        t=[P(2.841*cos(tau*i/84),3.92*sin(tau*i/84),-.188+.084*j) for i in range(85)]
        tube(t,.028,7,9)
    for k in range(24):
        a=tau*k/24
        q=P(2.678*cos(a),3.694*sin(a),0)
        if k!=6:
            post(q,.039,.524,9,True,11)
            orb(q+Z*.533,.066,7,12)
        if k%12 not in (5,6):
            for j in range(2):
                path=[P(2.678*cos(a+tau*i/192),3.694*sin(a+tau*i/192),.27+.187*j-.027*sin(pi*i/8)) for i in range(9)]
                tube(path,.022,9,9)
        for z in (-.136,-.228):orb(P(2.834*cos(a),3.915*sin(a),z),.044,10,10)
    for s in (-1,1):
        for i in range(3):
            q=P(s*(2.312 if i==1 else 1.896),(i-1)*2.413,-.316)
            tube([q-X*s*.41,q,q+X*s*.336],[.217,.342,.313],2,18,True)
            orb(q+X*s*.336,.22,9,17)
    # Scribed deck follows the elliptical beam. Round the edge with
    # the same eight-sided timber section used on the lodge veranda.
    for row in range(-19,20):
        y=.188*row
        beam=2.687*math.sqrt(max(.001,1-((abs(y)+.092)/3.754)**2))
        joint=beam*(.281*((row+22)%3-1))
        for lo,hi in ((-beam,joint-.003),(joint+.003,beam)):
            spar([P(lo,y,.003),P(hi,y,.003)],.184,.047,1,True)
            for x in (lo+.043,hi-.043):post(P(x,y,.021),.009,.007,9,False,8)
    for i in range(7):
        p=Y*(i-3)*.276
        spar([p-X*.71+Z*.026,p+X*.71+Z*.026],.267,.049,1,True)
        for side in (-1,1):post(p+X*.61*side,.024,.061,7,False,9)

def joint():
    for s in (-1,1):
        p=Y*.138*s
        disc(p,[(-.061,.244),(-.043,.271),(.043,.271),(.061,.244)],9,36,True)
        rail(p+Y*.071*s,.219,.023,7,32)
        for j in range(8):orb(p+spoke(tau*j/8)*.179+Y*.072*s,.026,11,9)
    disc(P(0,0),[(-.263,.119),(-.224,.159),(.224,.159),(.263,.119)],2,28,True)
    lug(-Y*.266,.081,7)

def upper():
    joint()
    for side in (-1,1):
        p=Y*side*.138
        tube([p+Z*.075,p+Z*.297,p+Z*1.138,p+Z*1.832,p+Z*2.042],[.091,.155,.11,.149,.086],2,17,True)
        tube([p+X*.127+Z*.174,p+X*.128+Z*.481,p+X*.108+Z*1.613,p+X*.16+Z*1.955],.028,7,9)
        for j in range(5):ring(p+Z*(.304+.064*j),.154-.003*j,.014,9,20)
    for j in range(4):
        a=Z*(.581+.224*j)
        tube([a-Y*.157,a+Y*.157+Z*.135],.034,9,10)
    post(-X*.202+Z*.239,.091,1.116,11,True,20)
    post(-X*.202+Z*1.233,.059,.724,10,True,18)
    for z in (.291,1.278,1.315):ring(-X*.202+Z*z,.091,.014,7)
def lower():
    joint()
    for j in range(7):
        a=tau*j/7
        u=P(cos(a),sin(a))
        tube([u*.163+Z*.154,u*.127+Z*.42,u*.117+Z*1.02,u*.148+Z*1.41],[.019,.032,.021,.026],7,8)
    for z,r,h,c in ((0,.142,1.361,9),(.282,.216,.117,2),(.991,.189,.111,2),(1.269,.204,.24,2),(1.427,.117,.781,10),(1.98,.142,.187,11)):
        post(Z*z,r,h,c,True,21)
        ring(Z*(z+h),r,.019,7,26)
def sole():
    for z,r,h,c in ((-.221,.44,.064,11),(-.168,.467,.086,2),(-.092,.362,.116,9)):
        post(Z*z,r,h,c,True,32)
        ring(Z*(z+h),r,.021,7,37)
    orb(Z*.037,.226,11,23)
    for i in range(8):
        u=P(cos(tau*i/8),sin(tau*i/8))
        tube([u*.216,u*.411-Z*.041,u*.573-Z*.164,u*.606-Z*.237],[.063,.093,.081,.023],9,10)
        orb(u*.309+Z*.023,.043,7,9)
def stall():
    for s in (-1,1):
        for j in (-1,1):
            p=P(s*.652,j*.419)
            post(p,.039,1.431,9,True,12)
            for z in (.08,.73,1.211,1.369):ring(p+Z*z,.048,.014,7,14)
        spar([P(.652*s,-.423,1.34),P(.652*s,0,1.657),P(.652*s,.423,1.34)],.056,.063,1,True)
    for j in range(6):
        spar([P(-.72,-.39+.156*j,.678),P(.72,-.39+.156*j,.678)],.153,.074,1,True)
    for k in range(3):
        q=P((k-1)*.361,0,.724)
        post(q,.134,.071,9,True,24)
        ring(q+Z*.071,.136,.012,7,21)
        for j in range(5):orb(q+Z*.081+P(cos(tau*j/5)*.079,sin(tau*j/5)*.079),(.066,.062,.059),6+k,12)
def awning():
    def roof(u,v):
        return P((u-.5)*1.632,v*.581,.316*(1-abs(v))-.082*sin(pi*abs(v))+.033*sin(pi*u))
    for j in range(9):
        rows=[]
        for k in range(7):
            u=(j+k/6)/9
            path=[roof(u,i/9) for i in range(-9,10)]
            for s in (-1,1):path.insert(0 if s<0 else len(path),roof(u,s)+Y*s*.029-Z*(.082+.066*sin(pi*k/6)))
            rows.append(path+[p+Y*p.y*.014+Z*.011 for p in reversed(path)])
        sweep(rows,10 if j%2 else 6)
        tube([roof(j/9,i/9)+Z*.009 for i in range(-9,10)],.008,7,8)
    tube([roof(0,0),roof(1,0)],.025,9,10)
def pilot():
    post(P(0,0),.693,.241,9,True,36)
    post(Z*.173,.614,1.15,2,True,32)
    for j in range(12):
        a=tau*j/12
        u=P(cos(a),sin(a))
        p=Z*.773+u*.634
        orb(p,(.115,.115,.255),15,18)
        for band in (-.159,0,.159):
            ring(p+Z*band,.118*math.sqrt(1-(band/.255)**2),.011,9,23)
        tangent=P(-u.y,u.x)
        for s in (-1,1):
            path=[p+Z*(.26*math.sin(j*pi/20))+(u*.096+tangent*.072*s)*math.cos(j*pi/20) for j in range(-10,11)]
            tube(path,.008,7,8)
        for end in (-1,1):
            post(p+Z*(end*.241-.052),.072,.104,9,True,16)
            ring(p+Z*(end*.211),.074,.012,7,22)
        post(u*.666+Z*.318,.025,.943,7,False,12)
    for z in (.353,1.189,1.319):ring(Z*z,.717,.047,9)
    rows=[]
    for z,r in ((1.316,.781),(1.371,.776),(1.439,.61),(1.711,.27),(1.887,.061)):
        rows.append([P(r*cos(i*tau/42),r*sin(i*tau/42),z) for i in range(42)])
    sweep(rows,8)
    orb(Z*1.915,.087,7,15)
    post(Z*1.856,.021,.886,9,True,12)
    for j in range(3):orb(Z*(2.38+.136*j),.054,10,12)

def leaf():
    # Hinge sits on the fore stanchion. Turn the second leaf around Z.
    for level in (.136,.344,.431):
        tube([P(x*.673,0,level+.082*x*x) for x in (0,.15,.31,.5,.66,.81,1)],.017 if level<.4 else .025,9 if level<.4 else 7,12,True)
    for i in range(4):
        x=i*.145+.121
        post(P(x,0,.138+.177*x*x),.011,.293,2,True,10)
        for s in (-1,1):
            path=[P(x+.057*s*sin(tau*j/18),0,.241+.092*cos(tau*j/18)+.177*x*x) for j in range(10)]
            tube(path,.007,7,8)
    for z in (.111,.367):
        post(Z*z,.054,.068,9,True,18)
        for i in range(2):ring(Z*(z+.054*i),.055,.009,7,23)
    p=X*.661
    post(p+Z*.136,.023,.431,2,True,12)
    orb(p+Z*.579,.037,7,16)
    # Twin clamshell escutcheons and a sealed enamel boss.
    q=P(.336,0,.301)
    disc(q,[(-.036,.063),(-.028,.098),(.028,.098),(.036,.063)],8,32,True)
    for side in (-1,1):
        rail(q+Y*.034*side,.081,.009,7,32)
        orb(q+Y*.031*side,.039,15,16)
        for j in range(9):orb(q+spoke(j*tau/9)*.062+Y*.038*side,.008,7,8)

def binnacle():
    # Turned ship telegraph. Stops correspond to three usable channels.
    for h,r,d,c in ((.018,.214,.037,2),(.054,.172,.042,9),(.083,.119,.314,1),
            (.374,.163,.018,7),(.393,.188,.036,9),(.423,.091,.105,2)):
        post(Z*h,r,d,c,True,40)
        ring(Z*(h+d-.007),r,.008,7,42)
    for k in range(12):
        axis=direction(k,12)
        tube([axis*.111+Z*h for h in (.091,.122,.334,.37)],[.014,.009,.009,.014],9,8)
        post(axis*.187+Z*.051,.012,.016,7,False,6)
    q=Z*.645
    disc(q,[(-.124,.194),(-.109,.237),(-.061,.247),(.078,.247),(.105,.213),(.126,.161)],9,64,True)
    for i in range(3):rail(q+Y*(.078-.031*i),.246,.008,7)
    for side in (-1,1):
        disc(q+Y*.125*side,[(-.009,.216),(.009,.216)],11,56,True)
        rail(q+Y*.135*side,.216,.012,7)
        for i in range(33):
            a=(i-16)*pi/32
            axis=spoke(a)
            tube([q+axis*r+Y*.138*side for r in (.182 if i%4 else .163,.198)],.004 if i%4 else .005,10,8)
        for a in (-pi/4,0,pi/4):
            pin=q+spoke(a)*.122+Y*.139*side
            orb(pin,.018,15,12)
            rail(pin,.027,.004,7,18)
        for i in (-1,1):
            lug(q+P(i*.094,.142*side,-.091),.011)
    for s in (-1,1):
        tube([P(x*s,0,.593) for x in (.216,.271,.281,.312)],[.043,.037,.075,.057],7,20,True)
        p=X*.326*s+Z*.593
        rail2=[p+P(0,.117*sin(tau*i/36),.117*cos(tau*i/36)) for i in range(37)]
        tube(rail2,.014,1,12)
        for k in range(6):
            d=P(0,.117*sin(tau*k/6),.117*cos(tau*k/6))
            tube([p,p+d,p+d*1.28],[.012,.007,.012],9,9)
            orb(p+d*1.28,.014,7,10)

def hand():
    for side in (-1,1):
        p=Y*.157*side
        disc(p,[(-.014,.033),(.013,.033)],7,24,True)
        orb(p+Y*.016*side,.016,6,12)
        tube([p+Z*h for h in (-.086,-.046,0,.099,.149)],[.022,.015,.012,.009,.002],7,10,True)
        orb(p-Z*.07+Y*.01*side,.013,9,12)

def bellhouse():
    # Riveted bronze bell supported by a bifurcated oak fork.
    post(Z*.02,.173,.053,9,True,24)
    for s in (-1,1):
        spar([P(x*s,0,h) for x,h in ((.107,.033),(.166,.241),(.164,.518),(.122,.634),(.052,.702),(.0,.719))],.061,.054,1,True)
        for j in range(3):
            ring(P(.164*s,0,.294+.067*j),.043,.007,7,14)
    p=Z*.504
    tube([p+Z*h for h in (-.181,-.157,-.114,.015,.073,.094)],[.127,.131,.093,.069,.043,.021],9,32,True)
    for z,r in ((-.174,.132),(-.121,.097),(.021,.069)):ring(p+Z*z,r,.007,7,28)
    rail(p+Z*.125,.031,.009,7,20)
    tube([P(-.157,0,.628),P(.157,0,.628)],.012,9,12)
    orb(p-Z*.183,.034,11,15)
    tube([p-Z*.204,p-Z*.246,p+P(0,.016,-.311)],.008,12,8)
    orb(p+P(0,.016,-.311),.018,7,10)

def build_trestle():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Crown',base,P(0,0)),('Thigh',upper,P(3.9,0)),('Ram',lower,P(4.7,0)),('Foot',sole,P(5.74,0)),('Stall',stall,P(1.41,0)),('Cover',awning,P(1.41,0,1.359)),('Pilot',pilot,P(0,1.23)),
            ('Leaf',leaf,P(7.2,0)),('Binnacle',binnacle,P(8.62,0)),('Hand',hand,P(8.62,0,.645)),
            ('Bellhouse',bellhouse,P(9.49,0))]:
        random.seed('trestle-'+name)
        lanterns.clear()
        export('MarineTrestle'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Trestle.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
