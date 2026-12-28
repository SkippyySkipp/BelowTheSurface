"""Morrow Cut. A weighted atmospheric suit and a siphon living inside the salt karst.
Metres. +Y runs along the swim path. The mouth is at -4.6 and the escape is at +4.6.
"""
from gannet import *
from soundings import ring

def clothing():
    # The folded hips rest on the heels. Leave the limbs asymmetrical and slack.
    torso=[]
    for h,w,d,lean in [(.12,.161,.112,0),(.176,.222,.173,0),(.25,.24,.169,0),(.35,.207,.137,-.022),
                        (.411,.198,.168,-.063),(.451,.214,.143,-.073),(.536,.226,.15,-.085),
                        (.654,.263,.164,-.119),(.731,.243,.129,-.144),(.786,.151,.092,-.137)]:
        torso.append([P(w*cos(tau*k/32)+.049*h,d*sin(tau*k/32)+lean,h+.009*sin(5*tau*k/32+h*23)) for k in range(32)])
    sweep(torso,2,True,True)
    for rings in (torso[2],torso[4],torso[7]):
        tube(rings+[rings[0]],.008,11,7)
    for s in (-1,1):
        # Weighted soles with welt, toe plate, gaiter seam and rusted buckles.
        a=P(.174*s,-.084,.19)
        b=P(.314*s,-.451,.337 if s==1 else .233)
        c=P(.361*s,-.824 if s==1 else -.885,.109)
        tube([a,a.lerp(b,.21),a.lerp(b,.48),a.lerp(b,.71),b,b.lerp(c,.28),b.lerp(c,.52),b.lerp(c,.74),c],
            [.125,.144,.136,.108,.126,.116,.124,.095,.077],2,18,True,.054)
        for fraction in (.11,.34,.61,.71,.76):
            tube([b.lerp(c,fraction),b.lerp(c,fraction+.044)],.126 if fraction<.5 else .105,9 if fraction==.61 else 11,16)
        v=P(.21*s,-.94,.14).normalized()
        tube([c-v*.126-Z*.017,c-v*.088,c,c+v*.139,c+v*.18,c+v*.204],
            [(.06,.065),(.081,.086),(.086,.097),(.094,.068),(.078,.051),(.051,.026)],11,20,True)
        tube([c-Z*.071+v*h for h in (-.126,-.11,.025,.161,.186)],
             [(.059,.019),(.093,.03),(.103,.031),(.099,.029),(.064,.016)],9,18)
        for i in range(5):
            q=c+v*(.061*i-.083)-Z*.098
            tube([q-X*.064,q,q+X*.064],[.012,.017,.012],11,8)
        # Slumped rubber gloves, individual fingers bent over the outer knee.
        shoulder=P(.221*s+.033,-.135,.68)
        elbow=P(.371*s,-.103,.374 if s>0 else .288)
        wrist=P(.429*s,-.393,.328 if s>0 else .156)
        tube([shoulder,shoulder.lerp(elbow,.11),shoulder.lerp(elbow,.39),shoulder.lerp(elbow,.61),
            shoulder.lerp(elbow,.84),elbow,elbow.lerp(wrist,.25),elbow.lerp(wrist,.57),elbow.lerp(wrist,.8),wrist],
            [.094,.108,.093,.107,.087,.098,.086,.09,.069,.054],2,20,True,.052)
        for k in (.23,.29,.51):
            q=shoulder.lerp(elbow,k)
            tube([q,shoulder.lerp(elbow,k+.044)],.11,9 if k==.23 else 11,19)
        for k in (.65,.73,.88):
            tube([elbow.lerp(wrist,k),elbow.lerp(wrist,k+.06)],.084,7 if k==.88 else 11,16)
        palm=wrist+P(s*.022,-.085,-.038)
        tube([wrist+Y*.041,wrist,palm,palm-Y*.039-Z*.016],[.058,.057,(.058,.031),(.052,.025)],11,15,True)
        for k in range(4):
            p=palm+X*(k-1.5)*.025-Y*.031-Z*.011
            end=p+P(-s*.012,-.073-.018*cos(k*4),-.057)
            tube([p,p-Y*.039-Z*.018,end+Z*.016,end],[.016,.015,.012,.006],11,9)
        tube([palm+X*s*.039,palm+P(s*.067,-.017,-.031),palm+P(s*.062,-.059,-.034)],
            [.022,.019,.011],11,11)
        for n in range(3):
            q=shoulder.lerp(P(.139*s,-.259,.431),n*.31)+Y*-.066
            tube([q,q-Z*.063+P(-.015*s,-.018,0)],.024,1,11)
        # Hose pack behind the back, two webbing straps.
        q=P(.104*s,.151,.211)
        tube([q+Z*h for h in (0,.047,.508,.559,.579)],[.062,.093,.089,.062,.033],9,24,True)
        for h in (.078,.367):
            ring(q+Z*h,.091,.011,11,23)
    for i in range(7):
        q=torso[3][(i*2+18)%32]
        tube([q+Z*.047,q-Z*.052],(.04,.03),9,10)
    for i in range(3):
        beam(P(-.105,-.265,.47+i*.053),P(.142,-.265,.47+i*.053),.044,.041,9,False)
    tube([P(0,-.144,.713),P(0,-.144,.746),P(0,-.144,.797)],[.266,.237,.195],9,36,True)
    ring(P(0,-.144,.774),.213,.022,7)

