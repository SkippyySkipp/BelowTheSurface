"""Oriel. The missing court of the tide scribes. Stacked coral limestone
voussoirs with silver fan inlays, shell flutes and a three-piece tide calendar."""
from soundings import *

def flutes(p,h=4):
    for z,r,d,c in ((0,1.139,.232,4),(.214,1.027,.222,9),(.421,.889,.139,4),
        (.54,.734,h-1.08,4),(h-.56,.91,.169,7),(h-.422,1.07,.197,4),(h-.24,1.121,.238,4)):
        post(p+Z*z,r,d,c,True,27)
    for k in range(14):
        u=direction(k,14)
        tube([p+u*r+Z*z for r,z in ((.743,.551),(.75,.783),(.721,h*.67),(.731,h-.822),(.782,h-.547))],
            [.083,.136,.111,.114,.07],4 if k%2==0 else 8,13,True)
        orb(p+u*.977+Z*.331,(.062,.062,.091),7,13)
    for z in (.621,h-.651):ring(p+Z*z,.842,.044,7,32)

def district():
    # Concentric arcade stones. Offset joints and vary corner wear.
    for row in range(3):
        r=1.431+row*1.191
        count=8+4*row
        for k in range(count):
            if (k,row) in ((2,2),(9,2),(12,2),(5,1)):continue
            a=tau*(k+.317*row)/count
            b=tau*(k+.986+.317*row)/count
            z=.317-row*.151
            def cut(t):
                d=P(cos(t),sin(t))
                return [d*(r+u)+Z*(z+h) for u,h in ((.019,-.379),(.027,-.062),(.089,-.014),
                    (1.069,-.014),(1.147,-.072),(1.16,-.37))]
            sweep([cut(a+(b-a)*t/5) for t in range(6)],4 if k%5 else 9,True)
    post(-Z*.12,1.48,.58,4,True,44)
    for i in range(5):ring(Z*.451,.42+.232*i,.029,7,47)
    for i in range(7):
        d=direction(i,7)
        tube([d*r+Z*.47 for r in (.09,.161,.286,.391)],[.015,.041,.042,.013],8,12)

def slab(p,a,b):
    def polygon(t):
        return [p+spoke(t)*r+Y*d for r,d in ((3.7,-.309),(3.751,-.553),(3.874,-.634),(4.744,-.623),
                (4.839,-.483),(4.856,.508),(4.767,.672),(3.833,.618),(3.7,.435))]
    sweep([polygon(a+(b-a)*j/6) for j in range(7)],4,True)
    u=spoke((a+b)*.5)
    v=spoke((a+b)*.5+pi*.5)
    q=p+u*4.249-Y*.641
    for s in (-1,1):
        tube([q+u*(.39*cos(pi*j/15))+v*s*.184*sin(pi*j/15) for j in range(16)],.032,7,10)
    orb(q,(.093,.055,.186),15,16)

def arch():
    for s in (-1,1):
        flutes(P(s*4.21,0),4.912)
        p=P(s*4.196,0,5.016)
        for j in range(6):
            a=.173*j
            path=[p+P(s*(sin(a)*t+.33*t*t),.083*t,.85*cos(a)*t) for t in (0,.35,.93,1.4,1.763,1.873)]
            tube(path,[.123,.17,.134,.119,.082,.019],7 if j%2 else 4,14,True)
    p=Z*4.832
    for i in range(17):slab(p,-pi/2+i*pi/17,-pi/2+(i+.982)*pi/17)
    for r in (3.839,4.717):
        tube([p+spoke(-pi*.5+i*pi/56)*r-Y*.636 for i in range(57)],.053,7,13)
    # Channeled keystone.
    disc(p+Z*4.36,[(-.936,.417),(-.854,.52),(-.415,.542)],8,28,True)
    rail(p+Z*4.36-Y*.93,.437,.061,7,34)
    orb(p+Z*4.36-Y*.954,.257,15,19)

def plinth():
    flutes(P(0,0),2.42)
    for k in range(11):
        a=(k-5)*.182
        p=Y*.296+Z*2.693
        v=spoke(a)
        tube([p+v*r for r in (.15,1.09,1.39,1.711,1.923)],[.042,.098,.133,.114,.013],4 if k%2 else 9,14,True)
    post(Z*2.37,.519,1.16,8,True,18)

def seal(n=0):
    # Moon, wave and flame are visible from several metres. Each tablet also
    # carries a different number of pearls on its outside lip.
    disc(P(0,0),[(-.203,.809),(-.186,.932),(-.071,.951),(.194,.939),(.236,.778)],4,41,True)
    disc(Y*-.219,[(0,.699),(.056,.772)],8,37,True)
    rail(-Y*.202,.778,.07,7,46)
    rail(-Y*.236,.676,.026,9,42)
    m=-Y*.271
    if n==0:
        edge=[m+spoke(.627+j*.183)*.47 for j in range(28)]
        edge.extend([m+spoke(-.728-j*.107)*.482+Z*.278 for j in range(17)])
        tube(edge,.043,15,12)
    if n==1:
        for k in (0,1):
            tube([m+P((j-15)*.033,0,.112*sin((j-15)*.259)+k*.254-.11) for j in range(31)],.042,15,13)
    if n==2:
        for i in (-1,1):
            tube([m+P(.36*i*sin(t*pi)*(1-t*.663)+.117*sin(t*t*tau),0,t*.92-.46)
                for t in (j/30 for j in range(31))],.046,15,13)
        orb(m-Z*.143,(.073,.061,.137),7,15)
    for j in range((2,3,1)[n]):
        orb(m+spoke(pi+(j-.5*((2,3,1)[n]-1))*.366)*.801,.094,15,15)
    for j in range(-5,6):lug(m+spoke(j*.397)*.861,.043,9)

def loom():
    # Two branches support the consoles above the eaves of the lower portico.
    for s in (-1,1):
        path=[P(s*x,0,z) for x,z in ((.932,0),(.929,.323),(.682,.619),(.739,1.096),(1.161,1.417),(1.487,1.689))]
        tube(path,[.343,.253,.188,.175,.215,.141],4,22,True)
        for z in (.129,.286):
            ring(P(.938*s,0,z),.335,.026,7,26)
    for i in range(-1,2):
        post(P(i*1.223,0),.299,1.761,8,True,19)
        for z in (.153,.96,1.116,1.347):
            ring(P(i*1.223,0,z),.306,.04,9,26)
    spar([P(x,0,1.216) for x in (-1.487,1.487)],.517,.194,7,True)

def build_oriel():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Mosaic',district,P(0,0)),('Arch',arch,P(0,-7)),('Crown',plinth,P(-8,1)),('Moon',seal,P(-8,.46,3.22)),('Wave',lambda:seal(1),P(8,.46,3.22)),('Flame',lambda:seal(2),P(0,8.46,3.22)),('Loom',loom,P(0,-4))]:
        random.seed('oriel-'+name)
        lanterns.clear()
        export('MarineOriel'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Oriel.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
