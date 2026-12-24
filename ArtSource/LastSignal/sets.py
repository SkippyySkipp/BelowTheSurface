import bpy as b, bmesh, struct, random
from math import *
from mathutils import Vector,Euler
from pathlib import Path
random.seed(94)
b.ops.wm.read_factory_settings(use_empty=True)
out=Path('Assets/BelowTheSurface/Resources/LastSignal')
f=open(out/'Meridian.bytes','wb')
X=pi/2
colors={'Oak':'a95626','Teak':'633523','Gold':'eaa955','Ink':'122537','Sea':'13717b','Wax':'fff0bf','Red':'c34027','Skin':'c98558','Hair':'382724','Grey':'978475','Lamp':'ffab43','Ice':'59ffff','Stone':'325367','Suit':'d17c31','Water':'317b95','Cloud':'ffd595'}
colors.update(Leather='613322',Rose='913f35',Scarf='13717b',Glass='0a2a38')
def group(name):
 global objects
 objects=[]
 global parent
 parent=b.data.objects.new(name,None);b.context.collection.objects.link(parent)
def shape(k,m,p,s,r=(0,0,0),bev=0):
 bm=bmesh.new()
 if k==0:bmesh.ops.create_cube(bm,size=1)
 if k==1:bmesh.ops.create_uvsphere(bm,u_segments=32,v_segments=20,radius=.5)
 if k==2:bmesh.ops.create_cone(bm,cap_ends=True,segments=32,radius1=.5,radius2=.5,depth=1)
 bmesh.ops.scale(bm,vec=s,verts=bm.verts[:])
 if bev:bmesh.ops.bevel(bm,geom=[e for e in bm.edges if e.calc_face_angle(0)>.6],offset=min(min(s)*.39,bev),segments=3,affect='EDGES',clamp_overlap=True)
 for face in bm.faces:face.smooth=k==1 or (k==2 and len(face.verts)==4)
 mesh=b.data.meshes.new(m);bm.to_mesh(mesh);bm.free()
 o=b.data.objects.new(m,mesh);b.context.collection.objects.link(o);o.location=p;o.rotation_euler=r;o.parent=parent
 mat=b.data.materials.get(m) or b.data.materials.new(m)
 mat.diffuse_color=tuple((c/255)**2.2 for c in bytes.fromhex(colors.get(m,'ffffff')))+(1,)
 mesh.materials.append(mat);objects.append(o)
def box(m,p,s,w=.015,r=(0,0,0)):shape(0,m,p,s,r,w)
def orb(m,p,s,r=(0,0,0)):shape(1,m,p,s,r)
def cyl(m,p,d,h,r=(0,0,0)):shape(2,m,p,(d,d,h),r,.006 if d>.08 else 0)
def rod(m,a,z,d):
 v=Vector(z)-Vector(a);cyl(m,(Vector(a)+Vector(z))/2,d,v.length,v.to_track_quat('Z','Y').to_euler())
def ring(m,p,r,d,n=32):
 def point(i):return (p[0]+r*cos(i*tau/n),p[1],p[2]+r*sin(i*tau/n))
 for i in range(n):rod(m,point(i),point(i+1),d)
def finish():
 batches={}
 for o in objects:
  me=o.data;m=me.materials[0].name
  v,idx=batches.setdefault((o.get('joint',parent.name),m),({},[]));rot=o.rotation_euler.to_matrix()
  me.calc_loop_triangles()
  for tri in me.loop_triangles:
   axis=max(range(3),key=lambda i:abs(tri.normal[i]))
   for j in reversed(tri.vertices):
    vert=me.vertices[j];a=vert.co;p=rot@a+o.location;n=rot@(vert.normal if tri.use_smooth else tri.normal)
    u=a.x if axis!=0 else a.y;w=a.z if axis!=2 else a.y
    if m in ['Portrait','Chart','Letter','Dial','Hull']:
     u=u/(max(v.co.x for v in me.vertices)*2)+.5;w=w/(max(v.co[1 if axis==2 else 2] for v in me.vertices)*2)+.5
    else:u*=1.3;w*=1.3
    key=(p.x,p.z,p.y,n.x,n.z,n.y,u,w)
    idx.append(v.setdefault(key,len(v)))
 for (part,m),(v,idx) in batches.items():
  f.write((part+'|'+m+'\n').encode());f.write(struct.pack('<ii',len(v),len(idx)))
  f.write(b''.join(struct.pack('<8f',*a) for a in v));f.write(struct.pack('<%di'%len(idx),*idx))
 parent.hide_viewport=True
