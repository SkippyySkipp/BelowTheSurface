"""Sighting instrument, Ship's Teeth sea stack and split spar. Radial
lower flutes and wave-worn shelves leave two full-width navigation gaps."""
from soundings import *
from veranda import spar,binding,lantern

def dial():
    # centre line at eye height 1.587 on the outside edge of the pier.
    for shift,r,w,c in ((.042,.414,.044,9),(-.044,.389,.026,7),(0,.353,.012,7),(-.062,.429,.011,10)):
        rail(Y*shift,r,w,c,84)
    for i in range(56):
        a=tau*i/56
        v=spoke(a)
        if i%7==0:
            p=v*.398-Y*.053
            tube([p-v*.067,p-v*.008,p+v*.052],[.001,.027,.004],7,12,True)
            orb(p-Y*.028,.012,2,12)
        else:tube([v*.371-Y*.05,v*.422-Y*.044],.004 if i%2 else .007,10,8)
    for s in (-1,1):
        disc(P(.434*s,0),[(-.097,.053),(-.041,.077),(.063,.069)],7,28,True)
        lug(P(.434*s,-.097),.032,11)
        q=P(s*.499,0)
        tube([q,q-Z*.108,q+P(-.065*s,0,-.325),-Z*.519+X*.223*s,-Z*.561],
              [.058,.053,.047,.043,.056],9,16,True)
    tube([-Z*z for z in (.523,.571,.646,.71,1.389,1.492,1.59)],
         [.099,.137,.136,.084,.097,.187,.192],0,28,True)
    for z,r in ((.58,.14),(.64,.14),(.75,.094),(1.31,.111),(1.47,.184),(1.53,.194)):
        ring(-Z*z,r,.016,7,38)
    binding(-Z*1.186,.104,7,.013)
    for i in range(6):
        p=direction(i,6)*.208-Z*1.553
        orb(p,.038,7,11)

def stone(origin,rx,ry,dz,c,slant):
    seed=random.uniform(-pi,pi)
    grid=[]
    for k,(t,r) in enumerate(((-.87,.54),(-.69,.77),(-.34,.932),(-.04,.993),(.08,1.14),(.23,.91),
                             (.44,.96),(.67,.827),(.84,.729),(.91,.52),(.97,.32),(1,.079))):
        row=[]
        for i in range(21):
            a=i*tau/21
            b=r*(1+.18*cos(4*a+seed)+.095*sin(a*7+2.57+seed+.457*k))
            row.append(origin+P(rx*cos(a)*b+slant*t,ry*sin(a)*b,dz*(t+.053*sin(a*3+.51*k+seed))))
        grid.append(row)
    sweep(grid,c,True)
    if random.random()>.5:
        tube(grid[4]+[grid[4][0]],.048,10,8)
    for j in range(3):
        p=grid[9][(j+9)%21]
        orb(p,(.132,.16,.106),8,11)

def flank(which):
    # Splayed outer leaves touch the sea stack and leave 13.5 m open between stacks.
    for i in range(6):
        a=i*tau/6+.682*which
        x=cos(a)*.632+which*2.77
        z=.784+.978*(sin(a)+1)
        p=P(x,sin(a)*.816,z*.38)
        stone(p,1.093,1.16,z,4 if i%2 else 13,which*.29)
    h=4.518 if which==-1 else 5.451
    for j in range(4):
        p=P(which*(2.39-j*.416),-.041,h*.5+.287*sin(j*2))
        stone(p,.98,1.266,h*.57+.628*cos(j),13,which*(.195*j-.406))
    for i in range(5):
        q=P(which*1.777+sin(i*1.2)*.591,.232*cos(i*1.86),h+.262*sin(i*1.33))
        tube([q-Z*.668,q+Z*.064,q+Z*(1.016+.043*i)],[.316,.182,.037],8,12,True)
        for k in range(6):
            d=direction(k,6)
            tube([q+Z*.643,q+d*.513+Z*1.148,q+d*.929+Z*.844],[.054,.166,.019],8,11)

