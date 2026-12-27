"""Field brush, acorn barnacles, coir flower bed and two kinds of hitchhikers."""
from soundings import *

def brush():
    # The flat tuft faces down. Split steam-bent spine and oiled handle.
    for x in (-.053,0,.053):
        tube([P(x*.36,-.33,.097),P(x*.58,-.22,.098),P(x*.72,-.076,.112),P(x,.017,.116),P(.93*x,.112,.113),P(.69*x,.147,.101)],
            [.025,.032,.016,.035,.031,.014],1,16,True)
    for k in range(8):
        c=-.264+k*.012
        tube([P(.049*cos(j*tau/26),c,.099+.036*sin(j*tau/26)) for j in range(27)],.0065,11 if k%4 else 7,8)
    ring(P(0,-.356,.1),.037,.008,7,28)
    for a in range(6):
        for b in range(9):
            if (a-2.5)**2+(b-4)**2*.38>10:continue
            x=(a-2.5)*.021
            y=(b-4)*.019+.048
            p=P(x,y,.102)
            tube([p,p-Z*.024,p*1.1-Z*.077,p*1.18-Z*(.117+.004*cos(a*2+b))],
                [.009,.011,.008,.006],10 if a%2 else 6,8)
    for x in (-.067,.067):
        for y in (.012,.078):
            orb(P(x,y,.143),.009,7,9)

def colony():
    for k in range(9):
        a=k*2.4
        p=P(cos(a),sin(a),0)*(.043*math.sqrt(k))
        r=.053-.0029*k
        clamshell=[]
        for h,w in ((0,.83),(.13,1),(.71,.823),(1.15,.566),(1.27,.501),(1.23,.39),(.51,.343)):
            loop=[]
            for i in range(30):
                t=tau*i/30
                teeth=cos(5*t+k)
                loop.append(p+P(cos(t)*w*(1+.061*teeth)+h*.17,sin(t)*w*(1+.093*teeth),h*(1+.112*teeth))*r)
            clamshell.append(loop)
        sweep(clamshell,10 if k%3 else 9)
        orb(p+Z*.714*r+X*.125*r,(r*.43,r*.42,r*.233),11,12)
        for j in range(5):
            u=P(cos(.2*k+j*tau/5),sin(.2*k+j*tau/5),0)
            tube([p+u*r*.97+Z*r*.063,p+u*r*.83+Z*r*.623+X*.093*r,p+u*r*.527+Z*1.26*r+X*.19*r],[r*.079,r*.043,r*.021],7,6)

def bed():
    for k in range(23):
        a=tau*k/23
        u=P(cos(a),sin(a),0)
        tube([Z*.062,u*.2+Z*.074,u*.462+Z*.056,u*.647-Z*.016],[.042,.054,.074,.036],8 if k%5 else 1,9,True)
    for k in range(8):
        tube([P(cos(j*tau/69),sin(j*tau/69),0)*(.187+k*.063)+Z*(.154-.09*(k/7)**2+.016*cos(23*j*tau/69+k*pi)) for j in range(70)],
             .019,7 if k%3==0 else 9,8)

def spire():
    for i in range(13):
        a=i*2.4
        u=P(cos(a),sin(a),0)
        p=u*(.127*math.sqrt(i))
        h=.236+.178*(.5+.5*cos(i*4.74))
        grid=[]
        for k,r in ((0,.061),(.3,.053),(.73,.036),(.97,.052),(1,.048),(.97,.031),(.77,.023)):
            grid.append([p+Z*(k*h)+u*k*k*.121+P(cos(j*tau/16),sin(j*tau/16),.063*cos(j*tau/16*5))*r for j in range(16)])
        sweep(grid,2 if i%3 else 6)
        ring(p+Z*h+u*.121,.041,.007,10,16)
        for k in range(3):orb(p+Z*h*(.471+k*.146)+u*(.081+.018*k),.019,10,9)

def crown():
    for i in range(9):
        u=P(cos(i*2.4),sin(i*2.4),0)
        p=u*(.141*math.sqrt(i))
        bulb=p+Z*(.281+.11*sin(i*4))+u*.094
        tube([p,p+Z*.152,bulb],[.062,.041,.051],8,12,True)
        for j in range(13):
            v=P(cos(j*tau/13),sin(j*tau/13),0)
            tube([bulb-Z*.041,bulb+v*.065,bulb+v*.123+Z*.083,bulb+v*.109+Z*.138],[.018,.023,.009,.004],10 if j%3 else 6,7)
        orb(bulb+Z*.029,.052,7,15)

def build_pipit():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Brush',brush,P(-2,0)),('Acorn',colony,P(-1.48,0)),('Coir',bed,P(-.41,0)),('Sponge',spire,P(.91,0)),('Crown',crown,P(2.2,0))]:
        random.seed('pipit-'+name)
        lanterns.clear()
        export('MarinePipit'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Pipit.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
