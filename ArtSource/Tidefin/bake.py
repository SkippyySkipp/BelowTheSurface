"""Tidefin • sculpt a reusable relief sheet, then project it in Cycles.
Run in a fresh Blender session. Shading is authored in sRGB, heights in texels.
"""
from pathlib import Path
import bpy, numpy as np
from numpy import sin, cos, sqrt, exp, pi, clip
root=Path(__file__).resolve().parents[2]
tmp=root/'Library/Tidefin'
tmp.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
S=2048
rng=np.random.default_rng(74)
rgb=np.zeros((S,S,3),np.float32)
h=np.zeros((S,S),np.float32)

def color(c): return np.array(list(bytes.fromhex(c)),np.float32)
def noise(X,Y,w,d):
    a,b=X/w,Y/d
    i,j=a.astype(int),b.astype(int)
    vals=rng.uniform(-1,1,(j.max()+2,i.max()+2))
    u,v=a-i,b-j
    u=u*u*(3-2*u)
    v=v*v*(3-2*v)
    return (vals[j,i]*(1-u)+vals[j,i+1]*u)*(1-v)+(vals[j+1,i]*(1-u)+vals[j+1,i+1]*u)*v

# Quarter-sawn timbers. Warp brush strokes around each knot, with a
# raised lip on the sun-facing edge of individual knife cuts.
for row,base in enumerate(['A05731','BC7240','DE9851','6B392A','246466','AF7350']):
    Y,X=np.mgrid[0:192,0:S].astype('f')
    p=rng.uniform(0,20)
    g=Y+6*sin(X*.009+p+Y*.03)+2.2*sin(X*.026+Y*.05)+1.3*sin(X*.047+p+Y*.025)+noise(X,Y,65,45)*3
    shade=10*noise(X,Y,195,40)+6*noise(X,Y,43,25)+2*noise(X,Y,4,5)
    cut=shade*.009
    for k in range(4):
        dx=X-rng.uniform(116+460*k,465+460*k)
        dy=g-rng.uniform(38,148)
        r=sqrt((dx*.39)**2+dy**2)
        g-=.74*dy*exp(-r*r/1000)
        ring=sin(r*.93+sin(dx*.05))
        shade+=(-26*exp(-r*r/54)+16*ring*exp(-r*r/325))
        cut+=.41*ring*exp(-r*r/455)-1.2*exp(-r*r/100)
    shade+=6*sin(g*.19+p)+4*sin(g*.5+sin(X*.008))+2*sin(g*1.51+p)
    cut+=.15*sin(g*.26)+.065*sin(g*.9+X*.019)
    for m in range(112):
        a,b=rng.uniform(-60,S+60),rng.uniform(5,186)
        reach=rng.uniform(24,275)
        w=rng.uniform(.75,3.1)
        i,j=max(0,int(a-reach)),min(S,int(a+reach)+1)
        dx=(X[:,i:j]-a)/reach
        dy=g[:,i:j]-b+sin(dx*5+p)*rng.uniform(.2,2.7)+rng.uniform(-4,4)*dx
        fade=clip((1-dx**2)*2,0,1)
        line=clip((1-dx**2)*w-abs(dy)+.5,0,1)*fade
        lip=clip((1-dx**2)*w-abs(dy+w+1)+.5,0,1)*fade
        if m%3:
            shade[:,i:j]+=(-line+.58*lip)*rng.uniform(15,52)
            cut[:,i:j]+=-line*rng.uniform(.45,1.25)+lip*.19
        else:
            shade[:,i:j]+=line*rng.uniform(10,32)
            cut[:,i:j]+=.12*line
    rim=np.minimum(Y,191-Y)+noise(X,Y,38,27)*5
    shade+=-23*clip(1-rim/30,0,1)+21*exp(-((rim-16)/3)**2)
    if row==4:
        chip=clip((20+noise(X,Y,43,19)*8+noise(X,Y,5,6)*3-rim)*.68,0,1)
        shade*=.75
    block=color(base)+shade[...,None]*[1,.84,.65]
    if row==4: block=block*(1-chip[...,None])+chip[...,None]*(color('D18D51')+shade[...,None])
    rgb[row*192:(row+1)*192]=block
    h[row*192:(row+1)*192]=cut

