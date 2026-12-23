"""Belljaw. Run from the Unity project root. See Mimic.md for the bake sequence."""
from pathlib import Path
import sys
import cv2
import numpy as np
from scipy.interpolate import CubicSpline, PchipInterpolator
from numpy import sin, cos, pi, exp, sqrt, abs as ab

work = Path("Library/MimicBake")
work.mkdir(parents=True, exist_ok=True)
out = Path("Assets/BelowTheSurface/Resources/Abyss")
tau = pi*2
size = 4096
rng = np.random.default_rng(724)
charts = []


def clamp(a):
    return np.clip(a,0,1)


def ramp(a,b,x):
    q=clamp((x-a)/(b-a))
    return q*q*(3-2*q)


def bell(x):
    return exp(-x*x)


def vec(*args):
    return np.stack(np.broadcast_arrays(*args),-1)


def unit(v):
    return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1.e-9)


def vecmix(a,b,t):
    return np.asarray(a)+(np.asarray(b)-a)*t[...,None]


def chart(style, width, height, nu,nv, surface, flip=False, wrap=True):
    charts.append((style,width,height,nu,nv,surface,flip,wrap))


def ring(u,v):
    # Sweep through a heavy chin and two broad, high cheekbones. The maxilla
    # projects ahead of the hingepoint. Jaw corners turn back into the cheek.
    a=tau*(u-.5)
    s,c=sin(a),cos(a)
    w,h,y,z=section(v).transpose(2,0,1)
    sockets=bell((ab(a)-.795)/.215)*bell((v-.879)/.079)
    plate=sin(17*v+5*c)
    relief=(.026*cos(8*a+sin(13*v))+.019*plate)*ramp(.18,.54,v)*ramp(.97,.80,v)
    w*=1+relief-.115*sockets
    h*=1+relief-.135*sockets
    end=ramp(.71,1,v)
    x=w*s*(1-.12*c-.08*end*cos(2*a))
    y=y+h*c+.034*end*cos(3*a)
    z=z+end*(.125*c*c-.046*c-.09*sockets)-.029*bell((v-.79)/.08)*cos(5*a)
    return vec(x,y,z)


section=PchipInterpolator([0,.1,.2,.38,.51,.645,.74,.805,.87,.94,1],
    [[.024,.055,-.065,-1.4],[.084,.11,-.072,-1.16],[.117,.17,-.039,-.91],
     [.316,.357,.036,-.589],[.477,.48,.065,-.315],[.604,.583,.086,-.018],
     [.678,.6,.056,.226],[.67,.575,.038,.429],[.61,.502,.008,.584],
     [.549,.434,-.034,.689],[.464,.384,-.077,.764]])


def hinge(a):
    # A broad falloff keeps the corners from folding over themselves when
    # the mandible closes. Teeth and their corresponding sockets move together.
    return cos(a)


def body(u,v):
    return ring(u,v),hinge(tau*(u-.5))*ramp(.65,.965,v),0


def throat(u,v):
    a=tau*(u-.5)
    rim=ring(u,np.ones_like(u))
    x,y,z=rim.transpose(2,0,1)
    bulge=.055*bell((v-.065)/.056)+.032*bell((v-.172)/.045)
    folds=.042*sin(27*a+sin(v*6))*ramp(.12,.31,v)*ramp(.97,.51,v)
    sc=(1-v**1.68*.994)*(1-bulge*1.6+folds)
    lift=ramp(0,.112,v)*.043-.785*v**1.26+.017*sin(v*39)*ramp(.19,.4,v)
    p=vec(x*sc,(y+.077)*sc-.077-.035*sin(pi*v),
          z+lift+bulge-.11*v*cos(a)**2)
    return p,hinge(a)*ramp(.87,.14,v),0


def lip(u,v):
    # A folded labial flange around the sockets, continuous with the palate.
    a=tau*(u-.5)
    theta=pi*(v*1.39-.42)
    rim=ring(u,np.ones_like(u))
    pad=.049+.007*cos(34*a+.72*sin(5*a))+.012*cos(2*a)
    ridge=.006+cos(theta)*pad
    p=rim+vec(sin(a)*ridge,cos(a)*ridge,.018+.055*sin(theta))
    return p,hinge(a),0


