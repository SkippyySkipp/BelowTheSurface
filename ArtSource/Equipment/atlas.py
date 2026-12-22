"""Paint the expedition gear trim sheet and its luminous inlays. Requires Pillow and NumPy."""
from pathlib import Path
from PIL import Image
import numpy as np
import sys

tackle = "--tackle" in sys.argv

out = Path(__file__).resolve().parents[2] / 'Assets/BelowTheSurface/Models/Expedition'
rng = np.random.default_rng(7529)
n = 256
v,u = np.mgrid[0:n,0:n] / (n-1)
x,y = (u-.5)*2, (v-.5)*2
tau = np.pi*2
sin,cos = np.sin,np.cos


def wash(a,b):
    noise = Image.fromarray(rng.normal(size=(b,a)).astype('f'))
    return np.asarray(noise.resize((n,n), Image.Resampling.BICUBIC))


def rgb(hexcode):
    return np.frombuffer(bytes.fromhex(hexcode),dtype=np.uint8)


# Four rows of enamel, marine fittings, textiles and luminous ceramics.
colors = ['ba4826','478aa1','784894','292634',
          '162937','296268','bd682a','efa94c',
          '643424','19938d','f3e1cb','e3c084',
          'fff5dc','33dbd6','bcd8d5','173e49']
light = {12:'ffa034',13:'29e5eb',2:'ad42ef',0:'4a0c05'}
if tackle:
    out = out.parent / "Tackle"
    out.mkdir(exist_ok=True)
    colors[0],colors[9],colors[10] = 'd85830','37cf7d','ffa998'
    light[9] = '15c653'
    light.pop(0)
atlas = np.zeros((4*n,4*n,3),dtype=np.uint8)
glow = np.zeros_like(atlas)
normal = np.zeros_like(atlas)
for i,col in enumerate(colors):
    edge = np.maximum(abs(x),abs(y))
    grain = wash(90,90)
    dust = wash(213,215)
    mottle = wash(12,13)
    shade = 1+.055*wash(4,5)+.024*mottle+.016*grain+.014*dust
    chip = wash(29,38)+.43*wash(120,110)+.32*grain
    pigment = rgb(col)*shade[...,None]
    if i in (0,1,2,4,5,15):
        # Painted directional highlights, chipped edges and exposed copper undercoat.
        band = (1-v)*.19+.045*wash(3,22)
        lighting = band-.12-.26*edge**9
        pigment += lighting[...,None]*rgb('ffd9b1')
        w = np.where((edge>.76)&(chip>1.35),1,0)
        pigment = np.where(w[...,None],pigment*.45+rgb('a47241'),pigment)
        pigment += ((wash(5,98)>2.2)&(mottle>.6))[...,None]*[53,44,34]
    elif i in (6,7,11,14):
        # Broken burnished bands and small parallel tool marks.
        sheen = .20*sin(8*v+.7)+.085*sin(31*v)+.09*wash(3,10)+.045*wash(5,129)
        sheen += ((wash(12,127)+.21*dust)>1.83)*.28
        pigment += sheen[...,None]*rgb('ffffc8')
        pigment *= (1-.31*(abs(2*u-1)**12))[...,None]
    elif i==8:
        pigment += (.07*wash(8,75)+.1*wash(51,42))[...,None]*[129,78,49]
        pigment += ((abs(abs(y)-.77)<.026)&(cos(tau*14*u)>.04))[...,None]*[139,112,71]
    elif tackle and i==9:
        # Green coated objective glass, warm edge reflection.
        d = np.sqrt(x*x+y*y)
        pigment *= (.32+.65*np.exp(-1.8*d*d)+.32*np.exp(-((d-.72)*13)**2))[...,None]
        pigment += (np.exp(-((x+.4)**2+(y+.4)**2)*34)*.7)[...,None]*[198,254,241]
    elif tackle and i==10:
        # Broken pigment cells and the paler ventral side of a squid mantle.
        pigment *= (.8+.26*v+.05*mottle)[...,None]
        pigment += ((wash(80,70)>1.4)&(mottle>-.5))[...,None]*[-71,-92,-68]
        pigment += ((abs(y)>.85)*.35)[...,None]*[30,145,158]
    elif i==9:
        pigment *= (1+.14*cos(tau*(u*13+3*v))-.1*(sin(tau*(u*13+3*v))>.85))[...,None]
    elif i==10:
        # Cotton herringbone and two narrow selvedges follow the actual roll UVs.
        weave = sin(tau*(u*65+v*4))*cos(tau*(v*52))
        pigment *= (1+.095*weave+.03*dust-.22*abs(y)**8)[...,None]
        pigment = np.where(((abs(y)>.68)&(abs(y)<.81))[...,None],pigment*[.81,.19,.12],pigment)
    else:
        pigment *= (1-.14*(x*x+y*y)+.045*mottle)[...,None]
    row, column = divmod(i,4)
    tile = np.s_[row*n:(row+1)*n,column*n:(column+1)*n]
    atlas[tile] = np.clip(pigment,0,255)
    # Sculpt high-frequency hammer marks, tooled leather and seam relief in
    # height space. Bake slopes to tangent space with a flat gutter at each edge.
    relief = .16*grain+.26*mottle+.75*wash(6,8)
    if i in (6,7,11,14):
        relief += .22*sin(42*v)+.25*wash(6,93)
    if i in (8,10,9):
        relief += .28*sin(tau*36*u)*cos(tau*26*v)
    if i in (0,1,2,5,15):
        relief += 1.6*np.exp(-((abs(y)-.74)*36)**2)-.5*(chip>2.1)
    dy,dx=np.gradient(relief*np.clip((.97-edge)*16,0,1))
    vec=np.stack([-dx,dy,np.ones_like(u)],axis=-1)
    normal[tile]=np.rint(127.5+127.5*vec/np.linalg.norm(vec,axis=-1,keepdims=True))
    if i in light:
        glow[tile] = np.clip(rgb(light[i])*shade[...,None],0,255)
for data,name in ((atlas,'DiveTools'),(glow,'DiveGlow'),(normal,'DiveNormal')):
    if tackle: name = name.replace("Dive","Tackle")
    Image.fromarray(data).save(out / (name+'.png'))
