"""Gannet Cut. Five metre mine sets, positive Y runs along the line."""
from tidevault import *

def basalt(p,rx,ry,h,seed,c=4,solid=True):
    # Folded shale. A slow twist ties the facets on adjacent shelves together.
    rings=[]
    for z,r in ((0,.63),(.11,.89),(.23,.96),(.61,1),(.87,.85),(.98,.65),(1,.35)):
        ring=[]
        for j in range(18):
            t=tau*j/18
            a=t+.17*z
            k=r*(1+.045*sin(6*t+seed)+.056*cos(t*3+.68*z+seed))
            ring.append(p+P(rx*(k*cos(a)+.14*z),ry*k*sin(a),h*(z+.026*sin(2*t+seed)+.036*cos(t+z))))
        rings.append(ring)
    sweep(rings,c,solid,True)

def base(junction=False):
    # Closed collision skin. The flat central well stays clear for the paired swim lanes.
    beam(P(0,-2.51,-1.79),P(0,2.51,-1.79),5.52,3.52,4,True)
    for j in range(8):
        y=(j+.5)*.625-2.5
        beam(P(-1.16,y,.006),P(1.16,y+.02*sin(j),.006),.168,.113,j%2,False,.039)
        for s in (-1,1):
            if not junction:
                p=P(s*1.57,y,.071)
                basalt(p-Z*.211,.29+.08*cos(j),.52,.32+.1*sin(j),j,4,False)
            post(P(s*.717,y,.067),.026,.044,9,False,7)
    # Rolled head and shoe, oxide-stained web, fishplates and square-headed spikes.
    for s in (-1,1):
        for z,w,h,c in [(.072,.137,.042,11),(.132,.044,.092,9),(.185,.09,.043,7)]:
            beam(P(.62*s,-2.5,z),P(.62*s,2.5,z),w,h,c,False)
        if junction:continue
        for v in (-1,1):
            p=P(s*.643,v*2.11,.126)
            beam(p-Y*.214,p+Y*.214,.018,.074,9,False)
            for k in range(3):
                tube([p+Y*(k-1)*.13,p+Y*(k-1)*.13+X*.034*s],.022,7,7)

def cover():
    for i in range(5):
        y=(i-2)*1.17
        p=P(.16*sin(i*1.9),y,3.7+.08*cos(i*2.4))
        basalt(p,3.76,.99,1.73+.15*cos(i),i,13 if i%3==1 else 4)
        basalt(p+P(.27*cos(i),0,1.27),2.87,.86,.85+.23*sin(i),i+.61,4)
    for k in range(9):
        p=P(R(-1.65,1.65),R(-2.43,2.43),4.08)
        tube([p,p-Z*.37,p-Z*R(.49,.75)],[.27,.129,.017],13,11,False,.08)

def support(y):
    for s in (-1,1):
        p=P(1.93*s,y,0)
        beam(p-Z*.11,p-X*s*.15+Z*3.45,.263,.248,0,True,.03,Y)
        beam(p+Z*2.12,P(.91*s,y,3.51),.184,.198,1,True,.05,Y)
        for z in (.34,2.41,3.08):
            a=p+Z*z-X*.043*z*s
            beam(a-Z*.075,a+Z*.075,.28,.284,11,False,0,Y)
            lug(a-Y*.141,.049,7)
            lug(a+Y*.155,.045,9)
        for j in range(3):
            a=p+Z*(.98+j*.041)-X*.041*s
            hoop(a,X*.177,Y*.161,.023,9,16)
    beam(P(-2.28,y,3.512),P(2.28,y,3.512),.31,.29,0,True,.1)
    for s in (-1,1):
        a=P(s*1.87,y,3.512)
        beam(a-X*.073,a+X*.073,.33,.31,11,False)
        lug(a-Y*.17,.053,7)

