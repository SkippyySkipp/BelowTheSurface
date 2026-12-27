"""Passenger liner, shipyard bridge, underwater cinema rig and the nursery rotunda."""
from soundings import *
from veranda import spar

def hullpath(t,z,beam):
    y=t*9.2-4.6
    w=beam*(.077+.923*max(0,sin(pi*(.137+.858*t)))**.53)
    return w,y,z+.174*(2*t-1)**4
def liner():
    rings=[]
    for j in range(49):
        ring=[]
        for s in (1,-1):
            profile=[(-.51,.348),(-.412,.727),(-.288,.917),(-.076,1.054),(.52,1.113),(1.044,1.088)]
            for z,w in profile[::s]:
                x,y,h=hullpath(j/48,z,w)
                ring.append(P(x*s,y,h))
        rings.append(ring)
    sweep(rings,11)
    for s in (-1,1):
        for z,w,c in ((.017,1.071,9),(.876,1.102,10),(1.039,1.105,7),(1.316,1.099,9)):
            points=[]
            for j in range(48):
                x,y,h=hullpath(j/47,z,w)
                p=P(x*s,y,h)
                points.append(p)
                if j%2==0 and z>1.2:
                    post(p-Z*.26,.013,.276,9,True,9)
                    if j>=2 and j<43:
                        q=p-Z*.771
                        tube([q-X*s*.032,q+X*s*.034],.081,7,14)
                        tube([q+X*s*.035,q+X*s*.047],.059,15,12)
            tube(points,.024 if w<1.1 else .031,c,9)
    for j in range(11):
        spar([P(.125*(j-5),-3.48,1.077),P(.125*(j-5),2.941,1.077)],.121,.068,1,True)
def salon():
    for j in range(2):
        z=j*.591
        for side in (-1,1):
            x=side*.721*(1-.17*j)
            spar([P(x,-1.653,z+.267),P(x,1.653,z+.267)],.123,.531,10,True)
            for i in range(8):
                q=P(x+side*.063,(i-3.5)*.377,z+.285)
                orb(q,(.041,.123,.164),2,14)
                post(q+Y*.158-Z*.27,.018,.533,7,False,12)
            spar([P(-x,1.638*side,z+.267),P(x,1.638*side,z+.267)],.126,.541,1,True)
            spar([P(x*.566,-1.774,z+.529),P(x*.566,1.774,z+.529)],abs(x)*1.14,.09,9,True)
    for s in (-1,1):
        p=P(0,s*.78,1.141)
        tube([p,p-Y*.232+Z*.918],.238,6,24,True)
        tube([p-Y*.183+Z*.723,p-Y*.236+Z*.921],.247,11,24,True)
        ring(p-Y*.236+Z*.921,.244,.021,7,25)
    for s in (-1,1):
        tube([P(0,s*1.47,1),P(0,s*1.64,2.34)],[.058,.027],9,11)
        tube([P(0,s*1.67,2.312),P(0,s*1.412,2.14),Z*2.131],.012,11,8)

def bridge():
    for s in (-1,1):
        for d in (-1,1):
            path=[P(s*2.338,d*.657),P(s*2.287,d*.628,2.018),P(s*1.797,d*.39,4.26),P(s*1.267,d*.39,5.02)]
            tube(path,[.154,.141,.136,.157],9,13,True)
            for j in range(7):ring(P(s*2.338,d*.657,.129+.257*j),.168,.023,7,16)
        for j in range(4):
            tube([P(s*2.314,.657,.517*j),P(s*2.327,-.657,.517*j+.516)],.044,2,10)
    for d in (-1,1):
        for h in (4.828,5.317):
            spar([P(-2.516,d*.39,h),P(2.516,d*.39,h)],.112,.123,6,True)
        for j in range(18):
            x=-2.445+.271*j
            tube([P(x,d*.39,4.832),P(x+.129,d*.39,5.313),P(x+.272,d*.39,4.832)],.041,11,8)
    for j in range(7):
        x=-2.412+.791*j
        tube([P(x,-.462,5.312),P(x,.462,5.312)],.066,7,8)
def camera():
    disc(P(0,0),[(-.471,.266),(-.339,.321),(.232,.296),(.331,.251),(.419,.204)],2,33,True)
    for y,r in ((-.462,.271),(-.336,.32),(-.209,.315),(.212,.296),(.328,.253),(.409,.206)):
        rail(Y*y,r,.029,7,28)
    orb(Y*.419,(.203,.109,.203),11,24)
    for i in range(3):rail(Y*(.529-.004*i),.041+.027*i,.008,8,22)
    for s in (-1,1):
        p=X*s*.273+Z*.328
        disc(p,[(-.167,.256),(-.041,.273),(.069,.251)],9,29,True)
        rail(p+Y*.077,.213,.017,7,25)
        for j in range(6):orb(p+spoke(tau*j/6)*.138+Y*.069,.054,11,11)
        tube([X*s*.193-Z*.091,X*s*.37-Z*.279,X*s*.491-Z*.33],.039,9,9)
    for i in range(3):
        u=P(cos(tau*i/3),sin(tau*i/3))
        tube([-Z*.217,u*.443-Z*1.04],.041,11,10,True)
        orb(u*.443-Z*1.04,.083,7,11)

def tank():
    post(P(0,0),1.423,.248,9,True,44)
    post(Z*2.266,1.421,.117,2,True,44)
    for z in (.19,.266,2.191,2.269):ring(Z*z,1.404,.044,7,45)
    for i in range(8):
        p=P(cos(i*tau/8),sin(i*tau/8))*1.354
        post(p+Z*.191,.046,2.097,9,True,15)
        orb(p*.888+Z*2.22,(.094,.114,.093),15,13)
    for i in range(31):
        a=tau*i/31
        p=P(cos(a),sin(a))*(.966+.141*sin(7*a))+Z*.226
        orb(p,(.216,.196,.111+.071*sin(3*a)),4,9)

def build_marten():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Liner',liner,P(-5,0)),('Cabins',salon,P(-5,0,1.139)),('Bridge',bridge,P(0,0)),('Lens',camera,P(4,0,1.14)),('Rotunda',tank,P(7,0))]:
        random.seed('marten-'+name)
        lanterns.clear()
        export('MarineMarten'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Marten.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
