# Tidefin's port side lies against the starboard edge of the jetty.
# Shore is a continuous sand shelf. The first 3 courses of planks bed into it.
colors.update(Sand='d5ae77',Grass='82934d',Pine='194b41',Spruce='427459',Slate='374953',Lime='e7cb9a',Brick='ac4626',Kelp='136967',Coral='e7644e')
def surface(name,verts,faces,smooth=True):
 me=b.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
 for poly in me.polygons:poly.use_smooth=smooth
 o=b.data.objects.new(name,me);b.context.collection.objects.link(o);o.parent=parent
 mat=b.data.materials.get(name) or b.data.materials.new(name)
 mat.diffuse_color=tuple((c/255)**2.2 for c in bytes.fromhex(colors.get(name,'ffffff')))+(1,)
 me.materials.append(mat);objects.append(o)
def grid(name,m,n,fn):
 verts=[fn(i/m,j/n) for j in range(n+1) for i in range(m+1)]
 surface(name,verts,[(a,a+1,a+m+2,a+m+1) for j in range(n) for i in range(m) for a in [j*(m+1)+i]])
def stone(m,x,y,z,w,d,h):
 n=12;vs=[];fs=[]
 for j,(r,a) in enumerate([(.78,-.8),(1,-.19),(.86,.52),(.61,.74),(.05,.91)]):
  for i in range(n):
   u=i*tau/n+.04*j
   q=r*(1+.104*cos(3*u+x)+.09*sin(u*5-y))
   vs.append((x+w*q*cos(u)+.08*w*a,y+d*q*sin(u),z+h*(a+.108*cos(4*u+x)*r)))
   l=j*n+i;k=j*n+(i+1)%n
   if j:fs.append((l-n,k-n,k,l))
 fs.append(tuple(range(4*n,5*n)))
 surface(m,vs,fs)
def pine(x,y,z,h):
 rod('Teak',(x,y,z-.27),(x,y,z+h*.88),h*.048)
 for j in range(5):
  r=h*(.232-j*.032);b=z+h*(.19+j*.132);n=19
  vs=[(x,y,b+h*.29)]
  for k in range(n):
   u=k*tau/n+j
   q=r*(1+.12*cos(8*u))
   vs.append((x+q*cos(u),y+q*sin(u),b+.16*q*sin(u*6)))
  surface('Pine' if j<3 else 'Spruce',vs,[(0,i+1,(i+1)%n+1) for i in range(n)]+[tuple(range(n,0,-1))])
def sand(x,y):
 shore=-4.55-.72*sin(x*.6)-1.07*sin(x*.25)+.18*sin(x*1.91)
 # Zero is the planking centre. Tide level is -.63. A low saddle
 # leads from the pier to the landing and clears the moored stern.
 cove=1.54*exp(-((x-3.44)/3.05)**2)*exp(-((y+3)/4.5)**2)
 dunes=.28*sin(x+y)*sin(x*.75)+.36*sin(.91*x)*sin(y)
 bank=-.31+.33*(shore-y)+dunes-cove
 path=.077+.328*(-5-y)
 weight=exp(-(abs(x)/2.67)**4)*max(0,min(1,(-4.44-y)*2))
 return bank+(path-bank)*weight
def bluff(x,y):
 return sand(x,y)+.32+.084*sin(x+y*.3)+.13*sin(x*.4)
group('Harbor')
grid('Sand',112,74,lambda u,v:(u*60-30,v*30-23,sand(u*60-30,v*30-23)))
grid('Grass',100,47,lambda u,v:(60*u-30,(y:=-23+v*(15.5+.7*sin(u*36)-3.3*exp(-((u-.5)*18)**2))),bluff(u*60-30,y)-.54*v**24))
for i in range(118):
 x=random.uniform(-28,28)
 if abs(x)<3.99:continue
 y=random.uniform(-10.7,-7.8) if abs(x)<6 else random.uniform(-9,-4.1)
 r=random.uniform(.27,1.42)
 stone(random.choice(['Stone','Slate','Slate']),x,y,sand(x,y)-.24,r,r*.84,r*.91)
for i in range(69):
 x=random.uniform(-27,27);y=random.uniform(-22,-11)
 if -6<x<6 and y>-16:continue
 pine(x,y,bluff(x,y)-.41,random.uniform(3.2,8.1))
for i in range(11):
 y=-5.16-i*.4;z=.1+.328*(-5-y)
 box('Teak' if i%4 else 'Oak',(0,y,z+.03),(2.21,.407,.17),.02,(-.31,0,0))
# Weatherboard net loft, undercut soffits, sash windows, stovepipe and signal lantern.
x,y,z=0,-13.94,2.87
box('Slate',(x,y,z-1.87),(6.05,4.38,3.74))
box('Brick',(x,y,z+1.47),(5.9,4.14,3.07))
for j in range(18):box('Brick' if j%4 else 'Red',(x,y+2.08,z+j*.17),(5.94,.094,.166),.018,(.12,0,0))
for a in [-1,1]:
 box('Lime',(x+a*2.93,y+2.11,z+1.52),(.142,.17,3.11))
 for j in range(9):
  box('Slate' if j%2 else 'Ink',(x+a*(.2+.39*j),y,z+4.54-j*.199),(.49,5.1,.171),.03,(0,a*.47,0))
 box('Lime',(x+a*1.74,y+2.55,z+3.77),(3.97,.146,.218),.016,(0,a*.47,0))
 box('Teak',(x+a*1.84,y+2.17,z+1.64),(1.39,.119,1.59))
 box('Lamp',(x+a*1.84,y+2.24,z+1.64),(1.21,.052,1.44))
 for j in [-1,0,1]:
  box('Lime',(x+a*1.84+.63*j,y+2.31,z+1.64),(.073,.13,1.56))
  box('Lime',(x+a*1.84,y+2.31,z+1.64+.732*j),(1.372,.13,.074))