def fin():
    # One asymmetric double-pronged arch with inner erosion and a collapsed east lip.
    for j in (-1,1):
        u=P(j,0)
        path=[(2.017,-5.7,2.64,2.9),(2.393,-2.4,1.91,1.88),(2.54,-.472,1.55,1.42),
              (2.631,.54,1.221,1.356),(2.509,1.137,1.188,1.351),(2.453,2.583,1.2,1.043),
              (2.121,3.749,1.197,1.014),(1.588,4.33,1.072,.957),(.914,4.426,.981,1.072),(-.027,4.517,.784,1.126)]
        rings=[]
        for k,(x,z,r,s) in enumerate(path):
            a=max(0,min(1,(k-5)/3.4))*pi*.5
            rings.append([u*x+Z*z+(u*cos(a)+Z*sin(a))*cos(tau*i/32)*r*(1+.1*cos(7*tau*i/32+k*.53))+
                          Y*s*sin(tau*i/32)*(1+.063*sin(i*1.91+.12*k)) for i in range(32)])
        sweep(rings if j>0 else [list(reversed(r)) for r in rings],4,True)
        # Strata break the machined outline and carry spurs above the tidal line.
        for k in range(10):
            p=rings[k%6+2][random.randint(18,27)]
            p.x+=j*.213
            if abs(p.x)<1.6 and p.z<3.75:continue
            stone(p,.419+.351*random.random(),.376,.464+.441*random.random(),4 if k%2 else 13,.123*j)
        for idx in (2,6):
            tube(rings[idx]+[rings[idx][0]],.071,13,12,True)
        for k in range(27):
            p=rings[random.randint(2,7)][random.randint(0,31)]
            orb(p,(.066,.047,.077),10 if k%4==0 else 8,10)
        for i in range(5):
            q=P(j*(2.801+.217*i),.465*sin(i),-1.582)
            h=3.038-.344*i+j*.419
            tube([q,q+Z*(h-.533),q+Z*(h-.117),q+Z*h],[.642,.444,.319,.092],4 if i%2 else 13,15,True)
    for k in range(4):
        v=P(-.958+k*.447,-.124,.101*sin(k))
        q=P(0,0,4.856)+v
        tube([q,q+Z*.537,q+Z*.78+X*.109],[.451,.25,.063],8,10,True)
        for i in range(6):
            a=direction(i,6)
            tube([q+Z*.614,q+a*.373+Z*.99,q+a*.685+Z*.863],[.054,.082,.014],8,8)
    # Skirt into deep water.
    for j in (-1,1):
        q=X*j*2.262
        tube([q+Z*z for z in (-66,-31,-12,-4.75,-3.58)],[4.102,3.758,3.642,2.624,2.419],4,17,True)

def mast():
    q=Z*4.786-Y*.192
    tube([q,q+P(.26,0,1.67),q+P(.322,0,2.217)],[.217,.163,.128],0,20,True)
    for s in (-1,1):
        r=q+P(.309,0,2.039)
        p=r+P(s*.828,0,1.646-1.064*s)
        tube([r,r.lerp(p,.29)+X*.096,p],[.115,.14,.053],0,16,True)
        orb(p,.096,7,14)
        lantern(p+Z*.137,.756)
        tube([p,p+P(.224*s,0,-1.42),q+P(2.552*s,.256,-.388)],.026,9,9)
    for k in range(3):
        post(q+P(.25,0,1.606+.154*k),.184,.081,9,True,18)
    binding(q+P(.154,0,.866),.194,9,.027)
    spar([q+P(-1.797,0,1.732),q+P(2.18,0,1.334)],.104,.118,1)
    hoop(q+P(.28,-.198,1.51),X*.348,Z*.348,.042,7,35)

def build_parallax():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Ring',dial,P(6,0,1.59)),('Needle',fin,P(0,0)),('Fork',mast,P(0,0)),('Spit',lambda:flank(-1),P(-22,0)),('Spire',lambda:flank(1),P(22,0))]:
        random.seed('parallax-'+name)
        lanterns.clear()
        export('MarineParallax'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Parallax.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
