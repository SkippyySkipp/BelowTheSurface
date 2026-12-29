"""Deterministic trim-space tooling bake, Blender 5.3.

The 2K Tidefin/Crownfin base colour and tangent normal sheets supply the
large relief. A shared linear 1K sheet adds fine turned metal, waxed oak,
rope and enamel responses to the same trim cells and their padded margins.
"""
import bpy
import numpy as np
from pathlib import Path

out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Fleet/Tooling.png'
n=1024
rng=np.random.default_rng(8392)
y,x=np.mgrid[0:n,0:n].astype(np.float32)
def field(rx,ry):
    a=rng.uniform(-1,1,(n//ry+2,n//rx+2)).astype(np.float32)
    u=(x//rx).astype(np.int32)
    v=(y//ry).astype(np.int32)
    tx,ty=x/rx-u,y/ry-v
    tx*=tx*(3-2*tx)
    ty*=ty*(3-2*ty)
    return ((1-tx)*a[v,u]+tx*a[v,u+1])*(1-ty)+((1-tx)*a[v+1,u]+tx*a[v+1,u+1])*ty

chip=np.where((x>=512)&(y>=672),(x-512)//128+((y-672)//88)*4,-1)
timber=y<576
rope=(y>=576)&(y<672)
alloy=(chip>=0)&(chip<=3)
paint=np.isin(chip,[5,6,12,14,15])
grain=field(56,2)
tooth=field(6,1)
patina=field(32,32)*.57+field(8,8)*.28+field(2,2)*.15
scar=np.maximum(0,(tooth+.12*patina-.65)*3)
rough=np.select([alloy,paint,rope,timber],[.31,.41,.83,.56],default=.58)
rough+=.103*patina+np.where(alloy,.059*tooth+.16*scar,.04*grain+.015*tooth)
metallic=np.where(alloy,.955-.12*scar-.061*patina,.018)
drawn=.14*tooth+.063*grain-.135*scar
carved=.061*grain+.032*tooth+.15*patina
braid=.063*np.cos(y*1.2-x*.71+grain*.24)
relief=np.select([alloy,rope,timber],[drawn,braid,carved],default=patina*.08+tooth*.018)
dv,du=np.gradient(relief)
inv=.5/np.sqrt(1+du*du+dv*dv)
bake=np.stack((metallic,rough,.5-inv*du,.5-inv*dv),axis=-1).astype(np.float32)
assert np.isfinite(bake).all() and np.mean(bake[alloy,0])>.8
im=bpy.data.images.new('Tooling',n,n,alpha=True,float_buffer=False)
im.colorspace_settings.name='Non-Color'
im.alpha_mode='CHANNEL_PACKED'
im.pixels.foreach_set(np.clip(bake,0,1).ravel())
im.filepath_raw=str(out)
im.file_format='PNG'
im.save()
