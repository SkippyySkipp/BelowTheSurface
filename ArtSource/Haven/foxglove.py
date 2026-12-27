"""Visiting pressure merchant. Distinct from owned craft, no player helm.
Origin at waterline and amidships. Price dial and opening link hatch face west."""
from soundings import *
from veranda import spar, binding, lantern

def visitor():
    # Displaced double bulb and protective rib plates, side blisters, weighted keel.
    for x,h,r in [(0,-.638,1.21),(.821,-1.503,.431),(-.821,-1.503,.431)]:
        tube([P(x,y,h) for y in (-3.96,-3.81,-3.28,-2.32,-1.78,.758,1.86,2.68,3.23,3.616,3.78)],
             [r*t for t in (.108,.209,.53,.843,.941,1,.951,.834,.651,.401,.128)],8 if x==0 else 9,36,True)
    for y,r in ((-3.236,.676),(-2.18,1.066),(-1.71,1.166),(-.43,1.204),(.861,1.213),(1.726,1.179),(2.69,1.02),(3.282,.773)):
        p=P(0,y,-.638)
        hoop(p,X*r,Z*r,.059,9,46)
        for j in range(14):orb(p+P(cos(j*tau/14),0,sin(j*tau/14))*(r+.061),.029,7,8)
    for s in (-1,1):
        for k in range(4):
            p=P(s*1.156,-1.398+k*.86,-.484)
            tube([p+X*s*u for u in (-.146,.021,.074)],[.229,.251,.217],7,23)
            tube([p+X*s*u for u in (.073,.09)],[.191,.19],15 if k%3 else 11,23)
            hoop(p+X*.093*s,Z*.168,Y*.168,.031,9,24)
        for z in (.01,-1.15):
            tube([P(s*x,y,z) for x,y in ((.493,-3.49),(.959,-2.14),(1.12,-1.448),(1.153,1.243),(.891,2.838),(.318,3.49))],.067,7,15)
        for z in (-1.069,-1.31,-1.55):
            tube([P(.828*s,-2.54,z),P(1.69*s,-3.18,z)],.116,2,13,True)
        tube([P(.82*s,-3.58,-1.286),P(.82*s,-3.82,-1.286)],.242,7,21)
    hoop(P(0,-3.87,-.764),X*.872,Z*.872,.08,9,39)
    for k in range(6):
        d=P(cos(k*tau/6),0,sin(k*tau/6))
        tube([P(0,-3.88,-.77)+d*r+Y*r*.15 for r in (.06,.556,.694,.759)],[.064,.129,.093,.011],7,15)
    # Tower and split hatch coaming, undercut roof, illuminated trading window.
    p=P(.018,.356,.448)
    for t,r,h,c in [(0,.81,.223,9),(.21,.633,.676,2),(.323,.68,.098,7),(.78,.711,.066,9),(.865,.683,.117,7)]:
        if t<.322:post(p+Z*t,r,h,c,True,40)
        else:
            # Rolled lip and actual black well behind the open hatch.
            sweep([[p+direction(i,40)*radius+Z*height for i in range(40)] for radius,height in
                [(.475,t), (r-.01,t), (r,t+.012),(r,t+h-.012),(r-.01,t+h),(.475,t+h),(.475,t)]],c,True)
    post(p+Z*.884,.477,.006,11,False,40)
    for j in range(2):ring(p+Z*(.907+.036*j),.467,.009,7,40)
    for s in (-1,1):
        tube([p+P(s*.175,-.399,.899),p+P(s*.175,-.399,1.037)],.018,7,10)
    tube([p+P(-.175,-.399,1.029),p+P(.175,-.399,1.029)],.022,7,12)
    ring(p+Z*.996,.621,.041,9,36)
    for k in range(12):
        d=P(cos(k*tau/12),sin(k*tau/12))
        q=p+d*.627
        tube([q+Z*.45,q+Z*.734],.063,15,11)
        post(q+Z*.969,.037,.079,7,False,6)
    for side in (-1,1):
        # Offset snorkels and two pennant lanterns.
        x=.342*side
        tube([P(x,y,z) for y,z in ((-.944,.238),(-.946,.743),(-1.029,1.79),(-1.104,1.882),(-1.41,1.917))],
            [.173,.125,.094,.092,.123],9,21,True)
        for k in range(4):ring(P(x,-1,1.09+k*.112),.119,.021,7,20)
        lantern(P(x,-1.395,1.564),.794)
    for j in range(7):
        q=P(-.993,j*.223-.451,.423)
        spar([q-X*.506,q+X*.45],.212,.091,0,True)
    for y in (-.453,.871):
        p=P(-1.252,y,.442)
        post(p,.068,.493,9,False,10)
        binding(p+Z*.212,.069,3,.021)
        lantern(p+Z*.661,.572)
    post(P(-1.124,.208,.45),.141,.243,9,True,16)
    tube([P(-1.127,.208,.719),P(-1.273,.208,.778)],.21,7,22)
    tube([P(-1.264,.208,.778),P(-1.298,.208,.796)],.166,11,22)
    for i in range(5):
        q=P(-1.287,.208,.791)+P(-.044,.119*cos(.75*i),.109*sin(.75*i))
        orb(q,.021,15,10)

def cover():
    p=P(-.62,0)
    for t,r,h,c in [(0,.596,.066,9),(.065,.542,.018,7),(.083,.398,.012,8),(.096,.101,.087,9)]:
        post(p+Z*t,r,h,c,True,32)
    ring(p+Z*.196,.22,.024,7)
    for k in range(5):
        a=k*tau/5
        tube([p+Z*.182,p+P(.228*cos(a),.228*sin(a),.21)],.017,9,13)
    tube([P(0,-.275,.024),P(0,.275,.024)],.062,7,16)
    for s in (-1,1):tube([P(-.117,.182*s,.054),P(.073,.182*s,.013)],.048,11,13)

def build_foxglove():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Hull',visitor,P(0,0)),('Hatch',cover,P(.638,.356,1.452))]:
        random.seed('foxglove-'+name)
        lanterns.clear()
        export('MarineFoxglove'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Foxglove.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
