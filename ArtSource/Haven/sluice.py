"""Current workshop. Centre line runs +Y up a six-metre flume.
Three linked pivot stations feed a port turbine / starboard nursery.
Hoist drum and signal bridge on separate carriers for animation."""
from soundings import *
from veranda import spar,lantern,binding

def apron():
    # Quartersawn, slightly dished bents along the keel.
    for j in range(17):
        x=(j-8)*.189
        d=.375*max(0,1-(j-8)**2/64)
        path=[P(x,y,.218-.027*sin(y*.56)) for y in (-2.481-d,-1.74,0,1.778,2.396+d)]
        spar(path,.182,.102,1 if j%4==1 else 0)
        for k in (-1,1):
            post(P(x,2.2*k,.239-.027*sin(k)),.014,.044,9,False,10)
    for j in (-1,1):
        for i in (-2.148,-.226,2.086):
            p=P(j*1.373,i)
            tube([p+Z*z for z in (-5.21,-1.366,-.16,.336,.461)],[.166,.125,.187,.151,.092],0,16,True)
            for z in (-.877,-.106,.127,.336):
                ring(p+Z*z,.173,.027,9,24)
            binding(p-Z*.394,.179,6,.023)
            tube([p-Z*.927,p-X*j*.555+Z*.166],.072,11,12,True)
            if j>0:spar([p-X*2.92+Z*.089,p+X*.261+Z*.089],.189,.166,1)
        path=[P(j*x,y,.283) for x,y in ((1.616,-2.51),(1.466,-2.09),(1.376,-1.737),
              (1.353,-1.311),(1.353,.277),(1.451,1.087),(1.574,1.52),(1.671,2.331))]
        sweep([[p+X*d+Z*z for d,z in ((-.059,0),(.059,0),(.059,.664),(.036,.714),(-.047,.714),(-.059,.684))] for p in path],2,True)
        tube([p+Z*.701 for p in path],.049,9,12)
        for p in path[1:-1]:
            tube([p-X*.087,p-X*.087+Z*.562,p+Z*.715,p+X*.087+Z*.562,p+X*.087],.027,7,11)
        for k in range(9):
            p=path[3].lerp(path[4],(k+1)/10)+Z*.345
            orb(p+X*.06,(.027,.027,.169),9 if k%2 else 7,13)
        for i in (0,1,2):
            q=Y*(i-.98)*.864+Z*.318
            post(q,.143,.033,9,True,22)
            ring(q+Z*.011,.184,.016,7,28)
        p=P(.106*j,1.187,.334)
        tube([p,p+Y*1.264],.049,9,11)
    for j in (-1,1):
        p=P(-.761+j*.681,1.806)
        post(p,.067,1.133,11,True,16)
        hoop(p+Z*.993,Y*.133,Z*.128,.032,7,25)
        for z in (.296,.477):post(p+Z*z,.094,.049,9,True,13)
    for j in range(7):
        p=P(.832+.422*cos(tau*j/7),1.952+.447*sin(tau*j/7),.271)
        orb(p,(.16,.124,.093),4,13)
        for s in (-1,1):
            tube([p,p+Z*.122,p+Y*.045+Z*.191+X*s*.045],[.017,.026,.008],8,10)

def scoop():
    for j in range(6):
        p=Z*(.076*j)
        path=[p+P(.113*sin(k*.305),.093*(k-5)) for k in range(11)]
        spar(path,.038,.072,8 if j%2 else 2,True)
    for k in (-1,1):
        tube([P(.043,.453*k,z) for z in (0,.372,.439)],.033,7,13,True)
    tube([P(0,0,z) for z in (-.073,-.024,.462,.509,.588)],[.052,.084,.046,.096,.055],9,19,True)
    for r in (.099,.203):ring(Z*.569,r,.018,7,27)
    for i in range(6):tube([Z*.568,Z*.569+direction(i,6)*.223],.013,9,10)
    tube([Z*.59,Z*.59+Y*.208],[.044,.008],10,10)

