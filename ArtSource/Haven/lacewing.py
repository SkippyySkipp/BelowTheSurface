"""Volunteer reef frames. Modular saddles and antler coral grown away from the swim lane."""
from soundings import *
from veranda import binding,lantern,spar

def bow():
    for s in (-1,1):
        b=X*1.332*s
        tube([b+Z*z for z in (-6,-.983,-.416,-.139,.094,.262,.318)],
             [.121,.117,.134,.176,.147,.128,.099],0,17,True)
        for z in (-.04,.087,.231):
            ring(b+Z*z,.165,.021,9,29)
        tube([b-Y*.143+Z*.45,b-Y*.188+Z*1.14,b-Y*.139+Z*1.632],.042,7,11,True)
        lantern(b-Y*.177+Z*.578,.591)
        for z in (.26,.718,1.186):
            binding(b+Z*z,.116,3,.019)
    def path(r,y):
        return [P(-r,y,z) for z in (0,.616,1.252)]+[
            P(-r*cos(k*pi/40),y,r*sin(k*pi/40)+1.55) for k in range(41)]+[P(r,y,z) for z in (1.252,.616,0)]
    tube(path(1.332,0),.087,9,17,True)
    for s in (-1,1):
        tube(path(1.332,s*.136),.035,8,12,True)
    curve=path(1.332,0)
    for j in range(0,len(curve),2):
        d=(curve[min(len(curve)-1,j+1)]-curve[max(0,j-1)]).normalized().cross(Y)
        p=curve[j]
        tube([p-Y*.179,p+Y*.179],.037,7,10)
        hoop(p,d*.107,Y*.114,.012,7,18)
        if j%6==0:
            tube([p+d*.059,p+d*.192],[.041,.066],11,11,True)
            hoop(p+d*.188,d.cross(Y)*.069,Y*.072,.017,9,14)

def fan(s):
    # Anastomosing branch chains. Small terminal cups left open on top.
    for j in range(5):
        u=.163*(j-2)
        w=.41+.123*sin(j*1.781+s)
        def at(t):
            return P(u*(1-cos(1.86*t))+.064*sin(3*t+s),.068*sin(j*3.68+t*3),t*w)
        points=[at(i/9) for i in range(10)]
        tube(points,[.066-(i*.0055) for i in range(10)],6 if j%2 else 2,11,True)
        for i in range(2,9,2):
            p=points[i]
            v=direction(j*3+i*s,11)
            q=p+v*.083+Z*.059
            tip=q+Z*.089+v*.039
            tube([p,p+v*.056+Z*.011,q,tip-v*.023-Z*.027,tip],[.026,.027,.021,.017,.011],2 if j%2 else 6,10,True)
            for b in (-1,1):
                r=tip+X*b*.023+Z*(.035+.031*sin(j+i+b))
                tube([tip-Z*.014,r,r+Z*.014],[.014,.01,.014],10,8)
                orb(r+Z*.016,(.013,.013,.009),10,9)
        orb(points[-1],.017,10,10)
    for j in range(6):
        p=direction(j,6)*.101
        orb(p,(.091,.081,.037),2 if j%2 else 6,12)

def flight():
    # Four steps per flight. Ends line up with the landings on the arches.
    for j in range(4):
        p=Z*(.132*j)+Y*(.37*j-.553)
        for s in (-1,1):
            spar([p+X*x+Y*s*.092+Z*.012*cos(3*x) for x in (-1.289,-.83,-.32,0,.31,.84,1.289)],.172,.099,1,True)
            for d in (-1,1):lug(p+X*d*1.109+Y*s*.19,.027)
        tube([p-X*1.186-Y*.184+Z*.044,p-Y*.184+Z*.06,p+X*1.186-Y*.184+Z*.044],.018,7,11)
    for s in (-1,1):
        p=X*s*1.151
        tube([p-Y*.779-Z*.189,p+Y*.726+Z*.351],.091,9,15,True)
        for j in (0,3):
            base=p+Z*(.132*j)+Y*(.37*j-.553)
            tube([base-Z*.19,base+Z*.76],.036,9,14,True)
            orb(base+Z*.75,.077,7,17)
        tube([p-Y*.763+Z*.689,p+Y*.761+Z*1.229],.033,7,12,True)

def shade():
    for j in range(5):
        p=Y*(j-2)*.198
        path=[p+X*.119*i-Z*.0037*i*i for i in range(-10,11)]
        spar(path,.171,.037,8 if j%2 else 2,True)
        for s in (-1,1):tube([p+X*1.19*s-Z*.37,p+X*1.291*s-Z*1.021],.018,12,11)
    for s in (-1,1):
        p=X*s*.917-Z*.27
        tube([p-Y*.499,p+Y*.499],.038,7,14)

def build_lacewing():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Arch',bow,P(0,0)),('Rose',lambda:fan(1),P(0,0,3)),('Gold',lambda:fan(2),P(-1.35,0,1.652)),('Flight',flight,P(0,0)),('Sail',shade,P(0,0,3.61))]:
        random.seed('lacewing-'+name)
        lanterns.clear()
        export('MarineLacewing'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Lacewing.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
