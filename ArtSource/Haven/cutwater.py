"""Swept prow and tumblehome, pilothouse ribs, twin air drums, long
scuppers and a retracting door around Plover's light-driven mural."""
from soundings import *
from veranda import spar,binding,lantern

def stem():
    # Splayed bow. Leave the two-metre passage either side of the centreline clear.
    rows=[(5.898,3.38,3.548,2.621,-3.991),(6.368,3.236,3.653,2.379,-3.739),
          (7.187,2.93,3.847,2.164,-3.143),(7.906,2.518,4.056,1.667,-1.918),
          (8.615,1.865,4.182,1.438,-.063),(9.136,1.276,4.377,1.06,1.742),
          (9.61,.463,4.461,.351,3.026),(9.724,.119,4.414,.118,3.741)]
    for s in (-1,1):
        def edge(row,t):
            y,w,top,g,base=row
            return P(s*(g+(w-g)*t+.114*sin(t*pi)),y,base+(top-base)*t)
        for j in range(11):
            strips=[]
            for row in rows:
                a,b=edge(row,j/11+.003),edge(row,(j+1)/11-.003)
                strips.append([a,b,b-X*s*.084,a-X*s*.084])
            if j<=2 or j>=8 or j==5:
                sweep(strips,(0,9,2)[j%3],True)
        for ratio in (0,.279,.532,.738,1):
            path=[edge(row,ratio) for row in rows]
            tube(path,.058 if ratio<1 else .122,7 if ratio<.36 else 9,13,True)
        for i in (1,2,3,4,5):
            path=[edge(rows[i],k/12) for k in range(13)]
            spar(path,.122,.119,0,True,Y)
            for j in (1,6,11):
                orb(path[j]+X*s*.065,.047,7,10)
        tube([P(s*x,y,z) for x,y,z in ((2.64,5.9,-4),(2.28,6.49,-3.679),
             (1.971,7.284,-3),(1.735,8.131,-2.341),(1.691,8.703,-1.76))],.12,9,13,True)
        # A raised but stripped sheer rail and fairlead with visible hawse chain.
        rim=[edge(row,1) for row in rows]
        tube([p+Z*.426 for p in rim],.041,0,12)
        for p in rim[:-1]:post(p,.027,.445,7,True,11)
        c=P(2.526*s,8.037,3.339)
        hoop(c,Y*.289,Z*.331,.065,7,24)
        for k in range(6):
            p=c+P(s*.084,.067*k,-.134*k)
            hoop(p,Z*.108,(X if k%2 else Y)*.052,.021,9,12)
    tube([P(0,9.386,3.036),P(0,9.767,4.227),P(0,10.37,5.117)],[.193,.137,.076],9,18,True)
    lantern(P(0,10.36,5.377),.885)
    # Stamp boards run down the inside of the port bow. Leave both ends open.
    for i in (-1,0,1):
        z=i*2.52
        root=P(-1.625,6.182,z)
        for s in (-1,1):
            p=P(-1.625,5.959,z+s*1.234)
            spar([p,root+Z*s*.396,root],.175,.149,0,True,X)
            tube([p,root+Z*.221*s],.039,7,10)
        disc(root,[(0,.163),(.164,.148),(.231,.202)],9,22,True)
        for a in (-.62,.62):
            spar([root+Z*a,P(-2.636,6.179,z+a)],.097,.103,9,True)
            hoop(root+Z*a,X*.083,Y*.087,.014,7,16)
    # Keel skids alternate between solid ribs and tapered, doubled stringers.
    for x in (-2.27,-.83,0,.83,2.27):
        r=.117 if x else .205
        spar([P(x,y,-3.984-.117*cos(y*.239)) for y in (-6,-5,-2.62,-1,0,1.67,3.29,5.41,6)],r,.169,0,True)
        for y in (-4.79,-1.791,1.429,4.792):
            post(P(x,y,-4.163),r*.68,.253,9,True,13)
    for j in range(7):
        y=-5.8+j*1.919
        tube([P(s*1.18,y,-4.12+.041*s*s) for s in (-2.2,-1.52,-.83,0,.83,1.52,2.2)],.065,9,11,True)
    # Foredeck strips narrow continuously to the prow.
    for i in range(7):
        for j in range(3):
            p,w,z,*_=rows[i];q,k,r,*_=rows[i+1]
            f=(j+.5)/3
            a=p+(q-p)*f;half=w+(k-w)*f-.019;h=z+(r-z)*f
            spar([P(s*half,a,h-.087) for s in (-1,1)],(q-p)*.318,.096,1 if j%2 else 0,True)