def drive():
    # Side wheels pulled around by the same current.
    for x in (-.414,.414):
        for r in (.162,.463,.618):
            hoop(X*x,Y*r,Z*r,.025 if r<.5 else .036,7 if r<.5 else 9,52)
    for j in range(12):
        a=j*tau/12
        v=P(0,cos(a),sin(a))
        n=X.cross(v)
        path=[]
        for i in range(6):
            p=v*(.415+.052*i)+n*(.087*sin(i*.597))
            path.append([p+X*x+n*y for x,y in ((-.469,-.021),(.469,-.021),(.469,.021),(-.469,.021))])
        sweep(path,2 if j%2 else 8,True)
        for s in (-1,1):
            p=X*.415*s
            tube([p+v*r for r in (.134,.351,.657)],[.035,.028,.045],0,10,True)
            orb(p+X*s*.022+v*.603,.032,7,10)
    tube([X*x for x in (-.692,-.581,-.49,-.351,.317,.488,.58,.742)],
         [.071,.096,.17,.148,.148,.176,.113,.079],9,25,True)

def deck():
    # Two rising rack standards. Left weight travels independently of right tray.
    for s in (-1,1):
        q=X*s*.523
        tube([q+Z*z for z in (0,.259,.523,1.911,2.273,2.434)],[.132,.111,.077,.077,.116,.106],2,21,True)
        for z in (.297,.56,1.291,2.17):
            ring(q+Z*z,.098,.018,7)
        rail(q+Z*2.254,.134,.032,9)
        tube([q+Z*.775,q-Y*.34+Z*.21],.051,7,13,True)
        orb(q+Z*2.456,.119,9,18)
    tube([P(x,0,2.246) for x in (-.683,-.534,.534,.683)],[.118,.081,.081,.118],9,18,True)
    for z in (.437,1.326,2.042):
        tube([P(.538*s,.088,z) for s in (-1,1)],.029,9,12)
    lantern(Z*2.439,.654)

def drum():
    disc(P(0,0),[(-.248,.181),(-.221,.201),(-.197,.154),(.132,.154),(.144,.192),(.174,.171)],9,31,True)
    for j in range(9):
        rail(Y*(.031*j-.166),.159,.017,0,37)
    for j in range(16):
        p=spoke(j*tau/16)*.224-Y*.226
        tube([p*.946,p+Y*.121],.036,7,9,True)
    for j in range(5):
        p=spoke(j*tau/5)*.121-Y*.249
        lug(p,.024,10)
    lug(-Y*.267,.061,11)

def lift():
    post(P(0,0),.407,.064,2,True,42)
    for z in (.038,.114,.302):ring(Z*z,.407,.018,9,49)
    for j in range(12):
        p=direction(j,12)*.397
        post(p,.016,.328,7,True,11)
        if j%3==0:tube([p+Z*.307,Z*.658],.011,0,10)
    hoop(Z*.682,X*.041,Z*.054,.012,9,18)
    for i in range(4):
        p=direction(i,4)*.185+Z*.097
        orb(p,(.129,.119,.097),4,16)
        for k in range(3):
            v=direction(k,3)
            tube([p,p+v*.077+Z*.121,p+v*.058+Z*.197],[.025,.02,.011],6,9)

def station():
    tube([Z*z for z in (-.35,.1,.268,.881,1.066,1.327)],[.174,.243,.227,.159,.172,.205],2,23,True)
    for h in (.164,.362,.784,.922,1.037):ring(Z*h,.183 if h>.38 else .219,.026,7,33)
    for j in (-1,1):
        p=P(.273*j,0,1.171)
        disc(p,[(-.147,.176),(-.096,.198),(.06,.184),(.122,.146)],9,34,True)
        disc(p,[(-.16,.138),(-.138,.157)],10,34)
        rail(p-Y*.161,.149,.018,7)
        for i in range(16):
            v=spoke(-2.193+i*.294)
            tube([p+v*.121-Y*.167,p+v*(.079 if i%5==0 else .103)-Y*.167],.005,11,7)
        tube([p-Y*.174,p+spoke(.592*j)*.106-Y*.174],[.016,.007],6,9,True)
        tube([p,p+X*.22*j-Z*.02,p+X*.226*j-Z*.32,p+X*.167*j-Z*.422,Z*.644],.039,7,14)
        lantern(p+Z*.303,.458)
    p=-Y*.187+Z*.783
    rail(p,.142,.025,9)
    for i in range(6):tube([p,p+spoke(i*tau/6)*.153],.019,7,9)

def build_sluice():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Bed',apron,P(0,0)),('Baffle',scoop,P(0,0,.38)),('Wheel',drive,P(-.761,1.806,.99)),('Hoist',deck,P(-1.046,2.686,.173)),('Reel',drum,P(-1.046,2.686,2.426)),('Basket',lift,P(-1.046,2.226,.368)),('Console',station,P(0,-3.121))]:
        random.seed('sluice-'+name)
        lanterns.clear()
        export('MarineSluice'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Sluice.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
