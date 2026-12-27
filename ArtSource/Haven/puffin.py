"""Midnight Express. Centre of the axle line, forward +Y. Open carriage sections in metres."""
from soundings import *
from veranda import spar
from cirrus import oval

def engine():
    p=Z*.921
    # A pressure vessel with bands over a scalloped nose.
    disc(p,[(-1.841,.336),(-1.762,.453),(-1.421,.478),(.882,.481),(1.184,.463),
            (1.478,.412),(1.663,.366),(1.779,.289),(1.872,.177),(1.899,.084)],2,44,True)
    for h,r in ((-1.614,.486),(-1.236,.487),(-.786,.486),(-.336,.486),(.116,.484),(.57,.49),(.963,.484),
                (1.307,.449),(1.576,.391),(1.769,.297)):
        rail(p+Y*h,r,.021,9,31)
    for j in range(13):
        a=j*pi/12
        d=P(cos(a),0,sin(a))
        path=[p+Y*y+d*r for y,r in ((-1.587,.48),(1.082,.479),(1.387,.43),(1.677,.364),(1.842,.217))]
        tube(path,.011,7 if j%3==0 else 9,8)
    q=p+Y*1.865
    disc(q,[(-.029,.179),(.026,.157),(.041,.149)],10,26)
    disc(q,[(.041,.128),(.06,.117)],15,27)
    rail(q+Y*.044,.15,.023,9,27)
    for y in (-1.537,-1.206,-.875):
        oval(P(0,y,1.305),[(0,.132),(.116,.149),(.171,.088)],9,1,17)
        ring(P(0,y,1.437),.148,.013,7,19)
    for s in (-1,1):
        for y in (-.324,.251,.826):
            q=P(.438*s,y,1.041)
            tube([q-X*.087*s,q+X*.063*s],.217,9,23,True)
            orb(q+X*.063*s,(.046,.171,.171),15,19)
            for j in range(12):
                a=tau*j/12
                orb(q+X*.061*s+P(0,.192*cos(a),.192*sin(a)),.011,2,8)
        spar([P(.448*s,y,.321) for y in (-1.89,1.917)],.142,.123,9,True)
        for y in (-1.462,-.927,.663,1.232):
            q=P(.501*s,y,.232)
            tube([q-X*.092*s,q+X*.096*s],.224,11,27,True)
            tube([q+X*.091*s,q+X*.118*s],.181,9,23,True)
            tube([q+X*.108*s,q+X*.152*s],.081,7,17)
            for i in range(7):
                t=tau*i/7
                orb(q+P(.128*s,.149*cos(t),.149*sin(t)),.017,11,10)
        for z in (.517,.589):
            tube([P(s*x,y,z) for x,y in ((.293,-1.79),(.527,-1.28),(.548,.312),(.456,1.4),(.071,1.867))],.026,7,11)
        tube([P(s*.591,-1.87,.391),P(s*.469,1.59,.438),P(0,2.019,.424)],.051,2,12,True)
    for i in range(8):
        p=P(0,-1.741+i*.478,.382)
        spar([p-X*.563,p+X*.563],.416,.117,1,True)

def cabin():
    # Brass clerestory, arched side window, vent grille and walnut slats.
    for i in range(15):
        y=(i-7)*.1935
        spar([P(x,y,-.062) for x in (-1.867,1.867)],.191,.127,0 if i%3 else 1,True)
    for s in (-1,1):
        for d in (-1,1):
            q=P(1.796*s,1.364*d)
            post(q,.078,1.838,1,True,15)
            for h in (.044,.176,1.457,1.747,1.823):
                ring(q+Z*h,.087,.016,7,17)
        u=X*(s*1.762)
        for i in range(8):
            q=u+Y*(-1.212+i*.344)
            spar([q,q+Z*1.808],.207,.234,1)
            if i%2==0:post(q-X*.078*s,.044,1.783,9,False,9)
        q=P(s*1.627,.289,1.261)
        orb(q,(.097,.126,.236),15,16)
        for h in (-.196,.196):
            tube([q+Z*h,q+Z*h+X*.153*s],.073,7,9,True)
    for i in range(4):
        y=(i-1.5)*.877
        path=[P(1.829*cos(pi*j/32),y,1.781+.634*sin(pi*j/32)) for j in range(33)]
        tube(path,.062,9,12,True)
        tube([v-Z*.044 for v in path],.023,7,9)
    for n in range(16):
        a=pi*(n+.5)/16
        p=P(1.832*cos(a),0,1.838+.626*sin(a))
        tube([p-Y*1.378,p+Y*1.373],.108,1 if n%3 else 2,10,True)
    for h in (.082,.596,1.731):
        spar([P(x,1.329,h) for x in (-1.836,1.836)],.14,.127,1,True)
        tube([P(x,1.242,h+.054) for x in (-1.841,1.841)],.018,7,9)
    for i in range(17):
        q=P((i-8)*.212,1.339,.316)
        spar([q-X*.103,q+X*.103],.102,.501,2,True)
        post(q-X*.101-Y*.071-Z*.207,.014,.441,7,False,8)
    for x in (-1.649,-.541,.541,1.649):
        q=P(x,1.316,.612)
        tube([q,q+Z*1.123],.058,9,13,True)
        for j in (0,1):ring(q+Z*(.087+.911*j),.077,.013,7,16)
    for j in range(3):
        q=P((j-1)*1.085,1.324,1.281)
        path=[q+P(.516*cos(i*pi/20),0,.434*sin(i*pi/20)) for i in range(21)]
        tube(path,.04,7,11)
        for i in range(9):
            p=path[2+i*2]+Z*.037
            tube([p,P(p.x,p.y,1.757)],.016,9,9)

