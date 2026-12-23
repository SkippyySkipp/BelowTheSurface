"""Nautilus 04. Run with Blender 5.2 --background --factory-startup --python build.py
Design coordinates are Unity metres, Y up and +Z towards the entrance.
"""
import bpy as b
from math import *
from mathutils import Vector as V
from pathlib import Path
from collections import defaultdict
root=Path(__file__).resolve().parent
res=root.parents[1]/'Assets/BelowTheSurface/Resources/DiveBell'
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
def xyz(p):x,y,z=p;return V((-x,-z,y))
X,Y,Z=map(V,[(1,0,0),(0,1,0),(0,0,1)])
ivory,seam,rubber,steel,gold,orange,ink,glow,mint,red,glass,deck,blue=range(13)
teak,cedar,copper,cream,kelp,reef,trim,sub,search,display,lacquer,signal,marine,monitor=range(13,27)
palette=['F3E6C9','BDCFCC','192F41','7B9EAC','F7B751','E35629','091A27','FFF2BA','42FFEC','F43536','174B61','345368','258991',
         'A05B35','71432E','B7652F','FFE5A3','145062','206B74','FBDD91','68ECFF','DDFAFF','91E9DC','10354A','FFAA42','265F6C','0A202A']
names={ivory:'Weave',seam:'Weave',gold:'Brass',copper:'Brass',steel:'Brass',trim:'Brass',monitor:'Monitor',marine:'Timber',teak:'Timber',cedar:'Timber',
       glow:'Glow',mint:'Glow',red:'Glow',glass:'Glass',sub:'Keel',search:'Lens',display:'Glow',signal:'Glow'}
mats=[]
for i,c in enumerate(palette):
    m=b.data.materials.new(names.get(i,'Gear')+'_'+c)
    m.diffuse_color=tuple((v/255)**2.2 for v in bytes.fromhex(c))+(1,)
    m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color
    bs.inputs['Roughness'].default_value=.64 if i in (ivory,seam) else .22 if i==glass else .36
    if names.get(i)=='Brass':bs.inputs['Metallic'].default_value=.53
    if i==glass:
        bs.inputs['Alpha'].default_value=.09
    if i in (glow,mint,red,sub,search,display,signal):
        bs.inputs['Emission Color'].default_value=m.diffuse_color
        bs.inputs['Emission Strength'].default_value=2
    mats.append(m)
parts=defaultdict(lambda:([],[],[]))
part='Envelope'
def grid(rows,m,loop=False,reverse=False):
    unwrap(rows,m,loop,reverse,len(parts[part][0]))
    verts,faces,ids=parts[part];start=len(verts);w=len(rows[0])
    for row in rows:verts.extend(xyz(p) for p in row)
    for j in range(len(rows)-1):
        for i in range(w if loop else w-1):
            a=start+j*w+i;c=start+j*w+(i+1)%w
            face=(a,c,c+w,a+w)
            faces.append(face[::-1] if reverse else face);ids.append(m)
def steps(n):return [i/n for i in range(n+1)]
def unit(a):return X*sin(a)+Z*cos(a)
def disk(p,d,r,h,m,n=16):
    d=d.normalized();u=d.cross(X if abs(d.x)<.8 else Y).normalized();v=d.cross(u)
    ring=[u*cos(tau*i/n)+v*sin(tau*i/n) for i in range(n)]
    grid([[p+y*h*d+r*k*a for a in ring] for y,k in [(-.5,.002),(-.5,.92),(-.34,1),(.34,1),(.5,.92),(.5,.002)]],m,True)
def tube(points,r,m,n=7):
    rows=[];v=None
    for i,p in enumerate(points):
        d=(points[min(len(points)-1,i+1)]-points[max(i-1,0)]).normalized()
        u=d.cross(v if v is not None else X if abs(d.x)<.84 else Y).normalized()
        v=u.cross(d)
        rows.append([p+r*(u*cos(tau*j/n)+v*sin(tau*j/n)) for j in range(n)])
    grid(rows,m,True,True)
def box(p,w,h,l,m,a=0):
    u=unit(a+pi/2)*w*.5;v=unit(a)*l*.5
    corners=[-u-v,-u+v,u+v,u-v]
    grid([[p+Y*h*y+c*k for c in corners] for y,k in [(-.5,.001),(-.5,.93),(-.43,1),(.43,1),(.5,.93),(.5,.001)]],m,True)
def arc(radius,y,start=0,end=tau,n=64):return [unit(start+(end-start)*t)*radius+Y*y for t in steps(n)]
# Small panel fittings share a bevel section and no hidden base cap.
def stud(p,d,r,m,n=6):
    d=d.normalized();u=d.cross(X if abs(d.x)<.8 else Y).normalized();v=d.cross(u)
    ring=[u*cos(tau*i/n)+v*sin(tau*i/n) for i in range(n)]
    grid([[p+r*(d*y+k*a) for a in ring] for y,k in [(-.55,1),(.13,1),(.38,.78),(.38,.001)]],m,True)
def hoop(p,u,v,r,w,c,n=24):
    tube([p+(u*cos(t*tau)+v*sin(t*tau))*r for t in steps(n)],w,c,6)
def plate(p,u,v,w,h,depth,m,corner=.16):
    # Rounded marine casting in any local plane. Flat front/back, chamfered edges.
    d=u.cross(v).normalized()
    r=min(w,h)*corner
    outline=[u*(copysign(w/2-r,cos(a))+r*cos(a))+v*(copysign(h/2-r,sin(a))+r*sin(a))
             for k in range(4) for a in [pi*.5*(k+.001+.998*t) for t in steps(3)]]
    bevel=min(.012,.18*depth,r*.36)
    grid([[p+d*z+t*k for t in outline] for z,k in [(-depth/2,.001),(-depth/2,1),
         (depth/2-bevel,1),(depth/2,1-bevel*2/max(w,h)),(depth/2,.001)]],m,True)
def lath(a,b,w,h,c):
    u=unit(a+pi/2)
    tube([b-u*w/2,b+u*w/2],h,c,6)

# Inset instrument legends, drawn with planar strokes. No fonts or separate UI cameras.
letters={
 'A':'699F99','C':'788887','D':'E9999E','E':'F8E88F','F':'F8E888','G':'788B97',
 'H':'99F999','I':'722227','K':'9ACCA9','L':'88888F','M':'9FF999','N':'9DDBB9',
 'O':'699996','P':'E99E88','R':'E99EA9','S':'78611E','T':'F22222','U':'999996',
 'V':'999966','W':'999FF9','Y':'996222','B':'E9E99E','X':'996699',' ':'000000',
 '0':'699996','1':'262227','2':'69168F','3':'E1611E','4':'99F111','+':'022722','-':'000700'}