def gallery():
    base()
    cover()
    for s in (-1,1):
        for j in range(4):
            y=(j-1.5)*1.37
            for k in range(4):
                p=P(s*(3.42+.17*cos(j+2*k)),y+.12*sin(k+j),-1.17+1.43*k)
                basalt(p,1.46+.18*sin(j+k),1.24,1.96,j+s+k,13 if (j+k)%3==1 else 4)
        for k in range(2):
            c=9 if k==0 else 11
            a=P(s*1.835,0,.57+k*.198)
            tube([a-Y*2.5,a+Y*2.5],.071,c,16)
            for j in (-1,0,1):
                p=a+Y*(j*1.66)
                disc(p,[(-.071,.075),(-.051,.089),(.049,.089),(.071,.075)],7,15)
        for i in range(2):
            path=[P(s*(1.22+i*.209),j*.25,3.37-.25*abs(sin((j+5)*pi/10))) for j in range(-10,11)]
            tube(path,.029,11 if i else 9,10)
    support(-1.25);support(1.25)

def junction():
    base(True)
    cover()
    # Branch set crosses the main track under a stone lintel.
    for s in (-1,1):
        for side in (-1,1):
            for z,w,h,c in [(.072,.137,.042,11),(.132,.044,.092,9),(.185,.09,.043,7)]:
                beam(P(side*2.5,.62*s,z),P(side*.732,.62*s,z),w,h,c,False)
            for k in range(3):
                x=side*(1.01+.62*k)
                beam(P(x,.2*s,.015),P(x,1.13*s,.015),.16,.111,k%2,False,.02)
                post(P(x,.717*s,.071),.026,.044,9,False,7)
        for j in range(4):
            x=s*(2.15+.224*sin(j))
            basalt(P(x,2.4,1.26*j-.74),.72,.89,1.75,j,13 if j==1 else 4)
    # The coupler rod ties the brake handwheel back into the collapsed timber set.
    disc(P(0,1.421,1.32),[(-.101,.072),(-.034,.135),(.27,.139),(.64,.064),(.77,.067)],11,25)
    for depth in (1.48,1.66):rail(P(0,depth,1.32),.138,.023,7,27)
    # A flush horizontal turntable.
    post(P(0,0,.076),.941,.16,11,False,40)
    hoop(P(0,0,.233),X*.872,Y*.872,.023,7,40)
    for k in range(14):
        p=P(.81*sin(k*tau/14),.81*cos(k*tau/14),.237)
        post(p,.037,.019,9,False,7)

def cavein():
    for i in range(5):
        x=(i-2)*1.16
        for j in range(5):
            basalt(P(x,.21+.31*sin(j+i),j*1.17-1.01),1.23,1.15,1.67,.7*j+i,13 if j%3==2 else 4)
    for i in range(15):
        p=P(R(-2,2),-1.16,.04)
        basalt(p-Z*.28,R(.4,.86),R(.34,.72),R(.49,1.42),i,4,False)
    beam(P(-2.19,-1.22,2.61),P(1.49,-1.41,.32),.28,.23,0,False,.145)
    beam(P(-1.9,-1.28,.28),P(.66,-1.36,2.1),.16,.24,1,False,.11)
    for j in range(5):
        p=P(-1.58+j*.543,-1.46,2.24-j*.322)
        lug(p,.055,7)

def beacon(home):
    # Outbound has a cut diamond, return has a double chevron and two lenses.
    p=P(0,0)
    tube([p+Z*z for z in (-1.83,-1.7,-1.58,-1.5,-.48,-.41,-.36,.22)],
         [.129,.131,.119,.074,.063,.098,.056,.052],11,16,True)
    for z,r in [(-1.61,.13),(-1.49,.087),(-.71,.073),(-.45,.097)]:
        post(p+Z*z,r,.047,7,False,16)
    for side in (-1,1):
        tube([p+P(0,0,-1.21),p+P(0,side*.13,-1.46),p+P(0,side*.2,-1.77)],.027,9,10)
    if home:post(p-Z*.064,.021,.62,9,False,12)
    for i in range(2 if home else 1):
        a=p+X*((i-.5)*.362 if home else 0)
        if home:tube([p-Z*.219,a-Z*.18],.039,9,12)
        tube([a+Z*z for z in (-.191,-.176,-.148,.141,.165,.192)],
             [.086,.136,.103,.098,.124,.063],9,16,True)
        orb(a,(.133,.131,.168),15,18)
        for j in range(6):
            v=X*cos(tau*j/6)+Y*sin(tau*j/6)
            tube([a+v*r+Z*z for z,r in ((-.151,.106),(0,.147),(.151,.109))],.009,7,7)
        for z in (-.153,.149):hoop(a+Z*z,X*.129,Y*.129,.017,7,20)
    for side in (-1,1):
        if home:
            for j in (0,1):
                a=p+P(0,-.082,.29+j*.15)
                tube([a+X*side*.223,a+Z*.127],.034,15,10)
        else:
            tube([p+Z*.202,p+P(.17*side,0,.391),p+Z*.58],.031,15,10)

