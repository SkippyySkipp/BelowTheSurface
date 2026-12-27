"""Blender 5.3 background, after patina.py --palace. Shares the court's atlas."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from palace import *
random.seed(312479)

def export(name, sculpt):
    bpy.ops.object.select_all(action='DESELECT')
    kit.detail=Part()
    sculpt()
    ob=kit.detail.make(name)
    assert not ob.data.validate()
    assert min(p.area for p in ob.data.polygons)>1e-11
    print('AUDIT', name, ob.dimensions[:],len(ob.data.polygons))
    ob.select_set(True)
    bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
        use_triangles=True,mesh_smooth_type='OFF')

def reef():
    # Descending shelves rooted below the sand. Leave a clear lane at each arch.
    for d in [-Y,X,Y,-X]:
        u=Z.cross(d)
        for s in [-1,1]:
            for j in range(5):
                a=j*.39
                f=d*cos(a)+u*s*sin(a)
                base=(d+u*s)*15.76+f*4.14
                size=R(1.65,3.4)
                for n in range(3):
                    r=(1-.26*n)*size
                    p=base+f*(n*1.48)+u*R(-.5,.5)
                    h=r*R(.67,1.32)*(1-.18*n)
                    tube([p-Z*2.5,p+Z*h*.41,p-f*.31+Z*h*.86,p-f*.38+Z*h],
                         [r*1.37,r,r*.86,r*.64],4 if n!=1 else 11,8,False,.16)
                    if n==0:
                        shelves(p+Z*h*.62+f*r*.67,f,r*.72)
                        if j%2:bloom(p+Z*h*.9,f,1.88)
                    elif n==1 and j%2==0:kelp(p+Z*h*.51+f*.7,f,R(1.58,3.86))
                    for k in range(3):
                        rock(p+f*r*.82+u*R(-.8,.8)-Z*.41,R(.32,.87),R(.49,1.18),4,False)
            for j in range(6):
                p=d*R(17.9,19.14)+u*s*(5.33+j*1.47)
                r=R(.71,1.73)
                rock(p-Z*.32,r,r*1.31,4,False)
                if j%3==0:kelp(p+d*r,d,r*2)
                for k in range(4):
                    rock(p+d*R(.9,1.91)+u*R(-.79,.79)-Z*.16,R(.19,.62),R(.22,.67),4,False)

def shrine():
    # Split nautilus altar, curled tips and fluted fan around a separate pearl.
    rock(-Z*.34,.94,.72,11,False)
    for z,r,h,c in [(.23,.67,.18,6),(.39,.59,.052,7),(.43,.52,.13,4),(.54,.56,.045,10)]:
        post(Z*z,r,h,c,False,16)
    for i in range(-6,7):
        a=i*.212
        root=Z*.49+Y*.25
        d=(X*sin(a)+Z*cos(a))*(1.31-.068*abs(i))
        tip=root+d+Y*.19
        tube([root,root+d*.42+Y*.15,root+d*.84+Y*.23,tip],
             [.034,.076,.137,.063],6 if i%2 else 2,8)
        tube([root,root+d*.42+Y*.07,root+d*.84+Y*.096,tip],.023,7,6)
        if i%2==0:orb(tip,.055,14,7)
    for s in [-1,1]:
        for i in range(4):
            d=X*s*sin(.28+.42*i)-Y*cos(.28+.42*i)
            tube([Z*.52,d*.37+Z*.65,d*.54+Z*.87,d*.53+Z*.95],[.054,.13,.07,.014],10,8)
        bloom(X*s*.72-Z*.04,-Y,.76)
    hoop(Z*.69,X*.34,Y*.34,.032,14,24)

def pearl():
    orb(V((0,0,0)),.306,15,28)

def grille():
    # Five tide knots set into a bronze portcullis.
    for s in [-1,1]:
        for j in range(5):
            x=.22+j*.449
            h=5.11-x*x*.32
            tube([X*x*s+Z*z for z in (-.24,.48,h-.58,h+.27)],[.104,.074,.074,.098],10,8)
            for z in [.61,3.78]:
                post(X*x*s+Z*z,.112,.086,7,False)
        for j in range(3):
            path=[X*s*(.05+i*.183)+Z*(.86+j*.89+.43*cos(i*.427+j*2))-Y*.11 for i in range(14)]
            tube(path,.048,6,7)
    p=Z*2.31-Y*.23
    for r,c in [(.83,7),(.75,13),(.57,10)]:
        hoop(p,X*r,Z*r,.049,c,32)
    for j in range(5):
        a=tau*j/5
        d=X*sin(a)+Z*cos(a)
        tube([p,p+d*.34,p+d*.61],[.04,.113,.021],7,8)
        orb(p+d*.76,.106,15,9)
    orb(p,.23,14,14)

for name,fn in [('CourtReef',reef),('SirenShell',shrine),('SirenPearl',pearl),('TideGate',grille)]:
    export(name,fn)