group('Desk')
for i in range(-9,10):box('Oak' if i%3 else 'Teak',(0,i*.184,-.04),(4,.182,.08),.005)
for x in [-1.6,1.6]:
 cyl('Teak',(x,.95,.38),.15,.85)
 for i in range(5):cyl('Wax',(x,.95,.63+i*.027),.172,.026)
rod('Teak',(-2,.95,.54),(2,.95,.54),.095)
for i,(m,x,y,a) in enumerate([('Chart',-.62,.319,.16),('Letter',-.29,-.29,-.031),('Portrait',.25,-.36,.15)]):
 s=[.59,.45,.34][i]
 box('Teak' if not i else 'Wax',(x,y,.017),(s+.022,s+.022,.034),.008,(0,0,a))
 box(m,(x,y,.036),(s,s,.004),0,(0,0,a))
 if i==2:
  for o in objects[-2:]:o['joint']='Photo'
finish()
group('Radio')
box('Teak',(0,0,.24),(.79,.31,.46),.055)
box('Gold',(0,-.152,.24),(.756,.04,.424),.018)
box('Sea',(0,-.17,.24),(.739,.03,.406),.014)
for i in range(10):box('Ink',(-.304+i*.028,-.189,.246),(.016,.018,.282-.003*(i-5)**2),.006)
box('Gold',(.167,-.192,.322),(.336,.025,.17))
box('Dial',(.167,-.208,.322),(.315,.012,.15),0)
for x in [.054,.28]:
 for m,d,y in [('Gold',.112,-.2),('Ink',.094,-.226),('Gold',.072,-.245)]:cyl(m,(x,y,.14),d,.03,(X,0,0))
 box('Wax',(x,-.263,.154),(.007,.005,.037))
 if x>.1:objects[-1]['joint']='Knob'
for x in [-.34,.34]:
 for h in [.07,.41]:cyl('Gold',(x,-.19,h),.022,.017,(X,0,0))
for x in [-.21,.21]:box('Gold',(x,0,.51),(.034,.06,.13))
box('Ink',(0,0,.57),(.47,.077,.058))
rod('Gold',(-.3,0,.44),(-.53,0,.97),.014)
orb('Lamp',(.16,-.197,.14),(.033,.025,.033))
finish()
group('Dock')
for i in range(38):box('Oak' if i%4 else 'Teak',(0,i*.25-5,.02),(2.3,.245,.16))
for x in [-1,1]:
 for i in range(5):
  y=i*2-4;cyl('Teak',(x,y,-.34),.235,2)
  for j in range(4):cyl('Wax',(x,y,.41+j*.044),.27,.041)
  if i<4 and not (x>0 and i in (1,2)):
   for j in range(8):
    def q(k):return (x,y+k*.25,.49-.16*sin(k*pi/8))
    rod('Wax',q(j),q(j+1),.04)
finish()
exec(Path('ArtSource/LastSignal/harbor.py').read_text())
exec(Path('ArtSource/LastSignal/portrait.py').read_text())
exec(Path('ArtSource/LastSignal/diver.py').read_text())
group('Wreck')
box('Sea',(0,1.1,1),(12,2,4),.37)
for x in range(-5,6):
 box('Ink',(x,.08,1),(.073,.131,3.6))
 for i in range(7):cyl('Gold',(x,-.007,-.5+i*.46),.05,.05,(X,0,0))
box('Hull',(-2,-.038,1.34),(4.9,.044,1.61),0)
for i in [1,3,5]:
 for m,r,y in [('Gold',1.39,-.052),('Ink',1.25,-.099),('Stone',1.12,-.144)]:cyl(m,(i,y,1.53),r,.08,(X,0,0))
 for j in range(14):cyl('Wax',(i+.656*cos(j*tau/14),-.107,1.53+.656*sin(j*tau/14)),.046,.041,(X,0,0))
