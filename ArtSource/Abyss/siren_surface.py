"""Paint pigment, sculpt displacement and bake tangent-space gradients on the Siren charts."""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as blur
from scipy.spatial import cKDTree

folder=Path(__file__).resolve().parent
out=folder.parents[1]/'Assets/BelowTheSurface/Resources/Abyss'
N=512
albedo=np.zeros((4*N,4*N,4),np.uint8)
normal=albedo.copy()
height=np.zeros((4*N,4*N),np.uint16)
palette=['98c7cc','598c99','caebe4','81aeb4','98b0bb','c1cfd2','639395','305062',
         '162f42','1e101e','7c3c4d','ebdfc8','79efdf','372037','53667c','557f87']
rng=np.random.default_rng(211)
v,u=np.mgrid[0:1:complex(N),0:1:complex(N)]
pi=np.pi
def cloud(size):
    m=blur(rng.standard_normal((N,N)),size,mode='wrap')
    return m/m.std()
def stain(cx,cy,rx,ry,tilt=0):
    return np.exp(-((du-cx)/rx)**2-((v-cy-tilt*(du-cx))/ry)**2)
def tint(target,amount):
    c=np.array(list(bytes.fromhex(target)))
    paint[:]+=(c-paint)*np.clip(amount,0,1)[:,:,None]
def tracery(freq):
    # Capillary tessellation follows the low-frequency current across each membrane.
    sites=rng.random((freq*freq,2))
    tree=cKDTree(sites,boxsize=1)
    d=tree.query(np.dstack([x%1,y%1]),k=2)[0]
    return np.exp(-((d[:,:,1]-d[:,:,0])*freq*16)**2)