for i,(base,turns) in enumerate([('DEAB68',32),('C89252',18)]):
    Y,X=np.mgrid[0:96,0:S].astype('f')
    theta=2*pi*(X/2048*turns+(Y-10)/76*3)
    twist=(.5+.5*cos(theta))**.42
    fiber=sin(7*theta+X*.13)*.45+.25*sin(theta*11-Y*.2)
    sl=slice(1152+i*96,1248+i*96)
    rgb[sl]=color(base)+((twist-.7)*78+fiber*15+noise(X,Y,3,3)*3)[...,None]*[1,.88,.68]
    h[sl]=twist*3+fiber*.22

# Canvas with a two-colour block print. Each outline is an original cut shape.
Y,X=np.mgrid[0:704,0:1024].astype('f')
stain=noise(X,Y,67,87)*9+noise(X,Y,17,12)*4
weave=sin(X*1.35)*cos(Y*1.35)+.4*sin(X*.71)
d=np.minimum(np.minimum(X,1023-X),np.minimum(Y,703-Y))
ink=color('EFD399')+(stain+weave*3-clip((76-d)/57,0,1)*32)[...,None]*[.91,1,1]
def paint(mask,c,opacity=1):
    t=clip(mask*opacity,0,1)[...,None]
    ink[:]=ink*(1-t)+(color(c)+stain[...,None]+weave[...,None]*4)*t
x=X+1.6*noise(X,Y,7,9)
y=Y+1.6*noise(X,Y,6,6)
def poly(c,*points):
    inside=np.zeros_like(X,dtype=bool)
    for (a,b),(u,v) in zip(points,points[1:]+points[:1]):
        if b!=v: inside^=((y>b)!=(y>v))&(x<(u-a)*(y-b)/(v-b)+a)
    paint(inside,c,.94)
def circle(a,b,r,c): paint((x-a)**2+(y-b)**2<r*r,c,.97)
deep='244649'
cream='EFD399'
red='B95330'
paint((abs(d-47)<6)|(abs(d-62)<2),red,.87)
paint((abs(d-30)<1.5)&(((X+Y)%18)<10),deep,.65)
# Leaping mullet, forked tail, carved gill and three scale marks.
poly(deep,(251,363),(309,415),(391,455),(464,465),(517,506),(606,518),(562,461),(636,431),(695,382),(804,454),(778,366),(808,287),(696,338),(623,288),(537,256),(486,258),(447,217),(402,209),(415,266),(341,289),(284,313),(254,341),(298,349))
poly(cream,(395,449),(430,419),(446,379),(441,330),(413,292),(390,280),(425,334),(428,380),(418,411))
circle(346,384,25,cream)
circle(342,383,12,deep)
poly(red,(446,328),(520,360),(604,351),(554,311),(497,298))
for i in range(3):
    xx,yy=494+i*46,412-i*i*4
    poly(cream,(xx,yy+17),(xx+22,yy),(xx,yy-19),(xx+8,yy))
for a,b,r in [(221,417,12),(202,466,18),(255,497,8)]:
    circle(a,b,r,deep)
    if r>10: circle(a,b,r-6,cream)
for i in range(2):
    wave=166+i*24+7*sin(X*.053+i*.3)
    paint((abs(y-wave)<5)&(abs(x-516)<(228-i*38)),deep,.83)
rgb[1344:,:1024]=ink
h[1344:,:1024]=.14*weave+stain*.026+((abs(d-47)<6)*.5)
chips=['363037','515160','B77030','F3BE64',
       'F4D497','AF4328','237878','40232A',
       'FCE68E','874828','CC8450','E7A968',
       'C3C5AA','709B98','173C45','F4AB46']
