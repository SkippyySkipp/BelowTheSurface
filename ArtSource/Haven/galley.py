"""Saltglass icebox, stove, service board and copper chowder pan."""
from vitrine import *

def chest():
    # Insulated carcase with rolled brass edges, enamel liner, ventilated base and wire shelves.
    for s in (-1,1):
        for j in (-1,1):
            p=P(s*.31,j*.249)
            tube([p+Z*h for h in (0,.019,.047,.109,.143)],[.053,.071,.064,.043,.058],9,16,True)
    for z,w,d,h,c in [(.11,.381,.301,.157,11),(.237,.397,.318,.033,7),(.266,.384,.304,.066,2),
                      (1.574,.383,.306,.067,2),(1.627,.398,.319,.032,9),(1.656,.382,.31,.057,2)]:
        mould(P(0,0,z),w,d,.078,h,c,True)
    mould(P(0,.272,.306),.346,.028,.026,1.28,10,True)
    for x in (-.356,.356):
        mould(P(x,0,.288),.035,.308,.026,1.321,11,True)
        a=P(x,-.295,.331)
        post(a,.017,1.249,7,False,18)
        for z in (.571,.963,1.315):lug(P(x,-.307,z),.009)
    for k in range(3):
        p=P(0,-.301,.152+k*.036)
        beam(p-X*.306,p+X*.306,.014,.014,9,False)
        for s in (-1,1):lug(p+X*s*.297-Y*.006,.009)
    for k in range(4):
        h=.342+k*.301
        for j in range(10):
            a=P(0,-.207+j*.048,h)
            tube([a-X*.334,a+X*.334],.0052,9,7)
        for x in (-.293,.293):
            tube([P(x,-.23,h),P(x,.253,h)],.008,11,8)
        beam(P(-.337,-.254,h),P(.337,-.254,h),.044,.031,7,False)
    p=P(0,.183,1.543)
    orb(p,(.154,.041,.034),15,22)
    for i in range(6):
        y=i*.041-.102
        tube([p+X*y-Y*.042,p+X*y-Z*.043,p+X*y+Y*.042],.004,9,6)

def hatch():
    # Pivot is at the left edge. Gasket, handles and wire bins travel with the panel.
    a=P(.382,0,.284)
    mould(a,.391,.058,.049,1.36,2,True)
    mould(a+Y*.052+Z*.039,.32,.017,.015,1.278,11,True)
    mould(a+Y*.067+Z*.062,.298,.011,.01,1.23,10)
    for h in (.393,.926,1.459):
        p=P(.008,0,h)
        post(p,.043,.109,9,False,24)
        post(p-Z*.019,.048,.027,7,False,24)
        post(p+Z*.102,.048,.026,7,False,24)
    for k in range(4):
        p=P(.383,.077,.422+k*.29)
        mould(p+Y*.026,.249,.047,.039,.023,9)
        tube([p-X*.241,p-X*.241+Y*.071,p+X*.241+Y*.071,p+X*.241],.006,7,9)
    p=P(.652,-.058,.933)
    path=[p+P(0,y,z) for y,z in [(0,-.287),(-.081,-.266),(-.102,-.208),(-.102,.208),(-.081,.266),(0,.287)]]
    tube(path,[.042,.024,.018,.018,.024,.042],7,16,True)
    post(p-Y*.102-Z*.194,.024,.388,11,False,19)
    for z in (-.17,-.148,.148,.17):post(p-Y*.102+Z*z,.026,.01,9,False,19)
    dial=P(.384,-.073,1.355)
    disc(dial,[(-.016,.095),(.023,.111)],11,32)
    rail(dial-Y*.012,.109,.012,7,36)
    for j in range(14):
        v=spoke((j/13-.5)*3.84)
        tube([dial-Y*.019+v*.063,dial-Y*.019+v*.087],.0024,10,7)
    tube([dial-Y*.022,dial+spoke(-.84)*.082-Y*.022],.005,7,9)
    lug(dial-Y*.026,.011,7)
    for z in (.362,.389,1.532):
        a=P(.39,-.058,z)
        tube([a-X*.351,a+X*.351],.008,9,8)

