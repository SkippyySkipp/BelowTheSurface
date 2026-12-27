"""Ribbon shrimp, shell dish and tube anemone. The shrimp is built at macro scale, then mounted at 1:10."""
from soundings import *
from veranda import spar

def shrimp():
    # Arched cephalothorax with a raised rostrum and six overlapping abdominal plates.
    disc(P(0,0),[(-.141,.111),(-.102,.142),(.011,.167),(.103,.155),(.197,.128),(.24,.088),(.283,.028)],6,32,True)
    for i in range(6):
        a=.197*i
        p=P(0,-.114-i*.077,-.041*i*i/4)
        r=.134-i*.014
        def curve(t):
            return p+P(0,t*cos(a),t*sin(a))
        grid=[]
        for t,factor in ((-.047,.916),(-.036,1.064),(.012,1.04),(.065,.856)):
            grid.append([curve(t)+P(0,-sin(a),cos(a))*cos(j*tau/28)*factor*r+X*sin(j*tau/28)*factor*r*.931 for j in range(28)])
        sweep(grid,6 if i%3 else 2,True)
        hoop(curve(-.031),X*r,P(0,-sin(a),cos(a))*r*1.061,.008,10,29)
        for s in (-1,1):
            orb(curve(.01)+X*r*.716*s+Z*r*.635,(.021,.018,.024),10,10)
            q=p+X*s*r*.611-Z*r*.612
            tube([q,q-Y*.039-Z*.029,q+Y*.046-Z*.074,q+Y*.079-Z*.058],[.013,.014,.018,.009],2,10,True)
    for i in range(-2,3):
        p=P(0,-.499,-.276)
        v=P(i*.073,-.103,-.192).normalized()
        a=X.cross(v).normalized()
        b=v.cross(a).normalized()
        sweep([[p+v*d+b*cos(tau*j/17)*r+a*sin(tau*j/17)*.012 for j in range(17)]
          for d,r in ((0,.013),(.105,.051),(.167,.039),(.19,.009))],2 if i%2 else 6,True)
        tube([p+a*.013,p+v*.159+a*.016],.006,10,9)
    for s in (-1,1):
        q=P(.086*s,.181,.065)
        tube([q,q+X*.027*s+Y*.054+Z*.036],[.031,.025],2,14,True)
        p=q+X*.029*s+Y*.063+Z*.041
        orb(p,.047,11,27)
        orb(p+Y*.039+Z*.021,.009,10,11)
        for j in range(11):
            v=X*s*math.cos(j*.292)+Z*math.sin(j*.292)
            pos=P(0,.099)+v*.155
            orb(pos,(.013,.035,.014),10,12)
        for i in range(2):
            path=[P(.057*s,.209,.019)+P(s*(t**1.25)*(.49 if i else .271),t*(.761 if i else .93),.283*sin(t*3.431)-i*.076*t) for t in [j/22 for j in range(23)]]
            tube(path,[.009-j*.00031 for j in range(23)],6 if i else 10,8)
        for j in range(5):
            q=P(s*.092,j*.059-.098,-.061)
            arm=q+X*s*(.146+j*.012)+Y*(j-2)*.094-Z*.026
            toe=arm-X*s*.062-Z*.143+Y*.052
            tube([q,q+X*.05*s-Z*.032,arm,arm.lerp(toe,.765),toe],[.018,.022,.012,.009,.003],6 if j%2 else 2,11,True)
            orb(arm,.018,10,13)
        q=P(s*.115,.189,-.05)
        p=q+X*.121*s+Y*.218-Z*.067
        tube([q,q+X*s*.091-Z*.084,p-Y*.063,p],[.023,.028,.031,.044],6,13,True)
        for j in (-1,1):tube([p,p+X*j*.041+Y*.049,p+X*j*.016+Y*.119],[.026,.019,.005],10,12)
    path=[P(0,.089,.15),P(0,.214,.141),P(0,.367,.172),P(0,.453,.243)]
    tube(path,[.031,.022,.012,.003],6,10)
    for i in range(8):
        p=path[1].lerp(path[2],i/8)
        tube([p,p+Y*.02+Z*.039],[.012,.002],10,9)

def shell():
    # The broad edge is scalloped in cross-section as well as in plan.
    rows=[]
    for j in range(13):
        row=[]
        for i in range(71):
            a=i*pi/70
            r=(.079+j*.0685)*(1+.041*cos(19*a))+.029*cos(7*a)
            row.append(P(.84*cos(a)*r,.984*sin(a)*r,.16*(r-.48)**2+.019*r*sin(33*a)-.162*sin(a)*sin(pi*j/12)))
        rows.append(row)
    for j in range(70):
        sweep([[rows[i][j],rows[i][j+1],rows[i][j+1]-Z*.017,rows[i][j]-Z*.017] for i in range(13)],10 if j%9 else 6,True)
    tube(rows[-1],.017,9,11)
    for j in range(2,70,4):tube([rows[i][j]+Z*.008 for i in range(13)],.008,7,9)

def actinia():
    for j in range(5):
        p=direction(j,5)*.446
        orb(p,(.34,.316,.149),4,16)
    tube([Z*z for z in (0,.084,.216,.287,.354)],[.481,.376,.364,.421,.391],2,32,True)
    for j in range(44):
        v=direction(j,44)
        q=v*(.198 if j%2 else .397)+Z*.266
        p=q+v*.18+Z*(.276+.097*sin(j*3.47))
        tube([q,q+Z*.145-v*.043,p-v*.026-Z*.081,p],[.031,.034,.021,.016],6 if j%2 else 2,11,True)
        orb(p,.029,10,13)

def build_saffron():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shrimp',shrimp,P(0,0,.271)),('Dish',shell,P(1.426,0)),('Host',actinia,P(-1.497,0))]:
        random.seed('saffron-'+name)
        lanterns.clear()
        export('MarineSaffron'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Saffron.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