def hood():
    # Copper dome with double gaskets, protected face port, purge taps and lugs.
    p=Z*.142
    tubes=[p+Z*h for h in (-.131,-.103,-.044,.065,.129,.166,.194,.211)]
    tube(tubes,[.16,.198,.219,.217,.171,.133,.081,.028],9,44,True)
    ring(p-Z*.101,.196,.018,7)
    for side in (-1,1):
        q=p+X*side*.18
        tube([q+X*side*h for h in (0,.034,.052,.071)],[.085,.104,.097,.071],7,23)
        tube([q+X*side*.069,q+X*side*.078],.073,11,23)
        for h in (-.041,0,.041):
            tube([q+P(.082*side,-.061,h),q+P(.084*side,.062,h)],.007,9,8)
        post(q+Z*.124,.029,.047,7,True,15)
        hoop(q+Z*.179,Y*.032,Z*.037,.009,9,19)
    port=p-Y*.19
    turning(port,[(-.041,.145),(-.058,.163),(-.048,.189),(-.026,.193),(.064,.179),(.042,.149)],7,52,True)
    disc(port,[(-.081,.041),(-.073,.113),(-.059,.15),(-.048,.159)],3,56,True)
    rail(port-Y*.066,.153,.009,11,45)
    for i in range(14):
        d=spoke(tau*i/14)
        lug(port+d*.173-Y*.047,.012,9)
    for s in (-1,1):
        tube([port+X*s*.104+Z*h-Y*(.089-h*h) for h in (-.117,-.052,0,.052,.117)],.008,9,10)

def hose():
    pts=[]
    for j in range(42):
        t=j/41
        pts.append(P(.19*sin(pi*t)*2+.079*t,.217*sin(t*5.29)+.16*t,.11*sin(t*5.7)-.54*t))
    tube(pts,.023,11,12,True)
    for i in range(0,41,2):
        tube([pts[i],pts[i].lerp(pts[i+1],.59)],.027,9 if i%10==0 else 2,10)
    tube([pts[-3],pts[-1],pts[-1]-Z*.031],[.026,.044,.031],7,17)

def coast():
    for k in range(7):
        y=(k-3)*1.42
        for s in (-1,1):
            h=4.12+.57*sin(k*7+s)
            basalt(P(3.18*s,y,-1.08),1.38+.17*sin(k),1.12,h,9*k+s,4 if k%2 else 13)
            basalt(P(2.89*s,y,2.33),1.79,1.24,1.57+.13*sin(k),k,4)
            basalt(P(4.4*s,y+.17,-1.22),1.46,1.81,h*.82,k*8,13)
            for j in range(3):
                p=P(2.36*s,y+.267*j,2.24-.41*j)
                basalt(p,.56,.73,.32,j,4,False)
        basalt(P(.69*sin(k*3),y,3.28),3.86,1.33,1.72+.13*cos(k),k,13)
        basalt(P(-.62,y,4.19),2.59,1.3,1.5+.54*cos(k*7.1),k,4,False)
    for s in (-1,1):
        for k in range(5):
            p=P((1.96+k*.54)*s,-4.99-.52*sin(k*5),-.96)
            basalt(p,.72,.84,1.51+.5*cos(k*3),k)
            for j in (0,1):
                q=p+P(.12,-.12+j*.28,1.31)
                tube([q-Z*.39,q,q+P(-.36*s,.11,.64+.18*cos(k*8))],[.164,.124,.012],8,11)

