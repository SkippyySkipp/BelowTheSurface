"""Blender 5.2. Build one ship from the playable fleet. -Y bow, +X port, Z up."""
import bpy, sys, random, shutil, importlib.util, json
from pathlib import Path
from collections import defaultdict
from math import pi,tau,sin,cos,sqrt,atan2
from mathutils import Vector as V
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
root=here.parents[1]
game=root/'Assets/BelowTheSurface'
out=game/'Resources/Fleet'
tmp=root/'Library/Tidefin'
tmp.mkdir(exist_ok=True,parents=True)
review=root/'Library/Fleet'
review.mkdir(exist_ok=True,parents=True)
for label in ('Color','Normal'):
    path=game/'Models/Boats/Tidefin'/('Tidefin_'+label+'.png')
    if not (tmp/path.name).exists() or (tmp/path.name).stat().st_mtime<path.stat().st_mtime:
        shutil.copy2(path,tmp/path.name)
spec=importlib.util.spec_from_file_location('loft',here.parent/'Tidefin/build.py')
b=importlib.util.module_from_spec(spec)
spec.loader.exec_module(b)
sys.path.insert(0,str(here))
from finish import finish,studio_finish
args=sys.argv[sys.argv.index('--')+1:]
tier=int(args[0])
catalog=out/'Flotilla.json'
ships=json.loads(catalog.read_text(encoding='utf-8-sig'))['ships']
if not 3<=tier<=len(ships)+2: raise ValueError('Tier outside fleet catalog')
fast='--quick' in args
ship=ships[tier-3]
# Preserve original design keys when reordering the shop.
tier=ship.get('saveId',tier)
name=ship['name']
W,B,S=ship['beam'],ship['bow'],ship['stern']
walkaround=ship.get('aftDeck',0)>0
style=ship.get("style")
tech=9<=tier<=11 or style=='foil'
astral=tier in (12,13) or style in ('scarlet','violet')
timber=tier<=8 or style in ('river','junk')
D=.060
b.ship=name
b.body.name='FleetLacquer'
b.lamp.name='FleetGlass'
b.craft.name='01 | '+name
scene=b.scene
X,Y,Z=b.X,b.Y,b.Z
group,sweep,rod,tube,lathe,collar,beam=b.group,b.sweep,b.rod,b.tube,b.lathe,b.collar,b.beam
iron,steel,copper,gold,cream,red,paint,ink,glow,bark,amber,edge,ivory,glass,night,orange=range(16)
plating='blue' if timber else night
sides=(-1,1)
def rgb(key):
    return tuple((x/255)**2.2 for x in bytes.fromhex(ship[key]))+(1.,)
def materials():
    studio_finish(b)
    for node in b.tree.nodes:
        if node.type=='MIX_RGB':
            c=node.inputs[2].default_value
            if abs(c[0]-.014)<.001:c[:]=rgb('paint')
            if abs(c[0]-1)<.001 and abs(c[1]-.57)<.001:c[:]=rgb('trim')
            if abs(c[0]-.008)<.001:c[:]=(.024,.045,.072,1) if tech else (.014,.011,.033,1)
    tree=b.lamp.node_tree
    uv=tree.nodes.new('ShaderNodeTexCoord')
    sep=tree.nodes.new('ShaderNodeSeparateXYZ')
    tree.links.new(uv.outputs['UV'],sep.inputs[0])
    select=tree.nodes.new('ShaderNodeMath')
    select.operation='GREATER_THAN'
    select.inputs[1].default_value=.736
    tree.links.new(sep.outputs['X'],select.inputs[0])
    mix=tree.nodes.new('ShaderNodeMixRGB')
    tree.links.new(select.outputs[0],mix.inputs[0])
    mix.inputs[1].default_value=rgb('signal') if astral else (1,.32,.042,1)
    mix.inputs[2].default_value=rgb('signal')
    for key in ('Base Color','Emission Color'):tree.links.new(mix.outputs[0],b.glass.inputs[key])
    b.glass.inputs['Emission Strength'].default_value=2.6
def lit(fn,*args,**kwargs):
    old=b.part
    group('Lantern glass')
    fn(*args,**kwargs)
    group(old)
def series(n):
    return [j/n for j in range(n+1)]
def ease(t):
    f=max(0,min(1,t))
    return f*f*(3-2*f)
def quad(a,k,c,n=12):
    return [V(a)*(1-t)**2+2*t*(1-t)*V(k)+V(c)*t*t for t in series(n if detail else 5)]
def curve(points,n=4):
    pts=list(map(V,points))
    path=[]
    for i in range(len(pts)-1):
        a,k,h,c=pts[max(i-1,0)],pts[i],pts[i+1],pts[min(len(pts)-1,i+2)]
        for t in series(n if detail else 2)[:-1]:
            path.append(k+.5*t*((h-a)+t*((2*a-5*k+4*h-c)+t*(3*(k-h)+c-a))))
    return path+[pts[-1]]
def box(p,w,d,h,c,ch=.012):
    beam(V(p)-Y*d/2,V(p)+Y*d/2,w,h,c,ch)
