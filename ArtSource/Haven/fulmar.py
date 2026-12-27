"""Surveyed canyon. Three eroded piers, a bronze cableway and ballasted travelling cradle.
Tower pivots are at the cable. The runner is suspended one metre below the wire."""
from soundings import *
from veranda import binding,lantern,spar
from parallax import stone

def crag():
    # Igneous stacks with recessed bands and long, drowned roots.
    for j in range(7):
        d=direction(j,7)
        base=d*1.236-Z*(.921+1.211*abs(sin(3.772*j))) if j else P(0,0)
        r=.915+.404*sin(j*.876) if j else 1.588
        grid=[]
        for k,(z,radius) in enumerate([(-65,1.452),(-32,1.27),(-12,1.713),(-7.62,1.423),(-5.4,1.284),(-4.41,1.387),
             (-4.202,1.246),(-3.49,1.24),(-2.437,1.161),(-2.271,.99),(-1.891,1.086),(-.615,.913),(-.233,.86),(-.084,.74),(.002,.376),(.012,.064)]):
            ringpath=[]
            for i in range(32):
                a=i*tau/32
                b=r*radius*(1+.089*cos(3*a+j+.086*k)+.078*sin(a*7+1.08*j+.121*k))
                lean=.356*sin(k*.242+j)
                ringpath.append(base+P(b*cos(a)+lean,b*sin(a),z+min(.274,abs(z)*.254)*sin(3*a+k*.41)))
            grid.append(ringpath)
        sweep(grid,4,True)
        if j:
            for n in range(4):
                p=base+d*(r*.851)-Z*(n*.73+.714)
                stone(p,.51,.433,.174,4,.181)
    for j in range(18):
        p=direction(j,18)*1.103-Z*.166
        orb(p,(.22,.141,.117),4,14)

def station():
    # Forked tower above two diagonal knee braces.
    for s in (-1,1):
        p=P(.627*s,0,-2.421)
        tube([p,p+Z*.291,p+Z*.457,p+P(-.224*s,0,1.48),P(.267*s,0,-.418),P(.249*s,0,.146)],
             [.167,.154,.117,.102,.114,.16],2,21,True)
        for h in (.111,.275,.422):
            ring(p+Z*h,.159,.022,7,32)
        for j in (-1,1):
            tube([p+Y*j*.681,p+Z*.126+Y*j*.648,P(.278*s,0,-.728)],.062,9,12,True)
            post(p+Y*j*.68,.102,.163,7,True,15)
        path=[p+Y*y for y in (-1.014,-.781,0,.831,1.012)]
        spar(path,.297,.18,1,True)
        lantern(P(s*.673,0,.27),.771)
    for z in (-2.246,-1.71,-1.161,-.263,.137):
        tube([P(s*(.771 if z>.01 else .552),0,z) for s in (-1,1)],.074,9,14,True)
    disc(P(0,0),[(-.173,.205),(-.118,.247),(-.081,.168),(.081,.168),(.118,.247),(.173,.205)],9,37,True)
    for j in range(10):lug(spoke(j*tau/10)*.157-Y*.181,.029,7)
    p=P(0,-.389,-1.169)
    disc(p,[(-.171,.278),(-.115,.321),(.194,.272),(.336,.264)],2,36,True)
    disc(p,[(-.207,.228),(-.179,.232)],10,35)
    for r in (.239,.277):rail(p-Y*.193,r,.015,7,36)
    for j in range(24):
        v=spoke(tau*j/24)
        tube([p+v*.213-Y*.215,p+v*(.132 if j%3==0 else .167)-Y*.215],.009,9,8)
    tube([p-Y*.23,p+spoke(.48)*.19-Y*.23],[.026,.009],6,9)
    lug(p-Y*.253,.036)
    for j in (-1,1):
        tube([p+X*.249*j,p+X*j*.331-Z*.241,P(.413*j,-.188,-1.922)],.044,7,12)
    binding(P(.464,0,-1.815),.124,5,.018)

def traveller():
    for s in (-1,1):
        p=X*s*.281+Z*.109
        disc(p,[(-.096,.142),(-.067,.152),(-.042,.081),(.042,.081),(.067,.152),(.096,.142)],9,31,True)
        rail(p-Y*.096,.114,.017,7,31)
        lug(p-Y*.124,.039,11)
        for j in (-1,1):
            q=p+Y*.139*j
            tube([q,Z*.201+Y*.139*j,Z*.064+Y*.139*j,P(0,.109*j,-.241)],.041,2,12,True)
            for k in range(8):
                orb(p+Y*j*.1+spoke(k*tau/8)*.084,.014,7,9)
    hoop(-Z*.279,X*.092,Z*.133,.029,7,27)
    p=-Z*1.396
    for n in range(13):
        a=tau*n/13
        v=P(.673*cos(a),.416*sin(a))
        tube([p+v*.84,p+v*.97+Z*.127,p+v+Z*.553],.023,9,12,True)
        if n in (1,5,8,12):tube([p+v+Z*.548,P(0,0,-.359)],.017,12,12)
    for z in (.055,.134,.416,.537):hoop(p+Z*z,X*.687,Y*.436,.026,7,47)
    sweep([[p+P(.637*cos(i*tau/48),.422*sin(i*tau/48),z) for i in range(48)] for z in (-.049,.022,.077)],0,True)
    for n in range(5):
        q=p+P(.338*cos(tau*n/5),.206*sin(tau*n/5),.174)
        orb(q,(.226,.166,.139),4,16)
    for s in (-1,1):
        v=X*.555*s
        spar([p+v-Y*.514,p+v-Y*.761],.097,.086,1,True)
    tube([p+X*.557*s-Y*.717 for s in (-1,1)],.045,7,13,True)
    binding(p-Y*.055,.08,3,.019)
    lantern(p+Y*.404+Z*.65,.569)

def specimen():
    tube([Z*z for z in (-.082,-.04,.081,.163,.18)],[.207,.251,.246,.187,.145],10,28,True)
    for z in (-.01,.091):ring(Z*z,.248,.023,7)
    for i in range(9):
        a=tau*i/9
        v=direction(i,9)
        p=Z*.176
        end=p+v*.284+Z*(.221+.061*sin(a*5))
        tube([p,p+v*.063+Z*.085,p+v*.16+Z*.137,end],[.044,.051,.023,.018],6,13,True)
        orb(end,.021,10,12)
        for j in range(3):
            q=p.lerp(end,.526+j*.18)
            tube([q,q+Z*.064,q+Z*.113-v*.04],[.023,.019,.014],6,12)
            orb(q+Z*.113-v*.04,.017,10,11)

def pennant():
    post(P(0,0),.043,.947,9,True,16)
    orb(Z*.954,.066,7,15)
    path=[]
    for j in range(13):
        p=Z*.82+X*.051*j+Y*.086*sin(.663*j)
        t=.177*(1-.925*j/12)
        path.append([p+Y*y+Z*z*t for y,z in ((.009,-1),(.009,1),(-.009,1),(-.009,-1))])
    sweep(path,6,True)
    for h in (.284,.418,.605,.947):ring(Z*h,.05,.014,10,20)

def build_fulmar():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Crag',crag,P(0,0,-2.424)),('Tower',station,P(0,0)),('Runner',traveller,P(2.88,0)),('Fragile',specimen,P(2.88,0,-1.071)),('Flag',pennant,P(0,0,.18))]:
        random.seed('fulmar-'+name)
        lanterns.clear()
        export('MarineFulmar'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Fulmar.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
