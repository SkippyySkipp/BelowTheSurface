"""Interchangeable Saltglass flight gear. Registered to the Cirrus envelope.
Metres, +Y to the nose, Z up. The bronze propeller has an independent hub.
"""
from soundings import *

def planes():
    # Paired curved, linen-skinned stabilizers pivot on the tail spars.
    for side in (-1,1):
        p=P(1.114*side,-2.913,.024)
        tube([p+Y*t for t in (-.337,-.291,.224,.301)], [.036,.064,.063,.031],7,18,True)
        def station(t,f):
            w=.723*max(.0001,1-t**3)**.368
            return p+P(.19*side*t,.385*t+.31*t*t+(f-.443)*w,1.163*t)
        def section(t):
            a=station(t,0);b=station(t,1)
            return [a.lerp(b,(1-cos(u*tau/26))*.5)+X*(.043*sin(u*tau/26)*(1-t*.32)) for u in range(26)]
        for u,v,c in ((0,.589,2),(.589,.749,10),(.749,.936,6),(.936,.999,9)):
            sweep([section(u+(v-u)*i/6) for i in range(7)],c,True)
        for t in (.146,.304,.474,.589,.749,.903):
            s=section(t)
            tube(s+s[:1],.011,7,7)
        for f in (0,1):
            tube([station(i/18,f) for i in range(19)],.022,9,9)
        tube([station(.789,0),P(.865*side,-2.242,.348)],.011,11,8)
        tube([p+Y*.187,P(.559*side,-2.949,-.015)],.027,7,9)

def glass():
    # A gimballed search lamp on the gondola's forward spar. The light
    # has a flared lip, wire guard, ring lens and insulated return line.
    p=P(0,1.191,-1.774)
    for side in (-1,1):
        q=p+X*.398*side
        spar([P(.382*side,.636,-1.752),q-Y*.106,q+Y*.112],.09,.076,1,True)
        tube([q-X*.143*side,q+X*.056*side],[.076,.069],7,21)
        tube([q+X*.056*side,q+X*.086*side],.045,11,8)
        tube([p+P(side*.168,-.203,.15),P(side*.473,.692,-1.318),P(side*.744,.518,-1.114)],.021,9,10)
    disc(p,[(-.337,.125),(-.294,.188),(-.175,.247),(.026,.303),(.137,.316),(.214,.366),(.271,.36)],11,48,True)
    for y,r,c in ((-.286,.197,7),(-.17,.261,9),(.03,.303,7),(.217,.365,7),(.273,.358,9)):
        rail(p+Y*y,r,.015,c,34)
    orb(p+Y*.243,(.321,.121,.321),10,28)
    for i in range(1,5):
        a=i*.22
        rail(p+Y*(.243+.125*cos(a)),.326*sin(a),.007,6,38)
    for i in range(8):
        v=spoke(i*pi/4)
        tube([p+v*(.348*cos(t*.093))+Y*(.269+.164*sin(t*.093)) for t in range(16)],.009,7,8)
        disc(p+v*.335,[(-.034,.018),(.03,.016)],9,10)
    disc(p,[(.413,.061),(.438,.061),(.455,.036)],9,17)

def engine():
    for side in (-1,1):
        p=P(side*1.522,-.574,-1.331)
        # Triangulated yokes connect each motor to both cabin and bladder.
        for t in (-1,1):
            q=p+Y*(.241*t)
            for anchor in (P(side*.377,.41*t-.211,-1.782),P(side*.942,.4*t-.601,-.815)):
                tube([q,q.lerp(anchor,.11),q.lerp(anchor,.915),anchor],[.067,.039,.039,.067],7,12,True)
                tube([q+X*(side*.096),anchor+Y*.126],.012,11,7)
        disc(p,[(-.584,.127),(-.526,.189),(-.42,.229),(.313,.242),(.421,.198),(.551,.078),(.564,.041)],2,42,True)
        for y,r in ((-.469,.219),(-.32,.237),(.151,.247),(.327,.241),(.448,.18)):
            rail(p+Y*y,r,.021,7,27)
        for n in range(12):
            w=spoke(n*pi/6)
            x=p+w*.233
            disc(x,[(-.261,.031),(-.206,.046),(.084,.043),(.12,.026)],11,12)
            for b in range(4):rail(x+Y*(b*.068-.18),.043,.006,9,12)
        disc(p,[(-.613,.083),(-.584,.121),(-.529,.112)],7,22)
        rail(p-Y*.614,.633,.023,7,51)
        for n in range(3):
            v=spoke(n*tau/3+.5)
            tube([p+v*.216-Y*.362,p+v*.62-Y*.617],.022,9,9)

