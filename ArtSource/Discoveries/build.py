"""Meter-scale modular salvage library. Run in Blender 5.3, background, factory settings."""
import bpy,bmesh,random,math
from math import sin,cos,pi,tau
from mathutils import Vector as V
from pathlib import Path
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets/BelowTheSurface/Models/Discoveries'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
R=random.uniform
Z=V((0,0,1));X=V((1,0,0));Y=V((0,1,0))
mat=bpy.data.materials.new('Patina')
mat.use_nodes=True
tree=mat.node_tree
tex=tree.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(root.parents[1]/'Assets/BelowTheSurface/Resources/Discoveries/Pigment.png'))
tex.image.pack()
tree.links.new(tex.outputs[0],tree.nodes.get('Principled BSDF').inputs[0])
class Part:
 def __init__(self):
    self.v=[];self.f=[];self.uv=[]
 def face(self,f,c,uv):
    self.f.append(f)
    self.uv.extend([((c%4+.018+.964*u)/4,(c//4+.018+.964*v)/4) for u,v in uv])
 def make(self,name):
    m=bpy.data.meshes.new(name)
    m.from_pydata(self.v,[],self.f);m.update()
    m.uv_layers.new(name='Patina').data.foreach_set('uv',[x for uv in self.uv for x in uv])
    bm=bmesh.new();bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),name
    bm.to_mesh(m);bm.free();m.update()
    m.materials.append(mat)
    o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o)
    return o

def sweep(rings,c,solid=True,wrap=False):
 p=body if solid else detail
 start=len(p.v);n=len(rings[0]);k=len(rings)
 for ring in rings:p.v.extend(ring)
 for i in range(k-1):
    for j in range(n):
        a=start+i*n+j;b=start+i*n+(j+1)%n
        u,v=(i/(k-1),(i+1)/(k-1))
        w,h=(j/n,(j+1)/n) if wrap else (0,1)
        # Thin chamfers get a sliver of the worn edge. Mapping a full tile here
        # samples unrelated emissive tiles at grazing angles and distant mip levels.
        if not wrap and n==8:
            if j%2:
                w,h=(0,.023) if j<4 else (.977,1)
            else:
                width=(p.v[a]-p.v[b]).length
                h=max(.12,min(1,4*width/max(.001,(p.v[a+n]-p.v[a]).length)))
        p.face((a,b,b+n,a+n),c,[(u,w),(u,h),(v,h),(v,w)])
 for i in [0,k-1]:
    p.face(tuple(start+i*n+j for j in range(n)),c,[(.5+.48*cos(tau*j/n),.5+.48*sin(tau*j/n)) for j in range(n)])
def axes(d,up=Z):
 d=d.normalized()
 if abs(up.dot(d))>.97:up=Y if abs(d.y)<.9 else X
 a=d.cross(up).normalized()
 return a,a.cross(d).normalized()
def beam(a,b,w,h,c,solid=True,torn=0,up=Z):
 a,b=V(a),V(b);d=b-a;u,v=axes(d,up)
 cut=min(w,h)*.13
 q=[(-w/2+cut,-h/2),(w/2-cut,-h/2),(w/2,-h/2+cut),(w/2,h/2-cut),(w/2-cut,h/2),(-w/2+cut,h/2),(-w/2,h/2-cut),(-w/2,-h/2+cut)]
 sweep([[p+u*x+v*y+(d.normalized()*R(-torn,torn) if i else V()) for x,y in q] for i,p in enumerate([a,b])],c,solid)
def box(pos,size,c,solid=True):
 x,y,z=pos;w,l,h=size
 beam((x-w/2,y,z),(x+w/2,y,z),l,h,c,solid)
def tube(path,r,c,n=8,solid=False,rough=0):
 path=list(map(V,path));rings=[];ref=Z
 for i,p in enumerate(path):
    u,ref=axes(path[min(len(path)-1,i+1)]-path[max(0,i-1)],ref)
    s=r[i] if isinstance(r,list) else r
    w,h=s if isinstance(s,tuple) else (s,s)
    rings.append([p+(u*(cos(tau*j/n)*w)+ref*(sin(tau*j/n)*h))*R(1-rough,1+rough) for j in range(n)])
 sweep(rings,c,solid,True)
def hoop(p,u,v,r,c,n=16):
 tube([V(p)+u*cos(i*tau/n)+v*sin(i*tau/n) for i in range(n+1)],r,c,6)
def post(p,r,h,c,solid=True,n=9):
 p=V(p);tube([p,p+Z*h],r,c,n,solid)
def rock(p,r,h,c=4,solid=True):
 p=V(p);tube([p-Z*.26,p+Z*h*.31,p+Z*h*.81,p+V((.16*r,.13*r,h))],[r,r*.95,r*.78,r*.54],c,7,solid,.2)
def cargo(p,w=.7):
 x,y,z=p
 box((x,y,z+w*.48),(w,w,w*.96),0)
 for s in [-1,1]:
    for j in [.12,.83]:box((x,y+s*w*.5,z+w*j),(w,.055,.085),1,False)
    beam((x-w*.44,y+s*w*.52,z+.06),(x+w*.44,y+s*w*.52,z+w*.9),.045,.085,1,False)
    box((x+s*.31*w,y,z+w*.99),(.07,w+.06,.056),8,False)
def crystal(p,h,c=13,lean=0,solid=True):
 p=V(p);d=V((lean,R(-.19,.19),1))*h
 r=h*R(.09,.17)
 tube([p-Z*.13,p+d*.3,p+d*.8,p+d],[r*.8,r,r*.87,.012],c,5,solid,.08)
def garden(p,count,h=1):
 x,y,z=p
 for i in range(count):
    a=i*2.4;crystal((x+cos(a)*.29,y+sin(a)*.29,z),R(.34,1.1)*h,14 if i%4==0 else 13,.29*cos(a),h>1.4)
def cache():
 box((0,0,.22),(.86,.55,.48),0)
 box((0,0,.5),(.91,.59,.155),2,False)
 for s in [-1,1]:
    box((0,s*.287,.4),(.92,.052,.064),7,False)
    for j in [-1,1]:
        box((s*.306,.29*j,.26),(.082,.05,.54),7,False)
        box((0,.31*j,.32),(.18,.038,.23),8,False)
        box((0,.335*j,.34),(.095,.027,.125),14,False)
    box((s*.306,0,.586),(.082,.626,.049),7,False)
 hoop((0,0,.608),X*.135,Y*.135,.019,14,12)
 crystal((0,0,.58),.28,14,0,False)
def hull(big=False,iron=False):
 L=6.65 if big else 3.65
 W=2.6 if big else 1.28
 H=3.25 if big else 1.23
 count=9 if big else 6
 def loc(s,t,z):
    f=.96-.61*t**4
    return V((s*W*f*(.77+.23*z),L*t,H*z+.39*t*t-.18))
 for s in [-1,1]:
    for j in range(-4,4):
        start=j/4;end=start+.25
        if j==(-1 if alt else 0) or (j==1 and s==-1):continue
        # Torn planking, gaps through the waist and bent gunwales.
        for i in range(count):
            if i>count-3 and R(0,1)<.25:continue
            a=loc(s,start,(i+.5)/count);b=loc(s,end,(i+.5)/count)
            if j==(-2 if alt else -1):b-=Y*R(.02,.29)
            beam(a,b,.115,H/count*.96,(9 if i==2 else 8 if i<6 else 10) if iron else (2 if i==count-2 else random.choice([0,0,1])),True,.11 if j in [-2,3] else .016)
        a=loc(s,start,0);b=loc(s,start,1)
        beam(a-Z*.41,b,.17,.19,8 if iron else 3,True,.09)
        if j in [-4,-3,2,3]:
            endp=loc(s,end,1)
            beam(b,endp,.2,.155,7 if iron else 1)
            for p in [b,endp]:beam(p,p+Z*.55,.083,.075,8 if iron else 3,False,.045)
            beam(b+Z*.54,endp+Z*.54,.088,.082,9 if iron else 1,False)
            if iron:
                p=loc(s,start+.125,.69)+X*s*.098
                tube([p-X*s*.13,p+X*s*.06],.247,11,12)
                hoop(p+X*s*.07,Y*.245,Z*.245,.04,7)
    for j in [-3,-2,2,3]:
        p=loc(s,j/4,.79)
        beam(p+X*(s*.07)-Z*.24,p+X*(s*.07)+Z*.24,.155,.12,7 if not iron else 9,False)
        for level in [-.16,.16]:
            q=p+X*(s*.146)+Z*level
            tube([q,q+X*s*.054],.043,8,7)
        # Mussel colonies with kelp draped over the strakes.
        for k in range(6):
            a=p+V((s*.117,k*.054,-.19+.053*sin(k)))
            tube([a,a+X*.106*s],[.092,.053],5 if k%2 else 6,6)
            tube([a,a+V((s*.053,.08,-.31)),a+V((s*.156,.115,-.38-.21*sin(k)))],[.046,.052,.008],2,5)
    for i in range(5):
        t=R(-.82,.84)
        p=loc(s,t,0)+X*s*R(.45,1.15)
        beam((p.x,p.y,.04),(p.x+R(-.43,.43),p.y+R(.35,1.44),.08),.22,.104,9 if iron else 0,False,.18)
 for s in [-1,1]:
    y=s*L
    # Solid bow and stern knees join the keel to the upper strakes.
    for side in [-1,1]:
        foot=loc(side,s,0)-Z*.27
        beam(foot,loc(side,s,1)+Z*.12,.171,.191,8 if iron else 3)
        beam(foot,(0,y,.009),.129,.151,8 if iron else 3)
    beam((0,y,-.25),(0,y+s*.32,H+.53),.32,.33,8 if iron else 3)
    for j in range(7):
        t=s*(.31+j*.087)
        box((0,t*L,.014),(loc(1,t,0).x*2,.078*L,.091),8 if iron else 3,False)
    for i in range(count):
        p=loc(1,s,(i+.5)/count)
        box((0,p.y,p.z),(p.x*2+.09,.16,H/count),8 if iron else 0)
 if big:
    # Break the deck back to expose the lower ribs. Leave the centre open for divers.
    for s in [-1,1]:
        for j in [-1,1]:
            beam((s*2.07,j*3.54,3.14),(s*1.89,j*R(1.43,2.97),3.03),.32,.16,8 if iron else 1,False,.15)
            beam((s*1.9,j*3.54,.18),(s*1.84,j*4.61,3.17),.17,.19,8 if iron else 3)
        for i in range(7):
            q=V((s*2.41,-3.21+i*.31,3.35))
            tube([q,q+Z*.088],[.153,.119],7,8)
    for j in [-3,-2,1,2,3]:
        t=j*.25;p=loc(1,t,.93)
        box((0,p.y,p.z),(2*p.x,.21,.22),8 if iron else 3)
        if j in [-3,2] or alt and j==1:
            for i in range(6):
                box((0,p.y+i*.275,p.z+.18),(2*p.x,.264,.14),10 if iron else random.choice([1,0]))
    for j in [-1,1]:
        # Stow cargo behind the ribs, clear of both swim-through breaches.
        for i in range(3):cargo((j*1.27,j*(2.1+i*.86),0),.74)
    if iron:
        # Wheelhouse, boiler, stack bands and a snapped radio aerial.
        box((0,-4.37,3.75),(3.21,1.64,1.28),10)
        for i in range(-2,3):
            box((i*.586,-3.51,4.02),(.5,.115,.43),11,False)
            box((i*.586,-3.44,4.11),(.43,.018,.035),13,False)
        box((0,-4.34,4.47),(3.6,1.94,.17),9)
        for x in ([-.73,.73] if alt else [0]):
            post((x,3.4,3.29),.49,2.76,9)
            for h in [3.57,5.23,5.87]:post((x,3.4,h),.54,.16,8,False)
        for x in [-1,1]:
            tube([(x*2.56,2,1),(x*2.9,1,1),(x*2.9,.25,.38),(x*3,-1,.15)],.104,9)
        return
 else:
    for y in [-2.25,1.9]:box((0,y,.74),(1.96,.31,.145),1)
    cargo((.27,-1.44,0),.59)
    beam((-1.44,-2,.3),(-1.8,1.7,.15),.088,.12,1,False)
    for i in range(5):hoop((-.4,1.18,.055+i*.056),X*.33,Y*.285,.036,1,14)
 h=6.75 if big else 2.55
 base=V((.5 if alt else -.4,L*.52,0));top=base+V((.37 if alt else -.56,.22,h))
 tube([base,top],[.172,.105],3,9,True)
 beam(top-X*1.64-Z*.35,top+X*1.41-Z*.61,.132,.155,1,True,.135)
 for s in [-1,1]:
    a=loc(s,-.69,.96);b=top+X*s*1.25-Z*.5
    tube([a.lerp(b,t)-Z*sin(pi*t)*(.82 if big else .46) for t in [j/12 for j in range(13)]],.039,1,6)
 for i in range(4):post(top-Z*(.65+i*.071),.142,.066,1,False)
 for i in range(6):
    p=top+X*(i*.184-.94)-Z*.39
    beam(p,p+V((.16,.17,-R(.47,1.29))),.177,.034,2,False,.06)
def pillar(x,y,h,r=.47):
 post((x,y,-.19),r*1.34,.48,6)
 n=max(1,int(h/.77))
 for i in range(n):
    a=V((x,y,.29+i*h/n));b=a+Z*(h/n-.023)
    tube([a,b],[r,r*.98],5 if i%2==0 else 4,10,True,.053)
    if i==n-1 or i==0:post(a,r*1.1,.12,7 if alt else 6,False,10)
 box((x,y,h+.39),(r*2.56,r*2.56,.25),6)
def arch(p,h=2.72,r=1.72,broken=False):
 x,y,z=p
 for s in [-1,1]:pillar(x+s*r,y,h if not broken or s<0 else h*.62)
 for j in range(11):
    if broken and j<6:continue
    a=j*pi/11;b=a+pi/11-.014
    q=V((x,y,z+h+.49))
    def pt(t,d):return q+V((cos(t)*d,0,sin(t)*d))
    rings=[]
    for t in [a,b]:
        rings.append([pt(t,r+off)+Y*depth for off,depth in [(-.32,-.38),(.39,-.38),(.39,.38),(-.32,.38)]])
    sweep(rings,6 if j in [2,5,8] else random.choice([4,5]),True)
    if j==5:
        box((x,y-.43,z+h+.43+r),(.5,.127,.7),7,False)
        crystal((x,y-.528,z+h+.29+r),.49,14,0,False)
def terrace(city=False,temple=False):
 r=2.18 if temple else 1.66
 arch((0,2.44,0),3.24 if temple else 2.43,r,alt and not temple)
 if temple:
    arch((0,-2.47,0),3.24,r,False)
    for j in [-1,1]:
        box((j*r,0,3.82),(.72,5.3,.56),6)
        for k in [-1,1]:pillar(j*3.96,k*2.34,R(2.3,4.82))
    for i in range(6):box((0,-5.85+i*.49,.09*i),(4.73,.485,.2+.16*i),4 if i%2 else 5)
    if alt:
        for i in range(3):box((0,0,5.88+i*.37),(5.95-i*.94,5.87-i*.8,.39),[6,5,7][i])
        garden((0,0,6.77),7,1.65)
    else:
        for j in [-1,1]:garden((j*3.17,.5,0),7,2.1)
 elif city:
    for s in [-1,1]:
        for j in [-1,1]:
            x,y=4.06*s,3.28*j
            for k in range(2 if j==-1 else 3 if alt else 1):
                h=k*2.3
                box((x,y,h+1.05),(3,2.93,2.26),5 if s==1 else 4)
                for i in [-1,0,1]:
                    box((x+i*.74,y-j*1.49,h+1.34),(.46,.17,.8),11,False)
                    box((x+i*.74,y-j*1.59,h+1.33),(.27,.05,.54),15 if (i+k)%3==1 else 6,False)
                    box((x-s*1.51,y+i*.76,h+1.2),(.12,.42,.79),11,False)
                box((x,y,h+2.215),(3.24,3.15,.22),6)
            # Corner pilasters, flooded doors, sunshades and balconies on the seaward face.
            for dx in [-1,1]:
                for dy in [-1,1]:
                    post((x+1.43*dx,y+1.4*dy,-.11),.149,h+2.42,6,False,6)
                for k in range(int(h/2.3+.5)+1):
                    z=k*2.3
                    for i in [-1,1]:
                        box((x+dx*1.528,y+i*.68,z+1.33),(.098,.44,.81),11,False)
                        box((x+dx*1.586,y+i*.68,z+1.47),(.041,.28,.37),15 if (i+k)%3==0 else 6,False)
                        box((x+dx*1.61,y+i*.68,z+.9),(.26,.71,.17),5,False)
                        if dx==1:
                            box((x+i*.85,y+j*1.49,z+1.43),(.47,.19,.84),11,False)
                            box((x+i*.85,y+j*1.59,z+1.43),(.31,.022,.56),15 if k==0 else 6,False)
                    if dx<0:continue
                    box((x,y+j*1.62,z+1.97),(2.74,.48,.196),2,False)
                    box((x,y+j*1.64,z+.705),(2.56,.45,.146),6,False)
            box((x,y+j*1.57,.64),(.72,.15,1.31),3,False)
            for k in [-1,1]:box((x+k*.36,y+j*1.68,.67),(.11,.14,1.37),7,False)
            tube([(x,y,h+2.31),(x,y,h+3.52)],[2.03,.25],2 if alt else 6,8,True)
            post((x,y,h+3.5),.097,.58,7,False)
            crystal((x,y,h+3.98),.59,15,0,False)
        pillar(s*1.61,-3.51,1.65,.27)
        crystal((s*1.61,-3.51,2),.74,15,0,False)
    for j in range(-5,6):
        if abs(j)>0:box((0,j*.99,.01),(2.04,.94,.15),6,False)
 else:
    for s in [-1,1]:
        pillar(s*2.86,-1.59,1.12 if s<0 else 3.6)
        for j in range(4):
            for k in range(4-j):box((s*3.83,k*.75-.13,j*.53+.21),(.83,.729,.5),6 if j==1 else 4)
    beam((-1.75,-2.96,.38),(.41,-3.66,.36),.76,.82,6,True,.21)
    for j in range(4):box((0,-1-j*.42,.16-.05*j),(2,.42,.27),5)
def bones(dragon=False):
 # Cervical spine, ribs, broad scapulae, paired mandibles and caudal disks.
 c=12 if not dragon else 5
 for j in range(23):
    u=j/22;y=-3.11+9.28*u
    z=.024+sin((1-u)*pi*.85)*2.87
    p=V((sin(u*4.8)*.52,y,z))
    s=.39*(1-.68*u)
    if j:tube([prev,p],s*.66,c,7)
    prev=p
    tube([p-Y*.203,p-Y*.142,p+Y*.142,p+Y*.193],[s,s*.78,s*.78,s],c,7,True)
    beam(p,p+V((0,.23,s*(3.6 if dragon else 1.77))),s*.58,s*.65,c,False,.063)
    if j%2==0 and j<=14:
        for sign in [-1,1]:
            if alt and j%6==0 and sign==-1:continue
            d=(1+.74*sin(j*.23))*(1.3 if dragon else 1)
            arc=[p+V((sign*d*(.12+sin(t*2.23)),t*.56,.63*sin(t*4.3)-t*t*z)) for t in [k/8 for k in range(9)]]
            tube(arc,[.163-.009*k for k in range(9)],c,7,True)
            if dragon and j in [2,8]:crystal(arc[2],1.42,15,sign*.39)
 tube([(0,-2.81,1.76),(0,-3.49,1.52),(0,-4.22,1.16),(0,-6.09,.31)],[.51,.92,.62,.13],c,10,True,.086)
 for sign in [-1,1]:
    p=V((sign*.27,-3.23,1.04))
    tube([p,p+V((sign*.69,-.86,.08)),p+V((sign*.65,-1.74,-.19)),p+V((sign*.035,-3.38,-.57))],[(.48,.67),(.58,.75),(.32,.42),(.14,.23)],c,9,True,.091)
    tube([(sign*1.44,-3.6,.78),(sign*1.53,-4.68,.32),(sign*.91,-6.11,.105),(0,-6.75,.16)],[.29,.2,.133,.115],c,7,True)
    hoop((sign*1.36,-4.22,1.28),Y*.47,Z*.43,.127,c)
    for k in range(7):
        p=V((sign*(1.27-.088*k),-4.72-.214*k,.31))
        tube([p,p+V((-.15*sign,0,.23))],[.052,.025],12,5)
    tube([(sign*1.26,-4.22,1.28),(sign*1.39,-4.22,1.28)],.364,11,12)
    if dragon:
        tube([(sign*1.17,-4.22,1.28),(sign*1.405,-4.22,1.28)],.185,15,9)
        for k in range(3):
            p=V((sign*(.52+.35*k),-3.86,1.53))
            tube([p,p+V((sign*.67,.38,1)),p+V((sign*1.4,2.42-k*.35,2.33-k*.38))],[.36,.237,.014],12,7,True)
        tube([(sign*1.13,-.93,.03),(sign*3.25,.22,2.1),(sign*4.69,1.43,2.96),(sign*5.71,2.37,.11)],[.23,.28,.148,.05],12,7,True)
        for k in range(4):tube([(sign*4.59,1.4,2.96),(sign*(3+k*.9),3.63,.15)],[.129,.012],12,6)
        for k in range(10):
            p=V((sign*(1.56-.083*k),-4.54-.18*k,.22))
            tube([p,p+Z*(.36 if k%2 else .61)],[.097,.009],12,6)
    else:
        tube([(sign*.86,-1.91,.34),(sign*2.22,-1.06,.23),(sign*2.73,-.7,.09)],[.17,(.72,.23),.32],c,8,True)
        for k in range(4):beam((sign*2.6,-.7+k*.15,.14),(sign*3.32,.8+k*.31,.062),.114,.154,12,False)
def grotto(vent=False):
 if alt:
    for s in [-1,1]:
        for i in range(3):
            x=s*(1.97+i*.38)
            tube([(x,-4.1,.02),(x*1.14,-4.3,2+i*.46),(x*.49,-4.16,4.44+i*.43)],
                 [.44,.36,.036],15 if vent else 13,6,True)
        garden((s*1.96,3.9,0),4,1.6)
 for s in [-1,1]:
    for j in range(-3,4):
        x=s*(3.47+R(-.46,.46));y=j*1.39
        h=R(3.7,5.3)
        if vent:
            h*=1.33 if j%3==1 else .72
            tube([(x,y,-.21),(x,y,h*.32),(x,y,h*.86),(x,y,h)],[1.27,.85,.56,.71],8,8,True,.13)
            hoop((x,y,h),X*.66,Y*.66,.09,15)
            for k in range(3):crystal((x*.71,y+k*.24,.05),R(.56,2.53),15,s*.12)
        else:
            rock((x,y,0),1.46,h,4)
            for k in range(3):
                rock((x+s*R(.65,1.34),y+R(-.46,.46),0),R(.53,1.11),R(.72,3.55),6 if k==1 else 4)
                crystal((x+s*1.15,y+R(-.43,.43),.45),R(.73,2.81),13,s*.42)
            garden((x*.66,y,.04),6,R(1,2.8))
    if vent:
        tube([(s*3.5,2,.41),(s*2.22,3,3.34),(s*.37,3,5.44)],[.94,.61,.24],8,7,True,.21)
 if not vent:
    for i in range(5):
        y=-3+i*1.47
        tube([(-3.41,y,3.58),(-1.75,y,4.21),(0,y,4.95),(1.75,y,4.27),(3.57,y,3.65)],
             [1.36,1.19,1.09,1.31,1.42],4,7,True,.17)
        for j in range(4):
            rock((R(-2.6,2.6),y,4.71),R(.64,1.31),R(.44,1.53),4,False)
        if i in (0,3):garden((.84,y,5.24),6,1.44)
        for j in [-1,1]:
            p=V((j*R(.44,1.65),y,4.42))
            tube([p,p-Z*R(.85,1.65)],[.285,.01],14 if i%2 else 13,5)
    garden((1.12 if alt else -1.12,2,.1),9,2.6)
def lab():
 if alt:
    for sign in [-1,1]:
        a=V((sign*2.77,1.3,.11))
        tube([a,a+Z*.26,a+Z*2.25,a+Z*2.52],[.28,.51,.51,.28],9,12,True)
        for h in [.35,1.73,2.13]:post(a+Z*h,.54,.147,8,False)
    tube([(1.72,1.28,5.1),(2.12,1.28,5.42),(2.41,1.28,5.64)],[.11,.49,1.03],10,12)
 for s in [-1,1]:
    x=2.08*s
    for j in [-1,1]:
        post((x,j*2,-.15),.36,1.26,8)
        post((x,j*2,.22),.415,.174,9,False)
        box((x,j*2,1.83),(.62,.77,2.73),10)
    box((x,0,.72),(.49,4.31,1.16),10)
    box((x,0,2.99),(.59,4.28,.57),9)
    for i in [-1,0,1]:
        y=i*1.11
        box((x,y,1.97),(.26,1.14,1.38),8)
        tube([(x,y,1.99),(x+s*.24,y,1.99)],.45,11,14)
        hoop((x+s*.23,y,1.99),Y*.439,Z*.439,.068,7)
        hoop((x+s*.24,y,1.99),Y*.365,Z*.365,.018,14)
    for j in [-1,1]:
        box((s*1.47,j*2.14,1.53),(.62,.53,3.21),8)
        for h in [.3,2.51]:box((s*1.47,j*2.14,h),(.725,.595,.21),9,False)
    for h in [.55,.79]:
        tube([(x,-2.06,h),(x+s*.53,-2.05,h),(x+s*.7,-1.57,h),(x+s*.7,1.61,h),(x+s*.48,1.99,h),(x,2.1,h)],.084,7)
    cargo((s*2.87,-2.41,0))
    tube([(x,2,2.49),(x+s*.95,2.32,.08),(x+s*1.2,3.16,.086),(x+s*.61,3.76,.04)],.073,11)
 box((0,0,3.35),(4.61,4.83,.42),10)
 for j in [-1,1]:
    box((0,j*2.1,2.92),(3,.62,.52),8)
    box((0,j*2.421,2.96),(1.13,.055,.061),14,False)
 post((0,0,3.51),1.44,.33,8)
 tube([(0,0,3.83),(0,0,4.43),(0,0,4.77)],[1.34,.93,.48],11,16,True)
 hoop((0,0,3.86),X*1.31,Y*1.31,.05,14)
 for j in range(2 if alt else 1):
    x=1.72*(-1)**j; post((x,1.28,3.38),.086,2.41,7)
    for i in range(3):beam((x-.46,1.28,5.11+i*.27),(x+.46,1.28,5.11+i*.27),.055,.055,8,False)
def beacon():
 if alt:
    for j in range(13):
        a=j*.43
        p=V((2.1+1.81*cos(a),1.36+1.81*sin(a),.26*j))
        beam(p-V((cos(a),sin(a),0))*.68,p+V((cos(a),sin(a),0))*.48,.56,.16,3)
        post(p,.046,.81,7,False)
    beam((-3,2.4,2.5),(2.08,1.35,3.05),.31,.29,1)
 for i in range(5):
    p=V((2.1,1.36,i*1.17-.18))
    tube([p,p+Z*1.19],[1.57-.146*i,1.414-.146*i],9 if (i+alt)%2 else 5,10,True,.04)
    post(p,1.65-.15*i,.12,8,False)
 p=V((2.1,1.36,5.67))
 post(p,1.55,.24,8)
 for i in range(10):
    q=p+V((cos(tau*i/10),sin(tau*i/10),0))*1.25
    post(q,.057,1.63,7,False)
 post(p,.64,1.46,15)
 tube([p+Z*1.51,p+Z*2.49],[1.67,.12],2,10,True)
 for j in [-1,1]:
    beam((-3.22,j*2.35,0),(-2.81,j*2.39,3.05),.4,.46,3,True,.24)
    cargo((-2.15,j*1.52,0))
def scatter(radius):
 for i in range(13):
    a=i*2.4;d=R(.65,.91)*radius;x=cos(a)*d;y=sin(a)*d
    if abs(x)<1.48:continue
    rock((x,y,0),R(.18,.52),R(.12,.62),4,False)
    if i%2:
        for k in range(4):
            p=V((x+.15*k,y,.03))
            tube([p,p+V((.1,0,R(.23,.58))),p+V((.24,.04,R(.63,1)))],[.07,.08,.009],2,5)
def export(name,model,radius):
 global body,detail
 body=Part();detail=Part()
 model()
 if radius:scatter(radius)
 a=body.make(name+'Solid');b=detail.make(name+'Trim')
 bpy.ops.object.select_all(action='DESELECT')
 for ob in [a,b]:ob.select_set(True)
 bpy.context.view_layer.objects.active=a
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,
    apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='OFF')
 print('KIT',name,len(a.data.polygons),len(b.data.polygons),round(max(math.hypot(v.co.x,v.co.y) for o in [a,b] for v in o.data.vertices),2))
 for o in [a,b]:o.location=(index%5*20,index//5*20,0)
index=0
if __name__=='__main__':
 export('Coffer',cache,0)
 for idx,(kind,f,r) in enumerate([
  ('Skiff',hull,4.9),('Galleon',lambda:hull(True),8.5),('Portico',terrace,6.3),
  ('Geode',grotto,7),('Whale',bones,7.55),('Habitat',lab,6),
  ('Quarter',lambda:terrace(True),9.1),('Ironclad',lambda:hull(True,True),8.5),
  ('Wyrm',lambda:bones(True),8.5),('Sanctum',lambda:terrace(False,True),8),
  ('Furnace',lambda:grotto(True),7.2),('Light',beacon,5.8)]):
  for alt in [0,1]:
     index+=1;random.seed(5901+index*91)
     export(kind+str(alt+1),f,r)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'Soundings.blend'),compress=True)
