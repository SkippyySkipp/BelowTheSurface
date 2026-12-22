"""Crownfin, a raised-stern tender. Run bake.py first, then this file in Blender."""
from pathlib import Path
from importlib.util import spec_from_file_location,module_from_spec
from math import sin,cos,pi
if "b" not in globals():
    spec=spec_from_file_location("loft",Path(__file__).resolve().parents[1]/"Tidefin/build.py")
    b=module_from_spec(spec)
    b.ship_source=__file__
    spec.loader.exec_module(b)
V,X,Y,Z=b.V,b.X,b.Y,b.Z
beam,rod,tube,cord,group=b.beam,b.rod,b.tube,b.cord,b.group
gold,bronze,iron,cream=b.gold,b.bronze,b.iron,b.cream

def crown(p,side):
    # Hammered brass silhouette and foot on the outboard face of the pennant.
    p=V(p)
    outline=[(-.102,.055),(-.052,-.012),(0,.086),(.052,-.012),(.102,.055),(.077,-.058),(-.077,-.058)]
    b.sweep([[p+Y*y+Z*z+X*side*d for y,z in outline] for d in (0,.009)],gold)
    beam(p-Y*.079-Z*.08,p+Y*.079-Z*.08,.011,.017,gold,.002)

def gallery():
    group('13 • Raised counter and gilt quarter galleries')
    # Supported cargo extension behind the original transom, not a walkable platform.
    for s in (-1,1):
        for y in (2.57,2.93,3.22):
            beam((s*.711,y,.58),(s*.738,y,1.22),.086,.086,'oak',.012)
        beam((s*.686,2.39,.17),(s*.695,3.22,.54),.129,.12,'oak')
        for z,color in [(.52,'oak'),(.665,'blue'),(.805,'blue')]:
            beam((s*.749,2.65,z),(s*.737,3.24,z+.075),.092,.153,color)
        for z in (.52,.91):
            beam((s*.783,2.64,z),(s*.776,3.26,z+.07),.08,.05,gold)
        rail=[]
        for y,z in [(1.84,.69),(2.1,.754),(2.29,.84),(2.5,1.143),(2.7,1.22),(3.23,1.25)]:
            rail.append(V((s*(b.at(y)[0]-.016),y,z)))
        for a,c in zip(rail,rail[1:]):
            beam(a,c,.118,.088,'cedar')
            beam(a+X*s*.06-Z*.018,c+X*s*.06-Z*.018,.019,.039,gold,.004)
        for y in (2.26,2.48):
            w,h=b.at(y)
            beam((s*(w-.015),y,h-.07),(s*(w-.015),y,1.1 if y>2.3 else .846),.087,.085,'oak')
    for y in (2.78,3.035,3.18):
        beam((-.74,y,.583),(.74,y,.583),.225,.088,'deck')
    for z,shade in [(.66,'oak'),(.794,'blue'),(.916,'blue'),(1.24,'cedar')]:
        beam((-.756,3.212,z),(.756,3.212,z),.104,.13,shade)
    for x in (-.36,0,.36):
        beam((x,3.21,.91),(x,3.21,1.23),.077,.077,'oak')
    for x in (-.426,0,.426):
        key='07 • Staved bait barrel'
        start=len(b.parts[key].v)
        b.cask((0,0,0))
        v=b.parts[key].v
        v[start:]=[(x+.71*a,2.94+.71*d,.628+.71*z) for a,d,z in v[start:]]

