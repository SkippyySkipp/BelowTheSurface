"""Wild Hearts: corroded scuttle, clams in rippled sand and pressure traces.
The scuttle origin is the centre of a clear 1.74 metre passage along +Y.
"""
from soundings import *

def scuttle():
    # Deep rolled coaming. Section closes on its inboard face.
    turning(P(0,0),[(-.294,.88),(-.261,.854),(.233,.854),(.271,.902),
        (.262,1.034),(.158,1.06),(.154,1.309),(.092,1.34),(-.084,1.34),
        (-.121,1.303),(-.121,1.047),(-.248,1.044),(-.299,.993)],2,80,True)
    for y,r,w,c in ((-.28,.889,.034,7),(-.257,1.041,.026,9),(-.191,1.012,.019,7),
                    (-.132,1.282,.031,9),(.216,1.051,.034,7),(.264,.911,.019,9)):
        rail(Y*y,r,w,c,74)
    for j in range(22):
        p=spoke(tau*j/22)*1.164
        for s in (-1,1):
            q=p+Y*(s*.161)
            disc(q,[(-.028,.043),(-.021,.057),(.024,.057),(.029,.051)],9,8)
            orb(q+Y*s*.022,.037,7,11)
    for side in (-1,1):
        s=P(side,0,0)
        # Broken, bowed remnants of the frame. Ends split away at different angles.
        for i in range(7):
            z=.317*(i-3)
            edge=(1.222**2-z*z)**.5
            span=1.631+random.random()*.637
            path=[]
            for k in range(7):
                t=k/6
                x=edge+(span-edge)*t
                path.append(P(side*x,.146+.138*t*t+.073*sin(i)*t,z+.07*t*sin(i*3)))
            spar(path,.146,.303,1,True)
            for l in range(3):
                q=path[-1]+Z*.084*(l-1)
                tube([q-s*.123,q+s*.092,q+s*(.161+random.random()*.387)],
                        [.043,.056,.006],1,9,True)
        for j in range(2):
            x=1.412+j*.166
            path=[P(x*side,.057+.049*sin(k*.683),.126*k) for k in range(-10,11)]
            tube(path,.042,9,10)
            for k in range(7):lug(path[3*k+1]-Y*.042,.026,7)
    # Limpets and gnarled old shell clusters accrete on one side.
    for j in range(39):
        a=random.random()*.967+3.703 if j<24 else random.random()*.731+1.745
        pos=spoke(a)*(1.082+random.random()*.246)-Y*.146
        s=.028+.046*random.random()
        disc(pos,[(-s*1.22,s*.29),(-s*.941,s*.528),(-s*.22,s),(.011,s*.921)],10,10)
        rail(pos-Y*(s*1.19),.305*s,.007,1,14)

def shoal():
    # Single wrasse viewed broadside. Paired cheeks and fine tail rays.
    rows=[]
    for y,w,h,d in ((-.37,.014,.032,0),(-.32,.019,.029,.01),(-.21,.038,.064,.009),
            (-.04,.059,.099,.0),(.082,.061,.092,-.009),(.162,.042,.066,-.014),
            (.232,.027,.032,-.026),(.276,.012,.016,-.023)):
        rows.append([P(w*cos(k*tau/16),y,d+h*sin(k*tau/16)) for k in range(16)])
    sweep(rows,8)
    for side in (-1,1):
        p=P(side*.047,.136,.007)
        orb(p,.024,7,14)
        orb(p+X*.012*side,.017,11,12)
        orb(p+P(.024*side,.005,.009),.006,10,8)
        tube([P(side*x,y,z) for x,y,z in ((.017,-.31,.016),(.059,-.095,.03),(.062,.036,.021),(.054,.106,.004))],
            [.007,.011,.014,.008],7,8)
        for j in range(5):
            tube([P(.051*side,.045,-.023),P(side*(.112+.008*j),-.043,-.067+j*.009)],[.009,.004],9,8)
    for i in range(15):
        t=i/7-1
        tube([P(0,-.324,.02*t),P(.008,-.393,.056*t),P(.015,-.438-.073*abs(t),.125*t)],
            [.009,.011,.008],7 if i%3==0 else 8,8)
    for i in range(11):
        y=-.232+i*.024
        tube([P(0,y,.051),P(.006,y-.03,.099+.031*sin(pi*i/11))],[.016,.007],9,8)

