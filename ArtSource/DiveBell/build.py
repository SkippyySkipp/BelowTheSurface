"""Crownfin • NAUTILUS 02. Rebuild with Blender 4.3 --background --python build.py.

By default this regenerates the .blend and FBX from scratch. To export manual
edits from Nautilus.blend, append -- --from-blend. Use --no-preview to skip
the studio render. Keep the numbered collections and their object membership.

Habitat doubles as the game's mesh collider. Retain its surfaces, including seats
and hardware, in groups 01–03 and 06. Put new fixed parts in Outfitting only.
Blender units are metres, -Y points out the hatch, +Z points up the cable.
"""
import bpy as b
import bmesh
import sys
from math import sin,cos,pi,radians
from mathutils import Vector as V
from pathlib import Path
out=Path(__file__).resolve().parent

hinge=V((-.994,-2.735,-.09))
spindle=V((0,-2.967,-.09))

def build():
    b.ops.wm.read_factory_settings(use_empty=True)
    s=b.context.scene
    s.unit_settings.system='METRIC'
    Z=V((0,0,1)); X=V((1,0,0)); Y=V((0,1,0))
    col=None
    def group(name):
        nonlocal col
        col=b.data.collections.new(name)
        s.collection.children.link(col)
    def material(name,h,metal=0,rough=.43):
        m=b.data.materials.new(name+'_'+h)
        c=tuple((k/255)**2.2 for k in bytes.fromhex(h))+(1,)
        m.diffuse_color=c;m.use_nodes=True
        p=m.node_tree.nodes.get('Principled BSDF')
        for key,v in [('Base Color',c),('Metallic',metal),('Roughness',rough)]: p.inputs[key].default_value=v
        if name=='Glow':
            p.inputs['Emission Color'].default_value=c;p.inputs['Emission Strength'].default_value=3
        return m
    white=material('Pearl','F4F4E9'); seam=material('Seam','AEC4C7')
    teal=material('Enamel','086475',.28); dark=material('Seal','122938')
    gold=material('Brass','E59A39',.55); red=material('Rescue','ED5327')
    glass=material('Glass','13566D',.56,.16); glow=material('Glow','FFE0A1')
    floor=material('Grip','395365')
    copper=material('Brass','B56132',.5)
    blue=material('Hull','21436B',.07)
    aqua=material('Glass','399DAA',.18,.16)
    def finish(o,m,name,bevel=0):
        o.name=name
        if col not in list(o.users_collection):
            for c in list(o.users_collection): c.objects.unlink(o)
            col.objects.link(o)
        o.data.materials.append(m)
        if bevel:
            mod=o.modifiers.new('Soft edge','BEVEL');mod.width=bevel;mod.segments=2;mod.harden_normals=True
        return o
    def box(p,size,m,r=0,angle=0,name='Panel'):
        b.ops.mesh.primitive_cube_add(size=1,location=p)
        o=b.context.object
        for v in o.data.vertices:
            for i in range(3):v.co[i]*=size[i]
        o.rotation_euler.z=angle
        return finish(o,m,name,r)
    def cyl(a,c,r,m,n=20,name='Fitting',bev=0):
        a,c=V(a),V(c)
        b.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=(c-a).length,location=(a+c)/2)
        o=b.context.object;o.rotation_mode='QUATERNION';o.rotation_quaternion=(c-a).to_track_quat('Z','Y')
        for f in o.data.polygons:f.use_smooth=len(f.vertices)==4
        return finish(o,m,name,bev)
    def ring(p,axis,r,w,m,n=32,name='Binding'):
        b.ops.mesh.primitive_torus_add(major_segments=n,minor_segments=6,major_radius=r,minor_radius=w,location=p)
        o=b.context.object;o.rotation_mode='QUATERNION';o.rotation_quaternion=axis.to_track_quat('Z','Y')
        for f in o.data.polygons:f.use_smooth=True
        return finish(o,m,name)
    def lathe(profile,m,name,a=0,span=2*pi,n=64):
        full=span==2*pi
        verts=[(r*sin(a+i*span/n),-r*cos(a+i*span/n),z) for i in range(n+int(not full)) for r,z in profile]
        k=len(profile)
        faces=[]
        for i in range(n):
            for j in range(k):
                u=i*k;v=((i+1)%n)*k;h=(j+1)%k
                faces.append((u+j,v+j,v+h,u+h))
        if not full:faces.extend([tuple(range(k)),tuple(reversed(range(n*k,n*k+k)))])
        mesh=b.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
        o=b.data.objects.new(name,mesh);col.objects.link(o)
        for f in mesh.polygons:f.use_smooth=True
        return finish(o,m,name)
    def cut(o,tool):
        d=o.modifiers.new('Opening','BOOLEAN');d.operation='DIFFERENCE';d.object=tool
        b.context.view_layer.objects.active=o
        b.ops.object.modifier_apply(modifier=d.name)
        b.data.objects.remove(tool,do_unlink=True)
    def polar(a):return V((sin(a),-cos(a),0))
    group('01  |  Pressure hull and liner')
    shell=lathe([(2.22,-1.44),(2.47,-1.22),(2.54,-.99),(2.56,-.72),(2.56,.74),(2.51,.99),(2.4,1.15),(2.24,1.2),(2.29,.84),(2.29,-1.2)],blue,'Shell')
    cut(shell,box((0,-2.34,-.09),(1.94,1.6,1.98),dark,.12))
    for i in range(1,6):
        a=i*pi/3;D=polar(a);T=Z.cross(D);p=2.48*D+.04*Z
        cut(shell,cyl(p-D*.65,p+D*.55,.71,dark,40))
        for dist,r,w,m in [(-.12,.725,.095,dark),(.01,.738,.116,dark),(.107,.68,.039,gold),(-.22,.694,.045,gold)]:
            ring(p+D*dist,D,r,w,m)
        cyl(p-D*.018,p+D*.018,.69,glass,40,'Porthole')
        for j in range(10):
            q=p+D*.1+.772*(T*sin(j*pi/5)+Z*cos(j*pi/5))
            cyl(q,q+D*.028,.027,gold,6)
    # Soft radial crown panels with recessed fabric seams
    lathe([(2.43,1.09),(2.23,1.35),(1.79,1.63),(1.17,1.85),(.42,1.95),(.39,1.78),(1.3,1.6),(2.29,1.02)],dark,'Liner')
    for i in range(18):
        lathe([(2.39,1.075),(2.435,1.15),(2.28,1.35),(2.04,1.54),(1.69,1.72),(1.24,1.875),(.82,1.96),(.45,2),(.43,1.9),(1.65,1.6),(2.29,1.03)],dark,'Padded gore',i*pi/9+.005,pi/9-.01,5)
    for z,r,w,m in [(1.09,2.444,.085,gold),(1.18,2.407,.027,gold),(-1.19,2.46,.11,dark),(-1.32,2.37,.078,gold),(-1.4,2.28,.036,gold)]:
        ring(Z*z,Z,r,w,m,72)
    for i in range(6):
        a=(i+.5)*pi/3;D=polar(a)
        box(D*2.542,(.165,.074,2.04),seam,.033,a)
        for k in [-1,1]:
            box(D*2.54+Z*k*.916,(.245,.135,.23),teal,.036,a)
            box(D*2.617+Z*k*.916,(.155,.025,.055),gold,.01,a)
        cyl(D*2.645-Z*.55,D*2.645+Z*.55,.038,gold,10)
        for h in [-.55,.55]:cyl(D*2.54+Z*h,D*2.645+Z*h,.05,dark)
    group('02  |  Keel and lifting yoke')
    for z,r,h,m in [(-1.51,2.25,.23,blue),(-1.64,1.98,.16,dark),(1.96,.59,.13,teal),(2.08,.41,.14,gold),(2.17,.25,.1,dark),(1.81,.87,.08,white)]:
        cyl(Z*(z-h/2),Z*(z+h/2),r,m,56,'Cap',.03)
    ring(Z*2.35,Y,.19,.06,gold,24,'Lift eye')
    for k in [-1,1]:
        for j in [-1,1]:
            p=V((k*1.23,j*1.06,-1.77))
            cyl(p+Z*.24,p-Z*.18,.103,gold,12)
        box((k*1.23,0,-1.96),(.32,2.85,.18),dark,.083)
        box((k*1.23,0,-1.894),(.29,2.48,.09),teal,.036)

    group('03  |  Boarding collar')
    # Rounded rectangular extrusion around a real opening
    def frame(y,side,w,r,depth,m):
        v=[];f=[]
        for j in range(4):
            for k in range(6):
                a=(j+k/5)*pi/2
                for t,d in [(0,0),(0,depth),(w,depth),(w,0)]:
                    v.append(((side-r)*(1 if j in [0,3] else -1)+(r-t)*cos(a),y+d,(side-r)*(1 if j<2 else -1)+(r-t)*sin(a)-.09))
        for i in range(24):
            for j in range(4):
                u=i*4;l=(i+1)%24*4;n=(j+1)%4
                f.append((u+j,u+n,l+n,l+j))
        mesh=b.data.meshes.new('Coaming');mesh.from_pydata(v,[],f);mesh.update()
        o=b.data.objects.new('Mount',mesh);col.objects.link(o);finish(o,m,'Coaming',.01)
    frame(-2.62,1.082,.154,.25,.64,dark)
    frame(-2.656,1.027,.048,.22,.055,gold)
    frame(-2.65,.958,.04,.165,.64,dark)
    box((0,-2.8,-1.18),(2.26,.92,.14),dark,.055)
    for j in range(9):box((j*.222-.888,-2.889,-1.103),(.15,.595,.023),floor,.008)
    box((0,-3.25,-1.154),(2.09,.03,.057),gold,.012)
    for k in [-1,1]:
        box((k*1.04,-2.661,.0),(.058,.03,.46),glow,.012)
        p=V((k*1.25,-2.285,-.26))
        cyl(p+Y*.18,p-Y*.12,.117,teal)
        ring(p-Y*.18,X,.124,.033,gold,20,'Rescue clip')
        for z in [-.76,.58]:box((k*1.03,-2.657,z),(.09,.08,.23),red,.025)
    box((0,-2.572,1.114),(1.09,.27,.155),dark,.048)
    box((0,-2.713,1.1),(.88,.03,.07),glow,.014)
    for z in [-.72,.54]:
        cyl((-.994,-2.735,z-.14),(-.994,-2.735,z+.14),.081,gold,16)
    group('04  |  Hatch')
    hatch_group=col
    group('05  |  Wheel')
    wheel_group=col
    group('06  |  Pressure room')
    cyl(-1.44*Z,-1.075*Z,2.313,floor,64,'Deck')
    ring(-1.07*Z,Z,1.902,.022,gold,64)
    for i in range(6):
        a=i*pi/3;D=polar(a)
        box(1.81*D+1.257*Z,(.7,.205,.12),teal,.04,a)
        box(1.81*D+1.195*Z,(.556,.143,.04),glow,.017,a)
        if i:
            box(2.105*D-.898*Z,(1.17,.39,.35),dark,.06,a)
            box(2.098*D-.7*Z,(1.18,.427,.115),copper,.043,a)
    ring(Z*1.753,Z,.7,.044,glow)
    for i in range(12):
        a=i*pi/6
        box(polar(a)*1.78-Z*1.069,(.05,.15,.013),seam,.003,a)

    # Profile sweeps keep large areas bevelled without layering full torus meshes.
    # Each row is a closed cross section. The material belongs to the next span.
    def loft(name, rows, mats, closed=False, smooth=False):
        n=len(rows[0])
        faces=[]; colours=[]
        for j in range(len(rows) if closed else len(rows)-1):
            a=j*n; b1=(j+1)%len(rows)*n
            for i in range(n):
                k=(i+1)%n
                faces.append((a+i,a+k,b1+k,b1+i))
                colours.append(mats[j])
        if not closed:
            base=(len(rows)-1)*n
            faces.extend([tuple(reversed(range(n))),tuple(range(base,base+n))])
            colours.extend([mats[0],mats[-1]])
        mesh=b.data.meshes.new(name)
        points=[p for row in rows for p in row]
        origin=sum(points,V())/len(points)
        mesh.from_pydata([p-origin for p in points],[],faces)
        mesh.update()
        obj=b.data.objects.new(name,mesh)
        obj.location=origin
        col.objects.link(obj)
        slots=list(dict.fromkeys(colours))
        for m in slots: mesh.materials.append(m)
        for f,m in zip(mesh.polygons,colours):
            f.material_index=slots.index(m)
            f.use_smooth=smooth and len(f.vertices)==4
        # The saved loose parts should have outward normals as well as useful origins.
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        return obj

    def axis_basis(axis):
        u=(X if abs(axis.z)>.99 else Z.cross(axis).normalized())
        return u,axis.cross(u)

    def turned(name,p,axis,profile,n=24,closed=False,smooth=False):
        u,v=axis_basis(axis)
        circle=[cos(i*2*pi/n)*u+sin(i*2*pi/n)*v for i in range(n)]
        rows=[[p+h*axis+r*d for d in circle] for r,h,m in profile]
        return loft(name,rows,[m for r,h,m in profile],closed,smooth)

    def pipe(name,points,r,m,n=8):
        rows=[]
        for j,p in enumerate(points):
            t=(points[min(j+1,len(points)-1)]-points[max(j-1,0)]).normalized()
            u=axis_basis(t)[0] if j==0 else (u-u.dot(t)*t).normalized()
            v=t.cross(u)
            rows.append([p+r*(u*cos(2*pi*i/n)+v*sin(2*pi*i/n)) for i in range(n)])
        return loft(name,rows,[m]*len(rows),smooth=True)

    def plate(name,p,u,v,axis,outline,depth,m):
        rows=[[p+x*u+z*v+h*axis for x,z in outline] for h in (0,depth)]
        return loft(name,rows,[m])

    def stud(p,d,m=gold,r=.033,h=.025,n=6):
        turned('Hex dog',p,d,[(r,0,m),(r,h,m)],n)

    def crown(p,d,w):
        u,v=axis_basis(d)
        points=[(-.5,.21),(-.24,-.025),(0,.36),(.24,-.025),(.5,.21),(.38,-.23),(-.38,-.23)]
        plate('Crownfin crest',p,w*u,w*v,d,points,.012,gold)
        plate('Crest foot',p,w*u,w*v,d,[(-.37,-.37),(.37,-.37),(.37,-.29),(-.37,-.29)],.012,gold)

    def gauge(p,d,r):
        u,v=axis_basis(d)
        turned('Manometer',p,d,[(r,0,dark),(r,.034,gold),
               (.83*r,.05,dark),(.79*r,.043,white)],16)
        for j in range(-4,5):
            a=radians(j*30); t=u*sin(a)+v*cos(a)
            plate('Scale',p+.042*d,r*t,r*(u*cos(a)-v*sin(a)),d,
                  [(.52,-.045),(.72,-.045),(.72,.045),(.52,.045)],.006,red if j>2 else dark)
        plate('Needle',p+.042*d,r*u,r*v,d,[(-.14,-.14),(.07,-.02),(.35,.62),(-.08,.07)],.012,red)
        stud(p+.052*d,d,dark,r*.105,.01,8)

    # Keep the exact old BoxCollider extrema. Both faces are visible as it swings.
    col=hatch_group
    center=V((0,-2.724,-.09))
    box((0,-2.645,-.09),(1.929,.154,1.929),dark,.075,name='Watertight slab')
    box((0,-2.713,-.09),(1.81,.085,1.81),white,.041,name='Enamel face')
    for k in (-1,1):
        box((-.864,-2.781,-.09+.63*k),(.316,.086,.123),gold,.032,name='Hinge strap')
        box((.803,-2.769,-.09+.49*k),(.137,.058,.284),dark,.023,name='Locking dog')
        box((.805,-2.799,-.09+.49*k),(.097,.023,.139),red,.01,name='Latch tab')
        for x in (-.73,.73):
            stud(center+Z*(.758*k)+X*x-Y*.028,-Y,dark,.045,.021)
    turned('Breech',center,-Y,[(.824,.023,dark),(.824,.042,gold),(.79,.078,gold),
           (.674,.078,copper),(.666,.057,dark),(.65,.057,blue),(.586,.074,blue),
           (.538,.074,gold),(.532,.074,blue),(.265,.074,dark),(.235,.092,dark)],48)
    for j in range(16):
        a=j*pi/8
        stud(center+.736*(X*cos(a)+Z*sin(a))-.075*Y,-Y,dark,.037,.021)
    # Inner face nearly flush with seal. The rear bezel fixes the aft bound.
    turned('Inside quick release',center,Y,[(.72,.15,dark),(.72,.162,gold),(.695,.18,gold),
           (.627,.18,dark),(.611,.172,blue),(.155,.172,blue)],32)
    for j in range(6):
        a=j*pi/3
        t=X*sin(a)+Z*cos(a)
        plate('Inside locking bar',center+.17*Y,t,Y.cross(t),Y,
              [(-.04,-.057),(.54,-.057),(.6,0),(.54,.057),(-.04,.057)],.009,gold)
        stud(center+.177*Y+.522*t,Y,dark,.036,.003)
        stud(center+.15*Y+.796*t,Y,gold,.039,.027)
    stud(center+.175*Y,Y,red,.152,.005,12)
    turned('Emergency handle',center,Y,[(.448,.17,dark),(.448,.18,red),
           (.365,.18,red),(.365,.17,dark)],24,True)


    col=wheel_group
    turned('Hub',spindle,-Y,[(.18,-.185,dark),(.18,-.112,gold),(.133,-.082,gold),
           (.133,.03,gold),(.157,.04,gold),(.157,.055,gold),(.127,.069,dark),(.115,.076,dark)],24)
    turned('Vermilion handwheel',spindle,-Y,[(.403,-.031,red),(.427,-.047,red),(.466,-.047,red),
           (.486,-.022,red),(.486,.022,red),(.466,.047,red),(.427,.047,red),(.403,.031,red)],40,True,True)
    for j in range(5):
        a=j*2*pi/5
        t=X*sin(a)+Z*cos(a)
        plate('Web spoke',spindle+Y*.023,t,t.cross(Y),-Y,
              [(.097,-.056),(.37,-.028),(.432,-.056),(.432,.056),(.37,.028),(.097,.056)],.046,gold)
    crown(spindle-Y*.075,-Y,.18)
    box(spindle+Z*.44,(.081,.108,.092),white,0,name='Index stripe')

    group('07  |  Gilt ribs and diving helmet')
    # Six structural straps track the crown. The raised handles leave the cable free.
    for i in range(6):
        a=(i+.5)*pi/3
        d=polar(a); t=Z.cross(d)
        path=[(.46,2.034),(.81,2.005),(1.24,1.927),(1.7,1.772),(2.065,1.588),
              (2.32,1.39),(2.47,1.18),(2.5,1.10)]
        rows=[]
        for j,(r,h) in enumerate(path):
            p=r*d+h*Z
            dr,dh=[y-x for x,y in zip(path[max(0,j-1)],path[min(len(path)-1,j+1)])]
            v=(dr*Z-dh*d).normalized()
            width=.055+.009*j
            rows.append([p+u*width*t+z*v for u,z in [(-1,-.072),(1,-.072),(1,.017),(.78,.035),(-.78,.035),(-1,.017)]])
        loft('Rolled rib',rows,[gold]*len(rows))
        for j in (2,4,6):
            r,h=path[j]
            v=(d*(r/2.9)+Z).normalized()
            stud(r*d+h*Z+v*.029,v,dark,.037,.019)
    for k in (-1,1):
        # Deep bowed carry rails over the crown.
        pipe('Shoulder guard',[V((k*x,y,z)) for x,y,z in
            [(1.31,-1.1,1.69),(1.34,-1.1,1.922),(1.335,-1.,2.022),(1.29,-.75,2.074),
             (1.29,.75,2.074),(1.335,1.,2.022),(1.34,1.1,1.922),(1.31,1.1,1.69)]],.052,gold,10)
        for j in (-1,1):
            turned('Rail socket',V((1.31*k,1.1*j,1.66)),Z,[(.111,-.01,dark),(.111,.132,gold),(.087,.159,gold)],10)
    turned('Hoist plate',V((0,0,1.98)),Z,[(.646,-.05,dark),(.646,.022,gold),
           (.608,.072,gold),(.44,.072,copper),(.408,.108,dark),(.4,-.05,dark)],36,True)
    for i in range(12):stud(.54*polar(i*pi/6)+2.048*Z,Z,dark,.033,.03)

    # Deep-sea lenses with coloured glass and a narrow reflected light arc.
    for i in range(1,6):
        d=polar(i*pi/3); t=Z.cross(d); p=d*2.48+.04*Z
        turned('Bullseye',p,d,[(.653,.016,glass),(.653,.089,glass),
            (.533,.11,glass),(.215,.135,glass)],24,smooth=True)
        arc=[]
        for j in range(9):
            ang=radians(18+j*6.5)
            v=(Z*cos(ang)-t*sin(ang))
            arc.append([p+d*h+r*v for r,h in [(.504,.108),(.552,.103),(.552,.113),(.504,.12)]])
        loft('Reflected arc',arc,[aqua]*len(arc))
        # Small low-profile keepers over the gasket.
        for j in range(4):
            a=j*pi/2
            r=Z*cos(a)+t*sin(a)
            plate('Window lock',p+.077*d,r,d.cross(r),d,
                  [(.694,-.043),(.795,-.065),(.821,-.04),(.821,.04),(.795,.065),(.694,.043)],.061,gold)
            stud(p+.781*r+.133*d,d,dark,.03,.007)

    group('08  |  Pressure bottles and regulators')
    for k in (-1,1):
        p=V((1.55*k,-2.395,0))
        turned('Air flask',p,Z,[(.152,-1.19,dark),(.23,-1.14,dark),(.245,-1.078,gold),
               (.245,-1.012,red),(.233,-.955,red),(.233,.691,white),(.233,.776,red),
               (.233,.885,red),(.212,.967,red),(.156,1.044,red),(.089,1.08,gold),
               (.089,1.157,dark),(.072,1.18,dark)],16,False,True)
        for z in (-.759,.533):
            turned('Band clamp',p+z*Z,Z,[(.228,-.086,gold),(.256,-.072,dark),
                   (.256,.072,gold),(.228,.086,dark)],16,True)
            box(p+z*Z+.278*Y,(.22,.294,.117),dark,0,name='Saddle')
            stud(p+z*Z-Y*.244,-Y,gold,.05,.038,8)
        turned('Cock',p+1.117*Z,Z,[(.066,0,gold),(.066,.176,gold),(.143,.176,red),
               (.143,.232,red),(.063,.232,gold),(.063,.26,gold)],12)
        gauge(p+1.18*Z-Y*.082,-Y,.137)
        pipe('High pressure line',[p+V((x*k,y,z)) for x,y,z in
              [(0,.024,1.172),(0,.136,1.429),(-.04,.235,1.52),(-.121,.399,1.533),
               (-.246,.611,1.488),(-.389,.926,1.45)]],.044,gold)
        # Protective bows clear of the moving door and the hinge barrel.
        pipe('Bottle cage',[p+V((x*k,y,z)) for x,y,z in
              [(.11,.27,-1.045),(.212,.03,-1.045),(.231,-.158,-.898),
               (.231,-.158,.774),(.197,-.096,.986),(.113,.067,1.046),(.057,.16,1.046)]],.035,gold)
        # Twin work lights on the brow with turned copper reflectors.
        q=V((.832*k,-2.391,1.201))
        turned('Searchlight',q,-Y,[(.136,-.267,dark),(.195,-.149,dark),(.195,.119,copper),
              (.207,.132,gold),(.207,.18,gold),(.167,.18,dark),(.15,.153,glow),(.133,.181,glow),
              (.081,.206,glow)],16)
        box(q+Y*.005-Z*.16,(.186,.26,.136),dark,0,name='Lamp foot')

    # Crownfin crest and enamel plate above the single entry.
    box((0,-2.43,1.363),(1.064,.17,.386),gold,.065,name='Maker’s plate')
    box((0,-2.519,1.367),(.995,.043,.324),dark,.021,name='Maker’s inlay')
    crown(V((0,-2.54,1.37)),-Y,.367)
    for k in (-1,1):
        for j in range(3):
            length=.206-.044*j
            box((k*(.218+length*.5),-2.542,1.424-.058*j),(length,.017,.025),gold,name='Wings')
        box((k*.343,-2.185,1.332),(.139,.448,.168),dark,0,name='Plaque mount')
    # Cleated landing and warning stripes. Keep the tread noses below the sill.
    for i in range(7):
        x=(i-3)*.29
        plate('Threshold',V((x,-3.226,-1.113)),X,Y,Z,
              [(-.107,-.03),(.042,-.03),(.108,.065),(-.041,.065)],.026,red)

    group('09  |  Instrument gallery')
    for i in range(6):
        a=(i+.5)*pi/3
        d=polar(a); t=Z.cross(d)
        p=d*2.267
        # The crew can stand clear of these flush panels between seats.
        box(p+Z*.02,(.46,.097,1.904),dark,.038,a,'Frame')
        for side in (-1,1):
            pipe('Grip',[p+t*.178*side-d*h+Z*z for h,z in
                 [(.03,-.444),(.111,-.398),(.111,.45),(.03,.494)]],.019,gold,6)
        gauge(p-d*.045+.695*Z,-d,.148)
        box(p-d*.055+.221*Z,(.217,.038,.428),copper,.017,a,'Intake')
        for h in range(5):
            box(p-d*.076+Z*(.085+.063*h),(.173,.015,.03),dark,angle=a,name='Grille')
        for h,m in [(-.131,glow),(-.224,red),(-.317,gold)]:
            stud(p-d*.042+h*Z,-d,m,.029,.033,8)
    for i in range(1,6):
        a=i*pi/3
        d=polar(a); t=Z.cross(d)
        for j in (-1,0,1):
            box((2.086+j*.123)*d-.641*Z,(1.118,.113,.021),copper,.009,a,'Cedar slat')
        for k in (-1,1):
            box(2.093*d+k*.514*t-.634*Z,(.031,.341,.016),gold,0,a,'Seat binding')
        box(1.902*d-.893*Z,(.33,.039,.085),gold,.01,a,'Locker pull')
        for k in (-1,1): stud(1.889*d+k*.123*t-.892*Z,-d,dark,.019,.024)
    # A compass worked into the deck, aligned to the entrance.
    for j in range(8):
        d=polar(j*pi/4); t=Z.cross(d); size=1.36 if j%2==0 else .944
        plate('Wind rose',-1.076*Z,d,t,Z,[(.242,0),(.48,.148),(size,0)],.005,gold)
        plate('Wind rose',-1.076*Z,d,t,Z,[(.242,0),(.48,-.148),(size,0)],.005,white)
    turned('Compass boss',-1.075*Z,Z,[(.27,-.012,gold),(.27,.006,gold),
           (.23,.006,dark),(.21,.004,dark)],24)
    crown(-1.072*Z,Z,.31)

    # One chamfer is sufficient on the smaller fittings. Do not modify the collider.
    for collection in (s.collection.children[7],s.collection.children[8]):
        for o in collection.objects:
            for modifier in o.modifiers:
                if modifier.type=='BEVEL': modifier.segments=1

    # Save all pieces before joining. Only the four assemblies are sent to Unity.
    b.ops.object.select_all(action='DESELECT')
    s.world=b.data.worlds.new('Studio')
    s.world.color=(.112,.16,.217)
    for area in b.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.shading.color_type='MATERIAL'
            space.shading.show_cavity=True
            space.region_3d.view_distance=10
            space.region_3d.view_rotation=V((-5,10,-3)).to_track_quat('-Z','Y')
    b.context.preferences.filepaths.save_version=0
    b.ops.wm.save_as_mainfile(filepath=str(out/'Nautilus.blend'))


