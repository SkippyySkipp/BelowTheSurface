"""Blender 5.3 background after patina.py --court. Stage outside Unity for review."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
import build as kit
from build import *
kit.out=out=root/('Palace' if '--palace' in sys.argv else 'Nacre')
if '--haven' in sys.argv: kit.out=out=root.parents[1]/'Assets/BelowTheSurface/Resources/Haven'
random.seed(1280)
bs=tree.nodes.get('Principled BSDF')
def image(key,raw=False):
 n=tree.nodes.new('ShaderNodeTexImage')
 n.image=bpy.data.images.load(str(out/(key+'.png')))
 if raw:n.image.colorspace_settings.name='Non-Color'
 n.image.pack()
 return n
color=image('Pigment')
light=image('Light')
relief=image('Relief',True)
surf=image('Surface',True)
normal=tree.nodes.new('ShaderNodeNormalMap')
sep=tree.nodes.new('ShaderNodeSeparateColor')
link=tree.links.new
link(surf.outputs[0],sep.inputs[0])
link(sep.outputs[0],bs.inputs['Metallic'])
link(sep.outputs[2],bs.inputs['Roughness'])
link(relief.outputs[0],normal.inputs['Color'])
link(normal.outputs[0],bs.inputs['Normal'])
link(color.outputs[0],bs.inputs[0])
link(light.outputs[0],bs.inputs['Emission Color'])
bs.inputs['Emission Strength'].default_value=.45
for i,n in enumerate(tree.nodes):n.location=(i%4*360,i//4*450)
def orb(p,r,c=14,n=12):
 p=V(p)
 if isinstance(r,(float,int)):r=(r,r,r)
 rings=[]
 for j in range(9):
    a=(j-4)*1.54/4
    rings.append([p+V((r[0]*cos(a)*cos(i*tau/n),r[1]*cos(a)*sin(i*tau/n),r[2]*sin(a))) for i in range(n)])
 sweep(rings,c,False,True)
def shell(p,s,k):
 p=V(p)
 for i in range(-5,6):
    a=i*.238
    d=(X*sin(a)+Z*cos(a))*(1-abs(i)*.054)*s
    tube([p,p+d*.4+Y*.08*s,p+d*.88,p+d],[.03*s,.081*s,.109*s,.035*s],10 if i%2 else 7,9)
 orb(p-Y*.13*s,.235*s,k)
def turret(x,y,h,w,full=False):
 p=V((x,y,0))
 def band(z,r,d,c,solid=False):
    tube([p+Z*(z+u*d) for u in [0,.18,.85,1]],[r*w*a for a in [.91,1,1,.92]],c,20,solid)
 tube([p+Z*z for z in (-.8,.35,.82,h-.5,h)],[w*a for a in [1.14,1.04,.84,.68,.95]],4,20,True)
 for z,r,c in [(0,1.18,6),(.31,1.1,7),(.6,.98,5),(h-1.52,.82,7),(h-.5,.81,10),(h-.15,.99,7),(h,1.12,6)]:
    band(z,r,.16,c)
 for i in range(10):
    d=X*cos(i*tau/10)+Y*sin(i*tau/10)
    tube([p+Z*z+d*(w*r) for z,r in [(.63,.94),(1.12,.82),(h-.6,.68),(h,.99)]],[.07,.054,.044,.07],10,7)
    d=X*cos((i+.5)*tau/10)+Y*sin((i+.5)*tau/10)
    for c,r,j in [(11,.17,.734),(14,.095,.82)]:
        q=p+d*w*j+Z*(h-1.36)
        tube([q,q+Z*.45,q+Z*.77],[r,r*.79,.015],c,8)
 for j in range(4):
    r=w*(1.16-.267*j)
    z=h+.16+j*.46
    tube([p+Z*z,p+Z*(z+.22),p+Z*(z+.55)],[r,r*.78,r*.54],2,24,full or j==0)
    band(z,1.17-.267*j,.073,7)
 for i in range(8):
    d=X*cos(i*tau/8)+Y*sin(i*tau/8)
    tube([p+d*w*r+Z*(h+z) for r,z in [(1.29,.43),(1.16,.19),(.5,1.17),(.05,2.17)]],[.013,.058,.041,.02],7)
 post(p+Z*(h+1.91),.08,.62,7,False)
 orb(p+Z*(h+2.4),(.12,.12,.24))
def court():
 for s in [-1,1]:
    turret(s*3.55,-2.83,3.49,.91)
    turret(s*3.55,2.83,4.87,1.02)
    for i in range(4):
        box((s*3.52,0,.13+i*.36),(.76,5.12,.35),4 if i%2 else 6)
    for i in range(-2,3):
        box((s*3.52,i*.86,1.58),(.81,.55,.53),5)
        if abs(i)<2:orb((s*3.52,i*.86,1.86),.091)
    for end in [-1,1]:
        y=end*2.83
        path=[(3.55*s,y,1.63),(2.91*s,y,2.93),(1.95*s,y,3.48),(1.12*s,y,3.77),(0,y,4.53)]
        tube(path,[.48,.41,.36,.36,.41],6,12,True)
        for v in [-1,1]:
            tube([V(q)+Y*.347*v for q in path],.079,7,9)
        for j in range(1,4):
            orb(V(path[j])+Y*end*.38,.11)
    for i in range(3):
        box((0,s*(3.05+i*.56),-.12-i*.075),(4.45,.56,.48),5)
        box((0,s*(3.29+i*.56),.122-i*.075),(4.4,.051,.028),7,False)
    shell((0,s*3.25,4.36),1.42,14)
    orb((0,s*3.42,4.39),.26)
    for y in (-1.36,1.36):
        p=V((2.53*s,y,0))
        tube([p-Z*.32,p+Z*.45,p+Z*3.16,p+Z*3.72],[.42,.26,.22,.46],5,16,True)
        for z in (.45,2.98,3.54):post(p+Z*z,.32,.13,7,False,16)
    tube([(s*2.54,-1.32,3.36),(s*2.71,0,3.94),(s*2.54,1.32,3.36)],.21,10,12,True)
    for i in range(-5,6):
        y=i*.23
        tube([(s*2.51,y,3.66),(s*2.45,y,3.4-.33*cos(y*2.4))],.018,7)
        orb((s*2.45,y,3.4-.33*cos(y*2.4)),.065)
 for i in range(6):post((0,0,-.16+i*.036),2.61-i*.21,.106,4 if i%2 else 6,False,40)
 post((0,0,3.74),3.21,.25,6,True,40)
 post((0,0,3.99),3.26,.11,7,False,40)
 profile=[(3.18,4.08),(2.71,4.32),(2.2,5.09),(1.51,5.64),(.68,6.12),(.23,6.57)]
 tube([Z*z for r,z in profile],[r for r,z in profile],2,40,True)
 for i in range(20):
    d=X*cos(i*pi/10)+Y*sin(i*pi/10)
    tube([Z*z+d*(r+.025) for r,z in profile],.058,7 if i%2 else 10,8)
 post((0,0,6.52),.32,.22,7,False,16)
 orb((0,0,6.88),(.23,.23,.42))
 for i in range(10):
    d=X*cos(i*pi/5)+Y*sin(i*pi/5)
    orb(Z*4.17+d*3.11,.104)
 for s in (-1,1):
    for i in range(7):
        q=V((s*R(2.7,3.12),R(-2,2),0))
        tube([q,q+X*.24*s+Z*.56,q+Z*R(.73,1.45)],[.115,.074,.013],13,7)
 for i in range(3):
    hoop((0,0,.056+i*.022),X*(1.16+i*.13),Y*(1.16+i*.13),.028,7 if i!=1 else 14,36)
def hoard():
 box((0,0,.29),(1.19,.77,.58),2)
 for j in range(7):
    a=(j-3)*.42
    beam((-.58,.38*sin(a),.56+.3*cos(a)),(.58,.38*sin(a),.56+.3*cos(a)),.17,.094,2 if j%2 else 6,False,up=Y*sin(a)+Z*cos(a))
 for z in [.086,.49,.589]: box((0,0,z),(1.26,.84,.066),7,False)
 for s in [-1,1]:
    cap=V((s*.591,0,.58))
    tube([cap,cap+s*X*.037],(.388,.282),8,28)
    tube([cap+s*X*.04+Y*.38*sin(j*.15)+Z*.296*cos(j*.15) for j in range(-10,11)],.028,7)
    for j in [-1,1]:
        tube([(j*.09,.454*s,.254),(j*.22,.451*s,.168),(j*.386,.455*s,.21)],.018,7)

    for u in [-1,1]:
        box((s*.47,u*.407,.31),(.095,.055,.59),7,False)
        for z in [.18,.32,.46]:orb((s*.47,u*.44,z),.025,10,8)
        beam((s*.14,u*.418,.15),(s*.42,u*.418,.4),.036,.047,10,False)
    tube([(s*.47,.413*sin(j*.15),.56+.36*cos(j*.15)) for j in range(-10,11)],.055,7)
    box((s*.598,0,.54),(.05,.7,.45),6,False)
    hoop((s*.64,0,.36),Y*.156,Z*.124,.029,7)
    shell((0,.445*s,.36),.36,14)
    orb((0,s*.5,.37),.094)
def herb(shade):
 for i in range(14):
    a=i*2.4;h=R(.5,1.05);r=1.21-h
    d=X*cos(a)+Y*sin(a)
    path=[];rings=[]
    for j in range(13):
        t=j/12
        v=a+sin(t*6+i)*.28
        u=Y*cos(v)-X*sin(v)
        p=d*(r*t**1.55)+u*(sin(t*7+i)*.044*t)+Z*(h*t-.06)
        path.append(p)
        w=.007+(.111 if shade else .088)*sin(t*pi)**.72*(1+.14*sin(t*29))
        rings.append([p+u*w*cos(k*pi/5)+d*w*(.22*sin(k*pi/5)+.31*cos(k*pi/5)**2) for k in range(10)])
    sweep(rings,15 if shade and i%4==0 else 13 if not shade else 3,True,True)
    tube(path,.008,15 if shade else 14,6)
    if shade or i%4==0:
        p=path[-1]
        orb(p,(.059,.059,.106),15 if shade else 14)
        for j in range(5):
            e=X*cos(j*tau/5)+Y*sin(j*tau/5)
            tube([p-Z*.144,p+e*.059-Z*.057,p+e*.066+Z*.027],[.02,.031,.003],3 if shade else 2,7)
 for i in range(5):
    rock((.105*cos(i*1.25),.105*sin(i*1.25),0),.101,.149,4,False)
if __name__=='__main__':
 sc=bpy.context.scene
 sc.render.engine='CYCLES'
 sc.cycles.samples=5
 sc.cycles.use_denoising=True
 sc.render.resolution_percentage=100
 sc.render.resolution_x=800
 sc.render.resolution_y=670
 sc.world=bpy.data.worlds.new('Lagoon')
 sc.world.color=(.17,.26,.34)
 sc.view_settings.view_transform='AgX'
 sc.view_settings.look='AgX - Medium High Contrast'
 bpy.ops.object.camera_add()
 cam=sc.camera=bpy.context.object
 cam.data.type='ORTHO'
 lights=[]
 for xyz,col in [((-1,-2,2),(1,.82,.62)),((2,0,1),(.4,.77,1)),((0,2,2),(.5,1,.92))]:
  bpy.ops.object.light_add(type='AREA')
  l=bpy.context.object;l.data.color=col
  lights.append((l,V(xyz)))
 for j,(name,f,size,z) in enumerate([('Court',court,14,2.92),('Hoard',hoard,1.99,.46),('Airleaf',lambda:herb(False),1.84,.46),('Shadebud',lambda:herb(True),1.84,.46)]):
  kit.index=j
  kit.export(name,f,0)
  target=V((20*j,0,z))
  cam.data.ortho_scale=size*1.05
  for l,offset in lights:
     l.location=target+offset*size*.57;l.data.energy=22*size**2;l.data.shape='DISK';l.data.size=size*.75
     l.rotation_euler=(target-l.location).to_track_quat('-Z','Y').to_euler()
  for ob in sc.objects:
     if ob.type!='MESH':continue
     ob.hide_render=not ob.name.startswith(name)
     if not ob.hide_render:
         assert not ob.data.validate()
         for poly in ob.data.polygons:
             if poly.area<1e-11: raise ValueError(('degenerate',name,poly.index))
  for suffix,v in [('front',(.39,-1,.37)),('back',(-.67,1,.17))]:
     cam.location=target+V(v)*size*1.46
     cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
     sc.render.filepath=str(out/(name+suffix+'.png'))
     bpy.ops.render.render(write_still=True)
 sc.render.film_transparent=True
 sc.render.image_settings.color_mode="RGBA"
 sc.render.resolution_x=sc.render.resolution_y=192
 for i,name in enumerate(["Airleaf","Shadebud"]):
  for ob in sc.objects:
     if ob.type=="MESH":ob.hide_render=not ob.name.startswith(name)
  target=V((40+i*20,0,.57))
  for l,offset in lights:
     l.location=target+offset*1.18
     l.rotation_euler=(target-l.location).to_track_quat('-Z','Y').to_euler()
  cam.data.ortho_scale=1.5
  cam.location=target+V((1.32,-3,.78))
  cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
  sc.render.filepath=str(out/(name+"Icon.png"))
  bpy.ops.render.render(write_still=True)
 for ob in sc.objects:ob.hide_render=False
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'Nacre.blend'),compress=True)