def tube(style, pts, radii, rect, count, jaw=0, flex=0, aspect=1, ref=(0,1,0)):
    line=CubicSpline(np.linspace(0,1,len(pts)),pts)
    width=PchipInterpolator(np.linspace(0,1,len(radii)),radii)
    def sweep(u,v):
        n=unit(line(v,1))
        right=unit(np.cross(n,ref))
        up=np.cross(n,right)
        r=width(v)
        if style=='ivory':
            r=r*(1+.062*cos(3*tau*u)+.02*cos(6*tau*u))
        p=line(v)+vec(r*cos(u*tau))*right+vec(r*sin(u*tau)*aspect)*up
        return p,jaw,flex if style=='whisker' else flex*v**(2 if style=='ray' else 1.7)
    chart(style,*rect,*count,sweep)


def egg(style,center,normal,rx,ry,rz,rect,counts,jaw=0,flex=0):
    ahead=unit(np.array(normal))
    x=unit(np.cross((0,1,0),ahead))
    y=np.cross(ahead,x)
    def dome(u,v):
        a=tau*u
        t=(v-.5)*(pi-.004)
        return (center+vec(rx*cos(t)*cos(a))*x+vec(ry*cos(t)*sin(a))*y+vec(rz*sin(t))*ahead,jaw,flex)
    chart(style,*rect,*counts,dome)


def veil(side,style,base,tips,nr,rect,fold):
    start=CubicSpline(np.linspace(0,1,len(base)),base)
    outer=CubicSpline(np.linspace(0,1,len(tips)),tips)
    def sail(u,v):
        s=u*nr
        edge=1-(.055+.14*u)*ab(sin(pi*s))**1.16
        pt=vecmix(start(u),outer(u),edge*v)
        pt[...,fold]+=.034*sin(s*2*pi-.75*v)*v**.9*sin(pi*u)
        pt[...,0]*=side
        return pt,0,.115*v*v
    chart(style,*rect,nr*6,9,sail,side<0,False)
    for k in range(nr+1):
        t=k/nr
        tip=outer(t)
        a=start(t)
        b=(a+tip)*.5
        b[fold]-=.005
        tube('ray',np.stack([a,b,tip])*[side,1,1],[.019,.012,.002],(32,185),(7,6),
             flex=.115,ref=(.12,1,.06))


