"""Bake a 4x4 atlas of relief sculpts at twice the final linear resolution."""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter as blur,zoom
from PIL import Image
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Discoveries'
out.mkdir(parents=True,exist_ok=True)
import sys
palace='--palace' in sys.argv
haven='--haven' in sys.argv
court=haven or palace or '--court' in sys.argv
if court:
    out=Path(__file__).resolve().parent/('Palace' if palace else 'Nacre')
    if haven: out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Haven'
    out.mkdir(exist_ok=True)
rng=np.random.default_rng(3103 if court else 924)
palette='995332 c48b52 256567 43322b 858879 b6b394 466765 eab350 384d57 bf6035 a9bcb3 183541 dbbf92 36b8bb 71ffe3 ffb04f'.split()
if court: palette='713f30 b57443 166063 39364b 426072 99a99c 287775 f2ac52 23384c 9b5531 ebd6a3 181e3a c9ad91 56bcc4 70ffe5 ef8edf'.split()
if palace: palette='ed724d 699342 186363 2d6948 405662 a2afa4 2f7470 d7a351 cb4261 9b5531 c58f48 172632 d3af70 56bcc4 70ffe5 ef8edf'.split()
n=1024
if haven: palette='824125 c58443 126c74 45322c 53626a 93a4a1 357565 e5a24c 388848 b84224 f2d398 172f40 e4b779 52bcc0 70ffe5 ffb743'.split()
def noise(k):return zoom(rng.standard_normal((k,k)).astype('f'),n/k,order=1)
def clip(a):return np.clip(a,0,1)
y,x=np.mgrid[0:n,0:n].astype('f')/n
maps={k:Image.new('RGB',(2048,2048)) for k in ['Pigment','Relief','Light','Surface']}
for i,key in enumerate(palette):
    c=np.array(list(bytes.fromhex(key)),dtype='f')
    p=noise(9); f=noise(63);grain=noise(300)
    edge=np.minimum.reduce([x,y,1-x,1-y])
    lip=clip(1-edge*24)
    wear=clip(lip*1.8+.26*f+.2*p-.72)
    patina=clip(-p*.7+f*.22+grain*.1-.48+clip(y*4-3)*.5)
    height=1.7*p+.45*f+.18*grain-6*lip**2
    shade=9*p+5*f+3*grain+lip*26+wear*14+(1-y)*12
    if haven and i==2:
        # Scalloped copper shingles, with tide stains below the rolled lip.
        row=np.floor(x*7)
        arc=((y*6+.5*row)%1-.5)**2
        rim=clip(1-abs((x*7)%1+.88*arc-.82)*10)
        height+=3*rim-4*clip((arc-.2)*23)
        shade+=25*rim-26*arc+8*np.sin(row*25)
    elif haven and i==8:
        blade=clip(1-abs(y-.5)*17)
        vein=np.sin(62*x+18*abs(y-.5)+p)
        shade+=32*blade+11*vein+42*x
        height+=3*blade+.73*vein
    elif palace and i in (0,8):
        # Coral corallites surrounded by fluted septa, over mineral pitting.
        u=(x*12+.15*p)%1-.5
        v=(y*9+.22*f)%1-.5
        dist=np.hypot(u,v)
        ribs=np.sin(11*np.arctan2(v,u))
        ridge=clip(1-abs(dist-.21)*10)*(1+.22*ribs)
        height+=ridge*3-clip(1-dist*6)*4
        shade+=ridge*25-clip(1-dist*6)*55+x*35
        patina*=.2
    elif palace and i in (1,3):
        veins=np.cos(43*x+abs(y-.5)*14+p)
        keel=clip(1-abs(y-.5)*13)
        height+=veins*.6+keel*4
        shade+=veins*12+keel*20+(x-.5)*42
    elif i<4:
        v= y+.022*np.sin(9*x+23*y)+.009*p+.002*f
        for a,b in [(.26,.54),(.82,.19)]:
            d=np.hypot((x-a)*.52,(y-b))
            v+=.038*np.exp(-d*16)*np.sin(d*115)
        r=np.sin(138*v+.8*np.sin(73*v))
        cut=clip((-r-.72)*4)*clip(p+.48)
        height+=1.35*r+np.sin(445*v)*.32-cut*4
        shade+=r*12+np.sin(445*v)*4-cut*39
    elif i in [4,5,6,12]:
        for k in range(7 if i!=12 else 2):
            t=y if k%2 else x
            a=x if k%2 else y
            crack=clip(1-abs(t-rng.random()+a*rng.uniform(-.52,.52)+.016*p+.004*f)*203)*clip(.8+noise(7))
            height-=4*crack;shade-=55*crack
        if i==6:
            # Compass rosette and stepped sea-key border, raised from the carved panel.
            r=np.hypot(x-.5,y-.5);a=np.arctan2(y-.5,x-.5)
            mark=np.minimum.reduce([abs(r-.37),abs(r-.12),abs(r-(.23+.092*np.cos(8*a))),abs(edge-.075)])
            relief=clip((.013-mark)*360)
            height+=relief*8;shade+=relief*66
        if i==12:shade+=9*np.sin(y*149+p*4+x*3);height+=.6*np.sin(y*149+p*4+x*3)
    elif i<12:
        border=clip(1-abs(edge-.058)*240)
        height-=border*5;shade+=wear*34-border*43
        for a in (.09,.91):
            for b in (.09,.91):
                stud=clip((.022-np.hypot(x-a,y-b))*200)
                height+=stud*8;shade+=stud*38
    else:
        shade+=16*np.sin(11*x+y*3)+np.cos(31*x-y*11)*6+np.maximum(0,.6-y)*65
        height+=.6*np.sin(31*x-y*11)
    if court and not haven and i in (4,5,7,10,13,14,15):
        a=x*6
        vein=abs((y*10+.38*np.cos(6.283*a)+.04*p)%1-.5)
        groove=clip(1-vein*11)
        height-=groove*(1.7 if i==7 else 3)
        shade-=groove*24
        if i>=13:
            veins=clip(1-abs(y-.5)*32)
            height+=veins*4
            shade+=veins*33
    if (palace and i in (2,4,5,6,11)) or (haven and i in (4,5)):
        # Broken strata and chipped, overlapping strokes on wet slate. Keep the
        # carved rosettes legible and carry mineral breakup onto the new reef.
        flow=y+.026*p+.006*f+.013*np.sin(11*x+5*y)
        band=np.sin(81*flow+1.5*p)
        stroke=clip((band+.32*f-.23)*2)*clip(.5+p+.14*grain)
        seam=clip((-band-.86)*9)*clip(.58-.65*p)
        height+=stroke*.92-seam*1.9
        shade+=stroke*17-seam*29
        patina=clip(patina*.62+.32*stroke)
    # Orthographic high-to-low projection. Integrate occlusion at three scales.
    gy,gx=np.gradient(height)
    normal=np.stack((-gx,gy,np.ones_like(gx)),axis=-1)
    normal/=np.linalg.norm(normal,axis=2,keepdims=True)
    curvature=height-blur(height,2)
    occlusion=clip(sum(np.maximum(0,blur(height,s)-height) for s in (2,7,20))*.095)
    rgb=c+(shade+curvature*15)[...,None]*[1,.92,.72]
    if i<12:
        moss=np.array([80,108,67] if i<8 else [143,70,42])
        rgb+=(moss-rgb)*patina[...,None]*.69
    if palace and i in (4,6,7,10,11):
        tide=clip(p*.55+.15*f-.22)
        rgb+=(np.array([38,114,109])-rgb)*tide[...,None]*(.61 if i in (7,10) else .32)
    if palace and i==15:
        # Thin nacre bands roll from violet to shell pink to reflected turquoise.
        t=.5+.5*np.sin(14*y+5*x+.48*p+.075*f)
        rgb=rgb*.55+.45*(np.array([149,241,255])*t[...,None]+np.array([255,133,211])*(1-t[...,None]))
    rgb*=1-.45*occlusion[...,None]
    if haven:rgb=np.maximum(rgb, [22,25,26])
    light=rgb*([.04,.58,1,1][i-12] if i>=13 else 0)
    surf=np.stack([np.full_like(p,119 if 7<=i<=11 else 0),240-occlusion*158,85+8*f],axis=-1)
    if court:
        # Unity metallic R, AO G, roughness B and smoothness A.
        gloss=clip((.69 if i in (7,10,14,15) else .4 if i in (2,6,8,13) else .23)+.055*f-.21*patina-.15*occlusion)
        surf=np.concatenate([surf[:,:,:2],(255*(1-gloss))[:,:,None],(255*gloss)[:,:,None]],axis=2)
        if palace and i==8:surf[:,:,0]=0
        if haven:surf[:,:,0]=176 if i==7 else 0
        if i==0: maps['Surface']=Image.new('RGBA',(2048,2048))
    for name,data in zip(maps,[rgb,127.5*(normal+1),light,surf]):
        img=Image.fromarray(np.clip(data,0,255).astype('uint8')).resize((512,512),Image.Resampling.LANCZOS)
        maps[name].paste(img,(i%4*512,(3-i//4)*512))
for k,img in maps.items():img.save(out/(k+'.png'))