def label(p,u,v,text,k,c):
    for i,char in enumerate(text):
        for j,code in enumerate(letters[char]):
            bits=f'{int(code,16):04b}0'
            for x in range(4):
                if bits[x]=='0' or x and bits[x-1]=='1':continue
                width=bits.index('0',x)-x
                q=p+u*k*((i-len(text)*.5)*5+x+.5)+v*k*(2-j)
                grid([[q+u*k*s+v*k*t for s in (0,width)] for t in (0,1)],c)
# Use the same relief atlas as the fleet. Map the longitudinal coordinate of
# each loft along the grain, with padded islands for the 2K metal paint chips.
atlasUV=defaultdict(list)
def unwrap(rows,m,loop,reverse,start):
    w,h=len(rows[0]),len(rows)
    nu=w if loop else w-1
    coords=atlasUV[part]
    timber=m in (teak,cedar,marine)
    vertical=timber and sum((rows[j][0]-rows[j-1][0]).length for j in range(1,h)) > sum((rows[0][j]-rows[0][j-1]).length for j in range(1,w))
    # Align individual deck boards to the six sawn strips, randomizing ends.
    seed=(start*1.6180339)%1
    def point(i,j):
        x,y=i/nu,j/(h-1)
        if vertical:x,y=y,x
        if timber:
            if seed<.5:x=1-x
            row=5 if m==teak else 4 if m==marine else 0
            cover=.736+.259*seed if nu>=16 else .325+.218*seed
            return ((18+2012*(x*cover+(1-cover)*seed))/2048,(12+192*row+168*y)/2048)
        # Chips 3 and 4 supply brushed and stippled relief respectively.
        slot=3 if names.get(m)=='Brass' else 4
        if seed<.5:x=1-x
        return ((1044+256*(slot%4)+216*x)/2048,(1364+176*(slot//4)+136*y)/2048)
    for j in range(h-1):
        for i in range(nu):
            face=(point(i,j),point(i+1,j),point(i+1,j+1),point(i,j+1))
            coords.extend(face[::-1] if reverse else face)
# Sixteen inflated gores, eight load paths, four recessed observation ports.
R=4.5; floor=-1.3; lo=asin(floor/R);hi=asin(1.32/R);pitch=tau/16
ports=(3,6,10,13)
def skin(a,t,offset=0,soft=True):
    f=cos(a*8)**2
    bulge=(.04*f+.003*sin(43*t+5*sin(6*a))*f)*cos(t)**2 if soft else 0
    return (unit(a)*cos(t)+Y*sin(t))*(R+offset+bulge)
# Rolled coaming, curved laminated windows, painted ribs and embossed wave badges.
def band(a,b,lat,w,offset,c,n=10):
    grid([[skin(a+(b-a)*u,t,offset,False) for u in steps(n)] for t in (lat-w,lat+w)],c)
def ridge(a,bot,top,width,off,color,n=12):
    grid([[skin(a+s*width,t,off+z,False) for s,z in [(-1,-.055),(-.8,0),(.8,0),(1,-.055)]]
        for t in [bot+(top-bot)*v for v in steps(n)]],color)
def rim(i,a):
    global part
    part='Window'+str(ports.index(i))
    grid([[skin(a+pitch*(u-.5),lo+(hi-lo)*v,-.015,False) for u in steps(10)] for v in steps(12)],glass)
    part='Envelope'
    def surround(f,off):
        return [skin(a+.201*f*copysign(abs(cos(tau*t))**.58,cos(tau*t)),.306*f*copysign(abs(sin(tau*t))**.58,sin(tau*t)),off,False) for t in steps(48)]
    for side in (-1,1):
        def ring(f,d):return surround(f,side*d-(.08 if side<0 else 0))
        # Pressure flange, standing lip, brass keeper, inner gasket.
        for c,section in [(ink,[(1.17,.01),(1.115,.119),(.81,.13),(.80,.008)]),
                          (copper,[(1.12,.105),(1.08,.161),(.845,.17),(.837,.12)]),
                          (gold,[(1.075,.164),(1.042,.193),(.898,.199),(.862,.17)]),
                          (trim,[(.90,.20),(.886,.185)]),(kelp,[(1.035,.196),(.955,.20)])]:
            grid([ring(*k) for k in section],c)
        for p in ring(.993,.209)[::3]:stud(p,p.normalized()*side,.036,trim)
        tube(ring(.82,.088),.037,rubber)
        for t in (-1,1):
            p=unit(a)*(4.27+side*.156)+Y*t*1.33
            plate(p,unit(a+pi/2)*side,Y,.52,.137,.09,rubber)
            lath(a,p+unit(a)*side*.052,.322,.022,mint)
    # Inset corner plates fill the square cutout outside the curved seal.
    for side in (-1,1):
        outer=[skin(a+.201*cos(t*tau)/max(abs(cos(t*tau)),abs(sin(t*tau))),
                    .306*sin(t*tau)/max(abs(cos(t*tau)),abs(sin(t*tau))),side*.033,False) for t in steps(48)]
        grid([surround(.939,side*.044),outer],rubber)
for i in range(16):
    a=i*pitch;L=a-pitch*.5;H=L+pitch
    for j,(bot,top,n) in enumerate([(-pi/2+.002,lo,10),(lo,hi,6),(hi,pi/2-.002,15)]):
        if j==1 and (i==0 or i in ports):continue
        for offset in [0,-.108]:
            material=([lacquer,reef,ivory] if offset==0 else [deck,kelp,ivory])[j]
            grid([[skin(L+pitch*u,bot+(top-bot)*v,offset) for u in steps(8)] for v in steps(n)],material,False,offset<0)
        part='Collision'
        for rev in [True,False]:
            grid([[skin(L+pitch*u,bot+(top-bot)*v,-.065,False) for u in steps(2)] for v in steps(3)],ink,False,rev)
        part='Envelope'
    for t0,t1 in [(-1.33,lo-.049),(hi+.04,1.28)]+([] if i in (0,1) else [(lo,hi)]):
        ridge(L,t0,t1,.019,.053,rubber)
        ridge(L,t0,t1,.007,.062,gold if i%2==0 else steel)
    if i in ports:rim(i,a)
    elif i:
        # Replace bare walls with courses of blue oak. Inset both skins
        # between the structural ribs and leave a caulked seam at each joint.
        for side in (-1,1):
            for row in range(7):
                bottom=lo+row*(hi-lo)/7
                height=(hi-lo)/7
                grid([[skin(L+.004+(pitch-.008)*u,bottom+height*v,
                    (.056 if side==1 else -.121)+side*rise,False) for u in steps(10)]
                    for v,rise in ((.009,-.019),(.061,.0),(.5,.003),(.946,0),(.987,-.019))],marine,False,side<0)
                for sign in (-1,1):
                    pos=skin(a+sign*.166,bottom+.5*height,.061 if side>0 else -.126,False)
                    stud(pos,side*unit(a),.022,copper,6)
    if i:
        for lat in (lo-.042,hi+.042):
            band(L,H,lat,.053,.076,ink)
            band(L,H,lat,.035,.089,copper)
            band(L,H,lat,.025,.106,gold)
            band(L,H,lat+.015,.006,.112,trim)
            for c in (-.115,.115):
                stud(skin(a+c,lat,.113,False),unit(a),.044,rubber)
        # Recessed lower safety rail and lamp rail.
        band(L,H,-.465,.045,.057,kelp)
        band(L+.028,H-.028,-.466,.011,.073,sub)
        if i not in ports:
            band(L+.019,H-.019,-.252,.015,.088,steel)
            if i in (4,8,12):
                # Engraved maker's badge sits below the raised wave motif.
                d=unit(a);u=unit(a+pi/2)
                plate(d*4.534-Y*.849,u,Y,1.077,.247,.116,gold)
                plate(d*4.602-Y*.849,u,Y,1.027,.205,.043,ink)
                label(d*4.631-Y*.846,-u,Y,'NAUTILUS',.020,trim)
                # Compass medallion with two enamelled wave strokes.
                q=unit(a)*4.58; u=unit(a+pi/2)
                for z,r,c in [(0,.572,ink),(.045,.51,gold),(.078,.435,lacquer)]:
                    disk(q+unit(a)*z,unit(a),r,.054,c,32)
                for y in (-.07,.092):
                    grid([[q+unit(a)*.114+u*(t-.5)*.684+Y*(y+.062*sin(tau*t)+s*.044*sin(pi*t)**.55) for t in steps(16)] for s in (-1,1)],trim)
                for k in range(8):
                    stud(q+unit(a)*.081+(u*cos(k*pi/4)+Y*sin(k*pi/4))*.478,unit(a),.025,copper)
            else:
                p=unit(a)*4.611+Y*.32;u=unit(a+pi/2)
                plate(p,u,Y,.83,.6,.077,lacquer)
                for j in range(4):
                    box(p+Y*(.177-.116*j)+unit(a)*.055,.63,.057,.09,steel,a)
                for side in (-1,1):
                    tube([skin(a+side*.127,lo+(hi-lo)*t,.091,False) for t in steps(10)],.043,copper)
            # Wainscot, interior cable chase and toe lighting.
            for lat,w,c in [(-.211,.046,cedar),(-.259,.013,gold),(.251,.035,teak),(.292,.009,trim)]:
                band(L,H,lat,w,-.14,c)
            band(L+.037,H-.037,-.244,.005,-.153,glow)
    # Stitched radial canvas seams under the paintwork.
    for t in range(15):
        lat=.46+t*.0495
        for s in (-1,1):
            ridge(L+s*.027,lat,lat+.029,.0022,.045,copper,1)
    if i%2==0:
        p=skin(L,.78,.082)
        disk(p,unit(L)+Y,.237,.15,rubber)
        disk(p+unit(L)*.065+Y*.065,unit(L)+Y,.171,.11,gold)
        part='Rig'
        tube([p,Y*7.55+unit(L)*.117],.039,rubber,8)
        for t in (.038,.941):disk(p.lerp(Y*7.55,t),Y*7.55-p,.069,.249,gold,12)
        part='Envelope'
    if i%2:
        p=skin(a,-.81,.079);d=(unit(a)-Y).normalized()
        for r,z,m in [(.32,0,rubber),(.267,.092,gold),(.216,.157,ink),(.174,.194,sub)]:
            disk(p+d*z,d,r,.087,m,16)
        p=skin(a,.615,-.2);d=(unit(a)+Y*.52).normalized()
        for r,z,m in [(.261,0,ink),(.215,.056,gold),(.176,.092,glow)]:
            disk(p-d*z,d,r,.072,m,16)
    else:
        band(L+.04,H-.04,.433,.016,.075,orange)
    if i not in (0,1):
        tube([skin(L,lo+(hi-lo)*t,-.185,False) for t in steps(10)],.067,teak)
for y,r,h,m in [(4.30,1.65,.16,rubber),(4.41,1.55,.13,gold),(4.52,1.34,.19,kelp),(4.65,1,.13,copper),
                (4.74,.91,.098,deck),(-4.41,1.29,.2,rubber),(-4.53,1.16,.09,gold),(-4.61,1.01,.13,kelp),
                (-4.71,.74,.112,ink),(-4.78,.598,.098,sub)]:
    disk(Y*y,Y,r,h,m,40)
# Successive fits. Each group has its own root so pumps, tackle and optics
# can be purchased in a different order to the pressure frames.
part='Belt'
for i in range(16):
    a=pitch*i
    for lat in (.495,-.56):
        if i==0 and lat<0:continue
        band(a-.19,a+.19,lat,.052,.104,rubber)
        band(a-.188,a+.188,lat,.041,.125,kelp)
        band(a-.186,a+.186,lat+.021,.007,.133,trim)
        for side in (-1,1):
            q=skin(a+.143*side,lat,.14,False)
            stud(q,q.normalized(),.054,gold)
    if i%2==0:
        for lat in (.69,-.69):
            ridge(a-pitch/2,lat-.158,lat+.158,.048,.125,copper)
            ridge(a-pitch/2,lat-.158,lat+.158,.021,.135,gold)
for y,r in [(3.42,2.68),(-3.47,2.63)]:
    tube(arc(r,y),.11,kelp,10)
    tube(arc(r+.082,y),.045,gold,8)
part='Ballast'
for i in (2,5,7,9,11,14):
    a=i*pitch;n=unit(a);u=unit(a+pi/2)
    # Twin valved accumulator flasks, sunk into cast cradles between ports.
    for side in (-1,1):
        p=n*4.65+u*.266*side
        disk(p,Y,.212,2.48,kelp)
        for y,r,h,c in [(0,.231,1.51,lacquer),(-1.15,.226,.135,copper),(1.15,.226,.135,copper),
                      (1.276,.104,.13,gold),(-.73,.244,.095,gold),(.73,.244,.095,gold)]:
            disk(p+Y*y,Y,r,h,c,12)
        box(p+n*.226,.048,1.21,.032,mint,a)
        tube([p+Y*1.33,p+Y*1.498,p+Y*1.61-n*.137,p+Y*1.61-n*.51],.051,copper)
    for y in (-.73,.73):
        plate(n*4.54+Y*y,u,Y,1.23,.17,.232,rubber)
        for s in (-1,1):stud(n*4.667+Y*y+u*s*.541,n,.054,gold)
part='Crown'
for i in range(8):
    a=i*pi/4-pitch/2
    # Angled shell plates divided by a raised bronze keel.
    for side in (-1,1):
        for k in (-1,1):
            b1=.63 if side>0 else .655
            grid([[skin(a+k*(.018+u*(.19+.149*sin(v*pi))),side*(b1+v*.648),.091,False) for u in steps(5)]
                  for v in steps(8)],reef if k==-1 else kelp)
        ridge(a,min(side*.53,side*1.31),max(side*.53,side*1.31),.052,.186,copper)
        ridge(a,min(side*.53,side*1.31),max(side*.53,side*1.31),.031,.196,gold)
        tube([skin(a+.098*sin(pi*t),side*(.64+.534*t),.121,False) for t in steps(9)],.027,mint)
    # Arched external crash guards bridge the shoulder and belly rings.
    if i in (0,1,4,5,6):continue
    path=[skin(a,-.48+.96*t,.088+.39*sin(t*pi),False) for t in steps(14)]
    tube(path,.106,rubber,9)
    tube([p+unit(a)*.077 for p in path],.047,gold)
for y,r in ((4.3,1.78),(-4.29,1.72)):
    tube(arc(r,y),.096,gold)
    for j in range(8):
        q=unit(pi*j/4)*r+Y*y
        disk(q,Y,.149,.246,lacquer,12)
        stud(q+Y*copysign(.11,y),Y*copysign(1,y),.102,trim)
for level in range(1,4):
    part='Reel'+str(level)
    y=5.91+level*.393
    for rad,dy,h,c in [(.318,0,.337,kelp),(.394,.127,.078,gold),(.395,-.127,.078,gold),(.337,0,.094,mint)]:
        disk(Y*(y+dy),Y,rad,h,c,20)
    part='Pump'+str(level)
    for s in (-1,1):
        a=pi+s*(.35+.31*(level-1));p=skin(a,-.997,.112,False);d=p.normalized()
        for r,z,c in [(.365,0,lacquer),(.292,.13,copper),(.23,.22,gold),(.19,.28,ink),(.131,.32,mint)]:
            disk(p+d*z,d,r,.143,c,12)
    part='Optic'+str(level)
    if level<3:
        r,y=(2.16,-4.034) if level==1 else (3.52,-2.98)
        tube(arc(r,y),.137,ink,8)
        tube(arc(r+.067,y-.061),.083,sub,8)
        for j in range(8):
            a=j*pi/4
            disk(unit(a)*r+Y*y,unit(a+pi/2),.194,.125,gold,10)
    else:
        for i in range(4):
            a=pi/4+i*pi/2;n=unit(a)
            p=n*4.39+Y*2.24
            tube([p-n*.416-Y*.215,p-n*.24-Y*.18,p-n*.082,p],.141,copper,10)
            disk(p-n*.346-Y*.146,n+Y*.42,.277,.184,ink)
            disk(p-n*.321-Y*.09,n+Y*.42,.236,.128,gold)
# The centre spindle anchors the additional lift drums.
part='Rig'
disk(Y*6.06,Y,.128,2.87,steel,16)
for y,r,h,m in [(7.45,.431,.16,rubber),(7.58,.337,.21,orange),(7.75,.213,.19,steel),(7.88,.229,.09,gold)]:disk(Y*y,Y,r,h,m)
part='Interior'
disk(Y*(floor-.087),Y,4.31,.139,ink,80)
# Plank ends follow the curved hull. A compass rose marks the clear turning circle.
for j in range(-16,17):
    z=j*.259
    half=sqrt(max(.01,4.265**2-z*z))
    grid([[V((sqrt(4.29**2-(z+dz)**2)*x,floor-.003,z+dz)) for x in [2*t-1 for t in steps(24)]]
          for dz in [-.1275+.255*t for t in steps(3)]],cedar if j%3==0 else teak,False,True)
    if half>1:
        for s in (-1,1):stud(V(((half-.31)*s,floor,z)),Y,.015,ink)
for r,c,w in [(1.28,copper,.036),(1.22,gold,.018),(1,trim,.012),(3.9,copper,.053),(3.8,glow,.013)]:
    tube(arc(r,floor),w,c)
disk(Y*(floor-.002),Y,1.237,.014,kelp,48)
for i in range(16):
    a=i*pi/8; u=unit(a+pi/2);n=unit(a)
    p=Y*(floor+.009)
    for side in (-1,1):
        grid([[p+n*.19,p+n*.243+u*.099*side],
              [p+n*(1.134 if i%4==0 else .769 if i%2==0 else .493),p+n*(1.134 if i%4==0 else .769 if i%2==0 else .493)+u*.001*side]],gold if side==1 else copper)
disk(Y*(floor+.014),Y,.218,.02,trim)
for h,r,m in [(3.82,1.96,kelp),(3.72,1.817,gold),(3.658,1.735,rubber),(3.601,1.41,teak),
              (3.54,.892,copper),(3.47,.761,kelp),(3.405,.563,glow)]:
    disk(Y*h,Y,r,.119,m,48)
for r,c,w in [(1.57,glow,.089),(1.379,gold,.043),(.71,trim,.032),(.53,gold,.036)]:
    tube(arc(r,3.57 if r>1 else 3.38),w,c)
for i in range(16):
    a=(i+.5)*pitch;p=unit(a)
    tube([skin(a,.265+.907*v,-.244,False) for v in steps(12)],.081,teak,8)
    tube([skin(a,.289+.864*v,-.319,False) for v in steps(12)],.023,gold,6)
    q=skin(a,.416,-.308,False)
    disk(q,p+Y*.415,.12,.113,rubber,10)
    stud(q-p*.059,-p,.076,gold)
for i in range(8):
    a=i*pi/4
    for s in (-1,1):
        d=unit(a+s*.378)
        tube([d*3.593+Y*2.143,d*3.811+Y*2.237],.052,copper)
        disk(d*3.611+Y*2.15,d+Y*.36,.105,.159,gold,12)
    tube(arc(3.611,2.15,a-.378,a+.378,12),.064,kelp)
    tube(arc(3.581,2.11,a-.337,a+.337,12),.029,glow)
# Vestibule, lined arch and a double-ended zip.
part='Vestibule'
def arch(z,r):
    return [V((-r,floor+1.47*t,z)) for t in steps(12)[:-1]]+[V((-cos(a)*r,.17+r*sin(a),z)) for a in [pi*t for t in steps(32)]]+[V((r,.17-1.47*t,z)) for t in steps(12)[1:]]
for h in [1.28,1.14]:
    grid([arch(4.12+3.19*t,h+.041*sin(5*pi*t)**2) for t in steps(40)],ivory)
for t in steps(5):
    z=4.17+t*3.1
    tube(arch(z,1.297),.065,rubber if t in (0,1,.4) else seam)
    tube(arch(z,1.126),.029,orange if t in (0,1) else seam)
box(V((0,floor-.08,5.65)),2.5,.16,3.42,deck)
for side in [-1,1]:
    for k in range(13):
        box(V((.89*side,floor+.004,4.56+.19*k)),.265,.015,.062,rubber)
    for k in range(8):
        box(V((side*1.116,-1.09+.246*k,5.81)),.04,.154,.095,gold if k<6 else orange)
    for z in [4.88,6.69]:
        tube([V((side*x,y,z)) for x,y in [(1.139,-.65),(.992,-.59),(.992,-.081),(1.139,-.02)]],.039,orange)
        for y in [-1.08,-.935]:disk(V((side*1.119,y,z)),X,.071,.067,steel,10)
    box(V((side*1.113,-.355,5.38)),.092,.58,.46,ink)
    for j in range(3):disk(V((side*1.054,-.48,5.23+.141*j)),X,.047,.047,[red,gold,mint][j])
    disk(V((side*1.05,-.234,5.38)),X,.131,.035,ivory)
    tube([V((side*1.025,-.234,5.38)),V((side*1.025,-.164,5.322))],.012,red)
for side,z in [('Inner',4.25),('Outer',7.24)]:
    grid([arch(z,r) for r in [.84,1.34]],orange)
    tube(arch(z,.886),.077,rubber)
    tube(arch(z,1.255),.09,rubber)
    for dz in [-.077,.077]:
        tube(arch(z+dz,.876),.018,steel)
        for j,p in enumerate(arch(z+dz,.896)):
            box(p,.044,.045,.028,gold if j%4==0 else ivory)
        box(V((0,1.265,z+dz)),.58,.144,.098,ink)
        box(V((0,1.267,z+dz*1.55)),.44,.075,.044,glow)
    if side=='Inner':
        for sign in (-1,1):
            box(V((sign*1.026,-.06,4.26)),.39,2.59,.32,seam)
        box(V((0,1.245,4.291)),1.86,.44,.41,seam)
    part=side+'Zip'
    for i in range(24):
        grid([[V((.862*x,floor+t*(1.47+.862*sqrt(max(0,1-x*x))),z+.012*cos(t*6*pi))) for x in [2*u-1 for u in steps(24)]] for t in (i/24,(i+1)/24)],orange if i in (3,4,16,17) else ivory)
    for sign in (-1,1):
        for j in (0,1,2):
            box(V(((j-1)*.183,-.42-.105*abs(j-1),z+sign*.021)),.156,.084,.035,rubber)
    part=side+'Pull'
    for sign in (-1,1):
        p=Z*.091*sign
        box(p,.102,.13,.08,rubber)
        tube([p+X*(sin(u*tau)*.052)+Y*(cos(u*tau)*.105-.123)+Z*.047*sign for u in steps(16)],.018,gold)
    part='Vestibule'
# Brass threshold, exposed compression bands and a lit brow over the outer hatch.
for z in (4.57,5.81,7.07):
    tube(arch(z,1.34),.083,kelp)
    tube(arch(z,1.385),.05,gold)
for s in (-1,1):
    for y in (-1.12,.071):
        tube([V((s*1.347,y,z)) for z in (4.14,7.39)],.091,ink)
        tube([V((s*1.401,y,z)) for z in (4.22,7.29)],.038,copper)
    for z in (4.85,6.67):
        plate(V((s*1.311,-.55,z)),Z,Y,.756,.59,.084,kelp)
        for y in (-.41,-.54,-.67):
            box(V((s*1.368,y,z)),.047,.066,.53,gold)
    box(V((s*.629,floor+.013,5.725)),.042,.028,3.056,trim)
    tube([V((s*.624,1.049,z)) for z in (4.54,6.94)],.053,rubber)
    tube([V((s*.616,1.011,z)) for z in (4.65,6.83)],.03,glow)
    for y in (-.88,-.555,-.23,.095):
        stud(V((s*1.108,y,7.276)),Z,.046,trim)
for z in (4.25,7.24):
    tube(arch(z+(.084 if z>6 else -.084),1.238),.044,gold)
    tube(arch(z+(.097 if z>6 else -.097),.983),.019,mint)
plate(V((0,1.607,7.243)),X,Y,1.427,.371,.167,gold)
plate(V((0,1.61,7.333)),X,Y,1.348,.314,.067,lacquer)
label(V((0,1.61,7.37)),-X,Y,'AIRLOCK',.029,glow)
for s in (-1,1):
    stud(V((.586*s,1.611,7.371)),Z,.038,gold)
# Instrument cabinets. Front faces look inward, parallel to the station aim planes.
part='Interior'
for i,(a,color,title) in enumerate([(1.73,orange,'MARKET'),(2.89,kelp,'LIGHTS'),(-1.73,gold,'STORAGE'),(-.63,blue,'GEAR')]):
    n=unit(a);u=unit(a+pi/2);p=n*3.51
    def at(x,y,z):return p+u*x+Y*y+n*z
    def B(x,y,z,w,h,d,m):box(at(x,y,z),w,h,d,m,a)
    def P(x,y,z,w,h,d,m):plate(at(x,y,z),-u,Y,w,h,d,m)
    def front(x,y,z,r,m):stud(at(x,y,z),-n,r,m,10)
    B(0,-.796,0,1.24,1.006,.734,rubber)
    P(0,-.78,-.362,1.154,.861,.06,color)
    P(0,-.773,-.398,.81,.622,.047,lacquer)
    for s in (-1,1):
        B(s*.529,-.806,-.413,.07,.914,.074,copper)
        for y in (-.435,-1.159):front(s*.529,y,-.46,.045,gold)
        B(s*.55,-1.24,0,.167,.118,.83,ink)
        B(s*.62,-.788,-.073,.072,.843,.377,teak)
        tube([at(s*.471,-.42,.33),at(s*.471,.53,.33),at(s*.471,.7,.257)],.038,copper)
    for j in range(5):B(0,-.958+.069*j,-.437,.592,.029,.044,steel)
    B(0,-.287,0,1.43,.129,.948,teak)
    B(0,-.314,-.469,1.386,.036,.034,gold)
    for side in (-1,1):B(side*.669,-.28,0,.059,.161,.95,copper)
    P(0,.239,.217,1.307,.984,.234,ink)
    P(0,.242,.094,1.271,.936,.077,color)
    P(0,.244,.039,1.177,.856,.072,rubber)
    P(0,.247,.004,1.059,.699,.032,monitor if i in (0,3) else ink)
    P(0,.777,.17,.993,.201,.149,copper)
    P(0,.777,.072,.963,.161,.061,lacquer)
    label(at(0,.778,.036),u,Y,title,.018,glow)
    for s in (-1,1):
        for y in (-.114,.588):front(s*.561,y,-.004,.028,trim)
        tube([at(s*.603,-.15,.229),at(s*.691,.011,.24),at(s*.691,.411,.24),at(s*.602,.495,.24)],.026,gold)
    if i in (0,3):
        for x in (-.489,.489):
            for y in (-.063,.556):
                B(x,y,-.021,.05,.008,.009,mint)
                B(x+copysign(.024,x),y-copysign(.017,y),-.021,.008,.036,.009,mint)
        # Chartplotter with concentric range marks, returns and a bar graph.
        q=at(-.237,.242,-.023)
        for r in (.086,.169,.261):
            hoop(q,u,Y,r,.005,blue,32)
        for v in (u,Y):tube([q-v*.256,q+v*.256],.0037,reef,5)
        for k in range(16):
            d=u*cos(k*pi/8)+Y*sin(k*pi/8)
            tube([q+d*.238,q+d*.258],.004,display,4)
        for x,y in [(-.141,.061),(.121,.146),(.029,-.065),(.088,.132),(-.141,-.151)]:front(x-.237,.242+y,-.034,.014,mint)
        tube([q-n*.012,q-n*.012+Y*.214+u*(.131 if i==3 else -.131)],.005,mint)
        label(at(.245,.488,-.022),u,Y,'DIVE' if i==3 else 'FISH',.017,display)
        for j in range(8):
            h=.063+.173*(.5+.5*sin(.94*j+i))
            B(.086+j*.048,.071+h/2,-.024,.027,h,.009,display if j!=4 else signal)
        for j in range(3):B(.131+j*.125,-.02,-.022,.09,.019,.008,display if j<2 else signal)
        B(-.121,-.208,-.207,.892,.064,.367,ink)
        for k in range(11):
            for j in range(4):
                B(-.502+.076*k,-.17,-.329+.077*j,.065,.026,.057,
                  signal if k==10 and j==0 else blue if j==3 else steel if (j+k)%3 else seam)
        for r,y,c in [(.127,-.208,rubber),(.101,-.162,gold),(.076,-.123,kelp)]:
            disk(at(.473,y,-.232),Y,r,.056,c)
        B(.48,-.092,-.268,.016,.01,.061,mint)
    elif i==1:
        # Main breaker, indexed pressure gauge, four independently lit telltales.
        for x in (-.239,.239):
            q=at(x,.37,-.061)
            for z,r,c in [(0,.179,gold),(.029,.15,ink),(.046,.131,cream)]:disk(q-n*z,n,r,.038,c,24)
            for k in range(11):
                d=u*sin((k-5)*.369)+Y*cos((k-5)*.369)
                tube([q+d*.091-n*.07,q+d*.12-n*.07],.006,rubber if k<9 else orange,4)
            tube([q-n*.081,q-n*.081+u*copysign(.07,x)+Y*.072],.008,orange,5)
            front(x,.37,-.148,.021,ink)
        for k in range(4):
            x=(k-1.5)*.239
            disk(at(x,.087,-.061),n,.082,.132,gold,12)
            front(x,.087,-.127,.063,rubber)
            # Separated by circuit so the four indicators track live beam modes.
            part='Relay'+str(k)
            front(x,.087,-.149,.042,mint)
            part='Interior'
            B(x,-.17,-.239,.152,.078,.257,ink)
            tube([at(x,-.141,-.252),at(x,-.023,-.309)],.021,steel)
            disk(at(x,-.023,-.309),u,.041,.128,orange if k==0 else gold,10)
    else:
        P(0,.242,-.012,1.03,.671,.092,teak)
        for y in (.047,.239,.431):
            P(0,y,-.069,.947,.161,.051,cedar)
            for end in (-1,1):B(end*.168,y,-.124,.037,.059,.092,copper)
            B(0,y,-.163,.375,.054,.032,gold)
            for x in (-.401,.401):front(x,y,-.099,.026,trim)
        B(0,-.139,-.245,.835,.182,.351,kelp)
        for x in (-.31,.31):B(x,-.139,-.245,.067,.211,.376,gold)
        B(0,-.124,-.43,.131,.124,.049,copper)
        front(0,-.127,-.46,.029,ink)
# Canvas recovery berth with piped bolster, brass rails and cardiograph.
a=-2.94;n=unit(a);u=unit(a+pi/2);p=n*3.21
for h,w,l,d,m in [(-.95,.895,1.98,.68,marine),(-.575,1.03,2.15,.177,rubber),(-.457,1,2.12,.166,ivory),(-.35,.973,1.54,.115,blue)]:
    plate(p+Y*h,u,-n,w,l,d,m,.115)
for i in (-1,1):
    for z in (-.756,.754):
        box(p+u*(i*.436)+n*z-Y*.925,.071,.625,.087,copper,a)
        for y in (-1.146,-.756):
            stud(p+u*(i*.475)+n*z+Y*y,u*i,.03,gold)
for z in (-.895,-.781,.389):
    box(p+n*z-Y*.286,.959,.021,.038,trim,a)
for s in (-1,1):
    tube([p+u*s*.488+n*z+Y*y for y,z in [(-.58,.36),(-.15,.36),(-.091,.289),(-.091,-.71),(-.15,-.78),(-.58,-.78)]],.032,gold)
    for z in (-.78,.36):disk(p+u*s*.488+n*z-Y*.374,Y,.048,.1,rubber)
for i in range(2):box(p-Y*.282,.354 if i else .119,.022,.119 if i else .354,ivory,a)
plate(p+n*.744-Y*.263,u,-n,.832,.433,.241,ivory,.29)
# End-mounted monitor stays within the berth footprint.
q=p+Y*.182+n*.864
for w,h,z,d,c in [(.956,.586,0,.18,teak),(.906,.531,-.093,.078,gold),(.873,.49,-.141,.041,monitor)]:
    plate(q+n*z,-u,Y,w,h,d,c)
for x in (-.35,.35):tube([p+u*x+n*.894-Y*.441,p+u*x+n*.894],.044,copper)
label(q-n*.171+Y*.149,u,Y,'MED BAY',.014,display)
tube([q+u*x+Y*y-n*.173 for x,y in [(-.376,-.051),(-.26,-.051),(-.206,.009),(-.159,-.051),(-.056,-.051),(-.027,-.129),
       (0,.078),(.048,-.176),(.071,-.051),(.162,-.051),(.214,.002),(.26,-.051),(.36,-.051)]],.009,mint,5)
# Bottle rack, pressure regulators, hoses and individual brass isolation wheels.
for i in range(3):
    a=.52+.103*i;n=unit(a);u=unit(a+pi/2);q=n*3.83
    disk(q-Y*.67,Y,.162,1.22,[orange,ivory,blue][i])
    for h in (-1.158,-.286):
        disk(q+Y*h,Y,.175,.076,rubber)
        box(q+Y*h-n*.165,.079,.113,.056,gold,a)
    disk(q,Y,.052,.231,gold)
    hoop(q+Y*.115,u,n,.103,.022,orange)
    tube([q+Y*.115-u*.095,q+Y*.115+u*.095],.015,gold)
    tube([q+Y*.066,q+Y*.188+n*.203,q-Y*.606+n*.206],.024,rubber)
    disk(q-n*.057,n,.084,.085,copper)
    disk(q-n*.111,n,.065,.029,ivory)
    tube([q-n*.13,q-n*.13+u*.04+Y*.018],.007,ink)
for side in (-1,1):
    p=V((side*1.55,-.39,4.36))
    disk(p-Z*.2,Z,.197,.47,kelp)
    disk(p,Z,.221,.28,rubber);disk(p+Z*.154,Z,.168,.121,gold)
    disk(p+Z*.213,Z,.11,.025,ink)
    hoop(p+Z*.249,X,Y,.09,.022,mint if side<0 else signal)
    # Stand off from the curved oak wall, alongside the vestibule hoops.
    q=p+Z*.097+Y*.322+X*(side*.141)
    for s in (-1,1):
        tube([q+X*(s*.167),q+X*(s*.167)-Z*.388],.026,copper)
    plate(q,X,Y,.536,.214,.107,gold)
    plate(q+Z*.052,X,Y,.496,.172,.024,ink)
    label(q+Z*.069,-X,Y,'HOSE' if side<0 else 'LINE',.018,display if side<0 else signal)
    for s in (-1,1):stud(q+Z*.068+X*(s*.218),Z,.017,trim)

# Compression sleeve and four-corner cradle. Released when the bag inflates.
part='Sleeve'
def pack(a,t,offset=0):
    w=(1.17+.12*cos(t*pi*.5)+.022*sin(4*t*pi+sin(9*a))+.018*cos(18*a)+offset)
    return unit(a)*w+Y*(.56*t)
grid([[pack(tau*u,2*t-1) for u in steps(80)] for t in steps(28)],ivory)
for sign in (-1,1):
    disk(Y*(.565*sign),Y,1.19,.055,rubber,56)
    disk(Y*(.598*sign),Y,1.06,.032,steel,56)
    disk(Y*(.616*sign),Y,.61,.026,ink,32)
    for rad in (.49,.85):tube(arc(rad,.63*sign),.025,gold)
    for i in range(12):disk(unit(i*tau/12)*.99+Y*(.627*sign),Y,.038,.032,ink,6)
    grid([[pack(tau*u,sign*t,.031) for u in steps(80)] for t in (.58,.81)],orange)
for i in range(8):
    a=tau*i/8
    grid([[pack(a+x,2*t-1,.055) for x in (-.061,0,.061)] for t in steps(24)],rubber)
    box(unit(a)*1.344,.213,.245,.078,steel,a)
    box(unit(a)*1.395,.146,.171,.048,rubber,a)
    box(unit(a)*1.421,.109,.041,.02,gold,a)
    for s in (-1,1):stud(unit(a)*1.424+Y*(s*.061),unit(a),.015,trim)
part='Mount'
for y,h,r,m in [(0,.115,.397,rubber),(-.071,.106,.29,steel),(-.141,.061,.25,orange),(-.21,.104,.153,rubber),(-.29,.067,.196,gold),(-.339,.06,.123,ink)]:
    disk(Y*y,Y,r,h,m,24)
for i in range(8):disk(unit(i*tau/8)*.344-Y*.063,Y,.037,.046,steel,6)
# The search heads pivot on the centres of their spherical bearings.
part='Projector'
for z,r,h,m in [(-.195,.286,.474,kelp),(-.415,.251,.079,rubber),(-.461,.176,.062,steel),
                (.06,.324,.112,ink),(.142,.329,.081,gold),(.19,.293,.069,copper),(.225,.264,.061,ink),
                (.261,.216,.035,search)]:
    disk(Z*z,Z,r,h,m,24)
for r in (.085,.181):
    hoop(Z*.278,X,Y,r,.007,steel)
for s in (-1,1):
    tube([X*(s*.173)+Y*y+Z*.283 for y in (-.157,0,.157)],.013,gold)
for z in (-.312,-.244,-.176):
    disk(Z*z,Z,.306,.034,steel,20)
for i in range(8):
    v=X*cos(i*pi/4)+Y*sin(i*pi/4)
    stud(Z*.216+v*.278,Z,.019,trim)
for sign in (-1,1):
    disk(X*(sign*.307),X,.107,.098,rubber)
    stud(X*(sign*.366),X*sign,.079,gold)
plate(Y*.318-Z*.016,X,-Z,.584,.74,.057,kelp)
# Keep Unity object names stable and map a repeating metric weave.
objects=[]
for name,(vertices,faces,ids) in parts.items():
    mesh=b.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    obj=b.data.objects.new('GEO-'+name,mesh)
    scene.collection.objects.link(obj);objects.append(obj)
    slots=sorted(set(ids))
    for k in slots:mesh.materials.append(mats[k])
    uv=mesh.uv_layers.new()
    for face,m in zip(mesh.polygons,ids):
        face.material_index=slots.index(m)
        face.use_smooth=m in (ivory,seam,glass) or (name=="Envelope" and m in (reef,lacquer,kelp))
    for item,t in zip(uv.data,atlasUV[name]):item.uv=t
    assert len(uv.data)==len(atlasUV[name])
    if name in ('Collision','Sleeve','Mount','Projector'):obj.hide_render=True
    print(name,len(faces))
b.ops.object.select_all(action='SELECT')
collision=b.data.objects['GEO-Collision']
collision.select_set(False)
# Short-range contact shadows on moving parts, like ArtSource/Fleet/finish.py.
# Ignore optional modules when shading the base to avoid ghost shadows at Mk I.
import bmesh
from mathutils.bvhtree import BVHTree
vertices,facets=[],[]
for ob in objects:
    if ob.name[4:] not in ('Envelope','Interior','Vestibule','Rig'):continue
    offset=len(vertices)
    vertices.extend(v.co.copy() for v in ob.data.vertices)
    facets.extend([offset+i for i in f.vertices] for f in ob.data.polygons)
tree=BVHTree.FromPolygons(vertices,facets)
fan=[(cos(i*2.39996)*sqrt((i+.5)/10),sin(i*2.39996)*sqrt((i+.5)/10),sqrt(1-(i+.5)/10)) for i in range(10)]
def occlude(mesh):
    # Smooth rolled metal and turned fittings but split hard edges.
    bm=bmesh.new()
    bm.from_mesh(mesh)
    for edge in bm.edges:edge.smooth=edge.calc_face_angle(pi)<.79
    for face in bm.faces:face.smooth=True
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    cache={}
    corners=[]
    for loop in mesh.loops:
        n=loop.normal.copy()
        key=(loop.vertex_index,*(round(a*12) for a in n))
        if key not in cache:
            p=mesh.vertices[loop.vertex_index].co+n*.006
            u=n.orthogonal().normalized()
            v=n.cross(u)
            shade=0
            for x,y,z in fan:
                hit=tree.ray_cast(p,u*x+v*y+n*z,.92)[3]
                if hit is not None:shade+=1/(1+4*hit)
            cache[key]=max(.37,1-shade*.082)
        corners.append(cache[key])
    return corners
# Unity reads the lacquer and metal pigments from corners. One submesh per
# finish, even where a fitting contains several paint colours. Leave Blender's
# editable multi-material slots intact in the saved source.
merged={kind:b.data.materials.new('Paint'+kind+'_FFFFFF') for kind in ('Gear','Brass','Weave','Timber')}
originals={}
for obj in objects:
    if obj==collision:continue
    originals[obj]=obj.data
    mesh=obj.data=obj.data.copy()
    shade=occlude(mesh) if obj.name not in ('GEO-Projector','GEO-Sleeve','GEO-Mount','GEO-OuterPull','GEO-InnerPull') else None
    swatches=list(mesh.materials)
    keep=[merged.get(m.name.split('_')[0],m) for m in swatches]
    slots=list(dict.fromkeys(keep))
    indices=[f.material_index for f in mesh.polygons]
    mesh.materials.clear()
    for m in slots:mesh.materials.append(m)
    layer=mesh.color_attributes.new(name='Lacquer',type='FLOAT_COLOR',domain='CORNER')
    for face,index in zip(mesh.polygons,indices):
        face.material_index=slots.index(keep[index])
        pigment=swatches[index].diffuse_color if swatches[index]!=keep[index] else (1,1,1,1)
        paint=swatches[index]!=keep[index]
        if keep[index]==merged['Timber']:pigment=(.74,.74,1,1) if swatches[index]==mats[marine] else (.95,.94,.91,1)
        for loop in face.loop_indices:
            ao=shade[loop] if shade and paint else 1.
            layer.data[loop].color=(pigment[0]*ao,pigment[1]*ao,pigment[2]*ao,1)
print('Export',sum(len(o.data.polygons)*2 for o in originals),'triangles',sum(len(o.data.materials) for o in originals),'slots')
b.ops.export_scene.fbx(filepath=str(res/'Nautilus.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,colors_type='LINEAR',path_mode='STRIP')
for obj,source in originals.items():
    tmp=obj.data
    obj.data=source
    b.data.meshes.remove(tmp)
# The source file previews the same grain and relief, using project-relative paths.
textures=[]
for kind in ('Color','Normal'):
    img=b.data.images.load(str(res.parents[1]/'Models/Boats/Tidefin'/('Tidefin_'+kind+'.png')))
    if kind=='Normal':img.colorspace_settings.name='Non-Color'
    textures.append(img)
for i,m in enumerate(mats):
    if names.get(i,'Gear') not in merged:continue
    nodes=m.node_tree.nodes;link=m.node_tree.links.new
    bs=nodes.get('Principled BSDF')
    for j,img in enumerate(textures):
        t=nodes.new('ShaderNodeTexImage');t.image=img;t.location=(-810,220-325*j)
        if j==1:
            normal=nodes.new('ShaderNodeNormalMap');normal.location=(-366,-116)
            normal.inputs[0].default_value=.76
            link(t.outputs[0],normal.inputs[1]);link(normal.outputs[0],bs.inputs['Normal'])
        elif i in (teak,cedar,marine):link(t.outputs[0],bs.inputs[0])
        else:
            mix=nodes.new('ShaderNodeMixRGB');mix.location=(-418,245)
            mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1
            divisor=(.895,.515,.128) if names.get(i)=='Brass' else (.904,.659,.31)
            mix.inputs[1].default_value=tuple(m.diffuse_color[k]/divisor[k] for k in range(3))+(1,)
            link(t.outputs[0],mix.inputs[2]);link(mix.outputs[0],bs.inputs[0])
scene.render.engine='CYCLES';scene.cycles.samples=5
scene.render.resolution_x=960;scene.render.resolution_y=760;scene.render.resolution_percentage=100
scene.world=b.data.worlds.new('Pelagic');scene.world.color=(.027,.093,.145)
for pos,watts,size,c in [((-6,-7,10),2900,6,(1,.87,.67)),((5,-3,4),1600,7,(.6,.84,1)),((1,9,1),2100,6,(.22,.77,1)),((0,0,2.83),280,2,(1,.91,.71)),((0,-5.6,.99),42,.68,(.57,.91,1))]:
    b.ops.object.light_add(type='AREA',location=pos);o=b.context.object;o.data.energy=watts;o.data.size=size;o.data.color=c
    if size>2:o.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add();cam=scene.camera=b.context.object
def view(name,p,q,lens):
    cam.location=V(p);cam.rotation_euler=(V(q)-V(p)).to_track_quat('-Z','Y').to_euler();cam.data.lens=lens
    scene.render.filepath=str(root/(name+'.png'))
    b.ops.render.render(write_still=True)
b.context.preferences.filepaths.save_version=0
view('Preview',(-16,-9,4.3),(0,-.83,.93),35)
for name in ('Collision','Sleeve','Mount','Projector'):b.data.objects['GEO-'+name].hide_set(True)
# Save to a fresh path so Windows preview handlers cannot block Blender's rename.
import tempfile,shutil
with tempfile.TemporaryDirectory() as tmp:
    source=Path(tmp)/'Nautilus.blend'
    for img in textures:img.filepath=b.path.relpath(img.filepath,start=str(root))
    b.ops.wm.save_as_mainfile(filepath=str(source),compress=True,copy=True,relative_remap=False)
    for kind,img in zip(('Color','Normal'),textures):img.filepath=str(res.parents[1]/'Models/Boats/Tidefin'/('Tidefin_'+kind+'.png'))
    shutil.copyfile(source,root/'Nautilus.blend')
view('Habitat',(0,-3.7,.35),(0,1.5,.36),16)
view('Airlock',(0,-6.98,.12),(0,-4.2,-.03),16)