def wagon():
    # Long axis follows the rails. Axles, spoked flanges, bogie, riveted tub and brake.
    for y in (-.51,.51):
        axle=P(0,y,.452)
        tube([axle-X*.772,axle+X*.772],.072,11,16,True)
        for side in (-1,1):
            a=axle+X*.62*side
            for dx,r,w,c in [(0,.211,.039,11),(-.052,.236,.026,9),(.043,.183,.014,7)]:
                hoop(a+X*dx*side,Y*r,Z*r,w,c,34)
            for j in range(9):
                d=Y*cos(j*tau/9)+Z*sin(j*tau/9)
                tube([a,a+d*.203],[.027,.017],9,9)
            tube([a-X*.07,a+X*.07],.071,9,16)
    for s in (-1,1):
        beam(P(s*.424,-.913,.539),P(s*.424,.913,.539),.195,.218,0)
        for y in (-.773,.773):beam(P(-.69,y,.661),P(.69,y,.661),.171,.179,11)
    profile=[(-.89,-1),(.89,-1),(1,-.87),(1,.87),(.89,1),(-.89,1),(-1,.87),(-1,-.87)]
    def bowl(z,w,l):return [P(x*w,y*l,z) for x,y in profile]
    sweep([bowl(z,w,l) for z,w,l in [(.68,.443,.711),(.738,.498,.737),(1.31,.673,.88),
        (1.383,.701,.913),(1.43,.691,.895),(1.428,.62,.84),(.797,.411,.68)]],11,True)
    for z,w,l in [(.726,.514,.775),(.818,.531,.787),(1.337,.71,.929),(1.412,.7,.92)]:
        path=bowl(z,w,l)
        tube(path+[path[0]],.024,7 if z>1.39 else 9,9)
    for s in (-1,1):
        for y in (-.61,-.279,.279,.61):
            beam(P(.49*s,y,.735),P(.689*s,y*1.23,1.38),.069,.069,9,False,0,Y)
            for k in range(4):
                a=P(s*(.542+.053*k),y*(1.02+.068*k),.801+.165*k)
                tube([a-X*.027*s,a+X*.023*s],.019,7,8)
        for j in range(3):
            x=(j-1)*.412
            beam(P(x,-.754*s,.756),P(x*1.17,-.91*s,1.371),.084,.058,9,False,0,Y)
            lug(P(x*1.138,-.928*s,1.31),.031,7)
    p=P(0,-1.008,1.038)
    disc(p,[(-.054,.071),(.23,.071)],7,16)
    rail(p,.192,.019,7,36)
    for k in range(6):tube([p,p+spoke(k*tau/6)*.191],.015,9,8)
    lug(p-Y*.074,.06)
    for j in range(8):
        p=P(.366*(-1 if j%2 else 1),.381*(j//2-1.5),.861)
        basalt(p,.36,.39,R(.38,.581),j,13,False)
        for i in range(3):
            a=p+P(R(-.24,.24),R(-.15,.15),.401)
            basalt(a,.176,.18,R(.082,.243),j+i,4 if i%2 else 9,False)
    # The recovered cylinder rests in this collar while the brake is engaged.
    post(P(0,-.12,1.251),.22,.169,11,False,28)
    hoop(P(0,-.12,1.414),X*.209,Y*.209,.02,7,34)

def build_gannet():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    poses=[('Gallery',gallery,P(0,-5)),('Crossing',junction,P(0,0)),('Rubble',cavein,P(0,3.12)),
           ('Daymark',lambda:beacon(True),P(-1.39,-6.91,1.81)),
           ('Claim',lambda:beacon(False),P(1.39,-6.91,1.81)),('Cart',wagon,P(0,-4.12))]
    for name,fn,offset in poses:
        random.seed('gannet-'+name)
        lanterns.clear()
        lanterns.extend([(-1.42,-1.25,1.83,.83),(1.42,1.25,1.83,.61)])
        export('MarineGannet'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    scene_path=Path(__file__).resolve().with_name('Gannet.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,scene_path.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(scene_path),compress=True,relative_remap=False)
