"""Salt Line • 1.5 m gauge, embossed plates, skylit platform and barrel vaults.
Car axis runs north. Coordinate datum is the underside of the sleepers."""
from soundings import *

def panel(p,w,d,h,c):
    spar([p-X*w/2,p+X*w/2],d,h,c,True)

def track():
    for j in range(9):
        y=-2.66667+j*2/3
        panel(P(0,y,.104),2.84,.29,.204,j%2)
        for s in (-1,1):
            q=P(.75*s,y,.22)
            panel(q,.375,.273,.057,9)
            for i in (-1,1):post(q+X*.14*i,.024,.099,7,False,7)
    for s in (-1,1):
        for z,w,h in ((.259,.219,.053),(.351,.072,.154),(.445,.128,.058)):
            spar([P(s*.75,-3,z),P(s*.75,3,z)],w,h,11 if w<.1 else 9,True)
    for i in (-1,1):
        spar([P(1.1*i,t,-.186) for t in (-3,3)],.303,.412,9,True)
        for z in (-.041,-.352):
            spar([P(1.1*i,t,z) for t in (-3,3)],.461,.073,11,True)
        post(P(i*1.1,0,-1),.171,1.02,9,True,12)
        ring(P(i*1.1,0,-.217),.173,.035,7,18)

def arch(y,r,h):return [P(cos(pi*i/32)*r,y,h+sin(pi*i/32)*r) for i in range(33)]

def carriage():
    # Oak floor over forged rails. Keep the side doors and end gangways open.
    for i in range(19):panel(P(0,(i-9)*.38,1.049),3.16,.376,.115,0 if i%4 else 1)
    for s in (-1,1):
        spar([P(s*1.209,-3.6,.899),P(s*1.209,3.6,.899)],.264,.208,9,True)
        for y in (-2.8,-1.98,1.98,2.8):
            p=P(.75*s,y,.752)
            tube([p+X*s*t for t in (-.158,-.121,-.08,.084,.115)],[.301,.322,.287,.276,.251],11,24,True)
            tube([p+X*.116*s,p+X*.214*s],.111,7,16)
            hoop(p+X*.099*s,Z*.254,Y*.254,.026,9,24)
        x=s*1.513
        for k in (-1,1):
            for z,w,h,c in ((1.49,.11,.8,8),(1.221,.132,.102,7),(1.934,.151,.137,7),(3.213,.121,.37,8)):
                spar([P(x,t*k,z) for t in (1,3.615)],w,h,c,True)
            for j in range(4):
                y=(1+j*.865)*k
                post(P(x,y,1.132),.067,2.29,9,True,12)
                post(P(x,y,2.868),.087,.17,7,False,12)
            # Facing benches with sprung cushion rails.
            spar([P(s*1.256,k*t,1.543) for t in (1.28,3.43)],.527,.16,2,True)
            for y in (1.369,2.347,3.291):
                post(P(s*1.205,k*y,1.103),.049,.417,9,False,12)
            panel(P(s*1.217,k*3.548,2.165),.718,.145,2.19,8)
            tube([P(x-.1*s,k*.933,1.313),P(x-.1*s,k*.933,2.714)],.043,7,13)
        for y in (-3.533,-2.252,-.994,.994,2.252,3.533):
            lug(P(1.419*s,y,1.154),.032,7)
    # Rolled roof sheets bend to a shallow elliptical profile.
    def arc(y,d=0):
        return [P((1.633+d)*cos(i*pi/30),y,3.319+(.613+d)*sin(i*pi/30)) for i in range(31)]
    a,b=arc(-3.61),arc(3.61)
    sweep([arc(-3.61,.073)+a[::-1],arc(3.61,.073)+b[::-1]],2,True)
    for y in (-3.587,-2.39,-1.25,0,1.25,2.39,3.587):
        tube(arc(y,.073),.038,9,10)
        tube(arc(y),.033,7,9)
    for y in (-2.354,2.354):
        lantern(P(0,y,3.633),.872)
        post(P(0,y,3.965),.223,.157,9,False,19)
        post(P(0,y,4.086),.272,.094,7,False,20)

def numeral(n):
    p=Z*0
    disc(p,[(-.119,.392),(-.048,.461),(.014,.464)],11,32,True)
    rail(p-Y*.106,.422,.037,7,40)
    for a in (0,pi*.5,pi,pi*1.5):lug(p+spoke(a)*.416-Y*.133,.028,10)
    path=[(-1,1),(1,1),(1,0),(-1,0),(-1,-1),(1,-1)] if n==2 else [(-1,1),(1,1),(-.19,-1)]
    tube([P(x*.139,-.149,z*.234) for x,z in path],.032,15,14)