for i in range(5):box('Teak',(random.uniform(4,6),.65,3),(.35,.34,random.uniform(.6,3)),.03,(0,random.uniform(-.65,.65),0))
box('Ink',(1,-.39,.64),(2,.98,.125))
finish()
group('Beacon')
for i,(m,d,h) in enumerate([('Ink',.38,.12),('Gold',.33,.06),('Ice',.257,.34),('Sea',.36,.084),('Gold',.29,.053)]):
 if not i:z=0
 cyl(m,(0,0,z+h/2),d,h);z+=h
for j in range(6):cyl('Gold',(.14*cos(j*tau/6),.14*sin(j*tau/6),.36),.023,.41)
box('Sea',(.517,0,.135),(.55,.32,.27),.045)
for x in [.38,.65]:
 cyl('Gold',(x,-.164,.154),.199,.044,(X,0,0))
 cyl('Ink',(x,-.189,.154),.148,.024,(X,0,0))
 for i in range(3):
  cyl('Wax',(x+.044*cos(i*tau/3),-.204,.154+.044*sin(i*tau/3)),.029,.015,(X,0,0))
  objects[-1]['joint']='Takeup' if x>.5 else 'Supply'
for i in range(3):
 stone('Ice',-.386+.082*i,-.085+.032*i,.102,.08,.077,.139+.061*i)
cyl('Gold',(-.31,-.056,.027),.31,.049)
finish()
group('Gate')
for r,m,d in [(4,'Stone',.86),(3.61,'Gold',.16),(3.44,'Ice',.073),(4.56,'Ink',.22)]:ring(m,(0,0,4),r,d,44)
for i in range(24):
 a=i*tau/24
 for m,y,s in [('Gold',-.39,.63),('Ink',-.47,.53),('Ice',-.55,.16)]:box(m,(4*cos(a),y,4+4*sin(a)),(s,.175,s),.049,(0,-a+pi/4,0))
for i in range(16):box('Stone',(0,-i*.51,-.23),(5,.49,.39))
for a in [-1,1]:
 for i in range(8):
  h=random.uniform(2,8)
  box('Stone',(a*(5+i*.52),1,h*.5-1),(.91,2,h),.14,(0,a*.22,0))
finish()
group('Vista')
for i in range(32):
 x=random.uniform(-18,18);y=random.uniform(2,23);h=random.uniform(1,7)
 orb('Stone',(x,y,-2),(4,4,h))
 for j in range(3):
  z=h*.5-2;end=(x+random.uniform(-1,1),y,z+random.uniform(.7,2.4))
  rod('Sea',(x,y,z),end,.119);orb(random.choice(['Lamp','Ice','Red']),end,(.38,.72,.33))
orb('Cloud',(4,30,10),(10,10,10))
ring('Ice',(4,30,10),6,.053,62)
finish()
group('Ray')
# Ray with continuous cambered wings and paired cephalic horns.
def wing(u,v,side):
 x=(u-.5)*2;span=abs(x)
 width=(1-span**1.38)**.79
 y=(v-.5)*4.38*width-1.23*span+.36*sin(pi*v)
 depth=(sin(pi*v)**.66)*width*(.104+.56*exp(-x*x*19))
 return (x*5.35,y,side*depth+.47*x*x+.08*cos(v*pi*2))
grid('Sea',94,38,lambda u,v:wing(u,v,1))
grid('Slate',94,38,lambda u,v:wing(1-u,v,-1))
for a in [-1,1]:
 for j in range(18):
  x,y,z=wing(.5+a*(.086+.021*j),.69-.081*sin(.74*j),1)
  orb('Ice',(x,y,z),(.156,.081,.049))
 orb('Sea',(a*.69,1.84,.114),(.33,1.34,.28),(.08,.11,a*.21))
 orb('Ink',(a*.823,1.65,.239),(.256,.34,.18))
 orb('Ice',(a*.886,1.72,.273),(.16,.22,.12))
for i in range(13):
 def tail(j):return (.59*sin(j*.44)*j/13,-1.82-.38*j,.07-.064*j)
 rod('Ink',tail(i),tail(i+1),.176-i*.011)
finish()
exec(Path('ArtSource/LastSignal/details.py').read_text())
f.close()
for o in b.data.objects:
 if not o.parent:o.hide_viewport=False;o.hide_set(o.name not in ['Desk','Radio'])
b.data.objects['Radio'].location=(.27,.19,0)
exec(Path('ArtSource/LastSignal/studio.py').read_text())
