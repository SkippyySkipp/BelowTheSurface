"""Blender 4.5 background build. Meter scale, Z up. Rebuild from authored profiles and retain sculpt sources."""
import bpy, bmesh, random, math
from pathlib import Path
from math import sin,cos,pi,tau
from mathutils import Vector, Matrix
from mathutils.noise import noise
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets/BelowTheSurface/Resources/Abyss'
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=3
scene.render.bake.margin=4
scene.render.bake.use_clear=True
scene.render.bake.margin_type='EXTEND'
random.seed(1792)
U=random.uniform
V=Vector
up=V((0,0,1))
def radial(a,d,z):return V((cos(a)*d,sin(a)*d,z))
def rgb(s):
    return V(tuple((int(s[k:k+2],16)/255)**2.2 for k in (0,2,4)))
def tube(path,rs,base,end,n=8,flat=1,flute=0,glow=0,sway=0,tilt=0,rock=False,twist=0):
    # Parallel transported rings, folded profiles, ridged or fluted lips.
    pts=list(map(V,path))
    axis=(pts[-1]-pts[0]).normalized()
    if not axis.length:axis=up
    x=axis.cross(V((0,1,0)) if abs(axis.y)<.9 else up).normalized()
    origin=len(vertices)
    part=len(patches)
    patches.append((max(rs),len(rs)))
    phase=U(0,tau)
    for j,(p,r) in enumerate(zip(pts,rs)):
        t=j/(len(rs)-1)
        z=axis if rock or flute else (pts[min(len(pts)-1,j+1)]-pts[max(j-1,0)]).normalized()
        x=(x-z*x.dot(z)).normalized()
        y=z.cross(x)
        for i in range(n):
            a=tau*i/n+tilt+t*twist
            w=sin(3*a+phase)+.48*sin(5*a-1.1)
            radius=r*(1+(.105 if rock else .035)*w+(.052*sin(i*13+j*8) if rock else 0))
            v=p+(x*cos(a)+y*sin(a)*flat)*radius+z*(flute*r*w+.04*r*sin(2*a+phase) if rock or flute else 0)
            vertices.append(v)
            tint=rgb(base).lerp(rgb(end),t**1.45)*(.83+.16*t+.09*sin(i*4+phase))
            paint.append((*tint,(.35+.65*t*t) if glow else .12))
            if not j:continue
            k=(i+1)%n
            h=origin+(j-1)*n
            def uv(l,m):return (.04+.92*l/n,.035+.69*m/(len(rs)-1))
            face((h+i,h+k,h+n+k,h+n+i),part,[uv(i,j-1),uv(i+1,j-1),uv(i+1,j),uv(i,j)])
    for last in (0,1):
        ring=origin+last*(len(rs)-1)*n
        ids=list(range(n))[::1 if last else -1]
        face([ring+i for i in ids],part,[(.25+last*.5+.2*cos(i*tau/n),.86+.099*sin(i*tau/n)) for i in ids])
def face(ids,part,uv):
    faces.append(ids);coords.append((part,uv))

# The eye follows a different accent through each stratum.
dark=['382338','161356','281130','124549','0c081f']
mid=['b77240','715ef8','873040','31ac96','41245a']
fire=['ffbc53','69ffff','ff5a07','ffdf72','f41139']
def post(p,h,rs,c,d,n=8,lit=False,**kwargs):
    tube([V(p)+up*h*i/(len(rs)-1) for i in range(len(rs))],rs,c,d,n,glow=lit,**kwargs)
def spar(a,b,w,c='4d2730',d='b17844',lit=False,n=6):
    a,b=V(a),V(b)
    tube([a,a.lerp(b,.53),b],[w,w*.95,w*.82],c,d,n,glow=lit)
def jewel(p,r,b):
    post(p,r*1.6,[r*.31,r,r*.89,r*.09],mid[b],fire[b],8,True)
def loop(p,r,w,b,angle=tau):
    path=[V(p)+V((r*cos(angle*i/24),0,r*sin(angle*i/24))) for i in range(25)]
    tube(path,[w]*25,mid[b],fire[b],7,glow=True)
