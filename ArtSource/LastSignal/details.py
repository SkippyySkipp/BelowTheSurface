# Hinged field journal with sewn signatures, brass corners, pencil and compass.
group('Kit')
for i in range(5):box('Paper',(-.62,.319,.009+i*.005),(.607,.612,.004),0,(0,0,.16+i*.003))
for j in range(8):
 y=-.097+.068*j
 rod('Gold',(-.936-.16*y,.109+y,.014),(-.886-.16*y,.116+y,.049),.011)
for a in (-1,1):
 for d in (-1,1):
  x=.25+a*.153*cos(.15)-d*.153*sin(.15);y=-.36+a*.153*sin(.15)+d*.153*cos(.15)
  box('Gold',(x,y,.041),(.04,.04,.007),.001,(0,0,.15));objects[-1]['joint']='Photo'
for m,d,h in [('Leather',.219,.028),('Gold',.204,.041),('Ink',.18,.045)]:
 cyl(m,(.616,-.325,h/2),d,h)
for j in range(16):
 a=j*pi/8
 box('Wax',(.616+.079*cos(a),-.325+.079*sin(a),.049),(.016 if j%4 else .029,.003,.004),0,(0,0,a))
for i in [-1,1]:
 box('Red' if i<0 else 'Wax',(.616+i*.021,-.325+i*.028,.053),(.014,.071,.008),.003,(0,0,-.64))
cyl('Gold',(.616,-.325,.062),.02,.013)
rod('Suit',(-.003,-.07,.016),(.046,-.6,.016),.021)
rod('Ink',(.046,-.6,.016),(.048,-.63,.016),.008)
for i in range(2):
 a=.06+i*.022
 box('Gold',(.27-a,.183,.584),(.009,.083,.058))
for x in [-.107,.647]:
 for z in [.067,.421]:box('Gold',(x,.16,z),(.045,.308,.077),.012)
for j in range(7):
 for i in range(4):box('Ink',(.031+j*.069,.141+i*.026,.473),(.041,.008,.005))
# Speaker wire accents, labels and leather wrapped carrying handle
for j in range(12):box('Gold',(.146+j*.023,.19,.57),(.008,.081,.063))

finish()
group('Tuner')
box('Lamp',(.437,-.032,.324),(.004,.004,.124),.001)
finish()
# Submerged ship. Torn sheer strakes run aft of the recorder.
group('Salvage')
for a in [-1,1]:
 for j in range(12):
  z=j*.304-.81
  l=random.uniform(2.05,4.55)
  box('Sea' if j%4 else 'Ink',(a*(5.94+l/2),.51,z),(l,.72,.29),.048,(0,a*random.uniform(-.07,.07),0))
 for j in range(3):
  rod('Ink',(a*(6+j),.33,-1.8),(a*(6.88+j),.23,3.1-j*.52),.193)
for j in range(4):
 box('Teak',(0,1.19,2.88-j*.12),(15-j*.33,3.24,.12),.014)
box('Ink',(-2,1.42,4.11),(5,2.17,2.5),.22)
for i in range(5):
 box('Gold',(-3.84+i*.91,.31,4.33),(.851,.15,1.184),.044)
 box('Glass',(-3.84+i*.91,.217,4.33),(.741,.061,1.047),.028)
box('Sea',(-2,1.4,5.388),(5.71,2.96,.243),.08)
rod('Teak',(1.4,1.33,3),(4,1,7.5),.211)
rod('Gold',(2.28,1.15,6.69),(4.72,1.15,5.29),.119)
for j in range(9):
 d=.288*j
 rod('Leather',(4-1.75*d,1,7.5-d*.2-d*d*.232),(4-1.75*(d+.288),1,7.5-(d+.288)*.2-(d+.288)**2*.232),.029)
for j in range(78):
 x=random.uniform(-12,12);y=random.uniform(-5,3);r=random.uniform(.18,1.69)
 stone('Slate' if j%2 else 'Stone',x,y,-1.88,r,r*.88,r*.8)
for i in range(34):
 x=random.uniform(-9,9);y=random.uniform(-2,0)
 if abs(x-1)<1.85:continue
 for j in range(3):
  a=random.uniform(0,6);z=random.uniform(.41,2.82)
  grid('Kelp' if j%2 else 'Spruce',1,13,lambda u,v:(x+.19*cos(v*6+a)+(u-.5)*.23*sin(v*pi),y+v*.19,v*z-1.77))
finish()
group('Instrument')
for x in [.38,.65]:
 for j in range(12):
  u=j*tau/12
  cyl('Gold',(x+.084*cos(u),-.19,.154+.084*sin(u)),.011,.016,(X,0,0))
