"""Bake a wrapping cumulus relief field. R sunlight, G height, B silhouette, A coverage."""
from pathlib import Path
import random
import numpy as np
from scipy.ndimage import gaussian_filter, distance_transform_edt
from PIL import Image

rng = random.Random(172)
u = rng.uniform
W,H = 4096,512
depth = np.full((H,W),-500.,dtype=np.float32)
height = np.zeros_like(depth)

def puff(x,y,z,r,aspect,base,scale):
    ix=np.arange(int(x-r-2),int(x+r+3))
    iy=np.arange(max(0,int(base-6)),min(H,int(y+r*aspect+3)))[:,None]
    if not len(iy): return
    d=1-((ix-x)/r)**2-((iy-y)/(r*aspect))**2
    # Flatten the foot of each tower to a wind-sheared condensation line.
    d=np.minimum(d,(iy-base+3*np.sin(ix*.049)+1.6*np.sin(ix*.12))*.12)
    a=iy,ix%W
    front=z+r*np.sqrt(np.maximum(d,0))
    mask=(d>0)&(front>depth[a])
    depth[a]=np.where(mask,front,depth[a])
    height[a]=np.where(mask,(iy-base)/scale,height[a])

def tower(x,base,r):
    side=r*u(-.49,.49)
    for j in range(12):
        h=u(-1.85,1.85)
        size=r*(1-.33*abs(h))*u(.52,.95)
        y=base+size*u(.2,.72)
        puff(x+h*r,y,u(-.4,.45)*r,size,u(.62,.96),base,2*r)
    for j in range(7):
        h=(j-3)*.4
        size=r*u(.56,.98)*(1-.32*abs(h))
        y=base+r*(1.11-.48*abs(h))*u(.73,1.34)
        cx=x+h*r+side
        puff(cx,y,0,size,1,base,2*r)
        for k in range(8):
            angle=u(-.4,3.6)
            puff(cx+.78*size*np.cos(angle),y+.78*size*np.sin(angle),size*u(.08,.7),
                 size*u(.19,.44),u(.75,1.13),base,2*r)
    for j in range(14):
        h=u(-2.6,2.6)
        puff(x+h*r,base+u(.01,.3)*r,r*.85,r*u(.16,.52),u(.26,.81),base,2*r)

for i,r in enumerate([105,34,62,123,29,75,46,114,31,86]):
    tower(i*410+u(-106,106),u(22,148),r)
for i in range(24):
    tower(u(0,W),u(10,162),u(6,23))
mask=depth>-499
dist=distance_transform_edt(np.tile(mask,(1,3)))[:,W:2*W]
z=gaussian_filter(np.maximum(depth,0),2.5,mode='wrap')
dy,dx=np.gradient(z)
n=(.48*dx-.84*dy+.34)/np.sqrt(1+dx*dx+dy*dy)
light=.28+.48*n+.46*height
light=.56*light+.44*np.floor(light*4+.5)/4
rgba=np.stack([light,height,np.exp(-dist/7),mask],axis=-1)
out=Path(__file__).resolve().parents[1]/'Assets/BelowTheSurface/Resources/Cumulus.png'
Image.fromarray((np.clip(rgba[::-1],0,1)*255).astype('uint8')).save(out)