for i,c in enumerate(palette):
    paint=np.full((N,N,3),list(bytes.fromhex(c)),float)
    marble=cloud(18); pore=cloud(.72); stroke=cloud((4,1))
    speckle=cloud(2.1); diffuse=cloud(6)
    x=u+.011*marble+.002*diffuse+.00075*speckle
    y=v+.014*cloud(14)+.003*diffuse
    du=abs(u-.5)
    if i==5:du=du*2*(1.056+(pi-1.056)*(du*2)**4)/(2*pi)
    relief=.018*marble+.006*stroke+.004*pore+.007*speckle
    ao=np.ones_like(u)
    glow=np.zeros_like(u)
    if i<=3:
        # The colour alpha is a density and glint map on the four gossamer charts.
        net=tracery(16)
        channels=np.cos(x*154+np.sin(y*15)*2)
        lace=net*np.clip(.54+.44*marble,0,1)
        edge=np.exp(-np.minimum.reduce([v,u,1-u,1-v])*49)
        if i==0:edge=np.exp(-v*32)
        if i==2:edge[:]=.6
        relief+=.028*channels+.09*lace
        tint('304c67',.17+.14*marble)
        tint('dfefdf',lace*.73+edge*.74+np.maximum(0,speckle-1.6)*.17)
        glow=.045+.35*lace+.53*edge+.09*np.maximum(channels,0)**7+.045*diffuse
    elif i in (4,5,6,7,8,14,15):
        cap=tracery(10)
        veins=cap*np.clip(marble*.38+.13,0,1)
        spots=np.clip((diffuse-.72)*1.7,0,1)
        tint('584469',.12+marble*.105+veins*.29)
        tint('396478',.11*diffuse+.22*spots)
        tint('d8ddd8',np.clip(speckle-1.46,0,1)*.33)
        relief-=.021*veins
        glow=veins*.18
        if i==5:
            # The facial chart follows the actual jaw seam at v=.30.
            orbit=stain(.067,.56,.051,.095,.39)
            cheek=stain(.105,.45,.04,.047,.52)
            brow=stain(.066,.665,.064,.027,.31)
            fold=stain(.079,.368,.046,.011,-1.31)
            cleft=stain(.025,.404,.007,.006,.12)
            cracks=cap*np.clip(1.2-orbit,0,1)
            lip=np.exp(-abs(v-.30)*42)*np.exp(-(du/.113)**8)
            edge=np.exp(-((v-.3)/.012)**2)*np.exp(-(du/.111)**10)
            tint('283040',.81*orbit+.41*fold+.8*cleft+stain(.115,.312,.012,.031)*.51)
            tint('ede4d4',cheek*.36+brow*.24)
            tint('7e485d',lip*.92+stain(.105,.292,.028,.041)*.56+cracks*lip)
            tint('512237',edge*.47)
            tint('514361',stain(.085,.49,.043,.052)*(.34+.14*marble))
            tint('5d384f',cracks*(lip+.41*orbit)*.83)
            relief+=.023*np.sin(du*690+diffuse)*lip-.027*fold-.033*edge
            ao-=.37*orbit+.19*lip+.14*fold
            glow*=.32
        elif i==4:
            # Connective tissue and pale mottling on the neck, arms and palms.
            tint('8995ac',.17+.12*marble)
            tint('446773',veins*.42)
            glow+=.16*veins
        elif i==6:
            # Scale rows overlap in alternate half-step courses and shrink on the tail.
            throat=np.clip((v-.6)*7+.084*marble+.06*diffuse,0,1)
            phase=v*78+.35*marble
            theta=u*44+.5*np.floor(phase)+.09*diffuse
            arc=phase%1-.55+.27*np.cos(theta*2*pi)
            lip=np.exp(-(arc/.118)**2)
            relief+=(.063*lip-.036*np.exp(-((arc-.133)/.11)**2))*(1-.95*throat)
            angle=u*2*pi
            back=.5+.5*np.sin(angle)
            tint('172e49',.67*back)
            tint('b5ccca',(.52-.45*back)*(1-v))
            tint('84547b',spots*back*.69)
            tint('aec7be',lip*.31)
            tint('8fa5b3',throat*(.87+.08*diffuse))
            tint('5e4b69',throat*(.14*marble+.3*veins))
            tint('446773',veins*.42*throat)
            line=np.exp(-((np.sin(angle)+.04+marble*.06)/.14)**2)
            glow+=line*(lip*.43+spots*.31)*np.sin(pi*v)**2
        else:
            ray=np.cos(97*u+3*np.sin(5*v)+.28*diffuse)
            relief+=.032*ray
            tint('1f304a',.27+.25*ray)
            tint('a5dad1',v**3*(.28+.19*marble))
            tint('946486',spots*.37)
            glow+=v*.21*np.maximum(ray,0)**14
    elif i==9:
        tint('060915',.82*np.sin(v*pi)**.65)
        relief+=.055*np.cos(x*63)
    elif i==10:
        tint('411e2d',.18*marble+.37*v)
        tint('b47678',np.maximum(0,speckle)*.26)
        relief+=.045*np.sin(x*148)
    elif i==11:
        tint('714d48',(1-v)**2*.87)
        tint('faffed',v*.52)
        relief+=.014*np.cos(u*83)
    elif i==12:
        glow[:]=.82
    relief*=np.clip(np.minimum.reduce([u,v,1-u,1-v])*36,0,1)
    gy,gx=np.gradient(blur(relief,.76))
    vector=np.stack((-gx*7,gy*7,np.ones_like(gx)),axis=-1)
    vector/=np.linalg.norm(vector,axis=-1,keepdims=True)
    occlusion=np.clip(.965+1.19*(relief-blur(relief,4)),.53,1)
    shade=(ao*occlusion*(.98+.027*marble+.013*stroke+.009*pore))[:,:,None]
    r=3-i//4;k=i%4;tile=np.s_[N*r:N*r+N,N*k:N*k+N]
    albedo[tile]=np.dstack([paint*shade,np.clip(glow,0,1)*255]).clip(0,255)
    normal[tile]=np.dstack([(vector*.5+.5)*255,occlusion*255])
    height[tile]=((.5+.95*relief).clip(0,1)*65535)
Image.fromarray(albedo).save(out/'SirenPaint.png')
Image.fromarray(normal).save(out/'SirenRelief.png')
Image.fromarray(height).save(folder/'SirenHeight.png')