for i in range(5):box('Ink',(.339+i*.081,0,.273),(.043,.22,.007))
for i in range(7):box('Lamp' if i<2 else 'Glass',(.401+i*.037,-.166,.034),(.021,.008,.012))
for i in range(3):cyl('Gold',(0,0,.231+.101*i),.283,.016)
cyl('Ink',(0,0,.699),.08,.132)
rod('Gold',(0,0,.721),(.04,0,.921),.021)
orb('Lamp',(.04,0,.932),(.046,.046,.046))
finish()
group('Vault')
# A segmented circular hall around the gate, relief inlays radiating from the walking path.
for i in range(22):
 u=tau*i/22;x=8.34*cos(u);y=8.34*sin(u)-2
 if abs(x)<4.51:continue
 for m,w,h,z in [('Slate',2.2,12,5),('Gold',2.4,.28,1.88),('Gold',2.35,.24,8.4)]:
  box(m,(x,y,z),(1.04,w,h),.112,(0,0,u))
 box('Ice',(.934*x,.934*(y+2)-2,5.18),(.091,.105,5.667),.031,(0,0,u))
for a in [-1,1]:
 for i in range(16):
  box('Gold',(a*2.39,-i*.51,-.017),(.109,.48,.062))
  box('Ice',(a*2.14,-i*.51,-.024),(.033,.452,.041))
 for j in range(5):
  h=1.38+j*.86
  box('Ink',(a*(2.86+.33*j),-3+j*.42,h/2),(.33,.51,h),.055)
  box('Gold',(a*(2.86+.33*j),-3+j*.42,h),(.387,.6,.162),.038)
  orb('Ice',(a*(2.86+.33*j),-3+j*.42,h+.182),(.168,.168,.316))
finish()
group('Iris')
for a in range(12):
 u=a*tau/12
 for j in range(3):
  r=2.87+.135*j
  box('Gold' if j!=1 else 'Ice',(r*cos(u),-.17,r*sin(u)),(.084, .14,1.11-j*.23),.022,(0,-u,0))
finish()
group('Atlas')
for j in range(7):
 a=j*tau/7;v=(0,0,0)
 for i in range(3):
  h=a+.222*sin(i*2+j)
  q=(cos(h)*(.74+.55*i),.12*i,sin(h)*(.74+.55*i))
  rod('Ice',v,q,.019)
  orb('Lamp' if j==1 else 'Ice',q,(.101,.101,.101))
  v=q
finish()


group('Reef')
for i in range(54):
 x=random.uniform(-14,14);y=random.uniform(3,19);r=random.uniform(.86,2.42)
 stone('Slate',x,y,-.71,r,r,r*1.42)
 for j in range(3):
  u=random.uniform(0,tau);h=random.uniform(.66,2.27)
  def blade(a,b):
   w=(a-.5)*sin(pi*b)*.44
   return (x+w*cos(u)+.28*sin(b*5+u),y+w*sin(u)+.36*cos(u+b),.87*r-.84+h*b)
  grid('Kelp' if j else 'Spruce',2,14,blade)
 for j in range(6):
  u=random.uniform(0,tau);bx=x+.47*cos(u);by=y+.47*sin(u);z=.93*r-.75
  stone('Coral' if i%2 else 'Sea',bx,by,z,.37,.35,.142)
finish()

# Removable helm for powered shots. Wheel centre is the rotation origin.
group('Binnacle')
cyl('Teak',(0,.135,-.37),.148,.78)
for z,h,d in [(-.742,.094,.308),(-.633,.028,.201),(-.224,.029,.181),(-.18,.022,.173),(.022,.057,.227)]:
 cyl('Gold',(0,.135,z),d,h)
box('Sea',(0,.155,-.03),(.37,.23,.281),.039)
cyl('Ink',(0,.156,.097),.233,.048)
cyl('Gold',(0,.156,.132),.195,.026)
orb('Glass',(0,.156,.144),(.174,.174,.117))
for j in range(8):
 u=j*pi/4
 cyl('Wax',(.099*cos(u),.156+.099*sin(u),.147),.009,.01)
finish()
group('Wheel')
for r,m,w in [(.209,'Teak',.034),(.219,'Gold',.009),(.196,'Gold',.008)]:ring(m,(0,0,0),r,w,48)
for j in range(8):
 u=j*pi/4
 def q(r):return (r*cos(u),0,r*sin(u))
 for m,r,d,w in [('Gold',.04,.084,.028),('Oak',.074,.214,.021),('Gold',.186,.24,.031),('Leather',.238,.281,.034)]:
  rod(m,q(r),q(d),w)
 orb('Gold',q(.281),(.037,.037,.037))