def ring(p,u,v,r,w,c,n=24):
    tube([V(p)+r*(u*cos(tau*t)+v*sin(tau*t)) for t in series(n if near else max(8,n//2))],w,c,7 if near else 4,u.cross(v))
def pin(p,d,r=.02,c=gold):
    if near:b.studs(p,d,r,c)
def rope(a,c,sag,r=.019):
    path=quad(a,(V(a)+V(c))/2-Z*sag*2,c,15)
    tube(path,r,'rope',7 if near else 5)
    if near:
        for p,q in [(path[0],path[1]),(path[-1],path[-2])]:
            u=(q-p).normalized()
            for j in range(3):collar(p+u*(.035+j*.028),u,r*1.45,copper if j==1 else 'rope',.027)
def run(path,w,h,c,up=Z,ch=.012):
    pts=list(map(V,path))
    rings=[]
    for i,p in enumerate(pts):
        u,v=b.coords(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)],up)
        width=w[i] if isinstance(w,list) else w
        height=h[i] if isinstance(h,list) else h
        rings.append([p+a*u+t*v for a,t in b.border(width,height,ch if detail else 0)])
    sweep(rings,c)
def taper(path,width,thick,c,normal):
    run(path,[width*(.075+max(0,sin(pi*i/(len(path)-1)))**.73) for i in range(len(path))],thick,c,normal,.006)
def lantern(p,k):
    p=V(p)
    def body(pro,c): lathe(p,[(h*k,r*k) for h,r in pro],c,8,pi/8)
    body([(-.51,.023),(-.391,.094),(-.335,.074),(-.26,.211),(-.195,.207)],copper)
    lit(lathe,p,[(-.213*k,.173*k),(.005*k,.229*k),(.22*k,.243*k)],glow,8,pi/8)
    body([(.193,.283),(.255,.314),(.31,.245),(.41,.148),(.468,.085),(.544,.044)],night)
    for z,r in [(-.243,.219),(.249,.321),(.445,.132)]:
        collar(p+k*z*Z,Z,k*r,gold,.042*k,12)
    for j in range(8 if detail else 4):
        d=X*cos(j*pi/4+pi/8)+Y*sin(j*pi/4+pi/8)
        rod(p+k*(d*.178-Z*.219),p+k*(d*.267+Z*.205),k*.022,copper,6)
    if detail:ring(p+Z*.606*k,Y,Z,.089*k,.02*k,gold,14)

# Fair the silhouette independently above and below the waterline. The waist
# and both winch stations keep the full beam. See BoatPrefab.Fleet.cs.
def width(y):
    f=max(0,(-y-2.12)/(B-2.12))
    r=max(0,(y-2.65)/(S-2.65))
    return W-(W-.098)*f**(1.55 if tech else 2.05)-(.28 if timber or (style and astral) else .19)*r*r
def sheer(y):
    shoulder=ease((abs(y)-.83)/.45)
    bow=max(0,(-y-2.0)/(B-2.0))
    aft=max(0,(y-2.34)/(S-2.34))
    return .079+.265*shoulder+(.43 if tech else .65)*bow**1.7+.26*aft**2
def sidepoint(s,y,z,offset=0):
    return V((s*(width(y)+offset),y,z))
def topside(s,y):
    return sidepoint(s,y,sheer(y))
def keel(y):
    return -.94+.61*max(0,(-y-1.3)/(B-1.3))**2+.24*max(0,(y-2.2)/(S-2.2))**2
def hull():
    group('01 | Raked keel and clinker strakes')
    ys=[-B+(B+S)*t for t in series((64,41,25)[level])]
    ys=sorted(set([y for y in ys if abs(abs(y)-.83)>.04 and abs(abs(y)-1.28)>.04]+[-1.28,-.83,.83,1.28]))
    def frame(y):
        w=width(y)
        k=keel(y)
        return [(s*x,y+max(0,-z-.16)*(.62 if y<0 else -.34),z)
            for s in sides for x,z in ([(w,.026),(w,-.18),(.96*w,-.37),(.77*w,k*.84),(.24*w,k)] if s<0 else
                                   [(.24*w,k),(.77*w,k*.84),(.96*w,-.37),(w,-.18),(w,.026)])]
    sweep([frame(y) for y in ys],night if not timber else 'dark')
    for s in sides:
        for j in range(5):
            mat=([paint,'blue','dark','oak',paint] if timber else [paint,night,steel,night,paint])[j]
            if tier==3 and j in (1,2):mat='cedar'
            if tier==7 and j==2:mat='honey'
            rings=[]
            for y in ys:
                w=width(y)
                h=sheer(y)
                bot=-.43+.18*max(0,(-y-2)/(B-2))**2
                low=bot+(h-bot)*j/5
                high=bot+(h-bot)*(j+1)/5
                rings.append([(s*(w+x),y,z) for x,z in [(-.066,low),(.009,low),(.016,low+.009),(.01,high-.009),(-.002,high),(-.066,high)]])
            sweep(rings,mat,side=[night,mat,mat,mat,mat,mat])
        run([topside(s,y) for y in ys],.148,.072,'honey' if timber else steel)
        tube([topside(s,y)+X*s*.072+Z*.012 for y in ys],.017,gold,7)
        chine=[sidepoint(s,y,-.273+.285*max(0,(-y-2)/(B-2))**2+.08*max(0,(y-2)/(S-2))**2,.02) for y in ys]
        run(chine,.059,.075,copper if timber else paint)
        if not timber:lit(tube,[p+X*s*.038 for p in chine],.018,paint,6)
        studs=23 if walkaround else 15
        for j in range(studs):
            y=-B+.55+(B+S-.92)*j/(studs-1)
            if abs(y)<.86:continue
            p=topside(s,y)
            pin(p+X*s*.078,s*X,.025)
            if near:
                for z in (-.18,.01,.21):
                    pin(sidepoint(s,y,z,.015),s*X,.014,copper)
        # Wrapped rail segments terminate either side of each piece of tackle.
        intervals=[(-B+.21,-2.16), (2.18,S-.12)]
        if s<0:intervals+=[(-2.16,-1.05)]
        if s>0:intervals+=[(1.05,2.18)]
        for a,d in intervals:
            n=max(2,round((d-a)/.68))
            path=[]
            for j in range(n+1):
                y=a+(d-a)*j/n
                p=topside(s,y)
                q=p+Z*(.28 if tech else .30)
                path.append(q)
                lathe(p,[(.019,.062),(.079,.058),(.104,.036),(.231,.029),(.266,.05),(.29,.048)],copper if timber else steel,8)
                if detail:collar(q,Z,.061,gold,.072,8)
            run(path,.073,.073,'dark' if timber else iron)
            tube([v+Z*.041 for v in path],.013,gold,6)
            if tech:run([v-Z*.134 for v in path],.033,.03,steel)
        if detail:
            for y in (-.84,.84):
                p=topside(s,y)
                box(p+Z*.016,.183,.108,.081,gold)
                pin(p+Z*.056,Z)
        # Sill and paired treads sit outside the capsule's landing path.
        for y in (-.5,.5):
            path=curve([(s*(W-.09),y,.06),(s*(W+.04),y,.14),(s*(W+.18),y,.055),(s*(W+.18),y,-.72),(s*(W-.19),y,-.69)],4)
            tube(path,.036,gold,9)
            collar((s*(W+.18),y,-.405),Z,.049,copper,.09)
        for j in range(3):
            p=V((s*(W+.18),0,.015-j*.293))
            box(p,.185,1.094,.065,'deck' if timber else steel)
            for d in sides:
                box(p+Y*d*.499,.198,.076,.082,copper)
                pin(p+Y*d*.5+X*s*.1,X*s)
            if detail:
                for dx in (-.045,0,.045):box(p+X*dx+Z*.034,.011,.858,.008,night,.002)
        # Bow flourish with a smaller return, fastened through a lens boss.
        for j in range(2):
            line=[]
            for t in series(26 if detail else 12):
                y=-B+.07+t*(B-2.26)*(.79 if j else 1)
                z=sheer(y)-.14-.16*t-.135*sin(t*pi*1.36)-.126*j
                line.append(sidepoint(s,y,z,.045+.008*j))
            taper(line,.132 if j==0 else .068,.036,gold if not j else paint,s*X)
            if not timber or j==1:lit(tube,[p+X*s*.025 for p in line[1:-1]],.013,paint,6)
        if timber:
            for a,c in [(-B+.744,-2.246),(2.35,S-.27)]:
                cord=[]
                for t in series(22):
                    y=a+t*(c-a)
                    cord.append(sidepoint(s,y,sheer(y)-.024-.205*sin(pi*t),.102))
                tube(cord,.026,'rope',8)
                if detail:
                    for y in (a,c):
                        for j in range(3):
                            p=topside(s,y+(.038*j-.037))
                            ring(p,X,Z*.74,.094,.019,'rope',16)
        if detail and timber:
            p=topside(s,-B+.33)
            q=V((.101*s,-B,.672))
            taper(quad(p+X*s*.026,q-X*s*.075+Z*.45,q+Y*.048-Z*.345),.144,.056,gold,X)
    # Close the transom and stem behind the perimeter planking.
    for y in (-B,S):
        h=sheer(y)
        box((0,y,h*.5),width(y)*2,.115,h,plating)
        box((0,y,h),width(y)*2+.134,.15,.093,gold)
    group('02 | Scrubbed planks and flush margin')
    n=(min(32,round(W*7.5)),20,13)[level] if style else (24,19,12)[level] if walkaround else (16,14,10)[level]
    for i in range(n):
        rings=[]
        for y in ys:
            w=width(y)-.068
            x=w*(2*(i+.5)/n-1)
            rings.append([(x+u,y,D-.033+z) for u,z in b.border(w*1.994/n,.066,min(.004,w*.018) if detail else 0)])
        mat=('deck' if i%5!=1 else 'cedar') if not astral else ('dark' if i%4 else 'blue')
        sweep(rings,mat,side=[mat,mat,mat,amber if not astral else copper,mat,mat,mat,mat] if detail else None)
    for s in sides:
        for j in range(2):
            path=[sidepoint(s,y,D+.001,-.132-j*.042) for y in ys if width(y)>.28]
            run(path,.019 if j else .032,.009,gold if j else 'dark',ch=.002)
    if near:
        for i in range(n):
            for j in (range(-5,8) if style else range(-2,5) if walkaround else range(3)):
                y=-3.21+i%3*.61+j*2.39
                if walkaround and (y<-B+1.62 or y>S-.28):continue
                w=width(y)-.068
                p=V((w*(2*(i+.5)/n-1),y,D))
                box(p,2*w/n-.008,.012,.005,ink,.001)
                if not style or (abs(y)<3.7 and not i%2):
                    for s in sides:pin(p+Y*s*.036,Z,.011,copper)


def joinery():
    group('03 | Glazed deadlights, escutcheons and fenders')
    count=round((S-1.4)/1.29) if style else 6 if walkaround else 2 if S<4.5 else 3 if S<5.4 else 4
    for s in sides:
        for i in range(count):
            y=1.38+(S-1.78)*i/(count-1)
            if style=="river" and abs(y-4.94)<1.58:continue
            tangent=V((s*(width(y+.01)-width(y-.01))/.02,1,0)).normalized()
            d=tangent.cross(Z)*s
            p=sidepoint(s,y,.055+.143*(i/(count-1))**2,.024)
            collar(p,d,.198,night,.074,16)
            collar(p+d*.027,d,.174,gold,.072,20)
            collar(p+d*.066,d,.135,iron,.022,16)
            lit(collar,p+d*.078,d,.116,paint,.018,16)
            if detail:
                ring(p+d*.092,tangent,Z,.131,.011,copper,18)
                for j in range(6):pin(p+d*.063+(tangent*cos(tau*j/6)+Z*sin(tau*j/6))*.154,d,.013,cream)
        if style and timber:continue
        if not timber:
            for j in range(3):
                a=sidepoint(s,-2.56-.194*j,.134,.05)
                c=sidepoint(s,a.y-.125,.28,.05)
                beam(a,c,.098,.052,iron,.008,X)
                lit(beam,a+X*s*.03,c+X*s*.03,.056,.014,paint,.004,X)
            continue
        for y in (S-.37, -B+.71):
            p=topside(s,y)
            if y>0:
                a=topside(s,2.22)+X*s*.078
                rope(a,p+X*s*.078,.203,.032)
            # Hand-tied glass floats, well aft of the swim gate.
            if y>0 and detail:
                q=p+X*s*.326-Z*.14
                rope(p+Z*.21,q+Z*.19,.03,.021)
                lathe(q,[(-.22,.044),(-.156,.151),(0,.211),(.156,.151),(.22,.044)],paint,12)
                for j in range(4):
                    u=X*cos(pi*j/4)+Y*sin(pi*j/4)
                    ring(q,u,Z,.211,.011,'rope',12)
                ring(q,X,Y,.209,.012,'rope',14)
                collar(q+Z*.205,Z,.059,gold,.071)
        for y0 in (-B+1.26, S-1.24):
            if not detail:continue
            for j in range(5):
                y=y0+.09*j
                q=sidepoint(s,y,-.249+.024*sin(j*5),.036)
                v=(X*s+Z*(.2+.26*j)).normalized()
                collar(q,v,.047+.015*sin(j),cream,.058,7)
                collar(q+v*.034,v,.024+.008*sin(j),bark,.015,7)

def workdeck():
    # Gauge, fish tray, cargo and winch seats line up with the shared interactive rig.
    group('04 | Oak windlass beds and bronze knees')
    for s,y,h in [(1,-1.84,.423),(-1,1.705,.529)]:
        x=s*(W-.155)
        p=V((x,y,h))
        box(p-Z*.046,.546,.78,.092,'oak' if timber else iron)
        for j in sides:
            q=V((x,y+.261*j,D))
            box(q+Z*(h-D-.09)/2,.361,.121,h-D-.09,'dark')
            box(q+Z*.033,.442,.158,.067,copper)
            beam(q+X*s*.104,q-X*s*.233+Z*(h-D-.105),.109,.076,gold,.009,Y)
            box(p+Y*j*.263-Z*.043,.563,.065,.108,copper)
            pin(p+Y*j*.263-X*s*.285-Z*.043,-s*X)
    b.crate((-W+.51,-1.52,D),.48,.59,.51,True)
    b.cask((1.026,2.53,D))
    b.crate((-1.026,2.53,D),.54,.556,.606)
    group('05 | Tool chest and pump stanchion')
    p=V((-1.026,2.53,D))
    for s in sides:
        box(p+X*s*.192+Z*.617,.041,.641,.026,copper)
        box(p+X*s*.192-Y*.314+Z*.323,.041,.032,.601,copper)
    box(p-Y*.326+Z*.495,.107,.033,.146,gold)
    collar(p-Y*.349+Z*.497,Y,.029,iron,.031,8)
    lathe((.65,2.54,D),[(0,.091),(.125,.092),(.154,.052),(.89,.052),(.957,.082),(.99,.075)],copper,12)
    for z in (.246,.866,.974):collar((.65,2.54,z),Z,.069,gold,.037,10)
    if detail:
        for s in sides:
            for y in (-2.46,S-.19):
                q=topside(s,y)
                lathe(q,[(.021,.083),(.073,.076),(.116,.043),(.135,.068)],copper,10)
                tube([q+Y*a+Z*z for a,z in [(-.164,.162),(-.076,.129),(.076,.129),(.164,.162)]],[.024,.039,.039,.024],gold,8)
    generator()

def generator():
    # Front normal points inboard. Upper breakers are live meshes in BoatLighting.
    group('06 | Dynamo • cast housing, fan and induction coils')
    x=W-.718
    p=V((x,1.516,D))
    def point(u,h,depth=0):return p+Y*u+Z*h-X*depth
    def face(u,h,depth,r,t,mat,n=16):collar(point(u,h,depth),X,r,mat,t,n)
    def panel(u,h,depth,w,t,d,mat,ch=.01):
        v=point(u,h,depth)
        beam(v-X*d/2,v+X*d/2,w,t,mat,ch)
    for s in sides:
        box(point(.366*s,.059,-.296),.547,.134,.116,iron,.025)
        box(point(.366*s,.112,-.296),.572,.161,.034,copper)
    panel(0,.527,-.306,1.052,.817,.52,night,.084)
    panel(0,.554,-.134,1.061,.781,.213,paint,.084)
    panel(0,.566,-.019,.975,.711,.043,gold,.059)
    panel(0,.566,.002,.931,.672,.022,night,.048)
    panel(0,.715,.018,.87,.306,.023,copper,.036)
    panel(0,.717,.031,.841,.277,.019,paint,.031)
    for s in sides:
        panel(.265*s,.716,.048,.202,.236,.032,night,.034)
        for j in sides:
            panel(.265*s+.088*j,.717,.073,.018,.191,.023,gold,.007)
        if detail:
            for j in sides:
                pin(point(.422*s,.56+.284*j,.02),-X,.014,gold)
    # Domed voltage dial, calibration marks and needle.
    for h,u,r in [(.717,0,.142),(.389,.295,.086)]:
        face(u,h,.054,r,.071,copper,24)
        face(u,h,.092,r*.925,.021,gold,24)
        face(u,h,.104,r*.83,.017,cream,24)
        if detail:
            for j in range(15):
                a=-.61+j*.309
                v=Y*cos(a)+Z*sin(a)
                q=point(u,h,.115)
                rod(q+v*r*.74,q+v*r*(.49 if j%2==0 else .61),.004,red if j<4 else night,4)
            rod(q,q+(Y*.52+Z*.45)*r,.007,red,7)
            face(u,h,.121,.016,.024,night)
    if not detail:return
    for z in (.23,.843):
        panel(0,z,-.573,.937,.039,.037,copper)
        for u in (-.413,.413):pin(point(u,z,-.595),X,.016,gold)
    for j in range(7):
        panel(0,.347+j*.06,-.573,.568,.035,.047,steel)
    for s in sides:
        for j in range(4):
            panel(s*.391,.393+j*.099,-.574,.086,.063,.033,paint)
    # Recessed impeller inside a cage.
    face(-.238,.396,.018,.144,.035,copper,24)
    face(-.238,.396,.038,.128,.02,iron,24)
    o=point(-.238,.396,.051)
    for j in range(8):
        a=j*pi/4
        u=Z*cos(a)+Y*sin(a)
        v=u.cross(X)
        taper(quad(o+u*.016,o+u*.083+v*.042,o+u*.119+v*.006,5),.039,.013,steel,X)
    for r in (.066,.101,.131):ring(o-X*.024,Y,Z,r,.006,gold)
    face(-.238,.396,.081,.033,.039,gold)
    for i in range(6):
        panel(.055,.288+.042*i,.035,.201,.02,.042,steel,.005)
    for s in sides:
        q=point(.406*s,.91,-.285)
        lathe(q,[(0,.109),(.072,.12),(.102,.073),(.276,.073),(.308,.1),(.347,.064)],copper,14)
        for j in range(6):collar(q+Z*(.109+j*.029),Z,.091,paint if j%2 else gold,.017,14)
        # Steam return with a cast elbow and running straps.
        path=curve([q+Z*.317,q+Z*.376,q+Y*s*.17+Z*.338,q+Y*s*.192-Z*.063,q+Y*s*.192-Z*.614,q+Y*s*.083-Z*.679],5)
        tube(path,.031,copper,9)
        for i in (3,12,17,21):collar(path[i],path[i+1]-path[i-1],.046,gold,.039,9)
        for k in (0,1):
            path=curve([point(s*.472,.152,-.08-k*.287),point(s*.54,.186,-.08-k*.287),
                point(s*.54,.934,-.08-k*.287),point(s*.442,.989,-.08-k*.287),point(s*.29,.989,-.08-k*.287)],4)
            tube(path,.023,gold,7)
    # Arched lifting handle and protective conduit over the upper tank.
    rod(point(-.34,.986,-.282),point(.34,.986,-.282),.107,paint,16)
    for u in (-.25,.25):collar(point(u,.986,-.282),Y,.119,copper,.051,14)
    tube(curve([point(-.16,1.064,-.28),point(-.13,1.185,-.28),point(.13,1.185,-.28),point(.16,1.064,-.28)]),.027,gold,10)
    rod(point(-.115,1.19,-.28),point(.115,1.19,-.28),.034,night,10)
    if near:
        for j in range(9):collar(point(-.094+.024*j,1.19,-.28),Y,.035,'dark',.017,9)
        for u in (-.395,.394):
            for z in (.21,.92):pin(point(u,z,-.565),X,.02)


def prow():
    group('07 | Figurehead and lookout lamp')
    base=V((0,-B+.06,sheer(-B)))
    k=.43 if timber else .36
    p=V((0,-B+.34,1.535))
    if astral:
        for s in sides:
            path=curve([(0,-B,-.28),(s*.157,-B-.5,.47),(s*.174,-B-.67,.84),(s*.113,-B-.52,1.28),(0,-B-.94,1.68)],6)
            taper(path,.269,.111,night,X)
            tube([v+X*.061*s for v in path],.022,gold,7)
            lit(tube,[v+X*.074*s+Z*.049 for v in path[3:-3]],.031,paint,6)
        # Sculpt a swept beak from the keel up into the two outer prongs.
        path=curve([(0,-B+.024,-.288),(0,-B-.217,.324),(0,-B-.396,.835),(0,-B-.758,1.118),(0,-B-1.24,1.21)])
        taper(path,.49,.238,night,X)
        for s in sides:
            lit(tube,[v+X*s*.12 for v in path],.041,paint,7)
            blade=curve([(0,-B-.394,.81),(.145*s,-B,.81),sidepoint(s,-B+.67,.514,.06),sidepoint(s,-B+1.397,.192,.056)])
            taper(blade,.186,.101,gold,X)
        rod(base,p,.052,gold,10)
        crystal(p,.37,.145)
        return
    if tech:
        path=curve([(0,-B+.089,-.232),(0,-B-.202,.226),(0,-B-.627,.557),(0,-B-.694,.712)])
        run(path,.161,.216,steel,X)
        for s in sides:
            trace=curve([path[-1]+X*s*.056,base+X*s*.159,sidepoint(s,-B+.619,.581,.074),sidepoint(s,-B+1.191,.302,.063)])
            taper(trace,.208,.097,night,X)
            lit(tube,[v+X*s*.057 for v in trace],.027,paint,6)
        a=base+Z*.15
        c=p+Z*.22
        beam(base,a,.22,.162,steel)
        beam(a,c,.19,.17,night,.028,X)
        box(c,.388,.529,.128,steel,.051)
        box(p,.267,.27,.284,night,.044)
        lit(box,p,.319,.304,.158,glow,.035)
        for s in sides:box(p+Y*s*.14,.33,.036,.23,gold)
        return
    path=curve([base-Z*.186,base-Y*.236+Z*.288,base-Y*.122+Z*.865,p-Y*.361+Z*.41,p+Y*.073+Z*.309],6)
    run(path,.139,.146,'dark',X,.025)
    for s in sides:
        tube([v+X*s*.071 for v in path],.024,gold,7)
        rope(path[len(path)//2],topside(s,-B+.943)+Z*.323,.155)
    collar(path[len(path)//2],X,.103,copper,.204,12)
    lantern(p,k)
    rod(p+Z*.269,path[-1],.023,gold)
    if detail:
        for s in sides:
            p=sidepoint(s,-B+1.175,.158,.051)
            d=(X*s-Y*.58).normalized()
            tangent=Z.cross(d)
            collar(p,d,.185,copper,.081,14)
            collar(p+d*.046,d,.146,night,.033,14)
            for j in range(4):
                a=j*pi/2
                u=tangent*cos(a)+Z*sin(a)
                taper([p+d*.073+u*r for r in (.014,.075,.186)],.074,.017,gold,d)
            lit(collar,p+d*.084,d,.048,paint,.019,8)

def arch(p,u,d,w,h):
    p=V(p)
    rim=[p-u*w/2]+[p+u*(w*.5*cos(pi*t))+Z*(h-w*.5+w*.5*sin(pi*t)) for t in reversed(series(12 if detail else 6))]+[p+u*w/2]
    lit(sweep,[[v+d*i for v in rim] for i in (.01,.064)],glow)
    tube([v+d*.061 for v in rim],.052,'dark',8,d)
    if detail:tube([v+d*.106 for v in rim],.022,gold,7,d)
    m=p+d*.094
    beam(m,m+Z*h,.037,.048,'oak',.006,d)
    beam(m-u*w*.5+Z*h*.55,m+u*w*.5+Z*h*.55,.048,.041,'oak',.006)
    beam(m-u*(w*.5+.078),m+u*(w*.5+.078),.133,.076,'honey')
    collar(m+Z*h,d,.059,gold,.054,7)
def festoon(p,q,sag):
    rope(p,q,sag,.017)
    path=quad(p,(p+q)/2-Z*sag*2,q,12)
    for i in range(1,12,2):
        v=path[i] if detail else p.lerp(q,i/12)-Z*sag
        collar(v-Z*.035,Z,.033,copper,.067)
        lit(lathe,v-Z*.11,[(0,.016),(.024,.043),(.055,.029)],glow,8)
def tiles(x,y,z,w,d,crown):
    def at(u,v):
        return V((x+u*w,y+v*d,z+crown*(1-u*u)+.103*abs(v)**3+.062*abs(u)**7))
    n=10 if detail else 5
    for j in range(n):
        a=-1+j*2/n
        b1=a+2.01/n
        sweep([[at(u,v)+Z*h for v,h in [(a,-.074),(b1,-.074),(b1,-.012),(a,.017)]]
            for u in [2*t-1 for t in series(18 if detail else 9)]],paint)
    for s in sides:
        path=[at(2*t-1,s) for t in series(21 if detail else 9)]
        run(path,.123,.148,'dark',Y)
        tube([v+s*.064*Y+Z*.047 for v in path],.027,gold,7)
        path=[at(s,2*t-1) for t in series(12)]
        run(path,.11,.139,'oak')
        tube([v+X*s*.052 for v in path],.022,gold,7)
        if detail:
            for j in range(11):
                for k in (-.85,-.44,0,.44,.85):
                    pin(at(k,j*.192-.967)+Z*.014,Z,.014,copper)
        for k in sides:
            p=at(s,k)
            lathe(p,[(-.098,.068),(.056,.081),(.089,.047),(.159,.044),(.227,.008)],gold,9)
def cabin():
    group('08 | Stern gallery and glazed chart room')
    w=W-.49
    start=2.985
    end=S-(.679 if tier==6 else .335)
    y=(start+end)/2
    d=(end-start)/2
    z=1.944 if tier!=7 else 1.682
    for s in sides:
        q=V((s*(W-.311),2.823,1.596))
        lantern(q,.375)
        rod(q+Z*.24,q+Z*.24-X*s*.276+Y*.223,.029,gold,7)
    if tier in (3,4,8):
        for s in sides:
            for k in sides:
                p=V((w*s,y+d*k,D))
                lathe(p,[(0,.091),(.114,.091),(.163,.062),(z-.14,.05),(z,.083)],'oak',10)
                for h in (.112,1.429,z-.11):collar(p+Z*h,Z,.079,gold,.058)
                beam(p+Z*1.479,p+Z*(z-.034)-X*s*.37,.079,.071,'dark')
            beam((s*w,start,z),(s*w,end,z),.122,.12,'oak')
            festoon(V((s*w,start,1.796)),V((s*w,end,1.796)),.137)
            for h in (.735,1.416):beam((s*w,start,h),(s*w,end,h),.079,.072,'honey')
        for j in range(6):
            box((0,end,.175+j*.254),w*2,.095,.25,'oak' if j%2 else 'cedar')
        arch((0,end-.046,.777),X,-Y,.692,.667)
        tiles(0,y,z,w+.174,d+.221,.189)
        return
    box((0,y,(z+D)/2),w*2,2*d,z-D,'dark',.076)
    for j in range(11):
        h=D+j*(z-D)/11
        box((0,y,h+.081),2*w+.028,2*d+.022,(z-D)/11-.008,['cedar','oak','dark','oak'][j%4])
    for s in sides:
        for k in sides:
            p=V((s*w,y+k*d,D))
            beam(p,p+Z*(z-D),.137,.148,'dark',.019)
            for h in (.19,.667,1.422,z-.15):collar(p+Z*h,Z,.106,copper,.054,8)
            beam(p+Z*(z-.49),p+Z*(z-.072)+X*s*.182,.081,.122,'oak')
        n=2 if d>.61 else 1
        for j in range(n):
            arch((w*s,y-d+(j+.5)*2*d/n,.792),Y,X*s,min(.526,d*2/n-.199),.721)
        arch((s*w*.659,start,.808),X,-Y,.424,.673)
        arch((s*w*.48,end,.862),X,Y,.492,.58)
    for j in range(6):box(((j-2.5)*.113,start-.044,.851),.11,.104,1.571,'blue')
    for s in sides:
        box((s*.367,start-.061,.836),.077,.174,1.629,'honey')
        for h in (.263,1.366):box((s*.27,start-.116,h),.188,.036,.048,copper)
    arch((0,start-.096,.911),X,-Y,.365,.571)
    collar((.215,start-.139,.716),Y,.049,gold,.094,10)
    tiles(0,y,z+.019,w+.214,d+.233,.247)
    if tier==7:
        box((0,y,2.49),1.525,1.173,.696,'dark',.057)
        for s in sides:
            arch((s*.373,y-.592,2.234),X,-Y,.419,.476)
            arch((s*.764,y,2.234),Y,X*s,.495,.476)
            festoon(V((s*w,start,1.695)),V((s*w,end,1.695)),.166)
        tiles(0,y,2.895,1.027,.768,.318)
    if tier in (5,6):
        p=V((-.54,y+.054,z+.13))
        path=curve([p,p+Z*.849,p+Z*1.317+Y*.117,p+Z*1.473+Y*.496])
        tube(path,.174,night,14)
        for j in (0,len(path)//3,2*len(path)//3,-1):
            u=path[j+1]-path[j] if j>=0 else path[-1]-path[-2]
            collar(path[j],u,.206,copper,.085,14)
        collar(path[-1]+Y*.062,Y,.158,iron,.042,14)
        if tier==5:
            p=V((.52,y-.211,z+.119))
            lathe(p,[(0,.164),(.26,.074),(.498,.066),(.58,.106)],copper,14)
            lathe(p+Z*.501,[(0,.241),(.065,.211),(.145,.144),(.302,.091),(.336,.042)],gold,18)
            collar(p+Z*.465,Z,.051,iron,.082)
    if tier==6:boom(0,S-.281,1.98,1.33)

def boom(x,y,h,reach):
    group('09 | Recovery derrick, sheaves and chain')
    base=V((x,y,D))
    a=base+Z*.85
    c=base+Y*.47+Z*h
    e=c+Y*reach+Z*.67
    lathe(base,[(0,.319),(.216,.319),(.267,.229),(.727,.174),(.825,.222)],steel,12)
    for z in (.216,.686):collar(base+Z*z,Z,.261,gold,.071,12)
    for u,v in [(a,c),(c,e)]:
        beam(u,v,.228,.21,night,.027,X)
        for s in sides:
            beam(u+X*s*.118,v+X*s*.118,.141,.045,paint,.012,X)
            for t in series(6)[1:-1]:pin(u.lerp(v,t)+X*s*.145,X*s,.023)
    for p in (a,c,e):
        collar(p,X,.188,copper,.364,12)
        collar(p,X,.123,steel,.394,10)
        collar(p,X,.059,gold,.426,8)
    tube([a-Y*.197,c-Y*.122+Z*.165,e+Z*.203,e+Y*.194,e+Y*.195-Z*.169],.023,iron,8)
    for i in range(8):
        p=e+Y*.195-Z*(.179+.105*i)
        ring(p,Y if i%2 else X,Z*1.52,.047,.014,gold,12)
    lantern(p-Z*.406,.577)
def pennant(p,k=1):
    group('10 | Forked pennant and brass finial')
    p=V(p)
    lathe(p,[(-.06,.043),(.088,.069),(.203,.01)],gold,9)
    def flag(u,v):
        return p+k*V((.111*sin(u*6),1.32*u,-.073-.57*v+.088*sin(u*7)+.204*abs(2*v-1)*u**4))
    for j in range(6):
        sweep([[flag(t,v)+X*x for v,x in [(j/6,-.009),((j+1)/6,-.009),((j+1)/6,.009),(j/6,.009)]] for t in series(16)],cream if j==4 else paint)
    for v in (0,1):tube([flag(t,v) for t in series(16)],.011,gold,5)
def sail(y,z,k,side):
    group('11 | Battened silk and windward stays')
    foot=V((0,y,2.125))
    tip=V((0,y,z))
    tube([foot,tip],[.103,.046],'dark',12)
    for v in (2.313,z-.81,z-.243):collar((0,y,v),Z,.088,gold,.053,12)
    pennant(tip,.783)
    # Each canvas panel has its own curved luff and scalloped foot.
    def cloth(u,v):
        return V((k*(2*u-1)*(1.27+.42*v),y+k*(side*(.28+.91*v+.49*sin(pi*v))+.47*(u-.5)+.122*sin(6*pi*u)*v),
                  z-.773-k*v*(1.38-.103*cos(8*pi*u)*v)+.093*cos(2*pi*u)))
    n=32 if detail else 16
    for j in range(n):
        sweep([[cloth(u,v)+Y*d for u,d in [(j/n,-.016),((j+1)/n,-.016),((j+1)/n,.016),(j/n,.016)]] for v in series(14 if detail else 7)],cream if tier==4 and (j*8//n)%2 else paint)
    for v in (0,1):
        path=[cloth(t,v) for t in series(32)]
        tube(path,.044 if v==0 else .022,'oak' if v==0 else gold,7)
        for j in (0,-1,16):collar(path[j],X,.057,gold,.113,9)
        if v==0:rod(tip-Z*.732,path[16],.046,copper)
    for s in sides:
        p=cloth(.5+s*.5,1)
        tube([cloth(.5+s*.5,t) for t in series(12)],.019,'rope',6)
        rope(p,(s*(W-.32),2.975,1.866) if side<0 else (s*(W-.36),S-.36,1.856),.071)
    if tier==8:
        # Ivory double crest on both fabric faces.
        for j in (-1,1):
            for r in (-1,1):
                sweep([[cloth(.23+.54*t,.48+j*.1+.064*sin(t*6)+h*(.06+sin(pi*t))*.049)+Y*r*a
                    for a,h in [(.029,-1),(.035,-1),(.035,1),(.029,1)]] for t in series(32)],cream)


def crystal(p,h,r):
    lit(lathe,p,[(-h*.72,r*.064),(-h*.16,r),(.09*h,.88*r),(h*.62,r*.059)],paint,7)
    collar(p,Z,r*1.075,gold,.036,7)
    lathe(p,[(-h*.68,.012),(-h*.43,r*.58),(-h*.31,r*.68)],gold,7)

def recovery_deck():
    # Keep the working route level. Covers, cleats and cable tracks are flush
    # or in the rail, away from the walkways and the boarding sills.
    group('11 | Polar service deck and cargo hatches')
    rear=S-ship['aftDeck']
    w=W-ship['sideDeck']
    for y,sw,sd in ((-4.57,1.94,2.62),(rear+1.317,2.421,1.557)):
        c=V((0,y,D))
        def inset(width,depth,z,mat,cut):
            sweep([[(x,y+v,t) for x,v in b.border(width,depth,cut)] for t in (D-.036,D+z)],mat)
        inset(sw,sd,.005,steel,.167)
        inset(sw-.08,sd-.08,.008,gold,.146)
        inset(sw-.119,sd-.119,.011,night,.132)
        inset(sw-.152,sd-.152,.014,iron,.118)
        # Blue enamel leaves and inset nonslip tracks break up the large covers.
        for s in sides:
            side=c+X*s*(sw/4-.027)
            box(side+Z*.014,sw*.5-.199,sd-.361,.006,paint,.003)
            box(side+Z*.017,sw*.5-.274,sd-.447,.005,steel,.002)
            for k in sides:
                v=side+Y*k*(sd*.5-.291)+Z*.02
                box(v,sw*.5-.37,.041,.004,gold,.001)
            if detail:
                for k in range(5):
                    v=side+X*(k-2)*.048+Z*.02
                    box(v,.021,sd-.792,.004,night,.001)
        box(c+Z*.014,.021,sd-.163,.006,night,.001)
        for s in sides:
            # Counter-sunk pull grips and bronze hinge straps.
            p=c+X*s*.175+Z*.021
            box(p,.14,.294,.006,night,.002)
            box(p+Z*.004,.026,.202,.009,gold,.003)
            for k in sides:
                v=c+X*s*(sw/2-.128)+Y*k*(sd/2-.325)+Z*.021
                box(v,.242,.093,.007,steel,.003)
                rod(v+Y*.062,v-Y*.062,.01,copper,6)
                if near:pin(v-X*s*.081+Z*.003,Z,.012,gold)
            if detail:
                for j in range(9):
                    z=(j-4)*.079
                    box(c+X*s*(sw/2-.24)+Y*z+Z*.021,.12,.014,.005,cream,.001)
    # Twin cable guides lead to the turntables. Keep the afterdeck clear between them.
    for s in sides:
        x=s*(W-.791)
        for k in sides:
            p=V((x+k*.219,S-1.495,D))
            box(p,.058,1.41,.014,steel,.004)
            box(p+Z*.008,.017,1.34,.006,gold,.002)
        center=V((x,S-.655,D))
        collar(center,Z,.478,night,.042,16)
        collar(center+Z*.025,Z,.406,paint,.022,16)
        if detail:
            ring(center+Z*.036,X,Y,.353,.015,gold,24)
            for j in range(12):
                a=j*tau/12
                pin(center+Z*.024+(X*cos(a)+Y*sin(a))*.437,Z,.021,gold)
        # Stern floodlight, armored hatch and flanking louvres face the new deck.
        q=V((s*(w-.24),rear+.102,1.336))
        beam(q,q-Y*.264+Z*.09,.096,.105,steel)
        box(q,.296,.186,.187,night,.033)
        lit(box,q+Y*.098,.217,.054,.117,glow,.017)
        q=V((s*.95,rear-.056,.7))
        box(q,.522,.139,.571,steel,.055)
        box(q+Y*.078,.431,.032,.499,night,.027)
        for j in range(6):
            box(q+Y*.096+Z*(j-2.5)*.069,.371,.058,.028,paint,.009)
        # Recessed mooring saddles on the foredeck rail.
        for y in (-6.08,-3.642):
            p=topside(s,y)
            d=V((s*(width(y+.01)-width(y-.01))/.02,1,0)).normalized()
            beam(p-d*.276,p+d*.276,.201,.102,night,.026)
            for k in sides:
                v=p+d*(k*.154)
                lathe(v,[(.036,.087),(.084,.077),(.156,.051),(.191,.082),(.217,.073)],copper,10)
                collar(v+Z*.125,Z,.057,gold,.032,10)
        # Amber recessed guide lights built into the existing guard.
        for y in (-6.99,-4.9,-2.81,3.54,5.4,6.92):
            p=topside(s,y)
            box(p,.147,.211,.11,night,.018)
            lit(box,p-X*s*.074,.03,.14,.047,glow,.008)
    p=V((0,rear-.016,.698))
    box(p,.956,.153,1.284,steel,.09)
    box(p+Y*.082,.832,.055,1.183,paint,.063)
    box(p+Y*.11,.716,.025,1.069,night,.047)
    q=p+Y*.142+Z*.221
    for r,m,t in [(.205,steel,.073),(.179,gold,.086),(.155,iron,.099)]:collar(q,Y,r,m,t,18)
    lit(collar,q+Y*.053,Y,.129,paint,.025,18)
    if detail:
        for j in range(4):box(p+Y*.128+Z*(-.167-.061*j),.402,.037,.025,steel,.004)
        for k in sides:box(p+X*.381+Y*.127+Z*.347*k,.089,.052,.142,copper)
    # Reinforced transom with a pair of recessed dock lights. Match the
    # illuminated chine around the corners without raising the sill or deck.
    group('12 | Ice belt and stern signals')
    breadth=width(S)
    for z,mat,height in [(.448,steel,.076),(.097,iron,.061),(-.118,paint,.084)]:
        beam((-breadth,S+.065,z),(breadth,S+.065,z),.094,height,mat,.014)
    lit(beam,(-breadth+.024,S+.117,-.109),(breadth-.024,S+.117,-.109),.012,.018,paint,.004)
    for s in sides:
        p=V((s*(breadth-.929),S+.079,.277))
        box(p,1.018,.073,.24,steel,.032)
        box(p+Y*.044,.867,.048,.17,night,.027)
        for i in range(3):
            lit(box,p+Y*.072+X*(i-1)*.226,.182,.028,.066,glow,.008)
        for x in (.872,breadth-.225):
            q=V((s*x,S+.109,.202))
            beam(q-Z*.388,q+Z*.326,.184,.154,night,.032,Y)
            for j in sides:
                v=q+Z*(j*.249)
                box(v,.208,.177,.066,copper,.014)
                pin(v+Y*.09,Y,.018,steel)
            for j in range(4):
                box(q+Z*(j-1.5)*.079+Y*.084,.147,.036,.037,steel,.008)
    p=V((0,S+.092,.261))
    box(p,1.362,.092,.31,night,.052)
    for s in sides:
        wave=[p+X*(t-.5)*.924+Y*.059+Z*(s*.05+.033*sin(t*tau)) for t in series(16)]
        lit(taper,wave,.039,.023,paint,Y)
    # Continuous stern guard and top grab rail.
    h=sheer(S)
    for j in range(9):
        p=V(((width(S)-.06)*(j/4-1),S,h))
        lathe(p,[(0,.051),(.052,.046),(.077,.027),(.244,.027),(.279,.046)],steel,8)
        collar(p+Z*.267,Z,.05,gold,.039,8)
    for z,r,m in [(.137,.021,steel),(.282,.037,iron),(.319,.01,gold)]:
        rod((-width(S),S,h+z),(width(S),S,h+z),r,m,8)

def bridge():
    group('08 | Raked pilot house and panoramic gallery')
    front=2.98
    rear=S-ship.get("aftDeck",.746 if tier==11 else .353)
    y=(front+rear)*.5
    w=W-ship.get("sideDeck",.42)
    d=(rear-front)*.5
    z={9:1.729,10:2.051,11:2.274,12:2.022,13:2.16}[tier]
    def shell(a,h,p,q,cut,mat):
        sweep([[(u,y+v,bh) for u,v in b.border(2*wt,2*dt,cut)] for bh,wt,dt in [(a,*p),(h,*q)]],mat)
    shell(D,.227,(w,d),(w+.048,d+.052),.231,steel)
    shell(.224,z-.769,(w,d),(w-.182,d-.113),.268,night)
    shell(z-.783,z-.667,(w-.112,d-.063),(w-.027,d+.023),.246,paint)
    shell(z-.671,z-.61,(w-.012,d+.03),(w-.012,d+.03),.271,gold)
    shell(z-.612,z-.115,(w-.217,d-.164),(w-.053,d+.021),.24,glass)
    # Raked mullions and recessed storm panes. Brass drip shield on each light.
    for s in sides:
        for u,n,extent,span in [(X,Y*s,d,w),(Y,X*s,w,d)]:
            count=5 if u==X else 4 if walkaround else 2 if d<.95 else 3
            for i in range(count):
                def pane(t,upper,offset):
                    return V((0,y,z-(.159 if upper else .561)))+u*((2*t-1)*(span-(.328 if upper else .497)))+n*(extent-(.029 if upper else .164)+offset)
                rim=[pane((i+a)/count,top,0) for a,top in [(.079,False),(.921,False),(.921,True),(.079,True)]]
                lit(sweep,[[p+n*off for p in rim] for off in (0,.052)],glow)
                for j in range(4):
                    beam(rim[j]+n*.054,rim[(j+1)%4]+n*.054,.04,.058,steel,.006,n)
                if detail:
                    beam(rim[2]+n*.089,rim[3]+n*.089,.031,.033,gold,.005,n)
        # Faceted side access panel with an inlaid badge under the bridge.
        panel=V((s*(w-.076),y,z-.991))
        axis=(X*s+Z*.16).normalized()
        for depth,span,height,mat in [(.015,d*1.386,.566,steel),(.049,d*1.324,.509,night)]:
            sweep([[panel+Y*a+Z*c+axis*r for a,c in b.border(span,height,.112)]
                for r in (depth-.043,depth)],mat)
        for j in sides:
            for k in sides:pin(panel+Y*j*d*.521+Z*k*.192+axis*.056,axis,.024)
        if tech:
            for j in sides:
                path=[panel+Y*(t-.5)*d*.85+Z*(.068*j+.047*sin(t*tau))+axis*.073 for t in series(16)]
                lit(taper,path,.061,.021,paint,axis)
        else:
            for j in sides:
                path=quad(panel-Y*.426,panel+Z*j*.271,panel+Y*.426)
                lit(taper,[v+axis*.079 for v in path],.052,.028,paint,axis)
            crystal(panel+axis*.079,.284,.072)
        # Side boot, stacked armour and vent slots.
        for j in range(3):
            h=.355+.173*j
            path=[V((s*(w+.032-.035*j),y+t*(d-.233),h+.105*t)) for t in (-1,1)]
            beam(*path,.14,.057,paint if j==2 else steel,.017,X)
            if detail:
                for t in (.071,.224,.771,.929):pin(path[0].lerp(path[1],t)+X*s*.029,s*X)
        q=V((s*(w+.11),2.813,1.466))
        beam(q,q-X*.473*s+Y*.36,.075,.075,steel,.011)
        if astral:crystal(q,.456,.151)
        else:
            box(q,.265,.25,.227,steel,.045)
            lit(box,q-Y*.114,.192,.07,.137,glow,.018)
        for j in range(4):
            p=V((s*(.552+j*.127),front+.06,.412))
            beam(p,p+X*s*.061+Z*.331,.085,.152,steel,.013,Y)
    box((0,front,.525),.716,.132,.893,steel,.071)
    box((0,front-.07,.53),.583,.063,.765,night,.054)
    for s in sides:box((.29*s,front-.112,.536),.041,.047,.762,copper)
    collar((0,front-.139,.651),Y,.171,gold,.046,12)
    lit(collar,(0,front-.17,.651),Y,.137,paint,.029,12)
    shell(z-.128,z-.043,(w+.146,d+.152),(w+.179,d+.173),.332,steel)
    shell(z-.044,z+.009,(w+.188,d+.182),(w+.17,d+.173),.331,gold)
    shell(z,z+.272,(w+.17,d+.173),(w-.26,d-.231),.25,paint)
    shell(z+.264,z+.332,(w-.239,d-.213),(w-.255,d-.215),.25,night)
    for s in sides:
        for j in sides:
            a=V((s*(w-.227),y+j*(d+.142),z))
            c=V((s*(w-.535),y+j*(d-.218),z+.288))
            beam(a,c,.091,.065,gold,.011)
    if tech:
        equipment(y,z+.321)
    else:
        orrery(y,z+.323)

def equipment(y,h):
    group('10 | Radio room • radomes and swept fairings')
    # Two different sensor masts and a low twin-fin patrol launch.
    for s in sides:
        p=V((s*(W-ship.get("sideDeck",.42)-.411),y,h))
        if tier==9:
            path=curve([p-X*s*.23-Y*.22,p+Z*.277,p+Y*.378+Z*.571,p+Y*1.067+Z*.807])
            taper(path,.344,.141,night,X)
            lit(tube,[v+X*s*.076 for v in path[1:-1]],.028,paint,7)
            continue
        lathe(p,[(0,.147),(.057,.155),(.326,.079),(.413,.095)],steel,10)
        # Parabolic receiver, focal feed and tripod.
        f=V((.466*s,-.369,.829)).normalized()
        a,c=b.coords(f,Z)
        q=p+Z*.383
        R=.36 if tier==10 else .274
        if tier==11 and s<0:
            lathe(q,[(0,.243),(.113,.271),(.25,.204),(.33,.119),(.367,.047)],ivory,16)
            collar(q+Z*.036,Z,.271,paint,.055,16)
            continue
        sweep([[q+f*z+R*r*(a*cos(t*tau)+c*sin(t*tau)) for t in series(20)[:-1]]
            for r,z in [(.12,-.053),(.66,.015),(1,.155),(1,.194),(.62,.066),(.086,.004)]],steel if tier==10 else ivory)
        ring(q+f*.174,a,c,R,.021,gold)
        for j in range(3):
            v=a*cos(j*tau/3)+c*sin(j*tau/3)
            rod(q+v*R+f*.174,q+f*.402,.012,iron)
        collar(q+f*.416,f,.059,copper,.115)
    p=V((0,y,h))
    k=.51 if tier==9 else 1 if tier==10 else 1.223
    tip=p+V((0,.239*k,1.55*k))
    tube([p,tip],[.18,.079],night,9)
    for t,w in [(.19,.663),(.57,1.121),(.923,.683)]:
        v=p.lerp(tip,t)
        box(v,w,.186,.092,steel,.022)
        for s in sides:
            m=v+X*s*(w*.5-.07)
            collar(m,Z,.068,gold,.131)
            lit(collar,m+Z*.067,Z,.052,glow,.067)
            if t==.57:
                rod(m,m+Z*.639*k,.015,iron)
                rod(m,tip,.009,copper)
    lathe(tip,[(0,.131),(.134,.116),(.201,.045)],ivory,12)
    if walkaround:
        recovery_deck()
        for s in sides:boom(s*(W-.791),S-.655,2.415,1.63)
    elif tier==11:
        for s in sides:boom(s*1.059,S-.296,2.415,1.27)
    if tier==10:
        for s in sides:
            for j in range(3):
                p=V((s*(W-.381),S-.443,.131+.21*j))
                box(p,.323,.395,.204,paint,.031)
                box(p+Z*.085,.35,.421,.04,copper)
    for s in sides:
        if tier==9:
            fin=curve([sidepoint(s,2.62,.16),sidepoint(s,3.46,.387,.134),sidepoint(s,S-.461,.729,.191),
                       sidepoint(s,S,1.163,.197)+Y*.861])
            taper(fin,.312,.14,paint,X)
            lit(tube,[p+X*s*.074 for p in fin],.029,paint,7)
        path=curve([sidepoint(s,-B+.174,.623,.05),sidepoint(s,-B+1.14,.322,.07),
                    sidepoint(s,-2.457,-.019,.068),sidepoint(s,-1.059,-.093,.048)])
        taper(path,.165,.046,steel,X)
        lit(tube,[v+X*s*.043 for v in path],.021,paint,6)

def orrery(y,h):
    group('10 | Armillary engine and split solar crown')
    redshift=tier==13
    o=V((0,y+.068,h+1.234))
    lathe((0,y,h),[(0,.646),(.146,.565),(.237,.291),(.297,.174)],steel,16)
    lathe(o,[(-.383,.027),(-.27,.236),(-.093,.329),(.131,.311),(.271,.191),(.342,.023)],paint,14)
    lit(lathe,o,[(-.315,.182),(-.201,.293),(0,.362),(.202,.293),(.313,.184)],paint,16)
    for s in sides:
        u=(Y+.376*s*Z).normalized()
        ring(o,u,X,.652,.021,gold,42)
        if detail:
            for a in (1.4,3.46,5.72):
                crystal(o+.652*(u*cos(a)+X*sin(a)),.128,.043)
        path=[o+Z*(-1.104*cos(t*2.941))+Y*(s*1.09*sin(t*2.941)) for t in series(28 if detail else 18)]
        run(path,[.139+.12*sin(pi*t) for t in series(len(path)-1)],.246,night,X,.017)
        for d in sides:
            lit(tube,[v+X*d*.127 for v in path],.036,paint,7)
            for r in (-.073,.073):
                tube([v+X*d*.13+(v-o).normalized()*r for v in path],.016,gold,7)
        for j in (len(path)//2,len(path)-1):
            p=path[j]
            collar(p,X,.167,copper,.292,8)
            lit(collar,p,X,.083,paint,.31,8)
        if s==1:crystal(o+Z*1.12,.383,.132)
        # Exoskeleton seated on each side of the stern.
        a=sidepoint(s,S-.862,.434)
        path=curve([a-X*.095*s,a+X*.231*s+Y*.26+Z*.343,a+Y*.869+Z*.745,a+Y*1.346+Z*1.388],6)
        taper(path,.421,.114,night,X)
        lit(tube,[p+X*.071*s for p in path],.033,paint,6)
        tube([p+X*.082*s+Z*.069 for p in path],.02,gold,7)
        for i in (0,1,2):
            p=sidepoint(s,1.239+i*1.334,-.209,.037)
            path=quad(p-Z*.135,p+Y*.632+Z*.325,p+Y*1.332+Z*.311)
            taper(path,.174,.093,night,X)
            lit(tube,[v+X*s*.049 for v in path],.023,paint,6)
        # Cantilevered wing spars stay outboard and above the walking line.
        foot=sidepoint(s,-2.63,.338)
        mid=foot+V((s*.049,.533,1.135 if redshift else 1.662))
        tip=mid+V((s*.176,2.591 if redshift else 3.134,1.226 if redshift else 2.107))
        low=mid+V((s*.148,2.242,.168))
        path=curve([foot,mid,mid.lerp(tip,.4)+Z*.275,tip],7)
        taper(path,.224,.134,night,X)
        tube([v+X*s*.067 for v in path],.029,gold,8)
        collar(foot,Z,.129,copper,.134,10)
        crystal(mid,.334,.122)
        def wing(u,t):
            a=mid.lerp(tip,t)+Z*(.382*sin(t*pi))
            c=mid.lerp(low,t)+Z*(.332*sin(t*pi)-.122*sin(2*pi*t))
            return a.lerp(c,u)+X*s*(.174*sin(pi*u)*sin(pi*t)) - Y*(.38*sin(pi*u)*t)
        for j in range(7):
            sweep([[wing(u,t)+X*dx for u,dx in [(j/7,-.014),((j+1)/7,-.014),((j+1)/7,.014),(j/7,.014)]]
                for t in [.034+.966*i for i in series(21 if detail else 9)]],paint if j%3 else night)
        for j in range(8):
            line=[wing(j/7,t) for t in series(24 if detail else 11)]
            lit(tube,line,.026 if j in (0,7) else .013,paint,6)
        tube([wing(t,1) for t in series(18)],.034,gold,7)
        if near:
            for j in range(24):
                p=wing(random.random(),.294+.647*random.random())
                lit(collar,p,X,.009+.015*random.random(),paint,.052,6)
        if redshift:
            path=curve([foot+Y*.184,mid-Y*.19,mid+Y*.273+Z*.471,tip-Y*1.373+Z*.417])
            taper(path,.23,.154,steel,X)
            lit(tube,[v+X*s*.08 for v in path],.024,paint,7)

def create(lod):
    global near,detail,level
    level=lod
    b.lod=lod
    near=lod==0
    detail=lod<2
    b.parts=defaultdict(b.Batch)
    random.seed(140+tier)
    hull()
    joinery()
    workdeck()
    if not (style and timber):prow()
    if style:
        from greatships import outfit
        from types import SimpleNamespace
        outfit(SimpleNamespace(**globals()))
    elif timber:
        cabin()
        if tier==4:sail(3.25,4.968,1.06,-1)
        elif tier==8:
            sail(3.121,5.462,1.291,-1)
            sail(S-.491,4.34,.839,1)
        else:
            group('12 | Jack staff')
            top=3.982 if tier!=7 else 4.395
            y=3.42 if tier!=7 else 3.844
            rod((0,y,2.058),(0,y,top),.043,'dark',10)
            pennant((0,y,top),.851)
    else:bridge()
    obs=[batch.finish(key,b.craft if near else b.low,b.lamp if key=='Lantern glass' else b.body) for key,batch in b.parts.items()]
    finish(obs,2 if fast else level)
    print('LOD',level,sum(len(o.data.polygons) for o in obs),'faces',flush=True)
    return obs

def build():
    from studio import portrait
    materials()
    b.low.hide_render=True
    levels=[create(0)]
    if not fast:
        levels.extend(create(i) for i in (1,2))
        b.stations=[(y,width(y)-.075,.119) for t in series(32) for y in [-B+(B+S)*t]]
        seal=b.water_seal()
        b.export(levels,seal)
        shutil.copyfile(tmp/(name+'.fbx'),review/(name+'.fbx'))
    from studio import rigging
    rigging(b,game,W)
    portrait(b,name,levels[0],review,fast,(W-.56,1.516,.682) if '--inspect' in args else None)
    if not fast:
        b.studio.hide_viewport=True
        b.low.hide_viewport=True
        b.receivers.hide_viewport=True
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    space=area.spaces.active
                    space.region_3d.view_distance=max(12,B+S) if style else 12
                    space.region_3d.view_location=(0,0,1.8)
                    space.region_3d.view_rotation=scene.camera.rotation_euler.to_quaternion()
                    space.shading.color_type='TEXTURE'
                    space.overlay.show_overlays=False
        bpy.ops.wm.save_as_mainfile(filepath=str(here/(name+'.blend')),compress=True)
        for suffix in ('.fbx','View.png'):
            shutil.copy2(review/(name+suffix),out/(name+suffix))
    print(name.upper()+' FINISHED')
if __name__=='__main__':build()