def regalia():
    group('14 • Gilt wales and scrolls')
    for s in (-1,1):
        for k in (3,4):
            points=[b.line(y,k,s)+V((s*.031,0,.004)) for y,w,h in b.stations]
            tube(points,.022 if k==3 else .015,gold,5)
        for y in (-2.16,-1.16,.24,1.55,2.32):
            w,h=b.at(y)
            beam((s*(w+.043),y,h-.049),(s*(w+.028),y,h-.427),.088,.046,bronze,.009,Y)
            for t in (.105,.339):b.studs((s*(w+.076),y,h-t),s*X,.022,iron)
        for end in (-1,1):
            path=[]
            for j in range(17):
                u=j/16
                y=end*(1.62+u*.86)
                w,h=b.at(y)
                path.append(V((s*(w+.051),y,h-.284+.087*sin(u*2.4*pi))))
            tube(path,[.007+.032*sin(j*pi/16)**.65 for j in range(17)],gold,6)
        for y in (-2.53,-2.29,-2.046):
            w,h=b.at(y)
            beam((s*(w-.055),y,h-.046),(s*(w-.055),y,h+.233),.064,.065,'oak')
        points=[(s*(b.at(y)[0]-.055),y,b.at(y)[1]+.226) for y in (-2.53,-2.29,-2.046)]
        for a,c in zip(points,points[1:]):beam(a,c,.092,.074,'cedar')
        group('15 • Swallowtail pennants')
        for x,y,z in [(.942,2.515,2.406)]:
            p=V((s*x,y,z))
            beam((s*.755,y,z),(s*.966,y,z),.43,.058,'oak')
            b.sweep([[p+Y*a+Z*c+X*s*d for a,c in [(-.172,-.02),(.172,-.02),(.172,-.606),(0,-.513),(-.172,-.606)]] for d in (0,.017)],'blue')
            crown(p+X*s*.019-Z*.29,s)
            for k in (-1,1):beam(p+Y*k*.17,p+Y*k*.17-Z*.593,.024,.025,gold,.005)
        group('14 • Gilt wales and scrolls')

    group('18 • Gilded stem and bow standard')
    for s in (-1,1):
        # A small forward standard stands clear of the existing deck machinery.
        for y in (-2.55,-2.17):
            w,h=b.at(y)
            beam((s*(w-.045),y,h+.17),(s*(w-.045),y,1.346),.048,.049,'oak')
            b.collar((s*(w-.045),y,1.348),Z,.043,gold,.056)
        a=V((s*(b.at(-2.55)[0]-.045),-2.55,1.315))
        c=V((s*(b.at(-2.17)[0]-.045),-2.17,1.315))
        beam(a,c,.072,.071,'cedar')
        p=(a+c)*.5
        v=(c-a).normalized()
        n=V((v.y*s,-v.x*s,0))
        b.sweep([[p+v*k+Z*z+n*d for k,z in [(-.182,-.015),(.182,-.015),(.182,-.307),(0,-.433),(-.182,-.307)]] for d in (0,.014)],'blue')
        for k in (-1,1):
            beam(p+v*k*.182-Z*.304,p-Z*.433,.018,.02,gold,.003)
        # Three conjoined crown points in the sloping plane of the flag.
        shape=[(-.111,.051),(-.055,-.009),(0,.092),(.055,-.009),(.111,.051),(.082,-.064),(-.082,-.064)]
        b.sweep([[p+v*k+Z*(z-.182)+n*d for k,z in shape] for d in (.016,.024)],gold)
        beam(p-v*.085-Z*.263+n*.022,p+v*.085-Z*.263+n*.022,.017,.016,gold,.002)
        for y0,y1 in [(-2.75,-1.11),(.6,2.08)]:
            points=[V((s*(w+.053),y,h-.105)) for y,w,h in b.stations if y0<=y<=y1]
            tube(points,.021,gold,6)
    beam((0,-2.78,.963),(0,-3.092,1.088),.208,.123,'blue',.023)
    beam((0,-2.764,.994),(0,-3.108,1.135),.225,.048,gold,.011)
    b.collar((0,-2.77,1.93),Z,.126,gold,.064,8)
    for z in (.998,1.546,1.857):
        b.collar((0,-2.754,z),Z,.116,bronze,.054,8)

def sail():
    # Preserve the canvas seams and hand-cut edges while lofting a taller swept canopy.
    b.canopy()
    for key in list(b.parts):
        if not key.startswith(('04 •','05 •')):continue
        batch=b.parts[key]
        def raise_frame(x,y,z):
            t=max(0,min(1,(z-.85)/.68))
            v=max(0,min(1,(y-1.31)/1.14))
            return x*(1+.10*t),y+t*(-.52+.59*v),z+t*(.34+.226*v-.096*sin(pi*v))
        batch.v=[raise_frame(*p) for p in batch.v]
    group('16 • Spar caps and stays')
    for s in (-1,1):
        beam((s*.851,1.06,.6),(s*.851,1.06,1.95),.071,.077,'oak')
        for z in (.67,1.863):b.collar((s*.851,1.06,z),Z,.062,gold,.052)
        cord([(s*.868,.825,1.91),(s*.897,.423,1.197),(s*.89,-.123,.58)],.018)
        for y,z in [(1.052,1.894),(2.523,2.464)]:
            b.collar((s*(.877 if y<2 else 1.086),y,z),X,.098,gold,.09)
        p=V((s*1.044,2.52,1.892))
        group('17 • Stern lanterns')
        rod(p+Z*.265,p+Z*.56,.016,iron,6)
        b.lathe(p,[(0,.081),(.033,.115),(.069,.109)],bronze,6)
        b.lathe(p,[(.241,.128),(.278,.139),(.352,.041)],iron,6)
        for j in range(6):
            v=V((cos(j*pi/3),sin(j*pi/3),0))
            rod(p+v*.096+Z*.054,p+v*.117+Z*.256,.012,iron,5)
        group('Lantern glass')
        b.lathe(p,[(.056,.091),(.249,.112)],b.glow,6)
        group('16 • Spar caps and stays')

def rig():
    b.lantern()
    b.gear()
    gallery()
    regalia()
    sail()

base_hull=b.build_hull
def royal_hull():
    # Inset lapstrakes in marine blue above the warm lower planking.
    original=b.strake
    def paint(side,k,wood):
        original(side,k,['dark','oak','cedar','blue','blue'][k])
    b.strake=paint
    base_hull()
    b.strake=original
b.build_hull=royal_hull
b.rig=rig
stage=b.staging
def studio():
    water=stage()
    cam=b.scene.camera
    cam.location=(11.25,-4.36,4.03)
    cam.rotation_euler=(V((0,0,1.02))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=59
    return water
b.staging=studio
if __name__=="__main__":
    b.deliver()