def wreck(k):
    # Tapered clinker strakes with exposed frames, snapped rigging and lamp rail.
    for side in (-1,1):
        def rail(x,t):
            return V((x,side*(.48+1.04*t)*(1-.049*x*x),-.21+t*(1.74+.072*x*x)+.13*x))
        for i in range(11):
            x=(i-5)*.8
            tube([rail(x,t) for t in (0,.29,.67,1)], [.14,.13,.11,.085],'361c29','d29857',6)
        for i in range(6):
            t=.12+.16*i
            path=[rail(x,t)+V((0,.04*side,0)) for x in range(-4 if i<3 else -2+k,5)]
            tube(path,[.205]*len(path),'452234','c1894e',4,.48,tilt=.78)
        for x in (1.6,3.2):
            jewel(rail(x,1),.16,0)
    mast=V((1,-.45,6.8-k*2))
    spar((0,0,0),mast,.23)
    for j in range(2-k):
        p=mast-up*(1+j*1.85)
        u=V((.58,1.88-j*.35,.21))
        spar(p-u,p+u,.103)
        for side in (-1,1):
            q=p+u*side
            spar(q,rail(3.2,1),.033)
        # Ragged strips of sail, billowing along the yard.
        for i in range(8):
            q=p+u*(i-3.5)*.24
            tube([q,q+V((.42,0,-.46)),q+V((.56,.04,-U(.84,1.65)))],[.27,.24,U(.07,.23)],'387271','ceab77',5,.14,tilt=1.78)
    spar((3,0,1.7),(5.3,0,3.8),.16)
    spar(mast,(5.3,0,3.8),.04)
def spire(p,h,r,b,a):
    pt=V(p)
    if b==1:
        tube([pt+radial(a,h*t*.26,h*t) for t in (0,.19,.76,.84,1)], [r*.66,r,r*.95,r*.89,.013],dark[b],fire[b],6,glow=1)
        for j in (-1,1):
            q=pt+radial(a,h*.19,h*.72)+radial(a+j*1.5,r*.62,0)
            jewel(q,.12*r,b)
    elif b==2:
        post(pt,h,[r*1.4,r,r*.72,r*.98,r*.68],dark[b],'604254',9,rock=True)
        post(pt+up*h*.94,h*.105,[r*.51,r*.62,r*.46],mid[b],'ffaf21',9,True,flute=.08)
        for j in range(3):
            path=[pt+radial(a+j*2+.31*sin(6*t),r*f,h*t) for t,f in [(0,1.42),(.34,.98),(.62,.91),(.84,.98),(1,.49)]]
            tube(path,[.08*r,.11*r,.072*r,.108*r,.19*r],'b31506','ff9c0b',6,glow=1)
    elif b==3:
        post(pt,h,[r*1.4,r,r*.9,r*.83,r*1.21],dark[b],'83b5a0',10)
        for t in (.05,.18,.81,.96):
            post(pt+up*t*h,h*.058,[r*1.28,r*1.4,r*1.22],'60382e','f0b04c',10)
        for i in range(6):
            q=pt+radial(i*tau/6,r*.86,.24*h)
            spar(q,q+up*h*.49,.063*r,mid[b],fire[b],True)
    elif b==4:
        tube([pt+radial(a,h*s,h*t) for s,t in [(0,0),(.06,.21),(.18,.62),(.14,.89),(-.04,1)]],[r,r*.87,r*.57,r*.27,.016],dark[b],'765068',8,rock=True)
        for j in range(3):
            jewel(pt+radial(a,h*.16+r*(.66-.12*j),h*(.52+j*.09)),.091*r,b)
    else:
        spar(pt,pt+radial(a,h*.41,h),r)
        for i in range(3):
            jewel(pt+radial(a,h*.41,h)+radial(i*2,r,0),r*.46,b)