def stern():
    for s in (-1,1):
        for level,w in ((-3.794,2.583),(-1.267,3.364),(1.263,3.533),(3.766,3.506)):
            path=[P(w*s*cos(j*pi/24),-5.979-1.665*sin(j*pi/24),level+.09*sin(j*pi/24)) for j in range(13)]
            spar(path,.186,.179,9,True)
            tube([a+Z*.099 for a in path],.032,7,10)
            for j in (2,5,8,11):
                spar([path[j],P(path[j].x,-5.86,level)],.134,.109,0,True)
        for k in range(3):
            p=P(s*2.118,-5.771,k*2.52-2.52)
            post(p-Z*1.207,.251,2.267,9,True,18)
            for z in (-1.096,-.636,.646,.947):post(p+Z*z,.273,.091,7,False,16)
            disc(p,[(-.371,.103),(-.172,.207)],11,18,True)
            if s>0:disc(p,[(-.534,.14),(-.497,.186),(-.328,.114)],7,21,True)
            tube([p+Z*.768,p+X*s*.281+Z*.73,p+X*s*.439+Z*.526,p+X*s*.516-Z*.713],.057,7,11)
        tube([P(2.394*s,-6.524,-2.746),P(2.761*s,-6.521,-.585),
             P(2.933*s,-6.487,1.997),P(2.851*s,-6.411,3.897)],.127,0,14,True)
        for j in range(8):
            p=P(3.612*s,-5.6+j*.383,3.674)
            if j in (1,3,5):continue
            tube([p,p+P(s*.143,-.138,.481)],[.072,.023],0,9)
        # Broken wheelhouse arch and evaporator vent over the stern.
        post(P(s*2.597,-4.161,3.496),.361,1.198,9,True,19)
        v=P(s*2.597,-4.161,4.481)
        tube([v+P(0,.451*(1-cos(j*pi/16)),.557*sin(j*pi/16)) for j in range(9)],
            [.342+.018*j for j in range(9)],9,22,True)
        rail(v+P(0,.452,.557),.497,.042,7,24)
        disc(v+P(0,.457,.557),[(-.031,.416),(.046,.415)],11,20)
        for z in (-.127,-.084,.01):ring(v+Z*z,.364,.018,7,24)
    for y in (-5.413,-2.532):
        spar([P(3.682*sin(t*pi/36),y,3.594+1.942*cos(t*pi/36)) for t in range(-18,19)],.171,.176,0,True,Y)
        for i in (-1,1):
            spar([P(i*1.37,y,3.994),P(i*1.37,y,5.351)],.108,.113,9,True,Y)
    for j in (-12,-10,-9,-8,-7,-6,-5,-4,-3,3,4,6,7,8,10,11,12):
        p=P(3.682*sin(j*pi/36),-5.663,3.61+1.942*cos(j*pi/36))
        spar([p,p+Y*(3.471 if j not in (-9,6) else 2.21)],.269,.107,2 if j%3 else 0,True)

def portal():
    # Sun door is on a carriage. Behind the shutter, two fire fish circle a pearl.
    for s in (-1,1):
        p=X*(s*.95)
        spar([p-Z*1.219,p+Z*1.107],.181,.194,9,True,Y)
        for z in (-1,-.046,.848):
            lug(p+Z*z-Y*.124,.062)
    for y in (1.059,.376):
        for s in (-1,1):
            q=P(.96*s,y)
            spar([q-Z*1.191,q+Z*1.157],.132,.157,0,True,Y)
    for s in (-1,1):
        spar([P(-1,0,s*.949),P(1.792,0,s*.949)],.118,.119,7,True)
    rail(P(0,.093),.888,.112,9,56)
    disc(P(0,1.111),[(-.01,.912),(.127,.943)],11,51,True)
    for j in range(24):
        a=spoke(j*tau/24)
        orb(Y*1.064+a*.797,.032,7,10)
    for k in (0,1):
        a=k*pi
        for i in range(7):
            point=Y*(1.04-i*.009)+spoke(a+i*.188)*.491
            orb(point,(.197-i*.023,.065,.148-i*.016),6 if k==0 else 8,16)
        orb(Y*.945+spoke(a-.095)*.503,.041,15,11)
        for sign in (-1,1):
            tube([Y*.981+spoke(a+1.064)*.497,Y*.96+spoke(a+1.559)*(.47+sign*.166)],[.018,.096],7,14)
    orb(Y*.953,(.169,.13,.169),15,21)

def build_cutwater():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Prow',stem,P(0,0)),('Stern',stern,P(0,0)),('Iris',portal,P(-1.341,4.651,-2.53))]:
        random.seed('cutwater-'+name)
        lanterns.clear()
        export('MarineCutwater'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Cutwater.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
