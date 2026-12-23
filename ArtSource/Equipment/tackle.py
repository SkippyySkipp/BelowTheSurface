"""Blender 5.2. Run after atlas.py --tackle. No changes to the original equipment exports."""
from pathlib import Path
from math import pi,tau,sin,cos
import sys, random
sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.argv.append('--tackle')
import build as kit
from build import (bpy, V, X,Y,Z, pts,bridge,face,caps,disc,tube,panel,scene,cam,
                   red,coral,oxblood,seal,navy,petrol,bronze,brass,hide,gold,ivory,mint,silver,ocean)
green, flesh = kit.cord, kit.cotton
kits = [(petrol,bronze,mint),(red,brass,ivory),(coral,silver,mint),(ocean,brass,green),
        (navy,gold,mint),(oxblood,gold,oxblood),(seal,brass,ivory)]


def lathe(origin,axis,profile,n=20):
    """A closed annular section. Each entry describes height, radius and outgoing material."""
    u=X if abs(axis.x)<.9 else Y
    v=axis.cross(u)
    base=len(pts)
    for h,r,_ in profile:
        for j in range(n):
            a=tau*j/n
            pts.append(V(origin)+axis*h+r*(u*cos(a)+v*sin(a)))
    for i,(_,_,tile) in enumerate(profile):
        bridge(base+i*n,base+((i+1)%len(profile))*n,n,tile,rolled=True)


def hoop(p,dir,r,w,c):
    lathe(p,dir,[(-w*.5,r-w*.52,c),(-w*.5,r+w*.17,c),(-w*.22,r+w*.5,c),
                 (w*.22,r+w*.5,c),(w*.5,r+w*.17,c),(w*.5,r-w*.52,c)])


def tapered(path,radii,guide,color,n=8,flatten=1):
    path=list(map(V,path))
    base=len(pts)
    for i,p in enumerate(path):
        axis=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        side=axis.cross(guide).normalized()
        assert side.length>.99
        for j in range(n):
            a=tau*j/n
            pts.append(p+radii[i]*(side*cos(a)+side.cross(axis)*flatten*sin(a)))
        if i: bridge(base+(i-1)*n,base+i*n,n,color,rolled=True)
    caps(base,base+(len(path)-1)*n,n,color,[(.5+.49*cos(tau*j/n),.5+.49*sin(tau*j/n)) for j in range(n)])


def vacuum(t):
    # +Y points down the sight line. Pistol-grip centre is the origin.
    shell,trim,light=kits[t]
    p=Z*106
    mouth=87+4*t
    lathe(p,Y,[(-188,39,seal),(-188,51,trim),(-175,56,seal),(-145,56,shell),(-125,68,shell),
               (-74,68,trim),(-67,57,seal),(-67,42,navy)])
    # Separate the two compression collars by 252 mm for a clear sight glass.
    front=p+Y*100
    lathe(front,Y,[(85,42,seal),(85,60,trim),(98,66,shell),(156,66,trim),(166,60,shell),
                   (234,mouth-7,trim),(259,mouth,seal),(269,mouth-1,trim),(283,mouth+2,trim),
                   (289,mouth-8,seal),(285,mouth-14,navy),(264,mouth-18,seal),(169,46,navy)],24)
    for h,r,w,c in [(-171,55,6,trim),(-150,55,8,light),(-110,68,7,trim),(-77,67,10,seal),
                    (-66,54,8,light),(179,54,9,light),(210,66,12,trim),(249,66,7,light),
                    (341,mouth-5,8,light),(370,mouth,9,seal),(368,mouth-19,5,light)]:
        hoop(p+Y*h,Y,r,w,c)
    # Lower cradle and single far-side rail leave the diver's sightline open.
    for j in range(6):
        a=j*tau/6
        d=X*cos(a)+Z*sin(a)
        if j in (3,4,5):
            tube([p+Y*h+d*r for h,r in [(-90,62),(-47,56),(166,56),(204,62)]],d.cross(Y),6,trim,6)
        tube([front+Y*h+d*r for h,r in [(143,63),(181,65),(241,mouth-3)]],d.cross(Y),6,shell,6)
        disc(front+d*59+Y*152,Y,5,18,trim,8)
    # Reinforced grip, trigger guard, pressure readout.
    panel((0,-1,-5),(42,145,56),seal,18,7)
    for i in range(6):
        disc(Z*(i*16-54),Z,27,7,hide if t<2 else shell,10)
    panel((0,0,-75),(53,19,64),trim,9,4)
    tube([(0,7,-60),(0,54,-53),(0,67,-35),(0,76,43),(0,45,69)],X,7,trim)
    tube([(0,41,48),(0,47,27),(0,39,9)],X,7,red)
    panel((0,51,47),(65,276,18),shell,10,4,h=X,v=Y)
    panel((0,-91,174),(48,53,38),seal,12,4)
    kit.trim=trim
    kit.gauge(V((0,-120,177)),29)
    for s in (-1,1):
        for y in (-120,-95,225):
            disc(p+s*X*69+Y*y,X,12,12,trim,10)
            disc(p+s*X*76+Y*y,X,6,5,navy,6)
        if t>=1:
            tube([(s*46,-121,92),(s*71,-65,58),(s*71,145,58),(s*48,210,92)],Z,8,seal)
        if t>=2:
            u=p+s*X*72-Z*56+Y*40
            disc(u,Y,24,165,shell,12,9)
            for h in (-76,-49,58,75):
                disc(u+Y*h,Y,26,9,trim if h!=58 else light)
        if t>=3:
            for i in range(t-1):
                panel((s*66,256+i*15,123),(13,28,11),trim,4,2,h=Y,v=Z)
        if t>=4:
            tube([(s*18,212,161),(s*43,255,208),(s*52,330,192)],X,12,trim,6)
            disc((s*43,245,201),Y,14,60,shell)
            disc((s*43,276,201),Y,11,5,light)
        if t>=5:
            tapered([(s*71,-112,112),(s*107,-92,135),(s*105,-74,156),(s*95,-56,183)],
                    [7,21,12,2],Z,trim,6,.47)
        if t==6:
            if s==1: hoop(p+Y*215,Y,80,9,light)
            for j in range(4):
                panel((s*91,j*21+2,52),(13,30,12),red,4,2,h=Y,v=Z)