def stove():
    for s in (-1,1):
        for j in (-1,1):
            p=P(s*.32,j*.239,0)
            tube([p+Z*z for z in (0,.067,.13,.713,.78,.896)],[.057,.069,.047,.034,.053,.064],0,18,True)
            post(p+Z*.123,.051,.033,9,False,16)
    for z in (.174,.772):
        mould(Z*z,.369,.287,.083,.083,0,True)
    mould(Z*.844,.407,.318,.09,.048,7,True)
    mould(Z*.889,.397,.31,.081,.053,11,True)
    for x in (-.242,-.067,.119):
        p=P(x,-.293,.809)
        disc(p,[(-.049,.036),(-.026,.047),(.009,.045)],9,16)
        lug(p-Y*.051,.017,7)
    for k in range(5):
        p=Z*(.262+k*.022)
        post(p,.187,.019,10,False,26)
        ring(p+Z*.018,.186,.006,7,22)
    p=Z*.953
    for r in (.108,.159,.208):ring(p,r,.013,9,28)
    for i in range(6):
        d=X*cos(i*tau/6)+Y*sin(i*tau/6)
        tube([p+d*.073,p+d*.174+Z*.021,p+d*.246],[.008,.016,.012],11,9)
    # Enamel order board with top clips, folded tickets and a built-in menu lamp.
    for s in (-1,1):
        post(P(s*.322,.269,.919),.023,.769,9,True,17)
    mould(P(0,.268,1.193),.356,.034,.029,.472,0,True)
    mould(P(0,.239,1.224),.318,.019,.015,.408,11)
    for k in range(3):
        p=P((k-1)*.191,.207,1.333)
        beam(p,p+Z*(.21-.019*(k%2)),.144,.009,10,False,.008,Y)
        for j in range(3):
            a=p-Y*.006+Z*(.041+.038*j)
            tube([a-X*.057,a+X*(.035+.018*sin(j+k))],.004,9,7)
        lug(p+Z*.183-Y*.008,.019,7)
    p=P(0,.154,1.694)
    tube([p-X*.334,p+X*.334],.053,7,14)
    tube([p-X*.299-Z*.039,p+X*.299-Z*.039],.024,15,14)

def pan():
    tube([Z*h for h in (0,.018,.056,.178,.19)],[.109,.151,.186,.213,.211],9,40,True)
    for h,r in [(0,.118),(.051,.183),(.19,.212)]:ring(Z*h,r,.009,7,33)
    post(Z*.191,.201,.004,11,False,42)
    for s in (-1,1):
        path=[P(x*.145,.116+sin(.5*pi*(1+x))*.163,.137) for x in (-1,-.77,-.4,0,.4,.77,1)]
        tube([P(v.x,s*v.y,v.z) for v in path],.016,11,11)
    for k in range(5):
        p=P(.106*sin(tau*k/5),.093*cos(tau*k/5),.191)
        orb(p,(.046,.038,.011),10 if k%2 else 9,12)

def lid():
    tube([Z*h for h in (0,.008,.034,.06)],[.208,.222,.179,.052],7,35,True)
    post(Z*.054,.017,.041,9,False,15)
    orb(Z*.106,(.048,.048,.024),11,19)
    ring(Z*.025,.196,.005,9,31)

def build_galley():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,off in [('Chest',chest,P(0,0)),('Hatch',hatch,P(-.382,-.363)),('Stove',stove,P(.828,0)),
                        ('Pan',pan,P(.828,0,.98)),('Lid',lid,P(.828,0,1.174))]:
        random.seed('galley-'+name)
        lanterns.clear()
        lanterns.extend([(0,.183,1.543,.46),(0,.154,1.694,.64)])
        export('MarineGalley'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=off
            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Galley.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
