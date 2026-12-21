"""Paint the Cycles material, edge and ambient-occlusion bake and pack URP maps."""
import os
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter as blur,zoom,distance_transform_edt
from PIL import Image
out=Path(os.environ['SKIFF_OUT'])
tier=int(os.environ.get('REGALIA_PATTERN','1'))
name=('','Skiff','Breakwater','Hadal','Prism','Furnace','Oracle','Eclipse','Sovereign')[tier]
ink,normal=[np.load(out/(f+'.npy')) for f in ('Ink','Relief')]
n=ink.shape[0]
rng=np.random.default_rng(2941)
def noise(h,w):
    return zoom(rng.standard_normal((h,w)).astype('f'),(n/h,n/w),order=1)
def sat(t):return np.clip(t,0,1)
def save(suffix,data):
    Image.fromarray(np.clip(data,0,255).astype('uint8')).save(out/(name+suffix+'.png'))
ids=(ink[:,:,0]*16).astype(int)
edge=ink[:,:,1]
ao=blur(ink[:,:,2],1.25)
# Deep enamel, blued steel, cast brass, gilded trim, oiled sailcloth, leather,
# boot rubber, seals, gloves, amber oil glass, flax, wheel and gauge lume.
swatches='48383a 363c43 bf813e f2b758 915437 693821 392721 1a232b 302e31 ffa43f c29661 ad3725 58e3d1'.split()
if tier>1:
    abyss=tier<=5
    enamel,plate,cloth,flag=[
        ("251e2b","33303e","2c222d","671b29"),("241d33","3b2d4a","30243a","5d236e"),
        ("2a2139","403252","30243c","512375"),("34263f","473951","30283d","482261"),
        ("283046","394665","212b48","13607a"),("22283a","3d4a58","252d38","235265"),
        ("30374b","414d66","293655","263757")][tier-2]
    swatches=[enamel,plate,'d09040','ffca67',cloth,'532d23','281c1e','181721','262630','ffffff','987149','111a2c','ffffff',flag,'ffffff','ffffff']
    ids=ids.clip(0,15)
rgb=np.array([list(bytes.fromhex(c)) for c in swatches],dtype='f')[ids]
metal=np.array([.35,.34,.61,.58,0,.02,.02,.05,.08,.07,0,.29 if tier==1 else .09,.03,.04,.02,.1],dtype='f')[ids]
gloss=np.array([.44,.4,.57,.62,.24,.33,.27,.22,.29,.72,.15,.42 if tier==1 else .71,.5 if tier==1 else .56,.32,.63,.4],dtype='f')[ids]
p=noise(88,78);m=noise(320,230);f=noise(990,1020)
brush=noise(490,85);chip=noise(800,550)
y,x=np.mgrid[:n,:n].astype('f')
nx,ny=normal[:,:,0]-.5,normal[:,:,1]-.5
# The height gradient recovered from the projection picks out raised fold edges.
curve=blur(np.gradient(nx,axis=1)-np.gradient(ny,axis=0),.8)
bright=sat((edge-.49)*3.3)
textile=(ids==4)|(ids==10)|(ids==13)
alloy=metal>.22
leather=(ids==5)|(ids==8)|(ids==6)
lights=(ids==9)|(ids==12)|(ids>=14)
wash=6.2*p+4*m+2.6*f+5*brush+140*curve+22*ny
wash+=textile*(2.3*np.sin(1.49*x)+2.9*np.sin(1.67*y)+3*chip)
wear=sat((p*.52+m*.31+chip*.46+.25*f+bright*.71-.95)*2.6)
wash+=alloy*(30*bright+wear*34)+leather*(wear*19+bright*16)+textile*wear*9
# Narrow scuffs, cloudy verdigris around brass seams, darker tarnish in recesses.
scuff=sat((noise(1460,113)+.4*chip+.3*m-1.95)*3)
wash+=scuff*(alloy*52+leather*37)
wash*=np.where(lights,.2,1.)
rgb+=wash[...,None]*[1,.87,.67]
verdigris=alloy*sat((-.77*p+.38*brush+.44*m+.37*(1-ao)-1.14)*1.37)
rgb+=(np.array([44,125,116])-rgb)*verdigris[...,None]*.44
rgb*=np.where(lights,1,.55+.47*ao)[...,None]
glass=ids==9
d=sat(distance_transform_edt(glass)/44)
rgb[glass]=np.array([245,119,25])+d[glass,None]*[10,112,117]
emission=np.zeros_like(rgb)
emission[glass]=np.array([195,66,9])+d[glass,None]*[60,133,77]
emission[ids==12]=[39,166,140]
if tier>1:
    import sys
    sys.dont_write_bytecode=True
    from regalia_paint import illuminate
    illuminate(out,tier,ids,rgb,emission,ao,p,m,edge)
mask=np.stack((metal,.49+.51*ao,np.zeros_like(ao),sat(gloss+.052*m+.025*brush-.1*verdigris)),axis=2)
# Keep a neutral tangent on small trim, damp isolated misses at silhouettes.
normal[normal[:,:,2]<.76]=[.5,.5,1]
normal[:,:,0]+=chip*.011+textile*.016*np.cos(1.49*x)
normal[:,:,1]+=f*.009+textile*.016*np.cos(1.67*y)
save('',rgb)
save('Normal',normal*255)
save('Light',emission)
save('Surface',mask*255)
