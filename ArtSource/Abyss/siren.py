"""Metres, Y up, nose +Z. Sweep and radial control cages share a skeleton across detail levels."""
import bpy as b, random, sys, tempfile, shutil
from math import *
from mathutils import Vector as V
from pathlib import Path
root=Path(__file__).resolve().parent
res=root.parents[1]/'Assets/BelowTheSurface/Resources/Abyss'
X,Y,Z=map(V,[(1,0,0),(0,1,0),(0,0,1)])
def xyz(p):x,y,z=p;return V((-x,-z,y))
def bone(name,p,parent='Base'):bones[name]=(V(p),parent)
def blend(a,b,t):
    t=min(1,max(0,t))
    return {a:1-t,b:t}
def chain(prefix,t,n):
    t=min(n-.001,max(0,t))
    return blend(prefix+str(int(t)),prefix+str(int(t)+1),t%1)
def surface(fun,nu,nv,m,rig='Base',closed=True,detail=True,chart=None):
    # UV cuts live on loops to preserve a continuous shading normal at the seam.
    if low and detail:nu=max(3,round(nu*.43));nv=max(2,round(nv*.47))
    w=nu if closed else nu+1; start=len(verts)
    for j in range(nv+1):
        for i in range(w):
            u=i/nu;v=j/nv;p=fun(u,v)
            verts.append(xyz(p))
            weights.append({rig:1} if isinstance(rig,str) else rig(p,u,v))
    for j in range(nv):
        for i in range(nu):
            a=start+j*w+i;c=start+j*w+(i+1)%w
            faces.append((a,c,c+w,a+w))
            coords=[(i/nu,j/nv),((i+1)/nu,j/nv),((i+1)/nu,(j+1)/nv),(i/nu,(j+1)/nv)]
            if chart: coords=[chart(q,t) for q,t in coords]
            uv.append([((m%4+.015+.97*q)/4,(m//4+.015+.97*t)/4) for q,t in coords])
def orb(p,r,m,rig='Base',n=12,axes=(X,Y,Z)):
    p=V(p);x,y,z=axes
    def fn(u,v):
        a=tau*u;t=pi*(v-.5)*.997
        return p+x*(r[0]*cos(a)*cos(t))+y*(r[1]*sin(t))+z*(r[2]*sin(a)*cos(t))
    surface(fn,n,max(5,n//2),m,rig)
def smooth(values,t):
    t=max(0,min(len(values)-1.000001,t*(len(values)-1)))
    i=int(t);s=t-i
    a,b0,c,d=[values[min(len(values)-1,max(0,j))] for j in range(i-1,i+3)]
    return b0+(c-a)*(.5*s)+(2*a-5*b0+4*c-d)*(.5*s*s)+(-a+3*b0-3*c+d)*(.5*s**3)
def rope(points,r,m,rig='Base',n=7,ref=Z,steps=None):
    path=list(map(V,points))
    def fn(u,v):
        tangent=(smooth(path,v+.001)-smooth(path,v-.001)).normalized()
        x=tangent.cross(ref).normalized();y=x.cross(tangent)
        if x.length<.01:x=X;y=Y
        size=max(.00027,smooth(r,v)) if isinstance(r,list) else r
        return smooth(path,v)+(x*cos(tau*u)+y*sin(tau*u))*size
    surface(fn,n,steps or (len(path)-1)*2,m,rig)
def loft(path,m,rig='Base',n=32,seg=32):
    def fn(u,v):
        z,y,w,h=[smooth(q,v) for q in dims];a=tau*u
        return V((w*cos(a),y+h*sin(a),z))
    dims=list(zip(*path))
    surface(fn,n,seg,m,rig)
def siren():
    bone('Skull',(0,.32,.52))
    bone('Jaw',(0,.45,.845),'Skull')
    bone('Mantle',(0,.82,.834),'Skull')
    bone('Veils',(0,.7,.3),'Mantle')
    for i in range(1,7):bone('Tail'+str(i),(0,-.14,-.22-(i-1)*.49),'Tail'+str(i-1) if i>1 else 'Base')
    def spine(p,u,v):
        t=max(0,min(5.999,(-p.z+.06)/.49))
        return blend('Base' if t<1 else 'Tail'+str(int(t)),'Tail'+str(int(t)+1),t%1)
    # Continuous scapular mass, ribcage, lumbar flex and muscular tail.
    core=[(.76,.47,.07,.056),(.682,.392,.138,.103),(.583,.289,.175,.163),(.503,.214,.273,.215),
          (.393,.173,.369,.26),(.295,.134,.388,.29),(.13,.09,.33,.262),(-.055,.062,.251,.187),
          (-.274,.033,.219,.167),(-.48,-.037,.268,.234),(-.69,-.147,.243,.253),
          (-.923,-.258,.204,.207),(-1.2,-.301,.18,.171),(-1.53,-.293,.158,.14),
          (-1.83,-.211,.132,.119),(-2.11,-.069,.102,.102),(-2.33,.055,.081,.074),
          (-2.51,.127,.011,.01)]
    shape=list(zip(*core))
    def trunk(u,v):
        z,y,w,h=[smooth(q,v) for q in shape];a=tau*u
        rib=exp(-((v-.39)/.12)**2)
        fluted=.021*cos(6*a)*sin(pi*v)+.027*cos(4*a+v*6)
        arc=v+.043*sin(a)
        relief=rib*(.036*cos(arc*146)+.019*cos(arc*243))
        keel=.055*max(0,-sin(a))**8*exp(-((v-.29)/.095)**2)
        return V((w*cos(a)*(1+fluted+relief),y+h*sin(a)*(1+fluted+relief)-keel,z))
    def muscles(p,u,v):
        if v<.16:return blend('Base','Skull',max(0,1-v/.147))
        return spine(p,u,v)
    surface(trunk,40,58,6,muscles)
    # A scalloped dorsal sail. Fin rays start inside the back, all the way to the aft edge.
    def dorsal(u,v):
        base=trunk(.25,.365+u*.305)
        tip=V((0,1.035-1.242*u**.81-.072*sin(pi*u*6)**2,-1.29+.37*sin(u*pi)-.31*u**2))
        at=base.lerp(tip,v)
        return at+V((.038*sin(v*pi*1.4)+.013*sin(12*pi*u)*sin(pi*v),
                     .113*sin(pi*v)*(1-u)-.05*(1-v),.208*sin(pi*v)*(1-u)))
    surface(dorsal,40,19,7,spine,False)
    for i in range(7):
        rope([dorsal(i/6,t/13) for t in range(14)],[.024,.013,.009,.0004],14,spine,6,X,16)
    # Finlets progressively diminish at the caudal wrist.
    for k in range(5):
        def barb(u,v):
            p=trunk(.25,.675+k*.042+u*.053)
            return p+V((.012*sin(v*4),(.17-.021*k)*v*(1-u*.59)-.036*(1-v),-.28*v))
        surface(barb,6,6,7,spine,False)
        rope([barb(0,t/6) for t in range(7)],[.022,.014,.0007],14,spine,5,X)
    for s in [-1,1]:
        for idx in range(2):
            def ribbon(u,v):
                a=tau*u
                if idx:
                    return V((s*(.053+.425*v+.129*sin(v*4)+.136*cos(a)*sin(v*pi)),
                              -.28-.432*sin(v*2.81)-.071*v+.061*sin(a)*(1-v),-1.23-1.57*v))
                return V((s*(.025+.565*v**1.6+.171*cos(a)*sin(pi*v)**1.19),
                          .005+.692*v+.192*s*sin(v*4)+.09*sin(a)*(1-v)+.102*cos(a)*sin(pi*v),
                          -2.202-(1.644+s*.28)*v+.102*sin(2*pi*v)))
            surface(ribbon,18,25,7 if idx else 15,spine)
            for ridge in (0,.45):
                rope([ribbon(ridge,t/16) for t in range(17)],[.023,.012,.003],14,spine,6,Y,22)
        for j in range(2):
            def line(t):
                return trunk((.068+j*.042+.022*sin(5*t)) if s>0 else .432-j*.042-.022*sin(5*t),.281+.541*t)
            rope([line(i/22) for i in range(23)],[.005,.018,.014,.004,.0005],14,spine,6,Z,27)
        for i in range(0,19,2 if low else 1):
            t=i/18
            p=trunk(.987 if s>0 else .513,.51+.34*t)
            radius=(.013+.004*cos(i*2.4))*(1-.63*t)
            orb(p,(radius,radius,radius*1.7),12,spine,6)
    # Neck tendons descend into the clavicles.
    for s in [-1,1]:
        for j in range(2):
            rope([(s*.101,.46,.779),(s*(.112+.02*j),.331,.674),(s*(.15+.041*j),.275,.551),
                  (s*.304,.241,.395)],[.019,.028,.031,.002],4,lambda p,u,v:blend('Skull','Base',v),9,X,15)
    for s,side in [(-1,'L'),(1,'R')]:
        key='Arm'+side;wrist='Hand'+side
        shoulder=V((s*.333,.166,.346))
        elbow=V((s*.689,-.124,-.077))
        hand=V((s*.794,-.315,-.512))
        bone(key,shoulder);bone(wrist,elbow,key)
        bone('Claws'+side,hand+V((s*.042,-.042,-.114)),wrist)
        def armSkin(p,u,v):
            if v<.32:return blend('Base',key,v/.32)
            return blend(key,wrist,(v-.47)*7.6)
        # Deltoid, brachialis, ulna, flared wrist and thenar pad share one surface.
        stations=[(s*.166,.218,.392),(s*.275,.181,.362),shoulder,
             shoulder.lerp(elbow,.19),shoulder.lerp(elbow,.39),shoulder.lerp(elbow,.68),elbow,
             elbow.lerp(hand,.22),elbow.lerp(hand,.58),hand,hand+V((s*.03,-.035,-.085)),hand+V((s*.046,-.04,-.134))]
        axes=list(map(V,stations))
        def arm(u,v):
            r=smooth([.064,.134,.15,.143,.12,.103,.075,.095,.071,.048,.068,.056],v)
            tangent=(smooth(axes,v+.001)-smooth(axes,v-.001)).normalized()
            across=tangent.cross(Y).normalized()
            lift=tangent.cross(across)
            a=tau*u
            r*=1+.048*sin(4*a+4*v)+.031*sin(3*a+v*7)
            return smooth(axes,v)+r*(cos(a)*across+sin(a)*lift*(1-.58*max(0,10*v-9)))
        surface(arm,22,33,4,armSkin)
        for i in range(3):
            def blade(u,v):
                p=arm(0 if s>0 else .5,.587+i*.056+u*.08)
                return p+V((s*(.101-i*.019),.057,-.252+i*.032))*v*(1-u*.57)
            surface(blade,6,7,14,wrist,False)
            rope([blade(0,t/7) for t in range(8)],[.016,.01,.0004],7,wrist,5,Y)
        digits=[]
        for j in range(5):
            a=(j-2)*.031
            start=hand+V((s*(.044+a*.86),-.04,-.108))
            end=start+V((s*(a*1.71+.066),-.078-.031*cos(j),-.278+.03*(j-2)**2))
            mid=start.lerp(end,.54)+Y*.038
            path=[start,mid,end,end+V((s*.015,-.048,-.032))]
            digits.append(path)
            def knuckles(p,u,v):return blend(wrist,'Claws'+side,min(1,v*3))
            rope(path,[.022,.019,.015,.012,.008,.002],4,knuckles,8,Y,12)
            rope([end,end+V((s*.018,-.054,-.042)),end+V((s*.017,-.107,-.024))],[.012,.008,.0004],8,'Claws'+side,7,X,7)
        for j in range(4):
            def web(u,v):
                t=v*(.41-.16*sin(pi*u))
                return smooth(digits[j],t).lerp(smooth(digits[j+1],t),u)
            surface(web,6,6,3,lambda p,u,v:knuckles(p,u,v*(.41-.16*sin(pi*u))),False)
        for j in range(3):
            rope([shoulder+V((0,.084,-.06-j*.03)),shoulder+V((s*.073,.14,-.16-j*.04)),shoulder+V((s*.14,.136,-.32-j*.073))],[.039,.027,.002],7,key,6,X)
        for j in range(4):
            rope([(s*.317,.19-j*.042,.272-j*.055),(s*(.307-.019*j),.052,.23-j*.079),(s*.197,-.095,.13-j*.072)],[.014,.028,.004],14,'Base',7,X)
    # Each meridian splits at the mouth. Upper and lower rings share the same
    # corners and skin weights, including when the jaw rotates away from the skull.
    contour=[(.245,.012,.032,.858),(.277,.078,.106,.87),(.334,.123,.132,.872),
             (.407,.151,.157,.852),(.485,.168,.17,.85),(.553,.19,.181,.836),
             (.627,.183,.186,.819),(.713,.179,.193,.791),(.786,.133,.162,.771),
             (.825,.074,.102,.761),(.834,.003,.003,.757)]
    dims=list(zip(*contour))
    def sat(x):return min(1,max(0,x))
    def easing(t):
        t=sat(t)
        return t*t*(3-2*t)
    def muzzle(t,upper):
        arch=sqrt(max(0,1-t*t))
        return .402-.011*t*t+.004*t+arch*((.044 if upper else -.034)+.003*cos(10*t+.8)+.0015*sin(23*t))
    def cranium(a,v,upper):
        t=max(-1,min(1,a/.66))
        # Lift the edge of the upper lip into a snarl. Keep a single seam at the commissure.
        lip=muzzle(t,upper)
        y,w,d,z=[smooth(q,v) for q in dims]
        y+=(lip-.407)*exp(-((v-.3)/.112)**2)
        x=w*sin(a)
        front=max(0,cos(a))
        def pad(cx,cy,rx,ry,k=0):
            return exp(-((abs(x)-cx)/rx)**2-((y-cy-k*(abs(x)-cx))/ry)**2)
        skull=(.03*pad(.115,.533,.052,.047,.25)-.023*pad(.124,.46,.043,.051,.38)
              -.062*pad(.079,.595,.06,.05,.28)+.022*pad(.069,.657,.087,.027,.26)
              +.016*pad(.067,.544,.043,.012,.22)+.021*pad(.108,.366,.034,.034,.58)
              +.016*pad(0,.315,.064,.025)-.012*pad(0,.345,.078,.013)
              +.056*pad(0,.548,.026,.094)+.024*pad(0,.502,.029,.028)
              +.024*pad(.031,.496,.018,.018)-.014*pad(.026,.488,.009,.005,.24)
              -.01*pad(0,.466,.008,.016)+.013*pad(.059,.452,.026,.067,-1.07)
              -.014*pad(.078,.449,.044,.009,-1.1)+.009*pad(.085,.452,.035,.009,-1.14)
              -.009*pad(.139,.597,.024,.082)+.009*pad(.108,.616,.012,.069,.61))
        line=abs(v-.3)
        snarl=exp(-(abs(a)/.69)**8)
        skull+=snarl*(.041*exp(-(line/.054)**2)+.009*exp(-((line-.012)/.009)**2)
                -.008*exp(-((line-.032)/.01)**2)+.003*cos(t*23)*exp(-(line/.014)**2))
        return V((x,y,z+d*cos(a)+skull*front))
    def mandible(p,u,v):
        return blend('Skull','Jaw',easing((.452-p.y)/.094)*easing((p.z-.77)/.185))
    def meridian(u):
        # Concentrate edge loops at the nose, gums and sockets.
        t=u*2-1
        return t*(1.056+(pi-1.056)*abs(t)**4)
    for upper in (True,False):
        def half(u,v):return cranium(meridian(u),.3+(.7*v if upper else -.3*v),upper)
        surface(half,112,38 if upper else 23,5,mandible,False,
                chart=lambda u,v:(u,.3+(.7*v if upper else -.3*v)))
    def rim(t,upper):return cranium(.66*t,.3,upper)
    def throat(u,v):
        t=2*u-1
        p=rim(t,True).lerp(rim(t,False),v)
        return p-Z*(.076*sin(pi*v)**.72*(1-t*t))
    surface(throat,36,11,9,mandible,False)
    for upper in (True,False):
        key='Skull' if upper else 'Jaw'
        sign=-1 if upper else 1
        def gum(u,v):
            t=2*u-1
            p=rim(t,upper)
            h=sqrt(max(0,1-t*t))
            return p+V((0,sign*(.016*v-.011)*h,.004-.019*v+.011*sin(pi*v)+.0016*cos(48*t)))
        surface(gum,48,5,10,mandible,False)
        # Tooth groups vary in root width, hook, tilt and length. A second, finer row sits in the dark palate.
        for row,count in enumerate((15 if upper else 13,11)):
            for i in range(count):
                t=(2*i+1-count)/count+random.uniform(-.021,.021)
                r=random.uniform(.0055,.0088)*(1 if row==0 else .69)
                length=(.047 if upper else .036)*random.uniform(.56,1.13)*(1-.52*abs(t)**2)
                if abs(abs(t)-.42)<.08:length*=1.38
                if row:length*=.78
                p=rim(t,upper)+V((0,-sign*.004,-.007-.017*row))
                skew=.009*random.uniform(-1,1)-.009*t
                end=p+V((skew,length*sign,-.012))
                if not (low and row):
                    rope([p,p+V((skew*.22,length*.39*sign,.0045)),end+V((0,-sign*length*.3,.011)),end],
                         [r,r*.79,r*.44,.0003],11,key,8,X,6)
    for s in [-1,1]:
        # Recessed nares, gill clefts and split ear fins.
        orb((s*.027,.489,1.056),(.009,.003,.0035),9,'Skull',9)
        for i in range(4):
            h=.645-.044*i
            def pinna(u,v):
                p=V((s*(.171+.139*v+.042*sin(v*pi)),h+.069*v-u*.04*(1-v),.806-.326*v+.088*u*(1-v)))
                return p+Y*(.055*sin(pi*v)*(1-u))
            surface(pinna,5,12,14,'Skull',False)
            rope([pinna(0,i/8) for i in range(9)],[.024,.011,.0004],7,'Skull',6,X)
        for i in range(3):
            rope([(s*.154,.54-.036*i,.914),(s*.183,.53-.04*i,.865),(s*.17,.51-.04*i,.8)],
                 [.001,.008,.001],13,'Skull',6,Y,9)
    # Overlapping diaphanous sheets follow irregular sweeps across the brow.
    # Each frill shares a parametrisation with the web it supports.
    def drape(fn,tile,weight,cols,rows,edged=True):
        surface(fn,cols,rows,tile,weight,False)
        if edged:
            rope([fn(i/cols,0) for i in range(cols+1)],[.0005,.0026,.0014,.003,.0004],2,
                 weight if isinstance(weight,str) else lambda p,u,v: weight(p,v,0),5,Z,cols)
    def gauze(u,v):
        a=(u-.5)*tau
        side=sin(a)
        line=.475+.101*cos(a)+.037*sin(2*a+.35)+.014*sin(7*a)+.006*sin(23*a-.5)
        r=cos(v*pi*.496)*(1+(.058*cos(a*11+v*7)+.027*sin(23*a-v*3))*(1-v))
        return V((.233*r*sin(a-.17*v)-.04*v,
                  line+(.879-line)*sin(v*pi*.5)+.02*side*sin(pi*v),
                  .804+.326*r*cos(a-.17*v)-.123*v+.018*sin(3*a+4*v)*sin(pi*v)))
    drape(gauze,0,'Mantle',128,26)
    for j in range(0,5,2 if low else 1):
        def fold(u,v):
            a=(u-.5)*2.89+.23*j-.27
            # Fit successive folds to the wet dome. Each thin lip falls away from its upper seam.
            height=.021+.113*j+.032*sin(2*a+j*.68)+.017*sin(9*a+j)+.005*sin(28*a)
            wid=(.14+.031*cos(a*5+j))*sin(pi*u)**.48
            spot=gauze(.5+a/tau,height+v*wid)
            flare=(.033+.012*cos(5*a+j))*(1-v)*sin(pi*u)**.45
            return spot+V((sin(a)*flare,-.023*(1-v)+.009*sin(4*a),cos(a)*flare))
        drape(fold,j%2,'Mantle',82,6)
    for s in [-1,1]:
        for j in range(0,6,2 if low else 1):
            def cascade(u,v):
                a=.55+.19*j
                anchor=gauze(.5+s*(a-.23)/tau,.64+.16*sin(j*3.9))
                # The cheek curtain tapers past the shoulder; let one ribbon swing across the throat.
                t=j/5
                path=[anchor,(s*(.09+t*.131),.747,.987-.19*t),
                      (s*(.158+.114*t),.579,1.039-.318*t),
                      (s*(.189+.141*t),.396+.09*t,.953-.44*t),
                      (s*(.245+.161*t),.319,.65-.58*t),
                      (s*(.522+.246*t),.163+.075*cos(j),.24-.67*t),
                      (s*(.624+.16*t),-.036+.151*t,-.55-.59*t)]
                if j==0 and s<0:path[-2:]=[(.098,.173,.676),(.508,.001,.446)]
                p=smooth(list(map(V,path)),u)
                w=sin(pi*u)**.6
                e=v*2-1
                ripple=.007*sin(70*u+j)+.003*sin(137*u+v)
                return p+w*V((s*(.019*sin(u*18+j)+e*(.024+.012*sin(j*2))+ripple*e),
                            .029*sin(11*u+2*j)+.012*e,.036*sin(14*u+j)+.009*cos(pi*e)+ripple))
            weight=lambda p,u,v:blend('Mantle','Veils',easing((u-.43)*1.73))
            surface(cascade,4,42,j%3 if j%3!=2 else 3,weight,False)
            if not low and j%2==0:
                rope([cascade(i/54,1) for i in range(55)],[.001,.003,.002,.0003],2,
                     lambda p,u,v:weight(p,v,1),5,X,54)
            # Two trailing nematocyst cords hang clear of the stronger cheek membranes.
        for j in range(2):
            path=[(s*(.069+.071*j),.736,.997),(s*.188,.621,1.017-.066*j),
                  (s*(.217+j*.061),.445,.995-j*.107),(s*.258,.261,.916-j*.148),
                  (s*(.341-.124*j),.14,.648-j*.11),(s*(.497-.245*j),.032,.195),
                  (s*.607,-.041,.056),(s*.692,-.102,-.507)]
            if s==1 and j==1:
                path[3:]=[(.123,.303,1.01),(-.042,.178,.839),(-.198,.114,.61),
                          (-.357,.043,.34),(-.489,.1,.03)]
            points=list(map(V,path))
            def cord(u,v):
                p=smooth(points,v)
                flick=sin(pi*v)
                d=sin(112*v)*.004+.009*sin(31*v+2*j)
                return p+flick*V((d+.026*(u-.5),.019*cos(15*v)+.009*u,.012*cos(v*49+4*u)))
            surface(cord,5,65,3,'Mantle',False)
            if not low:
                rope([cord(0,i/72) for i in range(73)],[.001,.003,.002,.0004],2,'Mantle',4,X,72)
    for j in range(0,16,2 if low else 1):
        a=tau*j/16
        def silk(u,v):
            p=gauze(j/16,.41+.32*sin(j*2.14))
            w=sin(pi*v)**.64
            e=2*u-1
            return p+V((cos(a)*(.175*w+.34*v)+.092*sin(v*10+2*a)*v,
                .23*sin(pi*v)*sin(a)+.073*sin(12*v+a)*v-.25*v+.023*sin(v*35+a)*w,
                -v*(1.53+.58*sin(a*3.1))+.12*sin(6*v)*w))+V((sin(a),cos(a),.3))*(
                    w*e*(.082+.025*sin(18*v+2*a))+.011*cos(47*v)*e**2)
        surface(silk,5,31,j%2,lambda p,u,v:blend('Mantle','Veils',easing(v*1.7)),False)
for name,model,span in [('Siren',siren,4)]:
    if '--' in sys.argv and name not in sys.argv[sys.argv.index('--')+1:]:continue
    b.ops.wm.read_factory_settings(use_empty=True)
    scene=b.context.scene
    mat=b.data.materials.new('Mantle_'+name);mat.use_nodes=True
    tree=mat.node_tree;bs=tree.nodes.get('Principled BSDF')
    tex=tree.nodes.new('ShaderNodeTexImage')
    tex.image=b.data.images.load(str(res/(name+'Paint.png')));tex.image.alpha_mode="CHANNEL_PACKED";tex.image.pack()
    normalImg=tree.nodes.new('ShaderNodeTexImage')
    normalImg.image=b.data.images.load(str(res/(name+'Relief.png')))
    normalImg.image.colorspace_settings.name='Non-Color'
    normalImg.image.pack()
    bump=tree.nodes.new('ShaderNodeNormalMap')
    bump.inputs['Strength'].default_value=.72
    tree.links.new(normalImg.outputs[0],bump.inputs['Color'])
    tree.links.new(bump.outputs[0],bs.inputs['Normal'])
    tree.links.new(tex.outputs[0],bs.inputs['Base Color'])
    tree.links.new(tex.outputs[0],bs.inputs['Emission Color'])
    bs.inputs['Emission Strength'].default_value=.14 if name!='Veil' else .56
    bs.inputs['Roughness'].default_value=.44
    bones={'Base':(V((0,0,0)),None)}
    for low in (False,True):
        verts=[];faces=[];weights=[];uv=[]
        random.seed(26);model()
        if not low:
            arm=b.data.armatures.new(name+' Skeleton');rig=b.data.objects.new(name+'Rig',arm)
            scene.collection.objects.link(rig);b.context.view_layer.objects.active=rig
            b.ops.object.mode_set(mode='EDIT')
            for key,(p,parent) in bones.items():
                joint=arm.edit_bones.new(key);joint.head=xyz(p);joint.tail=xyz(p+Y*.35)
                if parent:joint.parent=arm.edit_bones[parent]
            b.ops.object.mode_set(mode='OBJECT')
        label=name+'_Distant' if low else name+'_Close'
        mesh=b.data.meshes.new(label);mesh.from_pydata(verts,[],faces)
        layer=mesh.uv_layers.new(name='Paint')
        layer.data.foreach_set('uv',[c for face in uv for pair in face for c in pair])
        mesh.materials.append(mat)
        if name=='Siren':
            mesh.materials.append(mat.copy())
            for face,coords in zip(mesh.polygons,uv):
                if coords[0][1]<.25:face.material_index=1
        import bmesh
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        for poly in mesh.polygons:poly.use_smooth=True
        obj=b.data.objects.new(label,mesh);scene.collection.objects.link(obj)
        obj.parent=rig;obj.modifiers.new('Skin','ARMATURE').object=rig
        groups={key:obj.vertex_groups.new(name=key) for key in bones}
        for index,row in enumerate(weights):
            for joint,weight in row.items():
                if weight>.0001:groups[joint].add([index],weight,'REPLACE')
        print(label,len(faces)*2,'triangles',len(bones),'bones')
    b.ops.export_scene.fbx(filepath=str(res/(name+'.fbx')),object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
    obj.hide_render=True;obj.hide_set(True)
    scene.render.engine='CYCLES';scene.cycles.samples=10
    scene.render.resolution_x=1100;scene.render.resolution_y=825;scene.render.resolution_percentage=100
    scene.world=b.data.worlds.new('Continental shelf');scene.world.color=(.012,.056,.096)
    # Keep a dense displacement sculpt in the source file only, with its matching low cage.
    near=b.data.objects['Siren_Close']
    master=near.copy();master.data=near.data.copy();scene.collection.objects.link(master)
    master.name='Siren relief sculpt'
    master.modifiers.clear()
    sub=master.modifiers.new('Dense sculpt','SUBSURF');sub.levels=sub.render_levels=2
    tex=b.data.textures.new('Carved relief','IMAGE');tex.image=b.data.images.load(str(root/'SirenHeight.png'))
    tex.image.colorspace_settings.name='Non-Color';tex.image.pack()
    mod=master.modifiers.new('Pores, scales and veins','DISPLACE')
    mod.texture=tex;mod.texture_coords='UV';mod.strength=.009
    master.hide_render=True;master.hide_set(True)
    for obj in [near,b.data.objects['Siren_Distant']]:
        veil=obj.data.materials[1]
        node=veil.node_tree.nodes.get('Principled BSDF')
        node.inputs['Alpha'].default_value=.24
    for pos,power,col in [((2,-3,4),320,(.62,.87,1)),((-3,-3,1),195,(1,.69,.57)),((0,2,2),520,(.26,1,1))]:
        b.ops.object.light_add(type='AREA',location=pos)
        lamp=b.context.object;lamp.data.energy=power;lamp.data.size=3;lamp.data.color=col
        lamp.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
    b.ops.object.camera_add();cam=scene.camera=b.context.object
    for label,pos,aim in [('Silhouette',(5,-2,1.79),(0,1.26,.15)),('Face',(.47,-2.26,.61),(0,-.87,.516))]:
        cam.location=V(pos);cam.rotation_euler=(V(aim)-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.lens=46 if label=='Face' else 35
        scene.render.filepath=str(root/('Siren'+label+'.png'))
        b.ops.render.render(write_still=True)
    b.context.preferences.filepaths.save_version=0
    with tempfile.TemporaryDirectory() as tmp:
        path=Path(tmp)/'Siren.blend'
        b.ops.wm.save_as_mainfile(filepath=str(path),compress=True,copy=True)
        shutil.copyfile(path,root/path.name)