def platform():
    # Repeating six-metre station bay and canted canopy over cast brackets.
    for j in range(10):
        panel(P(0,(j-4.5)*.6,1.026),3.98,.595,.17,4)
        for i in (-1,1):panel(P(i*1.767,(j-4.5)*.6,1.118),.336,.594,.026,6)
    for s in (-1,1):
        x=s*1.58
        spar([P(x,y,.77) for y in (-3,3)],.352,.387,9,True)
        for y in (-2,2):
            p=P(x,y)
            post(p-Z*1.31,.144,2.443,9,True,14)
            for z in (.05,.483):post(p+Z*z,.18,.081,7,False,14)
        for j in range(6):
            x=(j+.5)*s*.41
            spar([P(x,y,5.1-.108*abs(x)) for y in (-3,3)],.402,.086,2 if j%2==1 else 8,True)
        p=P(0,0)
        tube([p+P(x*s,0,5-.11*x) for x in (0,2.53)],.091,9,13,True)
        tube([p+P(x*s,0,z) for x,z in ((0,3.76),(.24,4.192),(.55,4.522),(.92,4.724),(1.52,4.808))],.061,7,11)
        lantern(P(s*1.906,0,4.463),.883)
    for s in (-1,1):
        # Rolled copper gutter and overlapping stamped scallops on the fascia.
        tube([P(2.45*s,t,4.803) for t in (-3,3)],.085,9,15,True)
        tube([P(2.45*s,t,4.685) for t in (-3,3)],.052,7,11)
        for j in range(12):
            cy=j*.5-2.75
            path=[P(2.467*s,cy+.244*cos(pi*k/14),4.688-.134*sin(pi*k/14)) for k in range(15)]
            tube(path,.021,7,9)
        p=P(s*1.446,0)
        for t in (-2.27,2.27):
            q=p+Y*t
            for h in (1.152,1.288):post(q+Z*h,.099,.074,9,False,14)
            post(q+Z*1.219,.067,.843,9,True,12)
            orb(q+Z*2.087,.104,7,15)
    for y in (-2.965,2.965):
        p=Y*y
        tube([p+P(x,0,5.11-abs(x)*.113) for x in (-2.49,-.18,0,.18,2.49)],.072,9,15,True)
    post(Z*1.092,.152,3.934,8,True,16)
    for z in (1.18,1.467,3.909,4.131):post(Z*z,.213,.083,7,False,18)

def dial():
    disc(Z*0,[(-.161,.589),(-.063,.668),(.052,.666),(.121,.622)],9,36,True)
    disc(-Y*.172,[(0,.548),(.017,.563)],10,36,True)
    rail(-Y*.17,.564,.027,7)
    for j in range(12):
        a=tau*j/12
        tube([spoke(a)*r-Y*.197 for r in (.42,.511)],.015,11,9)
    for h,r in ((2,.447),(7,.276)):
        tube([-Y*.217,spoke(h*tau/12)*r-Y*.217],.028,11,11)
    lug(-Y*.231,.069,7)

def tunnel():
    # Open-ended brick barrel behind replaceable cast-iron portal rings.
    a,b=arch(-3,2.811,2.068),arch(3,2.811,2.068)
    sweep([arch(-3,3.21,2.068)+a[::-1],arch(3,3.21,2.068)+b[::-1]],4,True)
    for s in (-1,1):
        for j in range(5):
            spar([P(s*3,y,.205+.423*j) for y in (-3,3)],.459,.416,4 if j%2==1 else 9,True)
        for z in (1.08,1.27,1.55):
            tube([P(2.651*s,y,z) for y in (-3,3)],.075,11 if z<1.5 else 6,12,True)
        lantern(P(2.486*s,-2.67,2.491),.98)
    for y in (-2.829,0,2.829):
        for r in (2.752,3.185):tube(arch(y,r,2.068),.099,9,12,True)
        for k in range(15):
            a=(k+1)*pi/16
            lug(P(cos(a)*2.778,y-.107,2.068+sin(a)*2.778),.048,7)
    for j in range(11):
        a=(j+1)*pi/12
        tube([P(cos(a)*2.798,y,2.068+sin(a)*2.798) for y in (-3,3)],.028,11,9)

def grille():
    for j in range(-9,10):
        x=j*.284
        z=2.041+math.sqrt(2.69**2-x*x)
        post(P(x,0,.224),.047,z-.226,9,True,12)
        for h in (1.05,2.872):post(P(x,0,h),.071,.135,7,False,10)
    for z in (.614,1.132,2.932):
        tube([P(s*2.66,0,z) for s in (-1,1)],.076,11,14,True)
    tube(arch(0,2.634,2.084),.087,7,14,True)
    for s in (-1,1):lantern(P(2.292*s,0,3.206),.87)

def build_brine():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Track',track,P(0,0)),('Coach',carriage,P(0,0)),('Two',lambda:numeral(2),P(-2.4,0,2.4)),('Seven',lambda:numeral(7),P(-3.36,0,2.4)),('Platform',platform,P(4.4,0)),('Clock',dial,P(4.4,-.223,3.17)),('Bore',tunnel,P(0,8)),('Gate',grille,P(0,8))]:
        random.seed('brine-'+name)
        lanterns.clear()
        export('MarineBrine'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Brine.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