def goggles(t):
    c,trim,glow=(ocean,bronze,green) if not t else (navy,gold,mint)
    panel((0,0,0),(214,92,42),seal,25,9)
    panel((0,-23,26),(169,36,25),c,11,4,lip=trim)
    tube([(-108,0,4),(-122,56,5),(-84,104,8),(0,112,10),(84,104,8),(122,56,5),(108,0,4)],Z,10,hide)
    for s in (-1,1):
        for j in range(1+t):
            p=X*s*(49+j*67)-Z*j*5
            r=43 if not j else 28
            axis=(-Y+X*s*.28*j).normalized()
            disc(p+axis*41,axis,r,66-18*j,c,20,6)
            for k in range(4):
                disc(p+axis*(34+k*8),axis,r+2,4,seal,20)
            hoop(p+axis*65,axis,r-1,8,trim)
            disc(p+axis*72,axis,r-3,14,seal,20)
            disc(p+axis*79,axis,r-9,5,glow,24)
            hoop(p+axis*81,axis,r-6,5,trim)
            disc(p+axis*82+Z*r*.34-X*r*.31,axis,4,2,silver,8)
        disc((s*64,0,54),Z,15,19,trim)
        disc((s*64,0,64),Z,14,7,seal,10)
        panel((s*100,6,3),(22,56,36),trim,6)
    panel((0,0,61),(49,34,35),c,7,3,lip=trim)
    disc((0,-19,61),Y,10,8,glow)


def weights(t):
    c,trim,glow=kits[[0,2,4][t]]
    # An oval webbing belt with individually slotted lead bricks and release buckle.
    def pt(a,w=0):
        return X*sin(a)*(185+w)-Y*cos(a)*(142+w)
    for z,h,material in [(0,62,seal),(25,7,hide),(-25,7,hide)]:
        lathe(Z*z,Z,[(-h/2,135,material),(-h/2,149,material),(h/2,149,material),(h/2,135,material)],36)
        for p in pts[-144:]: p.x*=1.30
    for s in (-1,1):
        for j in range(3+t):
            a=s*(.68+j*2.30/(3+t))
            h=(X*cos(a)*185+Y*sin(a)*142).normalized()
            d=h.cross(Z)
            center=pt(a,23)
            w=72-t*8
            panel(center,(w,84+t*7,43),silver if t!=2 else navy,10,6,h=h,lip=trim)
            panel(center+d*22,(w-15,49,6),seal,7,2,h=h)
            for k in (-1,1):
                panel(center+d*26+Z*k*16,(w-22,7,5),c,3,1,h=h)
            disc(center+d*26,d,10,6,trim,8)
        tube([(s*52,-151,-11),(s*56,-182,-36),(s*81,-178,-54),(s*91,-154,-32),(s*85,-129,0)],Y,5,trim)
    panel((0,-155,0),(112,82,26),trim,11,5)
    panel((0,-172,0),(91,61,12),c,8,4)
    panel((0,-181,0),(56,38,8),seal,6)
    disc((-41,-178,0),Z,8,56,trim)
    for i in range(t+1):
        panel(((i-t/2)*15,-188,0),(8,23,6),glow,2)


