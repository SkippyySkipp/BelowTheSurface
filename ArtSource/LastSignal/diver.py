# Same shoulder and knee landmarks as the father, in a sealed suit.
group('Diver')
loft('Ink',[(.816,.15,.136,0),(.913,.233,.159,0),(1.14,.216,.148,0),(1.33,.262,.177,0),(1.44,.312,.159,0),(1.489,.282,.152,.01),(1.55,.158,.123,0)],sculpt=fold,n=80,res=6)
for a in [-1,1]:
 first=len(objects)
 x=a*.128
 loft('Ink',[(.147,.073,.094,.01),(.271,.088,.105,.023),(.368,.096,.11,.029),(.515,.083,.094,0),(.62,.101,.112,.005),(.791,.12,.136,0),(.909,.117,.149,0),(.966,.094,.121,0)],(x,0,0))
 box('Ink',(x,-.04,.116),(.189,.323,.219),.075)
 orb('Sea',(x,-.173,.07),(.277,.73,.067))
 for side in [-1,1]:rod('Gold',(x+side*.063,-.03,.104),(x+side*.082,-.457,.09),.014)
 orb('Sea',(x,-.094,.54),(.174,.077,.198))
 for j in range(3):box('Ink',(x,-.131,.495+j*.038),(.121,.014,.019))
 for o in objects[first:]:o['joint']='FinL' if a<0 else 'FinR'
 first=len(objects)
 loft('Ink',[(.709,.048,.049,-.142),(.844,.064,.077,-.112),(1.02,.092,.101,-.046),(1.152,.089,.104,0),(1.32,.106,.114,0),(1.43,.119,.124,0),(1.493,.071,.094,0),(1.509,.023,.027,0)],(a*.295,0,0))
 orb('Sea',(a*.306,0,1.401),(.235,.26,.219))
 orb('Ink',(a*.295,-.152,.68),(.124,.121,.184))
 for i in range(4):orb('Ink',(a*.295+(i-1.5)*.031,-.164,.61),(.036,.079,.125))
 for z in [.784,.838]:cyl('Gold',(a*.295,-.111,z),.16,.027)
 for o in objects[first:]:o['joint']='GloveL' if a<0 else 'GloveR'
 rod('Leather',(x,-.137,1.034),(x*1.48,-.117,1.47),.069)
 cyl('Sea',(x,.224,1.197),.224,.761)
 for z in [.823,.937,1.421,1.559]:cyl('Gold',(x,.224,z),.236,.049)
 cyl('Ink',(x,.224,1.629),.103,.118)
 cyl('Lamp',(x,.224,1.677),.11,.029)
 for j in range(4):box('Ink',(x,.333,1.09+j*.066),(.122,.022,.036))
for z,m in [(1.504,'Gold'),(1.536,'Ink'),(1.569,'Gold')]:cyl(m,(0,0,z),.476,.035)
orb('Sea',(0,0,1.767),(.545,.561,.564))
for m,y,d in [('Gold',-.179,.413),('Ink',-.203,.364),('Glass',-.224,.332)]:
 cyl(m,(0,y,1.773),d,.114,(X,0,0))
for j in range(12):cyl('Wax',(.193*cos(j*tau/12),-.241,1.773+.193*sin(j*tau/12)),.016,.012,(X,0,0))
for a in [-1,1]:
 cyl('Gold',(a*.254,0,1.761),.168,.086,(0,X,0))
 cyl('Ice',(a*.298,0,1.761),.106,.012,(0,X,0))
# Map the upright build to the swim frame about the centre of the ribs.
rot=Euler((-X,0,pi)).to_matrix()
# Local head toward +Y, belly down.
rot=Euler((X,0,pi)).to_matrix()
for o in objects:
 o.location=rot@(o.location-Vector((0,0,1.17)))
 o.rotation_euler=(rot@o.rotation_euler.to_matrix()).to_euler()
finish()