def rib():
    # Paired baleen plates around an empty throat. All tissue stays beyond the swim capsule.
    for s in (-1,1):
        arc=[]
        for j in range(23):
            a=-.68+j*.102
            arc.append(P(s*2.22*cos(a),.067*sin(a*5),1.32+1.84*sin(a)))
        tube(arc,[.181+.031*cos(k*.82) for k in range(23)],6,15,True,.056)
        for j in range(6):
            p=arc[8+j*2]
            d=P(-s*.13,.08,-.31)
            tube([p,p+d*.54,p+d],[.136,.091,.014],10,12)
        for j in range(14):
            p=arc[j+2]
            q=arc[j+3]
            tube([p-Y*.136,q-Y*.186],.027,9,9)
            if j%3==0:orb(q-Y*.18,.044,8,9)

def lung():
    for s in (-1,1):
        for k in range(8):
            y=-3.7+1.029*k
            q=P(s*(1.89+.09*sin(k*33)),y,.83)
            rings=[]
            for j in range(15):
                a=pi*(j/14-.5)*.973
                centre=q+Z*(1.73*sin(a))+P(-s*.33*max(0,sin(a)),.093*cos(5*a+k))
                rings.append([centre+P(.461*cos(a)*cos(tau*m/17),.72*cos(a)*sin(tau*m/17)) for m in range(17)])
            sweep(rings,6,True,True)
            for j in range(3):
                points=[r[(7+j if s==1 else 1+j)%17]-X*.016*s for r in rings]
                tube(points,.017,8,7)

def eye():
    # Lacquer-black pupil under an amber iris. The socket faces the near end (-Y).
    p=P(0,0)
    disc(p,[(-.093,.023),(-.087,.054),(-.068,.089),(-.031,.121),(0,.129),(.064,.109),(.089,.057)],10,36,True)
    disc(p,[(-.111,.017),(-.106,.041),(-.089,.068),(-.076,.084)],7,33)
    disc(p,[(-.123,.011),(-.118,.031),(-.105,.042)],3,36)
    rail(p-Y*.081,.079,.008,9,34)
    for k in range(28):
        d=spoke(k*tau/28)
        tube([p+d*.038-Y*.107,p+d*.072-Y*.091],[.003,.0014],1 if k%3 else 6,5)
    orb(p-Y*.123+P(-.017,0,.023),.0081,10,9)

def socket():
    turning(P(0,0),[(-.077,.127),(-.041,.164),(.036,.182),(.104,.137),(.076,.093),(-.032,.116)],6,36,True)
    rail(-Y*.065,.14,.016,9,38)
    for i in range(15):
        d=spoke(tau*i/15)
        q=P(0,0)+d*.161
        v=d*(.092+.038*cos(5*i))
        tube([q,q+v*.6+Y*.04,q+v+Y*.132],[.026,.021,.007],8,8)