def hush(t):
    c,trim,glow=kits[[0,2,4][t]]
    # A soft, split secondary web with a swept trailing edge. It fits underneath a speed blade.
    panel((0,16,0),(178,267,28),seal,54,9,h=X,v=Y)
    for s in (-1,1):
        for j in range(2+t):
            start=V((s*29,59,0))
            blade=[start,V((s*(40+20*j),167,-5)),V((s*(49+23*j),279,-14-j*4)),
                   V((s*(52+24*j),384,-26-j*5)),V((s*(36+31*j),426+33*j+25*t,-53-j*2))]
            tapered(blade,[25,31,31,23,3],Z,navy if j%2 else c,8,.29)
            tube([a+Z*7 for a in blade],Z,3.5,glow if j==1 else trim,5)
        tube([(s*60,116,0),(s*80,-36,48),(s*62,-83,75),(0,-115,85)],Z,12,c)
        panel((s*77,9,36),(26,41,45),trim,6)
        for i in range(3):
            tube([(0,55+i*29,88),(s*54,55+i*29,77),(s*81,56+i*29,13)],Y,10,c if i!=1 else trim)
    disc((0,83,94),Z,16,9,glow,10)


def morsel(t,base=V((0,0,0))):
    rng=random.Random(133+t)
    def p(x,y,z):
        return base+V((x,y,z))
    if t==0:
        for i in range(34):
            a=i*2.4
            r=46*(i/34)**.5
            u=X*cos(a)+Y*sin(a)
            disc(p(0,0,25-r*.47+rng.uniform(-4,4))+r*u,(Z+u*rng.uniform(.1,1.6)).normalized(),
                 rng.uniform(8,16),4,rng.choice((brass,coral,red,gold,ivory)),6,.8)
    if t==1:
        for i in range(19):
            a=i*2.4
            disc(p(43*cos(a),43*sin(a),2),(Z+X*cos(a)).normalized(),9,16,hide if i%3 else coral,7,2)
        for s in [-1,1]:
            def q(x,y,z):
                return p(x*s,(19+y)*s,z+11)
            spine=[q(-47,3,4),q(-25,1,12),q(-6,2,17),q(13,3,17),q(30,0,12),q(39,-11,6),q(34,-19,2)]
            tapered(spine,[1,15,17,15,12,9,4],Z,coral)
            for i in range(2,6):
                disc(spine[i],(spine[i+1]-spine[i-1]).normalized(),23-i*2.6,4,flesh,9)
                for j in [-1,1]:
                    tapered([spine[i]-Z*5,spine[i]+Y*j*14-Z*13,spine[i]-X*s*14+Y*j*14-Z*14],[2,1.8,.4],Z,red,5)
            for j in [-1,1]:
                disc(q(-26,j*11,20),Z,4,6,seal,8)
                tube([q(-33,7*j,14),q(-51,15*j,11),q(-69,18*j,-5),q(-74,10*j,-13)],Y,1.2,coral,5)
                tapered([spine[-1],q(27,-25+j*5,4),q(17,-26+j*9,8)],[3,7,.6],Z,red,6,.5)
    if t==2:
        tapered([p(0,53,1),p(0,34,12),p(0,12,20),p(0,-9,19),p(0,-23,18)],
                [2,18,26,25,18],Z,flesh,12)
        for s in [-1,1]:
            tapered([p(0,47,8),p(17*s,37,14),p(s*36,26,12)],[6,16,1],Z,red,8,.37)
            disc(p(21*s,-15,25),Z,9,8,ivory)
            disc(p(21*s,-15,31),Z,6,6,seal)
            for i in range(3):
                arm=[p(6*s,-19,13),p((10+i*14)*s,-30,20),p((19+i*14)*s,-52+i*9,24),
                     p((14+i*20)*s,-62+i*10,12),p((8+i*25)*s,-64+i*10,-2-i*8),
                     p((9+i*28)*s,-68+i*10,-19-i*6),p((19+i*26)*s,-73+i*10,-28)]
                tapered(arm,[8,9,8,7,5,4,.8],X,red if i==1 else flesh)
                for k,v in enumerate(arm[1:-1]):
                    d=Z if k<2 else -Y
                    disc(v+d*(8-k),d,4-k*.35,3,ivory,7,.6)


