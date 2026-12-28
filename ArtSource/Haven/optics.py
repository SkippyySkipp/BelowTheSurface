"""Portable dioptre scale and polished trunnion stand for the loft."""
from soundings import *
from swallow import lathe

def plate():
    # A two-sided enamel target. Narrow calibration lines, a split circle,
    # matched bearing scales and a shell give the maker four optical tests.
    p=Z*.474
    for s in (-1,1):
        base=P(.485*s,0)
        lathe(base,[(0,.128),(.019,.145),(.041,.126),(.058,.077),(.102,.061),(.117,.036),
            (.412,.032),(.48,.055),(.489,.037)],9,34)
        for z,r in ((.045,.094),(.118,.036),(.376,.035),(.425,.043)):
            ring(base+Z*z,r,.008,7,26)
        orb(base+Z*.47,.065,11,24)
        lug(base+P(0,-.058,.47),.028,7)
        tube([p+X*s*.379,p+X*s*.552],.022,7,15)
        for k in range(3):
            a=k*tau/3
            post(base+P(.111*cos(a),.111*sin(a),.028),.012,.019,7,False,8)
    turning(p,[(0,.365),(-.021,.377),(-.019,.414),(.01,.423),(.046,.415),(.05,.378)],9,84,True)
    disc(p,[(0,.38),(.031,.389)],2,84,True)
    for r,z,c in ((.404,.026,7),(.358,.006,10),(.225,.008,7),(.231,.008,11)):
        rail(p-Y*z,r,.006,c,80)
    for n in range(60):
        d=spoke(tau*n/60)
        tube([p-Y*.012+d*.354,p-Y*.012+d*(.297 if n%5==0 else .332)],.0048,7 if n%5 else 10,8)
        if n%5==0:lug(p-Y*.023+d*.394,.013,11)
    for i in range(-5,6):
        offset=i*.05
        half=(.288**2-offset**2)**.5
        for u,v in ((X,Z),(Z,X)):
            q=p+v*offset-Y*.012
            tube([q-u*half,q+u*half],.0028 if i else .0041,10,7)
    # Nautilus with successively expanding chambers.
    def curve(a):
        return p-Y*.023+spoke(a)*(.012*1.243**a)
    tube([curve(tau*j/64) for j in range(129)],.0074,7,9)
    for j in range(16):
        a=tau*(1+j/16)
        v,w=curve(a-tau),curve(a)
        tube([v,(v+w)*.5+spoke(a+.5*pi)*.019,w],.004,7,8)

def build_optics():
    random.seed(9423)
    export('MarineOpticalScale',plate,0)
    out=Path(__file__).resolve().with_name("Optics.blend")
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method="REMOVE")
            image.filepath='//'+os.path.relpath(image.filepath,out.parent).replace('\\','/')
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',out.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/out.name),compress=True,relative_remap=False)