def export():
    s=b.context.scene
    groups={int(c.name[:2])-1:c for c in s.collection.children if c.name[:2].isdigit()}
    assemblies=[]
    b.ops.object.select_all(action='DESELECT')
    for name,ids,pivot in [('Habitat',[0,1,2,5],(0,0,0)),('Hatch',[3],hinge),
                           ('Wheel',[4],spindle),('Outfitting',[6,7,8],(0,0,0))]:
        obs=[o for i in ids for o in groups[i].objects]
        for o in obs:o.select_set(True)
        b.context.view_layer.objects.active=obs[0]
        b.ops.object.convert(target='MESH')
        b.ops.object.join()
        o=b.context.object;o.name=name
        # Retain the source mesh names Unity already knows as well as the GameObjects.
        mesh_name={'Habitat':'Shell','Hatch':'Cube.054','Wheel':'Cylinder.092',
                   'Outfitting':'Outfitting'}[name]
        part=b.data.meshes.get(mesh_name)
        if part and part!=o.data:
            part.name=mesh_name+'-part'
        o.data.name=mesh_name
        assert o.data.name==mesh_name
        b.ops.object.transform_apply(location=True,rotation=True,scale=True)
        s.cursor.location=pivot;b.ops.object.origin_set(type='ORIGIN_CURSOR')
        b.ops.object.editmode_toggle()
        b.ops.mesh.select_all(action='SELECT')
        b.ops.mesh.normals_make_consistent(inside=False)
        b.ops.object.editmode_toggle()
        o.data.calc_loop_triangles()
        if name=='Hatch':
            lo,hi=o.bound_box[0],o.bound_box[6]
            if (V(lo)-V((-.028,-.089,-.9645))).length>1e-5 or (V(hi)-V((1.9585,.191,.9645))).length>1e-5:
                raise ValueError('Hatch dimensions would change the BoxCollider.')
        if name=='Habitat' and len(o.data.loop_triangles)!=38410:
            raise ValueError('Put visual additions in collections 07–09 to preserve the Habitat collider.')
        assemblies.append(o)
        print(name,len(o.data.loop_triangles))
        b.ops.object.select_all(action='DESELECT')
    for obj in assemblies: obj.select_set(True)
    b.ops.export_scene.fbx(filepath=str(out.parents[1]/'Assets/BelowTheSurface/Resources/DiveBell/Nautilus.fbx'),
        use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
        axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False)