def food(t):
    c=(coral,petrol,oxblood)[t]
    disc((0,0,0),Z,61,102,c,24,6)
    for h in (-49,-34,33,48):
        hoop(Z*h,Z,61,7,brass if abs(h)>40 else ivory)
    disc((0,0,48),Z,56,7,hide,20)
    disc((0,-60,0),Y,29,7,brass,20)
    disc((0,-64,0),Y,25,6,navy,20)
    tapered([(-15,-68,0),(-2,-68,0),(12,-68,0),(19,-68,0)],[1,10,4,12],Y,ivory,8,.35)
    disc((-6,-72,2),Y,2,3,seal)
    for s in [-1,1]:
        disc((s*61,0,26),X,9,12,silver)
        tube([(s*65,0,26),(s*67,0,65),(s*63,34,78),(s*40,66,67),(0,69,62)],Y,3,brass,6)
    morsel(t,Z*53)


def reservoir(t):
    shell,trim,glow=kits[t]
    disc((0,0,0),Z,62,206,shell,16,22)
    disc((0,0,0),Z,65,117,glow,16)
    for h in (-80,-57,57,80,103):
        disc((0,0,h),Z,69 if h<100 else 30,14,trim,16,3)
    for i in range(6):
        a=i*tau/6
        d=X*cos(a)+Y*sin(a)
        tube([d*59-Z*90,d*70-Z*69,d*70+Z*67,d*59+Z*90],d,6,seal,6)
    return shell,trim,glow


def beacon(t):
    c,trim,glow=reservoir(t+1)
    disc(Z*114,Z,19,33,seal)
    disc(Z*134,Z,15,19,glow,12,6)
    for s in [-1,1]:
        disc((60*s,0,90),Z,8,76,trim)
        disc((60*s,0,132+t*5),Z,5,44+10*t,seal)
        disc((60*s,0,155+t*10),Z,7,12,glow)
    for i in range(t+1):
        hoop(Z*(i-t*.5)*20,Z,72,6,trim)
    panel((0,-69,-8),(69,57,17),seal,9)
    for j in range(5):
        panel(((j-2)*11,-79,-15+j*2),(7,10+j*5,5),glow,2,1)


def silo(t):
    c,kit.trim,glow=reservoir(t)
    kit.gauge(V((0,-74,4)),39)
    tube([(-43,0,91),(-45,0,136),(45,0,136),(43,0,91)],Y,10,brass)


def spool(t):
    for s in [-1,1]:
        disc((0,s*63,0),Y,103,15,petrol,20,4)
        disc((0,s*73,0),Y,49,15,bronze,16)
        hoop(Y*69*s,Y,98,9,brass)
    for j in range(5):
        hoop((0,(j-2)*22,0),Y,80,20,seal)
    lathe((0,0,0),Y,[(-92,27,brass),(-92,39,brass),(92,39,seal),(92,27,navy)])
    tube([(0,8,80),(96,4,81),(152,0,31),(152,-35,-15)],Y,14,seal)
    disc((152,-37,-16),(Y+Z).normalized(),19,34,brass)


if __name__ == '__main__':
    objects=[]
    for name,count,fn,view,roll in [
        ('Intake',7,vacuum,(1,.91,.65),.28),('Spectral',2,goggles,(.52,-1,.52),-.1),
        ('Ballast',3,weights,(.53,-1,.84),.14),('Stealth',3,hush,(.36,-.38,1.2),.74),
        ('Bait',3,food,(.5,-1,1.15),-.1),('Morsel',3,morsel,(.45,-.8,1.3),.1),
        ('Beacon',5,beacon,(.52,-1,.44),-.27),('Spool',1,spool,(.95,-1,.47),.25),('Silo',1,silo,(.45,-1,.45),-.3)]:
        for t in range(count):
            fn(t)
            obj=kit.finish(name+str(t+1))
            kit.export(obj)
            objects.append((obj,view,roll))

    for i,(obj,view,roll) in enumerate(objects):
        kit.render_icon(obj,view,roll)
        obj.location+=V(((i%7-3)*.32,0,(1.5-i//7)*.32))
    for obj,*_ in objects:
        obj.hide_render=False
    kit.studio()
    cam.data.ortho_scale=2.32
    scene.render.film_transparent=False
    scene.render.resolution_x,scene.render.resolution_y=1750,1000
    scene.cycles.samples=10
    scene.render.filepath='//Tackle.png'
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(kit.here/'Tackle.blend'),compress=True)
    if '--' in sys.argv:
        scene.render.filepath=str(Path(sys.argv[sys.argv.index('--')+1])/'Tackle.png')
        bpy.ops.render.render(write_still=True)