surface('Brick',[(x-3.1,y+2.088,z+2.95),(x,y+2.088,z+4.58),(x+3.1,y+2.088,z+2.95)],[(0,1,2)])
box('Sea',(x,y+2.2,z+1.17),(1.21,.17,2.34))
box('Gold',(x+.45,y+2.3,z+1.17),(.082,.12,.29))
for j in range(8):box('Oak',(x,y+2.4+.315*j,z-.15-j*.158),(1.987,.344,.217))
for a in [-1,1]:
 for i in range(6):
  y=-5.15-i*1.31;z=.14+.328*(-5-y)+max(0,-9.42-y)*.167
  cyl('Teak',(a*1.04,y,z-.28),.159,1.87)
  cyl('Gold',(a*1.04,y,z+.59),.179,.082)
  if i:rod('Wax',(a*1.04,y,z+.51),(a*1.04,y+1.31,prev+.51),.054)
  prev=z
 # Mossy ridges framing the cove
 for j in range(17):
  bx=a*(5+j*1.31);by=-9.46+2.24*cos(j*.76)
  z=sand(bx,by);r=1.42+.94*random.random()
  stone('Slate',bx,by,z-.69,r,r*.84,r)
  stone('Grass',bx,by,z+r*.7-.75,r*.85,r*.69,.37)
  pine(bx,by,z+r*.7-.65,random.uniform(3.11,7.47))
 # Dune tufts
 for j in range(92):
  bx=a*random.uniform(1.67,19);by=random.uniform(-9.4,-5.1)
  z=sand(bx,by)
  if z<-.24:continue
  vs=[];faces=[]
  for k in range(9):
   u=tau*k/9;r=random.uniform(.07,.38);h=random.uniform(.21,.72)
   vs.extend([(bx+.11*cos(u),by+.11*sin(u),z-.087),(bx+r*cos(u),by+r*sin(u),z+h),(bx+.135*cos(u+.94),by+.135*sin(u+.94),z-.087)])
   faces.extend([(k*3,k*3+1,k*3+2),(k*3+2,k*3+1,k*3)])
  surface('Spruce' if j%3 else 'Grass',vs,faces,False)

cyl('Ink',(x+1.6,y,z+4.4),.405,2.1)
cyl('Gold',(x+1.6,y,z+5.36),.49,.087)
def quay_lantern(at):
 import sys
 from pathlib import Path
 sys.path.insert(0,str(Path('ArtSource/Haven').resolve()))
 from saltglass_lamp import saltglass
 east,north,up=(Vector(v) for v in ((1,0,0),(0,1,0),(0,0,1)))
 def turn(p,rows,metal):
  vs=[p+up*z+r*(east*cos(i*tau/8)+north*sin(i*tau/8)) for z,r in rows for i in range(8)]
  fs=[(j+i,j+(i+1)%8,j+(i+1)%8+8,j+i+8) for j in range(0,len(vs)-8,8) for i in range(8)]
  fs+=[tuple(reversed(range(8))),tuple(range(len(vs)-8,len(vs)))]
  surface(metal,vs,fs,False)
 def stile(a,d,r,metal,n):
  rod(metal,a,d,r*2)
 def handle(p,u,v,r,metal,n):
  vs=[]
  for j in range(n):
   angle=j*tau/n
   mid=p+u*cos(angle)+v*sin(angle)
   radial=(mid-p).normalized()
   for k in range(6):
    vs.append(mid+r*(radial*cos(k*tau/6)+north*sin(k*tau/6)))
  fs=[(j*6+k,j*6+(k+1)%6,(j+1)%n*6+(k+1)%6,(j+1)%n*6+k) for j in range(n) for k in range(6)]
  surface(metal,vs,fs)
 saltglass(Vector(at),.576,east,north,up,turn,stile,handle,'Ink','Gold','Lamp')

for i in range(7):box('Teak',(0,i*1.47-4.74,-.16),(2.6,.16,.188))
for a in [-1,1]:
 box('Teak',(a*.814,-.38,-.25),(.18,9.55,.31))
 for j in range(4):
  rod('Teak',(a,-4+j*2,-.84),(a,-2+j*2,-.22),.111)
 for j in range(5):
  cyl('Gold',(a,2*j-4,.655),.24,.052)
  if j in (0,4):
   quay_lantern((a,2*j-4,.855))
# Quay supplies, staves and iron hoops
for x,y in [(-.57,-2.64),(-.58,-3.31),(-.61,2.55)]:
 cyl('Oak',(x,y,.458),.534,.712)
 for j in range(12):
  u=j*tau/12
  box('Teak' if j%3 else 'Oak',(x+.26*cos(u),y+.26*sin(u),.46),(.038,.136,.7),.006,(0,0,u))
 for i in (.17,.49,.751):cyl('Ink',(x,y,i),.578,.056)
 cyl('Gold',(x+.119,y,.82),.07,.026)
finish()

