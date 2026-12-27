"""Guide ropes, captive three-post receiver, sampling basket, cylindrical gate and a terraced ledge."""
from soundings import *
from veranda import spar

def shoe():
    for i in range(3):
        a=i*tau/3+.49
        r=P(cos(a),sin(a),0)
        p=r*.563
        post(p,.089,.574,11,True,24)
        for j in range(5):
            q=p+Z*(.13+.109*j)
            post(q,.097,.049,6 if j%2 else 10,True,21)
            ring(q,.097,.006,7,23)
        orb(p+Z*.612,(.102,.102,.073),15,18)
        tube([p+Z*.171,r*.911-Z*.116,r*1.13-Z*.197],[.054,.066,.049],9,13)
    for k in range(2):
        ring(Z*.12*k,.542,.039,9,42)
    post(P(0,0,-.023),.406,.074,2,True,48)
    for i in range(10):
        u=P(cos(i*tau/10),sin(i*tau/10),0)
        tube([u*.304,u*.558],.024,7,10)

def basket():
    post(P(0,0,0),.361,.11,11,True,48)
    post(P(0,0,.082),.282,.321,6,True,40)
    post(P(0,0,.38),.246,.023,3,True,36)
    for j in range(3):ring(Z*(.114+.134*j),.285,.012,7,36)
    for k in range(10):
        a=tau*k/10
        d=P(cos(a),sin(a),0)
        p=d*.338
        tube([p,p+Z*.501,d*.272+Z*.712,d*.118+Z*.739],[.027,.018,.027,.024],9,13)
        for i in range(3):orb(p+Z*(.176+.126*i),.021,10,9)
    for k in range(3):
        ring(Z*(.474+.118*k),.358-.031*k,.024,7,32)
    post(Z*.698,.143,.137,11,True,24)
    for k in range(3):ring(Z*(.75+.03*k),.143,.008,7,32)
    rail(Z*.902,.097,.018,7,24)

def wall():
    for i in range(11):
        d=i*2.4
        x=.87*cos(d)*math.sqrt(i);y=.56*sin(d)*math.sqrt(i)
        grid=[]
        for k in range(12):
            row=[]
            for j in range(18):
                a=j*tau/18
                r=(.49+.098*sin(8*a+d)+.066*cos(k*3+d))*(.776+.521*sin(k*pi/11))
                row.append(P(x+r*cos(a),y+r*sin(a),.077*sin(3*a+k)+.11*cos(3*d)-k*.214))
            grid.append(row)
        sweep(grid,4 if i%2 else 9)
        for j in range(6):
            orb(P(x+.33*sin(j*4),y+.31*cos(j*4),.011),(.167,.148,.114),4,10)

def lock():
    for i in range(5):
        x=i*.294+.113
        z=math.sqrt(1.774**2-x*x)
        tube([P(x,0,-z),P(x,0,z)],.034,9 if i%2 else 2,12,True)
        for j in range(2):
            p=P(x,0,(1 if j else -1)*.336*z)
            orb(p,.061,7,11)
    for j in range(3):
        z=(j-1)*.813
        tube([P(.067,0,z),P(1.512,0,z)],.067,11,14)
    rail(P(.054,0,0),.449,.038,6,36)

def build_cinch():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shoe',shoe,P(-3.3,0)),('Basket',basket,P(-2.19,0)),('Wall',wall,P(1.23,0)),('Lock',lock,P(4.53,0))]:
        random.seed('cinch-'+name)
        lanterns.clear()
        export('MarineCinch'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Cinch.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
