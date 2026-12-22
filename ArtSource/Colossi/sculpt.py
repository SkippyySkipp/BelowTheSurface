"""Metres, Y up, nose +Z. Sweep and radial control cages share a skeleton across detail levels."""
import bpy as b, random, sys, tempfile, shutil
from math import *
from mathutils import Vector as V
from pathlib import Path
root=Path(__file__).resolve().parent
res=root.parents[1]/'Assets/BelowTheSurface/Resources/Colossi'
X,Y,Z=map(V,[(1,0,0),(0,1,0),(0,0,1)])
def xyz(p):x,y,z=p;return V((-x,-z,y))
def bone(name,p,parent='Base'):bones[name]=(V(p),parent)
def blend(a,b,t):
    t=min(1,max(0,t))
    return {a:1-t,b:t}
def chain(prefix,t,n):
    t=min(n-.001,max(0,t))
    return blend(prefix+str(int(t)),prefix+str(int(t)+1),t%1)
def surface(fun,nu,nv,m,rig='Base',closed=True,detail=True):
    # UV cuts live on loops to preserve a continuous shading normal at the seam.
    if low and detail:nu=max(4,round(nu*.5));nv=max(2,round(nv*.54))
    w=nu if closed else nu+1; start=len(verts)
    for j in range(nv+1):
        for i in range(w):
            u=i/nu;v=j/nv;p=fun(u,v)
            verts.append(xyz(p))
            weights.append({rig:1} if isinstance(rig,str) else rig(p,u,v))
    for j in range(nv):
        for i in range(nu):
            a=start+j*w+i;c=start+j*w+(i+1)%w
            faces.append((a,c,c+w,a+w))
            uv.append([((m%4+.015+.97*q/nu)/4,(m//4+.015+.97*t/nv)/4) for q,t in ((i,j),(i+1,j),(i+1,j+1),(i,j+1))])
def orb(p,r,m,rig='Base',n=12,axes=(X,Y,Z)):
    p=V(p);x,y,z=axes
    def fn(u,v):
        a=tau*u;t=pi*(v-.5)*.997
        return p+x*(r[0]*cos(a)*cos(t))+y*(r[1]*sin(t))+z*(r[2]*sin(a)*cos(t))
    surface(fn,n,max(5,n//2),m,rig)
def smooth(values,t):
    t=max(0,min(len(values)-1.000001,t*(len(values)-1)))
    i=int(t);s=t-i
    a,b0,c,d=[values[min(len(values)-1,max(0,j))] for j in range(i-1,i+3)]
    return b0+(c-a)*(.5*s)+(2*a-5*b0+4*c-d)*(.5*s*s)+(-a+3*b0-3*c+d)*(.5*s**3)
def rope(points,r,m,rig='Base',n=7,ref=Z,steps=None):
    path=list(map(V,points))
    def fn(u,v):
        tangent=(smooth(path,v+.001)-smooth(path,v-.001)).normalized()
        x=tangent.cross(ref).normalized();y=x.cross(tangent)
        if x.length<.01:x=X;y=Y
        size=max(.002,smooth(r,v)) if isinstance(r,list) else r
        return smooth(path,v)+(x*cos(tau*u)+y*sin(tau*u))*size
    surface(fn,n,steps or (len(path)-1)*2,m,rig)
def loft(path,m,rig='Base',n=32,seg=32):
    def fn(u,v):
        z,y,w,h=[smooth(q,v) for q in dims];a=tau*u
        return V((w*cos(a),y+h*sin(a),z))
    dims=list(zip(*path))
    surface(fn,n,seg,m,rig)
def eye(p,s,size,rig,alien=False):
    p=V(p);x=(X*s+Z*.42).normalized();z=V((-x.z,0,x.x))
    for d,w,h,c in [(0,1.3,1.16,3),(.13,1.08,1,7),(.28,1,.89,8),(.63,.76,.75,12 if alien else 9),(.74,.49,.62,8)]:
        orb(p+x*(d*size),(size*.35,size*h,size*w),c,rig,20,(x,Y,z))
    orb(p+(x*1.045+Y*.27+z*.18)*size,(size*.127,)*3,15,rig)
    rope([p+(z*j*.54+x*.46+Y*(.99-.149*j*j))*size for j in range(-2,3)],[.035,size*.32,.04],0,rig,9,X)
def turtle():
    bone('Neck',(0,0,2.6))
    neck=lambda p,u,v:blend('Base','Neck',(p.z-2.25)*.76)
    orb((0,-.24,0),(3.04,.97,4.12),2,n=38)
    loft([(2,0,1,.55),(3,-.04,1.04,.71),(4,.04,.86,.7),(4.8,.3,1.03,.9),(5.53,.39,1.11,.86),(6,.28,.87,.69),(6.47,.02,.39,.4),(6.57,-.07,.018,.024)],0,neck,36,36)
    orb((0,-.17,5.46),(.95,.48,1.08),2,'Neck',26)
    for s in [-1,1]:
        eye((s*.977,.52,5.67),s,.266,'Neck')
        orb((s*.225,.384,6.26),(.102,.065,.128),3,'Neck')
        rope([(s*.86,-.03,5.68),(s*.74,-.116,6.08),(s*.45,-.09,6.39),(0,-.19,6.565)],.042,3,'Neck',8,Y)
        for j in range(10):
            t=j*.44
            orb((s*(1.011-.13*cos(t)),.55+.33*sin(t),5.07+.32*cos(t)),(.078,.067,.095),7,'Neck',8)
        # Two-joint flippers with thick leading edge and scalloped trailing edge.
        for front in [True,False]:
            key=('Oar' if front else 'Heel')+('L' if s<0 else 'R')
            origin=V((s*2,-.32,1.97 if front else -2.53))
            bone(key,origin);bone(key+'Tip',origin+V((s*(2 if front else .98),-.53,-.75)),key)
            rig=lambda p,u,v:blend(key,key+'Tip',v*3.1-1.02)
            def wing(u,t):
                a=tau*u
                chord=smooth([.47,1.06,1.05,.82,.49,.02],t)*(1 if front else .72)
                return origin+V((s*t*(4.01 if front else 2.26),-.82*sin(t*2)+t*.15+.39*cos(a)*sqrt(max(.002,1-t)),-t*t*(3 if front else 2.14)+sin(a)*chord))
            surface(wing,24,26,0,rig)
            if not low:
                for j in range(1,9):
                    t=.095*j
                    for u in [.932,.012,.082]:
                        orb(wing(u,t),(.18*(1-t*.46),.038,.192*(1-t*.48)),1 if j%3 else 7,rig=lambda p,u,v:blend(key,key+'Tip',t*3.1-1.02),n=8)
    orb((0,.16,-.17),(3.27,1.45,4.24),3,n=48)
    def dome(a,t):
        return V((3.46*cos(a)*t,.132+1.71*max(0,1-t*t)**.71+.12*t*cos(a*2),4.5*sin(a)*t-.14))
    # Shingled growth rings separated by dark channels.
    for ring,(start,end,count) in enumerate([(0,.32,5),(.32,.63,9),(.63,.887,13),(.887,1,21)]):
        for j in range(count):
            def plate(u,v):
                a=(j+.5+.45*(ring%2)+(u-.5)*(.97-.12*abs(2*v-1)**5))*tau/count
                t=start+(end-start)*(.014+.969*v)
                return dome(a,t)+Y*(.033+(.17 if ring<3 else .096)*sin(pi*u)**.54*sin(pi*v)**.47)-Y*(.18*v**6 if ring==3 else 0)
            surface(plate,9,8,7 if ring==3 else 4+(j+ring)%3,closed=False)
    rope([dome(j*tau/48,1)-Y*.14 for j in range(49)],.145,7,n=10,ref=Y)
    # Branching staghorns, shelves, sponge chimneys and seagrass beds.
    for k in range(15):
        a=k*2.4;pt=dome(a,.14+.62*((k*7)%15)/15)-Y*.065
        h=random.uniform(.52,1.24)*(1.6 if k in (1,4,9) else 1)
        for j in range(3 if low else 6):
            d=X*cos(j*2.4)+Z*sin(j*2.4)
            q=pt+d*.21
            if k%3==0:
                r=q+(Y+d*.36)*h*(.6+random.random()*.49)
                rope([q,r-Y*.3,r],[.17,.139,.172],11,n=10)
                orb(r,(.112,.036,.112),3,n=8)
            elif k%3==1:
                c=10 if k!=4 else 12
                p=q+(Y*.54+d*.35)*h;r=p+(Y*.44+d*.15)*h
                rope([q,p,r],[.141,.09,.054],c)
                for side in [-1,1]:
                    tip=p+(Y*.35+X*side*.29)*h
                    rope([p-Y*.16,tip-Y*.2,tip],[.071,.057,.029],c)
                    orb(tip,(.061,.09,.061),11,n=7)
            else:
                orb(q+Y*(.18+j*.101)+d*.19,(.47,.127,.43),10+j%3,n=11)
            if not low:
                r=q+d*.22
                rope([r-Y*.23,r+Y*.24+d*.17,r+Y*.53+d*.16],[.059,.115,.009],13,n=6)

def jelly():
    bone('Crown',(0,1,0))
    def bell(u,v):
        a=tau*u;t=v*pi*.56
        r=.018+4.92*sin(t)*(1+.036*cos(12*a)*v+.048*cos(6*a)*v)
        return V((r*cos(a),.78+4.61*cos(t)+(.24*cos(12*a)+.12*cos(24*a))*v**6,r*sin(a)))
    surface(bell,120,27,0,'Crown')
    orb((0,1.77,0),(1.28,1.66,1.28),12,'Crown',32)
    for j in range(12):
        u=j/12
        rope([bell(u,t/12) for t in range(1,13)], [.033,.103,.031],14,'Crown',7,Y)
        rope([bell(u+i/144,1) for i in range(13)],.091,13,'Crown',7,Y)
        if not low:
            for i in range(1,6):
                q=bell(u+.05,.82+i*.029)
                orb(q,(.046+i*.012,)*3,15,'Crown',8)
        a=tau*u;d=V((cos(a),0,sin(a)));side=d.cross(Y)
        if j%2==0:
            path=[d*.42+Y*3.86,d*2.21+Y*2.55,d*2.31+side*.52+Y*1.17,d+side*.35+Y*.46,Y*1.76]
            rope(path,[.06,.36,.28,.04],11,'Crown',12,Y,22)
    for j in range(24):
        if low and j%3==2:continue
        a=tau*j/24;d=V((cos(a),0,sin(a)));side=d.cross(Y)
        frill=j%4==0
        p=d*(1.59 if frill else 4.48)+Y*(.95 if frill else .5)
        key='Silk'+str(j//3)+'_'
        length=8.7+2.3*sin(j*5.22)+(2 if frill else 0)
        if j%3==0:
            for i in range(4):bone(key+str(i),Y*(-i*3),key+str(i-1) if i else 'Base')
        rig=lambda p,u,v:chain(key,v*3,3)
        def tendril(u,t):
            theta=a+4.3*t;dx=V((cos(theta),0,sin(theta)))
            point=p-d*(.79*t+sin(4.5*t)*.42)+side*sin(8*t+.27*j)*(.14+t*.77)-Y*t*length
            if frill:
                return point+dx*((u-.5)*1.53+sin(t*39)*.22)*sqrt(1-t)+Y*(sin(t*68+u*4)*.172)
            return point+(d*cos(u*tau)+side*sin(u*tau))*(.106*(1-t)**.56+.016+.035*max(0,sin(41*t))**4)
        surface(tendril,9 if frill else 6,61 if frill else 29,10 if frill else (14 if j%2 else 9),rig,not frill)
def leviathan():
    for i in range(9):bone('Wake'+str(i),(0,0,3-3*i),'Wake'+str(i-1) if i else 'Base')
    def spine(p,u,v):return chain('Wake',(3-p.z)/3,8)
    # Wide blunt sensory rostrum, high cranial arch, narrow caudal peduncle.
    shape=[(-22,.68,.025,.04),(-20,.4,.37,.57),(-16,0,.67,.79),(-12,.13,1.02,1.27),(-8,.19,1.48,1.74),(-4,0,2.1,2.36),(0,-.21,2.64,2.91),(3,-.35,3.26,3.14),(6,-.61,3.53,2.92),(8,-.71,3.19,2.19),(10,-.81,2.56,1.53),(11.53,-.85,1.32,.74),(12,-.86,.04,.05)]
    loft(shape,0,spine,52,78)
    loft([(1,-2.34,.01,.01),(4,-2.31,2.56,1.27),(8,-2.02,2.89,1.15),(10.5,-1.73,2.17,.71),(11.88,-1.31,.1,.04)],2,spine,34,32)
    for s in [-1,1]:
        eye((s*3.11,-.32,8.04),s,.52,'Wake0',True)
        rope([(s*3.24,-1.23,7.26),(s*3.11,-1.16,8.31),(s*2.45,-1.29,10.3),(s*1.51,-1.14,11.37),(0,-1.21,11.96)],[.1,.17,.067],8,'Wake0',10,Y)
        # Paired brows and flexible filtering barbels.
        rope([(s*.26,1.78,3),(s*1.44,2.02,4.9),(s*2.56,1.22,6.45),(s*3.03,.57,7.94),(s*2.59,.22,9.62),(s*1.55,.13,10.92)],[.06,.37,.34,.11,.024],5,'Wake0',12,Y)
        for level in range(2):
            path=[(s*(2.11-level*.46),-1.66,10.67),(s*(3.18-level*.27),-2.14,9.31),(s*(3.84-level*.33),-2.55-level*.6,7.34),(s*4.23,-1.94-level,4.6),(s*4.1,-2.39-level*1.16,2.96)]
            rope(path,[.17,.09,.03],5,'Wake0',8,Y)
            orb(path[-1],(.115,.14,.26),12,'Wake0')
        for j in range(5):
            rope([(s*(.39+j*.52),-3.36+.059*j*j,5.4),(s*(.41+j*.5),-3.11+.062*j*j,8),(s*(.29+j*.39),-2.46+.048*j*j,10.23),(s*(.14+j*.19),-1.73+.031*j*j,11.21)],.054,5,'Wake0',6,Y)
        for j in range(6):
            x=s*(3.39-.116*j);z=6.54-j*.846
            gill=[(x*.73,1.49,z-.67),(x,.01,z),(x,-1.1,z-.14),(x*.82,-2.27,z-.65)]
            rope(gill,[.024,.39,.32,.056],3,spine,10)
            rope([V(q)+V((s*.295,0,.015)) for q in gill],[.012,.118,.083,.006],12,spine,7)
        for j in range(3):
            key='Glide'+('L' if s<0 else 'R')+str(j)
            origin=V((s*(2.19-j*.44),-.89+.21*j,2.1-4.39*j))
            bone(key,origin,'Wake'+str(round((3-origin.z)/3)))
            def blade(u,t):
                a=u*tau
                return origin+V((s*t*(8.67/(1+j*.62)),(.55*cos(a)*(1-t)**.59-1.8*sin(pi*t)+t*.97)*(1-.29*j),-t*t*(9-j*1.44)+sin(a)*smooth([1.11,2.73,1.58,.73,.3,.01],t)/(1+.44*j)))
            surface(blade,22,31,4+j,key)
            for k in range(3 if not low else 1):
                rope([blade(.244-.044*k,t/10)+Y*.05 for t in range(1,11)],[.13,.084,.006],12 if k==0 else 11,key,6,Y)
        # Upturned crescent, not a vertical shark tail.
        def fluke(u,t):
            a=u*tau
            return V((s*t*7.95,.34+1.7*t*t+.39*cos(a)*(1-t),-20.44-4.45*t*t+sin(a)*smooth([.94,1.57,1.01,.59,.01],t)))
        surface(fluke,21,27,5,spine)
        rope([fluke(.25,t/12) for t in range(13)],[.093,.064,.01],13,spine,7,Y)
        # Long photophore constellations.
        for j in range(32):
            t=.596-j*.016
            z,y,w,h=[smooth(q,t) for q in zip(*shape)]
            angle=.46+.21*sin(12*t)
            for k in range(1 if low else 2):
                ang=angle-.39*k
                p=V((s*w*cos(ang),y+h*sin(ang),z))
                size=(.082+.124*(.5+.5*cos(j*.83)))*(.64 if k else 1)
                orb(p,(size,size,size*1.5),12+k,spine,8)
    for j in range(14):
        t=.72-.045*j
        z,y,w,h=[smooth(q,t) for q in zip(*shape)]
        def crest(u,v):
            a=u*tau
            return V((.32*(1-v)*cos(a),y+h-.44+v*(1.37+.46*sin(j*.59)),z+sin(a)*1.34*(1-v)-2.53*v*v))
        surface(crest,12,10,10,spine)

for name,model,span in [('Reef',turtle,15),('Veil',jelly,21),('Trench',leviathan,43)]:
    if '--' in sys.argv and name not in sys.argv[sys.argv.index('--')+1:]:continue
    b.ops.wm.read_factory_settings(use_empty=True)
    scene=b.context.scene
    mat=b.data.materials.new('Mantle_'+name);mat.use_nodes=True
    tree=mat.node_tree;bs=tree.nodes.get('Principled BSDF')
    tex=tree.nodes.new('ShaderNodeTexImage')
    tex.image=b.data.images.load(str(res/(name+'.png')));tex.image.pack()
    tree.links.new(tex.outputs[0],bs.inputs['Base Color'])
    tree.links.new(tex.outputs[0],bs.inputs['Emission Color'])
    bs.inputs['Emission Strength'].default_value=.14 if name!='Veil' else .56
    bs.inputs['Roughness'].default_value=.44
    bones={'Base':(V((0,0,0)),None)}
    for low in (False,True):
        verts=[];faces=[];weights=[];uv=[]
        random.seed(26);model()
        if not low:
            arm=b.data.armatures.new(name+' Skeleton');rig=b.data.objects.new(name+'Rig',arm)
            scene.collection.objects.link(rig);b.context.view_layer.objects.active=rig
            b.ops.object.mode_set(mode='EDIT')
            for key,(p,parent) in bones.items():
                joint=arm.edit_bones.new(key);joint.head=xyz(p);joint.tail=xyz(p+Y*.35)
                if parent:joint.parent=arm.edit_bones[parent]
            b.ops.object.mode_set(mode='OBJECT')
        label=name+'_Distant' if low else name+'_Close'
        mesh=b.data.meshes.new(label);mesh.from_pydata(verts,[],faces)
        layer=mesh.uv_layers.new(name='Paint')
        layer.data.foreach_set('uv',[c for face in uv for pair in face for c in pair])
        mesh.materials.append(mat)
        if name=='Veil':
            mesh.materials.append(mat.copy())
            for face,coords in zip(mesh.polygons,uv):
                if coords[0][1]<.25:face.material_index=1
        import bmesh
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        for poly in mesh.polygons:poly.use_smooth=True
        obj=b.data.objects.new(label,mesh);scene.collection.objects.link(obj)
        obj.parent=rig;obj.modifiers.new('Skin','ARMATURE').object=rig
        groups={key:obj.vertex_groups.new(name=key) for key in bones}
        for index,row in enumerate(weights):
            for joint,weight in row.items():
                if weight>.0001:groups[joint].add([index],weight,'REPLACE')
        print(label,len(faces)*2,'triangles',len(bones),'bones')
    b.ops.export_scene.fbx(filepath=str(res/(name+'.fbx')),object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
    obj.hide_render=True;obj.hide_set(True)
    scene.render.engine='CYCLES';scene.cycles.samples=5
    scene.render.resolution_x=960;scene.render.resolution_y=720;scene.render.resolution_percentage=100
    scene.world=b.data.worlds.new('Continental shelf');scene.world.color=(.012,.056,.096)
    if name=='Veil':
        split=tree.nodes.new('ShaderNodeSeparateXYZ');coords=tree.nodes.new('ShaderNodeTexCoord')
        tree.links.new(coords.outputs['UV'],split.inputs[0])
        test=tree.nodes.new('ShaderNodeMath');test.operation='LESS_THAN';test.inputs[1].default_value=.25
        tree.links.new(split.outputs[1],test.inputs[0])
        mix=tree.nodes.new('ShaderNodeMixShader');clear=tree.nodes.new('ShaderNodeBsdfTransparent')
        mul=tree.nodes.new('ShaderNodeMath');mul.operation='MULTIPLY';mul.inputs[1].default_value=.67
        tree.links.new(test.outputs[0],mul.inputs[0]);tree.links.new(mul.outputs[0],mix.inputs[0])
        tree.links.new(bs.outputs[0],mix.inputs[1]);tree.links.new(clear.outputs[0],mix.inputs[2])
        tree.links.new(mix.outputs[0],tree.nodes.get('Material Output').inputs[0])
    for pos,watts,c in [((-.35,-.65,.83),13,(1,.87,.68)),((.48,-.57,.14),6,(.46,.73,1)),((0,.62,.43),19,(.19,.88,1))]:
        b.ops.object.light_add(type='AREA',location=V(pos)*span);o=b.context.object;o.data.energy=watts*span*span;o.data.size=.53*span;o.data.color=c
        o.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
    b.ops.object.camera_add();cam=scene.camera=b.context.object
    target={'Reef':V((0,-.19,.51)),'Veil':V((0,0,-3.14)),'Trench':V((0,4,0))}[name]
    direction={'Reef':(-.91,-1,.57),'Veil':(-.76,-1,-.21),'Trench':(-1.17,-.76,.42)}[name]
    cam.location=target+V(direction)*span;cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=44 if name!='Veil' else 31
    scene.render.filepath=str(root/(name+'.png'))
    with tempfile.TemporaryDirectory() as tmp:
        source=Path(tmp)/(name+'.blend')
        b.ops.wm.save_as_mainfile(filepath=str(source),compress=True,copy=True)
        shutil.copyfile(source,root/source.name)
    b.ops.render.render(write_still=True)
    scene.render.resolution_x=scene.render.resolution_y=256
    scene.render.film_transparent=True
    cam.data.lens={'Reef':48,'Veil':42,'Trench':56}[name]
    scene.render.filepath=str(res/(name+'Portrait.png'))
    b.ops.render.render(write_still=True)
