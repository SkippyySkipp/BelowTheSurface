"""Bake a 4x4 atlas of relief sculpts at twice the final linear resolution."""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter as blur,zoom
from PIL import Image
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Discoveries'
out.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(924)
palette='995332 c48b52 256567 43322b 858879 b6b394 466765 eab350 384d57 bf6035 a9bcb3 183541 dbbf92 36b8bb 71ffe3 ffb04f'.split()
n=1024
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
    if i<4:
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
    rgb*=1-.45*occlusion[...,None]
    light=rgb*([.04,.58,1,1][i-12] if i>=13 else 0)
    surf=np.stack([np.full_like(p,119 if 7<=i<=11 else 0),240-occlusion*158,85+8*f],axis=-1)
    for name,data in zip(maps,[rgb,127.5*(normal+1),light,surf]):
        img=Image.fromarray(np.clip(data,0,255).astype('uint8')).resize((512,512),Image.Resampling.LANCZOS)
        maps[name].paste(img,(i%4*512,(3-i//4)*512))
for k,img in maps.items():img.save(out/(k+'.png'))