def screw():
    disc(P(0,0),[(-.155,.012),(-.137,.063),(-.086,.107),(.024,.116),(.047,.093)],7,28,True)
    rail(-Y*.068,.103,.011,9,26)
    for k in range(4):
        u=spoke(k*pi/2)
        v=spoke(k*pi/2+pi*.5)
        def section(t):
            a=.761-.539*t
            c=u*(.087+.49*t)+v*(.122*t*t)-Y*.041
            w=.021+.085*sin(pi*t**1.25)**.65
            return [c+(v*cos(a)+Y*sin(a))*cos(i*pi/9)*w+(Y*cos(a)-v*sin(a))*sin(i*pi/9)*.014 for i in range(18)]
        for x,y,c in ((0,.86,1),(.86,.93,9),(.93,1,10)):
            sweep([section(x+(y-x)*i/8) for i in range(9)],c,True)
        tube([u*.086-Y*.041,u*.139-Y*.041],.047,7,14)

def gondola():
    # The aft pickup sits 37 cm past the original deck. Carry the tail
    # wires on a bowed horseshoe with two diagonal stays into the keel.
    for side in (-1,1):
        foot=P(.339*side,3.46*cos(pi*33/42)*.45,-1.754)
        q=P(side*.392,-.738,-1.76)
        spar([q+Y*.421,q,q.lerp(foot,.5)+X*side*.015,foot,foot-Y*.092-X*side*.068],.091,.078,1,True)
        tube([foot,P(side*.26,-.641,-2.073),P(.128*side,-.096,-2.041)],.032,7,10)
        for p in (q,foot):
            orb(p,(.076,.076,.071),7,14)
            tube([p+Z*.051,p+Z*.112],[.035,.031],9,9)
    tube([P(.339*sin(a*pi/18),-1.222-.185*cos(a*pi/18),-1.754) for a in range(-9,10)],.043,7,12)
    # Six bevelled cedar strakes over transverse frames with an aft
    # inspection hatch and brass coaming below the window sills.
    for side in (-1,1):
        for i in range(5):
            t=i/4
            path=[P(side*(.112+.263*sin(.5*pi*t))*(1-.223*(j/12)**6),
                    j*.066,-2.086+t*.316+.066*(j/12)**6) for j in range(-12,13)]
            spar(path,.057,.079,1 if i%2 else 0,True)
            if i==4:tube([p+Z*.041 for p in path],.019,9,9)
        for j in range(-4,5):
            y=j*.176
            path=[P(side*(.141+.268*sin(.5*pi*k/8))*(1-.22*(y/.79)**6),y,-2.103+.333*k/8+.062*(y/.79)**6) for k in range(9)]
            tube(path,.023,7,8)
            for index in (2,6):orb(path[index]+X*.018*side,(.018,.018,.018),9,8)
        # Cabin stanchions on the existing frames. Leave the side
        # windows and moving basket tackle unobstructed.
        for j in (-1,1):
            p=P(side*.357,j*.662,-1.745)
            tube([p,p-X*(side*.046)+Z*.262,p-X*(side*.128)+Z*.387],
                [.038,.028,.026],7,10)
        tube([P(side*.32,.711*j,-1.565) for j in (-1,1)],.019,9,10)
    for j in (-1,1):
        spar([P(-.319,.763*j,-1.833),P(.319,.763*j,-1.833)],.12,.243,1,True)
        v=P(0,j*.841,-1.871)
        disc(v,[(-.029,.125),(-.021,.135),(.028,.135),(.033,.117)],7,28)
        disc(v,[(-.04,.091),(.045,.091)],2,24)
        rail(v+Y*(.046*j),.095,.015,9,22)
    # The center slot is open for the basket cable.
    for x in (-.104,.104):
        spar([P(x,-.802,-2.035),P(x,-.579,-2.113),P(x,.562,-2.113),P(x,.787,-2.012)],.123,.08,1,True)

def build_lark():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Planes',planes,P(-6,0,3)),('Glass',glass,P(-2,0,3)),('Engine',engine,P(2,0,3)),('Screw',screw,P(6,0,3)),('Gondola',gondola,P(9,0,3))]:
        random.seed('lark-'+name)
        lanterns.clear()
        export('MarineLark'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Lark.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