def monument(b,k):
    if b==0:return wreck(k)
    if b==1:
        for i in range(9):
            a=i*2.4
            spire(radial(a,.45+i*.21,-.32),6.7-.48*i,.72-i*.042,b,a+k)
        loop((0,0,3),2.65,.054,b,5.43)
    elif b==2:
        for i in range(7):
            a=i*2.4
            spire(radial(a,i*.38,-.35),4.88-i*.42+sin(i+k),1-i*.084,b,a)
        for i in range(7):
            a=i*.9
            tube([radial(a+.24*sin(t*5),t*3,.06) for t in (.12,.41,.68,1)],[.44,.26,.19,.017],'ffb423','fa2804',6,.27,glow=1)
    elif b==3:
        for s in (-1,1):
            spire((s*2,0,-.43),5,.6,b,0)
            spire((s*2,1.8,-.53),U(1.7,4),.42,b,0)
        spar((-2.9,0,4.7),(2.9,0,4.7),.58,dark[b],'bb9b47',n=4)
        loop((0,-.48,4.7),1.05,.1,b)
        for i in range(7):
            x=i-3
            post((x*.72,0,5),2-.43*abs(x),[.51,.41,.01],dark[b],mid[b],4)
        jewel((0,-.57,4.26),.49,b)
    else:
        # Cathedral of teeth framing a vertical, blood-lit pupil.
        for s in (-1,1):
            for i in range(6):
                a=U(.17,.35)
                tube([(s*(2.33-i*.122)*f,i*.74,z*(1-.09*i)) for f,z in [(.7,-.5),(1,1.3),(1,3),(.6,4.51),(a,5.8)]],[.62,.52,.36,.18,.022],dark[b],'b1a3a2',7)
        for sign in (-1,1):
            tube([(x,1,2.65+sign*1.09*(1-x*x/4)) for x in (-2,-1,0,1,2)],[.09,.18,.21,.16,.09],dark[b],fire[b],7,glow=1)
        post((0,1,1.66),2,[.03,.24,.32,.19,.025],'af0217','ff3253',9,True)
def pedestal(b,k):
    # Deep footings and half-buried flakes lock each piece to the local slope.
    if b==1:
        post((0,0,-1.14),1.79,[2.76,2.92,2.62,1.87,1.01],'160f46','695ee5',11,rock=True)
        for i in range(14):
            a=i*2.4
            p=radial(a,U(1.85,2.54),-.55)
            spire(p,U(.94,2.41),U(.13,.34),1,a)
        if k:
            for i in range(3):
                loop((0,.14*i,4.2),1.36+i*.58,.043,1,4.38+i*.74)
    elif b==3:
        for side in (-1,1):
            p=V((2*side,0,-1.15))
            post(p,1.54,[1.32,1.31,1.13,1.03],dark[b],'368983',8)
            for t in (.29,.53,.74):
                post(p+up*t*1.54,.105,[1.26,1.39,1.2],'a57d25','ffc557',8)
            for j in range(5):
                q=V((side*(2.6+.11*j),-.39,2.5+.45*j))
                spar(q,q+V((side*.32,.04,.66)),.139,'0f736a','ffd75a',True)
            if k:
                for i in range(7):
                    x=side*(.24+i*.245)
                    spar((x,0,4.57),(x,.1,4.42-i*.26),.042,'997230','ffee84',True)
        for j in range(6):
            q=V((0,.46*j-1.28,-.65))
            tube([q+V((x,0,0)) for x in (-2.9,-1,1,2.9)],[.8,.82,.81,.77],'1b293f','407d76',4,.42,tilt=.78)
    elif b==0:
        for side in (-1,1):
            for j in range(4):
                p=V((.12+j*.79,side*(1.4-j*.1),.89+j*.18))
                post(p-up*.82,1.08,[.057,.089,.075],'271933','cf9842',6)
                jewel(p+up*.24,.084,0)
            for j in range(5):
                q=V((U(-3,3),side*U(.4,1.26),-.38))
                post(q,U(.51,1.13),[.54,.58,.48,.26],'342331','568376',7,rock=True)
        if k:
            for i in range(5):
                spar((-1+i*.54,-1,.64),(-.6+i*.65,1,.57),.17)
            spar((-3,0,.08),(-4.8,1,1.4),.19)
    elif b==4:
        for side in (-1,1):
            for i in range(5):
                p=V((1.76*side,i*.72,-1.5))
                post(p,2,[.72,.86,.42,.2],dark[b],'3c1936',6,rock=True)
                q=V((side*(1.96-i*.13),i*.57,1.24))
                spar(q,q+V((-.78*side,-.1,.45)),.16,dark[b],'faebdd')
        if k:
            for i in range(11):
                p=V((U(-1.36,1.36),-.13,U(-.3,.01)))
                post(p,U(.48,1.48),[.18,.151,.01],'2b1018','ffa693',7)
    for i in range(18):
        a=i*2.4
        p=radial(a,U(1.7,3.11),-.44)
        r=U(.19,.58)
        post(p,U(.49,1.06),[r,r*1.24,r*.77,r*.56],dark[b],mid[b],6,rock=True)
        if i%3==0:
            for j in range(3):
                q=p+radial(2*j,.16,.37)
                post(q,U(.18,.52),[.053,.104,.08,.038],mid[b],fire[b],6,True)