for i,c in enumerate(chips):
    Y,X=np.mgrid[0:176,0:256].astype('f')
    sy,sx=1344+i//4*176,1024+i%4*256
    pat=noise(X,Y,35,45)*5+noise(X,Y,6,9)*2+(Y/176-.5)*13
    rgb[sy:sy+176,sx:sx+256]=color(c)+pat[...,None]
    h[sy:sy+176,sx:sx+256]=.014*pat

def image(name,pixels,linear=False):
    im=bpy.data.images.new(name,S,S,alpha=False,float_buffer=linear)
    if linear: im.colorspace_settings.name='Non-Color'
    rgba=np.ones((S,S,4),'f')
    rgba[:,:,:3]=clip(pixels,0,1)
    im.pixels.foreach_set(rgba.ravel())
    im.update()
    im.pack()
    return im
surface=image('Gouge depth • 8 texel range',.5+h[...,None]/8,True)
pigment=image('Paint • before occlusion',rgb/255)
del rgb,h
scene=bpy.context.scene
scene.render.engine='CYCLES'
prefs=bpy.context.preferences.addons['cycles'].preferences
if any(d.type=='OPTIX' for d in prefs.get_devices_for_type('OPTIX')):
    prefs.compute_device_type='OPTIX'
    for dev in prefs.devices: dev.use=dev.type=='OPTIX'
    scene.cycles.device='GPU'
scene.cycles.samples=4
scene.cycles.use_denoising=False
def sheet(name,div):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=div,y_subdivisions=div,size=2)
    obj=bpy.context.object
    obj.name=name
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    obj.data.materials.append(m)
    return obj,m.node_tree
hi,tree=sheet('Carved cedar • high',256)
sub=hi.modifiers.new('Relief resolution','SUBSURF')
sub.subdivision_type='SIMPLE'
sub.levels=1
sub.render_levels=3
sub.uv_smooth='NONE'
tex=bpy.data.textures.new('Knife relief',type='IMAGE')
tex.image=surface
tex.extension='EXTEND'
disp=hi.modifiers.new('Raised grain and incisions','DISPLACE')
disp.texture=tex
disp.texture_coords='UV'
disp.strength=8*2/S
for f in hi.data.polygons: f.use_smooth=True
new=tree.nodes.new
link=tree.links.new
photo=new('ShaderNodeTexImage')
photo.image=pigment
ao=new('ShaderNodeAmbientOcclusion')
ao.inputs['Distance'].default_value=.009
ao.samples=4
link(photo.outputs[0],ao.inputs[0])
emit=new('ShaderNodeEmission')
link(ao.outputs[0],emit.inputs[0])
link(emit.outputs[0],tree.nodes.get('Material Output').inputs[0])
photo.location=(-700,190)
ao.location=(-360,210)
emit.location=(-120,240)
low,lowtree=sheet('Trim target • low',1)
hi.select_set(True)
bpy.context.view_layer.objects.active=low
node=lowtree.nodes.new('ShaderNodeTexImage')
lowtree.nodes.active=node
for kind,label in [('NORMAL','Normal'),('EMIT','Color')]:
    im=bpy.data.images.new('Tidefin_'+label,S,S,alpha=False)
    if kind=='NORMAL': im.colorspace_settings.name='Non-Color'
    node.image=im
    result=bpy.ops.object.bake(type=kind,use_selected_to_active=True,cage_extrusion=.006,max_ray_distance=.014,margin=0,normal_space='TANGENT')
    assert 'FINISHED' in result
    im.filepath_raw=str(tmp/(im.name+'.png'))
    im.file_format='PNG'
    im.save()
    arr=np.empty(S*S*4,'f')
    im.pixels.foreach_get(arr)
    v=arr.reshape(S,S,4)[12:-12,12:-12,:3]
    print(label,v.mean(axis=(0,1)),v.std(axis=(0,1)),flush=True)
    if kind=='NORMAL': assert v[...,2].mean()>.85 and v[...,1].std()>.015
    else: assert v[...,0].std()>.08
bpy.data.objects.remove(low,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'Relief.blend'),compress=True)