def anatomy():
    chart('skin',3430,1890,96,64,body,True)
    chart('maw',3088,956,96,31,throat,True)
    chart('lip',1738,165,160,12,lip,True)
    egg('tongue',[0,-.306,.477],[1,0,0],.249,.106,.237,(526,245),(34,18),-.76)
    # Staggered primary and pharyngeal dentition. Every tooth starts in a
    # raised, fluted socket, curls out, then hooks back toward the gullet.
    for row,n in enumerate((34,29)):
        for j in range(n):
            a=(j+.5+row*.31)*tau/n-pi
            c,s=cos(a),sin(a)
            if ab(c)<.085:continue
            q=np.array([[a/tau+.5]])
            root=throat(q,np.full_like(q,.242 if row else .105))[0][0,0]
            direction=unit(np.array([-.62*s,-np.sign(c),0.]))
            length=(.108+.186*ab(c)**.75)*rng.uniform(.63,1.11)
            if not row and j in (13,20,2,31): length=.308 if j in (13,20) else .246
            if row:length*=.49
            elif j%2==0 and j not in (20,2):length*=.74
            r=(.019+.014*ab(c))*(.54 if row else 1)*rng.uniform(.84,1.14)
            arc=.057 if row else .132
            base=root-direction*.012-[0,0,.012]
            jaw=hinge(a)
            tube('ivory',[base+[0,0,-.03],root+[0,0,.015],root+direction*length*.25+[0,0,arc*.82],
                root+direction*length*.68+[0,0,arc],root+direction*length+[.01*s,0,arc*.54]],
                [r*.52,r,r*.81,r*.47,.0008],(41,125) if row else (86,226),
                (7,6) if row else (10,10),jaw,ref=(1,0,0))
            if not row:
                egg('root',base,[s,c,.65],r*1.18,r*1.17,r*1.28,(54,42),(9,6),jaw)

    for side in (-1,1):
        def sym(points): return np.asarray(points)*[side,1,1]
        # Set the glass eyes into heavy, broken orbital ridges.
        ax=unit(np.array([side*.248,.08,1]))
        center=np.array([side*.412,.353,.572])
        egg('socket',center,ax,.166,.147,.117,(361,147),(34,18),.31)
        egg('eye',center+ax*.059,ax,.125,.107,.11,(622,292),(44,24),.31)
        tube('crest',sym([[.221,.337,.747],[.309,.44,.712],[.443,.496,.622],
            [.565,.566,.426],[.63,.712,.185],[.717,.866,-.122]]),
            [.009,.074,.093,.104,.061,.002],(275,492),(14,18),.21,aspect=.85,ref=(1,0,0))
        tube('rim',sym([[.258,.298,.659],[.329,.255,.68],[.481,.267,.639],
            [.562,.372,.519],[.59,.43,.394]]),[.014,.036,.043,.04,.008],(156,343),(12,13),.23)
        for j in range(3):
            z=.45-j*.165
            x=.54+j*.017
            tube('gill',sym([[x-.12,.412,z-.044],[x+.065,.256,z+.05],
                [x+.144,.035,z+.065],[x+.159,-.115,z-.04],[x+.189,-.198,z-.24]]),
                [.025,.093,.081,.054,.002],(185,408),(13,15),aspect=.72,ref=(1,0,0))
        for j in range(3):
            tube('crest',sym([[.35,.42-j*.28,.24],[.57,.39-j*.26,.06],
                [.734,.454-j*.355,-.25],[.855,.51-j*.44,-.61+j*.08]]),
                [.09,.073,.047,.001],(110,260),(9,10))
        # Paired ruffled pennants, ventral feelers and cheek lights.
        veil(side,'fan',[[.52,.05,.09],[.503,-.014,-.184],[.32,-.112,-.455]],
             [[.71,.085,-.115],[1.107,.238,-.51],[1.256,.354,-.95],[1.026,-.075,-.81],
              [.929,-.41,-.836],[.593,-.262,-.717],[.383,-.14,-.604]],9,(635,500),1)
        tube('barbel',sym([[.327,-.282,.559],[.42,-.493,.522],[.546,-.66,.418],
             [.642,-.77,.064],[.772,-.707,-.24]]),[.051,.024,.014,.006,.001],(88,361),(10,17),-.36,.06)
        for j in range(6):
            a=.94+j*.203
            pos=ring(np.array([[.5+a/tau]]),np.array([[.942]]))[0,0]
            r=.018+.009*sin(j*2.3)**2
            egg('pearl',pos*[side,1,1],[.7*side,cos(a),1],r,r*.69,r,(61,38),(10,7),float(ramp(.65,.965,.942)*hinge(a)))
    veil(1,'sail',[[0,.596,.246],[0,.51,-.264],[0,.238,-.737],[0,.028,-1.27]],
         [[0,.66,.18],[0,.994,-.268],[0,.981,-.49],[0,.731,-.616],
          [0,.486,-.967],[0,.368,-1.164],[0,.152,-1.27]],10,(708,395),0)
    veil(1,'fan',[[0,.062,-1.123],[0,-.063,-1.27],[0,-.174,-1.129]],
         [[0,.188,-1.34],[0,.467,-1.865],[0,.23,-1.79],[0,-.063,-1.696],
          [0,-.294,-1.824],[0,-.496,-1.977],[0,-.237,-1.31]],10,(534,430),0)
    # The light organ hangs clear of the forehead, carried on a curved illicium.
    tube('stem',[[0,.478,.274],[0,.831,.345],[0,1.053,.573],[0,1.088,.869],
              [0,.946,1.062],[0,.773,1.11]],[.062,.036,.022,.016,.019,.034],(142,594),(14,32),0,-1,ref=(1,0,0))
    egg('lantern',[0,.708,1.11],[0,0,1],.077,.119,.073,(312,222),(26,20),0,-1)
    for side in (-1,1):
        tube('whisker',[[side*.023,.8,1.114],[side*.091,.73,1.11],[side*.082,.642,1.118],
              [side*.052,.536,1.087],[side*.074,.486,1.053]],[.014,.01,.009,.005,.001],(40,158),(7,11),0,-1,ref=(1,0,0))