def model(b,f,k):
    if f==0:
        monument(b,k)
        pedestal(b,k)
        return
    if f==1:
        for i in range(3+k):spire(radial(i*2.4,i*.31,-.29),U(1.2,3.1),U(.27,.49),b,i*2.4)
    if f==2:
        for i in range(8):
            a=i*2.4
            h=U(.56,1.48)*(1+k*.61)
            p=radial(a,.21,-.12)
            tube([p+radial(a+t*.72,(.26+.12*sin(t*5))*t*h,h*t) for t in (0,.28,.49,.71,.9,1)],
                 [[.048,.068,.16,.19,.16,.025],[.065,.039,.11,.043,.16,.008],[.12,.18,.08,.17,.083,.01],[.09,.054,.16,.2,.11,.028],[.092,.061,.047,.03,.026,.012]][b],dark[b],['42c9a4','84f4ff','fc5712','71ef8e','bb0045'][b],6,.33,glow=b!=4 and i%3==0,tilt=a,twist=1.7)
            if k and i%2==0:
                q=p+radial(a+.72,.146*h,h)
                for j in range(4):
                    tube([q,q+radial(j*1.57,.142,.11),q+radial(j*1.57,.22,.18)],[.041,.117,.021],mid[b],fire[b],5,.57,glow=i==2)
            if b==4:jewel(p+radial(a+.72,.146*h,h),.062,b)
    if f==3:
        if b==0:
            for i in range(3):
                spar((-.42,i*.23,0),(.44,i*.23,.06),.16,n=4)
            loop((0,.24,.13),.24,.044,b)
        else:
            for i in range(5):
                a=i*2.4
                p=radial(a,i*.117,-.09)
                post(p,U(.24,.61),[.13,.21,.153,.071],dark[b],mid[b],6,rock=True)
                jewel(p+up*.22,.105,b)
    if f==4:
        for i in range(4):
            p=radial(i*2.4,i*.41,-.37)
            post(p,U(.92,2.35),[1,.97,.84,.77,.44],dark[b],mid[b],7,rock=True,twist=.4)
assets=[]
patches=[]
for b,band in enumerate(['Galleon','Prism','Caldera','Temple','Maw']):
    for f,form in enumerate(['Spire','Reef','Frond','Relic','Crag']):
        for k in range(2 if f<3 else 1):
            vertices=[];faces=[];paint=[];coords=[]
            model(b,f,k)
            assets.append((band+form+str(k),vertices,faces,paint,coords))
