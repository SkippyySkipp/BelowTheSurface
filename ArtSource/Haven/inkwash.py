"""Blacktip juvenile. Centre of buoyancy at origin, nose +Y.
Fins follow spanwise tapered elliptical sections with subterminal caudal
notch, separate movable lower jaw and five paired gill openings."""
from soundings import *
from demitasse import loft

def foil(rows,axis,across,c,tip=True):
    skin=[]
    for i,(p,chord,width,camber) in enumerate(rows):
        pts=[]
        for k in range(28):
            a=tau*k/28
            u=cos(a)
            pts.append(p+axis*(.5*chord*u)+across*(width*sin(a)*(1+.36*u)+camber*(1-u*u)))
        skin.append(pts)
    split=len(rows)-3 if tip else len(rows)
    sweep(skin[:split+1],c,True)
    if tip:sweep(skin[split:],11,True)

def shark():
    # Sagging belly, narrow caudal keel, raised shoulder, sloping rostrum.
    rows=[(-1.128,.027,.042,.033),(-1.042,.046,.063,.018),(-.906,.047,.061,.008),
          (-.748,.068,.092,.005),(-.615,.091,.116,.009),(-.436,.118,.151,.009),
          (-.236,.146,.177,.003),(.041,.179,.211,-.004),(.226,.191,.222,-.011),
          (.447,.195,.219,-.009),(.662,.184,.199,.001),(.819,.166,.169,.012),
          (.948,.143,.127,.015),(1.045,.121,.085,.024),(1.122,.097,.058,.026),
          (1.181,.061,.036,.024),(1.201,.012,.009,.025)]
    body=[]
    # Four-dimensional interpolation of the separate vertical centreline.
    samples=list(loft([r[:3] for r in rows],4))
    mid=list(loft([(r[0],0,r[3]) for r in rows],4))
    for j,(y,r,h) in enumerate(samples):
        cross=[]
        for k in range(48):
            a=tau*k/48
            bulge=1+.088*cos(2*a)+.053*sin(a*2)*max(0,-y-.49)
            cross.append(P(r*cos(a)*bulge,y,h*sin(a)+mid[j].z))
        body.append(cross)
    sweep(list(reversed(body)),4,True)
    # Triangular first dorsal and low second dorsal.
    foil([(P(0,y,z),c,w,.001) for y,z,c,w in
         ((.116,.166,.514,.047),(.127,.204,.432,.033),(.077,.293,.298,.024),
          (.006,.407,.182,.017),(-.057,.489,.112,.011),(-.118,.54,.087,.007),
          (-.151,.554,.05,.004),(-.17,.555,.007,.001))],Y,X,4)
    for side in (-1,1):
        foil([(P(0,y,z*side),c,w,0) for y,z,c,w in
             ((-.694,.065,.231,.024),(-.693,.101,.181,.019),(-.715,.133,.141,.015),
              (-.743,.161,.108,.01),(-.772,.181,.077,.007),(-.816,.194,.015,.002))],Y,X*side,4)
    # Each lobe has a curved leading edge and a scalloped terminal margin.
    foil([(P(0,y,z),c,w,.0) for y,z,c,w in
         ((-1.009,.011,.291,.048),(-1.088,.07,.281,.041),(-1.173,.129,.256,.035),
          (-1.256,.201,.223,.026),(-1.349,.29,.17,.021),(-1.446,.361,.111,.012),
          (-1.492,.392,.071,.009),(-1.531,.418,.097,.006),(-1.59,.453,.067,.004),
          (-1.656,.478,.008,.001))],Y,X,4)
    foil([(P(0,y,z),c,w,.0) for y,z,c,w in
         ((-1.043,.027,.208,.038),(-1.119,-.043,.213,.033),(-1.148,-.108,.176,.026),
          (-1.196,-.163,.124,.017),(-1.249,-.218,.086,.011),(-1.317,-.284,.071,.008),
          (-1.373,-.301,.012,.001))],Y,-X,4)
    for s in (-1,1):
        foil([(P(s*x,y,z),c,w,.0) for x,y,z,c,w in
             ((.112,-.323,-.107,.238,.019),(.156,-.375,-.139,.21,.017),
              (.185,-.421,-.171,.137,.011),(.221,-.481,-.192,.031,.004))],Y,Z,4,False)
        # Gill rims and openings conform to the shoulder instead of floating on a plate.
        for j in range(5):
            path=[]
            y=.49+j*.043
            for i in range(13):
                m=i/12
                z=.064-m*(.168-j*.004)
                x=.211-j*.0025-.0015*cos(m*pi)-.457*z*z
                path.append(P(s*x,y-.012*sin(m*pi)-.009*m,z))
            tube(path,[.0015+.004*sin(pi*i/12) for i in range(13)],11,8)
            tube([p+Y*.007+X*s*.001 for p in path],.0024,4,7)
        p=P(.154*s,.939,.038)
        orb(p,(.022,.034,.033),4,21)
        orb(p+X*.012*s,(.017,.023,.02),9,19)
        orb(p+X*.019*s,(.013,.017,.017),11,21)
        orb(p+P(.031*s,.002,.007),.0036,10,10)
        orb(P(.083*s,1.125,-.008),(.007,.021,.005),11,14)
        tube([P(s*x,y,z) for x,y,z in
            ((.136,.876,-.085),(.117,.919,-.091),(.086,.978,-.074),(.061,1.012,-.062),
             (.027,1.036,-.053),(0,1.041,-.05))],.006,11,11)
        # Lateral sensory line with a shallow downturn behind the first dorsal.
        for j in range(24):
            k=11+j
            p=body[k][1 if s>0 else 23]
            orb(p,(.002,.0034,.0018),10,8)

def jaw():
    orb(P(0,.081,0),(.119,.129,.037),10,22)
    for s in (-1,1):
        for j in range(10):
            t=j/10
            p=P(s*.112*cos(pi*t/2),.091+.115*sin(pi*t/2),.012)
            tube([p,p+Z*.018-Y*.006],[.006,.0007],10,10,True)

def wing():
    foil([(P(x,y,z),c,w,.004) for x,y,z,c,w in
         ((0,0,.004,.349,.037),(.074,-.024,-.01,.37,.033),(.172,-.087,-.035,.303,.026),
          (.29,-.201,-.062,.231,.018),(.406,-.349,-.106,.156,.013),(.452,-.413,-.113,.112,.01),
          (.512,-.482,-.125,.068,.006),(.541,-.537,-.121,.012,.002))],Y,Z,4)
    for j in range(9):
        p=P(.174+.024*j,-.165-.027*j,-.025-.0067*j)
        orb(p,.003,10,9)

def build_inkwash():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Body',shark,P(0,0)),('Jaw',jaw,P(0,.846,-.112)),('Wing',wing,P(.124,.451,-.092))]:
        random.seed('inkwash-'+name)
        lanterns.clear()
        export('MarineInkwash'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Inkwash.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
