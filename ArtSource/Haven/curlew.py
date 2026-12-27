"""Breaker’s Yard. Direction +X follows the dismantling line. +Y points away."""
from soundings import *
from cirrus import oval

def ribs():
    # One station of the ballroom. Mating stations meet at the brass safety strip.
    for j in range(8):
        p=X*(j-3.5)*.1447
        spar([p-Y*.982-Z*.049,p+Y*.983-Z*.049],.143,.093,0 if j%3 else 1,True)
    for s in (-1,1):
        p=Y*.941*s
        spar([p-X*.578-Z*.131,p+X*.579-Z*.131],.117,.129,2,True)
        for j in range(8):
            q=p+X*(j-3.5)*.143-Y*.054+Z*.018
            orb(q,(.046,.062,.016),9 if j%2 else 7,10)
        for x in (-.54,.54):
            q=p+X*x
            tube([q+Z*h for h in (-.171,.059,.174,1.113,1.321,1.436)],
                 [.047,.065,.057,.041,.057,.067],2,15,True)
            for z in (.048,.206,.964,1.31,1.402):ring(q+Z*z,.063,.009,7,15)
            tube([q+Z*.937,q-Y*s*.051+Z*1.168,q-Y*s*.271+Z*1.409,q-Y*s*.531+Z*1.453],.033,7,10)
        spar([p-X*.583+Z*1.411,p+X*.582+Z*1.411],.078,.114,1,True)
        for j in range(5):
            tube([p+P(-.573+j*.23,0,1.367),p+P(-.46+j*.23,0,1.272),
                  p+P(-.347+j*.23,0,1.367)],.014,7,9)
    for x in (-.54,.54):
        path=[P(x,-.965+1.93*j/20,1.434+.203*sin(pi*j/20)) for j in range(21)]
        spar(path,.101,.101,9,True)
        for i in (3,17):rail(path[i]+Z*.073,.081,.014,7,26)
    # Polished inlay and thin opal transom.
    p=P(0,.947,.879)
    disc(p,[(-.053,.358),(.032,.375)],2,35,True)
    disc(p,[(-.065,.318),(-.053,.308)],15,32)
    for r in (.366,.311,.183,.085):rail(p-Y*.072,r,.018,9,32)
    for i in range(12):
        d=spoke(i*tau/12)
        tube([p-Y*.072+d*r for r in (.092,.332)],.011,7,8)
    for j in range(5):
        q=P((j-2)*.213,.917,.146)
        spar([q-Z*.112,q+Z*.312],.198,.075,1)
        lug(q+Z*.103-Y*.054,.024)
    for r in (.144,.288,.317):ring(P(0,0,.009),r,.009,7,31)
    for n in range(6):
        a=tau*n/6
        tube([P(r*cos(a),r*sin(a),.012) for r in (.042,.27)],.011,10,7)

def lamp():
    tube([Z*h for h in (0,-.073,-.268,-.341)],[.109,.043,.021,.055],7,12,True)
    orb(Z*-.366,(.096,.096,.163),15,20)
    for j in range(8):
        u=P(cos(tau*j/8),sin(tau*j/8))
        path=[u*r-Z*h for r,h in ((.034,.441),(.113,.478),(.219,.396),(.217,.327))]
        tube(path,.014,7,9)
        ring(path[-1],.057,.012,9,17)
        orb(path[-1]+Z*.059,(.039,.039,.079),15,12)
        tube([path[2],path[2]-Z*.131],.007,7,7)
        orb(path[2]-Z*.143,(.023,.023,.039),10,10)
    ring(Z*-.387,.219,.017,7,27)

def escapement():
    # Offset ratchet and eight tapered spokes. The wheel turns on its depth axis.
    turning(P(0,0),[(-.083,.387),(-.084,.442),(-.053,.479),(.067,.479),(.081,.451),(.061,.366)],7,57,True)
    disc(P(0,0),[(-.196,.079),(-.143,.148),(.137,.146),(.189,.079)],2,29,True)
    for j in range(31):
        a=tau*j/31
        u=spoke(a);v=spoke(a+pi*.5)
        rows=[]
        for r,w in ((.444,.037),(.501,.038),(.532,.021)):
            rows.append([u*r+v*(x*w)+Y*y for x,y in ((-.81,-.064),(.74,-.064),(1,-.051),(1,.05),
                         (.731,.064),(-.816,.064),(-1,.048),(-1,-.05))])
        sweep(rows,9,False)
        lug(u*.417-Y*.082,.014,9)
    for j in range(8):
        a=tau*j/8
        path=[spoke(a+.264*t)*(.084+.319*t) for t in (0,.25,.5,.75,1)]
        tube(path,[.041,.029,.029,.028,.041],7,11,True)
    for y,r in ((-.122,.143),(-.092,.411),(-.077,.441),(.075,.398)):rail(Y*y,r,.012,7,27)

def strop():
    for s in (-1,1):
        for t in (-1,1):
            p=P(s*.529,t*.67)
            q=P(s*.193,t*.16,1.104)
            tube([p,p+(q-p)*.131,p+(q-p)*.914,q],[.027,.02,.02,.031],12,9,True)
            rail(p,.071,.013,7,21)
            rail(q,.057,.013,7,18)
        spar([P(s*.196,-.23,1.104),P(s*.196,.23,1.104)],.078,.082,6,True)
    spar([P(-.22,0,1.11),P(.22,0,1.11)],.087,.091,6,True)
    disc(Z*1.241,[(-.061,.126),(.061,.126)],2,24)
    for v in (-1,1):
        rail(Z*1.241+Y*.067*v,.104,.014,9,23)
        lug(Z*1.241+Y*.081*v,.038,7)

def build_curlew():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Rib',ribs,P(0,0)),('Lamp',lamp,P(2,0)),('Wheel',escapement,P(4,0)),('Strop',strop,P(7,0))]:
        random.seed('curlew-'+name)
        lanterns.clear()
        export('MarineCurlew'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Curlew.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