N=math.ceil(math.sqrt(len(patches)))
print('PATCHES',len(patches),N,flush=True)
mat=bpy.data.materials.new('Enamel')
mat.use_nodes=True
nodes=mat.node_tree.nodes; link=mat.node_tree.links.new
tex=nodes.new('ShaderNodeTexImage')
nodes.active=tex
highs=[];lows=[]
for index,(name,vertices,faces,paint,coords) in enumerate(assets):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    assert not mesh.validate(),name
    bm=bmesh.new();bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
    uv=mesh.uv_layers.new()
    for poly,(idx,values) in zip(mesh.polygons,coords):
        for l,(u,v) in zip(poly.loop_indices,values):
            uv.data[l].uv=((idx%N+u)/N,(idx//N+v)/N)
    col=mesh.color_attributes.new(name='Pigment',type='FLOAT_COLOR',domain='POINT')
    for v,c in zip(col.data,paint):v.color=c
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(mat)
    obj.location=((index%6)*14,(index//6)*9,0)
    high=obj.copy();high.data=mesh.copy();high.name='Sculpt_'+name
    bpy.context.collection.objects.link(high)
    bpy.context.view_layer.objects.active=high
    mod=high.modifiers.new('Carve','SUBSURF');mod.subdivision_type='SIMPLE';mod.levels=3 if 'Spire' in name else 2
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # Sculpt bedding planes, crumpled leaf veins, wind-carved grooves and pitting on dense geometry.
    rock='Crag' in name or 'Spire' in name
    amp=.024 if rock else .012
    normals=[v.normal.copy() for v in high.data.vertices]
    for v,n in zip(high.data.vertices,normals):
        p=v.co; x,y,z=p
        grit=noise(p*44)
        fold=noise(p*3.2)
        line=abs(sin(z*19+3*fold+grit*.4))**14 if rock else sin(37*(x+y)+3*fold+z*9)
        v.co+=n*(amp*(.58*fold+.23*grit-.38*line))
    for poly in high.data.polygons:poly.use_smooth=True
    high.data.update()
    highs.append(high);lows.append(obj)
    print(name,len(mesh.polygons),len(high.data.polygons),flush=True)
def select(o):
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def join(objs):
    copies=[]
    for o in objs:
        c=o.copy();c.data=o.data.copy();bpy.context.collection.objects.link(c);copies.append(c)
    select(copies[0])
    for c in copies:c.select_set(True)
    bpy.ops.object.join()
    return copies[0]
# Export a second shared mesh library for distant clusters.
lowset=[]
for obj in lows:
    far=obj.copy();far.data=obj.data.copy();far.name=obj.name+'_Far'
    bpy.context.collection.objects.link(far)
    far.location=(0,0,0)
    select(far)
    mod=far.modifiers.new('Distant silhouette','DECIMATE')
    mod.ratio=.42
    bpy.ops.object.modifier_apply(modifier=mod.name)
    lowset.append(far)
select(lowset[0])
for o in lowset:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(out/'Outer.fbx'),use_selection=True,bake_anim=False,
    apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,colors_type='LINEAR')
for o in lowset:bpy.data.objects.remove(o,do_unlink=True)
for high in highs:high.hide_set(True);high.hide_render=True
for o in lows:
    pos=o.location.copy();o.location=(0,0,0)
    select(o)
    bpy.ops.export_scene.fbx(filepath=str(out/(o.name+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,colors_type='LINEAR',mesh_smooth_type='OFF')
    o.location=pos
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Below.blend'),compress=True)
for o in highs:o.hide_set(False);o.hide_render=False
hi=join(highs);lo=join(lows)
for o in highs+lows:o.hide_render=True
select(lo);hi.select_set(True)
sculpt=bpy.data.materials.new('Eroded pigment');sculpt.use_nodes=True
hi.data.materials.clear();hi.data.materials.append(sculpt)
nodes=sculpt.node_tree.nodes;link=sculpt.node_tree.links.new
ao=nodes.new('ShaderNodeAmbientOcclusion');ao.samples=6;ao.inputs['Distance'].default_value=.32
attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='Pigment'
mul=nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.inputs[0].default_value=.82
link(attr.outputs[0],mul.inputs[1]);link(ao.outputs[0],mul.inputs[2])
geom=nodes.new('ShaderNodeNewGeometry')
ramp=nodes.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.37;ramp.color_ramp.elements[0].color=(.36,.26,.21,1);ramp.color_ramp.elements[1].position=.52
link(geom.outputs['Pointiness'],ramp.inputs[0])
edge=nodes.new('ShaderNodeMixRGB');edge.blend_type='MULTIPLY';edge.inputs[0].default_value=.59
link(mul.outputs[0],edge.inputs[1]);link(ramp.outputs[0],edge.inputs[2])
emit=nodes.new('ShaderNodeEmission');link(edge.outputs[0],emit.inputs[0])
link(emit.outputs[0],nodes.get('Material Output').inputs[0])
for label,mode in [('Pigment','EMIT'),('Relief','NORMAL')]:
    image=bpy.data.images.new(label,4096,4096,alpha=False)
    if mode=='NORMAL':image.colorspace_settings.name='Non-Color'
    tex.image=image
    bpy.ops.object.bake(type=mode,use_selected_to_active=True,cage_extrusion=.039,max_ray_distance=.08,margin=4)
    image.filepath_raw=str(out/(label+'.png'));image.file_format='PNG';image.save()
    print('BAKED',label,flush=True)