def camera():
    # Rounded pressure shell, face seals, shutter and rewind. All axes use
    # millimetre clearances. Recess the controls into metal rather than letting
    # the two stems balance over a gap when seen from the deck.
    p=P(0,0)
    def case(profile,w,h,radius,material,solid):
        loops=[]
        for y,inset in profile:
            corners=[]
            for j,(sx,sz) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
                for i in range(7):
                    a=(j+i/6)*pi/2
                    corners.append(P(sx*(w-radius)+(radius-inset)*cos(a),y,
                                     sz*(h-radius)+(radius-inset)*sin(a)))
            loops.append(corners)
        sweep(loops,material,solid,True)
    case([(-.084,.014),(-.082,.007),(-.076,.002),(-.069,0),
          (.058,0),(.074,.004),(.082,.013)],.195,.111,.043,2,True)
    case([(-.089,.007),(-.087,.002),(-.081,0),(-.076,.003)],.191,.112,.041,11,True)
    case([(.041,.004),(.044,0),(.053,0),(.056,.004)],.197,.113,.044,9,False)
    for k in (-1,1):
        railX=k*.164
        tube([P(railX,-.078,-.101),P(railX,-.092,-.083),P(railX,-.097,-.06),
              P(railX,-.097,.061),P(railX,-.09,.084),P(railX,-.078,.098)],
             [.014,.022,.022,.022,.021,.014],9,16,True)
        # Small leather ribs on the grips, recessed flathead fasteners.
        for j in range(-3,4):
            ring(P(railX,-.097,j*.014),.022,.0018,11,16)
        for side in (-1,1):
            q=P(railX,-.107,side*.074)
            lug(q,.008,7)
            beam(q-P(.005,.006,.002),q+P(.005,-.006,.002),.0018,.0018,11,False)
        q=X*.122*k
        tube([q+Z*z for z in (.098,.11,.115,.121,.124,.128)],
             [.031,.034,.035,.032,.024,.023],11,24,True)
        ring(q+Z*.117,.033,.002,7,24)
        # A knurled collar and a smaller enamel shutter on the opposite side.
        r=.032 if k<0 else .024
        tube([q+Z*z for z in (.122,.126,.138,.144,.148)],
             [r*.73,r,r,r*.92,r*.76],9,28)
        for j in range(16):
            t=q+P(cos(tau*j/16)*r,sin(tau*j/16)*r,.126)
            post(t,.00145,.012,7,False,6)
        post(q+Z*.145,r*.67,.006,11 if k<0 else 7,False,24)
        post(P(.141*k,.003,-.122),.026,.018,11,True,18)
    # Recessed front element, three eccentric fractures following the dome.
    disc(p,[(-.166,.089),(-.141,.109),(-.077,.109),(-.071,.104)],11,40,True)
    for j in range(4):rail(-Y*(.089+j*.021),.107,.006,7 if j%2 else 9,44)
    disc(p,[(-.2,.009),(-.197,.033),(-.187,.059),(-.176,.074),(-.162,.091)],3,48)
    rail(-.163*Y,.097,.008,7,44)
    def fracture(points):
        curve=[]
        for x,z in points:
            r=math.hypot(x,z)
            for a,b,ya,yb in [(0,.033,.201,.198),(.033,.059,.198,.188),
                              (.059,.074,.188,.177),(.074,.091,.177,.163)]:
                if r<=b:
                    curve.append(P(x,-ya+(ya-yb)*(r-a)/(b-a),z))
                    break
        assert len(curve)==len(points)
        tube(curve,[.0017-.0012*j/(len(curve)-1) for j in range(len(curve))],10,6)
    fracture([(.057,.067),(.05,.054),(.047,.037),(.037,.031),(.031,.011),
              (.013,.003),(-.012,-.022),(-.025,-.027),(-.039,-.05)])
    fracture([(.047,.037),(.062,.027),(.064,.013),(.079,.002)])
    fracture([(.037,.031),(.014,.034),(-.007,.029),(-.014,.035),(-.029,.036)])
    fracture([(.031,.011),(.033,-.014),(.026,-.023),(.027,-.032)])
    # Flexible closed wrist cord around a bolted eye. The lower loop hangs
    # below the ferrule and the two strands carry a short serving of twine.
    eye=P(.196,.019,.028)
    beam(eye-X*.015,eye+X*.016,.032,.046,9,False)
    rail(eye+X*.022,.019,.0052,7,24)
    q=eye+X*.035
    path=[q+X*(.002+.127*sin(a)+.013*sin(3*a))+Y*(.039*sin(a*2)+.011*sin(4*a))
          +Z*(.027*sin(a*2)-.071*sin(a)**3) for a in [pi*j/42 for j in range(43)]]
    path[0]=q-P(.006,.014,0)
    path[-1]=q+P(.001,.013,.002)
    tube(path,.0064,1,10)
    tube([path[-1],q+P(-.011,.016,0),q+P(-.013,0,0),q+P(-.011,-.016,0),path[0]],.0064,1,9)
    for j in range(4):
        tube([q+X*(.013+j*.004)+Y*.021*cos(tau*k/20)+Z*.013*sin(tau*k/20) for k in range(21)],.0023,9,7)
    lug(-X*.139-Y*.095+Z*.052,.012,15)

def build_morrow():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Suit',clothing,P(0,-7)),('Hood',hood,P(.038,-7.17,.767)),('Hose',hose,P(.26,-7.13,.94)),('Cut',coast,P(0,0)),('Lung',lung,P(0,0)),('Rib',rib,P(0,0)),('Eye',eye,P(1,-7)),('Socket',socket,P(1,-7)),('Camera',camera,P(-1,-7,.35))]:
        random.seed('morrow-'+name)
        lanterns.clear()
        export('MarineMorrow'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Morrow.blend')
    target=Path(os.environ.get('BTS_HAVEN_SOURCE',file.parent)).resolve()/file.name
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(target),compress=True,relative_remap=False)