def berth():
    for s in (-1,1):
        for d in (-1,1):
            p=P(s*1.091,d*.417)
            post(p,.053,.916,1,True,17)
            orb(p+Z*.94,.087,7,18)
            ring(p+Z*.081,.054,.014,9,17)
        for j in range(7):
            post(P(s*1.095,(j-3)*.112,.326),.023,.44,9,True,10)
        path=[P(s*1.091,y,.752+.119*cos(3.54*y)) for y in [j*.059 for j in range(-7,8)]]
        tube(path,.048,7,12)
        spar([P(x,s*.414,.281) for x in (-1.074,1.074)],.131,.188,1,True)
    orb(P(0,0,.408),(1.187,.526,.176),10,36)
    # Quilted wool, piped end and gently compressed pillows.
    for i in range(12):
        x=(i-5)*.137
        path=[P(x+.009*sin(8*y),y,.554+.031*cos(6*y)-.143*(abs(y)/.478)**5) for y in [j*.048 for j in range(-10,11)]]
        tube(path,.076,2 if i not in (1,10) else 9,12)
    for j in (-1,1):
        orb(P(-.832,j*.196,.617),(.209,.238,.112),10,23)

def dining():
    for s in (-1,1):
        q=X*s*.444
        oval(q,[(0,.202),(.051,.21),(.116,.103),(.56,.067),(.637,.164)],9,.768,22)
        ring(q+Z*.208,.103,.012,7,23)
    p=Z*.658
    oval(p,[(-.036,.774),(.017,.791),(.048,.775)],1,.526,39)
    tube([p+P(.78*cos(i*tau/41),.416*sin(i*tau/41),.031) for i in range(42)],.018,7,10)
    for s in (-1,1):
        q=p+X*.441*s+Z*.056
        oval(q,[(0,.111),(.028,.139),(.047,.139)],10,1,26,False)
        ring(q+Z*.042,.141,.008,7,23)
        c=q+Y*.218
        oval(c,[(0,.047),(.112,.058),(.119,.051)],10,1,23,False)
        ring(c+Z*.117,.052,.006,9,21)
    post(p,.029,.382,7,True,13)
    orb(p+Z*.392,(.112,.112,.164),15,21)
    ring(p+Z*.269,.103,.009,7,18)

def case():
    # Distressed hide valise, turned corners, twin straps, brass clasp.
    rows=[]
    for x,w,d,h in ((-.312,.119,.157,.161),(-.279,.143,.173,.178),(.279,.143,.173,.178),(.312,.119,.157,.161)):
        rows.append([P(x,w*abs(cos(a))**.34*(1 if cos(a)>0 else -1),h+d*abs(sin(a))**.34*(1 if sin(a)>0 else -1)) for a in [j*tau/28 for j in range(28)]])
    sweep(rows,1)
    for s in (-1,1):
        q=X*.21*s+Z*.179
        path=[q+P(0,.151*abs(cos(a))**.35*(1 if cos(a)>0 else -1),.177*abs(sin(a))**.35*(1 if sin(a)>0 else -1)) for a in [j*tau/28 for j in range(29)]]
        tube(path,.016,9,10,True)
        orb(q-Y*.153,(.046,.018,.037),7,12)
        lug(q-Y*.176,.013)
    tube([P(x,0,z) for x,z in ((-.104,.352),(-.094,.422),(-.073,.432),(.073,.432),(.094,.422),(.104,.352))],.016,9,9)
    orb(P(0,-.146,.181),(.061,.011,.047),7,12)

def build_puffin():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Engine',engine,P(4,0)),('Cabin',cabin,P(0,0)),('Bed',berth,P(0,3)),('Dining',dining,P(0,5)),('Case',case,P(0,6))]:
        random.seed('puffin-'+name)
        lanterns.clear()
        export('MarinePuffin'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Puffin.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