def clam():
    for j in range(7):
        a=tau*j/7
        q=P(.127*cos(a),.086*sin(a),0)
        orb(q,(.083,.067,.036),10,12)
    # Thin fluted clam. The siphons sit slightly proud of the surrounding bed.
    for s in (-1,1):
        q=P(s*.048,0,.012)
        tube([q+Z*z for z in (-.041,.038,.079,.095)],[.038,.026,.034,.036],1,13,True)
        ring(q+Z*.096,.032,.007,7,16)
        post(q+Z*.093,.021,.005,11,False,14)
    for j in range(3):
        path=[P((.194+.037*j)*cos(pi*i/22),(.153+.03*j)*sin(pi*i/22),-.002) for i in range(23)]
        tube(path,.011,10,8)

def ripple():
    # Staggered, broken rings with small leading beads.
    for j in range(5):
        p=[]
        for i in range(19):
            angle=tau*(j/5+i/101)
            p.append(P(cos(angle),sin(angle),0))
        tube(p,[.004+.012*sin(pi*i/18) for i in range(19)],9,8,True)
        for i in range(0,18,3):orb(p[i],.022,15,9)

def strand():
    # A wind-swept sand tongue over the basalt. Leave three flat
    # hollows at the precise origins of the shell beds.
    def wash(x,y):
        coves=min(math.hypot(x-c,y) for c in (-1.824,0,1.824))
        wave=.022*sin(18*y+3.1*sin(x*2)+x)+.011*cos(24*y-3*x)
        swell=.054*sin(4*x+y)*cos(5*y)
        return (swell+wave)*min(1,max(0,(coves-.301)*4))
    rows=[]
    for i in range(38):
        r=.012+.991*i/37
        path=[]
        for j in range(96):
            a=tau*j/96
            edge=1+.043*sin(3*a)+.031*sin(7*a+.13)+.025*cos(9*a)
            x=r*edge*3.939*cos(a)
            y=r*edge*1.879*sin(a)
            path.append(P(x,y,wash(x,y)-.921*min(1,max(0,(r-.69)/.323))**2))
        rows.append(path)
    sweep(rows,10)
    for j in range(104):
        a=tau*j/104
        x=3.721*cos(a)*random.uniform(.574,.841)
        y=1.693*sin(a)*random.uniform(.575,.811)
        s=random.uniform(.013,.056)
        z=wash(x,y)-.921*min(1,max(0,(math.hypot(x/3.939,y/1.879)-.69)/.323))**2
        # Lower grains into the surface to avoid detached pebbles at a crest.
        if math.hypot(x/3.939,y/1.879)<.665:
            orb(P(x,y,z-.009),(s*1.32,s,.72*s),4 if j%4 else 9,10)
    for side in (-1,1):
        for j in range(7):
            p=P(side*(.933+.081*sin(2.73*j)),-.357+.188*j,-.065)
            tube([p+P(side*.102*t*t,.029*t,.216*t+.032*sin(j)*t) for t in (0,.26,.56,.82,1)],
                 [.017,.021,.022,.017,.003],4,8)

def build_chorus():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Scuttle',scuttle,P(0,0)),('Shoal',shoal,P(3,0)),('Clam',clam,P(4,0)),('Ripple',ripple,P(5.5,0)),('Strand',strand,P(0,4))]:
        random.seed('chorus-'+name)
        lanterns.clear()
        export('MarineChorus'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Chorus.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
