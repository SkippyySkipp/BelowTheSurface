"""Side-voyage shore, split skin boat and spritsail with patched batten pockets."""
from soundings import *
from veranda import spar

def island():
    # Continuous shoreline with oblique strata, sheltered landing and broken shale outcrops.
    rings=[]
    for j in range(15):
        a=j/14*pi*.5
        row=[]
        for i in range(84):
            t=tau*i/84
            r=(.074+cos(a))*(1+.098*sin(3*t+.27)+.043*sin(11*t+a)+.034*cos(19*t))
            p=P((r*cos(t)+.133*sin(a))*.917,r*sin(t)*.695,
                -.16+.413*sin(a)+(.027*cos(4*t)+.012*sin(17*t+2*a))*cos(a))
            row.append(p)
        rings.append(row)
    sweep(rings,10)
    for i in range(7):
        t=i*.713+.211
        p=P(cos(t)*.603,sin(t)*.407,.069)
        h=.216+.211*(1+sin(t))
        stack=[]
        for j in range(11):
            row=[]
            for k in range(20):
                v=tau*k/20
                r=(.257-.016*j)*(.91+.123*sin(5*v+i))*(.945+.072*cos(j*3.193))
                row.append(p+P(cos(v)*r-.011*j,sin(v)*r,h*j*.087+.031*sin(3*v+1.78*i)))
            stack.append(row)
        sweep(stack,4)
        for k in range(6):
            q=p+P(.173*sin(k),-.083+.127*cos(k*2.83),.086)
            orb(q,(.047,.081,.073),4,12)
    for j in range(53):
        a=4.097+1.83*j/53
        p=P(.659*cos(a),.531*sin(a),.117+.016*cos(j))
        orb(p,(.021+.014*sin(j*3.73),.025,.026),9 if j%7==0 else 4,9)
def skiff():
    for s in (-1,1):
        for k in range(5):
            path=[]
            for i in range(24):
                t=i/23
                x=s*(.131+.021*k)*sin(pi*(.156+.838*t))**.707
                path.append(P(x,1.12*(t-.5),.021+k*.043+.351*(t-.416)**2))
            spar(path,.028,.059,1 if k%2==0 else 2,True)
            for i in range(2,24,4):orb(path[i]+X*.014*s,.008,7,9)
        tube(path,.024,9,12)
        for i in (3,7,13,18):
            p=path[i]
            tube([p-X*.022*s,p-X*.063*s-Z*.119,P(0,p.y,.044)],[.013,.016,.023],9,11)
    for y,w in ((-.337,.141),(.008,.177),(.274,.117)):
        spar([P(-w,y,.18),P(w,y,.18)],.109,.025,1,True)
    spar([P(0,-.563,.068),P(0,-.25,.018),P(0,.147,.021),P(0,.517,.111)],.21,.044,11,True)
    spar([P(-.11,-.556,.189),P(.11,-.556,.189)],.035,.219,1,True)
    tube([P(0,.567,.113),P(0,.563,.361),P(0,.578,.398)],.023,9,11)
    for j in range(4):ring(P(0,-.156,.069+.009*j),.061,.008,10,22)
def sail():
    tube([P(0,0,0),P(0,0,.623),P(0,0,1.044)],[.031,.023,.014],1,14,True)
    for z in (.091,.276,.871,1.021):ring(Z*z,.026,.006,7,23)
    def cloth(u,v):
        return P((u-.431)*(.727-.126*v),.163*sin(pi*u)*(.911+.102*sin(pi*v)),.267+.612*v+(.172*v-.062)*u+.013*sin(2*pi*u))
    for i in range(6):
        loops=[]
        for j in range(12):
            pts=[cloth((i+j/11)/6,k/14) for k in range(15)]
            loops.append(pts+[p+Y*.009 for p in reversed(pts)])
        sweep(loops,6 if i==4 else 10)
        tube([cloth(i/6,k/13) for k in range(14)],.003,9,7)
    for k in (0,1):
        tube([cloth(i/17,k)-Z*.014 for i in range(18)],.017,9,12)
        for i in range(8):orb(cloth((i+.5)/8,k),.011,7,9)
        tube([Z*1.027,cloth(k,1),cloth(k,0),Z*.041],.005,11,8)

def build_wayfarer():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Island',island,P(0,0)),('Skiff',skiff,P(1.63,0)),('Sail',sail,P(1.63,.087,.099))]:
        random.seed('wayfarer-'+name)
        lanterns.clear()
        export('MarineWayfarer'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Wayfarer.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
