"""The public galleries. Chambered shell arches and a bent-glass lift."""
from soundings import *
from cirrus import oval

def fanlight():
    # A fan vault supported on brass and enamel-painted uprights over a curved eave.
    for s in (-1,1):
        p=X*s*1.784
        oval(p,[(-.031,.193),(.066,.213),(.119,.148),(.236,.113),(.317,.089),(2.238,.089),
                (2.321,.132),(2.446,.179),(2.473,.181)],2,1,24)
        for z,r in ((.119,.156),(.281,.108),(.471,.107),(1.543,.107),(2.249,.112),(2.362,.151)):
            ring(p+Z*z,r,.014,7,21)
        for n in range(8):
            u=P(cos(tau*n/8),sin(tau*n/8))
            tube([p+u*.095+Z*h for h in (.47,1.536)],.012,10 if n%2 else 7,7)
        for j in range(3):
            path=[p+P(-s*w,-.177*j,h) for w,h in ((0,1.973),(.164,2.381),(.444,2.643),(.661,2.731),(.924,2.793))]
            tube(path,[.069,.063,.056,.041,.031],7,11,True)
        q=p-Y*.128+Z*1.979
        orb(q,(.084,.092,.19),15,14)
        for h in (-.161,.161):ring(q+Z*h,.098,.017,9,21)
    def ledge(a,t):
        return P(1.806*cos(a),t*2-.46-.261*sin(a),2.431+.727*sin(a)+.157*sin(pi*t))
    for i in range(14):
        rows=[]
        for k in range(7):
            a=pi*(i+k/6)/14
            path=[ledge(a,j/18) for j in range(19)]
            rows.append(path+[p-Z*.046 for p in reversed(path)])
        sweep(rows,2 if i%2 else 8,True)
        tube([ledge(pi*i/14,j/23)+Z*.011 for j in range(24)],.021,7,9)
    for t in (0,.031,.91,1):
        path=[ledge(pi*j/40,t) for j in range(41)]
        tube(path,.039,7,12)
    for u in range(11):
        a=pi*(u+1)/12
        q=ledge(a,0)
        p=P(.613*cos(a),q.y-.071,2.549+.32*sin(a))
        tube([p,q],.018,10,7)
        orb(q-Y*.021,.046,15,9)

def promenade():
    # Shell-shaped rings and a rounded margin across the walking surface.
    for i in range(19):
        x=(i-9)*.1999
        p=X*x
        spar([p-Y*1.497-Z*.071,p+Y*1.497-Z*.071],.198,.127,0 if i%4 else 1,True)
    for s in (-1,1):
        for k in range(3):
            tube([P(s*1.771,y,-.06-k*.041) for y in (-1.48,1.48)],.032,9,9)
        for h in (.017,.116):
            tube([P(x,s*1.492,-h) for x in (-1.895,1.895)],.026,7,11)
        for x in (-1.72,-.916,0,.916,1.72):
            post(P(x,1.43*s,-.662),.074,.662,9,True,16)
    for u in range(2):
        p=Y*(u-.5)*1.58
        for r in (.384,.416,.519):
            ring(p+Z*.002,r,.012,9 if r<.4 else 7,37)
        path=[]
        for k in range(90):
            t=k/89;a=tau*1.37*t;r=.02+.318*t
            q=p+P(r*cos(a),r*sin(a),0)
            if k%6==0:
                tube([q,q+P(.116*cos(a-.53),.116*sin(a-.53),0)],.009,2,8)
            path.append(q)
        tube(path,.012,7,9)
    for side in (-1,1):
        p=X*side*1.269
        for j in range(8):
            q=p+P(.061*sin(.91*j),j*.334-1.25,0)
            orb(q,(.061,.101,.019),15 if j%3==0 else 2,9)

def cage():
    # The entry and exit cut through a complete sector. The side stiles carry guides.
    oval(P(0,0),[(-.166,.581),(-.133,.696),(-.082,.719),(-.031,.721),(0,.691)],2)
    for z,r in ((-.117,.711),(.004,.694),(.384,.696),(1.683,.694),(1.777,.732),(1.863,.67)):
        ring(Z*z,r,.026,7,45)
    for j in range(12):
        a=j*tau/12
        if j in (3,9):continue
        u=P(cos(a),sin(a))
        q=.698*u
        post(q,.026,1.756,9,True,11)
        for z in (.381,.817,1.656):
            post(q+Z*z,.042,.069,7,False,12)
        orb(q+Z*1.716,(.053,.053,.078),15,13)
        tube([q+Z*1.754,q*.817+Z*1.921,q*.46+Z*2.086,q*.081+Z*2.163],.026,7,10)
        tube([q*.94+Z*.047,q*.834+Z*-.131,q*.413+Z*-.24],.024,9,9)
    for s in (-1,1):
        for z in (.161,1.553):
            p=X*.768*s+Z*z
            disc(p,[(-.061,.109),(.061,.109)],7,21)
            rail(p-Y*.052,.091,.017,2,22)
    oval(Z*2.096,[(0,.134),(.053,.146),(.126,.064),(.167,.061)],9,1,27)
    ring(Z*2.226,.091,.011,7,24)

def gantry():
    for s in (-1,1):
        p=X*s*.898
        post(p,.067,4.228,2,True,19)
        for h in (.074,1.183,2.17,3.406,4.096):
            post(p+Z*h,.107,.086,9,True,19)
            ring(p+Z*h,.104,.012,7,17)
        for v in (-1,1):
            q=p+Y*(v*.138)
            tube([q,q+Z*4.217],.024,9,10)
            for n in range(7):
                tube([p+Z*(n*.561),q+Z*(n*.561+.268),p+Z*(n*.561+.54)],.018,7,9)
    tube([P(.897*cos(j*pi/34),0,4.201+.422*sin(j*pi/34)) for j in range(35)],.074,7,14,True)
    disc(Z*4.268,[(-.139,.21),(.139,.21)],9,29,True)
    for i in range(2):
        p=P(0,.139*(1-2*i),4.268)
        rail(p,.202,.024,7,26)
        for j in range(8):lug(p+spoke(j*tau/8)*.146,.023)

def build_volute():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Awning',fanlight,P(0,0)),('Floor',promenade,P(5,0)),('Lift',cage,P(9,0)),('Frame',gantry,P(12,0))]:
        random.seed('volute-'+name)
        lanterns.clear()
        export('MarineVolute'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Volute.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