def preview():
    # Reimport the actual Unity file. No lights or cameras are exported to the game.
    import _cycles
    b.ops.wm.read_factory_settings(use_empty=True)
    b.ops.import_scene.fbx(filepath=str(out.parents[1]/'Assets/BelowTheSurface/Resources/DiveBell/Nautilus.fbx'))
    s=b.context.scene
    for m in b.data.materials:
        if '_' not in m.name: continue
        p=m.node_tree.nodes.get('Principled BSDF')
        color=tuple((k/255)**2.2 for k in bytes.fromhex(m.name.split('_')[-1]))+(1,)
        p.inputs['Base Color'].default_value=color
        p.inputs['Metallic'].default_value=.5 if m.name.startswith('Brass') else .07
        p.inputs['Roughness'].default_value=.13 if m.name.startswith('Glass') else .425
        if m.name.startswith('Glow'):
            p.inputs['Emission Color'].default_value=color
            p.inputs['Emission Strength'].default_value=2.25
    s.world=b.data.worlds.new('Studio')
    s.world.use_nodes=True
    nt=s.world.node_tree
    def new(t):return nt.nodes.new('ShaderNode'+t)
    def link(f,a,t,n):nt.links.new(f.outputs[a],t.inputs[n])
    geo=new('TexCoord'); sep=new('SeparateXYZ'); ramp=new('ValToRGB'); bg=new('Background')
    link(geo,'Normal',sep,0)
    span=new('MapRange'); span.inputs[1].default_value=-.004;span.inputs[2].default_value=.526
    link(sep,'Z',span,0);link(span,0,ramp,0)
    ramp.color_ramp.elements[0].color=(.042,.23,.295,1)
    ramp.color_ramp.elements[1].color=(.003,.013,.031,1)
    ramp.color_ramp.interpolation='EASE'
    link(ramp,0,bg,0)
    path=new('LightPath'); mix=new('MixShader')
    link(path,0,mix,0);link(nt.nodes.get('Background'),0,mix,1);link(bg,0,mix,2)
    nt.nodes.get('Background').inputs[0].default_value=(.178,.246,.325,1)
    link(mix,0,nt.nodes.get('World Output'),0)
    s.render.engine='CYCLES'
    s.cycles.use_denoising=getattr(_cycles,'with_openimagedenoise',False)
    s.cycles.samples=12 if s.cycles.use_denoising else 48
    s.cycles.max_bounces=4;s.cycles.sample_clamp_indirect=3
    s.render.resolution_x=1280;s.render.resolution_y=1040;s.render.resolution_percentage=100
    s.view_settings.look='AgX - Medium High Contrast'
    pos=V((6.86,-13,4.88))
    b.ops.object.camera_add(location=pos)
    s.camera=b.context.object
    s.camera.rotation_euler=(V((0,-.25,.05))-pos).to_track_quat('-Z','Y').to_euler()
    s.camera.data.lens=65
    for position,power,size,color in [
            ((-4,-5.7,7),1150,5,(1,.838,.64)),
            ((5,-4,3.8),820,4,(.74,.865,1)),
            ((1,4,5.4),1750,3.4,(.46,.891,1)),
            ((-5,-1,.35),285,3,(.38,.73,1)),
            ((0,-6,.8),192,3,(1,.77,.51))]:
        b.ops.object.light_add(type='AREA',location=position)
        o=b.context.object
        o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=color
        o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
    s.render.filepath=str(out/'Preview.png')
    b.ops.render.render(write_still=True)


if __name__=='__main__':
    if '--from-blend' in sys.argv:
        b.ops.wm.open_mainfile(filepath=str(out/'Nautilus.blend'))
    else:
        build()
    export()
    if '--no-preview' not in sys.argv:
        preview()
