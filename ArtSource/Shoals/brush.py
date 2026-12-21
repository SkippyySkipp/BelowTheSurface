"""Generate a seamless linear brush mask in Blender. R cut and lip, G washes, B shell grit."""
import bpy
import numpy as np
from pathlib import Path
from numpy import sin, cos, pi, exp, clip
S=1024
rng=np.random.default_rng(7619)
Y,X=np.mgrid[:S,:S].astype('f')
u,v=X*2*pi/S,Y*2*pi/S
def wash(w,h):
    x,y=X*w/S,Y*h/S
    i,j=x.astype(int),y.astype(int)
    a,b=x-i,y-j
    a=a*a*(3-2*a); b=b*b*(3-2*b)
    ink=rng.uniform(-1,1,(h,w))
    r,t=(i+1)%w,(j+1)%h
    return (ink[j,i]*(1-a)+ink[j,r]*a)*(1-b)+(ink[t,i]*(1-a)+ink[t,r]*a)*b
# Layer a broad wet brush, bristle skips and tapered incisions, as on the hull.
g=Y+13*sin(2*u+sin(3*v))+6*sin(5*u+v)+2*wash(13,8)
body=.5+.25*wash(5,7)+.14*wash(8,23)+.073*wash(11,53)+.032*wash(90,133)
cut=.5+.048*sin(g*2*pi*23/S)+.032*sin(g*2*pi*68/S+sin(u*8))+.024*wash(55,184)
shell=np.full_like(cut,.5)
for n in range(1450):
    chip=n>=640
    x,y=rng.integers(0,S,2)
    reach=rng.integers(2,12) if chip else rng.integers(16,131)
    width=rng.uniform(1.1,5) if chip else rng.uniform(1,4)
    sy,sx=np.ogrid[-25:26,-reach:reach+1]
    a,b=(y+sy)%S,(x+sx)%S
    dx=sx/reach
    if chip:
        dy=sy+dx*rng.uniform(-5,5)
        target=shell
    else:
        dy=sy+(g[a,b]-b)-(g[y,x]-y)+dx*rng.uniform(-6,6)+sin(dx*4)*1.36
        target=cut
    fade=clip((1-dx**2)*3,0,1)
    w=(1-dx**2)*width
    core=clip(w-abs(dy)+.5,0,1)*fade
    lip=clip(w*.65-abs(dy+w+1.25)+.5,0,1)*fade
    gain=rng.uniform(.15,.51)
    target[a,b]+=gain*((-core+.88*lip) if n%4 else (.91*core-.41*lip))
mask=np.stack((cut,body,shell,np.ones_like(cut)),axis=-1)
im=bpy.data.images.new('Brushwork',S,S,alpha=False)
im.colorspace_settings.name='Non-Color'
im.pixels.foreach_set(clip(mask,0,1).astype('f').ravel())
im.filepath_raw=str(Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Shoals/Brushwork.png')
im.file_format='PNG'
im.save()
print('BRUSH',mask.std(axis=(0,1)))