for m,y,d,w in [('Gold',0,.157,.102),('Ink',-.051,.126,.014),('Gold',-.061,.064,.021),('Sea',-.076,.036,.016)]:
 cyl(m,(0,y,0),d,w,(X,0,0))
finish()
# Neoprene glove supporting the album print at the near edge.
group('Grip')
orb('Ink',(-.026,-.015,-.014),(.111,.118,.048))
for j in range(4):
 x=-.059+j*.022
 orb('Ink',(x,.045,-.014),(.023,.116-.007*abs(j-1),.026))
orb('Ink',(.026,-.007,.011),(.036,.064,.042),(.21,0,.31))
orb('Ink',(.008,.029,.019),(.032,.071,.03),(-.18,0,.56))
orb('Leather',(.007,.038,.032),(.017,.042,.005),(-.12,0,.56))
for m,y,d,h in [('Ink',-.204,.093,.32),('Sea',-.101,.106,.086),('Gold',-.062,.107,.009),('Gold',-.129,.107,.009)]:
 cyl(m,(-.028,y,-.021),d,h,(X,0,0))
finish()

# The inheritance. Lid origin lies along the aft barrel hinge.
group('Case')
box('Teak',(0,0,.009),(.526,.526,.017),.006)
for side in (-1,1):
 box('Oak',(side*.251,0,.067),(.022,.51,.126),.004)
 box('Oak',(0,side*.251,.067),(.501,.021,.126),.004)
 for j in (-1,1):
  box('Gold',(side*.246,j*.246,.064),(.034,.036,.144),.005)
  for z in (.032,.103):orb('Ink',(side*.246,j*.264,z),(.009,.006,.009))
 for x in (-.17,.17):box('Leather',(x,side*.264,.065),(.041,.009,.121),.002)
for x in (-.16,.16):
 cyl('Gold',(x,.253,.131),.024,.089,(0,X,0))
box('Gold',(0,-.266,.098),(.083,.012,.061),.006)
cyl('Ink',(0,-.274,.104),.019,.009,(X,0,0))
finish()
group('Lid')
for j in range(6):box('Teak' if j%3 else 'Oak',(0,-.044-j*.086,.021),(.526,.085,.043),.004)
for a in (-1,1):
 box('Gold',(a*.25,-.253,.02),(.023,.526,.049),.003)
 box('Leather',(a*.17,-.252,.02),(.043,.535,.054),.004)
 for j in range(5):cyl('Gold',(a*.17,-.04-j*.11,.048),.012,.009)
cyl('Gold',(0,-.258,.042),.174,.014)
cyl('Ink',(0,-.258,.051),.157,.008)
for i in range(8):
 u=i*pi/4
 rod('Gold',(0,-.258,.057),(.063*cos(u),-.258+.063*sin(u),.057),.009 if i%2 else .016)
box('Gold',(0,-.259,.058),(.026,.027,.012),.002,(0,0,pi/4))
box('Leather',(0,-.27,-.002),(.256,.19,.013),.003)
for i in (-1,1):box('Gold',(0,-.27+.066*i,-.01),(.212,.004,.006))
finish()
# Three-laid practice line. Continuous strands run into the loop and free ends.
group('Practice')
def line(t):
 if t<0:return Vector((-.113+.043*sin(5*t),-.03*t,.53*t+.039))
 if t>1:return Vector((.113+.035*sin(5*(t-1)),-.027*(t-1),.039-.54*(t-1)))
 return Vector((-.113+.226*t-.11*sin(t*tau),.025*sin(t*2*tau),.039+.146*sin(t*pi)))
for j in range(3):
 def fibre(i):
  t=i/106
  along=(line(t+.001)-line(t-.001)).normalized()
  a=along.cross(Vector((0,1,0))).normalized()
  bdir=along.cross(a)
  u=t*55+j*tau/3
  return line(t)+.009*(a*cos(u)+bdir*sin(u))
 # A continuous swept tube with shared rings, avoiding hundreds of capped rods.
 verts=[];faces=[];n=9
 for i in range(-76,193):
  p=fibre(i)
  along=(fibre(i+1)-fibre(i-1)).normalized()
  a=along.cross(Vector((0,1,0))).normalized()
  bdir=along.cross(a)
  for k in range(n):
   u=tau*k/n
   verts.append(p+.0085*(a*cos(u)+bdir*sin(u)))
   x=(i+76)*n+k;y=(i+76)*n+(k+1)%n
   if i>-76:faces.append((x-n,y-n,y,x))
 faces.extend([tuple(range(n-1,-1,-1)),tuple(range(len(verts)-n,len(verts)))])
 surface('Wax' if j else 'Oak',verts,faces)
finish()