def pack():
    # Deterministic skyline packing, eight texels of bleed on each side.
    xline=np.zeros(size//4,dtype=int)
    boxes={}
    for i in sorted(range(len(charts)),key=lambda j:-charts[j][2]):
        style,w,h=charts[i][:3]
        span=(w+19)//4
        shelf=np.lib.stride_tricks.sliding_window_view(xline,span).max(axis=1)
        k=shelf.argmin()
        y=shelf[k]
        xline[k:k+span]=y+h+16
        boxes[i]=(k*4+8,y+8,w,h)
    print('Atlas rows:',xline.max(), 'Charts:',len(charts))
    assert xline.max()<=size
    return boxes


def surface_data(c,n,m):
    _,_,_,_,_,func,flip,wrap=c
    u,v=np.meshgrid(np.linspace(0,1,n),np.linspace(0,1,m))
    p,bend,flex=func(u,v)
    frame=vec(u*0+bend,u*0+flex)
    tx=np.gradient(p,axis=1)
    if wrap:tx[:,0]=tx[:,-1]=.5*(p[:,1]-p[:,-2])
    ty=np.gradient(p,axis=0)
    norm=unit(np.cross(tx,ty))*(-1 if flip else 1)
    return p,frame,norm


def build(dense):
    offset=0
    data=[]
    for k,c in enumerate(charts):
        style,_,_,nu,nv,surf,flip,wrap=c
        x,y,w,h=boxes[k]
        if dense:
            nu=max(nu,round(w/2.55))
            nv=max(nv,round(h/2.55))
        p,flex,norm=surface_data(c,nu+1,nv+1)
        if dense:
            relief=cv2.resize(np.load(work/f'{k}.npy'),(nu+1,nv+1),interpolation=cv2.INTER_LINEAR)
            p+=norm*relief[...,None]
        u,v=np.meshgrid(np.linspace(x+.5,x+w-.5,nu+1),np.linspace(y+.5,y+h-.5,nv+1))
        ids=(np.arange(u.size).reshape(u.shape)+offset)[:-1,:-1]
        q=np.stack((ids,ids+1,ids+nu+2,ids+nu+1),-1).reshape(-1,4)
        if flip:q=q[:,::-1]
        faces=q if dense else q[:,[0,1,2,0,2,3]].reshape(-1,3)
        data.append((p.reshape(-1,3),faces,vec(u,v).reshape(-1,2)/size,flex.reshape(-1,2),norm.reshape(-1,3)))
        offset+=u.size
    p,f,uv,flex,norm=[np.concatenate(t,0) for t in zip(*data)]
    assert np.isfinite(p).all()
    print('Sculpt' if dense else 'Game',p.shape,f.shape,p.min(0),p.max(0))
    np.savez(work/('high.npz' if dense else 'low.npz'),p=p.astype('f'),f=f.astype('i'),
             uv=uv.astype('f'),flex=flex.astype('f'),n=norm.astype('f'))


anatomy()
boxes=pack()
if __name__=='__main__' and 'game' in sys.argv:
    build(False)

def pigment(style,u,v,seed,noise):
    # All colours are specified in sRGB. Heights are metres.
    n,micro=noise
    h=n*.00088+micro*.0002
    glow=np.zeros_like(v)
    rough=.46+.13*n
    t=tau*u
    w=tau*v
    ripple=sin(27*t+sin(5*w)+n*2)
    if style=='skin':
        a=ab(u-.5)*2
        line=a+.032*sin(2*w+sin(w))+.017*n
        flank=ramp(.2,.53,a)*ramp(.95,.68,a)
        mantle=ramp(.2,.49,line)*ramp(.86,.64,line)
        # Mottled storm-blue armour with a pearl underjaw and a broken
        # turquoise lateral line. Scales shrink toward the tail.
        bands=sin(10*w+6*cos(4*a)+5*a+2.4*n)
        paint=vecmix([22,23,48],[42,93,119],clamp(.16+.89*mantle+.49*n+.14*bands))
        paint=vecmix(paint,[80,170,163],clamp(mantle*(.37+.36*bands+.14*sin(26*w+3*a)+.58*n)))
        paint=vecmix(paint,[109,121,139],ramp(.71,.94,line+.05*bands)*(.74+.36*n))
        stripe=bell((line-.56-.045*sin(w))/.024)
        paint=vecmix(paint,[124,216,185],clamp(stripe*(.48+n)))
        h+=.0031*stripe+.0017*bands
        # Offset scales. Each plate has a scalloped shadow, a raised free
        # edge and growth marks. Keep the bony head free of tight scales.
        row=(u*62+.89*sin(2.5*w+6*a)+.28*n)
        row+=.4*sin(5*t+2*w)
        x=(row+.5)%1-.5
        y=(v*31+.51*(np.floor(row+.5)%2)+1.1*a+.17*n+.29*x*x*4)%1
        scale=ramp(.025,.34,v)*ramp(.97,.705,v)*ramp(1,.8,a)
        seam=bell((y-.07)/.069)+bell((ab(x)-.5)/.039)*ramp(.8,.42,y)
        edge=bell((y-.205)/.092)
        relief=.67*cos(pi*x)**2*bell((y-.38)/.34)+.45*edge-.71*seam
        paint+=vec(scale*(32*relief+7*sin(6*pi*y)*cos(x*pi)))
        h+=scale*(.006*relief+.00035*cos(6*pi*y))
        rough+=scale*(seam*.17-.135*edge)
        # Lateral ampullae, thin channels in the operculum and bronze
        # pigment over raised ridges on the snout.
        ridge=sin(15*t+cos(1.25*w)*6+1.1*sin(5*w)+n*1.5)
        grooves=ramp(.62,.86,v)*ramp(.99,.93,v)
        paint+=vec((22*ridge+11*ripple)*grooves)
        h+=.0035*ridge*grooves
        p=(v*19+.16*n)%1-.5
        q=(line-.585+.061*cos(1.6*w)+.007*sin(10*w))*32
        pore=sqrt((p/.33)**2+q*q)
        glow=bell(pore*1.75)*ramp(.04,.27,v)*ramp(.94,.82,v)
        paint=vecmix(paint,[255,159,64],clamp(glow*2.6))
        h+=.0037*bell(pore)-.0027*bell((pore-1)/.29)
        gild=bell((line-.27-.04*sin(2*w))/.036)*ramp(.41,.75,v)
        paint=vecmix(paint,[142,98,53],clamp(gild*(.53+n)))
        rough+=.071*scale
    elif style=='lip':
        furrow=bell((v-.344-.032*sin(21*t)-.043*n)/.043)
        flesh=ramp(.24,.68,v+.042*sin(34*t)+.064*n)
        paint=vecmix([43,39,64],[168,56,67],flesh)
        paint+=vec(18*sin(34*t+1.9*n)-27*furrow+13*ripple)
        rough=.26+.1*n
        h+=.0023*sin(t*34+2*n)-.0022*furrow
    elif style in ('maw','root','tongue'):
        rough=.245+.09*n
        cells=sin(34*t+4*v+2*n)
        fold=sin(23*t+8*v+sin(3*w)+1.3*n)
        if style=='maw':
            paint=vecmix([154,51,66],[45,9,36],ramp(.18,.66,v))
            paint=vecmix([55,37,62],paint,ramp(.008,.081,v))
            paint=vecmix(paint,[255,141,107],clamp(.18+.37*cells+.22*n)*ramp(.32,.1,v))
            ribs=bell((sin(w*7+2*fold+.93*n))/.45)*ramp(.24,.45,v)
            paint+=vec(ribs*18+fold*14+10*n)
            h+=.004*ribs+.003*fold+.002*bell((v-.091)/.028)*cells
        else:
            ribs=sin(13*t+2*cos(w)+n) if style=='root' else sin(34*t+5*sin(w)+3*n)*.6
            paint=vecmix([91,18,51],[235,108,96],clamp(.44+.29*ribs+n))
            h+=.001*ribs
    elif style=='ivory':
        # Fine vertical enamel, dark root and worn tips.
        grooves=sin(9*t+sin(w)+.7*n)
        paint=vecmix([90,26,36],[218,168,118],ramp(.086,.43,v+.05*n+.025*grooves))
        paint=vecmix(paint,[255,244,207],ramp(.27,.84,v+.075*grooves))
        paint+=vec((1-v)*(11*grooves+21*n))
        h=.00065*grooves+.00046*n
        rough=.21+.19*(1-v)+.075*n
    elif style=='eye':
        # Polar corneal chart, so the iris stays round even at grazing angles.
        d=cos((v-.5)*pi)
        pupil=d*sqrt((cos(t)*2.42)**2+sin(t)**2)
        iris=ramp(.855,.795,d)*ramp(.58,.7,v)
        fiber=sin(49*t+cos(w)*6)+sin(91*t+sin(w*4))
        orb=vecmix([149,21,9],[255,158,40],clamp(.97-d+.17*fiber+.24*n))
        rim=bell((d-.76)/.034)+bell((pupil-.55)/.053)
        orb=vecmix(orb,[255,213,99],clamp(rim))
        paint=vecmix([11,9,21],orb,iris*ramp(.49,.55,pupil))
        glow=iris*ramp(.49,.55,pupil)*(.54+.41*rim+.055*fiber)
        fleck=bell((d*cos(t)+.24)/.105)*bell((d*sin(t)-.36)/.083)*iris
        paint=vecmix(paint,[255,242,186],fleck)
        glow+=fleck
        h=np.zeros_like(v)
        rough=.102+.021*n
    elif style in ('fan','sail'):
        count=10 if style=='sail' or seed=='tail' else 9
        ray=u*count
        vein=bell((sin(pi*ray))/.22)
        striae=sin(56*t+3*n+5*v)
        scallop=v+.094*ab(sin(pi*ray))+.033*n
        paint=vecmix([21,22,48],[53,128,145],clamp(.21+.57*v+.48*n+.14*striae+.22*vein))
        paint=vecmix(paint,[31,29,55],ramp(.63,.7,scallop))
        paint=vecmix(paint,[208,80,37],ramp(.79,.969,scallop))
        fire=bell((scallop-.922)/.022)
        paint=vecmix(paint,[255,187,73],clamp(fire))
        glow=fire*.35
        h+=.002*vein+.00068*striae
    elif style in ('lantern','pearl'):
        lines=bell(sin(8*t+sin(3*w)+2*n)/.43)
        paint=vecmix([240,89,16],[255,231,109],clamp(.41+.5*lines+.61*n))
        if style=='lantern':
            paint=vecmix(paint,[255,246,167],clamp(.94-.84*ab(v-.5)+n))
        glow=clamp(.83+.3*n+.18*lines)
        rough=.17+.05*n
        h*=.38
    else:
        ribs=sin(t*6+v*2+.92*n)
        stripe=bell((sin(t*3+v*1.2+n))/.36)
        paint=vecmix([18,20,46],[61,130,137],clamp(.32+.28*ribs+.39*v+.52*n))
        if style=='socket':
            paint*=.47
        if style=='gill':
            paint=vecmix([64,13,37],paint,ramp(.15,.72,sin(t)+.6))
        if style in ('crest','gill','rim'):
            seam=sin(9*w+1.2*sin(3*t)+.91*n)
            plate=bell((seam-.54)/.26)
            paint+=vec(19*plate+9*cos(5*t+2*n)-11*bell(seam/.27))
            h+=.00135*plate-.0011*bell(seam/.23)
        if style=='rim':
            paint=vecmix(paint,[142,99,49],stripe*.72)
        if style in ('gill','crest','barbel','ray','stem','whisker'):
            fire=bell((v-.842-.06*cos(4*t)-n*.06)/.05)
            paint=vecmix(paint,[224,114,47],clamp(.72*ramp(.61,.88,v)+.38*stripe*v))
            paint=vecmix(paint,[255,197,88],fire)
            glow=.31*fire
        h+=.00102*ribs+.0008*stripe
        if style in ('ray','barbel','whisker'): h*=.18
    paint+=vec(18*n+11*micro)
    h*=ramp(0,.02,v)*ramp(1,.97,v)
    return paint,h,rough+.035*micro,glow


def noise(w,h,k):
    base=rng.standard_normal((max(3,h//k),max(3,w//k)),dtype='f')
    return cv2.resize(base,(w,h),interpolation=cv2.INTER_CUBIC)


def bake():
    rgb=np.zeros((size,size,3),'B')
    normals=np.full_like(rgb,(128,128,255))
    mask=np.zeros_like(rgb)
    ao=cv2.imread(str(work/'ao.png'),0)
    assert ao is not None and ao.max()>220
    ao=cv2.resize(cv2.GaussianBlur(ao,(3,3),.62),(size,size)).astype('f')/255
    # Blender AO has its origin at the top left. Keep UV evaluation bottom-up.
    ao=ao[::-1]
    for i,c in enumerate(charts):
        x,y,w,h=boxes[i]
        style=c[0]
        field=.26*noise(w,h,83)+.2*noise(w,h,35)+.125*noise(w,h,12)+.075*noise(w,h,4)
        micro=.42*noise(w,h,3)+.26*noise(w,h,1)
        if c[-1]:
            span=min(10,w//5)
            field[:,-span:]=vecmix(field[:,-span:].T,field[:,0],np.linspace(0,1,span)).T
        height=np.zeros_like(field)
        col=np.zeros((h,w,3),'f')
        rough=np.zeros_like(field)
        glow=np.zeros_like(field)
        u=np.linspace(0,1,w,dtype='f')[None,:]
        for sy in range(0,h,128):
            r=slice(sy,sy+128)
            v=np.linspace(0,1,h,dtype='f')[r,None]
            col[r],height[r],rough[r],glow[r]=pigment(style,u,v,'tail' if c[1]==534 else '',(field[r],micro[r]))
        np.save(work/f'{i}.npy',height)
        # Correspondence bake. Evaluate each texel on the same parametric
        # patch as the sculpt. Invert the metric to account for UV stretch
        # and skew instead of assuming equal world-space texel lengths.
        sw=max(16,w//4)
        sh=max(16,h//4)
        p,_,_=surface_data(c,sw,sh)
        tx=np.gradient(p,axis=1)*(sw-1)/(w-1)
        ty=np.gradient(p,axis=0)*(sh-1)/(h-1)
        tu=unit(tx)
        shear=(tu*ty).sum(-1)
        metrics=vec(np.linalg.norm(tx,axis=-1),shear,np.linalg.norm(ty-vec(shear)*tu,axis=-1))
        metric=cv2.resize(metrics.astype('f'),(w,h))
        dy,dx=np.gradient(cv2.GaussianBlur(height,(5,5),.95))
        slopeX=dx/np.maximum(metric[...,0],.00057)
        slopeY=(dy-slopeX*metric[...,1])/np.maximum(metric[...,2],.00057)
        norm=unit(vec(-slopeX,-slopeY,1))
        # Micro-cavity is layered with the full assembled mesh's Cycles AO.
        crease=clamp((cv2.GaussianBlur(height,(13,13),3)-height)*215)
        occ=clamp(.21+.79*ao[y:y+h,x:x+w])*(1-.32*crease)
        for dest,image in ((rgb,col),(mask,vec(occ,rough,glow)*255),(normals,norm*127.5+127.5)):
            dest[y-8:y+h+8,x-8:x+w+8]=cv2.copyMakeBorder(np.clip(image,0,255).astype('B'),8,8,8,8,cv2.BORDER_REPLICATE)
    for name,im in [('Paint',rgb),('Normal',normals),('Surface',cv2.resize(mask,(2048,2048),interpolation=cv2.INTER_AREA))]:
        assert cv2.imwrite(str(out/('Mimic'+name+'.png')),im[::-1,:,::-1],[cv2.IMWRITE_PNG_COMPRESSION,4])
    build(True)


if __name__=='__main__' and 'bake' in sys.argv:
    bake()
